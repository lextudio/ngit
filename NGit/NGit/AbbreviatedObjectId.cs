/*
 * Copyright (C) 2008-2009, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using InvalidObjectIdException = NGit.Errors.InvalidObjectIdException;
using JGitText = NGit.Internal.JGitText;
using NB = NGit.Util.NB;
using RawParseUtils = NGit.Util.RawParseUtils;

/// <summary>A prefix abbreviation of an <see cref="ObjectId"/>.</summary>
/// <remarks>
/// <para>
/// Sometimes Git produces abbreviated SHA-1 strings, using sufficient leading
/// digits from the ObjectId name to still be unique within the repository the
/// string was generated from. These ids are likely to be unique for a useful
/// period of time, especially if they contain at least 6-10 hex digits.
/// </para><para>
/// This class converts the hex string into a binary form, to make it more
/// efficient for matching against an object.</para>
/// </remarks>
public sealed class AbbreviatedObjectId {
	/// <summary>Test a string of characters to verify it is a hex format.</summary>
	/// <param name="id">the string to test.</param>
	/// <returns>true if the string can converted into an AbbreviatedObjectId.</returns>
	/// <remarks>If true the string can be parsed with <see cref="AbbreviatedObjectId.FromString"/>.</remarks>
	public static bool IsId(string id) {
		if (id.Length < 2 || Constants.OBJECT_ID_STRING_LENGTH < id.Length) {
			return false;
		}
		try {
			for (int i = 0; i < id.Length; i++) {
				char c = id[i];
				if (c > 0x7f) {
					return false;
				}
				RawParseUtils.ParseHexInt4((byte)c);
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
	public static AbbreviatedObjectId FromString(byte[] buf, int offset, int end) {
		if (end - offset > Constants.OBJECT_ID_STRING_LENGTH) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidIdLength, Integer.ValueOf(end - offset), Integer.ValueOf(Constants.OBJECT_ID_STRING_LENGTH)));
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
	/// (see <see cref="AbbreviatedObjectId.IsComplete"/>).
	/// </remarks>
	public static AbbreviatedObjectId FromObjectId(AnyObjectId id) {
		return new AbbreviatedObjectId(Constants.OBJECT_ID_STRING_LENGTH, id.w1, id.w2, id.w3, id.w4, id.w5);
	}

	/// <summary>Convert an AbbreviatedObjectId from hex characters.</summary>
	/// <param name="str">the string to read from. Must be &lt;= 40 characters.</param>
	/// <returns>the converted object id.</returns>
	public static AbbreviatedObjectId FromString(string str) {
		if (str.Length > Constants.OBJECT_ID_STRING_LENGTH) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidId, str));
		}
		byte[] b = Constants.EncodeASCII(str);
		return FromHexString(b, 0, b.Length);
	}

	private static AbbreviatedObjectId FromHexString(byte[] bs, int ptr, int end) {
		try {
			int a = HexUInt32(bs, ptr, end);
			int b = HexUInt32(bs, ptr + 8, end);
			int c = HexUInt32(bs, ptr + 16, end);
			int d = HexUInt32(bs, ptr + 24, end);
			int e = HexUInt32(bs, ptr + 32, end);
			return new AbbreviatedObjectId(end - ptr, a, b, c, d, e);
		}
		catch (System.IndexOutOfRangeException e) {
			InvalidObjectIdException e1 = new InvalidObjectIdException(bs, ptr, end - ptr);
			e1.InitCause(e);
			throw e1;
		}
	}

	private static int HexUInt32(byte[] bs, int p, int end) {
		if (8 <= end - p) {
			return RawParseUtils.ParseHexInt32(bs, p);
		}
		int r = 0;
		int n = 0;
		while (n < 8 && p < end) {
			r <<= 4;
			r |= RawParseUtils.ParseHexInt4(bs[p++]);
			n++;
		}
		return r << ((8 - n) * 4);
	}

	internal static int Mask(int nibbles, int word, int v) {
		int b = (word - 1) * 8;
		if (b + 8 <= nibbles) {
			// We have all of the bits required for this word.
			//
			return v;
		}
		if (nibbles <= b) {
			// We have none of the bits required for this word.
			//
			return 0;
		}
		int s = 32 - (nibbles - b) * 4;
		return (v >>> s) << s;
	}

	/// <summary>Number of half-bytes used by this id.</summary>
	internal readonly int nibbles;

	internal readonly int w1;

	internal readonly int w2;

	internal readonly int w3;

	internal readonly int w4;

	internal readonly int w5;

	internal AbbreviatedObjectId(int n, int new_1, int new_2, int new_3, int new_4, int new_5) {
		nibbles = n;
		w1 = new_1;
		w2 = new_2;
		w3 = new_3;
		w4 = new_4;
		w5 = new_5;
	}

	/// <summary>Get number of hex digits appearing in this id.</summary>
	/// <returns>number of hex digits appearing in this id.</returns>
	public int Length() {
		return nibbles;
	}

	/// <summary>Whether this ObjectId is actually a complete id.</summary>
	/// <value>true if this ObjectId is actually a complete id.</value>
	public bool IsComplete => Length() == Constants.OBJECT_ID_STRING_LENGTH;

	/// <summary>A complete ObjectId; null if <see cref="AbbreviatedObjectId.IsComplete"/> is false</summary>
	/// <returns>a complete ObjectId; null if <see cref="AbbreviatedObjectId.IsComplete"/> is false</returns>
	public ObjectId ToObjectId() {
		return IsComplete ? new ObjectId(w1, w2, w3, w4, w5) : null;
	}

	/// <summary>Compares this abbreviation to a full object id.</summary>
	/// <param name="other">the other object id.</param>
	/// <returns>
	/// &lt;0 if this abbreviation names an object that is less than
	///         <c>other</c>; 0 if this abbreviation exactly matches the
	///         first <see cref="AbbreviatedObjectId.Length"/> digits of <c>other.name()</c>;
	///         &gt;0 if this abbreviation names an object that is after
	///         <c>other</c>.
	/// </returns>
	public int PrefixCompare(AnyObjectId other) {
		int cmp;
		cmp = NB.CompareUInt32(w1, Mask(1, other.w1));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt32(w2, Mask(2, other.w2));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt32(w3, Mask(3, other.w3));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt32(w4, Mask(4, other.w4));
		if (cmp != 0) {
			return cmp;
		}
		return NB.CompareUInt32(w5, Mask(5, other.w5));
	}

	/// <summary>Compare this abbreviation to a network-byte-order ObjectId.</summary>
	/// <param name="bs">array containing the other ObjectId in network byte order.</param>
	/// <param name="p">
	/// position within <c>bs</c> to start the compare at. At least
	///            20 bytes, starting at this position are required.
	/// </param>
	/// <returns>
	/// &lt;0 if this abbreviation names an object that is less than
	///         <c>other</c>; 0 if this abbreviation exactly matches the
	///         first <see cref="AbbreviatedObjectId.Length"/> digits of <c>other.name()</c>;
	///         &gt;0 if this abbreviation names an object that is after
	///         <c>other</c>.
	/// </returns>
	public int PrefixCompare(byte[] bs, int p) {
		int cmp;
		cmp = NB.CompareUInt32(w1, Mask(1, NB.DecodeInt32(bs, p)));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt32(w2, Mask(2, NB.DecodeInt32(bs, p + 4)));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt32(w3, Mask(3, NB.DecodeInt32(bs, p + 8)));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt32(w4, Mask(4, NB.DecodeInt32(bs, p + 12)));
		if (cmp != 0) {
			return cmp;
		}
		return NB.CompareUInt32(w5, Mask(5, NB.DecodeInt32(bs, p + 16)));
	}

	/// <summary>Compare this abbreviation to a network-byte-order ObjectId.</summary>
	/// <param name="bs">array containing the other ObjectId in network byte order.</param>
	/// <param name="p">
	/// position within <c>bs</c> to start the compare at. At least 5
	///            ints, starting at this position are required.
	/// </param>
	/// <returns>
	/// &lt;0 if this abbreviation names an object that is less than
	///         <c>other</c>; 0 if this abbreviation exactly matches the
	///         first <see cref="AbbreviatedObjectId.Length"/> digits of <c>other.name()</c>;
	///         &gt;0 if this abbreviation names an object that is after
	///         <c>other</c>.
	/// </returns>
	public int PrefixCompare(int[] bs, int p) {
		int cmp;
		cmp = NB.CompareUInt32(w1, Mask(1, bs[p]));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt32(w2, Mask(2, bs[p + 1]));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt32(w3, Mask(3, bs[p + 2]));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt32(w4, Mask(4, bs[p + 3]));
		if (cmp != 0) {
			return cmp;
		}
		return NB.CompareUInt32(w5, Mask(5, bs[p + 4]));
	}

	/// <summary>Get value for a fan-out style map, only valid of length &gt;= 2.</summary>
	/// <value>value for a fan-out style map, only valid of length &gt;= 2.</value>
	public int FirstByte => w1 >>> 24;

	private int Mask(int word, int v) {
		return Mask(nibbles, word, v);
	}

	public override int GetHashCode() {
		return w1;
	}

	public override bool Equals(object o) {
		if (o is AbbreviatedObjectId) {
			AbbreviatedObjectId b = (AbbreviatedObjectId)o;
			return nibbles == b.nibbles && w1 == b.w1 && w2 == b.w2 && w3 == b.w3 && w4 == b.w4 && w5 == b.w5;
		}
		return false;
	}

	/// <summary>Get string form of the abbreviation, in lower case hexadecimal.</summary>
	/// <returns>string form of the abbreviation, in lower case hexadecimal.</returns>
	public string Name() {
		char[] b = new char[Constants.OBJECT_ID_STRING_LENGTH];
		AnyObjectId.FormatHexChar(b, 0, w1);
		if (nibbles <= 8) {
			return Strings.New(b, 0, nibbles);
		}
		AnyObjectId.FormatHexChar(b, 8, w2);
		if (nibbles <= 16) {
			return Strings.New(b, 0, nibbles);
		}
		AnyObjectId.FormatHexChar(b, 16, w3);
		if (nibbles <= 24) {
			return Strings.New(b, 0, nibbles);
		}
		AnyObjectId.FormatHexChar(b, 24, w4);
		if (nibbles <= 32) {
			return Strings.New(b, 0, nibbles);
		}
		AnyObjectId.FormatHexChar(b, 32, w5);
		return Strings.New(b, 0, nibbles);
	}

	public override string ToString() {
		return "AbbreviatedObjectId[" + Name() + "]";
		//$NON-NLS-1$
	}
}
