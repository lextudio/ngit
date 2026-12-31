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
using AnyObjectId = NGit.AnyObjectId;
using NB = NGit.Util.NB;
using ObjectReader = NGit.ObjectReader;
using References = NGit.Util.References;

/// <summary>A (possibly mutable) SHA-256 abstraction.</summary>
/// <remarks>
/// If this is an instance of
/// <see cref="MutableLongObjectId"/> the concept of equality
/// with this instance can alter at any time, if this instance is modified to
/// represent a different object name.
///
/// Ported to SHA-256 from <see cref="AnyObjectId"/>
/// </remarks>
public abstract class AnyLongObjectId : Comparable<AnyLongObjectId> {
	/// <summary>Compare two object identifier byte sequences for equality.</summary>
	/// <param name="firstObjectId">the first identifier to compare. Must not be null.</param>
	/// <param name="secondObjectId">the second identifier to compare. Must not be null.</param>
	/// <returns>true if the two identifiers are the same.</returns>
	public static bool IsEqual(AnyLongObjectId firstObjectId, AnyLongObjectId secondObjectId) {
		if (References.IsSameObject<AnyLongObjectId>(firstObjectId, secondObjectId)) {
			return true;
		}
		// We test word 2 first as odds are someone already used our
		// word 1 as a hash code, and applying that came up with these
		// two instances we are comparing for equality. Therefore the
		// first two words are very likely to be identical. We want to
		// break away from collisions as quickly as possible.
		//
		return firstObjectId.w2 == secondObjectId.w2 && firstObjectId.w3 == secondObjectId.w3 && firstObjectId.w4 == secondObjectId.w4 && firstObjectId.w1 == secondObjectId.w1;
	}

	internal long w1;

	internal long w2;

	internal long w3;

	internal long w4;

	/// <summary>
	/// Get the first 8 bits of the LongObjectId.
	///
	/// This is a faster version of <c>getByte(0)</c>.
	/// </summary>
	/// <value>
	/// a discriminator usable for a fan-out style map. Returned values
	///         are unsigned and thus are in the range [0,255] rather than the
	///         signed byte range of [-128, 127].
	/// </value>
	public int FirstByte => (int)(w1 >>> 56);

	/// <summary>Get the second 8 bits of the LongObjectId.</summary>
	/// <value>
	/// a discriminator usable for a fan-out style map. Returned values
	///         are unsigned and thus are in the range [0,255] rather than the
	///         signed byte range of [-128, 127].
	/// </value>
	public int SecondByte => (int)((w1 >>> 48) & 0xff);

	/// <summary>
	/// Get any byte from the LongObjectId.
	///
	/// Callers hard-coding <c>getByte(0)</c> should instead use the much faster
	/// special case variant <see cref="AnyLongObjectId.FirstByte"/>.
	/// </summary>
	/// <param name="index">
	/// index of the byte to obtain from the raw form of the
	///            LongObjectId. Must be in range [0,
	///            <see cref="Constants.LONG_OBJECT_ID_LENGTH"/>).
	/// </param>
	/// <returns>
	/// the value of the requested byte at <c>index</c>. Returned values
	///         are unsigned and thus are in the range [0,255] rather than the
	///         signed byte range of [-128, 127].
	/// </returns>
	/// <remarks>
	/// Throws <c>java.lang.ArrayIndexOutOfBoundsException</c> <c>index</c> is less than 0, equal to
	///             <see cref="Constants.LONG_OBJECT_ID_LENGTH"/>,
	///             or greater than
	///             <see cref="Constants.LONG_OBJECT_ID_LENGTH"/>.
	/// </remarks>
	public int GetByte(int index) {
		long w;
		switch (index >> 3) {
		case 0:
			w = w1;
			break;
		case 1:
			w = w2;
			break;
		case 2:
			w = w3;
			break;
		case 3:
			w = w4;
			break;
		default:
			throw new System.IndexOutOfRangeException(Throwables.TextOf(index));
		}
		return (int)((w >>> (8 * (15 - (index & 15)))) & 0xff);
	}

	/// <summary>Compare this LongObjectId to another and obtain a sort ordering.</summary>
	public int CompareTo(AnyLongObjectId other) {
		if (this == other) {
			return 0;
		}
		int cmp;
		cmp = NB.CompareUInt64(w1, other.w1);
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt64(w2, other.w2);
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt64(w3, other.w3);
		if (cmp != 0) {
			return cmp;
		}
		return NB.CompareUInt64(w4, other.w4);
	}

	/// <summary>Compare this LongObjectId to a network-byte-order LongObjectId.</summary>
	/// <param name="bs">array containing the other LongObjectId in network byte order.</param>
	/// <param name="p">
	/// position within <c>bs</c> to start the compare at. At least
	///            32 bytes, starting at this position are required.
	/// </param>
	/// <returns>
	/// a negative integer, zero, or a positive integer as this object is
	///         less than, equal to, or greater than the specified object.
	/// </returns>
	public int CompareTo(byte[] bs, int p) {
		int cmp;
		cmp = NB.CompareUInt64(w1, NB.DecodeInt64(bs, p));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt64(w2, NB.DecodeInt64(bs, p + 8));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt64(w3, NB.DecodeInt64(bs, p + 16));
		if (cmp != 0) {
			return cmp;
		}
		return NB.CompareUInt64(w4, NB.DecodeInt64(bs, p + 24));
	}

	/// <summary>Compare this LongObjectId to a network-byte-order LongObjectId.</summary>
	/// <param name="bs">array containing the other LongObjectId in network byte order.</param>
	/// <param name="p">
	/// position within <c>bs</c> to start the compare at. At least 4
	///            longs, starting at this position are required.
	/// </param>
	/// <returns>
	/// a negative integer, zero, or a positive integer as this object is
	///         less than, equal to, or greater than the specified object.
	/// </returns>
	public int CompareTo(long[] bs, int p) {
		int cmp;
		cmp = NB.CompareUInt64(w1, bs[p]);
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt64(w2, bs[p + 1]);
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt64(w3, bs[p + 2]);
		if (cmp != 0) {
			return cmp;
		}
		return NB.CompareUInt64(w4, bs[p + 3]);
	}

	/// <summary>Tests if this LongObjectId starts with the given abbreviation.</summary>
	/// <param name="abbr">the abbreviation.</param>
	/// <returns>
	/// true if this LongObjectId begins with the abbreviation; else
	///         false.
	/// </returns>
	public virtual bool StartsWith(AbbreviatedLongObjectId abbr) {
		return abbr.PrefixCompare(this) == 0;
	}

	public sealed override int GetHashCode() {
		return (int)(w1 >> 32);
	}

	/// <summary>Determine if this LongObjectId has exactly the same value as another.</summary>
	/// <param name="other">the other id to compare to. May be null.</param>
	/// <returns>true only if both LongObjectIds have identical bits.</returns>
	public bool Equals(AnyLongObjectId other) {
		return other != null ? IsEqual(this, other) : false;
	}

	public sealed override bool Equals(object o) {
		if (o is AnyLongObjectId) {
			return Equals((AnyLongObjectId)o);
		}
		return false;
	}

	/// <summary>Copy this LongObjectId to an output writer in raw binary.</summary>
	/// <param name="w">the buffer to copy to. Must be in big endian order.</param>
	public virtual void CopyRawTo(ByteBuffer w) {
		w.PutLong(w1);
		w.PutLong(w2);
		w.PutLong(w3);
		w.PutLong(w4);
	}

	/// <summary>Copy this LongObjectId to a byte array.</summary>
	/// <param name="b">the buffer to copy to.</param>
	/// <param name="o">the offset within b to write at.</param>
	public virtual void CopyRawTo(byte[] b, int o) {
		NB.EncodeInt64(b, o, w1);
		NB.EncodeInt64(b, o + 8, w2);
		NB.EncodeInt64(b, o + 16, w3);
		NB.EncodeInt64(b, o + 24, w4);
	}

	/// <summary>Copy this LongObjectId to an long array.</summary>
	/// <param name="b">the buffer to copy to.</param>
	/// <param name="o">the offset within b to write at.</param>
	public virtual void CopyRawTo(long[] b, int o) {
		b[o] = w1;
		b[o + 1] = w2;
		b[o + 2] = w3;
		b[o + 3] = w4;
	}

	/// <summary>Copy this LongObjectId to an output writer in raw binary.</summary>
	/// <param name="w">the stream to write to.</param>
	/// <exception cref="System.IO.IOException">the stream writing failed.</exception>
	public virtual void CopyRawTo(OutputStream w) {
		WriteRawLong(w, w1);
		WriteRawLong(w, w2);
		WriteRawLong(w, w3);
		WriteRawLong(w, w4);
	}

	private static void WriteRawLong(OutputStream w, long v) {
		w.Write((int)(v >>> 56));
		w.Write((int)(v >>> 48));
		w.Write((int)(v >>> 40));
		w.Write((int)(v >>> 32));
		w.Write((int)(v >>> 24));
		w.Write((int)(v >>> 16));
		w.Write((int)(v >>> 8));
		w.Write((int)v);
	}

	/// <summary>Copy this LongObjectId to an output writer in hex format.</summary>
	/// <param name="w">the stream to copy to.</param>
	/// <exception cref="System.IO.IOException">the stream writing failed.</exception>
	public virtual void CopyTo(OutputStream w) {
		w.Write(ToHexByteArray());
	}

	/// <summary>Copy this LongObjectId to a byte array in hex format.</summary>
	/// <param name="b">the buffer to copy to.</param>
	/// <param name="o">the offset within b to write at.</param>
	public virtual void CopyTo(byte[] b, int o) {
		FormatHexByte(b, o + 0, w1);
		FormatHexByte(b, o + 16, w2);
		FormatHexByte(b, o + 32, w3);
		FormatHexByte(b, o + 48, w4);
	}

	/// <summary>Copy this LongObjectId to a ByteBuffer in hex format.</summary>
	/// <param name="b">the buffer to copy to.</param>
	public virtual void CopyTo(ByteBuffer b) {
		b.Put(ToHexByteArray());
	}

	private byte[] ToHexByteArray() {
		byte[] dst = new byte[Constants.LONG_OBJECT_ID_STRING_LENGTH];
		FormatHexByte(dst, 0, w1);
		FormatHexByte(dst, 16, w2);
		FormatHexByte(dst, 32, w3);
		FormatHexByte(dst, 48, w4);
		return dst;
	}

	private static readonly byte[] hexbyte = new byte[] { unchecked((byte)('0')), unchecked((byte)('1')), unchecked((byte)('2')), unchecked((byte)('3')), unchecked((byte)('4')), unchecked((byte)('5')), unchecked((byte)('6')), unchecked((byte)('7')), unchecked((byte)('8')), unchecked((byte)('9')), unchecked((byte)('a')), unchecked((byte)('b')), unchecked((byte)('c')), unchecked((byte)('d')), unchecked((byte)('e')), unchecked((byte)('f')) };

	private static void FormatHexByte(byte[] dst, int p, long w) {
		int o = p + 15;
		while (o >= p && w != 0) {
			dst[o--] = hexbyte[(int)(w & 0xf)];
			w >>>= 4;
		}
		while (o >= p) {
			dst[o--] = unchecked((byte)('0'));
		}
	}

	/// <summary>Copy this LongObjectId to an output writer in hex format.</summary>
	/// <param name="w">the stream to copy to.</param>
	/// <exception cref="System.IO.IOException">the stream writing failed.</exception>
	public virtual void CopyTo(Writer w) {
		w.Write(ToHexCharArray());
	}

	/// <summary>Copy this LongObjectId to an output writer in hex format.</summary>
	/// <param name="tmp">
	/// temporary char array to buffer construct into before writing.
	///            Must be at least large enough to hold 2 digits for each byte
	///            of object id (64 characters or larger).
	/// </param>
	/// <param name="w">the stream to copy to.</param>
	/// <exception cref="System.IO.IOException">the stream writing failed.</exception>
	public virtual void CopyTo(char[] tmp, Writer w) {
		ToHexCharArray(tmp);
		w.Write(tmp, 0, Constants.LONG_OBJECT_ID_STRING_LENGTH);
	}

	/// <summary>Copy this LongObjectId to a StringBuilder in hex format.</summary>
	/// <param name="tmp">
	/// temporary char array to buffer construct into before writing.
	///            Must be at least large enough to hold 2 digits for each byte
	///            of object id (64 characters or larger).
	/// </param>
	/// <param name="w">the string to append onto.</param>
	public virtual void CopyTo(char[] tmp, StringBuilder w) {
		ToHexCharArray(tmp);
		w.Append(tmp, 0, Constants.LONG_OBJECT_ID_STRING_LENGTH);
	}

	internal virtual char[] ToHexCharArray() {
		char[] dst = new char[Constants.LONG_OBJECT_ID_STRING_LENGTH];
		ToHexCharArray(dst);
		return dst;
	}

	private void ToHexCharArray(char[] dst) {
		FormatHexChar(dst, 0, w1);
		FormatHexChar(dst, 16, w2);
		FormatHexChar(dst, 32, w3);
		FormatHexChar(dst, 48, w4);
	}

	private static readonly char[] hexchar = new char[] { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9', 'a', 'b', 'c', 'd', 'e', 'f' };

	internal static void FormatHexChar(char[] dst, int p, long w) {
		int o = p + 15;
		while (o >= p && w != 0) {
			dst[o--] = hexchar[(int)(w & 0xf)];
			w >>>= 4;
		}
		while (o >= p) {
			dst[o--] = '0';
		}
	}

	public override string ToString() {
		return "AnyLongObjectId[" + Name() + "]";
	}

	/// <summary>Get string form of the SHA-256</summary>
	/// <returns>string form of the SHA-256, in lower case hexadecimal.</returns>
	public string Name() {
		return Strings.New(ToHexCharArray());
	}

	/// <summary>Get string form of the SHA-256</summary>
	/// <returns>string form of the SHA-256, in lower case hexadecimal.</returns>
	public string GetName() {
		return Name();
	}

	/// <summary>Return an abbreviation (prefix) of this object SHA-256.</summary>
	/// <param name="len">length of the abbreviated string.</param>
	/// <returns>SHA-256 abbreviation.</returns>
	/// <remarks>
	/// This implementation does not guarantee uniqueness. Callers should instead
	/// use
	/// <see cref="ObjectReader.Abbreviate"/> to
	/// obtain a unique abbreviation within the scope of a particular object
	/// database.
	/// </remarks>
	public virtual AbbreviatedLongObjectId Abbreviate(int len) {
		long a = AbbreviatedLongObjectId.Mask(len, 1, w1);
		long b = AbbreviatedLongObjectId.Mask(len, 2, w2);
		long c = AbbreviatedLongObjectId.Mask(len, 3, w3);
		long d = AbbreviatedLongObjectId.Mask(len, 4, w4);
		return new AbbreviatedLongObjectId(len, a, b, c, d);
	}

	/// <summary>Obtain an immutable copy of this current object.</summary>
	/// <returns>an immutable copy, using the smallest memory footprint possible.</returns>
	/// <remarks>
	/// <para>
	/// Only returns <c>this</c> if this instance is an unsubclassed
	/// instance of <see cref="LongObjectId"/>; otherwise a
	/// new instance is returned holding the same value.
	/// </para><para>
	/// This method is useful to shed any additional memory that may be tied to
	/// the subclass, yet retain the unique identity of the object id for future
	/// lookups within maps and repositories.</para>
	/// </remarks>
	public LongObjectId Copy() {
		if (this.GetType() == typeof(LongObjectId)) {
			return (LongObjectId)this;
		}
		return new LongObjectId(this);
	}

	/// <summary>Obtain an immutable copy of this current object.</summary>
	/// <returns>
	/// an immutable copy. May be <c>this</c> if this is already an
	///         immutable instance.
	/// </returns>
	/// <remarks>
	/// See <see cref="AnyLongObjectId.Copy"/> if <c>this</c> is a possibly subclassed (but
	/// immutable) identity and the application needs a lightweight identity
	/// only reference.
	/// </remarks>
	public abstract LongObjectId ToObjectId();
}
