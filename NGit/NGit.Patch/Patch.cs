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
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using RawParseUtils = NGit.Util.RawParseUtils;
using TemporaryBuffer = NGit.Util.TemporaryBuffer;

/// <summary>
/// A parsed collection of <see cref="FileHeader"/>s from a
/// unified diff patch file
/// </summary>
public class Patch {
	[Sharpen.JavaName("DIFF_GIT")] internal static readonly byte[] DiffGit = Constants.EncodeASCII("diff --git ");

	//$NON-NLS-1$
	[Sharpen.JavaName("DIFF_CC")] private static readonly byte[] DiffCc = Constants.EncodeASCII("diff --cc ");

	//$NON-NLS-1$
	[Sharpen.JavaName("DIFF_COMBINED")] private static readonly byte[] DiffCombined = Constants.EncodeASCII("diff --combined ");

	//$NON-NLS-1$
	[Sharpen.JavaName("BIN_HEADERS")] private static readonly byte[][] BinHeaders = new byte[][] { Constants.EncodeASCII("Binary files "), Constants.EncodeASCII("Files ") };

	//$NON-NLS-1$ //$NON-NLS-2$
	[Sharpen.JavaName("BIN_TRAILER")] private static readonly byte[] BinTrailer = Constants.EncodeASCII(" differ\n");

	//$NON-NLS-1$
	[Sharpen.JavaName("GIT_BINARY")] private static readonly byte[] GitBinary = Constants.EncodeASCII("GIT binary patch\n");

	//$NON-NLS-1$
	[Sharpen.JavaName("SIG_FOOTER")] internal static readonly byte[] SigFooter = Constants.EncodeASCII("-- \n");

	//$NON-NLS-1$
	/// <summary>The files, in the order they were parsed out of the input.</summary>
	private readonly List<FileHeader> files;

	/// <summary>Formatting errors, if any were identified.</summary>
	private readonly List<FormatError> errors;

	/// <summary>Create an empty patch.</summary>
	public Patch() {
		files = new ArrayList<FileHeader>();
		errors = new ArrayList<FormatError>(0);
	}

	/// <summary>Add a single file to this patch.</summary>
	/// <param name="fh">the header of the file.</param>
	/// <remarks>
	/// Typically files should be added by parsing the text through one of this
	/// class's parse methods.
	/// </remarks>
	public virtual void AddFile(FileHeader fh) {
		files.Add(fh);
	}

	/// <summary>Get list of files described in the patch, in occurrence order.</summary>
	/// <value>list of files described in the patch, in occurrence order.</value>
	public virtual List<FileHeader> Files => files;

	/// <summary>Add a formatting error to this patch script.</summary>
	/// <param name="err">the error description.</param>
	public virtual void AddError(FormatError err) {
		errors.Add(err);
	}

	/// <summary>Get collection of formatting errors.</summary>
	/// <value>collection of formatting errors, if any.</value>
	public virtual List<FormatError> Errors => errors;

	/// <summary>Parse a patch received from an InputStream.</summary>
	/// <param name="is">
	/// the stream to read the patch data from. The stream is read
	///            until EOF is reached.
	/// </param>
	/// <exception cref="System.IO.IOException">there was an error reading from the input stream.</exception>
	/// <remarks>
	/// Multiple parse calls on the same instance will concatenate the patch
	/// data, but each parse input must start with a valid file header (don't
	/// split a single file across parse calls).
	/// </remarks>
	public virtual void Parse(InputStream @is) {
		byte[] buf = ReadFully(@is);
		Parse(buf, 0, buf.Length);
	}

	private static byte[] ReadFully(InputStream @is) {
		using (TemporaryBuffer b = new TemporaryBuffer.Heap(Integer.MAX_VALUE))
		{
			b.Copy(@is);
			return b.ToByteArray();
		}
	}

	/// <summary>Parse a patch stored in a byte[].</summary>
	/// <param name="buf">the buffer to parse.</param>
	/// <param name="ptr">starting position to parse from.</param>
	/// <param name="end">
	/// 1 past the last position to end parsing. The total length to
	///            be parsed is <c>end - ptr</c>.
	/// </param>
	/// <remarks>
	/// Multiple parse calls on the same instance will concatenate the patch
	/// data, but each parse input must start with a valid file header (don't
	/// split a single file across parse calls).
	/// </remarks>
	public virtual void Parse(byte[] buf, int ptr, int end) {
		while (ptr < end) {
			ptr = ParseFile(buf, ptr, end);
		}
	}

	private int ParseFile(byte[] buf, int c, int end) {
		while (c < end) {
			if (FileHeader.IsHunkHdr(buf, c, end) >= 1) {
				// If we find a disconnected hunk header we might
				// have missed a file header previously. The hunk
				// isn't valid without knowing where it comes from.
				//
				Error(buf, c, JGitText.Get().hunkDisconnectedFromFile);
				c = RawParseUtils.NextLF(buf, c);
				continue;
			}
			// Valid git style patch?
			//
			if (RawParseUtils.Match(buf, c, DiffGit) >= 0) {
				return ParseDiffGit(buf, c, end);
			}
			if (RawParseUtils.Match(buf, c, DiffCc) >= 0) {
				return ParseDiffCombined(DiffCc, buf, c, end);
			}
			if (RawParseUtils.Match(buf, c, DiffCombined) >= 0) {
				return ParseDiffCombined(DiffCombined, buf, c, end);
			}
			// Junk between files? Leading junk? Traditional
			// (non-git generated) patch?
			//
			int n = RawParseUtils.NextLF(buf, c);
			if (n >= end) {
				// Patches cannot be only one line long. This must be
				// trailing junk that we should ignore.
				//
				return end;
			}
			if (n - c < 6) {
				// A valid header must be at least 6 bytes on the
				// first line, e.g. "--- a/b\n".
				//
				c = n;
				continue;
			}
			if (RawParseUtils.Match(buf, c, FileHeader.OldName) >= 0 && RawParseUtils.Match(buf, n, FileHeader.NewName) >= 0) {
				// Probably a traditional patch. Ensure we have at least
				// a "@@ -0,0" smelling line next. We only check the "@@ -".
				//
				int f = RawParseUtils.NextLF(buf, n);
				if (f >= end) {
					return end;
				}
				if (FileHeader.IsHunkHdr(buf, f, end) == 1) {
					return ParseTraditionalPatch(buf, c, end);
				}
			}
			c = n;
		}
		return c;
	}

	private int ParseDiffGit(byte[] buf, int start, int end) {
		FileHeader fh = new FileHeader(buf, start);
		int ptr = fh.ParseGitFileName(start + DiffGit.Length, end);
		if (ptr < 0) {
			return SkipFile(buf, start);
		}
		ptr = fh.ParseGitHeaders(ptr, end);
		ptr = ParseHunks(fh, ptr, end);
		fh.endOffset = ptr;
		AddFile(fh);
		return ptr;
	}

	private int ParseDiffCombined(byte[] hdr, byte[] buf, int start, int end) {
		CombinedFileHeader fh = new CombinedFileHeader(buf, start);
		int ptr = fh.ParseGitFileName(start + hdr.Length, end);
		if (ptr < 0) {
			return SkipFile(buf, start);
		}
		ptr = fh.ParseGitHeaders(ptr, end);
		ptr = ParseHunks(fh, ptr, end);
		fh.endOffset = ptr;
		AddFile(fh);
		return ptr;
	}

	private int ParseTraditionalPatch(byte[] buf, int start, int end) {
		FileHeader fh = new FileHeader(buf, start);
		int ptr = fh.ParseTraditionalHeaders(start, end);
		ptr = ParseHunks(fh, ptr, end);
		fh.endOffset = ptr;
		AddFile(fh);
		return ptr;
	}

	private static int SkipFile(byte[] buf, int ptr) {
		ptr = RawParseUtils.NextLF(buf, ptr);
		if (RawParseUtils.Match(buf, ptr, FileHeader.OldName) >= 0) {
			ptr = RawParseUtils.NextLF(buf, ptr);
		}
		return ptr;
	}

	private int ParseHunks(FileHeader fh, int c, int end) {
		byte[] buf = fh.buf;
		while (c < end) {
			// If we see a file header at this point, we have all of the
			// hunks for our current file. We should stop and report back
			// with this position so it can be parsed again later.
			//
			if (RawParseUtils.Match(buf, c, DiffGit) >= 0) {
				break;
			}
			if (RawParseUtils.Match(buf, c, DiffCc) >= 0) {
				break;
			}
			if (RawParseUtils.Match(buf, c, DiffCombined) >= 0) {
				break;
			}
			if (RawParseUtils.Match(buf, c, FileHeader.OldName) >= 0) {
				break;
			}
			if (RawParseUtils.Match(buf, c, FileHeader.NewName) >= 0) {
				break;
			}
			if (FileHeader.IsHunkHdr(buf, c, end) == fh.ParentCount) {
				HunkHeader h = fh.NewHunkHeader(c);
				h.ParseHeader();
				c = h.ParseBody(this, end);
				h.endOffset = c;
				fh.AddHunk(h);
				if (c < end) {
					switch (buf[c]) {
					case unchecked((byte)('@')):
					case unchecked((byte)('d')):
					case unchecked((byte)('\n')):
						break;
					default:
						if (RawParseUtils.Match(buf, c, SigFooter) < 0) {
							Warn(buf, c, JGitText.Get().unexpectedHunkTrailer);
						}
						break;
					}
				}
				continue;
			}
			int eol = RawParseUtils.NextLF(buf, c);
			if (fh.Hunks.IsEmpty() && RawParseUtils.Match(buf, c, GitBinary) >= 0) {
				fh.patchType = FileHeader.PatchType.GitBinary;
				return ParseGitBinary(fh, eol, end);
			}
			if (fh.Hunks.IsEmpty() && BinTrailer.Length < eol - c && RawParseUtils.Match(buf, eol - BinTrailer.Length, BinTrailer) >= 0 && MatchAny(buf, c, BinHeaders)) {
				// The patch is a binary file diff, with no deltas.
				//
				fh.patchType = FileHeader.PatchType.Binary;
				return eol;
			}
			// Skip this line and move to the next. Its probably garbage
			// after the last hunk of a file.
			//
			c = eol;
		}
		if (fh.Hunks.IsEmpty() && fh.GetPatchType() == FileHeader.PatchType.Unified && !fh.HasMetaDataChanges()) {
			// Hmm, an empty patch? If there is no metadata here we
			// really have a binary patch that we didn't notice above.
			//
			fh.patchType = FileHeader.PatchType.Binary;
		}
		return c;
	}

	private int ParseGitBinary(FileHeader fh, int c, int end) {
		BinaryHunk postImage = new BinaryHunk(fh, c);
		int nEnd = postImage.ParseHunk(c, end);
		if (nEnd < 0) {
			// Not a binary hunk.
			//
			Error(fh.buf, c, JGitText.Get().missingForwardImageInGITBinaryPatch);
			return c;
		}
		c = nEnd;
		postImage.endOffset = c;
		fh.forwardBinaryHunk = postImage;
		BinaryHunk preImage = new BinaryHunk(fh, c);
		int oEnd = preImage.ParseHunk(c, end);
		if (oEnd >= 0) {
			c = oEnd;
			preImage.endOffset = c;
			fh.reverseBinaryHunk = preImage;
		}
		return c;
	}

	internal virtual void Warn(byte[] buf, int ptr, string msg) {
		AddError(new FormatError(buf, ptr, FormatError.Severity.Warning, msg));
	}

	internal virtual void Error(byte[] buf, int ptr, string msg) {
		AddError(new FormatError(buf, ptr, FormatError.Severity.Error, msg));
	}

	private static bool MatchAny(byte[] buf, int c, byte[][] srcs) {
		foreach (byte[] s in srcs) {
			if (RawParseUtils.Match(buf, c, s) >= 0) {
				return true;
			}
		}
		return false;
	}
}
