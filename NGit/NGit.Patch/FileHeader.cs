/*
 * Copyright (C) 2008-2009, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Patch;

using Sharpen;
using AbbreviatedObjectId = NGit.AbbreviatedObjectId;
using Constants = NGit.Constants;
using DiffEntry = NGit.Diff.DiffEntry;
using EditList = NGit.Diff.EditList;
using FileMode = NGit.FileMode;
using JGitText = NGit.Internal.JGitText;
using QuotedString = NGit.Util.QuotedString;
using RawParseUtils = NGit.Util.RawParseUtils;
using TemporaryBuffer = NGit.Util.TemporaryBuffer;

/// <summary>Patch header describing an action for a single file path.</summary>
public class FileHeader : DiffEntry {
	private static readonly byte[] OLD_MODE = Constants.EncodeASCII("old mode ");

	//$NON-NLS-1$
	private static readonly byte[] NEW_MODE = Constants.EncodeASCII("new mode ");

	//$NON-NLS-1$
	[Sharpen.JavaName("DELETED_FILE_MODE")] internal static readonly byte[] DeletedFileMode = Constants.EncodeASCII("deleted file mode ");

	//$NON-NLS-1$
	[Sharpen.JavaName("NEW_FILE_MODE")] internal static readonly byte[] NewFileMode = Constants.EncodeASCII("new file mode ");

	//$NON-NLS-1$
	[Sharpen.JavaName("COPY_FROM")] private static readonly byte[] CopyFrom = Constants.EncodeASCII("copy from ");

	//$NON-NLS-1$
	[Sharpen.JavaName("COPY_TO")] private static readonly byte[] CopyTo = Constants.EncodeASCII("copy to ");

	//$NON-NLS-1$
	[Sharpen.JavaName("RENAME_OLD")] private static readonly byte[] RenameOld = Constants.EncodeASCII("rename old ");

	//$NON-NLS-1$
	[Sharpen.JavaName("RENAME_NEW")] private static readonly byte[] RenameNew = Constants.EncodeASCII("rename new ");

	//$NON-NLS-1$
	[Sharpen.JavaName("RENAME_FROM")] private static readonly byte[] RenameFrom = Constants.EncodeASCII("rename from ");

	//$NON-NLS-1$
	[Sharpen.JavaName("RENAME_TO")] private static readonly byte[] RenameTo = Constants.EncodeASCII("rename to ");

	//$NON-NLS-1$
	[Sharpen.JavaName("SIMILARITY_INDEX")] private static readonly byte[] SimilarityIndex = Constants.EncodeASCII("similarity index ");

	//$NON-NLS-1$
	[Sharpen.JavaName("DISSIMILARITY_INDEX")] private static readonly byte[] DissimilarityIndex = Constants.EncodeASCII("dissimilarity index ");

	//$NON-NLS-1$
	[Sharpen.JavaName("INDEX")] internal static readonly byte[] Index = Constants.EncodeASCII("index ");

	//$NON-NLS-1$
	[Sharpen.JavaName("OLD_NAME")] internal static readonly byte[] OldName = Constants.EncodeASCII("--- ");

	//$NON-NLS-1$
	[Sharpen.JavaName("NEW_NAME")] internal static readonly byte[] NewName = Constants.EncodeASCII("+++ ");

	//$NON-NLS-1$
	/// <summary>Type of patch used by this file.</summary>
	public class PatchType : Sharpen.Enum {
		/// <summary>A traditional unified diff style patch of a text file.</summary>
		[Sharpen.JavaName("UNIFIED")] public static readonly PatchType Unified = (PatchType)new PatchType().Init("UNIFIED", 0);

		/// <summary>An empty patch with a message "Binary files ... differ"</summary>
		[Sharpen.JavaName("BINARY")] public static readonly PatchType Binary = (PatchType)new PatchType().Init("BINARY", 1);

		/// <summary>A Git binary patch, holding pre and post image deltas</summary>
		[Sharpen.JavaName("GIT_BINARY")] public static readonly PatchType GitBinary = (PatchType)new PatchType().Init("GIT_BINARY", 2);

		private static readonly PatchType[] values_ = { Unified, Binary, GitBinary };

		public static PatchType[] Values() {
			return (PatchType[])values_.Clone();
		}

		public static PatchType ValueOf(string name) {
			return (PatchType)Sharpen.Enum.ValueOf(typeof(PatchType), name);
		}
	}

	/// <summary>Buffer holding the patch data for this file.</summary>
	internal readonly byte[] buf;

	/// <summary>Offset within <c>buf</c> to the "diff ..." line.</summary>
	internal readonly int startOffset;

	/// <summary>Position 1 past the end of this file within <c>buf</c>.</summary>
	internal int endOffset;

	/// <summary>Type of patch used to modify this file</summary>
	internal FileHeader.PatchType patchType;

	/// <summary>The hunks of this file</summary>
	private List<HunkHeader> hunks;

	/// <summary>If <c>patchType</c> is <see cref="FileHeader.PatchType.GitBinary"/>, the new image</summary>
	internal BinaryHunk forwardBinaryHunk;

	/// <summary>If <c>patchType</c> is <see cref="FileHeader.PatchType.GitBinary"/>, the old image</summary>
	internal BinaryHunk reverseBinaryHunk;

	/// <summary>Constructs a new FileHeader</summary>
	/// <param name="headerLines">buffer holding the diff header for this file</param>
	/// <param name="edits">the edits for this file</param>
	/// <param name="type">the type of patch used to modify this file</param>
	public FileHeader(byte[] headerLines, EditList edits, FileHeader.PatchType type) : this(headerLines, 0) {
		endOffset = headerLines.Length;
		int ptr = ParseGitFileName(Patch.DiffGit.Length, headerLines.Length);
		ParseGitHeaders(ptr, headerLines.Length);
		this.patchType = type;
		AddHunk(new HunkHeader(this, edits));
	}

	internal FileHeader(byte[] b, int offset) {
		buf = b;
		startOffset = offset;
		changeType = DiffEntry.ChangeType.Modify;
		// unless otherwise designated
		patchType = FileHeader.PatchType.Unified;
	}

	public virtual int ParentCount => 1;

	/// <summary>Get the byte array holding this file's patch script.</summary>
	/// <value>the byte array holding this file's patch script.</value>
	public virtual byte[] Buffer => buf;

	/// <summary>Get offset of the start of this file's script in <see cref="FileHeader.Buffer"/>.</summary>
	/// <value>
	/// offset of the start of this file's script in
	///         <see cref="FileHeader.Buffer"/>.
	/// </value>
	public virtual int StartOffset => startOffset;

	/// <summary>Get offset one past the end of the file script.</summary>
	/// <value>offset one past the end of the file script.</value>
	public virtual int EndOffset => endOffset;

	/// <summary>Convert the patch script for this file into a string.</summary>
	/// <value>the patch script, as a Unicode string.</value>
	/// <remarks>
	/// The default character encoding
	/// (<c>java.nio.charset.StandardCharsets.UTF_8</c>) is assumed for both the
	/// old and new files.
	/// </remarks>
	public virtual string ScriptText => GetScriptText(null, null);

	/// <summary>Convert the patch script for this file into a string.</summary>
	/// <param name="oldCharset">hint character set to decode the old lines with.</param>
	/// <param name="newCharset">hint character set to decode the new lines with.</param>
	/// <returns>the patch script, as a Unicode string.</returns>
	public virtual string GetScriptText(Charset oldCharset, Charset newCharset) {
		return GetScriptText(new Charset[] { oldCharset, newCharset });
	}

	/// <summary>Convert the patch script for this file into a string.</summary>
	/// <param name="charsetGuess">hint which charset is used</param>
	/// <returns>the patch script, as a Unicode string.</returns>
	public virtual string GetScriptText(Charset[] charsetGuess) {
		if (Hunks.IsEmpty()) {
			// If we have no hunks then we can safely assume the entire
			// patch is a binary style patch, or a meta-data only style
			// patch. Either way the encoding of the headers should be
			// strictly 7-bit US-ASCII and the body is either 7-bit ASCII
			// (due to the base 85 encoding used for a BinaryHunk) or is
			// arbitrary noise we have chosen to ignore and not understand
			// (e.g. the message "Binary files ... differ").
			//
			return RawParseUtils.ExtractBinaryString(buf, startOffset, endOffset);
		}
		if (charsetGuess != null && charsetGuess.Length != ParentCount + 1) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().expectedCharacterEncodingGuesses, Integer.ValueOf(ParentCount + 1)));
		}
		if (TrySimpleConversion(charsetGuess)) {
			Charset cs = charsetGuess != null ? charsetGuess[0] : null;
			if (cs == null) {
				cs = StandardCharsets.UTF_8;
			}
			try {
				return RawParseUtils.DecodeNoFallback(cs, buf, startOffset, endOffset);
			}
			catch (CharacterCodingException cee) {
				// Try the much slower, more-memory intensive version which
				// can handle a character set conversion patch.
			}
		}
		StringBuilder r = new StringBuilder(endOffset - startOffset);
		// Always treat the headers as US-ASCII; Git file names are encoded
		// in a C style escape if any character has the high-bit set.
		//
		int hdrEnd = Hunks.Get(0).StartOffset;
		for (int ptr = startOffset; ptr < hdrEnd; ) {
			int eol = JavaMath.Min(hdrEnd, RawParseUtils.NextLF(buf, ptr));
			r.Append(RawParseUtils.ExtractBinaryString(buf, ptr, eol));
			ptr = eol;
		}
		string[] files = ExtractFileLines(charsetGuess);
		int[] offsets = new int[files.Length];
		foreach (HunkHeader h in Hunks) {
			h.ExtractFileLines(r, files, offsets);
		}
		return r.ToString();
	}

	private static bool TrySimpleConversion(Charset[] charsetGuess) {
		if (charsetGuess == null) {
			return true;
		}
		for (int i = 1; i < charsetGuess.Length; i++) {
			if (charsetGuess[i] != charsetGuess[0]) {
				return false;
			}
		}
		return true;
	}

	private string[] ExtractFileLines(Charset[] csGuess) {
		TemporaryBuffer[] tmp = new TemporaryBuffer[ParentCount + 1];
		try {
			for (int i = 0; i < tmp.Length; i++) {
				tmp[i] = new TemporaryBuffer.Heap(Integer.MAX_VALUE);
			}
			foreach (HunkHeader h in Hunks) {
				h.ExtractFileLines(tmp);
			}
			string[] r = new string[tmp.Length];
			for (int i = 0; i < tmp.Length; i++) {
				Charset cs = csGuess != null ? csGuess[i] : null;
				if (cs == null) {
					cs = StandardCharsets.UTF_8;
				}
				r[i] = RawParseUtils.Decode(cs, tmp[i].ToByteArray());
			}
			return r;
		}
		catch (System.IO.IOException ioe) {
			throw new Sharpen.RuntimeException(JGitText.Get().cannotConvertScriptToText, ioe);
		}
	}

	/// <summary>Get style of patch used to modify this file.</summary>
	/// <returns>style of patch used to modify this file.</returns>
	public virtual FileHeader.PatchType GetPatchType() {
		return patchType;
	}

	/// <summary>Whether this patch modifies metadata about a file</summary>
	/// <returns><c>true</c> if this patch modifies metadata about a file .</returns>
	public virtual bool HasMetaDataChanges() {
		return changeType != DiffEntry.ChangeType.Modify || newMode != oldMode;
	}

	/// <summary>Get hunks altering this file; in order of appearance in patch</summary>
	/// <value>hunks altering this file; in order of appearance in patch.</value>
	public virtual List<HunkHeader> Hunks {
		get {
			if (hunks == null) {
				return Collections.EmptyList<HunkHeader>();
			}
			return hunks;
		}
	}

	internal virtual void AddHunk(HunkHeader h) {
		if (h.FileHeader != this) {
			throw new System.ArgumentException(JGitText.Get().hunkBelongsToAnotherFile);
		}
		if (hunks == null) {
			hunks = new ArrayList<HunkHeader>();
		}
		hunks.Add(h);
	}

	internal virtual HunkHeader NewHunkHeader(int offset) {
		return new HunkHeader(this, offset);
	}

	/// <summary>
	/// Get the new-image delta/literal if this is a
	/// <see cref="FileHeader.PatchType.GitBinary"/>.
	/// </summary>
	/// <value>
	/// the new-image delta/literal if this is a
	///         <see cref="FileHeader.PatchType.GitBinary"/>.
	/// </value>
	public virtual BinaryHunk ForwardBinaryHunk => forwardBinaryHunk;

	/// <summary>
	/// Get the old-image delta/literal if this is a
	/// <see cref="FileHeader.PatchType.GitBinary"/>.
	/// </summary>
	/// <value>
	/// the old-image delta/literal if this is a
	///         <see cref="FileHeader.PatchType.GitBinary"/>.
	/// </value>
	public virtual BinaryHunk ReverseBinaryHunk => reverseBinaryHunk;

	/// <summary>Convert to a list describing the content edits performed on this file.</summary>
	/// <returns>a list describing the content edits performed on this file.</returns>
	public virtual EditList ToEditList() {
		EditList r = new EditList();
		foreach (HunkHeader hunk in hunks) {
			r.AddAll(hunk.ToEditList());
		}
		return r;
	}

	/// <summary>Parse a "diff --git" or "diff --cc" line.</summary>
	/// <param name="ptr">first character after the "diff --git " or "diff --cc " part.</param>
	/// <param name="end">one past the last position to parse.</param>
	/// <returns>first character after the LF at the end of the line; -1 on error.</returns>
	internal virtual int ParseGitFileName(int ptr, int end) {
		int eol = RawParseUtils.NextLF(buf, ptr);
		int bol = ptr;
		if (eol >= end) {
			return -1;
		}
		// buffer[ptr..eol] looks like "a/foo b/foo\n". After the first
		// A regex to match this is "^[^/]+/(.*?) [^/+]+/\1\n$". There
		// is only one way to split the line such that text to the left
		// of the space matches the text to the right, excluding the part
		// before the first slash.
		//
		int aStart = RawParseUtils.NextLF(buf, ptr, '/');
		if (aStart >= eol) {
			return eol;
		}
		while (ptr < eol) {
			int sp = RawParseUtils.NextLF(buf, ptr, ' ');
			if (sp >= eol) {
				// We can't split the header, it isn't valid.
				// This may be OK if this is a rename patch.
				//
				return eol;
			}
			int bStart = RawParseUtils.NextLF(buf, sp, '/');
			if (bStart >= eol) {
				return eol;
			}
			// If buffer[aStart..sp - 1] = buffer[bStart..eol - 1]
			// we have a valid split.
			//
			if (Eq(aStart, sp - 1, bStart, eol - 1)) {
				if (buf[bol] == '"') {
					// We're a double quoted name. The region better end
					// in a double quote too, and we need to decode the
					// characters before reading the name.
					//
					if (buf[sp - 2] != '"') {
						return eol;
					}
					oldPath = QuotedString.GitPath.Dequote(buf, bol, sp - 1);
					oldPath = P1(oldPath);
				}
				else {
					oldPath = RawParseUtils.Decode(StandardCharsets.UTF_8, buf, aStart, sp - 1);
				}
				newPath = oldPath;
				return eol;
			}
			// This split wasn't correct. Move past the space and try
			// another split as the space must be part of the file name.
			//
			ptr = sp;
		}
		return eol;
	}

	internal virtual int ParseGitHeaders(int ptr, int end) {
		while (ptr < end) {
			int eol = RawParseUtils.NextLF(buf, ptr);
			if (IsHunkHdr(buf, ptr, eol) >= 1) {
				// First hunk header; break out and parse them later.
				break;
			}
			else if (RawParseUtils.Match(buf, ptr, OldName) >= 0) {
				ParseOldName(ptr, eol);
			}
			else if (RawParseUtils.Match(buf, ptr, NewName) >= 0) {
				ParseNewName(ptr, eol);
			}
			else if (RawParseUtils.Match(buf, ptr, OLD_MODE) >= 0) {
				oldMode = ParseFileMode(ptr + OLD_MODE.Length, eol);
			}
			else if (RawParseUtils.Match(buf, ptr, NEW_MODE) >= 0) {
				newMode = ParseFileMode(ptr + NEW_MODE.Length, eol);
			}
			else if (RawParseUtils.Match(buf, ptr, DeletedFileMode) >= 0) {
				oldMode = ParseFileMode(ptr + DeletedFileMode.Length, eol);
				newMode = FileMode.Missing;
				changeType = DiffEntry.ChangeType.Delete;
			}
			else if (RawParseUtils.Match(buf, ptr, NewFileMode) >= 0) {
				ParseNewFileMode(ptr, eol);
			}
			else if (RawParseUtils.Match(buf, ptr, CopyFrom) >= 0) {
				oldPath = ParseName(oldPath, ptr + CopyFrom.Length, eol);
				changeType = DiffEntry.ChangeType.Copy;
			}
			else if (RawParseUtils.Match(buf, ptr, CopyTo) >= 0) {
				newPath = ParseName(newPath, ptr + CopyTo.Length, eol);
				changeType = DiffEntry.ChangeType.Copy;
			}
			else if (RawParseUtils.Match(buf, ptr, RenameOld) >= 0) {
				oldPath = ParseName(oldPath, ptr + RenameOld.Length, eol);
				changeType = DiffEntry.ChangeType.Rename;
			}
			else if (RawParseUtils.Match(buf, ptr, RenameNew) >= 0) {
				newPath = ParseName(newPath, ptr + RenameNew.Length, eol);
				changeType = DiffEntry.ChangeType.Rename;
			}
			else if (RawParseUtils.Match(buf, ptr, RenameFrom) >= 0) {
				oldPath = ParseName(oldPath, ptr + RenameFrom.Length, eol);
				changeType = DiffEntry.ChangeType.Rename;
			}
			else if (RawParseUtils.Match(buf, ptr, RenameTo) >= 0) {
				newPath = ParseName(newPath, ptr + RenameTo.Length, eol);
				changeType = DiffEntry.ChangeType.Rename;
			}
			else if (RawParseUtils.Match(buf, ptr, SimilarityIndex) >= 0) {
				score = RawParseUtils.ParseBase10(buf, ptr + SimilarityIndex.Length, null);
			}
			else if (RawParseUtils.Match(buf, ptr, DissimilarityIndex) >= 0) {
				score = RawParseUtils.ParseBase10(buf, ptr + DissimilarityIndex.Length, null);
			}
			else if (RawParseUtils.Match(buf, ptr, Index) >= 0) {
				ParseIndexLine(ptr + Index.Length, eol);
			}
			else {
				// Probably an empty patch (stat dirty).
				break;
			}
			ptr = eol;
		}
		return ptr;
	}

	internal virtual void ParseOldName(int ptr, int eol) {
		oldPath = P1(ParseName(oldPath, ptr + OldName.Length, eol));
		if (ReferenceEquals(oldPath, DiffEntry.DevNull)) {
			changeType = DiffEntry.ChangeType.Add;
		}
	}

	internal virtual void ParseNewName(int ptr, int eol) {
		newPath = P1(ParseName(newPath, ptr + NewName.Length, eol));
		if (ReferenceEquals(newPath, DiffEntry.DevNull)) {
			changeType = DiffEntry.ChangeType.Delete;
		}
	}

	protected internal virtual void ParseNewFileMode(int ptr, int eol) {
		oldMode = FileMode.Missing;
		newMode = ParseFileMode(ptr + NewFileMode.Length, eol);
		changeType = DiffEntry.ChangeType.Add;
	}

	internal virtual int ParseTraditionalHeaders(int ptr, int end) {
		while (ptr < end) {
			int eol = RawParseUtils.NextLF(buf, ptr);
			if (IsHunkHdr(buf, ptr, eol) >= 1) {
				// First hunk header; break out and parse them later.
				break;
			}
			else if (RawParseUtils.Match(buf, ptr, OldName) >= 0) {
				ParseOldName(ptr, eol);
			}
			else if (RawParseUtils.Match(buf, ptr, NewName) >= 0) {
				ParseNewName(ptr, eol);
			}
			else {
				// Possibly an empty patch.
				break;
			}
			ptr = eol;
		}
		return ptr;
	}

	private string ParseName(string expect, int ptr, int end) {
		if (ptr == end) {
			return expect;
		}
		string r;
		if (buf[ptr] == '"') {
			// New style GNU diff format
			//
			r = QuotedString.GitPath.Dequote(buf, ptr, end - 1);
		}
		else {
			// Older style GNU diff format, an optional tab ends the name.
			//
			int tab = end;
			while (ptr < tab && buf[tab - 1] != '\t') {
				tab--;
			}
			if (ptr == tab) {
				tab = end;
			}
			r = RawParseUtils.Decode(StandardCharsets.UTF_8, buf, ptr, tab - 1);
		}
		if (r.Equals(DiffEntry.DevNull)) {
			r = DiffEntry.DevNull;
		}
		return r;
	}

	private static string P1(string r) {
		int s = r.IndexOfOrdinal('/');
		return s > 0 ? r.Substring(s + 1) : r;
	}

	internal virtual FileMode ParseFileMode(int ptr, int end) {
		int tmp = 0;
		while (ptr < end - 1) {
			tmp <<= 3;
			tmp += (sbyte)buf[ptr++] - '0';
		}
		return FileMode.FromBits(tmp);
	}

	protected internal virtual void ParseIndexLine(int ptr, int end) {
		// "index $asha1..$bsha1[ $mode]" where $asha1 and $bsha1
		// can be unique abbreviations
		//
		int dot2 = RawParseUtils.NextLF(buf, ptr, '.');
		int mode = RawParseUtils.NextLF(buf, dot2, ' ');
		oldId = AbbreviatedObjectId.FromString(buf, ptr, dot2 - 1);
		newId = AbbreviatedObjectId.FromString(buf, dot2 + 1, mode - 1);
		if (mode < end) {
			newMode = oldMode = ParseFileMode(mode, end);
		}
	}

	private bool Eq(int aPtr, int aEnd, int bPtr, int bEnd) {
		if (aEnd - aPtr != bEnd - bPtr) {
			return false;
		}
		while (aPtr < aEnd) {
			if (buf[aPtr++] != buf[bPtr++]) {
				return false;
			}
		}
		return true;
	}

	/// <summary>Determine if this is a patch hunk header.</summary>
	/// <param name="buf">the buffer to scan</param>
	/// <param name="start">first position in the buffer to evaluate</param>
	/// <param name="end">
	/// last position to consider; usually the end of the buffer (
	///            <c>buf.length</c>) or the first position on the next
	///            line. This is only used to avoid very long runs of '@' from
	///            killing the scan loop.
	/// </param>
	/// <returns>
	/// the number of "ancestor revisions" in the hunk header. A
	///         traditional two-way diff ("@@ -...") returns 1; a combined diff
	///         for a 3 way-merge returns 3. If this is not a hunk header, 0 is
	///         returned instead.
	/// </returns>
	internal static int IsHunkHdr(byte[] buf, int start, int end) {
		int ptr = start;
		while (ptr < end && buf[ptr] == '@') {
			ptr++;
		}
		if (ptr - start < 2) {
			return 0;
		}
		if (ptr == end || buf[ptr++] != ' ') {
			return 0;
		}
		if (ptr == end || buf[ptr++] != '-') {
			return 0;
		}
		return (ptr - 3) - start;
	}
}
