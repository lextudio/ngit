using System.Globalization;
using System.Text;
using NGit;
using NGit.Dircache;
using NGit.Revwalk;
using NGit.Treewalk;
using NGit.Treewalk.Filter;

namespace LeXtudio.EmbeddedGit;

/// <summary>The commands that only read a repository.</summary>
partial class Command
{
	// ---- log and show

	const int MostInTerminal = 100;

	static string ToDate(PersonIdent who, string format = "ddd MMM d HH:mm:ss yyyy")
	{
		var offset = TimeSpan.FromMinutes(who.GetTimeZoneOffset());
		return DateTimeOffset.FromUnixTimeSeconds(TimeOf(who)).ToOffset(offset).ToString(format, CultureInfo.InvariantCulture) + ToZone(who, format.StartsWith('y') ? ":" : "");
	}

	static string ToZone(PersonIdent who, string middle = "")
	{
		int offset = Math.Abs(who.GetTimeZoneOffset());
		return $"{(middle == "" ? " " : "")}{(who.GetTimeZoneOffset() < 0 ? '-' : '+')}{offset / 60:00}{middle}{offset % 60:00}";
	}

	static long TimeOf(PersonIdent who) => who.GetWhenAsInstant().GetEpochSecond();

	ILookup<string, string>? names;

	/// <summary>The names that point to a commit, as " (HEAD -> main, origin/main)".</summary>
	string NamesOf(AnyObjectId id)
	{
		names ??= References().Where(reference => !reference.IsSymbolic()).Take(1000).Select(reference => (Target: Peel(Parse(reference.GetObjectId())), Name: reference.GetName()))
			.Where(found => found.Target is RevCommit)
			.ToLookup(found => found.Target.Name(), found => (found.Name == HeadName ? "HEAD -> " : found.Name.StartsWith("refs/tags/") ? "tag: " : "") + Shorten(found.Name));
		var all = names[id.Name()].OrderBy(name => name.StartsWith("HEAD ->") ? 0 : 1).ToList();
		return all.Count == 0 ? "" : $" ({string.Join(", ", all)})";
	}

	static IEnumerable<string> LinesOfMessage(string message) => LinesOf(message.TrimEnd('\n'));

	void PrintCommit(RevCommit commit, bool isShort)
	{
		string shown = isTerminal ? NamesOf(commit) : "";
		if (isShort) {
			Say($"{Color(Yellow)}{Short(commit)}{shown}{Plain} {commit.GetShortMessage()}\n");
			return;
		}
		Say($"{Color(Yellow)}commit {commit.Name()}{shown}{Plain}\n");
		if (commit.GetParentCount() > 1)
			Say($"Merge: {string.Join(' ', commit.GetParents().Select(Short))}\n");
		PersonIdent author = commit.GetAuthorIdent();
		Say($"Author: {author.GetName()} <{author.GetEmailAddress()}>\nDate:   {ToDate(author)}\n\n");
		foreach (string line in LinesOfMessage(commit.GetFullMessage()))
			Say(line == "" ? "\n" : $"    {line}\n");
	}

	string FormatPerson(PersonIdent who, char what, char kind) => what switch {
		'n' => who.GetName(), 'e' => who.GetEmailAddress(), 't' => TimeOf(who).ToString(), 'd' => ToDate(who), 'I' => ToDate(who, "yyyy-MM-dd'T'HH:mm:ss"),
		_ => throw Fail(128, $"fatal: this git does not know the placeholder %{kind}{what}"),
	};

	/// <summary>`step` is an entry of a list of what a reference was before, for %gd and %gs.</summary>
	void PrintFormatted(RevCommit commit, string format, (string Name, int Number, string Text)? step = null)
	{
		for (int i = 0; i < format.Length; i++) {
			if (format[i] != '%') {
				Say(format[i].ToString());
				continue;
			}
			char what = ++i < format.Length ? format[i] : ' ', more = i + 1 < format.Length ? format[i + 1] : ' ';
			string message = commit.GetFullMessage();
			if (what == 'x') {
				Put([ToByte(format, i + 1) ?? throw Fail(128, "fatal: %x needs two hexadecimal digits")]);
				i += 2;
				continue;
			}
			Say(what switch {
				'%' => "%", 'n' => "\n", 'H' => commit.Name(), 'h' => Short(commit), 'T' => commit.GetTree().Name(),
				'P' => string.Join(' ', commit.GetParents().Select(parent => parent.Name())), 'p' => string.Join(' ', commit.GetParents().Select(Short)),
				's' => commit.GetShortMessage(), 'b' => BodyOf(message), 'B' => message,
				'a' => FormatPerson(commit.GetAuthorIdent(), more, 'a'), 'c' => FormatPerson(commit.GetCommitterIdent(), more, 'c'),
				'g' when more is 'd' or 's' => step is not var (name, number, text) ? "" : more == 'd' ? $"{name}@{{{number}}}" : text,
				_ => throw Fail(128, $"fatal: this git does not know the placeholder %{what}{(what == 'g' ? more : "")}"),
			});
			if (what is 'a' or 'c' or 'g')
				i++;
		}

		static string BodyOf(string message)
		{
			message = message.TrimStart('\n');
			int end = message.IndexOf("\n\n", StringComparison.Ordinal);
			return end < 0 ? "" : message[end..].TrimStart('\n');
		}
	}

	/// <summary>What a commit changed against its first parent, or against nothing.</summary>
	List<Delta> CompareToParent(RevCommit commit, PathList paths) =>
		CompareTrees(commit.GetParentCount() > 0 ? ParseCommit(commit.GetParent(0)).GetTree() : null, commit.GetTree(), paths);

	Ref? FindAnyRef(string name)
	{
		try {
			return repository.FindRef(name);
		} catch (IOException) {
			return null;
		}
	}

	int LogSteps(string name, string format, string end, long limit)
	{
		Ref reference = FindAnyRef(name) ?? throw NotFound(name);
		int number = 0;
		foreach (ReflogEntry step in repository.GetRefDatabase().GetReflogReader(reference)?.GetReverseEntries() ?? new Sharpen.ArrayList<ReflogEntry>()) {
			if (number == limit)
				break;
			PrintFormatted(ParseCommit(step.GetNewId()), format, (Shorten(reference.GetName()), number++, step.GetComment()));
			Say(end);
		}
		return 0;
	}

	int Log(Arguments arguments)
	{
		string? format = arguments.Value("--pretty") ?? arguments.Value("--format");
		string end = arguments.Flag("-z") ? "\0" : "\n";
		bool hasSteps = arguments.Flag("-g", "--walk-reflogs"), hasInput = arguments.Flag("--stdin"), isSeparated = false, isByDate = arguments.Flag("--date-order"), isByBranch = arguments.Flag("--topo-order");
		arguments.Flag("--no-color");
		if (format is not null && (format.StartsWith("format:") || format.StartsWith("tformat:"))) {
			isSeparated = format[0] == 'f';
			format = format[(format.IndexOf(':') + 1)..];
		} else if (format is not null && !format.Contains('%'))
			throw Fail(128, $"fatal: this git does not know the format '{format}'");
		bool isShort = arguments.Flag("--oneline"), hasStat = arguments.Flag("--stat"), hasPatch = arguments.Flag("-p", "--patch"), all = arguments.Flag("--all");
		string? number = arguments.Value("-n", "--max-count") ?? arguments.TakeFirst(value => value.Length > 1 && value[0] == '-' && value[1..].All(char.IsAsciiDigit))?[1..];
		long limit = number == null ? -1 : long.TryParse(number, out long count) ? count : throw Fail(128, $"fatal: '{number}': not an integer");
		int separator = arguments.End(), first = 0;
		if (hasSteps) {
			if (format == null || arguments.Count > 1)
				throw Fail(129, "usage: git log -g --format=<format> [-n <number>] [<reference>]");
			return LogSteps(arguments.Count > 0 ? arguments[0] : "HEAD", format, end, limit);
		}

		using var walk = new RevWalk(repository);
		var starts = new List<(RevCommit Commit, bool IsHidden)>();
		while (first < arguments.Count && (separator < 0 || first < separator)) {
			string revision = arguments[first];
			bool isHidden = revision.StartsWith('^');
			if (FindRange(revision) is { } range) {
				if (range.HasBase)
					throw Fail(128, $"fatal: this git has no log of '{revision}', only of a range with two dots");
				Add(range.From, true, revision);
				Add(range.To, false, revision);
			} else if (TryFind(isHidden ? revision[1..] : revision) is { } id)
				Add(id, isHidden, revision);
			else if (separator >= 0 || !Exists(ToFullPath(revision)))
				throw NotFound(revision);
			else
				break;
			first++;
		}
		bool hasStart = first > 0 || all;
		if (all) {
			foreach (Ref reference in References()) {
				if (Peel(Parse(reference.GetObjectId())) is RevCommit)
					Add(reference.GetObjectId(), false, reference.GetName());
			}
			if (FindHead() is { } head)
				Add(head, false, "HEAD");
		}
		if (hasInput) {
			foreach (string line in LinesOf(Encoding.UTF8.GetString(run.ReadInput())).Select(line => line.TrimEnd('\r')).Where(line => line != "")) {
				bool isHidden = line.StartsWith('^');
				Add(TryFind(isHidden ? line[1..] : line) ?? throw Fail(128, $"fatal: bad revision '{line}'"), isHidden, line);
				hasStart = true;
			}
		}
		if (!hasStart)
			Add(FindHead() ?? throw Fail(128, "fatal: your current branch does not have any commits yet"), false, "HEAD");
		foreach (var (commit, isHidden) in starts) {
			if (isHidden)
				walk.MarkUninteresting(commit);
			else
				walk.MarkStart(commit);
		}
		if (isByBranch)
			walk.Sort(RevSort.TOPO_KEEP_BRANCH_TOGETHER);
		else if (isByDate) {
			walk.Sort(RevSort.COMMIT_TIME_DESC);
			walk.Sort(RevSort.TOPO, true);
		}
		PathList paths = ToPaths(arguments, first);
		if (!paths.IsAll) {
			walk.SetRewriteParents(false);
			walk.SetTreeFilter(AndTreeFilter.Create(PathFilterGroup.CreateFromStrings(paths.Paths), TreeFilter.ANY_DIFF));
		}

		bool isLimited = limit < 0 && isTerminal;
		if (isLimited)
			limit = MostInTerminal; // There is no pager.
		for (long shown = 0; walk.Next() is { } next;) {
			if (shown++ == limit) {
				if (isLimited)
					SayError($"(The latest {MostInTerminal} commits. git log -n <number> shows more.)\n");
				break;
			}
			RevCommit commit = ParseCommit(next);
			if (shown > 1 && (format != null ? isSeparated : !isShort))
				Say(format != null ? end : "\n");
			if (format != null) {
				PrintFormatted(commit, format);
				if (!isSeparated)
					Say(end);
			} else
				PrintCommit(commit, isShort);
			if ((hasStat || hasPatch) && commit.GetParentCount() < 2) {
				Say(isShort ? "" : "\n");
				Print(CompareToParent(commit, paths), new() { HasStat = hasStat, HasPatch = hasPatch, HasRenames = true });
			}
			commit.DisposeBody();
		}
		return 0;

		void Add(ObjectId id, bool isHidden, string name)
		{
			RevObject found = walk.Peel(walk.ParseAny(id));
			starts.Add((found as RevCommit ?? throw Fail(128, $"fatal: '{name}' is not a commit"), isHidden));
		}
	}

	void PrintTree(ObjectId tree, string folder, bool isRecursive)
	{
		using var walk = new TreeWalk(repository);
		walk.AddTree(tree);
		walk.SetRecursive(isRecursive);
		while (walk.Next())
			PrintTreeEntry(walk, Quote(folder + walk.GetPathString()));
	}

	void PrintTreeEntry(TreeWalk walk, string name)
	{
		int mode = walk.GetRawMode(0);
		Say($"{Octal(mode)} {Constants.TypeString(FileMode.FromBits(mode).GetObjectType())} {walk.GetObjectId(0).Name()}\t{name}\n");
	}

	int Show(Arguments arguments)
	{
		bool hasStat = arguments.Flag("--stat"), isShort = arguments.Flag("--oneline"), hasNames = arguments.Flag("--name-only"), hasKinds = arguments.Flag("--name-status");
		arguments.End();
		RevObject found = FindObject(arguments.Count > 0 ? arguments[0] : "HEAD");
		while (found is RevTag tag) {
			if (!isShort) {
				Say($"{Color(Yellow)}tag {tag.GetTagName()}{Plain}\n");
				if (tag.GetTaggerIdent() is { } who)
					Say($"Tagger: {who.GetName()} <{who.GetEmailAddress()}>\nDate:   {ToDate(who)}\n");
				Say($"\n{tag.GetFullMessage()}\n");
			}
			found = Parse(tag.GetObject());
		}
		if (found is RevCommit commit) {
			PrintCommit(commit, isShort);
			if (commit.GetParentCount() < 2 || hasStat || hasNames || hasKinds) { // The changes of a merge are not shown.
				Say(isShort ? "" : "\n");
				Print(CompareToParent(commit, ToPaths(arguments, 1)), new() { HasStat = hasStat && !hasNames && !hasKinds, HasNames = hasNames, HasKinds = hasKinds, HasPatch = !hasStat && !hasNames && !hasKinds, HasRenames = true });
			}
		} else if (found is RevTree tree)
			PrintTree(tree, "", false);
		else
			Put(ReadBlob(found));
		return 0;
	}

	// ---- blame

	int Blame(Arguments arguments)
	{
		bool isPorcelain = arguments.Flag("--porcelain", "-p");
		arguments.End();
		if (arguments.Count != 1)
			throw Fail(129, "usage: git blame [--porcelain] <file>");
		string path = ToRepositoryPath(arguments[0]);
		if (FindHead() is not { } head || TreeWalk.ForPath(repository, path, head.GetTree()) is not { } found || FileMode.TREE.Equals(found.GetRawMode(0)))
			throw Fail(128, $"fatal: no such path '{path}' in HEAD");
		found.Close();
		var text = new NGit.Diff.RawText(ReadWorkingFile(path)); // With the line ends that the repository has.
		using var generator = new NGit.Blame.BlameGenerator(repository, path);
		generator.SetDiffAlgorithm(NGit.Diff.DiffAlgorithm.GetAlgorithm(NGit.Diff.DiffAlgorithm.SupportedAlgorithm.MYERS));
		generator.Push(null, head);
		generator.Push(null, text);
		NGit.Blame.BlameResult blame = generator.ComputeBlameResult();
		if (blame == null)
			return 0; // An empty file.
		long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
		var shown = new HashSet<string>();
		for (int line = 0; line < text.Size();) {
			RevCommit? commit = blame.GetSourceCommit(line);
			string from = blame.GetSourcePath(line) ?? path;
			int start = commit == null ? line : blame.GetSourceLine(line), length = 1;
			while (line + length < text.Size() && blame.GetSourceCommit(line + length) == commit && (commit == null || blame.GetSourceLine(line + length) == start + length && blame.GetSourcePath(line + length) == from))
				length++;
			string id = commit?.Name() ?? none.Name();
			if (commit != null)
				parser!.ParseBody(commit = ParseCommit(commit));
			PersonIdent? author = commit?.GetAuthorIdent();
			for (int n = 0; n < length; n++, line++) {
				var content = LineOf(text, line);
				if (isPorcelain) {
					Say($"{id} {start + n + 1} {line + 1}{(n == 0 ? $" {length}" : "")}\n");
					if (n == 0 && shown.Add(id)) {
						Say(author == null ? $"author Not Committed Yet\nauthor-mail <not.committed.yet>\nauthor-time {now}\nauthor-tz +0000\nsummary Version of {path} from {path}\nfilename {path}\n"
							: $"author {author.GetName()}\nauthor-mail <{author.GetEmailAddress()}>\nauthor-time {TimeOf(author)}\nauthor-tz{ToZone(author)}\nsummary {commit!.GetShortMessage()}\nfilename {from}\n");
					}
					Say("\t");
				} else {
					string name = author?.GetName() ?? "Not Committed Yet", date = DateTimeOffset.FromUnixTimeSeconds(author == null ? now : TimeOf(author)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
					Say($"{id[..8]} ({(name.Length > 20 ? name[..20] : name),-20} {date} {line + 1,4}) ");
				}
				Put(content.EndsWith((byte)'\n') ? content[..^1] : content);
				Say("\n");
			}
		}
		return 0;
	}

	// ---- Objects

	int LsTree(Arguments arguments)
	{
		bool isRecursive = arguments.Flag("-r");
		arguments.End();
		if (arguments.Count == 0)
			throw Fail(129, "usage: git ls-tree [-r] <revision> [<path>...]");
		ObjectId tree = ToTree(FindObject(arguments[0]), arguments[0]);
		if (arguments.Count == 1) {
			if (root != null && ToRepositoryPath(".") is { Length: > 0 } folder && TreeWalk.ForPath(repository, folder, tree) is { } below) {
				tree = below.GetObjectId(0);
				below.Close();
			}
			PrintTree(tree, "", isRecursive);
		}
		foreach (string path in arguments.From(1)) {
			using TreeWalk? walk = TreeWalk.ForPath(repository, ToRepositoryPath(path), tree);
			if (walk == null)
				continue;
			if (isRecursive && FileMode.TREE.Equals(walk.GetRawMode(0)))
				PrintTree(walk.GetObjectId(0), path + "/", true);
			else // The path as it was given, from the current folder.
				PrintTreeEntry(walk, path);
		}
		return 0;
	}

	int CatFile(Arguments arguments)
	{
		string? format = arguments.Flag("--batch-check") ? "%(objectname) %(objecttype) %(objectsize)" : arguments.Value("--batch-check");
		if (format != null) { // A line for each object that the input names.
			arguments.End();
			foreach (string line in LinesOf(Encoding.UTF8.GetString(run.ReadInput())).Select(line => line.TrimEnd('\r')).Where(line => line != "")) {
				if (TryFind(line) is not { } id) {
					Say($"{line} missing\n");
					continue;
				}
				ObjectLoader about = repository.Open(id);
				string shown = format.Replace("%(objectname)", id.Name()).Replace("%(objecttype)", Constants.TypeString(about.GetType())).Replace("%(objectsize)", about.GetSize().ToString());
				if (shown.Contains("%("))
					throw Fail(128, $"fatal: this git does not know the field '{shown[shown.IndexOf("%(", StringComparison.Ordinal)..]}'");
				Say(shown + "\n");
			}
			return 0;
		}
		bool hasType = arguments.Flag("-t"), hasSize = arguments.Flag("-s"), isPretty = arguments.Flag("-p"), isQuestion = arguments.Flag("-e");
		arguments.End();
		if (arguments.Count != (hasType || hasSize || isPretty || isQuestion ? 1 : 2))
			throw Fail(129, "usage: git cat-file (-t | -s | -p | -e | <type>) <object>");
		if (isQuestion)
			return TryFind(arguments[0]) == null ? 1 : 0;
		RevObject found = FindObject(arguments[^1]);
		if (arguments.Count == 2) {
			if (arguments[0] == "tree")
				found = parser!.ParseTree(ToTree(found, arguments[1]));
			else if (arguments[0] != "tag")
				found = Peel(found);
			if (TypeOf(found) != arguments[0])
				throw Fail(128, $"fatal: git cat-file {arguments[1]}: bad file");
		}
		ObjectLoader content = repository.Open(found);
		if (hasType)
			Say(TypeOf(found) + "\n");
		else if (hasSize)
			Say($"{content.GetSize()}\n");
		else if (isPretty && found is RevTree)
			PrintTree(found, "", false);
		else
			Put(ReadBlob(found));
		return 0;
	}

	int LsFiles(Arguments arguments)
	{
		bool isUnmerged = arguments.Flag("-u", "--unmerged"), hasIds = arguments.Flag("-s", "--stage") | isUnmerged, isZ = arguments.Flag("-z");
		arguments.End();
		PathList paths = ToPaths(arguments, 0);
		foreach (DirCacheEntry entry in Entries(repository.ReadDirCache())) {
			string path = entry.GetPathString();
			if (isUnmerged && entry.GetStage() == 0 || !paths.Includes(path))
				continue;
			if (hasIds)
				Say($"{Octal(entry.GetRawMode())} {entry.GetObjectId().Name()} {entry.GetStage()}\t");
			Say(isZ ? path + "\0" : Quote(path) + "\n");
		}
		return 0;
	}

	int RevParse(Arguments arguments)
	{
		bool hasName = arguments.Flag("--abbrev-ref", "--abbrev-ref=strict", "--abbrev-ref=loose"), isShort = arguments.Flag("--short"), isTest = arguments.Flag("--verify") && isQuiet;
		if (arguments.Value("--path-format") is { } form && form != "absolute")
			throw Fail(129, "error: this git gives only full paths");
		foreach (string question in arguments.From(0)) { // The answers come in this order.
			string? answer = question switch {
				"--show-toplevel" => root == null ? throw Fail(128, "fatal: this operation must be run in a work tree") : root[..^1],
				"--show-prefix" => ToRepositoryPath(".") is { Length: > 0 } folder ? folder + "/" : "",
				"--git-dir" or "--absolute-git-dir" => ToSlashes(repository.GetDirectory().GetPath()),
				"--git-common-dir" => ToSlashes(repository.GetCommonDirectory().GetPath()),
				"--is-inside-work-tree" => root == null ? "false" : "true",
				"--" => null,
				_ when question.StartsWith('-') => throw Fail(129, $"error: option `{question}' is not known here"),
				_ => "",
			};
			if (answer == null)
				continue;
			if (question.StartsWith('-')) {
				Say(answer + "\n");
				continue;
			}
			if (hasName && FindAnyRef(question) is { } reference) {
				Say(Shorten(reference.GetLeaf().GetName()) + "\n");
				continue;
			}
			if (isTest && TryFind(question) == null)
				return 1;
			ObjectId id = Find(question);
			Say((isShort ? Short(id) : id.Name()) + "\n");
		}
		return 0;
	}
}
