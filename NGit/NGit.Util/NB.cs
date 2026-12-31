/*
 * Copyright (C) 2008, 2015 Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;

/// <summary>Conversion utilities for network byte order handling.</summary>
public sealed class NB {
	/// <summary>Compare a 32 bit unsigned integer stored in a 32 bit signed integer.</summary>
	/// <param name="a">the first value to compare.</param>
	/// <param name="b">the second value to compare.</param>
	/// <returns>&lt; 0 if a &lt; b; 0 if a == b; &gt; 0 if a &gt; b.</returns>
	/// <remarks>
	/// This function performs an unsigned compare operation, even though Java
	/// does not natively support unsigned integer values. Negative numbers are
	/// treated as larger than positive ones.
	/// </remarks>
	public static int CompareUInt32(int a, int b) {
		int cmp = (a >>> 1) - (b >>> 1);
		if (cmp != 0) {
			return cmp;
		}
		return (a & 1) - (b & 1);
	}

	/// <summary>Compare a 64 bit unsigned integer stored in a 64 bit signed integer.</summary>
	/// <param name="a">the first value to compare.</param>
	/// <param name="b">the second value to compare.</param>
	/// <returns>&lt; 0 if a &lt; b; 0 if a == b; &gt; 0 if a &gt; b.</returns>
	/// <remarks>
	/// This function performs an unsigned compare operation, even though Java
	/// does not natively support unsigned integer values. Negative numbers are
	/// treated as larger than positive ones.
	/// </remarks>
	public static int CompareUInt64(long a, long b) {
		long cmp = (a >>> 1) - (b >>> 1);
		if (cmp > 0) {
			return 1;
		}
		else if (cmp < 0) {
			return -1;
		}
		cmp = ((a & 1) - (b & 1));
		if (cmp > 0) {
			return 1;
		}
		else if (cmp < 0) {
			return -1;
		}
		else {
			return 0;
		}
	}

	/// <summary>Convert sequence of 2 bytes (network byte order) into unsigned value.</summary>
	/// <param name="intbuf">buffer to acquire the 2 bytes of data from.</param>
	/// <param name="offset">
	/// position within the buffer to begin reading from. This
	///            position and the next byte after it (for a total of 2 bytes)
	///            will be read.
	/// </param>
	/// <returns>unsigned integer value that matches the 16 bits read.</returns>
	public static int DecodeUInt16(byte[] intbuf, int offset) {
		int r = (intbuf[offset] & 0xff) << 8;
		return r | (intbuf[offset + 1] & 0xff);
	}

	/// <summary>Convert sequence of 3 bytes (network byte order) into unsigned value.</summary>
	/// <param name="intbuf">buffer to acquire the 3 bytes of data from.</param>
	/// <param name="offset">
	/// position within the buffer to begin reading from. This
	///            position and the next 2 bytes after it (for a total of 3
	///            bytes) will be read.
	/// </param>
	/// <returns>signed integer value that matches the 24 bits read.</returns>
	public static int DecodeUInt24(byte[] intbuf, int offset) {
		int r = (intbuf[offset] & 0xff) << 8;
		r |= intbuf[offset + 1] & 0xff;
		return (r << 8) | (intbuf[offset + 2] & 0xff);
	}

	/// <summary>Convert sequence of 4 bytes (network byte order) into signed value.</summary>
	/// <param name="intbuf">buffer to acquire the 4 bytes of data from.</param>
	/// <param name="offset">
	/// position within the buffer to begin reading from. This
	///            position and the next 3 bytes after it (for a total of 4
	///            bytes) will be read.
	/// </param>
	/// <returns>signed integer value that matches the 32 bits read.</returns>
	public static int DecodeInt32(byte[] intbuf, int offset) {
		int r = (sbyte)intbuf[offset] << 8;
		r |= intbuf[offset + 1] & 0xff;
		r <<= 8;
		r |= intbuf[offset + 2] & 0xff;
		return (r << 8) | (intbuf[offset + 3] & 0xff);
	}

	/// <summary>Convert sequence of 8 bytes (network byte order) into signed value.</summary>
	/// <param name="intbuf">buffer to acquire the 8 bytes of data from.</param>
	/// <param name="offset">
	/// position within the buffer to begin reading from. This
	///            position and the next 7 bytes after it (for a total of 8
	///            bytes) will be read.
	/// </param>
	/// <returns>signed integer value that matches the 64 bits read.</returns>
	public static long DecodeInt64(byte[] intbuf, int offset) {
		long r = (long)(sbyte)intbuf[offset] << 8;
		r |= intbuf[offset + 1] & 0xff;
		r <<= 8;
		r |= intbuf[offset + 2] & 0xff;
		r <<= 8;
		r |= intbuf[offset + 3] & 0xff;
		r <<= 8;
		r |= intbuf[offset + 4] & 0xff;
		r <<= 8;
		r |= intbuf[offset + 5] & 0xff;
		r <<= 8;
		r |= intbuf[offset + 6] & 0xff;
		return (r << 8) | (intbuf[offset + 7] & 0xff);
	}

	/// <summary>Convert sequence of 4 bytes (network byte order) into unsigned value.</summary>
	/// <param name="intbuf">buffer to acquire the 4 bytes of data from.</param>
	/// <param name="offset">
	/// position within the buffer to begin reading from. This
	///            position and the next 3 bytes after it (for a total of 4
	///            bytes) will be read.
	/// </param>
	/// <returns>unsigned integer value that matches the 32 bits read.</returns>
	public static long DecodeUInt32(byte[] intbuf, int offset) {
		int low = (intbuf[offset + 1] & 0xff) << 8;
		low |= (intbuf[offset + 2] & 0xff);
		low <<= 8;
		low |= (intbuf[offset + 3] & 0xff);
		return ((long)(intbuf[offset] & 0xff)) << 24 | low;
	}

	/// <summary>Convert sequence of 8 bytes (network byte order) into unsigned value.</summary>
	/// <param name="intbuf">buffer to acquire the 8 bytes of data from.</param>
	/// <param name="offset">
	/// position within the buffer to begin reading from. This
	///            position and the next 7 bytes after it (for a total of 8
	///            bytes) will be read.
	/// </param>
	/// <returns>unsigned integer value that matches the 64 bits read.</returns>
	public static long DecodeUInt64(byte[] intbuf, int offset) {
		return (DecodeUInt32(intbuf, offset) << 32) | DecodeUInt32(intbuf, offset + 4);
	}

	/// <summary>Write a 16 bit integer as a sequence of 2 bytes (network byte order).</summary>
	/// <param name="intbuf">buffer to write the 2 bytes of data into.</param>
	/// <param name="offset">
	/// position within the buffer to begin writing to. This position
	///            and the next byte after it (for a total of 2 bytes) will be
	///            replaced.
	/// </param>
	/// <param name="v">the value to write.</param>
	public static void EncodeInt16(byte[] intbuf, int offset, int v) {
		intbuf[offset + 1] = (byte)v;
		v >>>= 8;
		intbuf[offset] = (byte)v;
	}

	/// <summary>Write a 24 bit integer as a sequence of 3 bytes (network byte order).</summary>
	/// <param name="intbuf">buffer to write the 3 bytes of data into.</param>
	/// <param name="offset">
	/// position within the buffer to begin writing to. This position
	///            and the next 2 bytes after it (for a total of 3 bytes) will be
	///            replaced.
	/// </param>
	/// <param name="v">the value to write.</param>
	public static void EncodeInt24(byte[] intbuf, int offset, int v) {
		intbuf[offset + 2] = (byte)v;
		v >>>= 8;
		intbuf[offset + 1] = (byte)v;
		v >>>= 8;
		intbuf[offset] = (byte)v;
	}

	/// <summary>Write a 32 bit integer as a sequence of 4 bytes (network byte order).</summary>
	/// <param name="intbuf">buffer to write the 4 bytes of data into.</param>
	/// <param name="offset">
	/// position within the buffer to begin writing to. This position
	///            and the next 3 bytes after it (for a total of 4 bytes) will be
	///            replaced.
	/// </param>
	/// <param name="v">the value to write.</param>
	public static void EncodeInt32(byte[] intbuf, int offset, int v) {
		intbuf[offset + 3] = (byte)v;
		v >>>= 8;
		intbuf[offset + 2] = (byte)v;
		v >>>= 8;
		intbuf[offset + 1] = (byte)v;
		v >>>= 8;
		intbuf[offset] = (byte)v;
	}

	/// <summary>Write a 64 bit integer as a sequence of 8 bytes (network byte order).</summary>
	/// <param name="intbuf">buffer to write the 8 bytes of data into.</param>
	/// <param name="offset">
	/// position within the buffer to begin writing to. This position
	///            and the next 7 bytes after it (for a total of 8 bytes) will be
	///            replaced.
	/// </param>
	/// <param name="v">the value to write.</param>
	public static void EncodeInt64(byte[] intbuf, int offset, long v) {
		intbuf[offset + 7] = (byte)v;
		v >>>= 8;
		intbuf[offset + 6] = (byte)v;
		v >>>= 8;
		intbuf[offset + 5] = (byte)v;
		v >>>= 8;
		intbuf[offset + 4] = (byte)v;
		v >>>= 8;
		intbuf[offset + 3] = (byte)v;
		v >>>= 8;
		intbuf[offset + 2] = (byte)v;
		v >>>= 8;
		intbuf[offset + 1] = (byte)v;
		v >>>= 8;
		intbuf[offset] = (byte)v;
	}

	private NB() {
		// Don't create instances of a static only utility.
	}
}
