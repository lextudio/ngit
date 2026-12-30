/*
 * Copyright (C) 2015, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs.Lib;

using Sharpen;
using InvalidLongObjectIdException = NGit.Lfs.Errors.InvalidLongObjectIdException;
using LfsText = NGit.Lfs.Internal.LfsText;
using NB = NGit.Util.NB;
using RawParseUtils = NGit.Util.RawParseUtils;

/*
 * A prefix abbreviation of an {@link org.eclipse.jgit.lfs.lib.LongObjectId}.
 * <p>
 * Enable abbreviating SHA-256 strings used by Git LFS, using sufficient leading
 * digits from the LongObjectId name to still be unique within the repository
 * the string was generated from. These ids are likely to be unique for a useful
 * period of time, especially if they contain at least 6-10 hex digits.
 * <p>
 * This class converts the hex string into a binary form, to make it more
 * efficient for matching against an object.
 *
 * Ported to SHA-256 from {@link org.eclipse.jgit.lib.AbbreviatedObjectId}
 *
 * @since 4.3
 */
public sealed class AbbreviatedLongObjectId {
	/*
	 * Test a string of characters to verify it is a hex format.
	 * <p>
	 * If true the string can be parsed with {@link #fromString(String)}.
	 *
	 * @param id
	 *            the string to test.
	 * @return true if the string can converted into an AbbreviatedObjectId.
	 */
	public static bool IsId(string id) {
		if (id.Length < 2 || Constants.LONG_OBJECT_ID_STRING_LENGTH < id.Length) {
			return false;
		}
		try {
			for (int i = 0; i < id.Length; i++) {
				RawParseUtils.ParseHexInt4((byte)id[i]);
			}
			return true;
		}
		catch (System.IndexOutOfRangeException e) {
			return false;
		}
	}

	/*
	 * Convert an AbbreviatedObjectId from hex characters (US-ASCII).
	 *
	 * @param buf
	 *            the US-ASCII buffer to read from.
	 * @param offset
	 *            position to read the first character from.
	 * @param end
	 *            one past the last position to read (<code>end-offset</code> is
	 *            the length of the string).
	 * @return the converted object id.
	 */
	public static AbbreviatedLongObjectId FromString(byte[] buf, int offset, int end) {
		if (end - offset > Constants.LONG_OBJECT_ID_STRING_LENGTH) {
			throw new System.ArgumentException(MessageFormat.Format(LfsText.Get().invalidLongIdLength, Integer.ValueOf(end - offset), Integer.ValueOf(Constants.LONG_OBJECT_ID_STRING_LENGTH)));
		}
		return FromHexString(buf, offset, end);
	}

	/*
	 * Convert an AbbreviatedObjectId from an
	 * {@link org.eclipse.jgit.lib.AnyObjectId}.
	 * <p>
	 * This method copies over all bits of the Id, and is therefore complete
	 * (see {@link #isComplete()}).
	 *
	 * @param id
	 *            the {@link org.eclipse.jgit.lib.ObjectId} to convert from.
	 * @return the converted object id.
	 */
	public static AbbreviatedLongObjectId FromLongObjectId(AnyLongObjectId id) {
		return new AbbreviatedLongObjectId(Constants.LONG_OBJECT_ID_STRING_LENGTH, id.w1, id.w2, id.w3, id.w4);
	}

	/*
	 * Convert an AbbreviatedLongObjectId from hex characters.
	 *
	 * @param str
	 *            the string to read from. Must be &lt;= 64 characters.
	 * @return the converted object id.
	 */
	public static AbbreviatedLongObjectId FromString(string str) {
		if (str.Length > Constants.LONG_OBJECT_ID_STRING_LENGTH) {
			throw new System.ArgumentException(MessageFormat.Format(LfsText.Get().invalidLongId, str));
		}
		byte[] b = global::NGit.Constants.EncodeASCII(str);
		return FromHexString(b, 0, b.Length);
	}

	private static AbbreviatedLongObjectId FromHexString(byte[] bs, int ptr, int end) {
		try {
			long a = HexUInt64(bs, ptr, end);
			long b = HexUInt64(bs, ptr + 16, end);
			long c = HexUInt64(bs, ptr + 32, end);
			long d = HexUInt64(bs, ptr + 48, end);
			return new AbbreviatedLongObjectId(end - ptr, a, b, c, d);
		}
		catch (System.IndexOutOfRangeException e) {
			InvalidLongObjectIdException e1 = new InvalidLongObjectIdException(bs, ptr, end - ptr);
			e1.InitCause(e);
			throw e1;
		}
	}

	private static long HexUInt64(byte[] bs, int p, int end) {
		if (16 <= end - p) {
			return RawParseUtils.ParseHexInt64(bs, p);
		}
		long r = 0;
		int n = 0;
		while (n < 16 && p < end) {
			r <<= 4;
			r |= RawParseUtils.ParseHexInt4(bs[p++]);
			n++;
		}
		return r << ((16 - n) * 4);
	}

	internal static long Mask(int nibbles, long word, long v) {
		long b = (word - 1) * 16;
		if (b + 16 <= nibbles) {
			// We have all of the bits required for this word.
			//
			return v;
		}
		if (nibbles <= b) {
			// We have none of the bits required for this word.
			//
			return 0;
		}
		long s = 64 - (nibbles - b) * 4;
		return (v >>> (int)(s)) << (int)(s);
	}

	/* Number of half-bytes used by this id. */
	internal readonly int nibbles;

	internal readonly long w1;

	internal readonly long w2;

	internal readonly long w3;

	internal readonly long w4;

	internal AbbreviatedLongObjectId(int n, long new_1, long new_2, long new_3, long new_4) {
		nibbles = n;
		w1 = new_1;
		w2 = new_2;
		w3 = new_3;
		w4 = new_4;
	}

	/*
	 * Get length
	 *
	 * @return number of hex digits appearing in this id.
	 */
	public int Length() {
		return nibbles;
	}

	/*
	 * Check if this id is complete
	 *
	 * @return true if this ObjectId is actually a complete id.
	 */
	public bool IsComplete() {
		return Length() == Constants.LONG_OBJECT_ID_STRING_LENGTH;
	}

	/*
	 * Convert to LongObjectId
	 *
	 * @return a complete ObjectId; null if {@link #isComplete()} is false.
	 */
	public LongObjectId ToLongObjectId() {
		return IsComplete() ? new LongObjectId(w1, w2, w3, w4) : null;
	}

	/*
	 * Compares this abbreviation to a full object id.
	 *
	 * @param other
	 *            the other object id.
	 * @return &lt;0 if this abbreviation names an object that is less than
	 *         <code>other</code>; 0 if this abbreviation exactly matches the
	 *         first {@link #length()} digits of <code>other.name()</code>;
	 *         &gt;0 if this abbreviation names an object that is after
	 *         <code>other</code>.
	 */
	public int PrefixCompare(AnyLongObjectId other) {
		int cmp;
		cmp = NB.CompareUInt64(w1, Mask(1, other.w1));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt64(w2, Mask(2, other.w2));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt64(w3, Mask(3, other.w3));
		if (cmp != 0) {
			return cmp;
		}
		return NB.CompareUInt64(w4, Mask(4, other.w4));
	}

	/*
	 * Compare this abbreviation to a network-byte-order LongObjectId.
	 *
	 * @param bs
	 *            array containing the other LongObjectId in network byte order.
	 * @param p
	 *            position within {@code bs} to start the compare at. At least
	 *            32 bytes, starting at this position are required.
	 * @return &lt;0 if this abbreviation names an object that is less than
	 *         <code>other</code>; 0 if this abbreviation exactly matches the
	 *         first {@link #length()} digits of <code>other.name()</code>;
	 *         &gt;0 if this abbreviation names an object that is after
	 *         <code>other</code>.
	 */
	public int PrefixCompare(byte[] bs, int p) {
		int cmp;
		cmp = NB.CompareUInt64(w1, Mask(1, NB.DecodeInt64(bs, p)));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt64(w2, Mask(2, NB.DecodeInt64(bs, p + 8)));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt64(w3, Mask(3, NB.DecodeInt64(bs, p + 16)));
		if (cmp != 0) {
			return cmp;
		}
		return NB.CompareUInt64(w4, Mask(4, NB.DecodeInt64(bs, p + 24)));
	}

	/*
	 * Compare this abbreviation to a network-byte-order LongObjectId.
	 *
	 * @param bs
	 *            array containing the other LongObjectId in network byte order.
	 * @param p
	 *            position within {@code bs} to start the compare at. At least 4
	 *            longs, starting at this position are required.
	 * @return &lt;0 if this abbreviation names an object that is less than
	 *         <code>other</code>; 0 if this abbreviation exactly matches the
	 *         first {@link #length()} digits of <code>other.name()</code>;
	 *         &gt;0 if this abbreviation names an object that is after
	 *         <code>other</code>.
	 */
	public int PrefixCompare(long[] bs, int p) {
		int cmp;
		cmp = NB.CompareUInt64(w1, Mask(1, bs[p]));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt64(w2, Mask(2, bs[p + 1]));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt64(w3, Mask(3, bs[p + 2]));
		if (cmp != 0) {
			return cmp;
		}
		return NB.CompareUInt64(w4, Mask(4, bs[p + 3]));
	}

	/*
	 * Get the first byte of this id
	 *
	 * @return value for a fan-out style map, only valid of length &gt;= 2.
	 */
	public int GetFirstByte() {
		return (int)(w1 >>> 56);
	}

	private long Mask(long word, long v) {
		return Mask(nibbles, word, v);
	}

	public override int GetHashCode() {
		return (int)(w1 >> 32);
	}

	public override bool Equals(object o) {
		if (o is AbbreviatedLongObjectId) {
			AbbreviatedLongObjectId b = (AbbreviatedLongObjectId)o;
			return nibbles == b.nibbles && w1 == b.w1 && w2 == b.w2 && w3 == b.w3 && w4 == b.w4;
		}
		return false;
	}

	/*
	 * <p>name.</p>
	 *
	 * @return string form of the abbreviation, in lower case hexadecimal.
	 */
	public string Name() {
		char[] b = new char[Constants.LONG_OBJECT_ID_STRING_LENGTH];
		AnyLongObjectId.FormatHexChar(b, 0, w1);
		if (nibbles <= 16) {
			return Strings.New(b, 0, nibbles);
		}
		AnyLongObjectId.FormatHexChar(b, 16, w2);
		if (nibbles <= 32) {
			return Strings.New(b, 0, nibbles);
		}
		AnyLongObjectId.FormatHexChar(b, 32, w3);
		if (nibbles <= 48) {
			return Strings.New(b, 0, nibbles);
		}
		AnyLongObjectId.FormatHexChar(b, 48, w4);
		return Strings.New(b, 0, nibbles);
	}

	public override string ToString() {
		return "AbbreviatedLongObjectId[" + Name() + "]";
		//$NON-NLS-1$
	}
}
