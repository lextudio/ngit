/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2007-2009, Robin Rosenberg <robin.rosenberg@dewire.com>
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
using JGitText = NGit.Internal.JGitText;
using NB = NGit.Util.NB;
using RawParseUtils = NGit.Util.RawParseUtils;

/// <summary>A mutable SHA-1 abstraction.</summary>
public class MutableObjectId : AnyObjectId {
	/// <summary>Empty constructor. Initialize object with default (zeros) value.</summary>
	public MutableObjectId() {
	}

	/// <summary>Copying constructor.</summary>
	/// <param name="src">original entry, to copy id from</param>
	internal MutableObjectId(MutableObjectId src) {
		FromObjectId(src);
	}

	/// <summary>Set any byte in the id.</summary>
	/// <param name="index">
	/// index of the byte to set in the raw form of the ObjectId. Must
	///            be in range [0,
	///            <see cref="Constants.OBJECT_ID_LENGTH"/>).
	/// </param>
	/// <param name="value">
	/// the value of the specified byte at <c>index</c>. Values are
	///            unsigned and thus are in the range [0,255] rather than the
	///            signed byte range of [-128, 127].
	/// </param>
	/// <remarks>
	/// Throws <c>java.lang.ArrayIndexOutOfBoundsException</c> <c>index</c> is less than 0, equal to
	///             <see cref="Constants.OBJECT_ID_LENGTH"/>, or
	///             greater than
	///             <see cref="Constants.OBJECT_ID_LENGTH"/>.
	/// </remarks>
	public virtual void SetByte(int index, int value) {
		switch (index >> 2) {
		case 0:
			w1 = Set(w1, index & 3, value);
			break;
		case 1:
			w2 = Set(w2, index & 3, value);
			break;
		case 2:
			w3 = Set(w3, index & 3, value);
			break;
		case 3:
			w4 = Set(w4, index & 3, value);
			break;
		case 4:
			w5 = Set(w5, index & 3, value);
			break;
		default:
			throw new System.IndexOutOfRangeException(Throwables.TextOf(index));
		}
	}

	private static int Set(int w, int index, int value) {
		value &= 0xff;
		switch (index) {
		case 0:
			return (w & 0x00ffffff) | (value << 24);
		case 1:
			return (w & unchecked((int)0xff00ffff)) | (value << 16);
		case 2:
			return (w & unchecked((int)0xffff00ff)) | (value << 8);
		case 3:
			return (w & unchecked((int)0xffffff00)) | value;
		default:
			throw new System.IndexOutOfRangeException();
		}
	}

	/// <summary>Make this id match <see cref="ObjectId.ZeroId"/>.</summary>
	public virtual void Clear() {
		w1 = 0;
		w2 = 0;
		w3 = 0;
		w4 = 0;
		w5 = 0;
	}

	/// <summary>Copy an ObjectId into this mutable buffer.</summary>
	/// <param name="src">the source id to copy from.</param>
	public virtual void FromObjectId(AnyObjectId src) {
		this.w1 = src.w1;
		this.w2 = src.w2;
		this.w3 = src.w3;
		this.w4 = src.w4;
		this.w5 = src.w5;
	}

	/// <summary>Convert an ObjectId from raw binary representation.</summary>
	/// <param name="bs">
	/// the raw byte buffer to read from. At least 20 bytes must be
	///            available within this byte array.
	/// </param>
	public virtual void FromRaw(byte[] bs) {
		FromRaw(bs, 0);
	}

	/// <summary>Convert an ObjectId from raw binary representation.</summary>
	/// <param name="bs">
	/// the raw byte buffer to read from. At least 20 bytes after p
	///            must be available within this byte array.
	/// </param>
	/// <param name="p">position to read the first byte of data from.</param>
	public virtual void FromRaw(byte[] bs, int p) {
		w1 = NB.DecodeInt32(bs, p);
		w2 = NB.DecodeInt32(bs, p + 4);
		w3 = NB.DecodeInt32(bs, p + 8);
		w4 = NB.DecodeInt32(bs, p + 12);
		w5 = NB.DecodeInt32(bs, p + 16);
	}

	/// <summary>Convert an ObjectId from binary representation expressed in integers.</summary>
	/// <param name="ints">
	/// the raw int buffer to read from. At least 5 integers must be
	///            available within this integers array.
	/// </param>
	public virtual void FromRaw(int[] ints) {
		FromRaw(ints, 0);
	}

	/// <summary>Convert an ObjectId from binary representation expressed in integers.</summary>
	/// <param name="ints">
	/// the raw int buffer to read from. At least 5 integers after p
	///            must be available within this integers array.
	/// </param>
	/// <param name="p">position to read the first integer of data from.</param>
	public virtual void FromRaw(int[] ints, int p) {
		w1 = ints[p];
		w2 = ints[p + 1];
		w3 = ints[p + 2];
		w4 = ints[p + 3];
		w5 = ints[p + 4];
	}

	/// <summary>Convert an ObjectId from binary representation expressed in integers.</summary>
	/// <param name="a">an int.</param>
	/// <param name="b">an int.</param>
	/// <param name="c">an int.</param>
	/// <param name="d">an int.</param>
	/// <param name="e">an int.</param>
	public virtual void Set(int a, int b, int c, int d, int e) {
		w1 = a;
		w2 = b;
		w3 = c;
		w4 = d;
		w5 = e;
	}

	/// <summary>Convert an ObjectId from hex characters (US-ASCII).</summary>
	/// <param name="buf">
	/// the US-ASCII buffer to read from. At least 40 bytes after
	///            offset must be available within this byte array.
	/// </param>
	/// <param name="offset">position to read the first character from.</param>
	public virtual void FromString(byte[] buf, int offset) {
		FromHexString(buf, offset);
	}

	/// <summary>Convert an ObjectId from hex characters.</summary>
	/// <param name="str">the string to read from. Must be 40 characters long.</param>
	public virtual void FromString(string str) {
		if (str.Length != Constants.OBJECT_ID_STRING_LENGTH) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidId, str));
		}
		FromHexString(Constants.EncodeASCII(str), 0);
	}

	private void FromHexString(byte[] bs, int p) {
		try {
			w1 = RawParseUtils.ParseHexInt32(bs, p);
			w2 = RawParseUtils.ParseHexInt32(bs, p + 8);
			w3 = RawParseUtils.ParseHexInt32(bs, p + 16);
			w4 = RawParseUtils.ParseHexInt32(bs, p + 24);
			w5 = RawParseUtils.ParseHexInt32(bs, p + 32);
		}
		catch (System.IndexOutOfRangeException e) {
			InvalidObjectIdException e1 = new InvalidObjectIdException(bs, p, Constants.OBJECT_ID_STRING_LENGTH);
			e1.InitCause(e);
			throw e1;
		}
	}

	public override ObjectId ToObjectId() {
		return new ObjectId(this);
	}
}
