using System.Text;
using NGit.Diff;

namespace LeXtudio.EmbeddedGit;

/// <summary>What of the differences a command shows.</summary>
sealed class Format
{
	public bool HasPatch, HasStat, HasShortStat, HasRaw, HasNumbers, HasNames, HasKinds, IsZ, HasRenames, HasFullIds, HasSummary;
	public int Context = 3;
	public string OldPrefix = "a/", NewPrefix = "b/";
	public bool HasAny => HasPatch || HasStat || HasShortStat || HasRaw || HasNumbers || HasNames || HasKinds;
}

/// <summary>Lines `OldStart` to `OldEnd` of a text became those from `NewStart` to `NewEnd`, counted from 0.</summary>
record struct TextChange(int OldStart, int OldEnd, int NewStart, int NewEnd);

partial class Command
{
	// ---- Two texts

	/// <summary>The changes, each where a person would see it.</summary>
	List<TextChange> Compare(RawText old, RawText @new)
	{
		string? wanted = repository.GetConfig().GetString("diff", null, "algorithm");
		// Myers' way takes too long for big texts that have little in common.
		bool isHistogram = wanted is "histogram" or "patience" || (double)old.Size() * @new.Size() > 4e8;
		var edits = DiffAlgorithm.GetAlgorithm(isHistogram ? DiffAlgorithm.SupportedAlgorithm.HISTOGRAM : DiffAlgorithm.SupportedAlgorithm.MYERS).Diff(RawTextComparator.DEFAULT, old, @new);
		return Arrange([.. edits.Select(edit => new TextChange(edit.GetBeginA(), edit.GetEndA(), edit.GetBeginB(), edit.GetEndB()))], old, @new);
	}

	/// <summary>
	/// Lines that were added or removed beside equal ones can be taken a few lines earlier or later. A change goes where it makes one with another change,
	/// and otherwise to a good place for a reader.
	/// </summary>
	static List<TextChange> Arrange(List<TextChange> changes, RawText old, RawText @new)
	{
		var kept = new List<TextChange>();
		for (int i = 0; i < changes.Count; i++) {
			TextChange change = changes[i];
			while (true) {
				bool isNew = change.OldStart == change.OldEnd;
				RawText text = isNew ? @new : old;
				int start = isNew ? change.NewStart : change.OldStart, end = isNew ? change.NewEnd : change.OldEnd;
				int roomUp = change.OldStart - (kept.Count > 0 ? kept[^1].OldEnd : 0), roomDown = (i + 1 < changes.Count ? changes[i + 1].OldStart : old.Size()) - change.OldEnd;
				int up = 0, down = 0;
				if (!isNew && change.NewStart != change.NewEnd) {
					if (roomUp > 0 || kept.Count == 0)
						break;
				} else {
					while (up < roomUp && RawTextComparator.DEFAULT.Equals(text, start - 1 - up, text, end - 1 - up))
						up++;
					while (down < roomDown && RawTextComparator.DEFAULT.Equals(text, start + down, text, end + down))
						down++;
				}
				if (i + 1 < changes.Count && down == roomDown) { // It meets the next one.
					TextChange next = changes[++i];
					change = new(change.OldStart + down, next.OldEnd, change.NewStart + down, next.NewEnd);
				} else if (kept.Count > 0 && up == roomUp) {
					change = new(kept[^1].OldStart, change.OldEnd - up, kept[^1].NewStart, change.NewEnd - up);
					kept.RemoveAt(kept.Count - 1);
				} else {
					int best = 0;
					long bestRate = long.MaxValue;
					for (int by = Math.Max(-up, down - 1000); by <= down; by++) {
						long rate = RateBoundary(text, start + by) + RateBoundary(text, end + by);
						if (rate <= bestRate)
							(best, bestRate) = (by, rate);
					}
					change = new(change.OldStart + best, change.OldEnd + best, change.NewStart + best, change.NewEnd + best);
					break;
				}
			}
			kept.Add(change);
		}
		return kept;
	}

	/// <summary>How bad it is when a change begins or ends before this line.</summary>
	static long RateBoundary(RawText text, int at)
	{
		if (at >= text.Size())
			return -100;
		int blankAfter = 0, blankBefore = 0, after = -1, before = -1;
		for (int i = at; i < text.Size() && blankAfter < 20 && (after = IndentOf(text, i)) < 0; i++)
			blankAfter++;
		for (int i = at - 1; i >= 0 && blankBefore < 20 && (before = IndentOf(text, i)) < 0; i--)
			blankBefore++;
		long rate = 10 * Math.Max(after, 0) - 10 * Math.Min(blankAfter + blankBefore, 3);
		if (blankAfter == 0 && blankBefore == 0) // In the middle of something, or even before its end.
			rate += after > before ? 20 : after < before ? 40 : 25;
		else if (blankAfter == 0)
			rate -= 10;
		return rate;
	}

	/// <summary>The width of what a line begins with, or -1 for a blank one.</summary>
	static int IndentOf(RawText text, int line)
	{
		int width = 0;
		foreach (byte character in LineOf(text, line)[..Math.Min(400, LineOf(text, line).Length)]) {
			if (character == ' ')
				width++;
			else if (character == '\t')
				width += 8 - width % 8;
			else if (character is < 9 or > 13)
				return width;
		}
		return -1;
	}

	/// <summary>With its end, if it has one.</summary>
	internal static ReadOnlySpan<byte> LineOf(RawText text, int line)
	{
		byte[] all = text.GetRawContent();
		var place = text.GetRawString(line);
		int start = place.ArrayOffset() + place.Position(), end = start + place.Remaining();
		return all.AsSpan(start, (end < all.Length && all[end] == '\n' ? end + 1 : end) - start);
	}

	void PutLine(char sign, ReadOnlySpan<byte> line, string paint)
	{
		bool hasEnd = line.Length > 0 && line[^1] == '\n';
		Say(paint);
		Put([(byte)sign]);
		Put(hasEnd ? line[..^1] : line);
		Say(paint == "" ? "\n" : Plain + "\n");
		if (!hasEnd)
			Say("\\ No newline at end of file\n");
	}

	void PrintHunks(byte[] oldBytes, byte[] newBytes, int context)
	{
		var old = new RawText(oldBytes);
		var @new = new RawText(newBytes);
		List<TextChange> changes = Compare(old, @new);
		string function = "";
		int searched = 0;
		for (int first = 0, next; first < changes.Count; first = next) {
			next = first + 1;
			while (next < changes.Count && (long)changes[next].OldStart - changes[next - 1].OldEnd <= 2L * context)
				next++;
			TextChange start = changes[first], end = changes[next - 1];
			int before = Math.Min(context, start.OldStart), after = Math.Min(context, old.Size() - end.OldEnd);
			for (int i = start.OldStart - before - 1; i >= searched; i--) { // The last function that begins before it.
				var line = LineOf(old, i);
				if (!(char.IsAsciiLetter((char)line[0]) || line[0] is (byte)'_' or (byte)'$'))
					continue;
				function = " " + Encoding.UTF8.GetString(line[..Math.Min(80, line.Length)]).TrimEnd();
				break;
			}
			searched = Math.Max(searched, start.OldStart - before);
			Say($"{Color(Cyan)}@@ -{Range(start.OldStart - before, end.OldEnd + after)} +{Range(start.NewStart - before, end.NewEnd + after)} @@{function}{Plain}\n");
			int at = start.NewStart - before;
			for (int i = first; i < next; i++) {
				PutLines(' ', @new, at, changes[i].NewStart, "");
				PutLines('-', old, changes[i].OldStart, changes[i].OldEnd, Color(Red));
				PutLines('+', @new, changes[i].NewStart, changes[i].NewEnd, Color(Green));
				at = changes[i].NewEnd;
			}
			PutLines(' ', @new, at, end.NewEnd + after, "");
		}

		void PutLines(char sign, RawText text, int from, int to, string paint)
		{
			for (; from < to; from++)
				PutLine(sign, LineOf(text, from), paint);
		}

		// A line before it when it is empty, and no number of lines when it is one.
		static string Range(int from, int to) => to - from == 1 ? $"{from + 1}" : $"{(from == to ? from : from + 1)},{to - from}";
	}

	static bool IsBinary(byte[] content) => RawText.IsBinary(content, Math.Min(content.Length, 8000), true);

	// ---- Patches

	static string Quote(string path)
	{
		if (!path.Any(IsSpecial))
			return path;
		return $"\"{string.Concat(path.Select(sign => !IsSpecial(sign) ? sign.ToString() : "\a\b\t\n\v\f\r\"\\".IndexOf(sign) is >= 0 and var known ? "\\" + "abtnvfr\"\\"[known] : "\\" + Convert.ToString(sign, 8).PadLeft(3, '0')))}\"";

		static bool IsSpecial(char sign) => sign is < ' ' or '"' or '\\' or '\x7f';
	}

	void PrintPatch(Delta delta, Format format)
	{
		if (delta.Kind == 'U') {
			Say($"* Unmerged path {delta.New.Path}\n");
			return;
		}
		if (delta.Kind == 'T') { // It deletes the one and adds the other.
			PrintPatch(new('D', delta.Old, new(delta.Old.Path, 0, none)), format);
			PrintPatch(new('A', new(delta.New.Path, 0, none), delta.New), format);
			return;
		}
		Side old = delta.Old, @new = delta.New;
		byte[] before = ContentOf(old), after = ContentOf(@new);
		bool isChanged = !before.AsSpan().SequenceEqual(after);
		if ((old.IsFile || @new.IsFile) && !isChanged && old.Mode == @new.Mode && delta.Kind == 'M')
			return; // Only the line ends differ.
		string oldName = Quote(format.OldPrefix + old.Path), newName = Quote(format.NewPrefix + @new.Path);
		var header = new List<string> { $"diff --git {oldName} {newName}" };
		if (old.Mode == 0)
			header.Add($"new file mode {Octal(@new.Mode)}");
		else if (@new.Mode == 0)
			header.Add($"deleted file mode {Octal(old.Mode)}");
		else if (old.Mode != @new.Mode) {
			header.Add($"old mode {Octal(old.Mode)}");
			header.Add($"new mode {Octal(@new.Mode)}");
		}
		if (delta.Kind == 'R') {
			header.Add($"similarity index {delta.Score}%");
			header.Add($"rename from {Quote(old.Path)}");
			header.Add($"rename to {Quote(@new.Path)}");
		}
		bool isBinary = IsBinary(before) || IsBinary(after);
		if (isChanged || delta.Kind is 'A' or 'D')
			header.Add($"index {IdOf(old, before)}..{IdOf(@new, after)}{(old.Mode == @new.Mode ? " " + Octal(old.Mode) : "")}");
		if (isChanged && !isBinary) {
			header.Add($"--- {(old.Mode == 0 ? "/dev/null" : Mark(oldName))}");
			header.Add($"+++ {(@new.Mode == 0 ? "/dev/null" : Mark(newName))}");
		}
		foreach (string line in header)
			Say($"{Color(Bold)}{line}{Plain}\n");
		if (isChanged && isBinary)
			Say($"Binary files {(old.Mode == 0 ? "/dev/null" : oldName)} and {(@new.Mode == 0 ? "/dev/null" : newName)} differ\n");
		else if (isChanged)
			PrintHunks(before, after, format.Context);

		string Mark(string name) => name.Contains(' ') ? name + "\t" : name;
		string IdOf(Side side, byte[] content) => side.Mode == 0 ? "0000000" : Short(IsModule(side.Mode) ? side.Id : HashOf(content));
	}

	static NGit.ObjectId HashOf(byte[] content) => new NGit.ObjectInserter.Formatter().IdFor(NGit.Constants.OBJ_BLOB, content);

	(int Added, int Removed, bool IsBinary) CountLines(Delta delta)
	{
		byte[] before = ContentOf(delta.Old), after = ContentOf(delta.New);
		if (IsBinary(before) || IsBinary(after))
			return (0, 0, true);
		if (delta.Kind == 'T')
			return (new RawText(after).Size(), new RawText(before).Size(), false);
		List<TextChange> changes = Compare(new(before), new(after));
		return (changes.Sum(change => change.NewEnd - change.NewStart), changes.Sum(change => change.OldEnd - change.OldStart), false);
	}

	/// <summary>"folder/{old => new}/file"</summary>
	static string NameOf(Delta delta)
	{
		string old = delta.Old.Path, @new = delta.New.Path;
		if (delta.Kind != 'R')
			return Quote(@new);
		int start = 0, shortest = Math.Min(old.Length, @new.Length);
		for (int i = 0; i < shortest && old[i] == @new[i]; i++) {
			if (old[i] == '/')
				start = i + 1;
		}
		int end = 0; // The common end begins with "/", which can be that of the common start.
		for (int i = 1; i <= shortest - Math.Max(start - 1, 0) && old[^i] == @new[^i]; i++) {
			if (old[^i] == '/')
				end = i;
		}
		if (start == 0 && end == 0)
			return $"{old} => {@new}";
		return $"{old[..start]}{{{Middle(old)} => {Middle(@new)}}}{old[^end..]}";

		string Middle(string path) => path[start..Math.Max(start, path.Length - end)];
	}

	void PrintStat(List<Delta> deltas, bool isShort)
	{
		var rows = deltas.Where(delta => delta.Kind != 'U').Select(delta => (Delta: delta, Name: NameOf(delta), Lines: CountLines(delta))).ToList();
		if (rows.Count == 0)
			return;
		if (!isShort) {
			const int width = 80;
			int most = rows.Max(row => row.Lines.Added + row.Lines.Removed), digits = most.ToString().Length;
			if (rows.Any(row => row.Lines.IsBinary))
				digits = Math.Max(digits, 3);
			// The names get what they need if the bars can have three eighths.
			int names = rows.Max(row => row.Name.Length), bars = most, room = width - digits - 6;
			if (names + bars > room) {
				bars = Math.Min(bars, Math.Max(6, width * 3 / 8 - digits - 6));
				names = Math.Min(names, room - bars);
				bars = names < room - bars ? room - names : bars;
			}
			foreach (var (delta, name, (added, removed, isBinary)) in rows) {
				string shown = name;
				if (shown.Length > names) {
					shown = shown[^(names - 3)..];
					shown = "..." + (shown.IndexOf('/') is var slash and >= 0 ? shown[slash..] : shown);
				}
				Say($" {shown.PadRight(names)} | ");
				if (isBinary) {
					Say($"{"Bin".PadLeft(digits)}{(delta.Kind == 'R' && ContentOf(delta.Old).AsSpan().SequenceEqual(ContentOf(delta.New)) ? "" : $" {ContentOf(delta.Old).Length} -> {ContentOf(delta.New).Length} bytes")}\n");
					continue;
				}
				int plus = added, minus = removed;
				if (most > bars) {
					int total = Scale(added + removed);
					if (total < 2 && added > 0 && removed > 0)
						total = 2;
					(plus, minus) = added < removed ? (Scale(added), total - Scale(added)) : (total - Scale(removed), Scale(removed));
				}
				Say($"{(added + removed).ToString().PadLeft(digits)}{(added + removed > 0 ? " " : "")}{(plus > 0 ? Color(Green) + new string('+', plus) + Plain : "")}{(minus > 0 ? Color(Red) + new string('-', minus) + Plain : "")}\n");

				int Scale(int lines) => lines == 0 ? 0 : 1 + (int)((long)lines * (bars - 1) / most);
			}
		}
		int allAdded = rows.Sum(row => row.Lines.Added), allRemoved = rows.Sum(row => row.Lines.Removed);
		Say($" {Plural(rows.Count, "file")} changed");
		if (allAdded > 0 || allRemoved == 0)
			Say($", {Plural(allAdded, "insertion")}(+)");
		if (allRemoved > 0 || allAdded == 0)
			Say($", {Plural(allRemoved, "deletion")}(-)");
		Say("\n");
	}

	void PrintSummary(List<Delta> deltas)
	{
		foreach (Delta delta in deltas) {
			int old = delta.Old.Mode, @new = delta.New.Mode;
			if (delta.Kind == 'A')
				Say($" create mode {Octal(@new)} {Quote(delta.New.Path)}\n");
			else if (delta.Kind == 'D')
				Say($" delete mode {Octal(old)} {Quote(delta.Old.Path)}\n");
			else if (delta.Kind == 'R')
				Say($" rename {NameOf(delta)} ({delta.Score}%)\n");
			if (delta.Kind is 'M' or 'T' or 'R' && old != @new)
				Say($" mode change {Octal(old)} => {Octal(@new)}{(delta.Kind == 'R' ? "" : " " + Quote(delta.New.Path))}\n");
		}
	}

	void Print(List<Delta> deltas, Format format)
	{
		if (format.HasRenames)
			deltas = FindRenames(deltas);
		string end = format.IsZ ? "\0" : "\n", middle = format.IsZ ? "\0" : "\t";
		Func<string, string> name = format.IsZ ? path => path : Quote;
		foreach (Delta delta in format.HasRaw ? deltas : [])
			Say($":{Octal(delta.Old.Mode)} {Octal(delta.New.Mode)} {IdOf(delta.Old)} {IdOf(delta.New)} {delta.Kind}{(delta.Kind == 'R' ? $"{delta.Score:000}{middle}{name(delta.Old.Path)}" : "")}{middle}{name(delta.New.Path)}{end}");
		foreach (Delta delta in format.HasNumbers ? deltas : []) {
			var (added, removed, isBinary) = CountLines(delta);
			Say(isBinary ? "-\t-\t" : $"{added}\t{removed}\t");
			Say(format.IsZ && delta.Kind == 'R' ? $"\0{delta.Old.Path}\0{delta.New.Path}\0" : (format.IsZ ? delta.New.Path : NameOf(delta)) + end);
		}
		foreach (Delta delta in format.HasNames || format.HasKinds ? deltas : [])
			Say((format.HasKinds ? $"{delta.Kind}{(delta.Kind == 'R' ? $"{delta.Score:000}{middle}{name(delta.Old.Path)}" : "")}{middle}" : "") + name(delta.New.Path) + end);
		if (format.HasStat || format.HasShortStat)
			PrintStat(deltas, !format.HasStat);
		if (format.HasSummary)
			PrintSummary(deltas);
		foreach (Delta delta in format.HasPatch ? deltas : [])
			PrintPatch(delta, format);

		// The files have none, as nobody has stored them.
		string IdOf(Side side) => side.Mode == 0 || side.IsFile ? new('0', format.HasFullIds ? 40 : 7) : format.HasFullIds ? side.Id.Name() : Short(side.Id);
	}

	// ---- The commands

	/// <summary>Takes the options that all commands with differences have.</summary>
	static Format TakeFormat(Arguments arguments)
	{
		var format = new Format {
			HasPatch = arguments.Flag("-p", "-u", "--patch"), HasStat = arguments.Flag("--stat"), HasShortStat = arguments.Flag("--shortstat"), HasRaw = arguments.Flag("--raw"),
			HasNumbers = arguments.Flag("--numstat"), IsZ = arguments.Flag("-z"), HasNames = arguments.Flag("--name-only"), HasKinds = arguments.Flag("--name-status"),
			HasRenames = arguments.Flag("-M", "--find-renames"), HasSummary = arguments.Flag("--summary"),
		};
		// There are no other programs and no colors, and a submodule is always shown by its commit.
		arguments.Flag("--no-ext-diff", "--no-textconv", "--no-color", "--submodule=short");
		if ((arguments.Value("--unified") ?? arguments.TakeFirst(value => value.StartsWith("-U"))?[2..]) is { } lines) {
			if (!uint.TryParse(lines, out uint count))
				throw Fail(129, "error: --unified expects a number");
			format.Context = (int)Math.Min(count, 1000000000);
			format.HasPatch = true;
		}
		format.OldPrefix = arguments.Value("--src-prefix") ?? format.OldPrefix;
		format.NewPrefix = arguments.Value("--dst-prefix") ?? format.NewPrefix;
		return format;
	}

	/// <summary>Two files that need not be in the repository.</summary>
	int DiffFiles(Arguments arguments, Format format)
	{
		if (arguments.Count != 2)
			throw Fail(129, "usage: git diff --no-index <file> <file>");
		Side[] sides = [.. arguments.From(0).Select(Read)];
		if (sides[0].Mode == 0 && sides[1].Mode == 0)
			return 0;
		string name = sides[0].Mode == 0 ? sides[1].Path : sides[0].Path;
		Side old = sides[0].Mode == 0 ? new(name, 0, none) : sides[0], @new = sides[1].Mode == 0 ? new(name, 0, none) : sides[1];
		if (old.Mode == @new.Mode && ContentOf(old).AsSpan().SequenceEqual(ContentOf(@new)))
			return 0;
		format.HasRenames = false;
		Print([Delta.Of(old, @new)], format);
		return 1;

		Side Read(string path)
		{
			if (path == "/dev/null")
				return new(path, 0, none);
			string full = ToFullPath(path);
			if (!Exists(full))
				throw Fail(128, $"error: Could not access '{path}'");
			if (Directory.Exists(full))
				throw Fail(128, $"error: '{path}' is not a file, and this git compares only files");
			bool isInside = root != null && full.StartsWith(root);
			byte[] content = isInside ? WithWorkingFile(full[root!.Length..], _ => true) ? ReadWorkingFile(full[root.Length..]) : ReadFile(full) : ReadFile(full);
			return new(path, ModeOf(full), none) { Content = content };
		}
	}

	/// <summary>As git has it: 0100644, 0100755, 0120000 for a link; 0 if there is nothing.</summary>
	static int ModeOf(string path)
	{
		var file = new FileInfo(path);
		return (file.LinkTarget != null ? NGit.FileMode.SYMLINK : !file.Exists ? NGit.FileMode.MISSING
			: !OperatingSystem.IsWindows() && (file.UnixFileMode & UnixFileMode.UserExecute) != 0 ? NGit.FileMode.EXECUTABLE_FILE : NGit.FileMode.REGULAR_FILE).GetBits();
	}

	/// <summary>The two ends of "a..b" or "a...b", for the latter with the base of the two in place of the first; or null.</summary>
	(NGit.Revwalk.RevObject From, NGit.Revwalk.RevObject To, bool HasBase)? FindRange(string text)
	{
		int at = text.IndexOf("..", StringComparison.Ordinal);
		if (at < 0 || TryFind(text) != null)
			return null;
		bool hasBase = text[at..].StartsWith("...");
		string from = text[..at], to = text[(at + (hasBase ? 3 : 2))..];
		if (TryFind(from == "" ? "HEAD" : from) is not { } first || TryFind(to == "" ? "HEAD" : to) is not { } last)
			return null;
		return (Parse(first), Parse(last), hasBase);
	}

	int Diff(Arguments arguments)
	{
		bool isStaged = arguments.Flag("--staged", "--cached"), hasFiles = arguments.Flag("--no-index");
		Format format = TakeFormat(arguments);
		if (!format.HasAny && !format.HasSummary)
			format.HasPatch = true;
		format.HasRenames = true;
		int separator = arguments.End(), first = 0;
		if (hasFiles)
			return DiffFiles(arguments, format);
		var trees = new List<NGit.ObjectId>();
		var blobs = new List<Side>();
		while (first < 2 && first < arguments.Count && (separator < 0 || first < separator)) {
			string revision = arguments[first];
			if (first == 0 && revision.Contains("..")) {
				if (FindRange(revision) is { } range) {
					var from = range.HasBase ? FindBase(range.From, range.To) ?? throw Fail(128, $"fatal: {revision}: no merge base") : range.From;
					trees = [ToTree(from, revision), ToTree(range.To, revision)];
					first = 1;
					break;
				}
				if (separator >= 0 || !Exists(ToFullPath(revision)))
					throw NotFound(revision);
				break;
			}
			if (TryFind(revision) is not { } id) {
				if (separator >= 0 || !Exists(ToFullPath(revision)))
					throw NotFound(revision);
				break;
			}
			if (Parse(id) is NGit.Revwalk.RevBlob)
				blobs.Add(new(revision[(revision.IndexOf(':') + 1)..], NGit.FileMode.REGULAR_FILE.GetBits(), id));
			else
				trees.Add(ToTree(Parse(id), revision));
			first++;
		}
		if (blobs.Count == 2 && arguments.Count == 2) {
			Print(blobs[0].Id.Equals((object)blobs[1].Id) ? [] : [new('M', blobs[0], blobs[1])], format);
			return 0;
		}
		if (blobs.Count > 0)
			throw Fail(129, "error: this git compares a file's content only with another one");
		PathList paths = ToPaths(arguments, first);
		Print(trees.Count > 1 ? CompareTrees(trees[0], trees[1], paths) : isStaged ? CompareIndex(trees.Count > 0 ? trees[0] : FindHead()?.GetTree(), paths)
			: CompareFiles(trees.FirstOrDefault(), trees.Count > 0, paths), format);
		return 0;
	}

	int DiffTree(Arguments arguments)
	{
		bool hasId = !arguments.Flag("--no-commit-id"), hasRoot = arguments.Flag("--root");
		arguments.Flag("-r"); // Always.
		Format format = TakeFormat(arguments);
		if (!format.HasAny)
			format.HasRaw = true;
		format.HasFullIds = true;
		int separator = arguments.End(), first = 0;
		var objects = new List<NGit.Revwalk.RevObject>();
		while (first < 2 && first < arguments.Count && (separator < 0 || first < separator)) {
			if (separator < 0 && first > 0 && TryFind(arguments[first]) == null)
				break;
			objects.Add(FindObject(arguments[first++]));
		}
		if (first == 0)
			throw Fail(129, "usage: git diff-tree [--root] <commit> [<commit>] [--] [<path>...]");
		NGit.ObjectId? before = null, after;
		if (first == 2)
			(before, after) = (ToTree(objects[0], arguments[0]), ToTree(objects[1], arguments[1]));
		else {
			var commit = FindCommit(arguments[0]);
			if (commit.GetParentCount() > 1 || commit.GetParentCount() == 0 && !hasRoot)
				return 0;
			after = commit.GetTree();
			if (commit.GetParentCount() > 0)
				before = ParseCommit(commit.GetParent(0)).GetTree();
			if (hasId)
				Say(commit.Name() + (format.IsZ ? "\0" : "\n"));
		}
		Print(CompareTrees(before, after, ToPaths(arguments, first)), format);
		return 0;
	}

	/// <summary>The best common commit of two, or null.</summary>
	NGit.Revwalk.RevCommit? FindBase(NGit.AnyObjectId one, NGit.AnyObjectId two)
	{
		using var walk = new NGit.Revwalk.RevWalk(repository);
		walk.SetRevFilter(NGit.Revwalk.Filter.RevFilter.MERGE_BASE);
		walk.MarkStart(walk.ParseCommit(one));
		walk.MarkStart(walk.ParseCommit(two));
		return walk.Next() is { } found ? ParseCommit(found) : null;
	}
}
