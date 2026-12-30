using System.Text;
using NGit;
using NGit.Diff;
using NGit.Dircache;
using NGit.Merge;
using NGit.Revwalk;

namespace LeXtudio.EmbeddedGit;

/// <summary>The commands that put changes together: merge and stash.</summary>
partial class Command
{
	/// <summary>One path that two sides changed in ways that do not fit.</summary>
	sealed class Conflict(string path, Side? @base, Side? ours, Side? theirs)
	{
		public string Path => path;
		public Side? Base => @base;
		public Side? Ours => ours;
		public Side? Theirs => theirs;
		/// <summary>What the working tree gets: a text with marks, or one of the sides.</summary>
		public Side? File;
		/// <summary>For the user, if it is not a usual one.</summary>
		public string? Text;
	}

	/// <summary>The files of both sides. Those of conflicts are not in the tree.</summary>
	sealed record Merged(Dictionary<string, Side> Files, List<Conflict> Conflicts);

	/// <summary>The merger of NGit, without a working tree.</summary>
	sealed class Merger : RecursiveMerger
	{
		public Merger(Repository repository) : base(repository, true) => SetAttributesNodeProvider(repository.CreateAttributesNodeProvider());
		/// <summary>With its name for the marks.</summary>
		public (ObjectId Tree, string Name) FindBase(RevCommit ours, RevCommit theirs)
		{
			RevCommit? found = GetBaseCommit(walk.ParseCommit(ours), walk.ParseCommit(theirs));
			GetObjectInserter().Flush();
			return found == null ? throw Fail(128, "fatal: refusing to merge unrelated histories") : (found.GetTree().ToObjectId(), IsVirtual(found) ? "merged common ancestors" : found.Name()[..7]);

			// Made of several commits, and not written anywhere.
			bool IsVirtual(RevCommit commit) => !reader.Has(commit);
		}
		public DirCache Index => dircache;
	}

	/// <summary>Works as `work`, with a style of conflicts that NGit knows. The marks are written here, as git has more styles.</summary>
	T WithMerger<T>(Func<Merger, string, T> work)
	{
		StoredConfig config = repository.GetConfig();
		string style = config.GetString("merge", null, "conflictstyle") ?? "merge";
		config.SetString("merge", null, "conflictstyle", "merge");
		try {
			return work(new(repository), style);
		} finally {
			config.Clear();
			config.Load(); // It was only for this.
		}
	}

	ObjectId WriteTree(IEnumerable<Side> files)
	{
		DirCache index = DirCache.NewInCore();
		SetEntries(index, files.Select(file => NewEntry(file.Path, file.Mode, file.Id)));
		using ObjectInserter inserter = repository.NewObjectInserter();
		ObjectId tree = index.WriteTree(inserter);
		inserter.Flush();
		return tree;
	}

	ObjectId WriteBlob(byte[] content)
	{
		using ObjectInserter inserter = repository.NewObjectInserter();
		ObjectId id = inserter.Insert(Constants.OBJ_BLOB, content);
		inserter.Flush();
		return id;
	}

	/// <summary>
	/// Puts the changes of two trees together. NGit does not see that a file was renamed: a file that one side renamed gets its new name
	/// also in the base and on the other side before.
	/// </summary>
	Merged MergeTrees(ObjectId baseTree, ObjectId ourTree, ObjectId theirTree, string baseName, string ourName, string theirName)
	{
		List<Delta> ourChanges = FindRenames(CompareTrees(baseTree, ourTree)), theirChanges = FindRenames(CompareTrees(baseTree, theirTree));
		var conflicts = new List<Conflict>();
		// Empty files are alike without having anything to do with each other.
		var ourRenames = ourChanges.Where(IsRenamed).ToDictionary(delta => delta.Old.Path);
		var theirRenames = theirChanges.Where(IsRenamed).ToDictionary(delta => delta.Old.Path);
		var names = new Dictionary<string, (string Base, string Ours, string Theirs)>(); // Of files that have more than one.
		if (ourRenames.Count + theirRenames.Count > 0) {
			Dictionary<string, Side>[] sides = [.. new[] { baseTree, ourTree, theirTree }.Select(tree => FilesOf(tree).ToDictionary(file => file.Path))];
			var (old, ours, theirs) = (sides[0], sides[1], sides[2]);
			foreach (string from in ourRenames.Keys.Union(theirRenames.Keys).Order(StringComparer.Ordinal)) {
				string? ourPath = ourRenames.GetValueOrDefault(from)?.New.Path, theirPath = theirRenames.GetValueOrDefault(from)?.New.Path;
				if (ourPath != null && theirPath != null) {
					if (ourPath == theirPath) {
						Move(old, from, ourPath);
						names[ourPath] = (from, ourPath, ourPath);
					} else { // Each has given it another name.
						Side was = old[from], mine = ours[ourPath], their = theirs[theirPath];
						conflicts.Add(new(from, was, null, null) { Text = $"CONFLICT (rename/rename): {from} renamed to {ourPath} in {ourName} and to {theirPath} in {theirName}.\n" });
						conflicts.Add(new(ourPath, null, mine, null) { File = mine, Text = "" });
						conflicts.Add(new(theirPath, null, null, their) { File = their, Text = "" });
						old.Remove(from);
						ours.Remove(ourPath);
						theirs.Remove(theirPath);
					}
					continue;
				}
				string to = (ourPath ?? theirPath)!;
				Dictionary<string, Side> renamed = ourPath != null ? ours : theirs, other = ourPath != null ? theirs : ours;
				if (other.ContainsKey(from) && !other.ContainsKey(to) && !old.ContainsKey(to)) {
					Move(old, from, to);
					Move(other, from, to);
					names[to] = (from, ourPath ?? from, theirPath ?? from);
				} else if (!other.ContainsKey(from) && !other.ContainsKey(to)) { // The other side has deleted it.
					var (mine, their) = ourPath != null ? (ourName, theirName) : (theirName, ourName);
					Side file = renamed[to];
					conflicts.Add(new(to, new(to, old[from].Mode, old[from].Id), ourPath != null ? file : null, ourPath != null ? null : file) {
						File = file, Text = $"CONFLICT (rename/delete): {from} renamed to {to} in {mine}, but deleted in {their}.\n",
					});
					old.Remove(from);
					renamed.Remove(to);
				}
			}
			(baseTree, ourTree, theirTree) = (WriteTree(old.Values), WriteTree(ours.Values), WriteTree(theirs.Values));
		}

		return WithMerger((merger, style) => {
			merger.SetBase(baseTree);
			var files = new Dictionary<string, Side>();
			if (merger.Merge(ourTree, theirTree)) {
				merger.GetObjectInserter().Flush();
				foreach (Side file in FilesOf(merger.GetResultTreeId()))
					files.Add(file.Path, file);
				return new Merged(files, conflicts);
			}
			merger.GetObjectInserter().Flush();
			if (merger.Failed())
				throw Fail(128, $"fatal: cannot merge {string.Join(", ", merger.GetFailingPaths().KeySet())}");
			// Only what differs is in the merger's index: the rest is as here.
			foreach (Side file in FilesOf(ourTree))
				files.Add(file.Path, file);
			foreach (Delta delta in CompareTrees(ourTree, theirTree))
				files.Remove(delta.Old.Path);
			foreach (Side side in CompareTrees(baseTree, ourTree).Select(delta => delta.New))
				files.Remove(side.Path);
			foreach (var entries in Entries(merger.Index).GroupBy(entry => entry.GetPathString())) {
				Side?[] stages = [.. Enumerable.Range(0, 4).Select(stage => entries.FirstOrDefault(entry => entry.GetStage() == stage) is { } entry ? new Side(entries.Key, entry.GetRawMode(), entry.GetObjectId()) : null)];
				if (stages[0] is { } whole) {
					files[entries.Key] = whole;
					continue;
				}
				files.Remove(entries.Key);
				var conflict = new Conflict(entries.Key, stages[1], stages[2], stages[3]);
				conflict.File = stages[2] ?? stages[3];
				if (stages[2] is { } ours && stages[3] is { } theirs && merger.GetMergeResults().Get(entries.Key) is { } result && result.GetSequences().Size() == 3) {
					byte[] text = new TextMerge([.. result.GetSequences().Cast<RawText>()], style, FindMarkLength(entries.Key),
						names.TryGetValue(entries.Key, out var own) ? [$"{baseName}:{own.Base}", $"{ourName}:{own.Ours}", $"{theirName}:{own.Theirs}"] : [baseName, ourName, theirName]).Make();
					conflict.File = new(entries.Key, ours.Mode == stages[1]?.Mode ? theirs.Mode : ours.Mode, WriteBlob(text));
				}
				conflicts.Add(conflict);
			}
			return new Merged(files, conflicts);
		});

		static bool IsRenamed(Delta delta) => delta.Kind == 'R' && !delta.Old.Id.Equals((object)Constants.EMPTY_BLOB_ID);

		static void Move(Dictionary<string, Side> files, string from, string to)
		{
			files.Remove(from, out Side? file);
			files[to] = new(to, file!.Mode, file.Id);
		}
	}

	/// <summary>The attribute conflict-marker-size.</summary>
	int FindMarkLength(string path)
	{
		using var walk = new NGit.Treewalk.TreeWalk(repository);
		walk.SetOperationType(NGit.Treewalk.TreeWalk.OperationType.CHECKIN_OP);
		walk.AddTree(new NGit.Treewalk.FileTreeIterator(repository));
		walk.SetFilter(NGit.Treewalk.Filter.PathFilter.Create(path));
		while (walk.Next()) {
			if (walk.GetPathString() == path)
				return int.TryParse(walk.GetAttributes().GetValue("conflict-marker-size"), out int length) && length > 0 ? length : 7;
			if (walk.IsSubtree())
				walk.EnterSubtree();
		}
		return 7;
	}

	/// <summary>Gives index and working tree, which are as `ours`, what was merged.</summary>
	void PutMerged(ObjectId ours, Merged merged, Func<string[], string> refusal)
	{
		var files = merged.Files.Values.Concat(merged.Conflicts.Where(conflict => conflict.File != null).Select(conflict => conflict.File!));
		ObjectId tree = WriteTree(files);
		string[] changed = [.. CompareTrees(ours, tree).Select(delta => delta.New.Path)];
		CheckOut(ours, tree, () => refusal(changed));
		if (merged.Conflicts.Count == 0)
			return;
		var paths = merged.Conflicts.Select(conflict => conflict.Path).ToHashSet();
		EditIndex(all => all.Where(entry => !paths.Contains(entry.GetPathString())).Concat(merged.Conflicts.SelectMany(conflict => new[] { conflict.Base, conflict.Ours, conflict.Theirs }
			.Select((side, place) => side == null ? null : NewEntry(conflict.Path, side.Mode, side.Id, place + 1)).OfType<DirCacheEntry>())));
	}

	/// <summary>Those of the paths where the working tree has something else than the index.</summary>
	IEnumerable<string> FindObstacles(string[] paths)
	{
		var wanted = paths.ToHashSet();
		return paths.Length == 0 ? [] : Scan(repository, null, false, true, new(paths, false), Unknown.Files).Select(item => item.Path).Where(wanted.Contains);
	}

	/// <summary>Why files cannot get what a command has for them.</summary>
	/// <param name="before">What the index has.</param>
	string TellWhatIsInTheWay(ObjectId before, string[] changed, string action, string next)
	{
		var known = FilesOf(before).Select(file => file.Path).ToHashSet();
		string[] ours = [.. FindObstacles(changed).Where(known.Contains)], unknown = [.. changed.Where(path => !known.Contains(path) && Exists(root + path))];
		return (ours.Length == 0 ? "" : $"error: Your local changes to the following files would be overwritten by {action}:\n{ToList(ours)}Please commit your changes or stash them before you {next}.\n")
			+ (unknown.Length == 0 ? "" : $"error: The following untracked working tree files would be overwritten by {action}:\n{ToList(unknown)}Please move or remove them before you {next}.\n") + "Aborting";

		static string ToList(string[] paths) => string.Concat(paths.Order(StringComparer.Ordinal).Select(path => $"\t{path}\n"));
	}

	void PrintConflicts(List<Conflict> conflicts, string ourName, string theirName)
	{
		foreach (Conflict conflict in conflicts.OrderBy(conflict => conflict.Path, StringComparer.Ordinal)) {
			var (gone, kept) = conflict.Ours != null ? (theirName, ourName) : (ourName, theirName);
			Say(conflict.Text ?? (conflict.Base != null && conflict.Ours == null != (conflict.Theirs == null)
				? $"CONFLICT (modify/delete): {conflict.Path} deleted in {gone} and modified in {kept}.  Version {kept} of {conflict.Path} left in tree.\n"
				: $"CONFLICT ({(conflict.Base != null && conflict.Ours != null ? "content" : "add/add")}): Merge conflict in {conflict.Path}\n"));
		}
	}

	enum MergeKind { Usual, OnlyForward, NoForward, Squash }

	/// <summary>For the next commit's message: what is put together in it.</summary>
	void WriteSquashMessage(RevCommit from, RevCommit without)
	{
		var text = new StringBuilder("Squashed commit of the following:\n");
		using var walk = new RevWalk(repository);
		walk.MarkStart(walk.ParseCommit(from));
		walk.MarkUninteresting(walk.ParseCommit(without));
		while (walk.Next() is { } commit) {
			PersonIdent author = commit.GetAuthorIdent();
			text.Append($"\ncommit {commit.Name()}\nAuthor: {author.GetName()} <{author.GetEmailAddress()}>\nDate:   {ToDate(author)}\n\n");
			foreach (string line in LinesOf(commit.GetFullMessage()))
				text.Append($"    {line}\n");
		}
		repository.WriteSquashCommitMsg(text.ToString());
	}

	/// <summary>Takes back what a merge has done, but not the user's other changes.</summary>
	int AbortMerge()
	{
		RestoreTree(FindHead()!.GetTree());
		EndOperation();
		return 0;
	}

	/// <summary>Gives index and files what a tree has, where the index has something else. The user's changes in other files stay.</summary>
	void RestoreTree(ObjectId tree)
	{
		var paths = Scan(repository, tree, true, false).Select(item => item.Path).ToHashSet();
		List<DirCacheEntry> before = [.. FilesOf(tree).Where(file => paths.Contains(file.Path)).Select(file => NewEntry(file.Path, file.Mode, file.Id))];
		foreach (string path in paths.Except(before.Select(entry => entry.GetPathString()))) {
			if (File.Exists(root + path))
				File.Delete(root + path);
			DeleteEmptyFolders(path);
		}
		WriteFiles(before);
		EditIndex(all => all.Where(entry => !paths.Contains(entry.GetPathString())).Concat(before));
	}

	const string refusedMerge = "error: Your local changes to files would be overwritten by merge.\nPlease commit your changes before you merge.\nAborting";

	int Merge(RevCommit theirs, string theirName, string message, MergeKind kind, string action = "merge")
	{
		if (FindUnmerged().Length > 0)
			throw Fail(128, $"error: Merging is not possible because you have unmerged files.\n{unmergedHint}fatal: Exiting because of an unresolved conflict.");
		if (IsMerging)
			throw Fail(128, "fatal: You have not concluded your merge (MERGE_HEAD exists).\nPlease, commit your changes before you merge.");
		if (IsPicking)
			throw Fail(128, "fatal: You have not concluded your cherry-pick (CHERRY_PICK_HEAD exists).\nPlease, commit your changes before you merge.");
		RevCommit? ours = FindHead();
		if (ours != null && IsMerged(theirs, ours)) {
			Say("Already up to date.\n");
			return 0;
		}
		ObjectId after = theirs.GetTree();
		if (ours == null || kind < MergeKind.NoForward && IsMerged(ours, theirs)) {
			CheckOutCommit(theirs);
			if (ours != null && !isQuiet)
				Say($"Updating {Short(ours)}..{Short(theirs)}\nFast-forward\n");
			SetReference("HEAD", theirs, $"{action}: Fast-forward");
		} else {
			if (kind == MergeKind.OnlyForward)
				throw Fail(128, "fatal: Not possible to fast-forward, aborting.");
			PersonIdent user = FindUser(); // Before anything changes.
			if (CompareIndex(ours.GetTree(), PathList.All).Count > 0)
				throw Fail(1, refusedMerge);
			var (baseTree, baseName) = WithMerger((merger, _) => merger.FindBase(ours, theirs));
			Merged merged = MergeTrees(baseTree, ours.GetTree(), theirs.GetTree(), baseName, "HEAD", theirName);
			PutMerged(ours.GetTree(), merged, _ => refusedMerge);
			bool isSquash = kind == MergeKind.Squash;
			if (isSquash) {
				WriteSquashMessage(theirs, ours);
				if (!isQuiet)
					Say("Squash commit -- not updating HEAD\n");
			} else {
				repository.WriteMergeCommitMsg(message + "\n");
				repository.WriteMergeHeads(Sharpen.Arrays.AsList(theirs.ToObjectId()));
				File.WriteAllText(InGitFolder("MERGE_MODE"), kind == MergeKind.NoForward ? "no-ff" : "");
			}
			if (merged.Conflicts.Count > 0) {
				PrintConflicts(merged.Conflicts, "HEAD", theirName);
				Say("Automatic merge failed; fix conflicts and then commit the result.\n");
				return 1;
			}
			if (isSquash) {
				if (!isQuiet)
					SayError("Automatic merge went well; stopped before committing as requested\n");
				return 0;
			}
			after = WriteTree();
			SetReference("HEAD", WriteCommit(after, [ours, theirs], user, user, message + "\n"), $"{action}: Merge made by the 'ort' strategy.");
			EndOperation();
			if (!isQuiet)
				Say("Merge made by the 'ort' strategy.\n");
		}
		if (!isQuiet)
			Print(CompareTrees(ours?.GetTree(), after), new() { HasStat = true, HasSummary = true, HasRenames = true });
		return 0;
	}

	int Merge(Arguments arguments)
	{
		bool abort = arguments.Flag("--abort"), onlyForward = arguments.Flag("--ff-only"), noForward = arguments.Flag("--no-ff"), squash = arguments.Flag("--squash");
		arguments.Flag("--no-edit", "--ff");
		string? message = arguments.Value("-m");
		arguments.End();
		if (abort)
			return IsMerging ? AbortMerge() : throw Fail(128, "fatal: There is no merge to abort (MERGE_HEAD missing).");
		if (arguments.Count != 1)
			throw Fail(129, "usage: git merge [--ff-only | --no-ff | --squash] [-m <message>] <branch>");
		string name = arguments[0];
		if (TryFind(name) == null)
			throw Fail(1, $"merge: {name} - not something we can merge");
		RevCommit theirs = FindCommit(name);
		if (message == null) {
			string? full = FindAnyRef(name)?.GetName();
			string kind = full == null ? "commit" : full.StartsWith("refs/heads/") ? "branch" : full.StartsWith("refs/remotes/") ? "remote-tracking branch" : full.StartsWith("refs/tags/") ? "tag" : "commit";
			string into = HeadName is { } head ? NameOfHead(head) : "HEAD";
			message = $"Merge {kind} '{name}'{(into is "main" or "master" ? "" : $" into {into}")}";
		}
		return Merge(theirs, name, message, onlyForward ? MergeKind.OnlyForward : noForward ? MergeKind.NoForward : squash ? MergeKind.Squash : MergeKind.Usual, $"merge {name}");
	}

	// ---- stash: a commit with the files, whose parents are the one that was here, one with the index, and one with files that git does not know.

	const string Stashed = "refs/stash";

	Sharpen.List<ReflogEntry> FindEntries() => FindRef(Stashed) is { } stash ? repository.GetRefDatabase().GetReflogReader(stash).GetReverseEntries() : new Sharpen.ArrayList<ReflogEntry>();

	/// <summary>An entry as the user names it: "stash@{1}", "1", or nothing for the newest.</summary>
	(int Place, string Name, RevCommit Commit) Choose(Arguments arguments)
	{
		var entries = FindEntries();
		if (arguments.Count > 1)
			throw Fail(1, $"Too many revisions specified: '{arguments[0]}' '{arguments[1]}'");
		if (arguments.Count == 0 && entries.Size() == 0)
			throw Fail(1, "No stash entries found.");
		string name = arguments.Count > 0 ? arguments[0] : "0";
		if (name != "" && name.All(char.IsAsciiDigit))
			name = $"refs/stash@{{{name}}}";
		int start = name.StartsWith("refs/stash@{") ? 12 : name.StartsWith("stash@{") ? 7 : 0;
		if (start == 0 || !name.EndsWith('}') || !int.TryParse(name[start..^1], System.Globalization.NumberStyles.None, null, out int place) || entries.Size() == 0)
			throw Fail(1, $"error: {name} is not a valid reference");
		if (place >= entries.Size())
			throw Fail(128, $"fatal: log for '{name[..name.IndexOf('@')]}' only has {entries.Size()} entries");
		return (place, name, ParseCommit(entries.Get(place).GetNewId()));
	}

	int PushEntry(Arguments arguments)
	{
		bool keepsIndex = arguments.Flag("-k", "--keep-index"), all = arguments.Flag("-a", "--all"), hasUnknown = arguments.Flag("-u", "--include-untracked") | all;
		string? message = arguments.Value("-m", "--message");
		arguments.End();
		if (arguments.Count > 0)
			throw Fail(129, "error: this git puts all changes aside, not those of single paths");
		RevCommit head = FindHead() ?? throw Fail(1, "You do not have the initial commit yet");
		if (repository.ReadDirCache().HasUnmergedPaths())
			throw Fail(1, "error: there are files in conflict. Resolve them first.");
		List<Item> items = Scan(repository, head.GetTree(), true, true, null, hasUnknown ? Unknown.Files : Unknown.None, all);
		List<string> unknown = [.. items.Where(item => (item.IsUnknown || item.IsIgnored) && !item.Path.EndsWith('/')).Select(item => item.Path)];
		if (unknown.Count == 0 && !items.Any(item => item.IsStaged || item.IsChanged))
		{
			if (!isQuiet)
				Say("No local changes to save\n");
			return 0;
		}
		var (commit, text) = MakeStash(head, message, items, unknown);
		SetReference(Stashed, commit, text);

		foreach (string path in unknown) {
			File.Delete(root + path);
			DeleteEmptyFolders(path);
		}
		ForceOut(keepsIndex ? WriteTree() : head.GetTree());
		EndOperation(); // A merge that was going on is in the entry.
		if (!isQuiet)
			Say($"Saved working directory and index state {text}\n");
		return 0;
	}

	/// <summary>The commit with all changes, and what it is called. Nothing knows it yet.</summary>
	(ObjectId Commit, string Text) MakeStash(RevCommit head, string? message, List<Item> items, List<string> unknown)
	{
		var settings = repository.GetConfig().Get<UserConfig>(UserConfig.KEY); // Nobody else sees it.
		PersonIdent user = settings.IsCommitterNameImplicit() || settings.IsCommitterEmailImplicit() ? new("git", "git@stash") : new(repository);
		string branch = HeadName is { } name ? NameOfHead(name) : "(no branch)", about = $"{branch}: {Short(head)} {head.GetShortMessage()}";
		ObjectId index = WriteTree(), indexCommit = WriteCommit(index, [head], user, user, $"index on {about}\n");
		string text = string.IsNullOrEmpty(message) ? $"WIP on {about}" : $"On {branch}: {message}";
		var parents = new List<ObjectId> { head, indexCommit };
		if (unknown.Count > 0)
			parents.Add(WriteCommit(WriteTree(unknown.Select(ToBlob)), [], user, user, $"untracked files on {about}\n"));
		// The files as they are, of those that the index has.
		var files = FilesOf(index).ToDictionary(file => file.Path);
		foreach (Item item in items.Where(item => item.IsChanged)) {
			if (item.FileMode == 0)
				files.Remove(item.Path);
			else
				files[item.Path] = IsModule(item.FileMode) ? new(item.Path, item.FileMode, item.FileId) : ToBlob(item.Path);
		}
		ObjectId commit = WriteCommit(WriteTree(files.Values), parents, user, user, string.IsNullOrEmpty(message) ? text + "\n" : text);
		return (commit, text);

		Side ToBlob(string path)
		{
			int mode = ModeOf(root + path);
			return new(path, mode, WriteBlob(ReadWorkingFile(path)));
		}
	}

	int ShowEntry(Arguments arguments)
	{
		bool hasNames = arguments.Flag("--name-only"), hasKinds = arguments.Flag("--name-status"), hasPatch = arguments.Flag("-p", "--patch"), hasUnknown = arguments.Flag("-u", "--include-untracked");
		arguments.Flag("--stat");
		arguments.End();
		RevCommit commit = Choose(arguments).Commit;
		List<Delta> deltas = CompareTrees(ParseCommit(commit.GetParent(0)).GetTree(), commit.GetTree());
		if (hasUnknown && commit.GetParentCount() > 2)
			deltas = [.. deltas.Concat(CompareTrees(null, ParseCommit(commit.GetParent(2)).GetTree())).OrderBy(delta => delta.New.Path, StringComparer.Ordinal)];
		Print(deltas, new() { HasNames = hasNames, HasKinds = hasKinds, HasPatch = hasPatch && !hasNames && !hasKinds, HasStat = !hasPatch && !hasNames && !hasKinds, HasRenames = true });
		return 0;
	}

	/// <summary>Gives 1, and says why, if the entry has to stay.</summary>
	int ApplyEntry(RevCommit commit, bool hasIndex)
	{
		int code = 0;
		ObjectId head = FindHead()?.GetTree() ?? throw Fail(1, "You do not have the initial commit yet"), before = ParseCommit(commit.GetParent(0)).GetTree(), staged = ParseCommit(commit.GetParent(1)).GetTree();
		if (CompareIndex(head, PathList.All).Count > 0) {
			SayError("error: there are staged changes. Commit or unstage them first.\n");
			return End(1);
		}
		Merged? index = hasIndex ? MergeTrees(before, head, staged, "Stash base", "Updated upstream", "Stashed changes") : null;
		if (index?.Conflicts.Count > 0) {
			SayError("error: conflicts in index. Try without --index.\n");
			return 1;
		}
		List<Side> unknown = commit.GetParentCount() > 2 ? FilesOf(ParseCommit(commit.GetParent(2)).GetTree()) : [];
		string[] taken = [.. unknown.Where(file => Exists(root + file.Path)).Select(file => file.Path)];
		if (taken.Length > 0) {
			SayError(string.Concat(taken.Select(path => $"{path} already exists, no checkout\n")) + "error: could not restore untracked files from stash\n");
			return End(1);
		}
		Merged merged = MergeTrees(before, head, commit.GetTree(), "Stash base", "Updated upstream", "Stashed changes");
		try {
			PutMerged(head, merged, changed => TellWhatIsInTheWay(head, changed, "merge", "merge") + "\n");
		} catch (CommandException e) when (e.Code == 1) {
			SayError(e.Message);
			return End(1);
		}
		WriteFiles([.. unknown.Select(file => NewEntry(file.Path, file.Mode, file.Id))]);
		if (merged.Conflicts.Count > 0) {
			code = 1;
			PrintConflicts(merged.Conflicts, "Updated upstream", "Stashed changes");
			if (hasIndex)
				SayError("Index was not unstashed.\n");
		} else if (index != null)
			ResetIndex(WriteTree(index.Files.Values), PathList.All);
		else { // Only files that are new are in the index.
			var known = FilesOf(head).ToDictionary(file => file.Path);
			EditIndex(all => {
				var now = all.ToDictionary(entry => entry.GetPathString());
				return known.Values.Select(file => now.TryGetValue(file.Path, out DirCacheEntry? entry) && entry.GetRawMode() == file.Mode && entry.GetObjectId().Equals((object)file.Id) ? entry : NewEntry(file.Path, file.Mode, file.Id))
					.Concat(all.Where(entry => !known.ContainsKey(entry.GetPathString())));
			});
		}
		return End(code);

		int End(int code)
		{
			if (!isQuiet)
				Status(new([]));
			return code;
		}
	}

	int DropEntry((int Place, string Name, RevCommit Commit) entry)
	{
		// The list of what the reference was before is all that there is of the others.
		string file = System.IO.Path.Combine(repository.GetCommonDirectory().GetPath(), "logs", Stashed);
		List<string> lines = [.. File.ReadAllLines(file).Where(line => line != "")];
		int place = lines.Count - 1 - entry.Place;
		if (lines.Count == 1)
			ClearEntries();
		else {
			if (place + 1 < lines.Count) // The next one follows on the one before.
				lines[place + 1] = lines[place][..40] + lines[place + 1][40..];
			lines.RemoveAt(place);
			if (entry.Place == 0) {
				RefUpdate update = repository.UpdateRef(Stashed);
				update.DisableRefLog();
				update.SetNewObjectId(ObjectId.FromString(lines[^1][41..81]));
				Check(update.ForceUpdate(), Stashed);
			}
			File.WriteAllText(file, string.Concat(lines.Select(line => line + "\n")));
		}
		if (!isQuiet)
			Say($"Dropped {entry.Name} ({entry.Commit.Name()})\n");
		return 0;
	}

	void ClearEntries()
	{
		if (FindRef(Stashed) == null)
			return;
		DeleteReference(Stashed);
		File.Delete(System.IO.Path.Combine(repository.GetCommonDirectory().GetPath(), "logs", Stashed));
	}

	int TakeBack(Arguments arguments, bool isPop)
	{
		bool hasIndex = arguments.Flag("--index");
		arguments.End();
		var entry = Choose(arguments);
		int code = ApplyEntry(entry.Commit, hasIndex);
		if (isPop && code == 0)
			DropEntry(entry);
		else if (isPop)
			Say("The stash entry is kept in case you need it again.\n");
		return code;
	}

	int Stash(Arguments arguments)
	{
		if (root == null)
			throw Fail(128, "fatal: this operation must be run in a work tree");
		string action = arguments.Separator > 0 && arguments[0][0] != '-' ? arguments.TakeCommand() : "push";
		switch (action) {
		case "push":
			return PushEntry(arguments);
		case "list":
			arguments.End();
			if (arguments.Count > 0)
				throw Fail(129, "usage: git stash list");
			int place = 0;
			foreach (ReflogEntry entry in FindEntries())
				Say($"stash@{{{place++}}}: {entry.GetComment()}\n");
			return 0;
		case "show":
			return ShowEntry(arguments);
		case "apply" or "pop":
			return TakeBack(arguments, action == "pop");
		case "drop":
			arguments.End();
			return DropEntry(Choose(arguments));
		case "clear":
			arguments.End();
			if (arguments.Count > 0)
				throw Fail(1, "error: git stash clear with arguments is unimplemented");
			ClearEntries();
			return 0;
		default:
			throw Fail(129, $"error: git stash has only push, list, show, pop, apply, drop and clear here, not '{action}'");
		}
	}
}
