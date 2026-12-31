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
using Constants = NGit.Constants;
using DiffEntry = NGit.Diff.DiffEntry;
using FileMode = NGit.FileMode;
using RawParseUtils = NGit.Util.RawParseUtils;

/// <summary>A file in the Git "diff --cc" or "diff --combined" format.</summary>
/// <remarks>
/// A combined diff shows an n-way comparison between two or more ancestors and
/// the final revision. Its primary function is to perform code reviews on a
/// merge which introduces changes not in any ancestor.
/// </remarks>
public class CombinedFileHeader : FileHeader {
	[Sharpen.JavaName("MODE")] private static readonly byte[] Mode = Constants.EncodeASCII("mode ");

	//$NON-NLS-1$
	private AbbreviatedObjectId[] oldIds;

	private FileMode[] oldModes;

	internal CombinedFileHeader(byte[] b, int offset) : base(b, offset) {
	}

	public override List<HunkHeader> Hunks => base.Hunks;

	/// <summary>Number of ancestor revisions mentioned in this diff.</summary>
	/// <value>number of ancestor revisions mentioned in this diff.</value>
	public override int ParentCount => oldIds.Length;

	/// <summary>Get the file mode of the first parent.</summary>
	/// <value>get the file mode of the first parent.</value>
	public override FileMode OldMode => GetOldMode(0);

	/// <summary>Get the file mode of the nth ancestor</summary>
	/// <param name="nthParent">the ancestor to get the mode of</param>
	/// <returns>the mode of the requested ancestor.</returns>
	public virtual FileMode GetOldMode(int nthParent) {
		return oldModes[nthParent];
	}

	/// <summary>Get the object id of the first parent.</summary>
	/// <value>get the object id of the first parent.</value>
	public override AbbreviatedObjectId OldId => GetOldId(0);

	/// <summary>Get the ObjectId of the nth ancestor</summary>
	/// <param name="nthParent">the ancestor to get the object id of</param>
	/// <returns>the id of the requested ancestor.</returns>
	public virtual AbbreviatedObjectId GetOldId(int nthParent) {
		return oldIds[nthParent];
	}

	public override string GetScriptText(Charset ocs, Charset ncs) {
		Charset[] cs = new Charset[ParentCount + 1];
		Arrays.Fill(cs, ocs);
		cs[ParentCount] = ncs;
		return GetScriptText(cs);
	}

	public override string GetScriptText(Charset[] charsetGuess) {
		return base.GetScriptText(charsetGuess);
	}

	internal override int ParseGitHeaders(int ptr, int end) {
		while (ptr < end) {
			int eol = RawParseUtils.NextLF(buf, ptr);
			if (FileHeader.IsHunkHdr(buf, ptr, end) >= 1) {
				// First hunk header; break out and parse them later.
				break;
			}
			else if (RawParseUtils.Match(buf, ptr, FileHeader.OldName) >= 0) {
				ParseOldName(ptr, eol);
			}
			else if (RawParseUtils.Match(buf, ptr, FileHeader.NewName) >= 0) {
				ParseNewName(ptr, eol);
			}
			else if (RawParseUtils.Match(buf, ptr, FileHeader.Index) >= 0) {
				ParseIndexLine(ptr + FileHeader.Index.Length, eol);
			}
			else if (RawParseUtils.Match(buf, ptr, Mode) >= 0) {
				ParseModeLine(ptr + Mode.Length, eol);
			}
			else if (RawParseUtils.Match(buf, ptr, FileHeader.NewFileMode) >= 0) {
				ParseNewFileMode(ptr, eol);
			}
			else if (RawParseUtils.Match(buf, ptr, FileHeader.DeletedFileMode) >= 0) {
				ParseDeletedFileMode(ptr + FileHeader.DeletedFileMode.Length, eol);
			}
			else {
				// Probably an empty patch (stat dirty).
				break;
			}
			ptr = eol;
		}
		return ptr;
	}

	protected internal override void ParseIndexLine(int ptr, int eol) {
		// "index $asha1,$bsha1..$csha1"
		//
		List<AbbreviatedObjectId> ids = new ArrayList<AbbreviatedObjectId>();
		while (ptr < eol) {
			int comma = RawParseUtils.NextLF(buf, ptr, ',');
			if (eol <= comma) {
				break;
			}
			ids.Add(AbbreviatedObjectId.FromString(buf, ptr, comma - 1));
			ptr = comma;
		}
		oldIds = new AbbreviatedObjectId[ids.Size() + 1];
		ids.ToArray<AbbreviatedObjectId>(oldIds);
		int dot2 = RawParseUtils.NextLF(buf, ptr, '.');
		oldIds[ids.Size()] = AbbreviatedObjectId.FromString(buf, ptr, dot2 - 1);
		newId = AbbreviatedObjectId.FromString(buf, dot2 + 1, eol - 1);
		oldModes = new FileMode[oldIds.Length];
	}

	protected internal override void ParseNewFileMode(int ptr, int eol) {
		for (int i = 0; i < oldModes.Length; i++) {
			oldModes[i] = FileMode.Missing;
		}
		base.ParseNewFileMode(ptr, eol);
	}

	internal override HunkHeader NewHunkHeader(int offset) {
		return new CombinedHunkHeader(this, offset);
	}

	private void ParseModeLine(int ptr, int eol) {
		// "mode $amode,$bmode..$cmode"
		//
		int n = 0;
		while (ptr < eol) {
			int comma = RawParseUtils.NextLF(buf, ptr, ',');
			if (eol <= comma) {
				break;
			}
			oldModes[n++] = ParseFileMode(ptr, comma);
			ptr = comma;
		}
		int dot2 = RawParseUtils.NextLF(buf, ptr, '.');
		oldModes[n] = ParseFileMode(ptr, dot2);
		newMode = ParseFileMode(dot2 + 1, eol);
	}

	private void ParseDeletedFileMode(int ptr, int eol) {
		// "deleted file mode $amode,$bmode"
		//
		changeType = DiffEntry.ChangeType.Delete;
		int n = 0;
		while (ptr < eol) {
			int comma = RawParseUtils.NextLF(buf, ptr, ',');
			if (eol <= comma) {
				break;
			}
			oldModes[n++] = ParseFileMode(ptr, comma);
			ptr = comma;
		}
		oldModes[n] = ParseFileMode(ptr, eol);
		newMode = FileMode.Missing;
	}
}
