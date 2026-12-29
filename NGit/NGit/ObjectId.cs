/*
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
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
using InvalidObjectIdException = NGit.Errors.InvalidObjectIdException;
using NB = NGit.Util.NB;
using RawParseUtils = NGit.Util.RawParseUtils;

/*
 * A SHA-1 abstraction.
 */
public class ObjectId : AnyObjectId {
	private static readonly ObjectId ZEROID;

	private static readonly string ZEROID_STR;

	/*
	 * Get the special all-null ObjectId.
	 *
	 * @return the all-null ObjectId, often used to stand-in for no object.
	 */
	public static ObjectId ZeroId() {
		return ZEROID;
	}

	/*
	 * Test a string of characters to verify it is a hex format.
	 * <p>
	 * If true the string can be parsed with {@link #fromString(String)}.
	 *
	 * @param id
	 *            the string to test.
	 * @return true if the string can converted into an ObjectId.
	 */
	public static bool IsId(string id) {
		if (id == null) {
			return false;
		}
		if (id.Length != Constants.OBJECT_ID_STRING_LENGTH) {
			return false;
		}
		try {
			for (int i = 0; i < Constants.OBJECT_ID_STRING_LENGTH; i++) {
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

	/*
	 * Convert an ObjectId into a hex string representation.
	 *
	 * @param i
	 *            the id to convert. May be null.
	 * @return the hex string conversion of this id's content.
	 */
	public static string ToString(ObjectId i) {
		return i != null ? i.Name() : ZEROID_STR;
	}

	/*
	 * Compare two object identifier byte sequences for equality.
	 *
	 * @param firstBuffer
	 *            the first buffer to compare against. Must have at least 20
	 *            bytes from position fi through the end of the buffer.
	 * @param fi
	 *            first offset within firstBuffer to begin testing.
	 * @param secondBuffer
	 *            the second buffer to compare against. Must have at least 20
	 *            bytes from position si through the end of the buffer.
	 * @param si
	 *            first offset within secondBuffer to begin testing.
	 * @return true if the two identifiers are the same.
	 */
	public static bool Equals(byte[] firstBuffer, int fi, byte[] secondBuffer, int si) {
		return firstBuffer[fi] == secondBuffer[si] && firstBuffer[fi + 1] == secondBuffer[si + 1] && firstBuffer[fi + 2] == secondBuffer[si + 2] && firstBuffer[fi + 3] == secondBuffer[si + 3] && firstBuffer[fi + 4] == secondBuffer[si + 4] && firstBuffer[fi + 5] == secondBuffer[si + 5] && firstBuffer[fi + 6] == secondBuffer[si + 6] && firstBuffer[fi + 7] == secondBuffer[si + 7] && firstBuffer[fi + 8] == secondBuffer[si + 8] && firstBuffer[fi + 9] == secondBuffer[si + 9] && firstBuffer[fi + 10] == secondBuffer[si + 10] && firstBuffer[fi + 11] == secondBuffer[si + 11] && firstBuffer[fi + 12] == secondBuffer[si + 12] && firstBuffer[fi + 13] == secondBuffer[si + 13] && firstBuffer[fi + 14] == secondBuffer[si + 14] && firstBuffer[fi + 15] == secondBuffer[si + 15] && firstBuffer[fi + 16] == secondBuffer[si + 16] && firstBuffer[fi + 17] == secondBuffer[si + 17] && firstBuffer[fi + 18] == secondBuffer[si + 18] && firstBuffer[fi + 19] == secondBuffer[si + 19];
	}

	/*
	 * Convert an ObjectId from raw binary representation.
	 *
	 * @param bs
	 *            the raw byte buffer to read from. At least 20 bytes must be
	 *            available within this byte array.
	 * @return the converted object id.
	 */
	public static ObjectId FromRaw(byte[] bs) {
		return FromRaw(bs, 0);
	}

	/*
	 * Convert an ObjectId from raw binary representation.
	 *
	 * @param bs
	 *            the raw byte buffer to read from. At least 20 bytes after p
	 *            must be available within this byte array.
	 * @param p
	 *            position to read the first byte of data from.
	 * @return the converted object id.
	 */
	public static ObjectId FromRaw(byte[] bs, int p) {
		int a = NB.DecodeInt32(bs, p);
		int b = NB.DecodeInt32(bs, p + 4);
		int c = NB.DecodeInt32(bs, p + 8);
		int d = NB.DecodeInt32(bs, p + 12);
		int e = NB.DecodeInt32(bs, p + 16);
		return new ObjectId(a, b, c, d, e);
	}

	/*
	 * Convert an ObjectId from raw binary representation
	 *
	 * @param bb
	 *            a bytebuffer with the objectid encoded as 5 consecutive ints.
	 *            This is the reverse of {@link ObjectId#copyRawTo(ByteBuffer)}
	 *
	 * @return the converted object id.
	 *
	 * @since 7.0
	 */
	public static ObjectId FromRaw(ByteBuffer bb) {
		return new ObjectId(bb.GetInt(), bb.GetInt(), bb.GetInt(), bb.GetInt(), bb.GetInt());
	}

	/*
	 * Convert an ObjectId from raw binary representation.
	 *
	 * @param is
	 *            the raw integers buffer to read from. At least 5 integers must
	 *            be available within this int array.
	 * @return the converted object id.
	 */
	public static ObjectId FromRaw(int[] @is) {
		return FromRaw(@is, 0);
	}

	/*
	 * Convert an ObjectId from raw binary representation.
	 *
	 * @param is
	 *            the raw integers buffer to read from. At least 5 integers
	 *            after p must be available within this int array.
	 * @param p
	 *            position to read the first integer of data from.
	 * @return the converted object id.
	 */
	public static ObjectId FromRaw(int[] @is, int p) {
		return new ObjectId(@is[p], @is[p + 1], @is[p + 2], @is[p + 3], @is[p + 4]);
	}

	/*
	 * Convert an ObjectId from hex characters (US-ASCII).
	 *
	 * @param buf
	 *            the US-ASCII buffer to read from. At least 40 bytes after
	 *            offset must be available within this byte array.
	 * @param offset
	 *            position to read the first character from.
	 * @return the converted object id.
	 */
	public static ObjectId FromString(byte[] buf, int offset) {
		return FromHexString(buf, offset);
	}

	/*
	 * Convert an ObjectId from hex characters.
	 *
	 * @param str
	 *            the string to read from. Must be 40 characters long.
	 * @return the converted object id.
	 */
	public static ObjectId FromString(string str) {
		if (str.Length != Constants.OBJECT_ID_STRING_LENGTH) {
			throw new InvalidObjectIdException(str);
		}
		return FromHexString(Constants.EncodeASCII(str), 0);
	}

	private static ObjectId FromHexString(byte[] bs, int p) {
		try {
			int a = RawParseUtils.ParseHexInt32(bs, p);
			int b = RawParseUtils.ParseHexInt32(bs, p + 8);
			int c = RawParseUtils.ParseHexInt32(bs, p + 16);
			int d = RawParseUtils.ParseHexInt32(bs, p + 24);
			int e = RawParseUtils.ParseHexInt32(bs, p + 32);
			return new ObjectId(a, b, c, d, e);
		}
		catch (System.IndexOutOfRangeException e) {
			InvalidObjectIdException e1 = new InvalidObjectIdException(bs, p, Constants.OBJECT_ID_STRING_LENGTH);
			e1.InitCause(e);
			throw e1;
		}
	}

	/*
	 * Construct an ObjectId from 160 bits provided in 5 words.
	 *
	 * @param new_1
	 *            an int
	 * @param new_2
	 *            an int
	 * @param new_3
	 *            an int
	 * @param new_4
	 *            an int
	 * @param new_5
	 *            an int
	 * @since 4.7
	 */
	public ObjectId(int new_1, int new_2, int new_3, int new_4, int new_5) {
		w1 = new_1;
		w2 = new_2;
		w3 = new_3;
		w4 = new_4;
		w5 = new_5;
	}

	/*
	 * Initialize this instance by copying another existing ObjectId.
	 * <p>
	 * This constructor is mostly useful for subclasses who want to extend an
	 * ObjectId with more properties, but initialize from an existing ObjectId
	 * instance acquired by other means.
	 *
	 * @param src
	 *            another already parsed ObjectId to copy the value out of.
	 */
	protected internal ObjectId(AnyObjectId src) {
		w1 = src.w1;
		w2 = src.w2;
		w3 = src.w3;
		w4 = src.w4;
		w5 = src.w5;
	}

	public override ObjectId ToObjectId() {
		return this;
	}

	private void WriteObject(ObjectOutputStream os) {
		os.WriteInt(w1);
		os.WriteInt(w2);
		os.WriteInt(w3);
		os.WriteInt(w4);
		os.WriteInt(w5);
	}

	private void ReadObject(ObjectInputStream ois) {
		w1 = ois.ReadInt();
		w2 = ois.ReadInt();
		w3 = ois.ReadInt();
		w4 = ois.ReadInt();
		w5 = ois.ReadInt();
	}

	static ObjectId() {
		{
			ZEROID = new ObjectId(0, 0, 0, 0, 0);
			ZEROID_STR = ZEROID.Name();
		}
	}
}
