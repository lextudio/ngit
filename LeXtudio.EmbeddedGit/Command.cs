using System.Text;
using NGit;
using NGit.Revwalk;
using NGit.Storage.File;

namespace LeXtudio.EmbeddedGit;

/// <summary>Ends the command with this text for the user.</summary>
sealed class CommandException(int code, string message) : Exception(message)
{
	public int Code => code;
}

/// <summary>What is left of the command line.</summary>
sealed class Arguments(IEnumerable<string> values, int separator = -1)
{
	readonly List<string> values = [.. values];
	/// <summary>The place of "--", or the count.</summary>
	public int Separator { get; private set; } = separator < 0 ? values.Count() : separator;
	public int Count => values.Count;
	public string this[int place] => values[place];
	public IEnumerable<string> From(int first) => values.Skip(first);

	void Take(int place, int count)
	{
		values.RemoveRange(place, count);
		Separator -= count;
	}

	/// <summary>Takes the options out, and says whether one was there.</summary>
	public bool Flag(params string[] names)
	{
		int before = Separator;
		for (int i = Separator - 1; i >= 0; i--) {
			if (names.Contains(values[i]))
				Take(i, 1);
		}
		return Separator < before;
	}

	/// <summary>Takes the first `name value` or `name=value` out.</summary>
	public string? Value(params string[] names)
	{
		for (int i = 0; i < Separator; i++) {
			string argument = values[i];
			if (names.FirstOrDefault(name => name.StartsWith("--") && argument.StartsWith(name + "=", StringComparison.Ordinal)) is { } start) {
				Take(i, 1);
				return argument[(start.Length + 1)..];
			}
			if (!names.Contains(argument))
				continue;
			if (i + 1 >= Separator)
				throw new CommandException(129, $"error: option `{argument}' requires a value");
			string value = values[i + 1];
			Take(i, 2);
			return value;
		}
		return null;
	}

	/// <summary>Takes the first option that fits.</summary>
	public string? TakeFirst(Func<string, bool> fits)
	{
		int place = values.FindIndex(0, Separator, value => fits(value));
		if (place < 0)
			return null;
		string found = values[place];
		Take(place, 1);
		return found;
	}

	public string TakeCommand()
	{
		string command = values[0];
		Take(0, 1);
		return command;
	}

	/// <summary>Fails if there is an option left, takes "--" out, and gives the place where it was, or -1.</summary>
	public int End()
	{
		if (values.Take(Separator).FirstOrDefault(value => value.Length > 1 && value[0] == '-') is { } unknown)
			throw new CommandException(129, $"error: option `{unknown}' is not known here");
		if (Separator == values.Count)
			return -1;
		values.RemoveAt(Separator);
		return Separator;
	}

	/// <summary>Paths that came another way than on the command line.</summary>
	public void AddPaths(IEnumerable<string> paths)
	{
		Separator = values.Count;
		values.Add("--");
		values.AddRange(paths);
	}
}

/// <summary>
/// The program `git`: what an IDE and a user of its terminal need of it, on NGit. Options and output are those of the real one.
/// There is an object for each command.
/// </summary>
sealed partial class Command(Run run, GitHost host, string folder) : IDisposable
{
	const string Red = "\x1b[31m", Green = "\x1b[32m", Yellow = "\x1b[33m", Cyan = "\x1b[36m", Bold = "\x1b[1m";
	bool IsCancelled => run.IsCancelled;
	readonly bool isTerminal = host.IsTerminal;
	/// <summary>-q, which every command knows.</summary>
	bool isQuiet;
	/// <summary>What is done here is only a part of something else.</summary>
	bool isMuted;
	/// <summary>--literal-pathspecs: paths are never patterns.</summary>
	bool isLiteral;
	Repository? opened;
	Repository repository => opened!;
	/// <summary>The working tree, with "/" at its end, or null.</summary>
	string? root;
	RevWalk? parser;

	// ---- Output

	void Put(ReadOnlySpan<byte> bytes) => Write(false, bytes);
	void Say(string text) => Put(Encoding.UTF8.GetBytes(text));
	void SayError(string text) => Write(true, Encoding.UTF8.GetBytes(text));
	void Write(bool isError, ReadOnlySpan<byte> bytes)
	{
		if (!isMuted)
			run.Write(isError, bytes);
	}
	void Note(string text)
	{
		if (!isQuiet)
			SayError(text);
	}
	string Color(string code) => isTerminal ? code : "";
	string Plain => Color("\x1b[0m");

	static CommandException Fail(int code, string message) => new(code, message);

	// ---- The commands

	static readonly (string Name, Func<Command, Arguments, int> Run, bool NeedsRepository, string? Help)[] commands = [
		("clone", (c, a) => c.Clone(a), false, "copy a repository: git clone https://github.com/<owner>/<name>"),
		("status", (c, a) => c.Status(a), true, "what has changed"),
		("diff", (c, a) => c.Diff(a), true, "the changes as text; --staged, --stat"),
		("add", (c, a) => c.Add(a), true, "stage files for the next commit; -A for all"),
		("commit", (c, a) => c.Commit(a), true, "commit what is staged: -m \"message\"; -a, --amend"),
		("pull", (c, a) => c.Pull(a), true, "get the commits of the remote branch and merge them"),
		("push", (c, a) => c.Push(a), true, "send your commits; -u origin <branch> for a new branch"),
		("fetch", (c, a) => c.Fetch(a), true, "get the commits of the remote, and merge nothing"),
		("merge", (c, a) => c.Merge(a), true, "merge a branch into this one; --abort"),
		("rebase", (c, a) => c.Rebase(a), true, "make your commits again on top of another branch; --continue, --abort"),
		("cherry-pick", (c, a) => c.PlayAgain(a, false), true, "make the change of a commit here too; -x, -n, --continue, --abort"),
		("revert", (c, a) => c.PlayAgain(a, true), true, "take back the change of a commit with a new one"),
		("branch", (c, a) => c.Branch(a), true, "list, create, rename (-m) and delete (-d) branches; -a, -v"),
		("switch", (c, a) => c.Switch(a), true, "go to another branch; -c <name> for a new one"),
		("checkout", (c, a) => c.Checkout(a), true, "go to a branch or commit, or take back files"),
		("restore", (c, a) => c.Restore(a), true, "take back changes of files; --staged"),
		("reset", (c, a) => c.Reset(a), true, "unstage, or go back to a commit; --soft, --hard"),
		("rm", (c, a) => c.Remove(a), true, "remove files; --cached keeps them on the disk"),
		("log", (c, a) => c.Log(a), true, "the commits; -n <number>, --oneline, --stat, a path"),
		("show", (c, a) => c.Show(a), true, "one commit, or <commit>:<file>"),
		("blame", (c, a) => c.Blame(a), true, "who wrote each line of a file"),
		("stash", (c, a) => c.Stash(a), true, "put changes aside: push, list, show, pop, apply, drop, clear"),
		("tag", (c, a) => c.Tag(a), true, "list, create and delete (-d) tags; -m \"message\""),
		("clean", (c, a) => c.Clean(a), true, "delete files that git does not know: -f; -d for folders too"),
		("apply", (c, a) => c.Apply(a), true, "make the changes of a patch; --cached for the index only"),
		("remote", (c, a) => c.Remote(a), true, "the remotes; -v, add, remove, set-url"),
		("submodule", (c, a) => c.Submodule(a), true, "status, update"),
		("config", (c, a) => c.Config(a), false, "read and write settings; --global, --list"),
		("init", (c, a) => c.Init(a), false, "a new repository in a folder"),
		("ls-files", (c, a) => c.LsFiles(a), true, "the files of the index"),
		("ls-remote", (c, a) => c.LsRemote(a), true, "the branches and tags of a remote; --tags, --heads"),
		("for-each-ref", (c, a) => c.ForEachRef(a), true, "the branches and tags here; --format, --merged, --points-at"),
		("diff-tree", (c, a) => c.DiffTree(a), true, "what differs between two commits; --raw, --numstat, -p"),
		("ls-tree", (c, a) => c.LsTree(a), true, "the files of a commit"),
		("cat-file", (c, a) => c.CatFile(a), true, "an object"),
		("rev-parse", (c, a) => c.RevParse(a), true, "the id of a revision"),
		("help", (c, _) => c.Help(), false, "this list"),
		("--help", (c, _) => c.Help(), false, null),
		("version", (c, _) => c.Version(), false, null),
		("--version", (c, _) => c.Version(), false, null),
	];

	static readonly string[] missing = ["bisect", "worktree", "am"];

	int Help()
	{
		Say("A git that needs no installation:\n\n");
		foreach (var (name, _, _, help) in commands) {
			if (help != null)
				Say($"   {name,-12} {help}\n");
		}
		Say("\nIt has no hooks, Git LFS and SSH.\n");
		return 0;
	}

	int Version()
	{
		Say("git version 2.0.0 (embedded-git, NGit)\n");
		return 0;
	}

	public int Execute(string[] arguments)
	{
		int code;
		try {
			code = Find(arguments);
		} catch (Exception e) when (!run.IsCancelled && FindReason(e) is { } reason) {
			SayError(reason.Message + "\n");
			code = reason.Code;
		} catch (Exception e) when (e is not OperationCanceledException && !run.IsCancelled) {
			if (Environment.GetEnvironmentVariable("EMBEDDED_GIT_TRACE") != null)
				SayError(e + "\n");
			SayError($"fatal: {TextOf(e)}\n");
			code = 128;
		} catch (Exception) when (run.IsCancelled) {
			return 128; // The caller throws.
		}
		run.Flush(isLast: true);
		return code;
	}

	/// <summary>NGit puts exceptions into others.</summary>
	static CommandException? FindReason(Exception? e) => e == null ? null : e as CommandException ?? FindReason(e.InnerException);

	/// <summary>The innermost reason is the one that says what is wrong.</summary>
	static string TextOf(Exception e)
	{
		while (e.InnerException is { Message.Length: > 0 } inner)
			e = inner;
		return e.Message;
	}

	/// <summary>Settings for one command come first. The IDE turns off with them what would start other programs, and nothing does here.</summary>
	int Find(string[] arguments)
	{
		folder = ToRealPath(folder);
		int at = 0;
		for (; at < arguments.Length; at++) {
			bool hasNext = at + 1 < arguments.Length;
			if (arguments[at] == "-c" && hasNext)
				at++;
			else if (arguments[at] == "-C" && hasNext) {
				folder = ToRealPath(ToFullPath(arguments[++at]));
				if (!Directory.Exists(folder))
					throw Fail(128, $"fatal: cannot change to '{arguments[at]}': No such file or directory");
			} else if (arguments[at] == "--literal-pathspecs")
				isLiteral = true;
			else if (arguments[at] is not ("--no-pager" or "--no-optional-locks"))
				break;
		}
		if (at == arguments.Length)
			return Help();
		string name = arguments[at];
		foreach (var command in commands) {
			if (command.Name != name)
				continue;
			Arguments rest = Split(arguments[(at + 1)..]);
			OpenRepository();
			if (opened == null && command.NeedsRepository)
				throw Fail(128, "fatal: not a git repository (or any of the parent directories): .git");
			isQuiet = rest.Flag("-q", "--quiet");
			return command.Run(this, rest);
		}
		throw Fail(1, missing.Contains(name) ? $"error: the built-in git cannot do this: it has no {name}." : $"git: '{name}' is not a command of this git. See 'git help'.");
	}

	/// <summary>Makes "-a -m text" of "-am text", as each command looks for its options one by one.</summary>
	static Arguments Split(string[] values)
	{
		var all = new List<string>();
		int separator = -1;
		bool isValue = false;
		foreach (string value in values) {
			if (separator < 0 && value == "--")
				separator = all.Count;
			if (separator >= 0 || isValue || value.Length < 2 || value[0] != '-' || value[1] is '-' or (>= '0' and <= '9') or 'u' or 'U') {
				all.Add(value);
				isValue = false;
				continue;
			}
			for (int i = 1; i < value.Length; i++) {
				all.Add("-" + value[i]);
				isValue = value[i] is 'm' or 'n' or 'b' or 'c';
				if (!isValue || i + 1 == value.Length)
					continue;
				all.Add(value[(i + 1)..]);
				isValue = false;
				break;
			}
		}
		return new(all, separator < 0 ? all.Count : separator);
	}

	void OpenRepository()
	{
		MendRepository();
		var builder = (FileRepositoryBuilder)new FileRepositoryBuilder().FindGitDir(new Sharpen.File(folder));
		if (builder.GetGitDir() != null)
			Use(builder.Build());
	}

	void Use(Repository repository)
	{
		Close();
		opened = repository;
		root = repository.IsBare() ? null : ToSlashes(repository.GetWorkTree().GetPath()).TrimEnd('/') + "/";
		parser = new(repository);
	}

	void Close()
	{
		parser?.Close();
		opened?.Close();
		parser = null;
		opened = null;
	}

	public void Dispose() => Close();

	/// <summary>Some file systems keep no empty folders, and a repository without these is none.</summary>
	void MendRepository()
	{
		for (string? at = folder; at != null; at = Path.GetDirectoryName(at)) {
			if (!File.Exists(Path.Combine(at, ".git", "HEAD")))
				continue;
			foreach (string name in (string[])["objects", "refs/heads", "refs/tags"])
				Directory.CreateDirectory(Path.Combine(at, ".git", name));
			return;
		}
	}

	// ---- Paths. They have "/", also on Windows.

	static string ToSlashes(string path) => OperatingSystem.IsWindows() ? path.Replace('\\', '/') : path;

	/// <summary>From the folder of the command, without "." and "..".</summary>
	string ToFullPath(string path)
	{
		string full = ToSlashes(Path.GetFullPath(path, folder));
		return full.Length > 1 ? full.TrimEnd('/') : full;
	}

	static string ToRealPath(string path) => Directory.Exists(path) ? ToSlashes(new Sharpen.File(path).GetCanonicalPath()) : path;

	/// <summary>The path from the working tree's root.</summary>
	string ToRepositoryPath(string path)
	{
		if (root == null)
			throw Fail(128, "fatal: this operation must be run in a work tree");
		string full = ToFullPath(path);
		var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
		return full.StartsWith(root, comparison) ? full[root.Length..] : full.Length == root.Length - 1 && root.StartsWith(full, comparison) ? ""
			: throw Fail(128, $"fatal: {path}: '{path}' is outside repository at '{root[..^1]}'");
	}

	/// <summary>As ToRepositoryPath, but "" is all.</summary>
	PathList ToPaths(Arguments arguments, int first, bool hasPatterns = false)
	{
		string[] paths = [.. arguments.From(first).Select(ToRepositoryPath)];
		return new(paths.Contains("") ? [] : paths, hasPatterns && !isLiteral);
	}

	static bool Exists(string path) => File.Exists(path) || Directory.Exists(path) || new FileInfo(path).LinkTarget != null;

	/// <summary>The content, or where a link leads.</summary>
	static byte[] ReadFile(string path) => new FileInfo(path).LinkTarget is { } target ? Encoding.UTF8.GetBytes(ToSlashes(target)) : File.ReadAllBytes(path);

	string ReadText(string file) => Encoding.UTF8.GetString(file == "-" ? run.ReadInput() : ReadFile(ToFullPath(file)));

	string InGitFolder(string name) => Path.Combine(repository.GetDirectory().GetPath(), name);

	static bool Has(FileMode mode, int bits) => mode.Equals(bits);
	static bool IsLink(int mode) => Has(FileMode.SYMLINK, mode);
	static bool IsModule(int mode) => Has(FileMode.GITLINK, mode);
	static bool IsProgram(int mode) => Has(FileMode.EXECUTABLE_FILE, mode);
	static string Octal(int mode) => Convert.ToString(mode, 8).PadLeft(6, '0');

	/// <summary>Those above a file of the working tree, given as the repository names it.</summary>
	void DeleteEmptyFolders(string path)
	{
		while (path.LastIndexOf('/') is var slash and > 0) {
			path = path[..slash];
			string full = root + path;
			if (Directory.Exists(full) && (Directory.EnumerateFileSystemEntries(full).Any() || new DirectoryInfo(full).LinkTarget != null))
				return;
			if (Directory.Exists(full))
				Directory.Delete(full);
		}
	}

	// ---- Objects

	static string Short(AnyObjectId id) => id.Name()[..7];
	static bool IsZero(AnyObjectId? id) => id == null || id.Equals((object)ObjectId.ZeroId());

	/// <summary>The object that a revision means, or null.</summary>
	ObjectId? TryFind(string revision)
	{
		try {
			ObjectId? id;
			if (revision.StartsWith(':')) { // The index: ":file" or ":2:file".
				bool hasStage = revision.Length > 3 && revision[2] == ':' && revision[1] is >= '0' and <= '3';
				string path = revision[(hasStage ? 3 : 1)..];
				int stage = hasStage ? revision[1] - '0' : 0;
				id = Entries(repository.ReadDirCache()).FirstOrDefault(entry => entry.GetStage() == stage && entry.GetPathString() == path)?.GetObjectId();
			} else
				id = repository.Resolve(revision.EndsWith(':') ? revision[..^1] + "^{tree}" : revision);
			return id != null && repository.GetObjectDatabase().Has(id) ? id : null;
		} catch (Exception e) when (e is not (CommandException or OperationCanceledException)) {
			return null;
		}
	}

	static CommandException NotFound(string revision) => Fail(128, $"fatal: ambiguous argument '{revision}': unknown revision or path not in the working tree.");

	ObjectId Find(string revision) => TryFind(revision) ?? throw NotFound(revision);
	RevObject FindObject(string revision) => Parse(Find(revision));
	RevCommit FindCommit(string revision) => Peel(FindObject(revision)) as RevCommit ?? throw Fail(128, $"fatal: '{revision}' is not a commit");

	RevObject Parse(ObjectId id)
	{
		RevObject found = parser!.ParseAny(id);
		parser.ParseBody(found);
		return found;
	}
	RevCommit ParseCommit(ObjectId id)
	{
		RevCommit commit = parser!.ParseCommit(id);
		parser.ParseBody(commit);
		return commit;
	}

	RevObject Peel(RevObject from)
	{
		while (from is RevTag tag)
			from = Parse(tag.GetObject());
		return from;
	}

	/// <summary>The tree of a commit, a tag or a tree.</summary>
	ObjectId ToTree(RevObject from, string name) => Peel(from) switch { RevCommit commit => commit.GetTree(), RevTree tree => tree, _ => throw Fail(128, $"fatal: '{name}' is not a tree") };

	/// <summary>Null before the first commit.</summary>
	RevCommit? FindHead() => repository.ExactRef("HEAD")?.GetObjectId() is { } id ? ParseCommit(id) : null;

	/// <summary>The full name of the current branch, or null if there is none.</summary>
	string? HeadName => repository.ExactRef("HEAD") is { } head && head.IsSymbolic() ? head.GetTarget().GetName() : null;

	Ref? FindRef(string name) => NGit.Repository.IsValidRefName(name) ? repository.ExactRef(name) : null;
	Ref? FindBranch(string name) => FindRef("refs/heads/" + name);
	Ref? FindRemoteBranch(string name) => FindRef("refs/remotes/" + name);

	byte[] ReadBlob(ObjectId id)
	{
		using var bytes = new MemoryStream();
		repository.Open(id).CopyTo(new Sharpen.NetOutputStream(bytes));
		return bytes.ToArray();
	}

	static IEnumerable<string> LinesOf(string text)
	{
		for (int at = 0; at < text.Length;) {
			int end = text.IndexOf('\n', at);
			yield return end < 0 ? text[at..] : text[at..end];
			at = end < 0 ? text.Length : end + 1;
		}
	}

	static string Plural(long count, string one) => $"{count} {one}{(count == 1 ? "" : "s")}";
}

/// <summary>Paths that a command is limited to. None are all.</summary>
sealed class PathList(string[] paths, bool hasPatterns)
{
	readonly System.Text.RegularExpressions.Regex?[] patterns = [.. paths.Select(path => hasPatterns && path.AsSpan().ContainsAny("*?[") ? ToPattern(path) : null)];
	readonly bool[] found = new bool[paths.Length];

	public static readonly PathList All = new([], false);

	public string[] Paths => paths;
	public bool IsAll => paths.Length == 0;
	/// <summary>That NGit can look for by itself.</summary>
	public bool IsPlain => patterns.All(pattern => pattern == null);
	/// <summary>Those that no file had.</summary>
	public IEnumerable<string> Missing => paths.Where((_, i) => !found[i]);

	public bool Includes(string path)
	{
		bool isIncluded = IsAll;
		for (int i = 0; i < paths.Length; i++) {
			if (IsAt(path, paths[i]) || patterns[i]?.IsMatch(path) == true)
				isIncluded = found[i] = true;
		}
		return isIncluded;
	}

	/// <summary>Whether a folder can have such files.</summary>
	public bool Reaches(string folder) => IsAll || !IsPlain || paths.Any(path => IsAt(folder, path) || IsAt(path, folder));

	/// <summary>The path itself, or something below it.</summary>
	public static bool IsAt(string path, string above) => path.StartsWith(above, StringComparison.Ordinal) && (path.Length == above.Length || path[above.Length] == '/' || above.EndsWith('/'));

	public static bool Fits(string name, string pattern) => ToPattern(pattern, false).IsMatch(name);

	/// <summary>In a pattern of git "*" is also for "/".</summary>
	static System.Text.RegularExpressions.Regex ToPattern(string text, bool hasBelow = true)
	{
		var pattern = new StringBuilder("^");
		for (int i = 0; i < text.Length; i++) {
			int end = text[i] == '[' ? text.IndexOf(']', Math.Min(i + 2, text.Length)) : -1;
			if (end > 0) {
				string set = text[(i + 1)..end];
				pattern.Append(set[0] is '!' or '^' ? "[^" : "[").Append((set[0] is '!' or '^' ? set[1..] : set).Replace("\\", "\\\\").Replace("[", "\\[")).Append(']');
				i = end;
			} else
				pattern.Append(text[i] switch { '*' => ".*", '?' => ".", _ => System.Text.RegularExpressions.Regex.Escape(text[i].ToString()) });
		}
		return new(pattern.Append(hasBelow ? "(/.*)?$" : "$").ToString(), System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
	}
}
