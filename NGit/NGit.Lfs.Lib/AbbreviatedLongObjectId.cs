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
using AbbreviatedObjectId = NGit.AbbreviatedObjectId;
using AnyObjectId = NGit.AnyObjectId;
using InvalidLongObjectIdException = NGit.Lfs.Errors.InvalidLongObjectIdException;
using LfsText = NGit.Lfs.Internal.LfsText;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;
using RawParseUtils = NGit.Util.RawParseUtils;

/// <summary>A prefix abbreviation of an <see cref="LongObjectId"/>.</summary>
/// <remarks>
/// <para>
/// Enable abbreviating SHA-256 strings used by Git LFS, using sufficient leading
/// digits from the LongObjectId name to still be unique within the repository
/// the string was generated from. These ids are likely to be unique for a useful
/// period of time, especially if they contain at least 6-10 hex digits.
/// </para><para>
/// This class converts the hex string into a binary form, to make it more
/// efficient for matching against an object.
///
/// Ported to SHA-256 from <see cref="AbbreviatedObjectId"/></para>
/// </remarks>
public sealed class AbbreviatedLongObjectId {
	/// <summary>Test a string of characters to verify it is a hex format.</summary>
	/// <param name="id">the string to test.</param>
	/// <returns>true if the string can converted into an AbbreviatedObjectId.</returns>
	/// <remarks>If true the string can be parsed with <see cref="AbbreviatedLongObjectId.FromString"/>.</remarks>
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

	/// <summary>Convert an AbbreviatedObjectId from hex characters (US-ASCII).</summary>
	/// <param name="buf">the US-ASCII buffer to read from.</param>
	/// <param name="offset">position to read the first character from.</param>
	/// <param name="end">
	/// one past the last position to read (<c>end-offset</c> is
	///            the length of the string).
	/// </param>
	/// <returns>the converted object id.</returns>
	public static AbbreviatedLongObjectId FromString(byte[] buf, int offset, int end) {
		if (end - offset > Constants.LONG_OBJECT_ID_STRING_LENGTH) {
			throw new System.ArgumentException(MessageFormat.Format(LfsText.Get().invalidLongIdLength, Integer.ValueOf(end - offset), Integer.ValueOf(Constants.LONG_OBJECT_ID_STRING_LENGTH)));
		}
		return FromHexString(buf, offset, end);
	}

	/// <summary>
	/// Convert an AbbreviatedObjectId from an
	/// <see cref="AnyObjectId"/>.
	/// </summary>
	/// <param name="id">the <see cref="ObjectId"/> to convert from.</param>
	/// <returns>the converted object id.</returns>
	/// <remarks>
	/// This method copies over all bits of the Id, and is therefore complete
	/// (see <see cref="AbbreviatedLongObjectId.IsComplete"/>).
	/// </remarks>
	public static AbbreviatedLongObjectId FromLongObjectId(AnyLongObjectId id) {
		return new AbbreviatedLongObjectId(Constants.LONG_OBJECT_ID_STRING_LENGTH, id.w1, id.w2, id.w3, id.w4);
	}

	/// <summary>Convert an AbbreviatedLongObjectId from hex characters.</summary>
	/// <param name="str">the string to read from. Must be &lt;= 64 characters.</param>
	/// <returns>the converted object id.</returns>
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

	/// <summary>Number of half-bytes used by this id.</summary>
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

	/// <summary>Get length</summary>
	/// <returns>number of hex digits appearing in this id.</returns>
	public int Length() {
		return nibbles;
	}

	/// <summary>Check if this id is complete</summary>
	/// <value>true if this ObjectId is actually a complete id.</value>
	public bool IsComplete => Length() == Constants.LONG_OBJECT_ID_STRING_LENGTH;

	/// <summary>Convert to LongObjectId</summary>
	/// <returns>a complete ObjectId; null if <see cref="AbbreviatedLongObjectId.IsComplete"/> is false.</returns>
	public LongObjectId ToLongObjectId() {
		return IsComplete ? new LongObjectId(w1, w2, w3, w4) : null;
	}

	/// <summary>Compares this abbreviation to a full object id.</summary>
	/// <param name="other">the other object id.</param>
	/// <returns>
	/// &lt;0 if this abbreviation names an object that is less than
	///         <c>other</c>; 0 if this abbreviation exactly matches the
	///         first <see cref="AbbreviatedLongObjectId.Length"/> digits of <c>other.name()</c>;
	///         &gt;0 if this abbreviation names an object that is after
	///         <c>other</c>.
	/// </returns>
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

	/// <summary>Compare this abbreviation to a network-byte-order LongObjectId.</summary>
	/// <param name="bs">array containing the other LongObjectId in network byte order.</param>
	/// <param name="p">
	/// position within <c>bs</c> to start the compare at. At least
	///            32 bytes, starting at this position are required.
	/// </param>
	/// <returns>
	/// &lt;0 if this abbreviation names an object that is less than
	///         <c>other</c>; 0 if this abbreviation exactly matches the
	///         first <see cref="AbbreviatedLongObjectId.Length"/> digits of <c>other.name()</c>;
	///         &gt;0 if this abbreviation names an object that is after
	///         <c>other</c>.
	/// </returns>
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

	/// <summary>Compare this abbreviation to a network-byte-order LongObjectId.</summary>
	/// <param name="bs">array containing the other LongObjectId in network byte order.</param>
	/// <param name="p">
	/// position within <c>bs</c> to start the compare at. At least 4
	///            longs, starting at this position are required.
	/// </param>
	/// <returns>
	/// &lt;0 if this abbreviation names an object that is less than
	///         <c>other</c>; 0 if this abbreviation exactly matches the
	///         first <see cref="AbbreviatedLongObjectId.Length"/> digits of <c>other.name()</c>;
	///         &gt;0 if this abbreviation names an object that is after
	///         <c>other</c>.
	/// </returns>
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

	/// <summary>Get the first byte of this id</summary>
	/// <value>value for a fan-out style map, only valid of length &gt;= 2.</value>
	public int FirstByte => (int)(w1 >>> 56);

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

	/// <summary>name.</summary>
	/// <returns>string form of the abbreviation, in lower case hexadecimal.</returns>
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
