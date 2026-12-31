/*
 * Copyright (C) 2020, Michael Dardis. and others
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

/// <summary>Encodes and decodes to and from hexadecimal notation.</summary>
public sealed class Hex {
	private static readonly char[] HEX = "0123456789abcdef".ToCharArray();

	//$NON-NLS-1$
	/// <summary>Defeats instantiation.</summary>
	private Hex() {
		// empty
	}

	/// <summary>
	/// Decode a hexadecimal string to a byte array.
	///
	/// Note this method validates that characters in the given string are valid
	/// as digits in a hex string.
	/// </summary>
	/// <param name="s">hexadecimal string</param>
	/// <returns>decoded array</returns>
	public static byte[] Decode(string s) {
		int len = s.Length;
		byte[] b = new byte[len / 2];
		for (int i = 0; i < len; i += 2) {
			int left = Character.Digit(s[i], 16);
			int right = Character.Digit(s[i + 1], 16);
			if (left == -1 || right == -1) {
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidHexString, s));
			}
			b[i / 2] = (byte)(left << 4 | right);
		}
		return b;
	}

	/// <summary>Encode a byte array to a hexadecimal string.</summary>
	/// <param name="b">byte array</param>
	/// <returns>hexadecimal string</returns>
	public static string ToHexString(byte[] b) {
		char[] c = new char[b.Length * 2];
		for (int i = 0; i < b.Length; i++) {
			int v = b[i] & 0xFF;
			c[i * 2] = HEX[v >>> 4];
			c[i * 2 + 1] = HEX[v & 0x0F];
		}
		return Strings.New(c);
	}
}
