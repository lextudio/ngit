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
using NB = NGit.Util.NB;
using References = NGit.Util.References;

/*
 * A (possibly mutable) SHA-256 abstraction.
 * <p>
 * If this is an instance of
 * {@link org.eclipse.jgit.lfs.lib.MutableLongObjectId} the concept of equality
 * with this instance can alter at any time, if this instance is modified to
 * represent a different object name.
 *
 * Ported to SHA-256 from {@link org.eclipse.jgit.lib.AnyObjectId}
 *
 * @since 4.3
 */
public abstract class AnyLongObjectId : Comparable<AnyLongObjectId> {
	/*
	 * Compare two object identifier byte sequences for equality.
	 *
	 * @param firstObjectId
	 *            the first identifier to compare. Must not be null.
	 * @param secondObjectId
	 *            the second identifier to compare. Must not be null.
	 * @return true if the two identifiers are the same.
	 * @since 5.4
	 */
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

	/*
	 * Get the first 8 bits of the LongObjectId.
	 *
	 * This is a faster version of {@code getByte(0)}.
	 *
	 * @return a discriminator usable for a fan-out style map. Returned values
	 *         are unsigned and thus are in the range [0,255] rather than the
	 *         signed byte range of [-128, 127].
	 */
	public int GetFirstByte() {
		return (int)(w1 >>> 56);
	}

	/*
	 * Get the second 8 bits of the LongObjectId.
	 *
	 * @return a discriminator usable for a fan-out style map. Returned values
	 *         are unsigned and thus are in the range [0,255] rather than the
	 *         signed byte range of [-128, 127].
	 */
	public int GetSecondByte() {
		return (int)((w1 >>> 48) & 0xff);
	}

	/*
	 * Get any byte from the LongObjectId.
	 *
	 * Callers hard-coding {@code getByte(0)} should instead use the much faster
	 * special case variant {@link #getFirstByte()}.
	 *
	 * @param index
	 *            index of the byte to obtain from the raw form of the
	 *            LongObjectId. Must be in range [0,
	 *            {@link org.eclipse.jgit.lfs.lib.Constants#LONG_OBJECT_ID_LENGTH}).
	 * @return the value of the requested byte at {@code index}. Returned values
	 *         are unsigned and thus are in the range [0,255] rather than the
	 *         signed byte range of [-128, 127].
	 * @throws java.lang.ArrayIndexOutOfBoundsException
	 *             {@code index} is less than 0, equal to
	 *             {@link org.eclipse.jgit.lfs.lib.Constants#LONG_OBJECT_ID_LENGTH},
	 *             or greater than
	 *             {@link org.eclipse.jgit.lfs.lib.Constants#LONG_OBJECT_ID_LENGTH}.
	 */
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

	/*
	 * {@inheritDoc}
	 *
	 * Compare this LongObjectId to another and obtain a sort ordering.
	 */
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

	/*
	 * Compare this LongObjectId to a network-byte-order LongObjectId.
	 *
	 * @param bs
	 *            array containing the other LongObjectId in network byte order.
	 * @param p
	 *            position within {@code bs} to start the compare at. At least
	 *            32 bytes, starting at this position are required.
	 * @return a negative integer, zero, or a positive integer as this object is
	 *         less than, equal to, or greater than the specified object.
	 */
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

	/*
	 * Compare this LongObjectId to a network-byte-order LongObjectId.
	 *
	 * @param bs
	 *            array containing the other LongObjectId in network byte order.
	 * @param p
	 *            position within {@code bs} to start the compare at. At least 4
	 *            longs, starting at this position are required.
	 * @return a negative integer, zero, or a positive integer as this object is
	 *         less than, equal to, or greater than the specified object.
	 */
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

	/*
	 * Tests if this LongObjectId starts with the given abbreviation.
	 *
	 * @param abbr
	 *            the abbreviation.
	 * @return true if this LongObjectId begins with the abbreviation; else
	 *         false.
	 */
	public virtual bool StartsWith(AbbreviatedLongObjectId abbr) {
		return abbr.PrefixCompare(this) == 0;
	}

	public sealed override int GetHashCode() {
		return (int)(w1 >> 32);
	}

	/*
	 * Determine if this LongObjectId has exactly the same value as another.
	 *
	 * @param other
	 *            the other id to compare to. May be null.
	 * @return true only if both LongObjectIds have identical bits.
	 */
	public bool Equals(AnyLongObjectId other) {
		return other != null ? IsEqual(this, other) : false;
	}

	public sealed override bool Equals(object o) {
		if (o is AnyLongObjectId) {
			return Equals((AnyLongObjectId)o);
		}
		return false;
	}

	/*
	 * Copy this LongObjectId to an output writer in raw binary.
	 *
	 * @param w
	 *            the buffer to copy to. Must be in big endian order.
	 */
	public virtual void CopyRawTo(ByteBuffer w) {
		w.PutLong(w1);
		w.PutLong(w2);
		w.PutLong(w3);
		w.PutLong(w4);
	}

	/*
	 * Copy this LongObjectId to a byte array.
	 *
	 * @param b
	 *            the buffer to copy to.
	 * @param o
	 *            the offset within b to write at.
	 */
	public virtual void CopyRawTo(byte[] b, int o) {
		NB.EncodeInt64(b, o, w1);
		NB.EncodeInt64(b, o + 8, w2);
		NB.EncodeInt64(b, o + 16, w3);
		NB.EncodeInt64(b, o + 24, w4);
	}

	/*
	 * Copy this LongObjectId to an long array.
	 *
	 * @param b
	 *            the buffer to copy to.
	 * @param o
	 *            the offset within b to write at.
	 */
	public virtual void CopyRawTo(long[] b, int o) {
		b[o] = w1;
		b[o + 1] = w2;
		b[o + 2] = w3;
		b[o + 3] = w4;
	}

	/*
	 * Copy this LongObjectId to an output writer in raw binary.
	 *
	 * @param w
	 *            the stream to write to.
	 * @throws java.io.IOException
	 *             the stream writing failed.
	 */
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

	/*
	 * Copy this LongObjectId to an output writer in hex format.
	 *
	 * @param w
	 *            the stream to copy to.
	 * @throws java.io.IOException
	 *             the stream writing failed.
	 */
	public virtual void CopyTo(OutputStream w) {
		w.Write(ToHexByteArray());
	}

	/*
	 * Copy this LongObjectId to a byte array in hex format.
	 *
	 * @param b
	 *            the buffer to copy to.
	 * @param o
	 *            the offset within b to write at.
	 */
	public virtual void CopyTo(byte[] b, int o) {
		FormatHexByte(b, o + 0, w1);
		FormatHexByte(b, o + 16, w2);
		FormatHexByte(b, o + 32, w3);
		FormatHexByte(b, o + 48, w4);
	}

	/*
	 * Copy this LongObjectId to a ByteBuffer in hex format.
	 *
	 * @param b
	 *            the buffer to copy to.
	 */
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

	/*
	 * Copy this LongObjectId to an output writer in hex format.
	 *
	 * @param w
	 *            the stream to copy to.
	 * @throws java.io.IOException
	 *             the stream writing failed.
	 */
	public virtual void CopyTo(Writer w) {
		w.Write(ToHexCharArray());
	}

	/*
	 * Copy this LongObjectId to an output writer in hex format.
	 *
	 * @param tmp
	 *            temporary char array to buffer construct into before writing.
	 *            Must be at least large enough to hold 2 digits for each byte
	 *            of object id (64 characters or larger).
	 * @param w
	 *            the stream to copy to.
	 * @throws java.io.IOException
	 *             the stream writing failed.
	 */
	public virtual void CopyTo(char[] tmp, Writer w) {
		ToHexCharArray(tmp);
		w.Write(tmp, 0, Constants.LONG_OBJECT_ID_STRING_LENGTH);
	}

	/*
	 * Copy this LongObjectId to a StringBuilder in hex format.
	 *
	 * @param tmp
	 *            temporary char array to buffer construct into before writing.
	 *            Must be at least large enough to hold 2 digits for each byte
	 *            of object id (64 characters or larger).
	 * @param w
	 *            the string to append onto.
	 */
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

	/*
	 * Get string form of the SHA-256
	 *
	 * @return string form of the SHA-256, in lower case hexadecimal.
	 */
	public string Name() {
		return Strings.New(ToHexCharArray());
	}

	/*
	 * Get string form of the SHA-256
	 *
	 * @return string form of the SHA-256, in lower case hexadecimal.
	 */
	public string GetName() {
		return Name();
	}

	/*
	 * Return an abbreviation (prefix) of this object SHA-256.
	 * <p>
	 * This implementation does not guarantee uniqueness. Callers should instead
	 * use
	 * {@link org.eclipse.jgit.lib.ObjectReader#abbreviate(AnyObjectId, int)} to
	 * obtain a unique abbreviation within the scope of a particular object
	 * database.
	 *
	 * @param len
	 *            length of the abbreviated string.
	 * @return SHA-256 abbreviation.
	 */
	public virtual AbbreviatedLongObjectId Abbreviate(int len) {
		long a = AbbreviatedLongObjectId.Mask(len, 1, w1);
		long b = AbbreviatedLongObjectId.Mask(len, 2, w2);
		long c = AbbreviatedLongObjectId.Mask(len, 3, w3);
		long d = AbbreviatedLongObjectId.Mask(len, 4, w4);
		return new AbbreviatedLongObjectId(len, a, b, c, d);
	}

	/*
	 * Obtain an immutable copy of this current object.
	 * <p>
	 * Only returns <code>this</code> if this instance is an unsubclassed
	 * instance of {@link org.eclipse.jgit.lfs.lib.LongObjectId}; otherwise a
	 * new instance is returned holding the same value.
	 * <p>
	 * This method is useful to shed any additional memory that may be tied to
	 * the subclass, yet retain the unique identity of the object id for future
	 * lookups within maps and repositories.
	 *
	 * @return an immutable copy, using the smallest memory footprint possible.
	 */
	public LongObjectId Copy() {
		if (this.GetType() == typeof(LongObjectId)) {
			return (LongObjectId)this;
		}
		return new LongObjectId(this);
	}

	/*
	 * Obtain an immutable copy of this current object.
	 * <p>
	 * See {@link #copy()} if <code>this</code> is a possibly subclassed (but
	 * immutable) identity and the application needs a lightweight identity
	 * <i>only</i> reference.
	 *
	 * @return an immutable copy. May be <code>this</code> if this is already an
	 *         immutable instance.
	 */
	public abstract LongObjectId ToObjectId();
}
