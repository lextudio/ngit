using System.Text;
using NGit;
using NGit.Diff;
using NGit.Revwalk;
using NGit.Storage.File;

namespace LeXtudio.EmbeddedGit;

/// <summary>
/// The commands that make commits again in another place: cherry-pick, revert and rebase. What they have still to do is in the files where the
/// real git has it, so that each of the two can go on with what the other one began.
/// </summary>
partial class Command
{
	const string PickHead = "CHERRY_PICK_HEAD", RevertHead = "REVERT_HEAD", RebaseHead = "REBASE_HEAD", MergeMessage = "MERGE_MSG";

	/// <summary>How the commits are made again.</summary>
	sealed record Replay(bool IsRevert)
	{
		public bool HasNoCommit, HasOrigin;
		/// <summary>The parent of a merge whose side stays, from 1, or 0.</summary>
		public int Mainline;
		public string Name => IsRevert ? "revert" : "cherry-pick";
		public CommandException Fail(string text) => Command.Fail(128, $"{text}\nfatal: {Name} failed");
	}

	bool IsPicking => HasState(PickHead);
	bool IsReverting => HasState(RevertHead);
	bool IsRebasing => Directory.Exists(InGitFolder("rebase-merge"));

	bool HasState(string name) => File.Exists(InGitFolder(name));
	string? ReadState(string name) => HasState(name) ? File.ReadAllText(InGitFolder(name)).TrimEnd('\n') : null;
	void WriteState(string name, string text)
	{
		Directory.CreateDirectory(System.IO.Path.GetDirectoryName(InGitFolder(name))!);
		File.WriteAllText(InGitFolder(name), text);
	}

	void DeleteStates(string folder)
	{
		if (Directory.Exists(InGitFolder(folder)))
			Directory.Delete(InGitFolder(folder), true);
	}

	RevCommit? FindState(string name) => ReadState(name) is { } id ? ParseCommit(ObjectId.FromString(id)) : null;

	void StopIfCancelled()
	{
		if (IsCancelled)
			throw new OperationCanceledException();
	}

	static string Describe(RevCommit commit) => $"{Short(commit)} ({commit.GetShortMessage()})";
	ObjectId TreeOfParent(RevCommit commit, int parent) => commit.GetParentCount() == 0 ? WriteTree([]) : ParseCommit(commit.GetParent(parent)).GetTree();

	/// <summary>Makes the change of a commit, or takes it back, in index and working tree. The index is as `ours`.</summary>
	List<Conflict> PutChange(RevCommit commit, bool isRevert, int mainline, ObjectId ours)
	{
		ObjectId before = TreeOfParent(commit, Math.Max(mainline - 1, 0)), after = commit.GetTree();
		string name = Describe(commit), parent = "parent of " + name;
		Merged merged = isRevert ? MergeTrees(after, ours, before, name, "HEAD", parent) : MergeTrees(before, ours, after, parent, "HEAD", name);
		PutMerged(ours, merged, changed => TellWhatIsInTheWay(ours, changed, "merge", "merge"));
		PrintConflicts(merged.Conflicts, "HEAD", isRevert ? parent : name);
		return merged.Conflicts;
	}

	static string ListConflicts(List<Conflict> conflicts) =>
		conflicts.Count == 0 ? "" : "\n# Conflicts:\n" + string.Concat(conflicts.Select(conflict => conflict.Path).Distinct().Order(StringComparer.Ordinal).Select(path => $"#\t{path}\n"));

	static string MessageOf(RevCommit commit, Replay how)
	{
		string message = commit.GetFullMessage(), subject = message.Split('\n')[0];
		if (!how.IsRevert)
			return how.HasOrigin ? AddTrailer(message, $"(cherry picked from commit {commit.Name()})") : message;
		const string start = "Revert \"";
		subject = subject.StartsWith(start) && !subject[start.Length..].StartsWith(start) ? $"Reapply \"{subject[start.Length..]}" : $"Revert \"{subject}\"";
		return $"{subject}\n\nThis reverts commit {commit.Name()}" + (commit.GetParentCount() > 1 ? $", reversing\nchanges made to {commit.GetParent(Math.Max(how.Mainline - 1, 0)).Name()}" : "") + ".\n";
	}

	/// <summary>Lines such as "Signed-off-by: ..." at the end of a message are one part.</summary>
	static string AddTrailer(string message, string trailer)
	{
		message = message.TrimEnd('\n') + "\n";
		string[] parts = message.TrimEnd('\n').Split("\n\n");
		bool hasTrailers = parts.Length > 1 && parts[^1].Split('\n').All(line => line.StartsWith("(cherry picked from commit ") || System.Text.RegularExpressions.Regex.IsMatch(line, @"^[A-Za-z0-9-]+\s*:"));
		return $"{message}{(hasTrailers ? "" : "\n")}{trailer}\n";
	}

	/// <summary>What git says about a commit that was made.</summary>
	void PrintNewCommit(RevCommit commit, ObjectId? before, bool hasDate)
	{
		if (isQuiet)
			return;
		PersonIdent author = commit.GetAuthorIdent(), committer = commit.GetCommitterIdent();
		Say($"[{(HeadName is { } name ? NameOfHead(name) : "detached HEAD")}{(commit.GetParentCount() == 0 ? " (root-commit)" : "")} {Short(commit)}] {commit.GetFullMessage().Split('\n')[0]}\n");
		if (author.GetName() != committer.GetName() || author.GetEmailAddress() != committer.GetEmailAddress())
			Say($" Author: {author.GetName()} <{author.GetEmailAddress()}>\n");
		if (hasDate)
			Say($" Date: {ToDate(author)}\n");
		Print(CompareTrees(before, commit.GetTree()), new() { HasShortStat = true, HasSummary = true, HasRenames = true });
	}

	const string unmergedHint = "hint: Fix them up in the work tree, and then use 'git add/rm <file>'\nhint: as appropriate to mark resolution and make a commit.\n";
	const string mergeHint = "hint: Disable this message with \"git config set advice.mergeConflict false\"\n";

	string[] FindUnmerged() => [.. Entries(repository.ReadDirCache()).Where(entry => entry.GetStage() != 0).Select(entry => entry.GetPathString()).Distinct()];

	/// <summary>Takes back what was begun, and goes to a commit, but keeps the user's changes in other files.</summary>
	void GoBack(RevCommit target)
	{
		ObjectId tree = target.GetTree();
		RestoreTree(tree);
		repository.WriteOrigHead(FindHead());
		SetReference("HEAD", target, $"reset: moving to {target.Name()}");
	}

	// ---- cherry-pick and revert

	/// <summary>Gives 0, or 1 if there are conflicts or nothing is left to commit.</summary>
	int PlayAgain(RevCommit commit, Replay how)
	{
		string name = how.Name;
		if (FindUnmerged().Length > 0)
			throw how.Fail($"error: {(how.IsRevert ? "Reverting" : "Cherry-picking")} is not possible because you have unmerged files.\n{unmergedHint.TrimEnd('\n')}");
		RevCommit? head = FindHead();
		if (!how.HasNoCommit && (head == null || CompareIndex(head.GetTree(), PathList.All).Count > 0))
			throw how.Fail($"error: your local changes would be overwritten by {name}.\nhint: commit your changes or stash them to proceed.");
		if (commit.GetParentCount() > 1 && how.Mainline == 0)
			throw how.Fail($"error: commit {commit.Name()} is a merge but no -m option was given.");
		if (how.Mainline > Math.Max(commit.GetParentCount(), 1))
			throw how.Fail($"error: commit {commit.Name()} does not have parent {how.Mainline}");
		PersonIdent? user = how.HasNoCommit ? null : FindUser(); // Before anything changes.
		ObjectId ours = how.HasNoCommit ? WriteTree() : head!.GetTree();
		List<Conflict> conflicts;
		try {
			conflicts = PutChange(commit, how.IsRevert, how.Mainline, ours);
		} catch (CommandException e) when (e.Code == 1) {
			throw how.Fail(e.Message);
		}
		string message = MessageOf(commit, how);
		WriteState(MergeMessage, message + ListConflicts(conflicts));
		if (conflicts.Count > 0) {
			if (!how.HasNoCommit)
				WriteState(how.IsRevert ? RevertHead : PickHead, commit.Name() + "\n");
			SayError($"error: could not {(how.IsRevert ? "revert" : "apply")} {Short(commit)}... {commit.GetShortMessage()}\n" + (how.HasNoCommit
				? "hint: after resolving the conflicts, mark the corrected paths\nhint: with 'git add <paths>' or 'git rm <paths>'\n"
				: $"hint: After resolving the conflicts, mark them with\nhint: \"git add/rm <pathspec>\", then run\nhint: \"git {name} --continue\".\nhint: You can instead skip this commit with \"git {name} --skip\".\n"
					+ $"hint: To abort and get back to the state before \"git {name}\",\nhint: run \"git {name} --abort\".\n") + mergeHint);
			return 1;
		}
		if (how.HasNoCommit) {
			if (how.IsRevert)
				WriteState(RevertHead, commit.Name() + "\n");
			return 0;
		}
		ObjectId tree = WriteTree();
		if (tree.Equals((object)ours)) {
			if (how.IsRevert)
				File.Delete(InGitFolder(MergeMessage));
			else {
				WriteState(PickHead, commit.Name() + "\n");
				SayError(emptyPick);
			}
			Status(new([]));
			return 1;
		}
		ObjectId id = WriteCommit(tree, [head!], how.IsRevert ? user! : commit.GetAuthorIdent(), user!, message);
		SetReference("HEAD", id, $"{name}: {message.Split('\n')[0]}");
		File.Delete(InGitFolder(MergeMessage));
		PrintNewCommit(ParseCommit(id), ours, hasDate: true);
		return 0;
	}

	const string emptyPick = "The previous cherry-pick is now empty, possibly due to conflict resolution.\nIf you wish to commit it anyway, use:\n\n    git commit --allow-empty\n\nOtherwise, please use 'git cherry-pick --skip'\n";

	/// <summary>The commits as they were given, or those of ranges, the oldest first.</summary>
	List<RevCommit> FindSteps(Arguments arguments, out bool isOne)
	{
		string[] names = [.. arguments.From(0)];
		isOne = false;
		if (!names.Any(name => name.StartsWith('^') || name.Contains(".."))) {
			isOne = names.Length == 1;
			return [.. names.Select(One)];
		}
		using var walk = new RevWalk(repository);
		walk.Sort(RevSort.TOPO);
		walk.Sort(RevSort.REVERSE, true);
		foreach (string name in names) {
			int dots = name.IndexOf("..", StringComparison.Ordinal);
			if (name.Contains("..."))
				throw Fail(128, $"fatal: this git cannot take the two sides of '{name}'");
			if (dots >= 0)
				walk.MarkUninteresting(walk.ParseCommit(One(dots == 0 ? "HEAD" : name[..dots])));
			else if (name.StartsWith('^')) {
				walk.MarkUninteresting(walk.ParseCommit(One(name[1..])));
				continue;
			}
			string last = dots < 0 ? name : name[(dots + 2)..];
			walk.MarkStart(walk.ParseCommit(One(last == "" ? "HEAD" : last)));
		}
		var commits = new List<RevCommit>();
		while (walk.Next() is { } commit)
			commits.Add(ParseCommit(commit));
		return commits;

		RevCommit One(string name) => TryFind(name) is { } id && Peel(Parse(id)) is RevCommit commit ? commit : throw Fail(128, $"fatal: bad revision '{name}'");
	}

	const string Sequencer = "sequencer", SequencerTodo = "sequencer/todo", SequencerSafety = "sequencer/abort-safety";

	/// <summary>One line for each commit that is not done, the one that is being done included.</summary>
	List<RevCommit> ReadSteps(Replay how)
	{
		var steps = new List<RevCommit>();
		foreach (string line in LinesOf(ReadState(SequencerTodo)!).Where(line => line != "" && line[0] != '#')) {
			string[] parts = line.Split(' ', 3);
			if (parts[0] != (how.IsRevert ? "revert" : "pick"))
				throw how.Fail($"error: cannot {how.Name} during a {(how.IsRevert ? "cherry-pick" : "revert")}.");
			steps.Add(FindCommit(parts[1]));
		}
		return steps;
	}

	int PlayAll(List<RevCommit> steps, Replay how)
	{
		for (int i = 0; i < steps.Count; i++) {
			StopIfCancelled();
			WriteState(SequencerTodo, string.Concat(steps.Skip(i).Select(step => $"{(how.IsRevert ? "revert" : "pick")} {Short(step)} {step.GetShortMessage()}\n")));
			WriteState(SequencerSafety, FindHead()!.Name() + "\n");
			if (PlayAgain(steps[i], how) is var code and not 0)
				return code;
		}
		DeleteStates(Sequencer);
		return 0;
	}

	bool ConcludesStep(Replay how, out int code)
	{
		code = 0;
		if (!IsPicking && !IsReverting)
			return false;
		code = Commit(new([]));
		return true;
	}

	void StopIfUnmerged()
	{
		if (FindUnmerged() is not { Length: > 0 } paths)
			return;
		Say(string.Concat(paths.Select(path => $"U\t{path}\n")));
		throw Fail(128, $"error: Committing is not possible because you have unmerged files.\n{unmergedHint}fatal: Exiting because of an unresolved conflict.");
	}

	int ContinueReplay(Replay how)
	{
		bool isSequence = HasState(SequencerTodo);
		if (!isSequence)
			return ConcludesStep(how, out int code) ? code : throw how.Fail("error: no cherry-pick or revert in progress");
		List<RevCommit> steps = ReadSteps(how);
		how.HasNoCommit = how.HasOrigin = false;
		foreach (string line in LinesOf(ReadState("sequencer/opts") ?? "").Select(line => line.Trim())) {
			how.HasNoCommit |= line == "no-commit = true";
			how.HasOrigin |= line == "record-origin = true";
			if (line.StartsWith("mainline = "))
				how.Mainline = int.Parse(line[11..]);
		}
		if (ConcludesStep(how, out int failed) && failed != 0)
			return failed;
		if (!HasState(SequencerTodo)) // It was the last one.
			return 0;
		return PlayAll([.. steps.Skip(1)], how);
	}

	int SkipReplay(Replay how)
	{
		if (!(how.IsRevert ? IsReverting : IsPicking)) {
			if (!HasState(SequencerTodo) || ReadState(SequencerTodo)!.StartsWith("revert ") != how.IsRevert)
				throw how.Fail($"error: no {how.Name} in progress");
			if (ReadState(SequencerSafety) != FindHead()?.Name())
				throw how.Fail($"error: there is nothing to skip\nhint: have you committed already?\nhint: try \"git {how.Name} --continue\"");
		}
		bool isSequence = HasState(SequencerTodo);
		List<RevCommit> steps = isSequence ? ReadSteps(how) : [];
		GoBack(FindHead()!);
		File.Delete(InGitFolder(how.IsRevert ? RevertHead : PickHead)); // The list is still needed.
		File.Delete(InGitFolder(MergeMessage));
		return isSequence ? ContinueReplay(how) : 0;
	}

	int AbortReplay(Replay how)
	{
		if (ReadState("sequencer/head") is not { } start) {
			if (!IsPicking && !IsReverting)
				throw how.Fail("error: no cherry-pick or revert in progress");
			GoBack(FindHead()!);
		} else if (ReadState(SequencerSafety) != FindHead()?.Name())
			SayError("warning: You seem to have moved HEAD. Not rewinding, check your HEAD!\n");
		else
			GoBack(ParseCommit(ObjectId.FromString(start)));
		DeleteStates(Sequencer);
		EndOperation();
		return 0;
	}

	int PlayAgain(Arguments arguments, bool isRevert)
	{
		if (root == null)
			throw Fail(128, "fatal: this operation must be run in a work tree");
		var how = new Replay(isRevert);
		string[] actions = [.. new[] { "--continue", "--skip", "--abort", "--quit" }.Where(option => arguments.Flag(option))];
		how.HasNoCommit = arguments.Flag("-n", "--no-commit");
		how.HasOrigin = !isRevert && arguments.Flag("-x");
		arguments.Flag("--no-edit");
		string? mainline = arguments.Value("-m", "--mainline");
		if (mainline != null && (!int.TryParse(mainline, out how.Mainline) || how.Mainline < 1))
			throw Fail(129, "error: option `mainline' expects a number greater than zero");
		arguments.End();
		string usage = $"usage: git {how.Name} [-n] [-m <parent-number>]{(isRevert ? "" : " [-x]")} <commit>...\n   or: git {how.Name} (--continue | --skip | --abort | --quit)";
		if (actions.Length > 0) {
			string? other = how.HasNoCommit ? "--no-commit" : how.HasOrigin ? "-x" : mainline != null ? "--mainline" : null;
			if (other != null)
				throw Fail(128, $"fatal: {how.Name}: {other} cannot be used with {actions[0]}");
			if (actions.Length > 1 || arguments.Count > 0)
				throw Fail(129, usage);
			switch (actions[0]) {
			case "--continue":
				return ContinueReplay(how);
			case "--skip":
				return SkipReplay(how);
			case "--abort":
				return AbortReplay(how);
			}
			DeleteStates(Sequencer);
			EndOperation();
			return 0;
		}
		if (arguments.Count == 0)
			throw Fail(129, usage);
		List<RevCommit> steps = FindSteps(arguments, out bool isOne);
		if (steps.Count == 0)
			throw how.Fail("error: empty commit set passed");
		if (isOne)
			return PlayAgain(steps[0], how);
		if (HasState(SequencerTodo))
			throw how.Fail($"error: {(ReadState(SequencerTodo)!.StartsWith("revert ") ? "revert" : "cherry-pick")} is already in progress\nhint: try \"git {how.Name} (--continue | --skip | --abort | --quit)\"");
		if (isRevert && arguments.From(0).Any(name => name.Contains("..") || name.StartsWith('^')))
			steps.Reverse(); // The newest first.
		WriteState("sequencer/head", (FindHead() ?? throw how.Fail("error: cannot do this before the first commit")).Name() + "\n");
		string options = (how.HasNoCommit ? "\tno-commit = true\n" : "") + (how.HasOrigin ? "\trecord-origin = true\n" : "") + (how.Mainline > 0 ? $"\tmainline = {how.Mainline}\n" : "");
		if (options != "")
			WriteState("sequencer/opts", "[options]\n" + options);
		return PlayAll(steps, how);
	}

	// ---- rebase

	const string Todo = "rebase-merge/git-rebase-todo", Done = "rebase-merge/done", Detached = "detached HEAD";

	/// <summary>Says what is in the way, if there is something.</summary>
	bool HasChanges(string action)
	{
		List<Item> items = [.. Scan(repository, FindHead()?.GetTree(), true, true).Where(item => !IsModule(item.IndexMode))];
		bool isChanged = items.Any(item => item.IsChanged || item.Sides != null), isStaged = items.Any(item => item.IsStaged || item.Sides != null);
		if (!isChanged && !isStaged)
			return false;
		Say(string.Concat(items.Where(item => item.Sides != null).Select(item => $"{item.Path}: needs merge\n")));
		SayError((isChanged ? $"error: cannot {action}: You have unstaged changes.\n" : "")
			+ (isStaged ? isChanged ? "error: additionally, your index contains uncommitted changes.\n" : $"error: cannot {action}: Your index contains uncommitted changes.\n" : "")
			+ "error: Please commit or stash them.\n");
		return true;
	}

	/// <summary>Where the branch began, if the one that it follows had to be made again since: the newest commit that was in it.</summary>
	RevCommit? FindFork(string upstream, RevCommit head)
	{
		if (FindRef(upstream) is not { } reference || repository.GetRefDatabase().GetReflogReader(reference) is not { } reader)
			return null;
		var seen = new HashSet<ObjectId> { reference.GetObjectId() };
		foreach (ReflogEntry entry in reader.GetReverseEntries()) {
			foreach (ObjectId id in (ObjectId[])[entry.GetNewId(), entry.GetOldId()]) {
				if (!IsZero(id) && repository.GetObjectDatabase().Has(id))
					seen.Add(id);
			}
		}
		int own = Count(seen);
		foreach (ObjectId id in seen) {
			if (IsMerged(id, head) && Count([id]) == own)
				return ParseCommit(id);
		}
		return null;

		int Count(IEnumerable<ObjectId> without)
		{
			using var walk = new RevWalk(repository);
			walk.SetRetainBody(false);
			walk.MarkStart(walk.ParseCommit(head));
			foreach (ObjectId id in without)
				walk.MarkUninteresting(walk.ParseCommit(id));
			int count = 0;
			while (walk.Next() != null)
				count++;
			return count;
		}
	}

	/// <summary>The commits of `of` that `without` has not, merges left out, the oldest first.</summary>
	List<RevCommit> FindOwn(RevCommit of, RevCommit without)
	{
		using var walk = new RevWalk(repository);
		walk.Sort(RevSort.TOPO_KEEP_BRANCH_TOGETHER);
		walk.Sort(RevSort.REVERSE, true);
		walk.MarkStart(walk.ParseCommit(of));
		walk.MarkUninteresting(walk.ParseCommit(without));
		var commits = new List<RevCommit>();
		while (walk.Next() is { } commit) {
			if (commit.GetParentCount() < 2)
				commits.Add(ParseCommit(commit));
		}
		return commits;
	}

	/// <summary>Leaves out commits whose change the other side has too.</summary>
	void DropKnown(List<RevCommit> commits, List<RevCommit> others)
	{
		if (commits.Count == 0 || others.Count == 0)
			return;
		// Only what changes the same files is worth a closer look.
		var known = others.GroupBy(PathsOf).ToDictionary(group => group.Key, group => new Lazy<HashSet<ObjectId>>(() => [.. group.Select(PatchOf)]));
		var dropped = commits.Where(commit => known.TryGetValue(PathsOf(commit), out var patches) && CompareToParent(commit, PathList.All).Count > 0 && patches.Value.Contains(PatchOf(commit))).ToList();
		if (dropped.Count == 0)
			return;
		commits.RemoveAll(dropped.Contains);
		Note(string.Concat(dropped.Select(commit => $"warning: skipped previously applied commit {Short(commit)}\n"))
			+ "hint: use --reapply-cherry-picks to include skipped commits\nhint: Disable this message with \"git config set advice.skippedCherryPicks false\"\n");

		string PathsOf(RevCommit commit) => string.Join('\0', CompareToParent(commit, PathList.All).Select(delta => delta.Kind + delta.New.Path));

		ObjectId PatchOf(RevCommit commit)
		{
			using var formatter = new PatchIdDiffFormatter();
			formatter.SetRepository(repository);
			formatter.Format(commit.GetParentCount() == 0 ? null : ParseCommit(commit.GetParent(0)).GetTree(), commit.GetTree());
			return formatter.GetCalulatedPatchId();
		}
	}

	bool IsLinear(RevCommit from, RevCommit to)
	{
		RevCommit at = to;
		while (!at.Equals(from)) {
			if (at.GetParentCount() != 1)
				return false;
			at = ParseCommit(at.GetParent(0));
		}
		return true;
	}

	/// <summary>Null if there is none, or more than one.</summary>
	RevCommit? FindBase(RevCommit one, RevCommit two)
	{
		using var walk = new RevWalk(repository);
		walk.SetRevFilter(NGit.Revwalk.Filter.RevFilter.MERGE_BASE);
		walk.MarkStart(walk.ParseCommit(one));
		walk.MarkStart(walk.ParseCommit(two));
		return walk.Next() is { } found && walk.Next() == null ? ParseCommit(found) : null;
	}

	/// <param name="limit">Commits from here on are made again.</param>
	/// <param name="branch">What is rebased, if it is not what is checked out.</param>
	int Rebase(RevCommit limit, RevCommit onto, string ontoName, string? branch, bool stashes, string action = "rebase")
	{
		string? headName = HeadName;
		RevCommit head = FindHead() ?? throw Fail(128, "fatal: there is no commit to rebase yet");
		if (branch != null) {
			headName = FindBranch(branch)?.GetName();
			head = headName != null ? ParseCommit(FindRef(headName)!.GetObjectId()) : TryFind(branch) != null ? FindCommit(branch) : throw Fail(128, $"fatal: no such branch/commit '{branch}'");
		}
		FindUser(); // Before anything changes.
		string? stash = null;
		if (stashes && MakeAutoStash() is { } made) {
			stash = made.Name();
			Say($"Created autostash: {Short(made)}\n");
			ForceOut(FindHead()!.GetTree());
		} else if (HasChanges(action == "rebase" ? "rebase" : "pull with rebase"))
			return 1;

		try {
			return Rebase(limit, onto, ontoName, branch, headName, head, stash, action);
		} catch when (stash != null && !HasState("rebase-merge/autostash")) {
			SetReference(Stashed, ObjectId.FromString(stash), "autostash"); // Nothing else knows it.
			throw;
		}
	}

	int Rebase(RevCommit limit, RevCommit onto, string ontoName, string? branch, string? headName, RevCommit head, string? stash, string action)
	{
		string shown = headName != null ? $"Current branch {NameOfHead(headName)}" : "HEAD";
		if (FindBase(onto, head)?.Equals(onto) == true && FindBase(limit, head)?.Equals(onto) == true && IsLinear(onto, head)) {
			if (branch != null && (headName != HeadName || !head.Equals(FindHead()))) {
				CheckOutCommit(head);
				MoveHead(headName == null ? null : NameOfHead(headName), headName == null ? head : null, branch);
			}
			if (!isQuiet)
				Say($"{shown} is up to date.\n");
			TakeAutoStash(stash);
			return 0;
		}

		List<RevCommit> steps = FindOwn(head, limit);
		DropKnown(steps, FindOwn(limit, head));
		string list = string.Concat(steps.Select(step => $"pick {step.Name()} # {step.GetShortMessage()}\n"));
		var done = new StringBuilder();
		RevCommit start = onto;
		while (steps.Count > 0 && steps[0].GetParentCount() == 1 && steps[0].GetParent(0).Equals(start)) { // It is there already.
			start = steps[0];
			done.Append($"pick {start.Name()} # {start.GetShortMessage()}\n");
			steps.RemoveAt(0);
		}
		try {
			ObjectId from = FindHead()!.GetTree();
			CheckOut(from, start.GetTree(), () => TellWhatIsInTheWay(from, [.. CompareTrees(from, start.GetTree()).Select(delta => delta.New.Path)], "checkout", "switch branches"));
		} catch (CommandException e) {
			SayError($"{e.Message}\nerror: could not detach HEAD\n");
			TakeAutoStash(stash);
			return 1;
		}
		if (stash != null)
			WriteState("rebase-merge/autostash", stash + "\n");
		repository.WriteOrigHead(head);
		foreach (var (name, text) in ((string, string)[])[("head-name", (headName ?? Detached) + "\n"), ("onto", onto.Name() + "\n"), ("orig-head", head.Name() + "\n"), ("interactive", ""), ("drop_redundant_commits", ""),
			("no-reschedule-failed-exec", ""), ("git-rebase-todo.backup", list), ("end", LinesOf(list).Count() + "\n"), ("msgnum", LinesOf(done.ToString()).Count() + "\n")])
			WriteState("rebase-merge/" + name, text);
		if (isQuiet)
			WriteState("rebase-merge/quiet", "");
		WriteState(Done, done.ToString());
		WriteState(Todo, list[done.Length..]);
		SetReference("HEAD", start, $"{action} (start): checkout {ontoName}", detaches: true);
		return GoOn(action);
	}

	List<string> ReadTodo(string name) => [.. LinesOf(ReadState(name) ?? "").Where(line => line.Trim() != "" && line[0] != '#')];

	/// <summary>Makes the commits that are left, up to a conflict.</summary>
	int GoOn(string action = "rebase")
	{
		isQuiet |= HasState("rebase-merge/quiet");
		PersonIdent user = FindUser();
		for (List<string> todo = ReadTodo(Todo); todo.Count > 0; todo.RemoveAt(0)) {
			StopIfCancelled();
			string[] parts = todo[0].Split(' ', 3);
			if (parts[0] is not ("pick" or "p" or "drop" or "d" or "noop"))
				throw Fail(1, $"error: this git knows only pick and drop in a rebase, not '{parts[0]}'");
			RevCommit? commit = parts[0][0] == 'p' && parts.Length > 1 ? FindCommit(parts[1]) : null;
			RevCommit head = FindHead()!;
			int number = ReadTodo(Done).Count + 1;
			ProgressNote($"Rebasing ({number}/{number + todo.Count - 1})\r");
			if (commit == null || commit.GetParentCount() == 1 && commit.GetParent(0).Equals(head)) {
				if (commit != null) {
					CheckOutCommit(commit);
					SetReference("HEAD", commit, $"{action} (pick): {commit.GetShortMessage()}", detaches: true);
				}
				MarkAsDone();
				continue;
			}
			List<Conflict> conflicts;
			try {
				conflicts = PutChange(commit, false, 0, head.GetTree());
			} catch (CommandException e) when (e.Code == 1) {
				throw Fail(1, e.Message + "\nhint: Could not execute the todo command\nhint:\nhint:     " + todo[0] + "\nhint:\nhint: It has been rescheduled; To edit the command before continuing, please\nhint: edit the todo list first:\nhint:\nhint:     git rebase --edit-todo\nhint:     git rebase --continue\n");
			}
			MarkAsDone();
			if (conflicts.Count > 0) {
				string message = commit.GetFullMessage() + ListConflicts(conflicts);
				PersonIdent author = commit.GetAuthorIdent();
				string date = Encoding.UTF8.GetString(commit.GetRawBuffer()).Split('\n').First(line => line.StartsWith("author "));
				WriteState(MergeMessage, message);
				WriteState(RebaseHead, commit.Name() + "\n");
				WriteState("rebase-merge/message", message);
				WriteState("rebase-merge/stopped-sha", commit.Name() + "\n");
				WriteState("rebase-merge/author-script", $"GIT_AUTHOR_NAME={InQuotes(author.GetName())}\nGIT_AUTHOR_EMAIL={InQuotes(author.GetEmailAddress())}\nGIT_AUTHOR_DATE='@{date[(date.LastIndexOf('>') + 2)..]}'\n");
				SayError($"error: could not apply {Short(commit)}... {commit.GetShortMessage()}\nhint: Resolve all conflicts manually, mark them as resolved with\nhint: \"git add/rm <conflicted_files>\", then run \"git rebase --continue\".\n"
					+ "hint: You can instead skip this commit: run \"git rebase --skip\".\nhint: To abort and get back to the state before \"git rebase\", run \"git rebase --abort\".\n" + mergeHint
					+ $"Could not apply {Short(commit)}... # {commit.GetShortMessage()}\n");
				return 1;
			}
			ObjectId tree = WriteTree();
			if (tree.Equals((object)head.GetTree()) && !commit.GetTree().Equals((object)TreeOfParent(commit, 0))) {
				Note($"dropping {commit.Name()} {commit.GetShortMessage()} -- patch contents already upstream\n");
				continue;
			}
			SetReference("HEAD", WriteCommit(tree, [head], commit.GetAuthorIdent(), user, commit.GetFullMessage()), $"{action} (pick): {commit.GetShortMessage()}", detaches: true);

			void MarkAsDone()
			{
				WriteState(Done, string.Concat(ReadTodo(Done).Append(todo[0]).Select(line => line + "\n")));
				WriteState(Todo, string.Concat(todo.Skip(1).Select(line => line + "\n")));
				WriteState("rebase-merge/msgnum", number + "\n");
			}
		}

		RevCommit last = FindHead()!;
		string name = ReadState("rebase-merge/head-name")!;
		if (name != Detached) {
			if (FindRef(name)?.GetObjectId().Name() != ReadState("rebase-merge/orig-head"))
				throw Fail(1, $"error: cannot change '{name}': it is no longer where it was when the rebase began");
			SetReference(name, last, $"{action} (finish): {name} onto {ReadState("rebase-merge/onto")}");
			LinkHead(name, $"{action} (finish): returning to {name}");
		}
		string? stash = ReadState("rebase-merge/autostash");
		TakeAutoStash(stash);
		if (isTerminal && !isQuiet)
			SayError("\r\x1b[K");
		Note($"Successfully rebased and updated {name}.\n");
		EndRebase();
		return 0;
	}

	/// <summary>Such a line is written again and again.</summary>
	void ProgressNote(string text) => Note((isTerminal ? "\r\x1b[K" : "") + text);

	static string InQuotes(string text) => $"'{text.Replace("'", "'\\''")}'";

	void LinkHead(string name, string message)
	{
		RefUpdate update = repository.UpdateRef("HEAD");
		update.SetRefLogMessage(message, false);
		Check(update.Link(name), "HEAD");
	}

	void EndRebase()
	{
		DeleteStates("rebase-merge");
		File.Delete(InGitFolder(RebaseHead));
		EndOperation();
	}

	/// <summary>Puts all changes of files that git knows into a commit, which nothing has yet. Null if there are none.</summary>
	ObjectId? MakeAutoStash()
	{
		RevCommit head = FindHead()!;
		if (FindUnmerged().Length > 0)
			return null; // The check for changes says it.
		List<Item> items = Scan(repository, head.GetTree(), true, true);
		return items.Any(item => item.IsStaged || item.IsChanged) ? MakeStash(head, "autostash", items, []).Commit : null;
	}

	void TakeAutoStash(string? id)
	{
		if (id == null)
			return;
		RevCommit stash = ParseCommit(ObjectId.FromString(id));
		int code;
		isMuted = true;
		try {
			code = ApplyEntry(stash, false);
		} finally {
			isMuted = false;
		}
		if (code == 0) {
			SayError("Applied autostash.\n");
			return;
		}
		SetReference(Stashed, stash, "autostash");
		SayError("Your local changes are stashed, however applying them\nresulted in conflicts.  You can either resolve the conflicts\nand then discard the stash with \"git stash drop\", or, if you\ndo not want to resolve them now, run \"git reset --hard\" and\napply the local changes later by running \"git stash pop\".\n");
	}

	int ContinueRebase()
	{
		List<Item> open = [.. Scan(repository, null, false, true).Where(item => (item.IsChanged || item.Sides != null) && !IsModule(item.IndexMode))];
		if (open.Count > 0) {
			Say(string.Concat(open.Where(item => item.Sides != null).Select(item => $"{item.Path}: needs merge\n")) + "You must edit all merge conflicts and then\nmark them as resolved using git add\n");
			return 1;
		}
		RevCommit head = FindHead()!;
		ObjectId tree = WriteTree();
		if (!tree.Equals((object)head.GetTree())) {
			RevCommit stopped = FindState("rebase-merge/stopped-sha") ?? throw Fail(1, "error: you have staged changes in your working tree. Commit them first.");
			string message = Clean(ReadState("rebase-merge/message") ?? stopped.GetFullMessage(), hasComments: true);
			ObjectId id = WriteCommit(tree, [head], stopped.GetAuthorIdent(), FindUser(), message);
			SetReference("HEAD", id, $"rebase (continue): {message.Split('\n')[0]}", detaches: true);
			PrintNewCommit(ParseCommit(id), head.GetTree(), hasDate: false);
		}
		EndStep();
		return GoOn();
	}

	/// <summary>The commit that had a conflict is made, or left out.</summary>
	void EndStep()
	{
		foreach (string name in (string[])["message", "stopped-sha", "author-script"])
			File.Delete(InGitFolder("rebase-merge/" + name));
		File.Delete(InGitFolder(RebaseHead));
		EndOperation();
	}

	int AbortRebase()
	{
		RevCommit before = ParseCommit(ObjectId.FromString(ReadState("rebase-merge/orig-head")!));
		string name = ReadState("rebase-merge/head-name")!;
		ForceOut(before.GetTree());
		if (name == Detached)
			SetReference("HEAD", before, $"rebase (abort): returning to {before.Name()}", detaches: true);
		else
			LinkHead(name, $"rebase (abort): returning to {name}");
		TakeAutoStash(ReadState("rebase-merge/autostash"));
		EndRebase();
		return 0;
	}

	int Rebase(Arguments arguments)
	{
		if (root == null)
			throw Fail(128, "fatal: this operation must be run in a work tree");
		string[] actions = [.. new[] { "--continue", "--skip", "--abort", "--quit" }.Where(option => arguments.Flag(option))];
		if (arguments.Flag("-i", "--interactive", "--edit-todo"))
			throw Fail(1, "error: the built-in git cannot do this: it has no editor for the list of commits.");
		bool stashes = arguments.Flag("--autostash") | (repository.GetConfig().GetBoolean("rebase", "autostash", false) && !arguments.Flag("--no-autostash"));
		arguments.Flag("--no-autostash");
		string? ontoName = arguments.Value("--onto");
		arguments.End();
		if (actions.Length > 0) {
			if (actions.Length > 1 || arguments.Count > 0)
				throw Fail(129, "usage: git rebase (--continue | --skip | --abort | --quit)");
			if (!IsRebasing)
				throw Fail(128, "fatal: no rebase in progress");
			switch (actions[0]) {
			case "--continue":
				return ContinueRebase();
			case "--skip":
				ForceOut(FindHead()!.GetTree());
				EndStep();
				return GoOn();
			case "--abort":
				return AbortRebase();
			}
			if (ReadState("rebase-merge/autostash") is { } stash) {
				SetReference(Stashed, ObjectId.FromString(stash), "autostash");
				SayError("Autostash exists; creating a new stash entry.\nYour changes are safe in the stash.\nYou can run \"git stash pop\" or \"git stash drop\" at any time.\n");
			}
			EndRebase();
			return 0;
		}
		if (IsRebasing)
			throw Fail(128, "fatal: It seems that there is already a rebase-merge directory, and\nI wonder if you are in the middle of another rebase.  If that is the\ncase, please try\n\tgit rebase (--continue | --abort | --skip)\n"
				+ "If that is not the case, please\n\trm -fr \".git/rebase-merge\"\nand run me again.  I am stopping in case you still have something\nvaluable there.\n");
		if (arguments.Count > 2)
			throw Fail(129, "usage: git rebase [--autostash] [--onto <newbase>] [<upstream> [<branch>]]\n   or: git rebase (--continue | --skip | --abort | --quit)");
		string name;
		RevCommit? fork = null;
		if (arguments.Count > 0)
			name = arguments[0];
		else {
			string current = HeadName ?? throw Fail(1, "You are not currently on a branch.\nPlease specify which branch you want to rebase against.\nSee git-rebase(1) for details.\n\n    git rebase '<branch>'\n");
			name = FindUpstream(current) is var (upstream, id) && id != null ? upstream : throw Fail(1,
				$"There is no tracking information for the current branch.\nPlease specify which branch you want to rebase against.\nSee git-rebase(1) for details.\n\n    git rebase '<branch>'\n\n"
				+ $"If you wish to set tracking information for this branch you can do so with:\n\n    git branch --set-upstream-to=<remote>/<branch> {NameOfHead(current)}\n");
			if (FindHead() is { } head)
				fork = FindFork(name, head);
		}
		RevCommit limit = TryFind(name) is { } found && Peel(Parse(found)) is RevCommit commit ? commit : throw Fail(128, $"fatal: invalid upstream '{name}'");
		RevCommit onto = ontoName == null ? limit : TryFind(ontoName) is { } base_ && Peel(Parse(base_)) is RevCommit wanted ? wanted : throw Fail(128, $"fatal: Does not point to a valid commit '{ontoName}'");
		return Rebase(fork ?? limit, onto, ontoName ?? name, arguments.Count > 1 ? arguments[1] : null, stashes);
	}

	/// <summary>The long form of status during these operations.</summary>
	void PrintReplayState(bool hasConflicts)
	{
		if (IsRebasing) {
			string onto = $"'{ReadState("rebase-merge/onto")![..7]}'", name = ReadState("rebase-merge/head-name")!;
			string what = name == Detached ? "rebasing" : $"rebasing branch '{NameOfHead(name)}' on {onto}";
			if (hasConflicts)
				Say($"You are currently {what}.\n  (fix conflicts and then run \"git rebase --continue\")\n  (use \"git rebase --skip\" to skip this patch)\n  (use \"git rebase --abort\" to check out the original branch)\n\n");
			else if (HasState(MergeMessage))
				Say($"You are currently {what}.\n  (all conflicts fixed: run \"git rebase --continue\")\n\n");
			else
				Say($"You are currently editing a commit{(name == Detached ? " during a rebase" : " while " + what)}.\n  (use \"git commit --amend\" to amend the current commit)\n  (use \"git rebase --continue\" once you are satisfied with your changes)\n\n");
		}
		foreach (bool isRevert in (bool[])[false, true]) {
			RevCommit? commit = FindState(isRevert ? RevertHead : PickHead);
			bool isBetween = commit == null && !IsPicking && !IsReverting && ReadState(SequencerTodo) is { } todo && todo.StartsWith("revert ") == isRevert;
			if (commit == null && !isBetween)
				continue;
			string name = isRevert ? "revert" : "cherry-pick";
			Say((isBetween ? $"{(isRevert ? "Revert" : "Cherry-pick")} currently in progress.\n" : $"You are currently {(isRevert ? "reverting" : "cherry-picking")} commit {Short(commit!)}.\n")
				+ (hasConflicts ? $"  (fix conflicts and run \"git {name} --continue\")\n" : isBetween ? $"  (run \"git {name} --continue\" to continue)\n" : $"  (all conflicts fixed: run \"git {name} --continue\")\n")
				+ $"  (use \"git {name} --skip\" to skip this patch)\n  (use \"git {name} --abort\" to cancel the {name} operation)\n\n");
		}
	}

	/// <summary>Instead of the branch: what is done and what is left.</summary>
	void PrintRebaseSteps()
	{
		List<string> done = ReadTodo(Done), todo = ReadTodo(Todo);
		Say($"{Color(Red)}interactive rebase in progress; onto {Plain}{ReadState("rebase-merge/onto")![..7]}\n");
		if (done.Count == 0)
			Say("No commands done.\n");
		else {
			Say($"Last command{(done.Count == 1 ? "" : "s")} done ({Plural(done.Count, "command")} done):\n" + string.Concat(done.TakeLast(2).Select(ToLine)));
			if (done.Count > 2)
				Say("  (see more in file .git/rebase-merge/done)\n");
		}
		if (todo.Count == 0)
			Say("No commands remaining.\n");
		else
			Say($"Next command{(todo.Count == 1 ? "" : "s")} to do ({todo.Count} remaining command{(todo.Count == 1 ? "" : "s")}):\n" + string.Concat(todo.Take(2).Select(ToLine)) + "  (use \"git rebase --edit-todo\" to view and edit)\n");

		static string ToLine(string line)
		{
			string[] parts = line.Split(' ', 3);
			if (parts.Length > 1 && parts[1].Length == 40)
				parts[1] = parts[1][..7];
			return $"   {string.Join(' ', parts)}\n";
		}
	}
}
