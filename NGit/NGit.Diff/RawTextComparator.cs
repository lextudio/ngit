/*
 * Copyright (C) 2009-2010, Google Inc.
 * Copyright (C) 2008-2009, Johannes E. Schindelin <johannes.schindelin@gmx.de> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Diff;

using Sharpen;
using IntList = NGit.Util.IntList;
using RawCharUtil = NGit.Util.RawCharUtil;

/// <summary>Equivalence function for <see cref="RawText"/>.</summary>
public abstract class RawTextComparator : SequenceComparator<RawText> {
	internal sealed class RawTextComparator_1 : RawTextComparator {
		internal RawTextComparator_1() {
		}

		public override bool Equals(RawText a, int ai, RawText b, int bi) {
			ai++;
			bi++;
			int @as = a.lines.Get(ai);
			int bs = b.lines.Get(bi);
			int ae = a.lines.Get(ai + 1);
			int be = b.lines.Get(bi + 1);
			if (ae - @as != be - bs) {
				return false;
			}
			while (@as < ae) {
				if (a.content[@as++] != b.content[bs++]) {
					return false;
				}
			}
			return true;
		}

		protected internal override int HashRegion(byte[] raw, int ptr, int end) {
			int hash = 5381;
			for (; ptr < end; ptr++) {
				hash = ((hash << 5) + hash) + (raw[ptr] & 0xff);
			}
			return hash;
		}
	}

	/// <summary>No special treatment.</summary>
	[Sharpen.JavaName("DEFAULT")] public static readonly RawTextComparator Default = new RawTextComparator_1();

	internal sealed class RawTextComparator_2 : RawTextComparator {
		internal RawTextComparator_2() {
		}

		public override bool Equals(RawText a, int ai, RawText b, int bi) {
			ai++;
			bi++;
			int @as = a.lines.Get(ai);
			int bs = b.lines.Get(bi);
			int ae = a.lines.Get(ai + 1);
			int be = b.lines.Get(bi + 1);
			ae = RawCharUtil.TrimTrailingWhitespace(a.content, @as, ae);
			be = RawCharUtil.TrimTrailingWhitespace(b.content, bs, be);
			while (@as < ae && bs < be) {
				byte ac = a.content[@as];
				byte bc = b.content[bs];
				while (@as < ae - 1 && RawCharUtil.IsWhitespace(ac)) {
					@as++;
					ac = a.content[@as];
				}
				while (bs < be - 1 && RawCharUtil.IsWhitespace(bc)) {
					bs++;
					bc = b.content[bs];
				}
				if (ac != bc) {
					return false;
				}
				@as++;
				bs++;
			}
			return @as == ae && bs == be;
		}

		protected internal override int HashRegion(byte[] raw, int ptr, int end) {
			int hash = 5381;
			for (; ptr < end; ptr++) {
				byte c = raw[ptr];
				if (!RawCharUtil.IsWhitespace(c)) {
					hash = ((hash << 5) + hash) + (c & 0xff);
				}
			}
			return hash;
		}
	}

	/// <summary>Ignores all whitespace.</summary>
	[Sharpen.JavaName("WS_IGNORE_ALL")] public static readonly RawTextComparator WsIgnoreAll = new RawTextComparator_2();

	internal sealed class RawTextComparator_3 : RawTextComparator {
		internal RawTextComparator_3() {
		}

		public override bool Equals(RawText a, int ai, RawText b, int bi) {
			ai++;
			bi++;
			int @as = a.lines.Get(ai);
			int bs = b.lines.Get(bi);
			int ae = a.lines.Get(ai + 1);
			int be = b.lines.Get(bi + 1);
			@as = RawCharUtil.TrimLeadingWhitespace(a.content, @as, ae);
			bs = RawCharUtil.TrimLeadingWhitespace(b.content, bs, be);
			if (ae - @as != be - bs) {
				return false;
			}
			while (@as < ae) {
				if (a.content[@as++] != b.content[bs++]) {
					return false;
				}
			}
			return true;
		}

		protected internal override int HashRegion(byte[] raw, int ptr, int end) {
			int hash = 5381;
			ptr = RawCharUtil.TrimLeadingWhitespace(raw, ptr, end);
			for (; ptr < end; ptr++) {
				hash = ((hash << 5) + hash) + (raw[ptr] & 0xff);
			}
			return hash;
		}
	}

	/// <summary>Ignore leading whitespace.</summary>
	[Sharpen.JavaName("WS_IGNORE_LEADING")] public static readonly RawTextComparator WsIgnoreLeading = new RawTextComparator_3();

	internal sealed class RawTextComparator_4 : RawTextComparator {
		internal RawTextComparator_4() {
		}

		public override bool Equals(RawText a, int ai, RawText b, int bi) {
			ai++;
			bi++;
			int @as = a.lines.Get(ai);
			int bs = b.lines.Get(bi);
			int ae = a.lines.Get(ai + 1);
			int be = b.lines.Get(bi + 1);
			ae = RawCharUtil.TrimTrailingWhitespace(a.content, @as, ae);
			be = RawCharUtil.TrimTrailingWhitespace(b.content, bs, be);
			if (ae - @as != be - bs) {
				return false;
			}
			while (@as < ae) {
				if (a.content[@as++] != b.content[bs++]) {
					return false;
				}
			}
			return true;
		}

		protected internal override int HashRegion(byte[] raw, int ptr, int end) {
			int hash = 5381;
			end = RawCharUtil.TrimTrailingWhitespace(raw, ptr, end);
			for (; ptr < end; ptr++) {
				hash = ((hash << 5) + hash) + (raw[ptr] & 0xff);
			}
			return hash;
		}
	}

	/// <summary>Ignores trailing whitespace.</summary>
	[Sharpen.JavaName("WS_IGNORE_TRAILING")] public static readonly RawTextComparator WsIgnoreTrailing = new RawTextComparator_4();

	internal sealed class RawTextComparator_5 : RawTextComparator {
		internal RawTextComparator_5() {
		}

		public override bool Equals(RawText a, int ai, RawText b, int bi) {
			ai++;
			bi++;
			int @as = a.lines.Get(ai);
			int bs = b.lines.Get(bi);
			int ae = a.lines.Get(ai + 1);
			int be = b.lines.Get(bi + 1);
			ae = RawCharUtil.TrimTrailingWhitespace(a.content, @as, ae);
			be = RawCharUtil.TrimTrailingWhitespace(b.content, bs, be);
			while (@as < ae && bs < be) {
				byte ac = a.content[@as++];
				byte bc = b.content[bs++];
				if (RawCharUtil.IsWhitespace(ac) && RawCharUtil.IsWhitespace(bc)) {
					@as = RawCharUtil.TrimLeadingWhitespace(a.content, @as, ae);
					bs = RawCharUtil.TrimLeadingWhitespace(b.content, bs, be);
				}
				else if (ac != bc) {
					return false;
				}
			}
			return @as == ae && bs == be;
		}

		protected internal override int HashRegion(byte[] raw, int ptr, int end) {
			int hash = 5381;
			end = RawCharUtil.TrimTrailingWhitespace(raw, ptr, end);
			while (ptr < end) {
				byte c = raw[ptr++];
				if (RawCharUtil.IsWhitespace(c)) {
					ptr = RawCharUtil.TrimLeadingWhitespace(raw, ptr, end);
					c = unchecked((byte)(' '));
				}
				hash = ((hash << 5) + hash) + (c & 0xff);
			}
			return hash;
		}
	}

	/// <summary>Ignores whitespace occurring between non-whitespace characters.</summary>
	[Sharpen.JavaName("WS_IGNORE_CHANGE")] public static readonly RawTextComparator WsIgnoreChange = new RawTextComparator_5();

	public override int Hash(RawText seq, int lno) {
		int begin = seq.lines.Get(lno + 1);
		int end = seq.lines.Get(lno + 2);
		return HashRegion(seq.content, begin, end);
	}

	public override Edit ReduceCommonStartEnd(RawText a, RawText b, Edit e) {
		// This is a faster exact match based form that tries to improve
		// performance for the common case of the header and trailer of
		// a text file not changing at all. After this fast path we use
		// the slower path based on the super class' using equals() to
		// allow for whitespace ignore modes to still work.
		if (e.beginA == e.endA || e.beginB == e.endB) {
			return e;
		}
		byte[] aRaw = a.content;
		byte[] bRaw = b.content;
		int aPtr = a.lines.Get(e.beginA + 1);
		int bPtr = a.lines.Get(e.beginB + 1);
		int aEnd = a.lines.Get(e.endA + 1);
		int bEnd = b.lines.Get(e.endB + 1);
		// This can never happen, but the JIT doesn't know that. If we
		// define this assertion before the tight while loops below it
		// should be able to skip the array bound checks on access.
		//
		if (aPtr < 0 || bPtr < 0 || aEnd > aRaw.Length || bEnd > bRaw.Length) {
			throw new System.IndexOutOfRangeException();
		}
		while (aPtr < aEnd && bPtr < bEnd && aRaw[aPtr] == bRaw[bPtr]) {
			aPtr++;
			bPtr++;
		}
		while (aPtr < aEnd && bPtr < bEnd && aRaw[aEnd - 1] == bRaw[bEnd - 1]) {
			aEnd--;
			bEnd--;
		}
		e.beginA = FindForwardLine(a.lines, e.beginA, aPtr);
		e.beginB = FindForwardLine(b.lines, e.beginB, bPtr);
		e.endA = FindReverseLine(a.lines, e.endA, aEnd);
		bool partialA = aEnd < a.lines.Get(e.endA + 1);
		if (partialA) {
			bEnd += a.lines.Get(e.endA + 1) - aEnd;
		}
		e.endB = FindReverseLine(b.lines, e.endB, bEnd);
		if (!partialA && bEnd < b.lines.Get(e.endB + 1)) {
			e.endA++;
		}
		return base.ReduceCommonStartEnd(a, b, e);
	}

	private static int FindForwardLine(IntList lines, int idx, int ptr) {
		int end = lines.Size() - 2;
		while (idx < end && lines.Get(idx + 2) < ptr) {
			idx++;
		}
		return idx;
	}

	private static int FindReverseLine(IntList lines, int idx, int ptr) {
		while (0 < idx && ptr <= lines.Get(idx)) {
			idx--;
		}
		return idx;
	}

	/// <summary>Compute a hash code for a region.</summary>
	/// <param name="raw">the raw file content.</param>
	/// <param name="ptr">first byte of the region to hash.</param>
	/// <param name="end">1 past the last byte of the region.</param>
	/// <returns>hash code for the region <c>[ptr, end)</c> of raw.</returns>
	protected internal abstract int HashRegion(byte[] raw, int ptr, int end);
}
