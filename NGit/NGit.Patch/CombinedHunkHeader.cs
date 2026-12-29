/*
 * Copyright (C) 2008, Google Inc. and others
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
using JGitText = NGit.Internal.JGitText;
using MutableInteger = NGit.Util.MutableInteger;
using RawParseUtils = NGit.Util.RawParseUtils;

/*
 * Hunk header for a hunk appearing in a "diff --cc" style patch.
 */
public class CombinedHunkHeader : HunkHeader {
	internal abstract class CombinedOldImage : HunkHeader.OldImage {
		internal int nContext;
	}

	private CombinedHunkHeader.CombinedOldImage[] old;

	internal CombinedHunkHeader(CombinedFileHeader fh, int offset) : base(fh, offset, null) {
		old = new CombinedHunkHeader.CombinedOldImage[fh.GetParentCount()];
		for (int i = 0; i < old.Length; i++) {
			int imagePos = i;
			old[i] = new CombinedOldImage_1(this, fh, imagePos);
		}
	}

	public override CombinedFileHeader GetFileHeader() {
		return (CombinedFileHeader)base.GetFileHeader();
	}

	public override HunkHeader.OldImage GetOldImage() {
		return GetOldImage(0);
	}

	/*
	 * Get the OldImage data related to the nth ancestor
	 *
	 * @param nthParent
	 *            the ancestor to get the old image data of
	 * @return image data of the requested ancestor.
	 */
	public virtual HunkHeader.OldImage GetOldImage(int nthParent) {
		return old[nthParent];
	}

	internal override void ParseHeader() {
		// Parse "@@@ -55,12 -163,13 +163,15 @@@ protected boolean"
		//
		byte[] buf = file.buf;
		MutableInteger ptr = new MutableInteger();
		ptr.value = RawParseUtils.NextLF(buf, startOffset, ' ');
		foreach (CombinedHunkHeader.CombinedOldImage o in old) {
			o.startLine = -RawParseUtils.ParseBase10(buf, ptr.value, ptr);
			if (buf[ptr.value] == ',') {
				o.lineCount = RawParseUtils.ParseBase10(buf, ptr.value + 1, ptr);
			}
			else {
				o.lineCount = 1;
			}
		}
		newStartLine = RawParseUtils.ParseBase10(buf, ptr.value + 1, ptr);
		if (buf[ptr.value] == ',') {
			newLineCount = RawParseUtils.ParseBase10(buf, ptr.value + 1, ptr);
		}
		else {
			newLineCount = 1;
		}
	}

	internal override int ParseBody(Patch script, int end) {
		byte[] buf = file.buf;
		int c = RawParseUtils.NextLF(buf, startOffset);
		foreach (CombinedHunkHeader.CombinedOldImage o in old) {
			o.nDeleted = 0;
			o.nAdded = 0;
			o.nContext = 0;
		}
		nContext = 0;
		int nAdded = 0;
		for (int eol; c < end; c = eol) {
			eol = RawParseUtils.NextLF(buf, c);
			if (eol - c < old.Length + 1) {
				// Line isn't long enough to mention the state of each
				// ancestor. It must be the end of the hunk.
				goto SCAN_break;
			}
			switch (buf[c]) {
			case unchecked((byte)(' ')):
			case unchecked((byte)('-')):
			case unchecked((byte)('+')):
				break;
			default:
				// Line can't possibly be part of this hunk; the first
				// ancestor information isn't recognizable.
				//
				goto SCAN_break;
			}
			int localcontext = 0;
			for (int ancestor = 0; ancestor < old.Length; ancestor++) {
				switch (buf[c + ancestor]) {
				case unchecked((byte)(' ')):
					localcontext++;
					old[ancestor].nContext++;
					continue;
				case unchecked((byte)('-')):
					old[ancestor].nDeleted++;
					continue;
				case unchecked((byte)('+')):
					old[ancestor].nAdded++;
					nAdded++;
					continue;
				default:
					goto SCAN_break;
				}
			}
			if (localcontext == old.Length) {
				nContext++;
			}
		}
		SCAN_break: ;
		for (int ancestor = 0; ancestor < old.Length; ancestor++) {
			CombinedHunkHeader.CombinedOldImage o = old[ancestor];
			int cmp = o.nContext + o.nDeleted;
			if (cmp < o.lineCount) {
				int missingCnt = o.lineCount - cmp;
				script.Error(buf, startOffset, MessageFormat.Format(JGitText.Get().truncatedHunkLinesMissingForAncestor, Integer.ValueOf(missingCnt), Integer.ValueOf(ancestor + 1)));
			}
		}
		if (nContext + nAdded < newLineCount) {
			int missingCount = newLineCount - (nContext + nAdded);
			script.Error(buf, startOffset, MessageFormat.Format(JGitText.Get().truncatedHunkNewLinesMissing, Integer.ValueOf(missingCount)));
		}
		return c;
	}

	internal override void ExtractFileLines(OutputStream[] @out) {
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
			if (eol - ptr < old.Length + 1) {
				// Line isn't long enough to mention the state of each
				// ancestor. It must be the end of the hunk.
				goto SCAN_break;
			}
			switch (buf[ptr]) {
			case unchecked((byte)(' ')):
			case unchecked((byte)('-')):
			case unchecked((byte)('+')):
				break;
			default:
				// Line can't possibly be part of this hunk; the first
				// ancestor information isn't recognizable.
				//
				goto SCAN_break;
			}
			int delcnt = 0;
			for (int ancestor = 0; ancestor < old.Length; ancestor++) {
				switch (buf[ptr + ancestor]) {
				case unchecked((byte)('-')):
					delcnt++;
					@out[ancestor].Write(buf, ptr, eol - ptr);
					continue;
				case unchecked((byte)(' ')):
					@out[ancestor].Write(buf, ptr, eol - ptr);
					continue;
				case unchecked((byte)('+')):
					continue;
				default:
					goto SCAN_break;
				}
			}
			if (delcnt < old.Length) {
				// This line appears in the new file if it wasn't deleted
				// relative to all ancestors.
				//
				@out[old.Length].Write(buf, ptr, eol - ptr);
			}
		}
		SCAN_break: ;
	}

	internal override void ExtractFileLines(StringBuilder sb, string[] text, int[] offsets) {
		byte[] buf = file.buf;
		int ptr = startOffset;
		int eol = RawParseUtils.NextLF(buf, ptr);
		if (endOffset <= eol) {
			return;
		}
		CopyLine(sb, text, offsets, 0);
		for (ptr = eol; ptr < endOffset; ptr = eol) {
			eol = RawParseUtils.NextLF(buf, ptr);
			if (eol - ptr < old.Length + 1) {
				// Line isn't long enough to mention the state of each
				// ancestor. It must be the end of the hunk.
				goto SCAN_break;
			}
			switch (buf[ptr]) {
			case unchecked((byte)(' ')):
			case unchecked((byte)('-')):
			case unchecked((byte)('+')):
				break;
			default:
				// Line can't possibly be part of this hunk; the first
				// ancestor information isn't recognizable.
				//
				goto SCAN_break;
			}
			bool copied = false;
			for (int ancestor = 0; ancestor < old.Length; ancestor++) {
				switch (buf[ptr + ancestor]) {
				case unchecked((byte)(' ')):
				case unchecked((byte)('-')):
					if (copied) {
						SkipLine(text, offsets, ancestor);
					}
					else {
						CopyLine(sb, text, offsets, ancestor);
						copied = true;
					}
					continue;
				case unchecked((byte)('+')):
					continue;
				default:
					goto SCAN_break;
				}
			}
			if (!copied) {
				// If none of the ancestors caused the copy then this line
				// must be new across the board, so it only appears in the
				// text of the new file.
				//
				CopyLine(sb, text, offsets, old.Length);
			}
		}
		SCAN_break: ;
	}

	internal sealed class CombinedOldImage_1 : CombinedHunkHeader.CombinedOldImage {
		internal CombinedOldImage_1(CombinedHunkHeader outer_, CombinedFileHeader val_fh, int val_imagePos) {
			this.outer_ = outer_;
			this.val_fh = val_fh;
			this.val_imagePos = val_imagePos;
		}

		public override AbbreviatedObjectId GetId() {
			return val_fh.GetOldId(val_imagePos);
		}

		internal readonly CombinedFileHeader val_fh;

		internal readonly int val_imagePos;

		internal readonly CombinedHunkHeader outer_;
	}
}
