using System.Text;
using System.Text.RegularExpressions;
using NGit;
using NGit.Dircache;

namespace LeXtudio.EmbeddedGit;

/// <summary>Makes the changes of a patch. NGit has this too, but not for a part of a file's changes, whose lines without an end can be before the end of a hunk.</summary>
partial class Command
{
	sealed class Hunk
	{
		public int Start;
		public bool IsAtStart, IsAtEnd = true;
		public readonly List<byte> Old = [], New = [];
	}

	sealed class PatchedFile
	{
		public string? OldPath, NewPath;
		public int NewMode;
		public bool IsNew, IsDeleted;
		public readonly List<Hunk> Hunks = [];
		public byte[] Result = [];
		public string Path => (NewPath ?? OldPath)!;
	}

	/// <summary>Reads a patch line by line.</summary>
	sealed partial class PatchReader(byte[] text)
	{
		int at, number = 1;
		public readonly List<PatchedFile> Files = [];

		bool IsAtEnd => at >= text.Length;
		ReadOnlySpan<byte> Line => text.AsSpan(at, text.AsSpan(at).IndexOf((byte)'\n') is var end and >= 0 ? end + 1 : text.Length - at);
		string Text => Encoding.UTF8.GetString(Line).TrimEnd('\r', '\n');
		bool Starts(string start) => text.AsSpan(at).StartsWith(Encoding.UTF8.GetBytes(start));
		void Next()
		{
			at += Line.Length;
			number++;
		}
		CommandException Corrupt() => Fail(128, $"error: corrupt patch at line {number}");

		/// <summary>What follows "--- " or "+++ ", without "a/" or "b/", or null for no file.</summary>
		string? ReadPath()
		{
			string path = Text[4..];
			path = path.StartsWith('"') ? NGit.Util.QuotedString.GIT_PATH.Dequote(path.Split('\t')[0]) : path.Split('\t')[0];
			if (path == "/dev/null")
				return null;
			int slash = path.IndexOf('/');
			return slash < 0 || slash == path.Length - 1 ? throw Corrupt() : path[(slash + 1)..];
		}

		/// <summary>"diff --git a/name b/name", for a file without lines.</summary>
		string? ReadHeaderPath()
		{
			string names = Text[11..];
			if (names.StartsWith('"')) {
				int middle = names.IndexOf("\" \"", StringComparison.Ordinal);
				names = middle < 0 ? "" : NGit.Util.QuotedString.GIT_PATH.Dequote(names[..(middle + 1)]) + " " + NGit.Util.QuotedString.GIT_PATH.Dequote(names[(middle + 2)..]);
			}
			int half = names.Length / 2;
			return names.Length > 4 && names[half] == ' ' && names.StartsWith("a/") && names[(half + 1)..].StartsWith("b/") && names[2..half] == names[(half + 3)..] ? names[(half + 3)..] : null;
		}

		[GeneratedRegex(@"^@@ -(\d+)(?:,(\d+))? \+(\d+)(?:,(\d+))? @@")]
		private static partial Regex HunkHeader();

		void ReadHunk(PatchedFile file)
		{
			Match header = HunkHeader().Match(Text);
			if (!header.Success || !int.TryParse(header.Groups[1].Value, out int start))
				throw Corrupt();
			int old = header.Groups[2].Success ? int.Parse(header.Groups[2].Value) : 1, @new = header.Groups[4].Success ? int.Parse(header.Groups[4].Value) : 1;
			Next();
			var hunk = new Hunk { Start = old > 0 && start > 0 ? start - 1 : start, IsAtStart = start <= 1 };
			file.Hunks.Add(hunk);
			char last = '\0';
			while (!IsAtEnd && (old > 0 || @new > 0 || Starts("\\ "))) {
				if (Starts("\\ ")) {
					if (last == '\0')
						throw Corrupt();
					if (last != '+' && hunk.Old.Count > 0)
						hunk.Old.RemoveAt(hunk.Old.Count - 1);
					if (last != '-' && hunk.New.Count > 0)
						hunk.New.RemoveAt(hunk.New.Count - 1);
					Next();
					last = '\0';
					continue;
				}
				ReadOnlySpan<byte> line = Line;
				char kind = (char)line[0];
				bool isEmpty = kind is '\n' or '\r'; // Of a program that takes spaces away at the ends of lines.
				if (!isEmpty && kind is not (' ' or '-' or '+') || line[^1] != '\n')
					throw Corrupt();
				if (isEmpty)
					kind = ' ';
				if (kind != '+' && old-- == 0 || kind != '-' && @new-- == 0)
					throw Corrupt();
				ReadOnlySpan<byte> content = line[(isEmpty ? 0 : 1)..];
				if (kind != '+')
					hunk.Old.AddRange(content);
				if (kind != '-')
					hunk.New.AddRange(content);
				hunk.IsAtEnd = kind != ' '; // Lines after the changes are missing only at the end of a file.
				last = kind;
				Next();
			}
			if (old > 0 || @new > 0)
				throw Corrupt();
		}

		public void Read()
		{
			PatchedFile? file = null;
			while (!IsAtEnd) {
				bool isHeader = Starts("diff --git ");
				if (isHeader || Starts("--- ") && (file == null || file.Hunks.Count > 0)) {
					Files.Add(file = new());
					if (isHeader) {
						file.OldPath = file.NewPath = ReadHeaderPath();
						Next();
						continue;
					}
				}
				if (file != null && Starts("@@ -")) {
					ReadHunk(file);
					continue;
				}
				if (file == null) { } // Something is often said before a patch.
				else if (Starts("--- "))
					file.OldPath = ReadPath();
				else if (Starts("+++ "))
					file.NewPath = ReadPath();
				else if (Starts("new file mode ") || Starts("new mode ")) {
					file.IsNew |= Starts("new file mode ");
					string mode = Text[(Text.LastIndexOf(' ') + 1)..];
					file.NewMode = mode.All(digit => digit is >= '0' and <= '7') && mode.Length is > 0 and < 8 ? Convert.ToInt32(mode, 8) : throw Corrupt();
				} else if (Starts("deleted file mode "))
					file.IsDeleted = true;
				else if (Starts("rename ") || Starts("copy ") || Starts("GIT binary patch") || Starts("Binary files "))
					throw Fail(128, "error: this git applies no patches that rename files or change binary ones");
				Next();
			}
		}
	}

	List<PatchedFile> ReadPatch(byte[] text)
	{
		var reader = new PatchReader(text);
		reader.Read();
		foreach (PatchedFile file in reader.Files) {
			file.IsNew |= file.OldPath == null;
			file.IsDeleted |= file.NewPath == null;
			if (file.IsNew)
				file.OldPath = null;
			if (file.IsDeleted)
				file.NewPath = null;
			if (file.NewPath == null && file.OldPath == null || file.Hunks.Count == 0 && !file.IsNew && !file.IsDeleted && file.NewMode == 0)
				throw Fail(128, "error: No valid patches in input");
			if (file.OldPath != null && file.NewPath != null && file.OldPath != file.NewPath)
				throw Fail(128, "error: this git applies no patches that rename files or change binary ones");
			if (file.NewMode != 0 && !FileMode.REGULAR_FILE.Equals(file.NewMode) && !IsProgram(file.NewMode) && !IsLink(file.NewMode))
				throw Fail(128, $"error: invalid mode in the patch for {file.Path}");
			CheckPath(file.Path);
		}
		return reader.Files;
	}

	/// <summary>Nothing outside of the working tree, and nothing of git.</summary>
	void CheckPath(string path)
	{
		try {
			NGit.Util.SystemReader.GetInstance().CheckPath(path);
		} catch (NGit.Errors.CorruptObjectException) {
			throw Fail(128, $"error: invalid path '{path}'");
		}
		if (root != null && FoldersOf(path).Any(folder => new DirectoryInfo(root + folder).LinkTarget != null))
			throw Fail(1, $"error: '{path}' is beyond a symbolic link");
	}

	/// <summary>The hunks go where they say, or to the nearest place with the same lines, as other changes can have moved them.</summary>
	static byte[] ApplyHunks(PatchedFile file, byte[] text)
	{
		int moved = 0;
		foreach (Hunk hunk in file.Hunks) {
			byte[] old = [.. hunk.Old], @new = [.. hunk.New];
			var starts = new List<int> { 0 }; // Of the lines, and of the end.
			for (int i = 0; i < text.Length; i++) {
				if (text[i] == '\n' || i + 1 == text.Length)
					starts.Add(i + 1);
			}
			int last = starts.Count - 1, wanted = Math.Clamp(hunk.Start + moved, 0, last), place = -1;
			for (int distance = 0; distance <= last && place < 0; distance++) {
				if (wanted - distance >= 0 && Fits(starts[wanted - distance]))
					place = wanted - distance;
				else if (wanted + distance <= last && Fits(starts[wanted + distance]))
					place = wanted + distance;
			}
			if (place < 0)
				throw Fail(1, $"error: patch failed: {file.Path}:{hunk.Start + 1}\nerror: {file.Path}: patch does not apply");
			text = [.. text.AsSpan(0, starts[place]), .. @new, .. text.AsSpan(starts[place] + old.Length)];
			moved += @new.Count(value => value == '\n') - old.Count(value => value == '\n') + place - wanted;

			// Whether the old lines are there, as whole lines.
			bool Fits(int at)
			{
				ReadOnlySpan<byte> left = text.AsSpan(at);
				return left.StartsWith(old) && !(hunk.IsAtStart && at > 0) && (left.Length == old.Length || !hunk.IsAtEnd && !(old.Length > 0 && old[^1] != '\n'));
			}
		}
		return text;
	}

	int Apply(Arguments arguments)
	{
		bool cached = arguments.Flag("--cached"), isCheck = arguments.Flag("--check");
		if (arguments.Value("--whitespace") is { } spaces && spaces is not ("nowarn" or "warn"))
			throw Fail(129, "error: this git does not repair the spaces of a patch");
		arguments.End();
		if (arguments.Count > 1)
			throw Fail(129, "usage: git apply [--cached] [--check] [<patch>]");
		if (root == null && !cached)
			throw Fail(128, "fatal: this operation must be run in a work tree");
		List<PatchedFile> files = ReadPatch(arguments.Count > 0 && arguments[0] != "-" ? ReadFile(ToFullPath(arguments[0])) : run.ReadInput());
		if (files.Count == 0)
			throw Fail(128, "error: No valid patches in input");
		if (files.GroupBy(file => file.Path).FirstOrDefault(group => group.Count() > 1) is { } twice)
			throw Fail(128, $"error: this git applies no patch that has {twice.Key} twice");
		DirCache index = repository.ReadDirCache();
		foreach (PatchedFile file in files) { // All of them have to fit before anything changes.
			string path = file.Path;
			DirCacheEntry? entry = index.GetEntry(path) is { } known && known.GetStage() == 0 && !known.IsIntentToAdd() ? known : null;
			int mode = cached ? entry?.GetRawMode() ?? 0 : ModeOf(root + path);
			if (file.IsNew && mode != 0)
				throw Fail(1, $"error: {path}: already exists in {(cached ? "index" : "working directory")}");
			if (!file.IsNew && mode == 0)
				throw Fail(1, $"error: {path}: {(cached ? "does not exist in index" : "No such file or directory")}");
			if (mode != 0 && !FileMode.REGULAR_FILE.Equals(mode) && !IsProgram(mode) && !(cached && IsLink(mode)))
				throw Fail(1, $"error: {path}: this git changes only usual files with a patch");
			if (file.IsNew && !cached && IsLink(file.NewMode))
				throw Fail(1, $"error: {path}: this git makes no links with a patch");
			if (file.NewMode == 0) // A patch of only lines does not say it.
				file.NewMode = mode != 0 ? mode : FileMode.REGULAR_FILE.GetBits();
			file.Result = ApplyHunks(file, mode == 0 ? [] : cached ? ReadBlob(entry!.GetObjectId()) : ReadWorkingFile(path));
			if (file.IsDeleted && file.Result.Length > 0)
				throw Fail(1, $"error: removal patch leaves file contents\nerror: {path}: patch does not apply");
		}
		if (isCheck)
			return 0;
		if (cached) {
			var paths = files.Select(file => file.Path).ToHashSet();
			var added = files.Where(file => !file.IsDeleted).Select(file => NewEntry(file.Path, file.NewMode, WriteBlob(file.Result))).ToList();
			EditIndex(all => all.Where(entry => !paths.Contains(entry.GetPathString())).Concat(added));
			return 0;
		}
		foreach (PatchedFile file in files) {
			if (file.IsDeleted) {
				File.Delete(root + file.Path);
				DeleteEmptyFolders(file.Path);
			} else
				WriteFile(file.Path, file.Result, IsProgram(file.NewMode));
		}
		return 0;
	}
}
