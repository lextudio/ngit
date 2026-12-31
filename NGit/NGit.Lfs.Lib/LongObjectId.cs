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
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;
using RawParseUtils = NGit.Util.RawParseUtils;

/// <summary>
/// A SHA-256 abstraction.
///
/// Ported to SHA-256 from <see cref="ObjectId"/>
/// </summary>
public class LongObjectId : AnyLongObjectId {
	[Sharpen.JavaName("ZEROID")] private static readonly LongObjectId Zeroid;

	[Sharpen.JavaName("ZEROID_STR")] private static readonly string ZeroidStr;

	/// <summary>Get the special all-zero LongObjectId.</summary>
	/// <returns>the all-zero LongObjectId, often used to stand-in for no object.</returns>
	public static LongObjectId ZeroId() {
		return Zeroid;
	}

	/// <summary>
	/// Test a string of characters to verify that it can be interpreted as
	/// LongObjectId.
	/// </summary>
	/// <param name="id">the string to test.</param>
	/// <returns>true if the string can converted into an LongObjectId.</returns>
	/// <remarks>If true the string can be parsed with <see cref="LongObjectId.FromString"/>.</remarks>
	public static bool IsId(string id) {
		if (id.Length != Constants.LongObjectIdStringLength) {
			return false;
		}
		try {
			for (int i = 0; i < Constants.LongObjectIdStringLength; i++) {
				RawParseUtils.ParseHexInt4((byte)id[i]);
			}
			return true;
		}
		catch (System.IndexOutOfRangeException e) {
			return false;
		}
	}

	/// <summary>Convert a LongObjectId into a hex string representation.</summary>
	/// <param name="i">the id to convert. May be null.</param>
	/// <returns>the hex string conversion of this id's content.</returns>
	public static string ToString(LongObjectId i) {
		return i != null ? i.Name() : ZeroidStr;
	}

	/// <summary>Compare two object identifier byte sequences for equality.</summary>
	/// <param name="firstBuffer">
	/// the first buffer to compare against. Must have at least 32
	///            bytes from position fi through the end of the buffer.
	/// </param>
	/// <param name="fi">first offset within firstBuffer to begin testing.</param>
	/// <param name="secondBuffer">
	/// the second buffer to compare against. Must have at least 32
	///            bytes from position si through the end of the buffer.
	/// </param>
	/// <param name="si">first offset within secondBuffer to begin testing.</param>
	/// <returns>true if the two identifiers are the same.</returns>
	public static bool Equals(byte[] firstBuffer, int fi, byte[] secondBuffer, int si) {
		return firstBuffer[fi] == secondBuffer[si] && firstBuffer[fi + 1] == secondBuffer[si + 1] && firstBuffer[fi + 2] == secondBuffer[si + 2] && firstBuffer[fi + 3] == secondBuffer[si + 3] && firstBuffer[fi + 4] == secondBuffer[si + 4] && firstBuffer[fi + 5] == secondBuffer[si + 5] && firstBuffer[fi + 6] == secondBuffer[si + 6] && firstBuffer[fi + 7] == secondBuffer[si + 7] && firstBuffer[fi + 8] == secondBuffer[si + 8] && firstBuffer[fi + 9] == secondBuffer[si + 9] && firstBuffer[fi + 10] == secondBuffer[si + 10] && firstBuffer[fi + 11] == secondBuffer[si + 11] && firstBuffer[fi + 12] == secondBuffer[si + 12] && firstBuffer[fi + 13] == secondBuffer[si + 13] && firstBuffer[fi + 14] == secondBuffer[si + 14] && firstBuffer[fi + 15] == secondBuffer[si + 15] && firstBuffer[fi + 16] == secondBuffer[si + 16] && firstBuffer[fi + 17] == secondBuffer[si + 17] && firstBuffer[fi + 18] == secondBuffer[si + 18] && firstBuffer[fi + 19] == secondBuffer[si + 19] && firstBuffer[fi + 20] == secondBuffer[si + 20] && firstBuffer[fi + 21] == secondBuffer[si + 21] && firstBuffer[fi + 22] == secondBuffer[si + 22] && firstBuffer[fi + 23] == secondBuffer[si + 23] && firstBuffer[fi + 24] == secondBuffer[si + 24] && firstBuffer[fi + 25] == secondBuffer[si + 25] && firstBuffer[fi + 26] == secondBuffer[si + 26] && firstBuffer[fi + 27] == secondBuffer[si + 27] && firstBuffer[fi + 28] == secondBuffer[si + 28] && firstBuffer[fi + 29] == secondBuffer[si + 29] && firstBuffer[fi + 30] == secondBuffer[si + 30] && firstBuffer[fi + 31] == secondBuffer[si + 31];
	}

	/// <summary>Convert a LongObjectId from raw binary representation.</summary>
	/// <param name="bs">
	/// the raw byte buffer to read from. At least 32 bytes must be
	///            available within this byte array.
	/// </param>
	/// <returns>the converted object id.</returns>
	public static LongObjectId FromRaw(byte[] bs) {
		return FromRaw(bs, 0);
	}

	/// <summary>Convert a LongObjectId from raw binary representation.</summary>
	/// <param name="bs">
	/// the raw byte buffer to read from. At least 32 bytes after p
	///            must be available within this byte array.
	/// </param>
	/// <param name="p">position to read the first byte of data from.</param>
	/// <returns>the converted object id.</returns>
	public static LongObjectId FromRaw(byte[] bs, int p) {
		long a = NB.DecodeInt64(bs, p);
		long b = NB.DecodeInt64(bs, p + 8);
		long c = NB.DecodeInt64(bs, p + 16);
		long d = NB.DecodeInt64(bs, p + 24);
		return new LongObjectId(a, b, c, d);
	}

	/// <summary>Convert a LongObjectId from raw binary representation.</summary>
	/// <param name="is">
	/// the raw long buffer to read from. At least 4 longs must be
	///            available within this long array.
	/// </param>
	/// <returns>the converted object id.</returns>
	public static LongObjectId FromRaw(long[] @is) {
		return FromRaw(@is, 0);
	}

	/// <summary>Convert a LongObjectId from raw binary representation.</summary>
	/// <param name="is">
	/// the raw long buffer to read from. At least 4 longs after p
	///            must be available within this long array.
	/// </param>
	/// <param name="p">position to read the first long of data from.</param>
	/// <returns>the converted object id.</returns>
	public static LongObjectId FromRaw(long[] @is, int p) {
		return new LongObjectId(@is[p], @is[p + 1], @is[p + 2], @is[p + 3]);
	}

	/// <summary>Convert a LongObjectId from hex characters (US-ASCII).</summary>
	/// <param name="buf">
	/// the US-ASCII buffer to read from. At least 64 bytes after
	///            offset must be available within this byte array.
	/// </param>
	/// <param name="offset">position to read the first character from.</param>
	/// <returns>the converted object id.</returns>
	public static LongObjectId FromString(byte[] buf, int offset) {
		return FromHexString(buf, offset);
	}

	/// <summary>Convert a LongObjectId from hex characters.</summary>
	/// <param name="str">the string to read from. Must be 64 characters long.</param>
	/// <returns>the converted object id.</returns>
	public static LongObjectId FromString(string str) {
		if (str.Length != Constants.LongObjectIdStringLength) {
			throw new InvalidLongObjectIdException(str);
		}
		return FromHexString(global::NGit.Constants.EncodeASCII(str), 0);
	}

	private static LongObjectId FromHexString(byte[] bs, int p) {
		try {
			long a = RawParseUtils.ParseHexInt64(bs, p);
			long b = RawParseUtils.ParseHexInt64(bs, p + 16);
			long c = RawParseUtils.ParseHexInt64(bs, p + 32);
			long d = RawParseUtils.ParseHexInt64(bs, p + 48);
			return new LongObjectId(a, b, c, d);
		}
		catch (System.IndexOutOfRangeException e) {
			InvalidLongObjectIdException e1 = new InvalidLongObjectIdException(bs, p, Constants.LongObjectIdStringLength);
			e1.InitCause(e);
			throw e1;
		}
	}

	internal LongObjectId(long new_1, long new_2, long new_3, long new_4) {
		w1 = new_1;
		w2 = new_2;
		w3 = new_3;
		w4 = new_4;
	}

	/// <summary>Initialize this instance by copying another existing LongObjectId.</summary>
	/// <param name="src">another already parsed LongObjectId to copy the value out of.</param>
	/// <remarks>
	/// This constructor is mostly useful for subclasses which want to extend a
	/// LongObjectId with more properties, but initialize from an existing
	/// LongObjectId instance acquired by other means.
	/// </remarks>
	protected internal LongObjectId(AnyLongObjectId src) {
		w1 = src.w1;
		w2 = src.w2;
		w3 = src.w3;
		w4 = src.w4;
	}

	public override LongObjectId ToObjectId() {
		return this;
	}

	private void WriteObject(ObjectOutputStream os) {
		os.WriteLong(w1);
		os.WriteLong(w2);
		os.WriteLong(w3);
		os.WriteLong(w4);
	}

	private void ReadObject(ObjectInputStream ois) {
		w1 = ois.ReadLong();
		w2 = ois.ReadLong();
		w3 = ois.ReadLong();
		w4 = ois.ReadLong();
	}

	static LongObjectId() {
		{
			Zeroid = new LongObjectId(0L, 0L, 0L, 0L);
			ZeroidStr = Zeroid.Name();
		}
	}
}
