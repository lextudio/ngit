/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;

/// <summary>Utility class for character functions on raw bytes</summary>
/// <remarks>Characters are assumed to be 8-bit US-ASCII.</remarks>
public class RawCharUtil {
	[Sharpen.JavaName("WHITESPACE")] private static readonly bool[] Whitespace;

	/// <summary>Determine if an 8-bit US-ASCII encoded character is represents whitespace</summary>
	/// <param name="c">the 8-bit US-ASCII encoded character</param>
	/// <returns>true if c represents a whitespace character in 8-bit US-ASCII</returns>
	public static bool IsWhitespace(byte c) {
		return Whitespace[c & 0xff];
	}

	/// <summary>
	/// Returns the new end point for the byte array passed in after trimming any
	/// trailing whitespace characters, as determined by the isWhitespace()
	/// function. start and end are assumed to be within the bounds of raw.
	/// </summary>
	/// <param name="raw">the byte array containing the portion to trim whitespace for</param>
	/// <param name="start">the start of the section of bytes</param>
	/// <param name="end">the end of the section of bytes</param>
	/// <returns>the new end point</returns>
	public static int TrimTrailingWhitespace(byte[] raw, int start, int end) {
		int ptr = end - 1;
		while (start <= ptr && IsWhitespace(raw[ptr])) {
			ptr--;
		}
		return ptr + 1;
	}

	/// <summary>
	/// Returns the new start point for the byte array passed in after trimming
	/// any leading whitespace characters, as determined by the isWhitespace()
	/// function. start and end are assumed to be within the bounds of raw.
	/// </summary>
	/// <param name="raw">the byte array containing the portion to trim whitespace for</param>
	/// <param name="start">the start of the section of bytes</param>
	/// <param name="end">the end of the section of bytes</param>
	/// <returns>the new start point</returns>
	public static int TrimLeadingWhitespace(byte[] raw, int start, int end) {
		while (start < end && IsWhitespace(raw[start])) {
			start++;
		}
		return start;
	}

	private RawCharUtil() {
		// This will never be called
	}

	static RawCharUtil() {
		Whitespace = new bool[256];
		{
			Whitespace['\r'] = true;
			Whitespace['\n'] = true;
			Whitespace['\t'] = true;
			Whitespace[' '] = true;
		}
	}
}
