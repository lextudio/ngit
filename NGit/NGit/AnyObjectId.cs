/*
 * Copyright (C) 2006-2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using NB = NGit.Util.NB;
using References = NGit.Util.References;

/*
 * A (possibly mutable) SHA-1 abstraction.
 * <p>
 * If this is an instance of {@link org.eclipse.jgit.lib.MutableObjectId} the
 * concept of equality with this instance can alter at any time, if this
 * instance is modified to represent a different object name.
 */
public abstract class AnyObjectId : Comparable<AnyObjectId> {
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
	public static bool IsEqual(AnyObjectId firstObjectId, AnyObjectId secondObjectId) {
		if (References.IsSameObject<AnyObjectId>(firstObjectId, secondObjectId)) {
			return true;
		}
		// We test word 3 first since the git file-based ODB
		// uses the first byte of w1, and we use w2 as the
		// hash code, one of those probably came up with these
		// two instances which we are comparing for equality.
		// Therefore the first two words are very likely to be
		// identical. We want to break away from collisions as
		// quickly as possible.
		return firstObjectId.w3 == secondObjectId.w3 && firstObjectId.w4 == secondObjectId.w4 && firstObjectId.w5 == secondObjectId.w5 && firstObjectId.w1 == secondObjectId.w1 && firstObjectId.w2 == secondObjectId.w2;
	}

	internal int w1;

	internal int w2;

	internal int w3;

	internal int w4;

	internal int w5;

	/*
	 * Get the first 8 bits of the ObjectId.
	 *
	 * This is a faster version of {@code getByte(0)}.
	 *
	 * @return a discriminator usable for a fan-out style map. Returned values
	 *         are unsigned and thus are in the range [0,255] rather than the
	 *         signed byte range of [-128, 127].
	 */
	public int GetFirstByte() {
		return w1 >>> 24;
	}

	/*
	 * Get any byte from the ObjectId.
	 *
	 * Callers hard-coding {@code getByte(0)} should instead use the much faster
	 * special case variant {@link #getFirstByte()}.
	 *
	 * @param index
	 *            index of the byte to obtain from the raw form of the ObjectId.
	 *            Must be in range [0,
	 *            {@link org.eclipse.jgit.lib.Constants#OBJECT_ID_LENGTH}).
	 * @return the value of the requested byte at {@code index}. Returned values
	 *         are unsigned and thus are in the range [0,255] rather than the
	 *         signed byte range of [-128, 127].
	 * @throws java.lang.ArrayIndexOutOfBoundsException
	 *             {@code index} is less than 0, equal to
	 *             {@link org.eclipse.jgit.lib.Constants#OBJECT_ID_LENGTH}, or
	 *             greater than
	 *             {@link org.eclipse.jgit.lib.Constants#OBJECT_ID_LENGTH}.
	 */
	public int GetByte(int index) {
		int w;
		switch (index >> 2) {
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
		case 4:
			w = w5;
			break;
		default:
			throw new System.IndexOutOfRangeException(Throwables.TextOf(index));
		}
		return (w >>> (8 * (3 - (index & 3)))) & 0xff;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Compare this ObjectId to another and obtain a sort ordering.
	 */
	public int CompareTo(AnyObjectId other) {
		if (this == other) {
			return 0;
		}
		int cmp;
		cmp = NB.CompareUInt32(w1, other.w1);
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt32(w2, other.w2);
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt32(w3, other.w3);
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt32(w4, other.w4);
		if (cmp != 0) {
			return cmp;
		}
		return NB.CompareUInt32(w5, other.w5);
	}

	/*
	 * Compare this ObjectId to a network-byte-order ObjectId.
	 *
	 * @param bs
	 *            array containing the other ObjectId in network byte order.
	 * @param p
	 *            position within {@code bs} to start the compare at. At least
	 *            20 bytes, starting at this position are required.
	 * @return a negative integer, zero, or a positive integer as this object is
	 *         less than, equal to, or greater than the specified object.
	 */
	public int CompareTo(byte[] bs, int p) {
		int cmp;
		cmp = NB.CompareUInt32(w1, NB.DecodeInt32(bs, p));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt32(w2, NB.DecodeInt32(bs, p + 4));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt32(w3, NB.DecodeInt32(bs, p + 8));
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt32(w4, NB.DecodeInt32(bs, p + 12));
		if (cmp != 0) {
			return cmp;
		}
		return NB.CompareUInt32(w5, NB.DecodeInt32(bs, p + 16));
	}

	/*
	 * Compare this ObjectId to a network-byte-order ObjectId.
	 *
	 * @param bs
	 *            array containing the other ObjectId in network byte order.
	 * @param p
	 *            position within {@code bs} to start the compare at. At least 5
	 *            integers, starting at this position are required.
	 * @return a negative integer, zero, or a positive integer as this object is
	 *         less than, equal to, or greater than the specified object.
	 */
	public int CompareTo(int[] bs, int p) {
		int cmp;
		cmp = NB.CompareUInt32(w1, bs[p]);
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt32(w2, bs[p + 1]);
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt32(w3, bs[p + 2]);
		if (cmp != 0) {
			return cmp;
		}
		cmp = NB.CompareUInt32(w4, bs[p + 3]);
		if (cmp != 0) {
			return cmp;
		}
		return NB.CompareUInt32(w5, bs[p + 4]);
	}

	/*
	 * Tests if this ObjectId starts with the given abbreviation.
	 *
	 * @param abbr
	 *            the abbreviation.
	 * @return true if this ObjectId begins with the abbreviation; else false.
	 */
	public virtual bool StartsWith(AbbreviatedObjectId abbr) {
		return abbr.PrefixCompare(this) == 0;
	}

	public sealed override int GetHashCode() {
		return w2;
	}

	/*
	 * Determine if this ObjectId has exactly the same value as another.
	 *
	 * @param other
	 *            the other id to compare to. May be null.
	 * @return true only if both ObjectIds have identical bits.
	 */
	public bool Equals(AnyObjectId other) {
		return other != null ? IsEqual(this, other) : false;
	}

	public sealed override bool Equals(object o) {
		if (o is AnyObjectId) {
			return Equals((AnyObjectId)o);
		}
		return false;
	}

	/*
	 * Copy this ObjectId to an output writer in raw binary.
	 *
	 * @param w
	 *            the buffer to copy to. Must be in big endian order.
	 */
	public virtual void CopyRawTo(ByteBuffer w) {
		w.PutInt(w1);
		w.PutInt(w2);
		w.PutInt(w3);
		w.PutInt(w4);
		w.PutInt(w5);
	}

	/*
	 * Copy this ObjectId to a byte array.
	 *
	 * @param b
	 *            the buffer to copy to.
	 * @param o
	 *            the offset within b to write at.
	 */
	public virtual void CopyRawTo(byte[] b, int o) {
		NB.EncodeInt32(b, o, w1);
		NB.EncodeInt32(b, o + 4, w2);
		NB.EncodeInt32(b, o + 8, w3);
		NB.EncodeInt32(b, o + 12, w4);
		NB.EncodeInt32(b, o + 16, w5);
	}

	/*
	 * Copy this ObjectId to an int array.
	 *
	 * @param b
	 *            the buffer to copy to.
	 * @param o
	 *            the offset within b to write at.
	 */
	public virtual void CopyRawTo(int[] b, int o) {
		b[o] = w1;
		b[o + 1] = w2;
		b[o + 2] = w3;
		b[o + 3] = w4;
		b[o + 4] = w5;
	}

	/*
	 * Copy this ObjectId to an output writer in raw binary.
	 *
	 * @param w
	 *            the stream to write to.
	 * @throws java.io.IOException
	 *             the stream writing failed.
	 */
	public virtual void CopyRawTo(OutputStream w) {
		WriteRawInt(w, w1);
		WriteRawInt(w, w2);
		WriteRawInt(w, w3);
		WriteRawInt(w, w4);
		WriteRawInt(w, w5);
	}

	private static void WriteRawInt(OutputStream w, int v) {
		w.Write(v >>> 24);
		w.Write(v >>> 16);
		w.Write(v >>> 8);
		w.Write(v);
	}

	/*
	 * Copy this ObjectId to an output writer in hex format.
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
	 * Copy this ObjectId to a byte array in hex format.
	 *
	 * @param b
	 *            the buffer to copy to.
	 * @param o
	 *            the offset within b to write at.
	 */
	public virtual void CopyTo(byte[] b, int o) {
		FormatHexByte(b, o + 0, w1);
		FormatHexByte(b, o + 8, w2);
		FormatHexByte(b, o + 16, w3);
		FormatHexByte(b, o + 24, w4);
		FormatHexByte(b, o + 32, w5);
	}

	/*
	 * Copy this ObjectId to a ByteBuffer in hex format.
	 *
	 * @param b
	 *            the buffer to copy to.
	 */
	public virtual void CopyTo(ByteBuffer b) {
		b.Put(ToHexByteArray());
	}

	private byte[] ToHexByteArray() {
		byte[] dst = new byte[Constants.OBJECT_ID_STRING_LENGTH];
		FormatHexByte(dst, 0, w1);
		FormatHexByte(dst, 8, w2);
		FormatHexByte(dst, 16, w3);
		FormatHexByte(dst, 24, w4);
		FormatHexByte(dst, 32, w5);
		return dst;
	}

	private static readonly byte[] hexbyte = new byte[] { unchecked((byte)('0')), unchecked((byte)('1')), unchecked((byte)('2')), unchecked((byte)('3')), unchecked((byte)('4')), unchecked((byte)('5')), unchecked((byte)('6')), unchecked((byte)('7')), unchecked((byte)('8')), unchecked((byte)('9')), unchecked((byte)('a')), unchecked((byte)('b')), unchecked((byte)('c')), unchecked((byte)('d')), unchecked((byte)('e')), unchecked((byte)('f')) };

	private static void FormatHexByte(byte[] dst, int p, int w) {
		int o = p + 7;
		while (o >= p && w != 0) {
			dst[o--] = hexbyte[w & 0xf];
			w >>>= 4;
		}
		while (o >= p) {
			dst[o--] = unchecked((byte)('0'));
		}
	}

	/*
	 * Copy this ObjectId to an output writer in hex format.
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
	 * Copy this ObjectId to an output writer in hex format.
	 *
	 * @param tmp
	 *            temporary char array to buffer construct into before writing.
	 *            Must be at least large enough to hold 2 digits for each byte
	 *            of object id (40 characters or larger).
	 * @param w
	 *            the stream to copy to.
	 * @throws java.io.IOException
	 *             the stream writing failed.
	 */
	public virtual void CopyTo(char[] tmp, Writer w) {
		ToHexCharArray(tmp);
		w.Write(tmp, 0, Constants.OBJECT_ID_STRING_LENGTH);
	}

	/*
	 * Copy this ObjectId to a StringBuilder in hex format.
	 *
	 * @param tmp
	 *            temporary char array to buffer construct into before writing.
	 *            Must be at least large enough to hold 2 digits for each byte
	 *            of object id (40 characters or larger).
	 * @param w
	 *            the string to append onto.
	 */
	public virtual void CopyTo(char[] tmp, StringBuilder w) {
		ToHexCharArray(tmp);
		w.Append(tmp, 0, Constants.OBJECT_ID_STRING_LENGTH);
	}

	private char[] ToHexCharArray() {
		char[] dst = new char[Constants.OBJECT_ID_STRING_LENGTH];
		ToHexCharArray(dst);
		return dst;
	}

	private void ToHexCharArray(char[] dst) {
		FormatHexChar(dst, 0, w1);
		FormatHexChar(dst, 8, w2);
		FormatHexChar(dst, 16, w3);
		FormatHexChar(dst, 24, w4);
		FormatHexChar(dst, 32, w5);
	}

	private static readonly char[] hexchar = new char[] { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9', 'a', 'b', 'c', 'd', 'e', 'f' };

	internal static void FormatHexChar(char[] dst, int p, int w) {
		int o = p + 7;
		while (o >= p && w != 0) {
			dst[o--] = hexchar[w & 0xf];
			w >>>= 4;
		}
		while (o >= p) {
			dst[o--] = '0';
		}
	}

	public override string ToString() {
		return "AnyObjectId[" + Name() + "]";
	}

	/*
	 * <p>name.</p>
	 *
	 * @return string form of the SHA-1, in lower case hexadecimal.
	 */
	public string Name() {
		return Strings.New(ToHexCharArray());
	}

	/*
	 * Get string form of the SHA-1, in lower case hexadecimal.
	 *
	 * @return string form of the SHA-1, in lower case hexadecimal.
	 */
	public string GetName() {
		return Name();
	}

	/*
	 * Return an abbreviation (prefix) of this object SHA-1.
	 * <p>
	 * This implementation does not guarantee uniqueness. Callers should instead
	 * use
	 * {@link org.eclipse.jgit.lib.ObjectReader#abbreviate(AnyObjectId, int)} to
	 * obtain a unique abbreviation within the scope of a particular object
	 * database.
	 *
	 * @param len
	 *            length of the abbreviated string.
	 * @return SHA-1 abbreviation.
	 */
	public virtual AbbreviatedObjectId Abbreviate(int len) {
		int a = AbbreviatedObjectId.Mask(len, 1, w1);
		int b = AbbreviatedObjectId.Mask(len, 2, w2);
		int c = AbbreviatedObjectId.Mask(len, 3, w3);
		int d = AbbreviatedObjectId.Mask(len, 4, w4);
		int e = AbbreviatedObjectId.Mask(len, 5, w5);
		return new AbbreviatedObjectId(len, a, b, c, d, e);
	}

	/*
	 * Obtain an immutable copy of this current object name value.
	 * <p>
	 * Only returns <code>this</code> if this instance is an unsubclassed
	 * instance of {@link org.eclipse.jgit.lib.ObjectId}; otherwise a new
	 * instance is returned holding the same value.
	 * <p>
	 * This method is useful to shed any additional memory that may be tied to
	 * the subclass, yet retain the unique identity of the object id for future
	 * lookups within maps and repositories.
	 *
	 * @return an immutable copy, using the smallest memory footprint possible.
	 */
	public ObjectId Copy() {
		if (this.GetType() == typeof(ObjectId)) {
			return (ObjectId)this;
		}
		return new ObjectId(this);
	}

	/*
	 * Obtain an immutable copy of this current object name value.
	 * <p>
	 * See {@link #copy()} if <code>this</code> is a possibly subclassed (but
	 * immutable) identity and the application needs a lightweight identity
	 * <i>only</i> reference.
	 *
	 * @return an immutable copy. May be <code>this</code> if this is already
	 *         an immutable instance.
	 */
	public abstract ObjectId ToObjectId();
}
