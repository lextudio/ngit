/*
 * Copyright (C) 2021 Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>Base-85 encoder/decoder.</summary>
public sealed class Base85 {
	private static readonly byte[] ENCODE;

	private static readonly int[] DECODE;

	private Base85() {
		// No instantiation
	}

	/// <summary>
	/// Determines the length of the base-85 encoding for <c>rawLength</c>
	/// bytes.
	/// </summary>
	/// <param name="rawLength">number of bytes to encode</param>
	/// <returns>
	/// number of bytes needed for the base-85 encoding of
	///         <c>rawLength</c> bytes
	/// </returns>
	public static int EncodedLength(int rawLength) {
		return (rawLength + 3) / 4 * 5;
	}

	/// <summary>Encodes the given <c>data</c> in Base-85.</summary>
	/// <param name="data">to encode</param>
	/// <returns>encoded data</returns>
	public static byte[] Encode(byte[] data) {
		return Encode(data, 0, data.Length);
	}

	/// <summary>
	/// Encodes <c>length</c> bytes of <c>data</c> in Base-85, beginning at the
	/// <c>start</c> index.
	/// </summary>
	/// <param name="data">to encode</param>
	/// <param name="start">index of the first byte to encode</param>
	/// <param name="length">number of bytes to encode</param>
	/// <returns>encoded data</returns>
	public static byte[] Encode(byte[] data, int start, int length) {
		byte[] result = new byte[EncodedLength(length)];
		int end = start + length;
		int @in = start;
		int @out = 0;
		while (@in < end) {
			// Accumulate remaining bytes MSB first as a 32bit value
			long accumulator = ((long)(data[@in++] & 0xFF)) << 24;
			if (@in < end) {
				accumulator |= (data[@in++] & 0xFF) << 16;
				if (@in < end) {
					accumulator |= (data[@in++] & 0xFF) << 8;
					if (@in < end) {
						accumulator |= (data[@in++] & 0xFF);
					}
				}
			}
			// Write the 32bit value in base-85 encoding, also MSB first
			for (int i = 4; i >= 0; i--) {
				result[@out + i] = ENCODE[(int)(accumulator % 85)];
				accumulator /= 85;
			}
			@out += 5;
		}
		return result;
	}

	/// <summary>
	/// Decodes the Base-85 <c>encoded</c> data into a byte array of
	/// <c>expectedSize</c> bytes.
	/// </summary>
	/// <param name="encoded">Base-85 encoded data</param>
	/// <param name="expectedSize">of the result</param>
	/// <returns>the decoded bytes</returns>
	/// <exception cref="System.ArgumentException">
	/// if expectedSize doesn't match, the encoded data has a length
	///             that is not a multiple of 5, or there are invalid characters
	///             in the encoded data
	/// </exception>
	public static byte[] Decode(byte[] encoded, int expectedSize) {
		return Decode(encoded, 0, encoded.Length, expectedSize);
	}

	/// <summary>
	/// Decodes <c>length</c> bytes of Base-85 <c>encoded</c> data, beginning
	/// at the <c>start</c> index, into a byte array of <c>expectedSize</c>
	/// bytes.
	/// </summary>
	/// <param name="encoded">Base-85 encoded data</param>
	/// <param name="start">index at which the data to decode starts in <c>encoded</c></param>
	/// <param name="length">of the Base-85 encoded data</param>
	/// <param name="expectedSize">of the result</param>
	/// <returns>the decoded bytes</returns>
	/// <exception cref="System.ArgumentException">
	/// if expectedSize doesn't match, <c>length</c> is not a
	///             multiple of 5, or there are invalid characters in the encoded
	///             data
	/// </exception>
	public static byte[] Decode(byte[] encoded, int start, int length, int expectedSize) {
		if (length % 5 != 0) {
			throw new System.ArgumentException(JGitText.Get().base85length);
		}
		byte[] result = new byte[expectedSize];
		int end = start + length;
		int @in = start;
		int @out = 0;
		while (@in < end && @out < expectedSize) {
			// Accumulate 5 bytes, "MSB" first
			long accumulator = 0;
			for (int i = 4; i >= 0; i--) {
				int val = DECODE[encoded[@in++] & 0xFF];
				if (val < 0) {
					throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().base85invalidChar, Integer.ToHexString(encoded[@in - 1] & 0xFF)));
				}
				accumulator = accumulator * 85 + val;
			}
			if (accumulator > 0xFFFF_FFFFL) {
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().base85overflow, Long.ToHexString(accumulator)));
			}
			// Write remaining bytes, MSB first
			result[@out++] = (byte)(accumulator >>> 24);
			if (@out < expectedSize) {
				result[@out++] = (byte)(accumulator >>> 16);
				if (@out < expectedSize) {
					result[@out++] = (byte)(accumulator >>> 8);
					if (@out < expectedSize) {
						result[@out++] = (byte)accumulator;
					}
				}
			}
		}
		// Should have exhausted 'in' and filled 'out' completely
		if (@in < end) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().base85tooLong, Integer.ValueOf(expectedSize)));
		}
		if (@out < expectedSize) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().base85tooShort, Integer.ValueOf(expectedSize)));
		}
		return result;
	}

	static Base85() {
		ENCODE = ("0123456789" + "ABCDEFGHIJKLMNOPQRSTUVWXYZ" + "abcdefghijklmnopqrstuvwxyz" + "!#$%&()*+-;<=>?@^_`{|}~").GetBytes(StandardCharsets.US_ASCII);
		DECODE = new int[256];
		{
			Arrays.Fill(DECODE, -1);
			for (int i = 0; i < ENCODE.Length; i++) {
				DECODE[(sbyte)ENCODE[i]] = i;
			}
		}
	}
}
