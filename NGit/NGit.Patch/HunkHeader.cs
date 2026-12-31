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
using Edit = NGit.Diff.Edit;
using EditList = NGit.Diff.EditList;
using JGitText = NGit.Internal.JGitText;
using MutableInteger = NGit.Util.MutableInteger;
using RawParseUtils = NGit.Util.RawParseUtils;

/// <summary>Hunk header describing the layout of a single block of lines</summary>
public class HunkHeader {
	/// <summary>Details about an old image of the file.</summary>
	public abstract class OldImage {
		/// <summary>First line number the hunk starts on in this file.</summary>
		internal int startLine;

		/// <summary>Total number of lines this hunk covers in this file.</summary>
		internal int lineCount;

		/// <summary>Number of lines deleted by the post-image from this file.</summary>
		internal int nDeleted;

		/// <summary>Number of lines added by the post-image not in this file.</summary>
		internal int nAdded;

		/// <summary>Get line number where hunk starts</summary>
		/// <value>first line number the hunk starts on in this file.</value>
		public virtual int StartLine => startLine;

		/// <summary>Get number of lines this hunk covers</summary>
		/// <value>total number of lines this hunk covers in this file.</value>
		public virtual int LineCount => lineCount;

		/// <summary>Get number of lines deleted by the post-image</summary>
		/// <value>number of lines deleted by the post-image from this file.</value>
		public virtual int LinesDeleted => nDeleted;

		/// <summary>Get number of lines added by the post-image</summary>
		/// <value>number of lines added by the post-image not in this file.</value>
		public virtual int LinesAdded => nAdded;

		/// <summary>Get id of the pre-image file</summary>
		/// <value>object id of the pre-image file.</value>
		public abstract AbbreviatedObjectId Id { get; }
	}

	internal readonly global::NGit.Patch.FileHeader file;

	/// <summary>Offset within <c>file</c>.buf to the "@@ -" line.</summary>
	internal readonly int startOffset;

	/// <summary>Position 1 past the end of this hunk within <c>file</c>'s buf.</summary>
	internal int endOffset;

	private readonly HunkHeader.OldImage old;

	/// <summary>First line number in the post-image file where the hunk starts</summary>
	internal int newStartLine;

	/// <summary>Total number of post-image lines this hunk covers (context + inserted)</summary>
	internal int newLineCount;

	/// <summary>Total number of lines of context appearing in this hunk</summary>
	internal int nContext;

	private EditList editList;

	internal HunkHeader(global::NGit.Patch.FileHeader fh, int offset) : this(fh, offset, new OldImage_1(fh)) {
	}

	internal HunkHeader(global::NGit.Patch.FileHeader fh, int offset, HunkHeader.OldImage oi) {
		file = fh;
		startOffset = offset;
		old = oi;
	}

	internal HunkHeader(global::NGit.Patch.FileHeader fh, EditList editList) : this(fh, fh.buf.Length) {
		this.editList = editList;
		endOffset = startOffset;
		nContext = 0;
		if (editList.IsEmpty()) {
			newStartLine = 0;
			newLineCount = 0;
		}
		else {
			newStartLine = editList.Get(0).BeginB;
			Edit last = editList.Get(editList.Size() - 1);
			newLineCount = last.EndB - newStartLine;
		}
	}

	/// <summary>Get header for the file this hunk applies to.</summary>
	/// <value>header for the file this hunk applies to.</value>
	public virtual global::NGit.Patch.FileHeader FileHeader => file;

	/// <summary>Get the byte array holding this hunk's patch script.</summary>
	/// <value>the byte array holding this hunk's patch script.</value>
	public virtual byte[] Buffer => file.buf;

	/// <summary>Get offset of the start of this hunk in <see cref="HunkHeader.Buffer"/>.</summary>
	/// <value>offset of the start of this hunk in <see cref="HunkHeader.Buffer"/>.</value>
	public virtual int StartOffset => startOffset;

	/// <summary>Get offset one past the end of the hunk in <see cref="HunkHeader.Buffer"/>.</summary>
	/// <value>offset one past the end of the hunk in <see cref="HunkHeader.Buffer"/>.</value>
	public virtual int EndOffset => endOffset;

	/// <summary>Get information about the old image mentioned in this hunk.</summary>
	/// <returns>information about the old image mentioned in this hunk.</returns>
	public virtual HunkHeader.OldImage GetOldImage() {
		return old;
	}

	/// <summary>Get first line number in the post-image file where the hunk starts.</summary>
	/// <value>first line number in the post-image file where the hunk starts.</value>
	public virtual int NewStartLine => newStartLine;

	/// <summary>Get total number of post-image lines this hunk covers.</summary>
	/// <value>total number of post-image lines this hunk covers.</value>
	public virtual int NewLineCount => newLineCount;

	/// <summary>Get total number of lines of context appearing in this hunk.</summary>
	/// <value>total number of lines of context appearing in this hunk.</value>
	public virtual int LinesContext => nContext;

	/// <summary>Convert to a list describing the content edits performed within the hunk.</summary>
	/// <returns>a list describing the content edits performed within the hunk.</returns>
	public virtual EditList ToEditList() {
		if (editList == null) {
			editList = new EditList();
			byte[] buf = file.buf;
			int c = RawParseUtils.NextLF(buf, startOffset);
			int oLine = old.startLine;
			int nLine = newStartLine;
			Edit @in = null;
			for (; c < endOffset; c = RawParseUtils.NextLF(buf, c)) {
				switch (buf[c]) {
				case unchecked((byte)(' ')):
				case unchecked((byte)('\n')):
					@in = null;
					oLine++;
					nLine++;
					continue;
				case unchecked((byte)('-')):
					if (@in == null) {
						@in = new Edit(oLine - 1, nLine - 1);
						editList.Add(@in);
					}
					oLine++;
					@in.ExtendA();
					continue;
				case unchecked((byte)('+')):
					if (@in == null) {
						@in = new Edit(oLine - 1, nLine - 1);
						editList.Add(@in);
					}
					nLine++;
					@in.ExtendB();
					continue;
				case unchecked((byte)('\\')):
					// Matches "\ No newline at end of file"
					continue;
				default:
					goto SCAN_break;
				}
			}
			SCAN_break: ;
		}
		return editList;
	}

	internal virtual void ParseHeader() {
		// Parse "@@ -236,9 +236,9 @@ protected boolean"
		//
		byte[] buf = file.buf;
		MutableInteger ptr = new MutableInteger();
		ptr.value = RawParseUtils.NextLF(buf, startOffset, ' ');
		old.startLine = -RawParseUtils.ParseBase10(buf, ptr.value, ptr);
		if (buf[ptr.value] == ',') {
			old.lineCount = RawParseUtils.ParseBase10(buf, ptr.value + 1, ptr);
		}
		else {
			old.lineCount = 1;
		}
		newStartLine = RawParseUtils.ParseBase10(buf, ptr.value + 1, ptr);
		if (buf[ptr.value] == ',') {
			newLineCount = RawParseUtils.ParseBase10(buf, ptr.value + 1, ptr);
		}
		else {
			newLineCount = 1;
		}
	}

	internal virtual int ParseBody(Patch script, int end) {
		byte[] buf = file.buf;
		int c = RawParseUtils.NextLF(buf, startOffset);
		int last = c;
		old.nDeleted = 0;
		old.nAdded = 0;
		for (; c < end; last = c, c = RawParseUtils.NextLF(buf, c)) {
			switch (buf[c]) {
			case unchecked((byte)(' ')):
			case unchecked((byte)('\n')):
				nContext++;
				continue;
			case unchecked((byte)('-')):
				old.nDeleted++;
				continue;
			case unchecked((byte)('+')):
				old.nAdded++;
				continue;
			case unchecked((byte)('\\')):
				// Matches "\ No newline at end of file"
				continue;
			default:
				goto SCAN_break;
			}
		}
		SCAN_break: ;
		if (last < end && nContext + old.nDeleted - 1 == old.lineCount && nContext + old.nAdded == newLineCount && RawParseUtils.Match(buf, last, Patch.SIG_FOOTER) >= 0) {
			// This is an extremely common occurrence of "corruption".
			// Users add footers with their signatures after this mark,
			// and git diff adds the git executable version number.
			// Let it slide; the hunk otherwise looked sound.
			//
			old.nDeleted--;
			return last;
		}
		if (nContext + old.nDeleted < old.lineCount) {
			int missingCount = old.lineCount - (nContext + old.nDeleted);
			script.Error(buf, startOffset, MessageFormat.Format(JGitText.Get().truncatedHunkOldLinesMissing, Integer.ValueOf(missingCount)));
		}
		else if (nContext + old.nAdded < newLineCount) {
			int missingCount = newLineCount - (nContext + old.nAdded);
			script.Error(buf, startOffset, MessageFormat.Format(JGitText.Get().truncatedHunkNewLinesMissing, Integer.ValueOf(missingCount)));
		}
		else if (nContext + old.nDeleted > old.lineCount || nContext + old.nAdded > newLineCount) {
			string oldcnt = old.lineCount + ":" + newLineCount;
			//$NON-NLS-1$
			string newcnt = (nContext + old.nDeleted) + ":" + (nContext + old.nAdded);
			script.Warn(buf, startOffset, MessageFormat.Format(JGitText.Get().hunkHeaderDoesNotMatchBodyLineCountOf, oldcnt, newcnt));
		}
		return c;
	}

	internal virtual void ExtractFileLines(OutputStream[] @out) {
		byte[] buf = file.buf;
		int ptr = startOffset;
		int eol = RawParseUtils.NextLF(buf, ptr);
		if (endOffset <= eol) {
			return;
		}
		// Treat the hunk header as though it were from the ancestor,
		// as it may have a function header appearing after it which
		// was copied out of the ancestor file.
		//
		@out[0].Write(buf, ptr, eol - ptr);
		for (ptr = eol; ptr < endOffset; ptr = eol) {
			eol = RawParseUtils.NextLF(buf, ptr);
			switch (buf[ptr]) {
			case unchecked((byte)(' ')):
			case unchecked((byte)('\n')):
			case unchecked((byte)('\\')):
				@out[0].Write(buf, ptr, eol - ptr);
				@out[1].Write(buf, ptr, eol - ptr);
				break;
			case unchecked((byte)('-')):
				@out[0].Write(buf, ptr, eol - ptr);
				break;
			case unchecked((byte)('+')):
				@out[1].Write(buf, ptr, eol - ptr);
				break;
			default:
				goto SCAN_break;
			}
		}
		SCAN_break: ;
	}

	internal virtual void ExtractFileLines(StringBuilder sb, string[] text, int[] offsets) {
		byte[] buf = file.buf;
		int ptr = startOffset;
		int eol = RawParseUtils.NextLF(buf, ptr);
		if (endOffset <= eol) {
			return;
		}
		CopyLine(sb, text, offsets, 0);
		for (ptr = eol; ptr < endOffset; ptr = eol) {
			eol = RawParseUtils.NextLF(buf, ptr);
			switch (buf[ptr]) {
			case unchecked((byte)(' ')):
			case unchecked((byte)('\n')):
			case unchecked((byte)('\\')):
				CopyLine(sb, text, offsets, 0);
				SkipLine(text, offsets, 1);
				break;
			case unchecked((byte)('-')):
				CopyLine(sb, text, offsets, 0);
				break;
			case unchecked((byte)('+')):
				CopyLine(sb, text, offsets, 1);
				break;
			default:
				goto SCAN_break;
			}
		}
		SCAN_break: ;
	}

	internal virtual void CopyLine(StringBuilder sb, string[] text, int[] offsets, int fileIdx) {
		string s = text[fileIdx];
		int start = offsets[fileIdx];
		int end = s.IndexOfOrdinal('\n', start);
		if (end < 0) {
			end = s.Length;
		}
		else {
			end++;
		}
		sb.Append(Strings.Chars(s), start, end);
		offsets[fileIdx] = end;
	}

	internal virtual void SkipLine(string[] text, int[] offsets, int fileIdx) {
		string s = text[fileIdx];
		int end = s.IndexOfOrdinal('\n', offsets[fileIdx]);
		offsets[fileIdx] = end < 0 ? s.Length : end + 1;
	}

	public override string ToString() {
		StringBuilder buf = new StringBuilder();
		buf.Append("HunkHeader[");
		buf.Append(GetOldImage().StartLine);
		buf.Append(',');
		buf.Append(GetOldImage().LineCount);
		buf.Append("->");
		buf.Append(NewStartLine).Append(',').Append(NewLineCount);
		buf.Append(']');
		return buf.ToString();
	}

	internal sealed class OldImage_1 : HunkHeader.OldImage {
		internal OldImage_1(global::NGit.Patch.FileHeader val_fh) {
			this.val_fh = val_fh;
		}

		public override AbbreviatedObjectId Id => val_fh.OldId;

		internal readonly global::NGit.Patch.FileHeader val_fh;
	}
}
