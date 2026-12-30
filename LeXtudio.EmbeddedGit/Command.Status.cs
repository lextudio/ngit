using NGit;
using NGit.Dircache;
using NGit.Revwalk;

namespace LeXtudio.EmbeddedGit;

partial class Command
{
	/// <summary>One line of the short form: what the index and the files have changed.</summary>
	sealed class Change(char index, char files, string path, Item item)
	{
		public char Index = index, Files = files;
		public string Path = path;
		/// <summary>The path before it was renamed.</summary>
		public Delta? Before;
		public Item Item => item;
		public bool IsConflict => item.Sides != null && Index != '?';
	}

	List<Change> FindChanges(PathList paths, Unknown unknown, bool hasIgnored)
	{
		ObjectId? tree = FindHead()?.GetTree();
		List<Item> items = Scan(repository, tree, true, true, paths, unknown, hasIgnored, updatesIndex: true);
		var staged = items.Where(item => item.IsStaged).Select(item => Delta.Of(new(item.Path, item.HeadMode, item.HeadId), new(item.Path, item.IndexMode, item.IndexId))).ToList();
		var renamed = FindRenames(staged).Where(delta => delta.Kind == 'R').ToDictionary(delta => delta.New.Path);
		var moved = renamed.Values.Select(delta => delta.Old.Path).ToHashSet();
		var changes = new List<Change>();
		foreach (Item item in items) {
			if (item.Sides is { } sides) {
				var (ours, theirs) = (sides[1] != null, sides[2] != null);
				changes.Add(new(sides[0] == null ? ours ? 'A' : 'U' : ours ? 'U' : 'D', sides[0] == null ? theirs ? 'A' : 'U' : theirs ? 'U' : 'D', item.Path, item));
				continue;
			}
			char index = !item.IsStaged ? ' ' : item.HeadMode == 0 ? 'A' : item.IndexMode == 0 ? 'D' : (item.HeadMode ^ item.IndexMode) >> 12 != 0 ? 'T' : 'M';
			char files = item.IndexMode == 0 ? ' ' : item.FileMode == 0 ? 'D' : item.IsIntent ? 'A' : !item.IsChanged ? ' ' : (item.IndexMode ^ item.FileMode) >> 12 != 0 ? 'T' : 'M';
			if (index == 'D' && moved.Contains(item.Path))
				index = ' ';
			var change = new Change(index, files, item.Path, item);
			if (index == 'A' && renamed.TryGetValue(item.Path, out change.Before))
				change.Index = 'R';
			if (change.Index != ' ' || files != ' ')
				changes.Add(change);
			if (item.IsUnknown || item.IsIgnored && hasIgnored) // Also if Git only forgets the file, and it is still there.
				changes.Add(new(item.IsUnknown ? '?' : '!', item.IsUnknown ? '?' : '!', item.Path, item));
		}
		return changes;
	}

	/// <summary>A path from the working tree's root, as seen from the current folder.</summary>
	string ToRelative(string path)
	{
		string folder = ToRepositoryPath(".");
		if (folder == "")
			return path;
		string[] above = folder.Split('/'), parts = path.Split('/');
		int same = 0;
		while (same < above.Length && same < parts.Length - 1 && above[same] == parts[same])
			same++;
		string relative = string.Concat(Enumerable.Repeat("../", above.Length - same)) + string.Join('/', parts[same..]);
		return relative == "" ? "./" : relative;
	}

	bool IsMerging => File.Exists(InGitFolder("MERGE_HEAD"));
	static string NameOfHead(string name) => name.StartsWith("refs/heads/") ? name[11..] : name;

	void PrintBranchState(RevCommit? commit)
	{
		if (HeadName is not { } name) {
			if (IsRebasing)
				PrintRebaseSteps();
			else
				Say($"HEAD detached at {Short(commit!)}\n");
			return;
		}
		Say($"On branch {NameOfHead(name)}\n");
		if (commit == null) {
			Say("\nNo commits yet\n\n");
			return;
		}
		if (PrintUpstream(commit))
			Say("\n");
	}

	/// <summary>How far the branch is from the one that it follows.</summary>
	bool PrintUpstream(RevCommit? commit)
	{
		if (commit == null || HeadName is not { } name || FindUpstream(name) is not (var full, { } id))
			return false;
		string upstream = Shorten(full);
		var (ahead, behind) = CountCommits(commit, id);
		if (ahead > 0 && behind > 0)
			Say($"Your branch and '{upstream}' have diverged,\nand have {ahead} and {behind} different commits each, respectively.\n  (use \"git pull\" if you want to integrate the remote branch with yours)\n");
		else if (ahead > 0)
			Say($"Your branch is ahead of '{upstream}' by {Plural(ahead, "commit")}.\n  (use \"git push\" to publish your local commits)\n");
		else if (behind > 0)
			Say($"Your branch is behind '{upstream}' by {Plural(behind, "commit")}, and can be fast-forwarded.\n  (use \"git pull\" to update your local branch)\n");
		else
			Say($"Your branch is up to date with '{upstream}'.\n");
		return true;
	}

	/// <summary>"## main...origin/main [ahead 1]"</summary>
	void PrintShortBranch(RevCommit? commit)
	{
		if (HeadName is not { } name) {
			Say($"## {Color(Red)}HEAD (no branch){Plain}\n");
			return;
		}
		Say($"## {(commit == null ? "No commits yet on " : "")}{Color(Green)}{NameOfHead(name)}{Plain}");
		if (FindUpstream(name) is var (upstream, id)) {
			Say($"...{Color(Red)}{Shorten(upstream)}{Plain}");
			if (id == null)
				Say(" [gone]");
			else if (commit != null && CountCommits(commit, id) is var (ahead, behind) && ahead + behind > 0)
				Say(" [" + string.Join(", ", new[] { ahead > 0 ? $"ahead {Color(Green)}{ahead}{Plain}" : null, behind > 0 ? $"behind {Color(Red)}{behind}{Plain}" : null }.Where(part => part != null)) + "]");
		}
		Say("\n");
	}

	/// <summary>The form for programs that has everything.</summary>
	void PrintPorcelain(List<Change> changes, RevCommit? commit, bool hasBranch, bool isZ)
	{
		string end = isZ ? "\0" : "\n";
		Func<string, string> name = isZ ? path => path : Quote;
		if (hasBranch) {
			string? head = HeadName;
			Say($"# branch.oid {(commit == null ? "(initial)" : commit.Name())}{end}# branch.head {(head == null ? "(detached)" : NameOfHead(head))}{end}");
			if (head != null && FindUpstream(head) is var (upstream, id)) {
				Say($"# branch.upstream {Shorten(upstream)}{end}");
				if (commit != null && id != null && CountCommits(commit, id) is var (ahead, behind))
					Say($"# branch.ab +{ahead} -{behind}{end}");
			}
		}
		foreach (Change change in changes.OrderBy(change => change.Index == '?' ? 2 : change.Index == '!' ? 3 : change.IsConflict ? 1 : 0)) {
			Item item = change.Item;
			if (change.Index is '?' or '!')
				Say($"{change.Index} {name(change.Path)}{end}");
			else if (item.Sides is { } sides) {
				string submodule = IsModule((sides[1] ?? sides[2] ?? sides[0])!.GetRawMode()) ? SubmoduleState(item) : "N...";
				Say($"u {change.Index}{change.Files} {submodule} {string.Join(' ', sides.Select(side => Octal(side?.GetRawMode() ?? 0)))} {Octal(item.FileMode)} {string.Join(' ', sides.Select(side => (side?.GetObjectId() ?? none).Name()))} {name(change.Path)}{end}");
			} else {
				bool isWish = item.IsIntent; // Nothing of it is in the index.
				Side head = change.Before?.Old ?? new(item.Path, item.HeadMode, item.HeadId), index = isWish ? new(item.Path, 0, none) : new(item.Path, item.IndexMode, item.IndexId);
				string submodule = IsModule(head.Mode) || IsModule(index.Mode) ? SubmoduleState(item) : "N...";
				Say($"{(change.Before == null ? '1' : '2')} {(change.Index == ' ' ? '.' : change.Index)}{(change.Files == ' ' ? '.' : change.Files)} {submodule} {Octal(head.Mode)} {Octal(index.Mode)} {Octal(item.IndexMode == 0 ? 0 : item.FileMode)} {head.Id.Name()} {index.Id.Name()} ");
				Say(change.Before == null ? name(change.Path) + end : $"R{change.Before.Score} {name(change.Path)}{(isZ ? "\0" : "\t")}{name(change.Before.Old.Path)}{end}");
			}
		}

		static string SubmoduleState(Item item) => $"S{(item.HasCommit ? 'C' : '.')}{(item.HasChanges ? 'M' : '.')}{(item.HasUnknown ? 'U' : '.')}";
	}

	/// <summary>One part of the long form.</summary>
	void PrintPart(List<Change> changes, Func<Change, char> kind, string title, string hint, string paint)
	{
		var part = changes.Where(change => !change.IsConflict && kind(change) is not (' ' or '?' or '!')).ToList();
		if (part.Count == 0)
			return;
		Say($"{title}\n{hint}");
		foreach (Change change in part) {
			string name = kind(change) switch { 'A' => "new file:   ", 'D' => "deleted:    ", 'R' => "renamed:    ", 'T' => "typechange: ", _ => "modified:   " };
			var parts = new List<string>();
			if (IsModule(change.Item.IndexMode) && kind(change) == 'M' && change.Files == 'M') {
				parts.AddRange(change.Item.HasCommit ? ["new commits"] : []);
				parts.AddRange(change.Item.HasChanges ? ["modified content"] : []);
				parts.AddRange(change.Item.HasUnknown ? ["untracked content"] : []);
			}
			Say($"\t{Color(paint)}{name}{(kind(change) == 'R' ? Quote(ToRelative(change.Before!.Old.Path)) + " -> " : "")}{Quote(ToRelative(change.Path))}{Plain}{(parts.Count > 0 ? $" ({string.Join(", ", parts)})" : "")}\n");
		}
		Say("\n");
	}

	int Status(Arguments arguments)
	{
		bool isFull = arguments.Flag("--porcelain=v2"), isZ = arguments.Flag("-z"), hasBranch = arguments.Flag("--branch", "-b");
		bool isPorcelain = arguments.Flag("--porcelain=v1", "--porcelain"), isShort = arguments.Flag("-s", "--short") | isPorcelain;
		string? kind = arguments.TakeFirst(value => value.StartsWith("--ignored=")) ?? (arguments.Flag("--ignored") ? "" : null);
		string? unknown = arguments.Value("--untracked-files") ?? arguments.TakeFirst(value => value.StartsWith("-u"))?[2..];
		arguments.End();
		List<Change> changes = FindChanges(ToPaths(arguments, 0), unknown is "all" or "" ? Unknown.Files : unknown == "no" ? Unknown.None : Unknown.Folders, kind != null && kind != "--ignored=no");
		RevCommit? commit = FindHead();
		if (isFull) {
			PrintPorcelain(changes, commit, hasBranch, isZ);
			return 0;
		}
		if (isShort || isZ) {
			if (hasBranch)
				PrintShortBranch(commit);
			foreach (Change change in changes.OrderBy(change => change.Index == '?' ? 1 : change.Index == '!' ? 2 : 0)) { // Files that Git does not know come last.
				string paint = Color(change.Index is '?' or '!' ? Red : Green);
				Say($"{paint}{change.Index}{Plain}{Color(Red)}{change.Files}{Plain} ");
				if (isZ)
					Say($"{change.Path}\0{(change.Before == null ? "" : change.Before.Old.Path + "\0")}");
				else
					Say($"{(change.Before == null ? "" : Name(change.Before.Old.Path) + " -> ")}{Name(change.Path)}\n");
			}
			return 0;
		}
		PrintBranchState(commit);
		var conflicts = changes.Where(change => change.IsConflict).ToList();
		if (IsMerging)
			Say(conflicts.Count > 0 ? "You have unmerged paths.\n  (fix conflicts, use \"git add <file>\" and run \"git commit\")\n  (use \"git merge --abort\" to abort the merge)\n\n"
				: "All conflicts fixed but you are still merging.\n  (use \"git commit\" to conclude merge)\n\n");
		PrintReplayState(conflicts.Count > 0);
		PrintPart(changes, change => change.Index, "Changes to be committed:", IsMerging || IsPicking ? "" : commit == null ? "  (use \"git rm --cached <file>...\" to unstage)\n" : "  (use \"git restore --staged <file>...\" to unstage)\n", Green);
		if (conflicts.Count > 0) {
			int[] stages = [.. conflicts.Select(change => change.Item.Sides!.Select((side, place) => side == null ? 0 : 1 << place).Sum())];
			string use = stages.Any(stage => stage is 3 or 5) || stages.Contains(1) && stages.Any(stage => stage != 1) ? "add/rm <file>...\" as appropriate to mark resolution" : stages.Contains(1) ? "rm <file>...\" to mark resolution" : "add <file>...\" to mark resolution";
			Say($"Unmerged paths:\n{(IsMerging || IsPicking ? "" : "  (use \"git restore --staged <file>...\" to unstage)\n")}  (use \"git {use})\n");
			foreach (Change change in conflicts) {
				string what = $"{change.Index}{change.Files}" switch {
					"AA" => "both added:      ", "DD" => "both deleted:    ", "AU" => "added by us:     ", "UA" => "added by them:   ", "DU" => "deleted by us:   ", "UD" => "deleted by them: ", _ => "both modified:   ",
				};
				Say($"\t{Color(Red)}{what}{Quote(ToRelative(change.Path))}{Plain}\n");
			}
			Say("\n");
		}
		bool isGone = changes.Any(change => change.Files == 'D' && !change.IsConflict);
		PrintPart(changes, change => change.Files, "Changes not staged for commit:", $"  (use \"git add{(isGone ? "/rm" : "")} <file>...\" to update what will be committed)\n  (use \"git restore <file>...\" to discard changes in working directory)\n"
			+ (changes.Any(change => change.Item.HasChanges || change.Item.HasUnknown) ? "  (commit or discard the untracked or modified content in submodules)\n" : ""), Red);
		bool hasUnknown = PrintNames('?', "Untracked files:", "include in what will be committed");
		PrintNames('!', "Ignored files:", "include in what will be committed", "-f ");
		if (!changes.Any(change => !change.IsConflict && change.Index is not (' ' or '?' or '!'))) {
			bool isChanged = conflicts.Count > 0 || changes.Any(change => change.Files is not (' ' or '?' or '!'));
			Say(isChanged ? "no changes added to commit (use \"git add\" and/or \"git commit -a\")\n" : hasUnknown ? "nothing added to commit but untracked files present (use \"git add\" to track)\n"
				: commit == null ? "nothing to commit (create/copy files and use \"git add\" to track)\n" : IsMerging ? "" : "nothing to commit, working tree clean\n");
		}
		return 0;

		string Name(string path)
		{
			string shown = isPorcelain ? path : ToRelative(path), quoted = Quote(shown);
			return quoted == shown && shown.Contains(' ') ? $"\"{shown}\"" : quoted;
		}

		bool PrintNames(char sign, string title, string use, string force = "")
		{
			var names = changes.Where(change => change.Index == sign).ToList();
			if (names.Count == 0)
				return false;
			Say($"{title}\n  (use \"git add {force}<file>...\" to {use})\n");
			foreach (Change change in names)
				Say($"\t{Color(Red)}{Quote(ToRelative(change.Path))}{Plain}\n");
			Say("\n");
			return true;
		}
	}
}
