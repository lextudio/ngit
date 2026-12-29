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

/*
 * Hunk header describing the layout of a single block of lines
 */
public class HunkHeader {
	/* Details about an old image of the file. */
	public abstract class OldImage {
		/* First line number the hunk starts on in this file. */
		internal int startLine;

		/* Total number of lines this hunk covers in this file. */
		internal int lineCount;

		/* Number of lines deleted by the post-image from this file. */
		internal int nDeleted;

		/* Number of lines added by the post-image not in this file. */
		internal int nAdded;

		/*
		 * Get line number where hunk starts
		 *
		 * @return first line number the hunk starts on in this file.
		 */
		public virtual int GetStartLine() {
			return startLine;
		}

		/*
		 * Get number of lines this hunk covers
		 *
		 * @return total number of lines this hunk covers in this file.
		 */
		public virtual int GetLineCount() {
			return lineCount;
		}

		/*
		 * Get number of lines deleted by the post-image
		 *
		 * @return number of lines deleted by the post-image from this file.
		 */
		public virtual int GetLinesDeleted() {
			return nDeleted;
		}

		/*
		 * Get number of lines added by the post-image
		 *
		 * @return number of lines added by the post-image not in this file.
		 */
		public virtual int GetLinesAdded() {
			return nAdded;
		}

		/*
		 * Get id of the pre-image file
		 *
		 * @return object id of the pre-image file.
		 */
		public abstract AbbreviatedObjectId GetId();
	}

	internal readonly FileHeader file;

	/* Offset within {@link #file}.buf to the "@@ -" line. */
	internal readonly int startOffset;

	/* Position 1 past the end of this hunk within {@link #file}'s buf. */
	internal int endOffset;

	private readonly HunkHeader.OldImage old;

	/* First line number in the post-image file where the hunk starts */
	internal int newStartLine;

	/* Total number of post-image lines this hunk covers (context + inserted) */
	internal int newLineCount;

	/* Total number of lines of context appearing in this hunk */
	internal int nContext;

	private EditList editList;

	internal HunkHeader(FileHeader fh, int offset) : this(fh, offset, new OldImage_1(fh)) {
	}

	internal HunkHeader(FileHeader fh, int offset, HunkHeader.OldImage oi) {
		file = fh;
		startOffset = offset;
		old = oi;
	}

	internal HunkHeader(FileHeader fh, EditList editList) : this(fh, fh.buf.Length) {
		this.editList = editList;
		endOffset = startOffset;
		nContext = 0;
		if (editList.IsEmpty()) {
			newStartLine = 0;
			newLineCount = 0;
		}
		else {
			newStartLine = editList.Get(0).GetBeginB();
			Edit last = editList.Get(editList.Size() - 1);
			newLineCount = last.GetEndB() - newStartLine;
		}
	}

	/*
	 * Get header for the file this hunk applies to.
	 *
	 * @return header for the file this hunk applies to.
	 */
	public virtual FileHeader GetFileHeader() {
		return file;
	}

	/*
	 * Get the byte array holding this hunk's patch script.
	 *
	 * @return the byte array holding this hunk's patch script.
	 */
	public virtual byte[] GetBuffer() {
		return file.buf;
	}

	/*
	 * Get offset of the start of this hunk in {@link #getBuffer()}.
	 *
	 * @return offset of the start of this hunk in {@link #getBuffer()}.
	 */
	public virtual int GetStartOffset() {
		return startOffset;
	}

	/*
	 * Get offset one past the end of the hunk in {@link #getBuffer()}.
	 *
	 * @return offset one past the end of the hunk in {@link #getBuffer()}.
	 */
	public virtual int GetEndOffset() {
		return endOffset;
	}

	/*
	 * Get information about the old image mentioned in this hunk.
	 *
	 * @return information about the old image mentioned in this hunk.
	 */
	public virtual HunkHeader.OldImage GetOldImage() {
		return old;
	}

	/*
	 * Get first line number in the post-image file where the hunk starts.
	 *
	 * @return first line number in the post-image file where the hunk starts.
	 */
	public virtual int GetNewStartLine() {
		return newStartLine;
	}

	/*
	 * Get total number of post-image lines this hunk covers.
	 *
	 * @return total number of post-image lines this hunk covers.
	 */
	public virtual int GetNewLineCount() {
		return newLineCount;
	}

	/*
	 * Get total number of lines of context appearing in this hunk.
	 *
	 * @return total number of lines of context appearing in this hunk.
	 */
	public virtual int GetLinesContext() {
		return nContext;
	}

	/*
	 * Convert to a list describing the content edits performed within the hunk.
	 *
	 * @return a list describing the content edits performed within the hunk.
	 */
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
		buf.Append(GetOldImage().GetStartLine());
		buf.Append(',');
		buf.Append(GetOldImage().GetLineCount());
		buf.Append("->");
		buf.Append(GetNewStartLine()).Append(',').Append(GetNewLineCount());
		buf.Append(']');
		return buf.ToString();
	}

	internal sealed class OldImage_1 : HunkHeader.OldImage {
		internal OldImage_1(FileHeader val_fh) {
			this.val_fh = val_fh;
		}

		public override AbbreviatedObjectId GetId() {
			return val_fh.GetOldId();
		}

		internal readonly FileHeader val_fh;
	}
}
