using System.Text;
using NGit;
using NGit.Dircache;
using NGit.Revwalk;
using NGit.Storage.File;

namespace LeXtudio.EmbeddedGit;

/// <summary>The commands for the index, commits and branches.</summary>
partial class Command
{
	/// <summary>--pathspec-from-file</summary>
	void TakeInputPaths(Arguments arguments)
	{
		string? from = arguments.Value("--pathspec-from-file");
		bool isZ = arguments.Flag("--pathspec-file-nul");
		if (from == null)
			return;
		if (arguments.Separator < arguments.Count)
			throw Fail(128, "fatal: '--pathspec-from-file' and pathspec arguments cannot be used together");
		string[] paths = [.. ReadText(from).Split(isZ ? '\0' : '\n').Select(path => isZ ? path : path.TrimEnd('\r')).Where(path => path != "")];
		if (paths.Length == 0)
			throw Fail(128, "fatal: No pathspec was given.");
		arguments.AddPaths(paths);
	}

	int Add(Arguments arguments)
	{
		bool all = arguments.Flag("-A", "--all"), update = arguments.Flag("-u", "--update"), intent = arguments.Flag("-N", "--intent-to-add"), force = arguments.Flag("-f", "--force");
		TakeInputPaths(arguments);
		arguments.End();
		if (arguments.Count == 0 && !all && !update) {
			SayError("Nothing specified, nothing added.\n");
			return 0;
		}
		DirCache index = repository.ReadDirCache();
		var tracked = Entries(index).Select(entry => entry.GetPathString()).ToHashSet();
		var given = new List<string>();
		var intended = new List<string>();
		foreach (string value in arguments.From(0)) {
			string path = ToRepositoryPath(value), full = ToFullPath(value);
			if (Exists(full) && path != "" && !force && !tracked.Contains(path) && index.GetEntriesWithin(path).Length == 0 && IsIgnored(path))
				throw Fail(1, $"The following paths are ignored by one of your .gitignore files:\n{path}");
			if (intent && File.Exists(full))
				intended.Add(path);
			else
				given.Add(path);
		}
		if (intended.Count > 0)
			EditIndex(entries => entries.Concat(intended.Where(path => !tracked.Contains(path)).Distinct().Select(DirCacheEntry.CreateIntentToAdd)));
		if (given.Count == 0 && intended.Count > 0)
			return 0;
		PathList paths = given.Contains("") ? PathList.All : new([.. given], !isLiteral);
		List<Item> items = Scan(repository, null, false, true, paths, update ? Unknown.None : Unknown.Files, force);
		foreach (var (value, path) in arguments.From(0).Select(value => (value, ToRepositoryPath(value)))) {
			if (path == "" || intended.Contains(path) || Exists(ToFullPath(value)))
				continue;
			var one = new PathList([path], !isLiteral);
			if (!items.Any(item => one.Includes(item.Path)) && !tracked.Any(one.Includes))
				throw Fail(128, $"fatal: pathspec '{value}' did not match any files");
		}
		Stage([.. items.Where(item => item.IsUnknown || item.IsIgnored || item.IsChanged || item.Sides != null).Select(item => item.Path.TrimEnd('/'))]);
		return 0;
	}

	bool IsIgnored(string path)
	{
		using var walk = new NGit.Treewalk.TreeWalk(repository);
		walk.AddTree(new NGit.Treewalk.FileTreeIterator(repository));
		walk.SetFilter(NGit.Treewalk.Filter.PathFilter.Create(path));
		while (walk.Next()) {
			var at = walk.GetTree<NGit.Treewalk.WorkingTreeIterator>(0, typeof(NGit.Treewalk.WorkingTreeIterator));
			if (at.IsEntryIgnored())
				return true;
			if (walk.GetPathString() == path)
				return false;
			if (walk.IsSubtree())
				walk.EnterSubtree();
		}
		return false;
	}

	int Remove(Arguments arguments)
	{
		bool cached = arguments.Flag("--cached"), recursive = arguments.Flag("-r"), force = arguments.Flag("-f", "--force");
		TakeInputPaths(arguments);
		arguments.End();
		if (arguments.Count == 0)
			throw Fail(128, "fatal: No pathspec was given. Which files should I remove?");
		var removed = new List<string>();
		string[] tracked = [.. Entries(repository.ReadDirCache()).Select(entry => entry.GetPathString()).Distinct()];
		foreach (string value in arguments.From(0)) {
			string path = ToRepositoryPath(value);
			string[] found = [.. tracked.Where(name => path == "" || PathList.IsAt(name, path))];
			if (found.Length == 0)
				throw Fail(128, $"fatal: pathspec '{value}' did not match any files");
			if (!recursive && found.Any(name => name != path))
				throw Fail(128, $"fatal: not removing '{value}' recursively without -r");
			removed.AddRange(found.Except(removed));
		}
		if (!force && !cached) {
			var wanted = removed.ToHashSet();
			foreach (Item item in Scan(repository, FindHead()?.GetTree(), true, true, new([.. removed], false)).Where(item => wanted.Contains(item.Path) && item.Sides == null)) {
				if (item.IsChanged && item.FileMode != 0)
					throw Fail(1, $"error: the following file has local modifications:\n    {item.Path}\n(use --cached to keep the file, or -f to force removal)");
				if (item.IsStaged && item.IndexMode != 0)
					throw Fail(1, $"error: the following file has changes staged in the index:\n    {item.Path}\n(use --cached to keep the file, or -f to force removal)");
			}
		}
		var gone = removed.ToHashSet();
		EditIndex(entries => entries.Where(entry => !gone.Contains(entry.GetPathString())));
		foreach (string path in removed) {
			if (!isQuiet)
				Say($"rm '{path}'\n");
			if (cached)
				continue;
			if (!Directory.Exists(root + path) || new FileInfo(root + path).LinkTarget != null)
				File.Delete(root + path);
			DeleteEmptyFolders(path);
		}
		return 0;
	}

	/// <summary>A merge, or whatever else was going on, is over. Of several commits only the one that was being made is.</summary>
	void EndOperation()
	{
		if ((IsPicking || IsReverting) && ReadState(SequencerTodo) is { } todo && !todo.Contains('\n'))
			DeleteStates(Sequencer);
		foreach (string name in (string[])["MERGE_HEAD", "MERGE_MODE", "MERGE_MSG", "SQUASH_MSG", "CHERRY_PICK_HEAD", "REVERT_HEAD"])
			File.Delete(InGitFolder(name));
	}

	int Reset(Arguments arguments)
	{
		bool soft = arguments.Flag("--soft"), hard = arguments.Flag("--hard");
		arguments.Flag("--mixed");
		TakeInputPaths(arguments);
		int separator = arguments.End(), first = separator != 0 && arguments.Count > 0 && (separator > 0 || TryFind(arguments[0]) != null) ? 1 : 0;
		string revision = first > 0 ? arguments[0] : "HEAD";
		RevCommit? head = FindHead();
		if (first < arguments.Count) {
			if (soft || hard)
				throw Fail(128, $"fatal: Cannot do {(soft ? "soft" : "hard")} reset with paths.");
			ResetIndex(first == 0 && head == null ? null : FindCommit(revision).GetTree(), ToPaths(arguments, first, hasPatterns: true));
			SayWhatIsUnstaged();
			return 0;
		}
		if (head == null) { // Before the first commit there is only the index.
			if (!soft)
				ResetIndex(null, PathList.All);
			return 0;
		}
		RevCommit target = FindCommit(revision);
		if (soft && IsMerging)
			throw Fail(128, "fatal: Cannot do a soft reset in the middle of a merge.");
		if (hard)
			ForceOut(target.GetTree());
		else if (!soft)
			ResetIndex(target.GetTree(), PathList.All);
		repository.WriteOrigHead(head);
		SetReference("HEAD", target, $"reset: moving to {revision}");
		if (!soft)
			EndOperation();
		if (hard && !isQuiet)
			Say($"HEAD is now at {Short(target)} {target.GetShortMessage()}\n");
		else if (!hard && !soft)
			SayWhatIsUnstaged();
		return 0;

		void SayWhatIsUnstaged()
		{
			if (isQuiet || CompareFiles(null, false, PathList.All) is not { Count: > 0 } changed)
				return;
			Say("Unstaged changes after reset:\n");
			Print(changed, new() { HasKinds = true });
		}
	}

	/// <summary>The files as a commit has them, or the index if there is none.</summary>
	/// <summary>Gives the count of the files that were another way before.</summary>
	int CheckOutPaths(string? revision, PathList paths, bool toIndex, bool toFiles)
	{
		if (toIndex && !toFiles) {
			ResetIndex(revision != null || FindHead() != null ? FindCommit(revision ?? "HEAD").GetTree() : null, paths);
			return 0;
		}
		DirCache index = repository.ReadDirCache();
		List<DirCacheEntry> entries;
		if (revision != null)
			entries = [.. FilesOf(ToTree(FindObject(revision), revision), paths).Select(file => NewEntry(file.Path, file.Mode, file.Id))];
		else
			entries = [.. Entries(index).Where(entry => paths.Includes(entry.GetPathString()) && !entry.IsIntentToAdd())];
		if (paths.Missing.FirstOrDefault() is { } missing)
			throw Fail(1, $"error: pathspec '{missing}' did not match any file(s) known to git");
		if (revision == null && entries.FirstOrDefault(entry => entry.GetStage() != 0) is { } conflict)
			throw Fail(1, $"error: path '{conflict.GetPathString()}' is unmerged");
		if (revision == null) { // Only what has changed.
			var changed = Scan(repository, null, false, true, paths).Select(item => item.Path).ToHashSet();
			entries.RemoveAll(entry => !changed.Contains(entry.GetPathString()));
		}
		int count = revision == null ? entries.Count : CompareFiles(ToTree(FindObject(revision), revision), true, paths).Count(delta => delta.Old.Mode != 0);
		WriteFiles(entries);
		if (revision == null || toIndex)
			PutEntries(entries);
		return count;
	}

	/// <summary>These instead of what the index has at their paths.</summary>
	void PutEntries(IReadOnlyCollection<DirCacheEntry> entries)
	{
		var paths = entries.Select(entry => entry.GetPathString()).ToHashSet();
		if (paths.Count > 0)
			EditIndex(all => all.Where(entry => !paths.Contains(entry.GetPathString())).Concat(entries));
	}

	int Restore(Arguments arguments)
	{
		bool staged = arguments.Flag("--staged", "-S"), files = arguments.Flag("--worktree", "-W");
		string? source = arguments.Value("--source", "-s");
		arguments.End();
		if (arguments.Count == 0)
			throw Fail(128, "fatal: you must specify path(s) to restore");
		CheckOutPaths(source == null && staged && files ? "HEAD" : source, ToPaths(arguments, 0, hasPatterns: true), staged, files || !staged);
		return 0;
	}

	/// <summary>Files in conflict as one side has them. The conflict stays.</summary>
	int TakeSide(PathList paths, bool isOurs)
	{
		var entries = new List<DirCacheEntry>();
		foreach (var sides in Entries(repository.ReadDirCache()).Where(entry => paths.Includes(entry.GetPathString())).GroupBy(entry => entry.GetPathString())) {
			if (sides.First().GetStage() == 0)
				entries.Add(sides.First());
			else
				entries.Add(sides.FirstOrDefault(entry => entry.GetStage() == (isOurs ? 2 : 3)) ?? throw Fail(1, $"error: path '{sides.Key}' does not have {(isOurs ? "our" : "their")} version"));
		}
		WriteFiles(entries);
		return entries.Count;
	}

	// ---- Commits

	/// <summary>The tree of the index, without files that are only intended.</summary>
	ObjectId WriteTree()
	{
		DirCache index = repository.ReadDirCache();
		if (Entries(index).Any(entry => entry.IsIntentToAdd()))
			SetEntries(index, [.. Entries(index).Where(entry => !entry.IsIntentToAdd())]);
		using ObjectInserter inserter = repository.NewObjectInserter();
		ObjectId tree = index.WriteTree(inserter);
		inserter.Flush();
		return tree;
	}

	ObjectId WriteCommit(ObjectId tree, IEnumerable<ObjectId> parents, PersonIdent author, PersonIdent committer, string message)
	{
		var commit = new CommitBuilder();
		commit.SetTreeId(tree);
		commit.SetParentIds([.. parents]);
		commit.SetAuthor(author);
		commit.SetCommitter(committer);
		commit.SetMessage(message);
		using ObjectInserter inserter = repository.NewObjectInserter();
		ObjectId id = inserter.Insert(commit);
		inserter.Flush();
		return id;
	}

	int Commit(Arguments arguments)
	{
		bool all = arguments.Flag("-a", "--all"), amend = arguments.Flag("--amend"), empty = arguments.Flag("--allow-empty");
		arguments.Flag("--no-edit");
		string? message = TakeMessage(arguments);
		arguments.End();
		if (arguments.Count > 0)
			throw Fail(129, "error: this git commits what is staged, not single paths: use git add first");
		RevCommit? head = FindHead();
		if (amend && head == null)
			throw Fail(128, "fatal: You have nothing to amend.");
		if (amend && IsMerging)
			throw Fail(128, "fatal: You are in the middle of a merge -- cannot amend.");
		if (amend && IsPicking)
			throw Fail(128, "fatal: You are in the middle of a cherry-pick -- cannot amend.");
		if (all)
			Stage([.. Scan(repository, null, false, true).Where(item => item.IsChanged || item.Sides != null).Select(item => item.Path)]);
		StopIfUnmerged();

		RevCommit? picked = amend ? null : FindState(PickHead);
		var parents = new List<ObjectId>();
		if (amend)
			parents.AddRange(head!.GetParents());
		else {
			if (head != null)
				parents.Add(head);
			if (IsMerging)
				parents.AddRange(repository.ReadMergeHeads());
		}
		bool isMerge = !amend && parents.Count > 1;
		message ??= amend ? head!.GetFullMessage() : ReadState(MergeMessage);
		message ??= repository.ReadSquashCommitMsg() ?? throw Fail(1, "error: there is no editor for the message: use git commit -m \"...\"");
		message = Clean(message, hasComments: true);
		if (message == "")
			throw Fail(1, "Aborting commit due to empty commit message.");
		ObjectId tree = WriteTree();
		if (!amend && !empty && !isMerge && (head != null ? tree.Equals((object)head.GetTree()) : !FilesOf(tree).Any())) {
			if (picked != null)
				SayError(emptyPick);
			Status(new([]));
			return 1;
		}
		PersonIdent user = FindUser();
		ObjectId id = WriteCommit(tree, parents, amend ? head!.GetAuthorIdent() : picked?.GetAuthorIdent() ?? user, user, message);
		string subject = message.Split('\n')[0];
		SetReference("HEAD", id, $"commit{(amend ? " (amend)" : isMerge ? " (merge)" : picked != null ? " (cherry-pick)" : head == null ? " (initial)" : "")}: {subject}");
		EndOperation();
		PrintNewCommit(ParseCommit(id), (amend ? parents.Count > 0 ? ParseCommit(parents[0]) : null : head)?.GetTree(), hasDate: amend || picked != null);
		return 0;
	}

	// ---- Branches

	bool IsMerged(ObjectId commit, ObjectId into)
	{
		using var walk = new RevWalk(repository);
		return walk.IsMergedInto(walk.ParseCommit(commit), walk.ParseCommit(into));
	}

	/// <summary>Lets a branch follow another one, given as "origin/main".</summary>
	void SetUpstream(string branch, string remote, string name)
	{
		StoredConfig config = repository.GetConfig();
		config.SetString("branch", branch, "remote", remote);
		config.SetString("branch", branch, "merge", "refs/heads/" + name);
		config.Save();
	}

	/// <summary>"origin" and "main" of refs/remotes/origin/main, by the settings of the remotes.</summary>
	(string Remote, string Name)? SplitRemoteBranch(string full)
	{
		foreach (NGit.Transport.RemoteConfig remote in NGit.Transport.RemoteConfig.GetAllRemoteConfigs(repository.GetConfig())) {
			foreach (NGit.Transport.RefSpec spec in remote.GetFetchRefSpecs()) {
				if (spec.GetDestination() != null && spec.MatchDestination(full) && (spec.IsWildcard() ? spec.ExpandFromDestination(full) : spec).GetSource() is { } source && source.StartsWith("refs/heads/"))
					return (remote.GetName(), source[11..]);
			}
		}
		return null;
	}

	void CreateBranch(string name, ObjectId commit, bool force, string message)
	{
		if (!NGit.Repository.IsValidRefName("refs/heads/" + name) || name.StartsWith('-') || name == "HEAD")
			throw Fail(128, $"fatal: '{name}' is not a valid branch name");
		if (FindBranch(name) != null && !force)
			throw Fail(128, $"fatal: a branch named '{name}' already exists");
		if (force && HeadName == "refs/heads/" + name)
			throw Fail(128, $"fatal: cannot force update the branch '{name}' used by worktree at '{root?[..^1]}'");
		SetReference("refs/heads/" + name, commit, message);
	}

	int Branch(Arguments arguments)
	{
		bool remotes = arguments.Flag("-r", "--remotes"), all = arguments.Flag("-a", "--all"), verbose = arguments.Flag("-v"), force = arguments.Flag("-f", "--force");
		if (arguments.Flag("--show-current")) {
			if (HeadName is { } current)
				Say(NameOfHead(current) + "\n");
			return 0;
		}
		bool forceDelete = arguments.Flag("-D"), isDelete = arguments.Flag("-d", "--delete") | forceDelete, isMove = arguments.Flag("-m", "--move");
		arguments.Flag("--list", "--no-track"); // Only checkout and switch let a new branch follow another one.
		arguments.End();
		RevCommit? head = FindHead();
		if (isDelete) {
			foreach (string name in arguments.From(0))
				DeleteBranch(name, remotes, forceDelete, head);
			return 0;
		}
		if (isMove) {
			MoveBranch(arguments, force);
			return 0;
		}
		if (arguments.Count > 0) {
			if (arguments.Count > 2)
				throw Fail(129, "usage: git branch <name> [<start>]");
			string start = arguments.Count > 1 ? arguments[1] : "HEAD";
			CreateBranch(arguments[0], FindCommit(start), force, $"branch: Created from {start}");
			return 0;
		}
		var rows = new List<(string Mark, string Color, string Name, Ref? Branch)>();
		if (HeadName == null && !remotes && head != null)
			rows.Add(("*", Color(Green), IsRebasing ? $"(no branch, rebasing {(ReadState("rebase-merge/head-name") is { } name && name != Detached ? NameOfHead(name) : $"{Detached} {ReadState("rebase-merge/orig-head")![..7]}")})" : $"(HEAD detached at {Short(head)})", null));
		if (!remotes || all)
			rows.AddRange(References("refs/heads/").Select(branch => branch.GetName() == HeadName ? ("*", Color(Green), NameOfHead(branch.GetName()), (Ref?)branch) : (" ", "", NameOfHead(branch.GetName()), branch)));
		if (remotes || all)
			rows.AddRange(References("refs/remotes/").Select(branch => (" ", Color(Red), (all ? "remotes/" : "") + branch.GetName()[13..], (Ref?)branch)));
		int width = rows.Count == 0 ? 0 : rows.Max(row => row.Name.Length);
		foreach (var (mark, color, name, branch) in rows) {
			Say($"{mark} {color}{(verbose ? name.PadRight(width) : name)}{Plain}");
			if (branch?.IsSymbolic() == true)
				Say($" -> {branch.GetTarget().GetName()[13..]}");
			else if (verbose) {
				RevCommit commit = branch == null ? head! : ParseCommit(branch.GetObjectId());
				Say($" {Short(commit)} ");
				if (branch != null && FindUpstream(branch.GetName()) is var (_, id) && id != null && CountCommits(commit, id) is var (ahead, behind) && ahead + behind > 0)
					Say($"[{(ahead > 0 ? $"ahead {ahead}" : "")}{(ahead > 0 && behind > 0 ? ", " : "")}{(behind > 0 ? $"behind {behind}" : "")}] ");
				Say(commit.GetShortMessage());
			}
			Say("\n");
		}
		return 0;
	}

	void DeleteBranch(string name, bool isRemote, bool force, RevCommit? head)
	{
		Ref branch = (isRemote ? FindRemoteBranch(name) : FindBranch(name)) ?? throw Fail(1, $"error: branch '{name}' not found");
		if (branch.GetName() == HeadName)
			throw Fail(1, $"error: cannot delete branch '{name}' used by worktree at '{root!.TrimEnd('/')}'");
		ObjectId id = branch.GetObjectId();
		ObjectId? into = FindUpstream(branch.GetName())?.Id ?? head;
		if (!force && !isRemote && (into == null || !IsMerged(id, into)))
			throw Fail(1, $"error: the branch '{name}' is not fully merged\nIf you are sure you want to delete it, run 'git branch -D {name}'");
		DeleteReference(branch.GetName());
		if (!isRemote) {
			StoredConfig config = repository.GetConfig();
			if (config.RemoveSection("branch", name))
				config.Save();
		}
		Say($"Deleted branch {name} (was {Short(id)}).\n");
	}

	void MoveBranch(Arguments arguments, bool force)
	{
		if (arguments.Count is < 1 or > 2)
			throw Fail(129, "usage: git branch -m [<old>] <new>");
		string from = arguments.Count == 2 ? arguments[0] : NameOfHead(HeadName ?? throw Fail(128, "fatal: cannot rename the current branch while not on any")), to = arguments[^1];
		if (!NGit.Repository.IsValidRefName("refs/heads/" + to) || to.StartsWith('-'))
			throw Fail(128, $"fatal: '{to}' is not a valid branch name");
		if (FindHead() == null && HeadName == "refs/heads/" + from) { // There is only its name yet.
			repository.UpdateRef("HEAD").Link("refs/heads/" + to);
			return;
		}
		if (FindBranch(from) == null)
			throw Fail(128, $"fatal: no branch named '{from}'");
		if (from == to)
			return;
		if (FindBranch(to) != null) {
			if (!force)
				throw Fail(128, $"fatal: a branch named '{to}' already exists");
			DeleteReference("refs/heads/" + to);
		}
		Check(repository.RenameRef("refs/heads/" + from, "refs/heads/" + to).Rename(), to);
		StoredConfig config = repository.GetConfig();
		foreach (string name in config.GetNames("branch", from).ToArray())
			config.SetStringList("branch", to, name, Sharpen.Arrays.AsList(config.GetStringList("branch", from, name)));
		config.UnsetSection("branch", from);
		config.Save();
	}

	void CheckOutCommit(RevCommit commit) =>
		CheckOut(FindHead()?.GetTree(), commit.GetTree(), "error: Your local changes to files would be overwritten by checkout.\nPlease commit your changes before you switch branches.\nAborting");

	string NameOfPlace => HeadName is { } name ? NameOfHead(name) : FindHead()?.Name() ?? "HEAD";

	/// <summary>Lets HEAD be a branch, or a commit.</summary>
	void MoveHead(string? branch, ObjectId? commit, string to)
	{
		string message = $"checkout: moving from {NameOfPlace} to {to}";
		if (branch == null) {
			SetReference("HEAD", commit!, message, detaches: true);
			return;
		}
		RefUpdate update = repository.UpdateRef("HEAD");
		update.SetRefLogMessage(message, false);
		Check(update.Link("refs/heads/" + branch), "HEAD");
	}

	/// <summary>The changes that came along to another branch.</summary>
	void SayWhatIsChanged()
	{
		if (!isQuiet)
			Print(CompareFiles(FindHead()?.GetTree(), true, PathList.All), new() { HasKinds = true });
	}

	int SwitchTo(string name, string? start, bool isNew, bool mayDetach, bool detaches = false)
	{
		RevCommit commit;
		if (isNew) {
			RevCommit? head = FindHead();
			if (start == null && head == null) { // The first commit goes there.
				if (!NGit.Repository.IsValidRefName("refs/heads/" + name))
					throw Fail(128, $"fatal: '{name}' is not a valid branch name");
				repository.UpdateRef("HEAD").Link("refs/heads/" + name);
				Note($"Switched to a new branch '{name}'\n");
				return 0;
			}
			commit = start != null ? FindCommit(start) : head!;
			if (FindBranch(name) != null)
				throw Fail(128, $"fatal: a branch named '{name}' already exists");
			if (start != null)
				CheckOutCommit(commit);
			CreateBranch(name, commit, false, $"branch: Created from {start ?? "HEAD"}");
			if (start != null && start.StartsWith("refs/remotes/"))
				start = start[13..];
			if (start != null && FindRemoteBranch(start) is { } followed && SplitRemoteBranch(followed.GetLeaf().GetName()) is var (remote, remoteName))
				SetUpstream(name, remote, remoteName);
		} else if (!detaches && FindBranch(name) is { } branch) {
			if (branch.GetName() == HeadName) {
				Note($"Already on '{name}'\n");
				return 0;
			}
			CheckOutCommit(ParseCommit(branch.GetObjectId()));
		} else if (!detaches && FindRemoteBranch("origin/" + name) is { } remote) {
			commit = ParseCommit(remote.GetObjectId());
			CheckOutCommit(commit);
			CreateBranch(name, commit, false, $"branch: Created from refs/remotes/origin/{name}");
			SetUpstream(name, "origin", name);
			Say($"branch '{name}' set up to track 'origin/{name}'.\n");
			isNew = true;
		} else {
			if (TryFind(name) == null)
				throw Fail(1, $"error: pathspec '{name}' did not match any file(s) known to git");
			if (!mayDetach)
				throw Fail(128, $"fatal: a branch is expected, got '{name}'\nIf you want to detach HEAD at the commit, try again with the --detach option.");
			commit = FindCommit(name);
			CheckOutCommit(commit);
			MoveHead(null, commit, name);
			SayWhatIsChanged();
			Note($"HEAD is now at {Short(commit)} {commit.GetShortMessage()}\n");
			return 0;
		}
		MoveHead(name, null, name);
		SayWhatIsChanged();
		Note($"Switched to {(isNew ? "a new branch" : "branch")} '{name}'\n");
		if (!isNew && !isQuiet)
			PrintUpstream(FindHead());
		return 0;
	}

	int Switch(Arguments arguments)
	{
		string? name = arguments.Value("-c", "--create");
		bool detach = arguments.Flag("--detach", "-d");
		arguments.End();
		if (name != null ? arguments.Count > 1 : arguments.Count != 1)
			throw Fail(128, $"fatal: {(name != null ? "only one reference expected" : "missing branch or commit argument")}");
		return name != null ? SwitchTo(name, arguments.Count > 0 ? arguments[0] : null, true, false) : SwitchTo(arguments[0], null, false, detach, detach);
	}

	int Checkout(Arguments arguments)
	{
		string? name = arguments.Value("-b");
		bool ours = arguments.Flag("--ours"), theirs = arguments.Flag("--theirs"), detach = arguments.Flag("--detach");
		arguments.Flag("--track"); // As always with the branch of a remote.
		TakeInputPaths(arguments);
		int separator = arguments.End();
		if (name != null)
			return SwitchTo(name, arguments.Count > 0 ? arguments[0] : null, true, false);
		if (ours || theirs) {
			if (ours && theirs || separator > 0 || arguments.Count == 0)
				throw Fail(128, "fatal: --ours and --theirs need paths, and no commit");
			int taken = TakeSide(ToPaths(arguments, 0), ours);
			if (separator < 0)
				Note($"Updated {Plural(taken, "path")} from the index\n");
			return 0;
		}
		if (arguments.Count == 0)
			return 0;
		bool hasRevision = separator > 0 || separator < 0 && (TryFind(arguments[0]) != null || arguments.Count == 1 && FindRemoteBranch("origin/" + arguments[0]) != null);
		if (hasRevision && arguments.Count == 1)
			return SwitchTo(arguments[0], null, false, true, detach);
		int count = CheckOutPaths(hasRevision ? arguments[0] : null, ToPaths(arguments, hasRevision ? 1 : 0, hasPatterns: true), hasRevision, true);
		if (separator < 0 && arguments.Count > 0 && !isQuiet)
			SayError($"Updated {Plural(count, "path")} from {(hasRevision ? Short(ToTree(FindObject(arguments[0]), arguments[0])) : "the index")}\n");
		return 0;
	}

	// ---- The rest

	int Clean(Arguments arguments)
	{
		bool force = arguments.Flag("-f", "--force"), isDry = arguments.Flag("-n", "--dry-run"), hasFolders = arguments.Flag("-d");
		arguments.End();
		if (!force && !isDry)
			throw Fail(128, "fatal: clean.requireForce is true and -f not given: refusing to clean");
		foreach (Item item in Scan(repository, null, false, true, ToPaths(arguments, 0), hasFolders || arguments.Count > 0 ? Unknown.Files : Unknown.Folders)) {
			if (!item.IsUnknown || item.Path.EndsWith('/'))
				continue; // A folder that was not asked for, or a repository of its own.
			if (isDry || !isQuiet)
				Say($"{(isDry ? "Would remove" : "Removing")} {item.Path}\n");
			if (isDry)
				continue;
			try {
				File.Delete(root + item.Path);
			} catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
				throw Fail(1, $"warning: failed to remove {item.Path}");
			}
			if (hasFolders)
				DeleteEmptyFolders(item.Path);
		}
		return 0;
	}

	/// <summary>"branch.main.remote" as its three parts.</summary>
	static (string Section, string? Below, string Name) SplitKey(string key)
	{
		int first = key.IndexOf('.'), last = key.LastIndexOf('.');
		return first <= 0 || last == key.Length - 1 ? throw Fail(1, $"error: key does not contain a section: {key}") : (key[..first], first == last ? null : key[(first + 1)..last], key[(last + 1)..]);
	}

	/// <summary>All settings, those of the user first, in the order of the files. The value is null for a name without "=".</summary>
	static IEnumerable<(string Name, string? Value)> SettingsOf(Config config)
	{
		var files = new Stack<Config>();
		for (Config? file = config; file != null; file = file.GetBaseConfig())
			files.Push(file);
		var count = new Dictionary<string, int>();
		foreach (Config file in files) {
			string start = "";
			// Only the names are from here: they stand at the starts of lines, whatever a value has.
			foreach (string line in LinesOf(file.ToText())) {
				if (line.StartsWith('[')) {
					var parts = System.Text.RegularExpressions.Regex.Match(line, @"^\[([^\s\]""]+)(?:\s+""((?:[^""\\]|\\.)*)"")?\]");
					start = parts.Groups[1].Value.ToLowerInvariant() + "." + (parts.Groups[2].Success ? System.Text.RegularExpressions.Regex.Replace(parts.Groups[2].Value, @"\\(.)", "$1") + "." : "");
				} else if (System.Text.RegularExpressions.Regex.Match(line, @"^\s*([A-Za-z][A-Za-z0-9-]*)") is { Success: true } name) {
					string key = start + name.Groups[1].Value.ToLowerInvariant();
					var (section, below, last) = SplitKey(key);
					int place = count[key] = count.GetValueOrDefault(key, -1) + 1;
					string[] values = config.GetStringList(section, below, last);
					if (place < values.Length)
						yield return (key, NGit.Config.IsMissing(values[place]) ? null : values[place]);
				}
			}
		}
	}

	int Config(Arguments arguments)
	{
		string? file = arguments.Value("-f", "--file"), pattern = arguments.Value("--get-regexp");
		bool isZ = arguments.Flag("-z", "--null"), global = arguments.Flag("--global"), local = arguments.Flag("--local"), unset = arguments.Flag("--unset"), list = arguments.Flag("-l", "--list");
		arguments.Flag("--get");
		arguments.End();
		bool isChange = unset || arguments.Count > 1;
		Config config;
		if (file != null) {
			string full = ToFullPath(file);
			if (!File.Exists(full) && arguments.Count < 2)
				return 1;
			config = Load(new FileBasedConfig(new Sharpen.File(full), NGit.Util.FS.DETECTED));
		} else if (global)
			config = Load(NGit.Util.SystemReader.GetInstance().OpenUserConfig(null, NGit.Util.FS.DETECTED));
		else if (opened != null)
			config = local && !isChange ? Load(new FileBasedConfig(new Sharpen.File(InGitFolder("config")), NGit.Util.FS.DETECTED)) : repository.GetConfig();
		else if (local || isChange)
			throw Fail(128, "fatal: not in a git directory");
		else
			config = NGit.Util.SystemReader.GetInstance().GetUserConfig();

		if (pattern != null || list) {
			var wanted = pattern == null ? null : new System.Text.RegularExpressions.Regex(pattern);
			bool isFound = false;
			foreach (var (key, value) in SettingsOf(config).Where(setting => wanted?.IsMatch(setting.Name) != false)) {
				isFound = true;
				Say(key + (value == null && !(list && !isZ) ? "" : (isZ ? "\n" : list ? "=" : " ") + value) + (isZ ? "\0" : "\n"));
			}
			return pattern != null && !isFound ? 1 : 0;
		}
		if (arguments.Count == 0 || arguments.Count > (unset ? 1 : 2))
			throw Fail(129, "usage: git config [--global] <name> [<value>]");
		var (section, below, name) = SplitKey(arguments[0]);
		if (isChange) {
			if (unset && config.GetNames(section, below).All(known => !known.Equals(name, StringComparison.OrdinalIgnoreCase)))
				return 5;
			if (unset)
				config.Unset(section, below, name);
			else
				config.SetString(section, below, name, arguments[1]);
			((StoredConfig)config).Save();
			return 0;
		}
		if (config.GetString(section, below, name) is not { } answer)
			return 1;
		Say(answer + (isZ ? "\0" : "\n"));
		return 0;

		static FileBasedConfig Load(FileBasedConfig config)
		{
			config.Load();
			return config;
		}
	}

	int Init(Arguments arguments)
	{
		string? branch = arguments.Value("-b", "--initial-branch");
		bool isBare = arguments.Flag("--bare");
		arguments.End();
		string path = ToFullPath(arguments.Count > 0 ? arguments[0] : ".");
		if (isBare) { // Without a working tree, for others to push to.
			if (File.Exists(path + "/HEAD"))
				throw Fail(128, $"fatal: there is already a repository in {path}");
			Directory.CreateDirectory(path);
			using Repository made = ((FileRepositoryBuilder)new FileRepositoryBuilder().SetInitialBranch(branch ?? "main").SetBare().SetGitDir(new Sharpen.File(path))).Build();
			made.Create(true);
			if (!isQuiet)
				Say($"Initialized empty Git repository in {ToRealPath(path)}/\n");
			return 0;
		}
		bool isThere = Exists(path + "/.git/HEAD");
		if (!isThere)
			CreateRepository(path, branch ?? "main");
		else
			Use(OpenAt(path));
		if (!isQuiet)
			Say($"{(isThere ? "Reinitialized existing" : "Initialized empty")} Git repository in {ToRealPath(path)}/.git/\n");
		return 0;
	}

	static Repository OpenAt(string path) => ((FileRepositoryBuilder)new FileRepositoryBuilder().SetWorkTree(new Sharpen.File(path)).SetGitDir(new Sharpen.File(path + "/.git")).SetMustExist(true)).Build();

	/// <summary>Makes one, and uses it from here on.</summary>
	void CreateRepository(string path, string branch, string? gitFolder = null)
	{
		if (!NGit.Repository.IsValidRefName("refs/heads/" + branch))
			throw Fail(128, $"fatal: invalid initial branch name: '{branch}'");
		Directory.CreateDirectory(path);
		var builder = (FileRepositoryBuilder)new FileRepositoryBuilder().SetInitialBranch(branch).SetGitDir(new Sharpen.File(gitFolder ?? path + "/.git")).SetWorkTree(new Sharpen.File(path));
		Repository made = builder.Build();
		made.Create(false);
		Use(made);
	}
}
