using System.Text;
using NGit.Diff;

namespace LeXtudio.EmbeddedGit;

/// <summary>
/// Two texts that were made from another one, as one text with marks where they do not fit. NGit finds the conflicts, but shows them in fewer
/// ways than git, and has more marks. The texts are the base, ours and theirs.
/// </summary>
sealed class TextMerge(RawText[] texts, string style, int length, string[] names)
{
	readonly record struct Lines(int Start, int End)
	{
		public int Count => End - Start;
	}

	/// <summary>Lines of one side, or a conflict.</summary>
	sealed record Piece(int Side, Lines[] Parts)
	{
		public bool IsConflict => Side == Base;
	}

	const int Base = 0, Ours = 1, Theirs = 2;
	readonly List<Piece> pieces = [];
	readonly MemoryStream result = new();

	static ReadOnlySpan<byte> LineOf(RawText text, int line) => Command.LineOf(text, line);

	bool AreEqual(int side, Lines lines, int other, Lines otherLines)
	{
		if (lines.Count != otherLines.Count)
			return false;
		for (int i = 0; i < lines.Count; i++) {
			if (!LineOf(texts[side], lines.Start + i).SequenceEqual(LineOf(texts[other], otherLines.Start + i)))
				return false;
		}
		return true;
	}

	void Add(int side, Lines lines)
	{
		if (lines.Count > 0)
			pieces.Add(new(side, [lines]));
	}

	/// <summary>A part that both sides changed.</summary>
	void AddBoth(Lines @base, Lines ours, Lines theirs)
	{
		if (AreEqual(Ours, ours, Theirs, theirs) || AreEqual(Base, @base, Theirs, theirs)) {
			Add(Ours, ours);
			return;
		}
		if (AreEqual(Base, @base, Ours, ours)) {
			Add(Theirs, theirs);
			return;
		}
		if (style == "diff3") {
			pieces.Add(new(Base, [@base, ours, theirs]));
			return;
		}
		if (style == "zdiff3") { // Without what both begin and end with.
			int start = 0, end = 0, most = Math.Min(ours.Count, theirs.Count);
			while (start < most && LineOf(texts[Ours], ours.Start + start).SequenceEqual(LineOf(texts[Theirs], theirs.Start + start)))
				start++;
			while (end < most - start && LineOf(texts[Ours], ours.End - end - 1).SequenceEqual(LineOf(texts[Theirs], theirs.End - end - 1)))
				end++;
			Add(Ours, new(ours.Start, ours.Start + start));
			pieces.Add(new(Base, [@base, new(ours.Start + start, ours.End - end), new(theirs.Start + start, theirs.End - end)]));
			Add(Ours, new(ours.End - end, ours.End));
			return;
		}
		// Only what is different in the two.
		int at = ours.Start;
		foreach (Edit edit in Compare(Part(Ours, ours), Part(Theirs, theirs))) {
			Lines less = new(ours.Start + edit.GetBeginA(), ours.Start + edit.GetEndA());
			Add(Ours, new(at, less.Start));
			pieces.Add(new(Base, [@base, less, new(theirs.Start + edit.GetBeginB(), theirs.Start + edit.GetEndB())]));
			at = less.End;
		}
		Add(Ours, new(at, ours.End));
	}

	RawText Part(int side, Lines lines) => new([.. Enumerable.Range(lines.Start, lines.Count).SelectMany(line => LineOf(texts[side], line).ToArray())]);

	static List<Edit> Compare(RawText before, RawText after) => [.. new HistogramDiff().Diff(RawTextComparator.DEFAULT, before, after)];

	/// <summary>Lines that lie side by side belong together too.</summary>
	public byte[] Make()
	{
		List<Edit>[] edits = [[], Compare(texts[Base], texts[Ours]), Compare(texts[Base], texts[Theirs])];
		int[] next = [0, 0, 0], moved = [0, 0, 0]; // How many more lines a side has up to there.
		int at = 0;
		while (next[Ours] < edits[Ours].Count || next[Theirs] < edits[Theirs].Count) {
			int start = Math.Min(StartOf(Ours), StartOf(Theirs)), end = start;
			var (ourStart, theirStart) = (moved[Ours], moved[Theirs]);
			bool[] has = [false, false, false];
			for (bool isMore = true; isMore;) {
				isMore = false;
				for (int side = Ours; side <= Theirs; side++) {
					while (StartOf(side) <= end) {
						Edit edit = edits[side][next[side]++];
						end = Math.Max(end, edit.GetEndA());
						moved[side] += edit.GetLengthB() - edit.GetLengthA();
						has[side] = isMore = true;
					}
				}
			}
			Lines ours = new(start + ourStart, end + moved[Ours]), theirs = new(start + theirStart, end + moved[Theirs]);
			Add(Ours, new(at + ourStart, ours.Start));
			if (has[Ours] && has[Theirs])
				AddBoth(new(start, end), ours, theirs);
			else
				Add(has[Ours] ? Ours : Theirs, has[Ours] ? ours : theirs);
			at = end;
		}
		Add(Ours, new(at + moved[Ours], texts[Ours].Size()));
		PutPieces();
		return result.ToArray();

		int StartOf(int side) => next[side] < edits[side].Count ? edits[side][next[side]].GetBeginA() : int.MaxValue;
	}

	void PutPieces()
	{
		for (int i = 0; i < pieces.Count; i++) {
			Piece piece = pieces[i];
			if (!piece.IsConflict) {
				PutLines(piece.Side, piece.Parts[0]);
				continue;
			}
			// Two conflicts with only a few lines between, which both sides have, are easier to read as one.
			for (int next = i + 1; next < pieces.Count && style == "merge"; next++) {
				if (!pieces[next].IsConflict)
					continue;
				Lines ours = new(piece.Parts[Ours].End, pieces[next].Parts[Ours].Start), theirs = new(piece.Parts[Theirs].End, pieces[next].Parts[Theirs].Start);
				if (ours.Count > 3 || !AreEqual(Ours, ours, Theirs, theirs))
					break;
				piece = new(Base, [.. piece.Parts.Zip(pieces[next].Parts, (first, last) => new Lines(first.Start, last.End))]);
				i = next;
			}
			PutConflict(piece.Parts);
		}
	}

	void PutLines(int side, Lines lines)
	{
		if (lines.Count > 0 && result.Length > 0 && result.GetBuffer()[result.Length - 1] != '\n') // The last line of another side, which had no end.
			result.WriteByte((byte)'\n');
		for (int line = lines.Start; line < lines.End; line++)
			result.Write(LineOf(texts[side], line));
	}

	void PutConflict(Lines[] parts)
	{
		// That of the lines before it in the base, if no side has another.
		bool?[] answers = [.. parts.Select((part, side) => EndsWithReturn(texts[side], Math.Max(part.Start - 1, 0)))];
		string end = answers[Base] == true && answers[Ours] != false && answers[Theirs] != false ? "\r\n" : "\n";
		PutMark('<', " " + names[Ours]);
		PutSide(Ours);
		if (style != "merge") {
			PutMark('|', " " + names[Base]);
			PutSide(Base);
		}
		PutMark('=', "");
		PutSide(Theirs);
		PutMark('>', " " + names[Theirs]);

		void PutMark(char sign, string name) => result.Write(Encoding.UTF8.GetBytes(new string(sign, length) + name + end));

		void PutSide(int side)
		{
			PutLines(side, parts[side]);
			if (parts[side].Count > 0 && !LineOf(texts[side], parts[side].End - 1).EndsWith((byte)'\n'))
				result.Write(Encoding.UTF8.GetBytes(end));
		}
	}

	static bool? EndsWithReturn(RawText text, int line)
	{
		for (; line >= 0 && line < text.Size(); line--) {
			ReadOnlySpan<byte> content = LineOf(text, line);
			if (content.EndsWith((byte)'\n'))
				return content.Length > 1 && content[^2] == '\r';
		}
		return null;
	}
}
