/*
 * Copyright (C) 2008, Google Inc.
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com> and others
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
using RawParseUtils = NGit.Util.RawParseUtils;

/// <summary>Part of a "GIT binary patch" to describe the pre-image or post-image</summary>
public class BinaryHunk {
	[Sharpen.JavaName("LITERAL")] private static readonly byte[] Literal = Constants.EncodeASCII("literal ");

	//$NON-NLS-1$
	[Sharpen.JavaName("DELTA")] private static readonly byte[] Delta = Constants.EncodeASCII("delta ");

	//$NON-NLS-1$
	/// <summary>Type of information stored in a binary hunk.</summary>
	public class Type : Sharpen.Enum {
		/// <summary>The full content is stored, deflated.</summary>
		[Sharpen.JavaName("LITERAL_DEFLATED")] public static readonly Type LiteralDeflated = (Type)new Type().Init("LITERAL_DEFLATED", 0);

		/// <summary>A Git pack-style delta is stored, deflated.</summary>
		[Sharpen.JavaName("DELTA_DEFLATED")] public static readonly Type DeltaDeflated = (Type)new Type().Init("DELTA_DEFLATED", 1);

		private static readonly Type[] values_ = { LiteralDeflated, DeltaDeflated };

		public static Type[] Values() {
			return (Type[])values_.Clone();
		}

		public static Type ValueOf(string name) {
			return (Type)Sharpen.Enum.ValueOf(typeof(Type), name);
		}
	}

	private readonly global::NGit.Patch.FileHeader file;

	/// <summary>Offset within <c>file</c>.buf to the "literal" or "delta " line.</summary>
	internal readonly int startOffset;

	/// <summary>Position 1 past the end of this hunk within <c>file</c>'s buf.</summary>
	internal int endOffset;

	/// <summary>Type of the data meaning.</summary>
	private BinaryHunk.Type type;

	/// <summary>Inflated length of the data.</summary>
	private int length;

	internal BinaryHunk(global::NGit.Patch.FileHeader fh, int offset) {
		file = fh;
		startOffset = offset;
	}

	/// <summary>Get header for the file this hunk applies to.</summary>
	/// <value>header for the file this hunk applies to.</value>
	public virtual global::NGit.Patch.FileHeader FileHeader => file;

	/// <summary>Get the byte array holding this hunk's patch script.</summary>
	/// <value>the byte array holding this hunk's patch script.</value>
	public virtual byte[] Buffer => file.buf;

	/// <summary>Get offset the start of this hunk in <see cref="BinaryHunk.Buffer"/>.</summary>
	/// <value>offset the start of this hunk in <see cref="BinaryHunk.Buffer"/>.</value>
	public virtual int StartOffset => startOffset;

	/// <summary>Get offset one past the end of the hunk in <see cref="BinaryHunk.Buffer"/>.</summary>
	/// <value>offset one past the end of the hunk in <see cref="BinaryHunk.Buffer"/>.</value>
	public virtual int EndOffset => endOffset;

	/// <summary>Get type of this binary hunk.</summary>
	/// <returns>type of this binary hunk.</returns>
	public virtual BinaryHunk.Type GetType() {
		return type;
	}

	/// <summary>Get inflated size of this hunk's data.</summary>
	/// <value>inflated size of this hunk's data.</value>
	public virtual int Size => length;

	internal virtual int ParseHunk(int ptr, int end) {
		byte[] buf = file.buf;
		if (RawParseUtils.Match(buf, ptr, Literal) >= 0) {
			type = BinaryHunk.Type.LiteralDeflated;
			length = RawParseUtils.ParseBase10(buf, ptr + Literal.Length, null);
		}
		else if (RawParseUtils.Match(buf, ptr, Delta) >= 0) {
			type = BinaryHunk.Type.DeltaDeflated;
			length = RawParseUtils.ParseBase10(buf, ptr + Delta.Length, null);
		}
		else {
			// Not a valid binary hunk. Signal to the caller that
			// we cannot parse any further and that this line should
			// be treated otherwise.
			//
			return -1;
		}
		ptr = RawParseUtils.NextLF(buf, ptr);
		// Skip until the first blank line; that is the end of the binary
		// encoded information in this hunk. To save time we don't do a
		// validation of the binary data at this point.
		//
		while (ptr < end) {
			bool empty = buf[ptr] == '\n';
			ptr = RawParseUtils.NextLF(buf, ptr);
			if (empty) {
				break;
			}
		}
		return ptr;
	}
}
