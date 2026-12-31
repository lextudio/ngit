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
using MutableObjectId = NGit.MutableObjectId;
using NB = NGit.Util.NB;
using RawParseUtils = NGit.Util.RawParseUtils;

/// <summary>
/// A mutable SHA-256 abstraction.
///
/// Ported to SHA-256 from <see cref="MutableObjectId"/>
/// </summary>
public class MutableLongObjectId : AnyLongObjectId {
	/// <summary>Empty constructor. Initialize object with default (zeros) value.</summary>
	public MutableLongObjectId() {
	}

	/// <summary>Copying constructor.</summary>
	/// <param name="src">original entry, to copy id from</param>
	internal MutableLongObjectId(MutableLongObjectId src) {
		FromObjectId(src);
	}

	/// <summary>Set any byte in the id.</summary>
	/// <param name="index">
	/// index of the byte to set in the raw form of the ObjectId. Must
	///            be in range [0,
	///            <see cref="Constants.LONG_OBJECT_ID_LENGTH"/>).
	/// </param>
	/// <param name="value">
	/// the value of the specified byte at <c>index</c>. Values are
	///            unsigned and thus are in the range [0,255] rather than the
	///            signed byte range of [-128, 127].
	/// </param>
	/// <remarks>
	/// Throws <c>java.lang.ArrayIndexOutOfBoundsException</c> <c>index</c> is less than 0, equal to
	///             <see cref="Constants.LONG_OBJECT_ID_LENGTH"/>,
	///             or greater than
	///             <see cref="Constants.LONG_OBJECT_ID_LENGTH"/>.
	/// </remarks>
	public virtual void SetByte(int index, int value) {
		switch (index >> 3) {
		case 0:
			w1 = Set(w1, index & 7, value);
			break;
		case 1:
			w2 = Set(w2, index & 7, value);
			break;
		case 2:
			w3 = Set(w3, index & 7, value);
			break;
		case 3:
			w4 = Set(w4, index & 7, value);
			break;
		default:
			throw new System.IndexOutOfRangeException(Throwables.TextOf(index));
		}
	}

	private static long Set(long w, int index, long value) {
		value &= 0xff;
		switch (index) {
		case 0:
			return (w & 0x00ffffffffffffffL) | (value << 56);
		case 1:
			return (w & unchecked((long)0xff00ffffffffffffUL)) | (value << 48);
		case 2:
			return (w & unchecked((long)0xffff00ffffffffffUL)) | (value << 40);
		case 3:
			return (w & unchecked((long)0xffffff00ffffffffUL)) | (value << 32);
		case 4:
			return (w & unchecked((long)0xffffffff00ffffffUL)) | (value << 24);
		case 5:
			return (w & unchecked((long)0xffffffffff00ffffUL)) | (value << 16);
		case 6:
			return (w & unchecked((long)0xffffffffffff00ffUL)) | (value << 8);
		case 7:
			return (w & unchecked((long)0xffffffffffffff00UL)) | value;
		default:
			throw new System.IndexOutOfRangeException();
		}
	}

	/// <summary>
	/// Make this id match
	/// <see cref="LongObjectId.ZeroId"/>.
	/// </summary>
	public virtual void Clear() {
		w1 = 0;
		w2 = 0;
		w3 = 0;
		w4 = 0;
	}

	/// <summary>Copy a LongObjectId into this mutable buffer.</summary>
	/// <param name="src">the source id to copy from.</param>
	public virtual void FromObjectId(AnyLongObjectId src) {
		this.w1 = src.w1;
		this.w2 = src.w2;
		this.w3 = src.w3;
		this.w4 = src.w4;
	}

	/// <summary>Convert a LongObjectId from raw binary representation.</summary>
	/// <param name="bs">
	/// the raw byte buffer to read from. At least 32 bytes must be
	///            available within this byte array.
	/// </param>
	public virtual void FromRaw(byte[] bs) {
		FromRaw(bs, 0);
	}

	/// <summary>Convert a LongObjectId from raw binary representation.</summary>
	/// <param name="bs">
	/// the raw byte buffer to read from. At least 32 bytes after p
	///            must be available within this byte array.
	/// </param>
	/// <param name="p">position to read the first byte of data from.</param>
	public virtual void FromRaw(byte[] bs, int p) {
		w1 = NB.DecodeInt64(bs, p);
		w2 = NB.DecodeInt64(bs, p + 8);
		w3 = NB.DecodeInt64(bs, p + 16);
		w4 = NB.DecodeInt64(bs, p + 24);
	}

	/// <summary>Convert a LongObjectId from binary representation expressed in integers.</summary>
	/// <param name="longs">
	/// the raw long buffer to read from. At least 4 longs must be
	///            available within this longs array.
	/// </param>
	public virtual void FromRaw(long[] longs) {
		FromRaw(longs, 0);
	}

	/// <summary>Convert a LongObjectId from binary representation expressed in longs.</summary>
	/// <param name="longs">
	/// the raw int buffer to read from. At least 4 longs after p must
	///            be available within this longs array.
	/// </param>
	/// <param name="p">position to read the first integer of data from.</param>
	public virtual void FromRaw(long[] longs, int p) {
		w1 = longs[p];
		w2 = longs[p + 1];
		w3 = longs[p + 2];
		w4 = longs[p + 3];
	}

	/// <summary>Convert a LongObjectId from hex characters (US-ASCII).</summary>
	/// <param name="buf">
	/// the US-ASCII buffer to read from. At least 32 bytes after
	///            offset must be available within this byte array.
	/// </param>
	/// <param name="offset">position to read the first character from.</param>
	public virtual void FromString(byte[] buf, int offset) {
		FromHexString(buf, offset);
	}

	/// <summary>Convert a LongObjectId from hex characters.</summary>
	/// <param name="str">the string to read from. Must be 64 characters long.</param>
	public virtual void FromString(string str) {
		if (str.Length != Constants.LONG_OBJECT_ID_STRING_LENGTH) {
			throw new System.ArgumentException(MessageFormat.Format(LfsText.Get().invalidLongId, str));
		}
		FromHexString(global::NGit.Constants.EncodeASCII(str), 0);
	}

	private void FromHexString(byte[] bs, int p) {
		try {
			w1 = RawParseUtils.ParseHexInt64(bs, p);
			w2 = RawParseUtils.ParseHexInt64(bs, p + 16);
			w3 = RawParseUtils.ParseHexInt64(bs, p + 32);
			w4 = RawParseUtils.ParseHexInt64(bs, p + 48);
		}
		catch (System.IndexOutOfRangeException e) {
			InvalidLongObjectIdException e1 = new InvalidLongObjectIdException(bs, p, Constants.LONG_OBJECT_ID_STRING_LENGTH);
			e1.InitCause(e);
			throw e1;
		}
	}

	public override LongObjectId ToObjectId() {
		return new LongObjectId(this);
	}
}
