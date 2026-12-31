/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2006-2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using BinaryBlobException = NGit.Errors.BinaryBlobException;
using Constants = NGit.Constants;
using ObjectChecker = NGit.ObjectChecker;
using PersonIdent = NGit.PersonIdent;
using RawText = NGit.Diff.RawText;

/// <summary>Handy utility functions to parse raw object contents.</summary>
public sealed class RawParseUtils {
	private static readonly byte[] digits10;

	private static readonly byte[] digits16;

	private static readonly byte[] footerLineKeyChars;

	private static readonly Map<string, Charset> encodingAliases;

	/// <summary>Determine if b[ptr] matches src.</summary>
	/// <param name="b">the buffer to scan.</param>
	/// <param name="ptr">first position within b, this should match src[0].</param>
	/// <param name="src">the buffer to test for equality with b.</param>
	/// <returns>ptr + src.length if b[ptr..src.length] == src; else -1.</returns>
	public static int Match(byte[] b, int ptr, byte[] src) {
		if (ptr + src.Length > b.Length) {
			return -1;
		}
		for (int i = 0; i < src.Length; i++, ptr++) {
			if (b[ptr] != src[i]) {
				return -1;
			}
		}
		return ptr;
	}

	private static readonly byte[] base10byte;

	/// <summary>Format a base 10 numeric into a temporary buffer.</summary>
	/// <param name="b">buffer to write into.</param>
	/// <param name="o">
	/// one offset past the location where writing will begin; writing
	///            proceeds towards lower index values.
	/// </param>
	/// <param name="value">the value to store.</param>
	/// <returns>
	/// the new offset value <c>o</c>. This is the position of
	///         the last byte written. Additional writing should start at one
	///         position earlier.
	/// </returns>
	/// <remarks>
	/// <para>
	/// Formatting is performed backwards. The method starts at offset
	/// <c>o-1</c> and ends at <c>o-1-digits</c>, where
	/// <c>digits</c> is the number of positions necessary to store the
	/// base 10 value.
	/// </para><para>
	/// The argument and return values from this method make it easy to chain
	/// writing, for example:
	/// </para>
	///
	/// <code>
	/// final byte[] tmp = new byte[64];
	/// int ptr = tmp.length;
	/// tmp[--ptr] = '\n';
	/// ptr = RawParseUtils.formatBase10(tmp, ptr, 32);
	/// tmp[--ptr] = ' ';
	/// ptr = RawParseUtils.formatBase10(tmp, ptr, 18);
	/// tmp[--ptr] = 0;
	/// final String str = new String(tmp, ptr, tmp.length - ptr);
	/// </code>
	/// </remarks>
	public static int FormatBase10(byte[] b, int o, int value) {
		if (value == 0) {
			b[--o] = unchecked((byte)('0'));
			return o;
		}
		bool isneg = value < 0;
		if (isneg) {
			value = -value;
		}
		while (value != 0) {
			b[--o] = base10byte[value % 10];
			value /= 10;
		}
		if (isneg) {
			b[--o] = unchecked((byte)('-'));
		}
		return o;
	}

	/// <summary>Parse a base 10 numeric from a sequence of ASCII digits into an int.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">position within buffer to start parsing digits at.</param>
	/// <param name="ptrResult">
	/// optional location to return the new ptr value through. If null
	///            the ptr value will be discarded.
	/// </param>
	/// <returns>
	/// the value at this location; 0 if the location is not a valid
	///         numeric.
	/// </returns>
	/// <remarks>
	/// Digit sequences can begin with an optional run of spaces before the
	/// sequence, and may start with a '+' or a '-' to indicate sign position.
	/// Any other characters will cause the method to stop and return the current
	/// result to the caller.
	/// </remarks>
	public static int ParseBase10(byte[] b, int ptr, MutableInteger ptrResult) {
		int r = 0;
		int sign = 0;
		try {
			int sz = b.Length;
			while (ptr < sz && b[ptr] == ' ') {
				ptr++;
			}
			if (ptr >= sz) {
				return 0;
			}
			switch (b[ptr]) {
			case unchecked((byte)('-')):
				sign = -1;
				ptr++;
				break;
			case unchecked((byte)('+')):
				ptr++;
				break;
			}
			while (ptr < sz) {
				byte v = digits10[(sbyte)b[ptr]];
				if ((sbyte)v < 0) {
					break;
				}
				r = (r * 10) + (sbyte)v;
				ptr++;
			}
		}
		catch (System.IndexOutOfRangeException e) {
			// Not a valid digit.
		}
		if (ptrResult != null) {
			ptrResult.value = ptr;
		}
		return sign < 0 ? -r : r;
	}

	/// <summary>Parse a base 10 numeric from a sequence of ASCII digits into a long.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">position within buffer to start parsing digits at.</param>
	/// <param name="ptrResult">
	/// optional location to return the new ptr value through. If null
	///            the ptr value will be discarded.
	/// </param>
	/// <returns>
	/// the value at this location; 0 if the location is not a valid
	///         numeric.
	/// </returns>
	/// <remarks>
	/// Digit sequences can begin with an optional run of spaces before the
	/// sequence, and may start with a '+' or a '-' to indicate sign position.
	/// Any other characters will cause the method to stop and return the current
	/// result to the caller.
	/// </remarks>
	public static long ParseLongBase10(byte[] b, int ptr, MutableInteger ptrResult) {
		long r = 0;
		int sign = 0;
		try {
			int sz = b.Length;
			while (ptr < sz && b[ptr] == ' ') {
				ptr++;
			}
			if (ptr >= sz) {
				return 0;
			}
			switch (b[ptr]) {
			case unchecked((byte)('-')):
				sign = -1;
				ptr++;
				break;
			case unchecked((byte)('+')):
				ptr++;
				break;
			}
			while (ptr < sz) {
				byte v = digits10[(sbyte)b[ptr]];
				if ((sbyte)v < 0) {
					break;
				}
				r = (r * 10) + (sbyte)v;
				ptr++;
			}
		}
		catch (System.IndexOutOfRangeException e) {
			// Not a valid digit.
		}
		if (ptrResult != null) {
			ptrResult.value = ptr;
		}
		return sign < 0 ? -r : r;
	}

	/// <summary>Parse 4 character base 16 (hex) formatted string to unsigned integer.</summary>
	/// <param name="bs">
	/// buffer to parse digits from; positions <c>[p, p+4)</c> will
	///            be parsed.
	/// </param>
	/// <param name="p">first position within the buffer to parse.</param>
	/// <returns>the integer value.</returns>
	/// <remarks>
	/// <para>
	/// The number is read in network byte order, that is, most significant
	/// nybble first.</para><para>Throws <c>java.lang.ArrayIndexOutOfBoundsException</c> if the string is not hex formatted.</para>
	/// </remarks>
	public static int ParseHexInt16(byte[] bs, int p) {
		int r = (sbyte)digits16[(sbyte)bs[p]] << 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 1]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 2]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 3]];
		if (r < 0) {
			throw new System.IndexOutOfRangeException();
		}
		return r;
	}

	/// <summary>Parse 8 character base 16 (hex) formatted string to unsigned integer.</summary>
	/// <param name="bs">
	/// buffer to parse digits from; positions <c>[p, p+8)</c> will
	///            be parsed.
	/// </param>
	/// <param name="p">first position within the buffer to parse.</param>
	/// <returns>the integer value.</returns>
	/// <remarks>
	/// <para>
	/// The number is read in network byte order, that is, most significant
	/// nybble first.</para><para>Throws <c>java.lang.ArrayIndexOutOfBoundsException</c> if the string is not hex formatted.</para>
	/// </remarks>
	public static int ParseHexInt32(byte[] bs, int p) {
		int r = (sbyte)digits16[(sbyte)bs[p]] << 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 1]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 2]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 3]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 4]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 5]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 6]];
		int last = (sbyte)digits16[(sbyte)bs[p + 7]];
		if (r < 0 || last < 0) {
			throw new System.IndexOutOfRangeException();
		}
		return (r << 4) | last;
	}

	/// <summary>Parse 16 character base 16 (hex) formatted string to unsigned long.</summary>
	/// <param name="bs">
	/// buffer to parse digits from; positions <c>[p, p+16)</c> will
	///            be parsed.
	/// </param>
	/// <param name="p">first position within the buffer to parse.</param>
	/// <returns>the integer value.</returns>
	/// <remarks>
	/// <para>
	/// The number is read in network byte order, that is, most significant
	/// nibble first.</para><para>Throws <c>java.lang.ArrayIndexOutOfBoundsException</c> if the string is not hex formatted.</para>
	/// </remarks>
	public static long ParseHexInt64(byte[] bs, int p) {
		long r = (sbyte)digits16[(sbyte)bs[p]] << 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 1]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 2]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 3]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 4]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 5]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 6]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 7]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 8]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 9]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 10]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 11]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 12]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 13]];
		r <<= 4;
		r |= (sbyte)digits16[(sbyte)bs[p + 14]];
		int last = (sbyte)digits16[(sbyte)bs[p + 15]];
		if (r < 0 || last < 0) {
			throw new System.IndexOutOfRangeException();
		}
		return (r << 4) | last;
	}

	/// <summary>Parse a single hex digit to its numeric value (0-15).</summary>
	/// <param name="digit">hex character to parse.</param>
	/// <returns>numeric value, in the range 0-15.</returns>
	/// <remarks>
	/// Throws <c>java.lang.ArrayIndexOutOfBoundsException</c> if the input digit is not a valid hex digit.
	/// </remarks>
	public static int ParseHexInt4(byte digit) {
		byte r = digits16[(sbyte)digit];
		if ((sbyte)r < 0) {
			throw new System.IndexOutOfRangeException();
		}
		return (sbyte)r;
	}

	/// <summary>Parse a Git style timezone string.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">position within buffer to start parsing digits at.</param>
	/// <returns>the timezone at this location, expressed in minutes.</returns>
	/// <remarks>
	/// The sequence "-0315" will be parsed as the numeric value -195, as the
	/// lower two positions count minutes, not 100ths of an hour.
	/// </remarks>
	public static int ParseTimeZoneOffset(byte[] b, int ptr) {
		return ParseTimeZoneOffset(b, ptr, null);
	}

	/// <summary>Parse a Git style timezone string.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">position within buffer to start parsing digits at.</param>
	/// <param name="ptrResult">
	/// optional location to return the new ptr value through. If null
	///            the ptr value will be discarded.
	/// </param>
	/// <returns>the timezone at this location, expressed in minutes.</returns>
	/// <remarks>
	/// The sequence "-0315" will be parsed as the numeric value -195, as the
	/// lower two positions count minutes, not 100ths of an hour.
	/// </remarks>
	public static int ParseTimeZoneOffset(byte[] b, int ptr, MutableInteger ptrResult) {
		int v = ParseBase10(b, ptr, ptrResult);
		int tzMins = v % 100;
		int tzHours = v / 100;
		return tzHours * 60 + tzMins;
	}

	/// <summary>Parse a Git style timezone string in [+-]hhmm format</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">position within buffer to start parsing digits at.</param>
	/// <param name="ptrResult">
	/// optional location to return the new ptr value through. If null
	///            the ptr value will be discarded.
	/// </param>
	/// <returns>
	/// the ZoneOffset represention of the timezone offset string.
	///         Invalid offsets default to UTC.
	/// </returns>
	private static ZoneId ParseZoneOffset(byte[] b, int ptr, MutableInteger ptrResult) {
		int hhmm = ParseBase10(b, ptr, ptrResult);
		try {
			return ZoneOffset.OfHoursMinutes(hhmm / 100, hhmm % 100);
		}
		catch (DateTimeException e) {
			return ZoneOffset.UTC;
		}
	}

	/// <summary>Locate the first position after a given character.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">position within buffer to start looking for chrA at.</param>
	/// <param name="chrA">character to find.</param>
	/// <returns>new position just after chrA.</returns>
	public static int Next(byte[] b, int ptr, char chrA) {
		int sz = b.Length;
		while (ptr < sz) {
			if ((sbyte)b[ptr++] == chrA) {
				return ptr;
			}
		}
		return ptr;
	}

	/// <summary>Locate the first position after the next LF.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">position within buffer to start looking for LF at.</param>
	/// <returns>new position just after the first LF found.</returns>
	/// <remarks>This method stops on the first '\n' it finds.</remarks>
	public static int NextLF(byte[] b, int ptr) {
		return Next(b, ptr, '\n');
	}

	/// <summary>Locate the first position after either the given character or LF.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">position within buffer to start looking for chrA or LF at.</param>
	/// <param name="chrA">character to find.</param>
	/// <returns>new position just after the first chrA or LF to be found.</returns>
	/// <remarks>This method stops on the first match it finds from either chrA or '\n'.</remarks>
	public static int NextLF(byte[] b, int ptr, char chrA) {
		int sz = b.Length;
		while (ptr < sz) {
			byte c = b[ptr++];
			if ((sbyte)c == chrA || c == '\n') {
				return ptr;
			}
		}
		return ptr;
	}

	/// <summary>
	/// Locate the first end of line after the given position, while treating
	/// following lines which are starting with spaces as part of the current
	/// line.
	/// </summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">position within buffer to start looking for the next line.</param>
	/// <returns>
	/// new position just after the line end of the last line-split. This
	///         is either b.length, or the index of the current split-line's
	///         terminating newline.
	/// </returns>
	/// <remarks>
	/// For example, <c>nextLfSkippingSplitLines(
	/// "row \n with space at beginning of a following line\nThe actual next line",
	/// 0)</c> will return the position of <c>"\nThe actual next line"</c>.
	/// </remarks>
	public static int NextLfSkippingSplitLines(byte[] b, int ptr) {
		int sz = b.Length;
		while (ptr < sz) {
			byte c = b[ptr++];
			if (c == '\n' && (ptr == sz || b[ptr] != ' ')) {
				return ptr - 1;
			}
		}
		return ptr;
	}

	/// <summary>
	/// Extract a part of a buffer as a header value, removing the single blanks
	/// at the front of continuation lines.
	/// </summary>
	/// <param name="b">buffer to extract the header from</param>
	/// <param name="start">
	/// of the header value, see
	///            <see cref="RawParseUtils.HeaderStart"/>
	/// </param>
	/// <param name="end">
	/// of the header; see
	///            <see cref="RawParseUtils.NextLfSkippingSplitLines"/>
	/// </param>
	/// <returns>
	/// the header value, with blanks indicating continuation lines
	///         stripped
	/// </returns>
	public static byte[] HeaderValue(byte[] b, int start, int end) {
		byte[] data = new byte[end - start];
		int @out = 0;
		byte last = unchecked((byte)('\u0000'));
		for (int @in = start; @in < end; @in++) {
			byte ch = b[@in];
			if (ch != ' ' || last != '\n') {
				data[@out++] = ch;
			}
			last = ch;
		}
		if (@out == data.Length) {
			return data;
		}
		return Arrays.CopyOf(data, @out);
	}

	/// <summary>
	/// Locate the first end of header after the given position. Note that
	/// headers may be more than one line long.
	/// </summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">
	/// position within buffer to start looking for the header
	///            (normally a new-line).
	/// </param>
	/// <returns>
	/// new position just after the line end. This is either b.length, or
	///         the index of the header's terminating newline.
	/// </returns>
	/// <remarks>
	/// <para>
	/// Also note that there might be multiple headers. If you wish to find the
	/// last header's end - call this in a loop.</para><para>Deprecated. use {<see cref="RawParseUtils.NextLfSkippingSplitLines"/>} directly instead</para>
	/// </remarks>
	public static int HeaderEnd(byte[] b, int ptr) {
		return NextLfSkippingSplitLines(b, ptr);
	}

	/// <summary>Find the start of the contents of a given header.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="headerName">header to search for</param>
	/// <param name="ptr">position within buffer to start looking for header at.</param>
	/// <returns>
	/// new position at the start of the header's contents, -1 for
	///         not found
	/// </returns>
	public static int HeaderStart(byte[] headerName, byte[] b, int ptr) {
		// Start by advancing to just past a LF or buffer start
		if (ptr != 0) {
			ptr = NextLF(b, ptr - 1);
		}
		while (ptr < b.Length - (headerName.Length + 1)) {
			bool found = true;
			foreach (byte element in headerName) {
				if (element != b[ptr++]) {
					found = false;
					break;
				}
			}
			if (found && b[ptr++] == ' ') {
				return ptr;
			}
			ptr = NextLF(b, ptr);
		}
		return -1;
	}

	/// <summary>Returns whether the message starts with any known headers.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <returns>whether the message starts with any known headers</returns>
	public static bool HasAnyKnownHeaders(byte[] b) {
		return Match(b, 0, ObjectChecker.tree) != -1 || Match(b, 0, ObjectChecker.parent) != -1 || Match(b, 0, ObjectChecker.author) != -1 || Match(b, 0, ObjectChecker.committer) != -1 || Match(b, 0, ObjectChecker.encoding) != -1 || Match(b, 0, ObjectChecker.@object) != -1 || Match(b, 0, ObjectChecker.type) != -1 || Match(b, 0, ObjectChecker.tag) != -1 || Match(b, 0, ObjectChecker.tagger) != -1;
	}

	/// <summary>Locate the first position before a given character.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">position within buffer to start looking for chrA at.</param>
	/// <param name="chrA">character to find.</param>
	/// <returns>new position just before chrA, -1 for not found</returns>
	public static int Prev(byte[] b, int ptr, char chrA) {
		if (ptr == b.Length) {
			--ptr;
		}
		while (ptr >= 0) {
			if ((sbyte)b[ptr--] == chrA) {
				return ptr;
			}
		}
		return ptr;
	}

	/// <summary>Locate the first position before the previous LF.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">position within buffer to start looking for LF at.</param>
	/// <returns>new position just before the first LF found, -1 for not found</returns>
	/// <remarks>This method stops on the first '\n' it finds.</remarks>
	public static int PrevLF(byte[] b, int ptr) {
		return Prev(b, ptr, '\n');
	}

	/// <summary>Locate the previous position before either the given character or LF.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">position within buffer to start looking for chrA or LF at.</param>
	/// <param name="chrA">character to find.</param>
	/// <returns>
	/// new position just before the first chrA or LF to be found, -1 for
	///         not found
	/// </returns>
	/// <remarks>This method stops on the first match it finds from either chrA or '\n'.</remarks>
	public static int PrevLF(byte[] b, int ptr, char chrA) {
		if (ptr == b.Length) {
			--ptr;
		}
		while (ptr >= 0) {
			byte c = b[ptr--];
			if ((sbyte)c == chrA || c == '\n') {
				return ptr;
			}
		}
		return ptr;
	}

	/// <summary>Index the region between <c>[ptr, end)</c> to find line starts.</summary>
	/// <param name="buf">buffer to scan.</param>
	/// <param name="ptr">
	/// position within the buffer corresponding to the first byte of
	///            line 1.
	/// </param>
	/// <param name="end">1 past the end of the content within <c>buf</c>.</param>
	/// <returns>a line map indicating the starting position of each line.</returns>
	/// <remarks>
	/// <para>
	/// The returned list is 1 indexed. Index 0 contains
	/// <c>java.lang.Integer.MIN_VALUE</c> to pad the list out.
	/// </para><para>
	/// Using a 1 indexed list means that line numbers can be directly accessed
	/// from the list, so <c>list.get(1)</c> (aka get line 1) returns
	/// <c>ptr</c>.
	/// </para><para>
	/// The last element (index <c>map.size()-1</c>) always contains
	/// <c>end</c>.</para>
	/// </remarks>
	public static IntList LineMap(byte[] buf, int ptr, int end) {
		IntList map = new IntList((end - ptr) / 36);
		map.FillTo(1, Integer.MIN_VALUE);
		for (; ptr < end; ptr = NextLF(buf, ptr)) {
			map.Add(ptr);
		}
		map.Add(end);
		return map;
	}

	/// <summary>
	/// Like <see cref="RawParseUtils.LineMap"/> but throw
	/// <see cref="BinaryBlobException"/> if a NUL byte is encountered.
	/// </summary>
	/// <param name="buf">buffer to scan.</param>
	/// <param name="ptr">
	/// position within the buffer corresponding to the first byte of
	///            line 1.
	/// </param>
	/// <param name="end">1 past the end of the content within <c>buf</c>.</param>
	/// <returns>a line map indicating the starting position of each line.</returns>
	/// <exception cref="BinaryBlobException">if a NUL byte or a lone CR is found.</exception>
	public static IntList LineMapOrBinary(byte[] buf, int ptr, int end) {
		// Experimentally derived from multiple source repositories
		// the average number of bytes/line is 36. Its a rough guess
		// to initially size our map close to the target.
		IntList map = new IntList((end - ptr) / 36);
		map.Add(Integer.MIN_VALUE);
		byte last = unchecked((byte)('\n'));
		// Must be \n to add the initial ptr
		for (; ptr < end; ptr++) {
			if (last == '\n') {
				map.Add(ptr);
			}
			byte curr = buf[ptr];
			if (RawText.IsBinary(curr, last)) {
				throw new BinaryBlobException();
			}
			last = curr;
		}
		if (last == '\r') {
			// Counts as binary
			throw new BinaryBlobException();
		}
		map.Add(end);
		return map;
	}

	/// <summary>Locate the "author " header line data.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">
	/// position in buffer to start the scan at. Most callers should
	///            pass 0 to ensure the scan starts from the beginning of the
	///            commit buffer and does not accidentally look at message body.
	/// </param>
	/// <returns>
	/// position just after the space in "author ", so the first
	///         character of the author's name. If no author header can be
	///         located -1 is returned.
	/// </returns>
	public static int Author(byte[] b, int ptr) {
		int sz = b.Length;
		if (ptr == 0) {
			ptr += 46;
		}
		// skip the "tree ..." line.
		while (ptr < sz && b[ptr] == 'p') {
			ptr += 48;
		}
		// skip this parent.
		return Match(b, ptr, ObjectChecker.author);
	}

	/// <summary>Locate the "committer " header line data.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">
	/// position in buffer to start the scan at. Most callers should
	///            pass 0 to ensure the scan starts from the beginning of the
	///            commit buffer and does not accidentally look at message body.
	/// </param>
	/// <returns>
	/// position just after the space in "committer ", so the first
	///         character of the committer's name. If no committer header can be
	///         located -1 is returned.
	/// </returns>
	public static int Committer(byte[] b, int ptr) {
		int sz = b.Length;
		if (ptr == 0) {
			ptr += 46;
		}
		// skip the "tree ..." line.
		while (ptr < sz && b[ptr] == 'p') {
			ptr += 48;
		}
		// skip this parent.
		if (ptr < sz && b[ptr] == 'a') {
			ptr = NextLF(b, ptr);
		}
		return Match(b, ptr, ObjectChecker.committer);
	}

	/// <summary>Locate the "tagger " header line data.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">
	/// position in buffer to start the scan at. Most callers should
	///            pass 0 to ensure the scan starts from the beginning of the tag
	///            buffer and does not accidentally look at message body.
	/// </param>
	/// <returns>
	/// position just after the space in "tagger ", so the first
	///         character of the tagger's name. If no tagger header can be
	///         located -1 is returned.
	/// </returns>
	public static int Tagger(byte[] b, int ptr) {
		int sz = b.Length;
		if (ptr == 0) {
			ptr += 48;
		}
		// skip the "object ..." line.
		while (ptr < sz) {
			if (b[ptr] == '\n') {
				return -1;
			}
			int m = Match(b, ptr, ObjectChecker.tagger);
			if (m >= 0) {
				return m;
			}
			ptr = NextLF(b, ptr);
		}
		return -1;
	}

	/// <summary>Locate the "encoding " header line.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">
	/// position in buffer to start the scan at. Most callers should
	///            pass 0 to ensure the scan starts from the beginning of the
	///            buffer and does not accidentally look at the message body.
	/// </param>
	/// <returns>
	/// position just after the space in "encoding ", so the first
	///         character of the encoding's name. If no encoding header can be
	///         located -1 is returned (and UTF-8 should be assumed).
	/// </returns>
	public static int Encoding(byte[] b, int ptr) {
		int sz = b.Length;
		while (ptr < sz) {
			if (b[ptr] == '\n') {
				return -1;
			}
			if (b[ptr] == 'e') {
				break;
			}
			ptr = NextLF(b, ptr);
		}
		return Match(b, ptr, ObjectChecker.encoding);
	}

	/// <summary>Parse the "encoding " header as a string.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <returns>
	/// the encoding header as specified in the commit; null if the
	///         header was not present and should be assumed.
	/// </returns>
	/// <remarks>Locates the "encoding " header (if present) and returns its value.</remarks>
	public static string ParseEncodingName(byte[] b) {
		int enc = Encoding(b, 0);
		if (enc < 0) {
			return null;
		}
		int lf = NextLF(b, enc);
		return Decode(StandardCharsets.UTF_8, b, enc, lf - 1);
	}

	/// <summary>Parse the "encoding " header into a character set reference.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <returns>the Java character set representation. Never null.</returns>
	/// <remarks>
	/// <para>
	/// Locates the "encoding " header (if present) by first calling
	/// <see cref="RawParseUtils.Encoding"/> and then returns the proper character set
	/// to apply to this buffer to evaluate its contents as character data.
	/// </para><para>
	/// If no encoding header is present <c>UTF-8</c> is assumed.</para><para>Throws <c>IllegalCharsetNameException</c> if the character set requested by the encoding header is
	///             malformed and unsupportable.</para><para>Throws <c>UnsupportedCharsetException</c> if the JRE does not support the character set requested by
	///             the encoding header.</para>
	/// </remarks>
	public static Charset ParseEncoding(byte[] b) {
		string enc = ParseEncodingName(b);
		if (enc == null) {
			return StandardCharsets.UTF_8;
		}
		string name = enc.TrimAscii();
		try {
			return Charset.ForName(name);
		}
		catch (IllegalCharsetNameException badName) {
			Charset aliased = CharsetForAlias(name);
			if (aliased != null) {
				return aliased;
			}
			throw badName;
		}
		catch (UnsupportedCharsetException badName) {
			Charset aliased = CharsetForAlias(name);
			if (aliased != null) {
				return aliased;
			}
			throw badName;
		}
	}

	/// <summary>Parse the "encoding " header into a character set reference.</summary>
	/// <param name="buffer">buffer to scan.</param>
	/// <returns>
	/// the Java character set representation. Never null. Default to
	///         UTF-8.
	/// </returns>
	/// <seealso cref="RawParseUtils.ParseEncoding"/>
	/// <remarks>If unsuccessful, return UTF-8.</remarks>
	public static Charset GuessEncoding(byte[] buffer) {
		try {
			return ParseEncoding(buffer);
		}
		catch (IllegalCharsetNameException e) {
			return StandardCharsets.UTF_8;
		}
		catch (UnsupportedCharsetException e) {
			return StandardCharsets.UTF_8;
		}
	}

	/// <summary>Parse a name string (e.g. author, committer, tagger) into a PersonIdent.</summary>
	/// <param name="in">the string to parse a name from.</param>
	/// <returns>
	/// the parsed identity or null in case the identity could not be
	///         parsed.
	/// </returns>
	/// <remarks>
	/// Leading spaces won't be trimmed from the string, i.e. will show up in the
	/// parsed name afterwards.
	/// </remarks>
	public static PersonIdent ParsePersonIdent(string @in) {
		return ParsePersonIdent(Constants.Encode(@in), 0);
	}

	/// <summary>Parse a name line (e.g. author, committer, tagger) into a PersonIdent.</summary>
	/// <param name="raw">the buffer to parse character data from.</param>
	/// <param name="nameB">
	/// first position of the identity information. This should be the
	///            first position after the space which delimits the header field
	///            name (e.g. "author" or "committer") from the rest of the
	///            identity line.
	/// </param>
	/// <returns>
	/// the parsed identity or null in case the identity could not be
	///         parsed.
	/// </returns>
	/// <remarks>
	/// When passing in a value for <c>nameB</c> callers should use the
	/// return value of <see cref="RawParseUtils.Author"/> or
	/// <see cref="RawParseUtils.Committer"/>, as these methods provide the proper
	/// position within the buffer.
	/// </remarks>
	public static PersonIdent ParsePersonIdent(byte[] raw, int nameB) {
		Charset cs;
		try {
			cs = ParseEncoding(raw);
		}
		catch (IllegalCharsetNameException e) {
			// Assume UTF-8 for person identities, usually this is correct.
			// If not decode() will fall back to the ISO-8859-1 encoding.
			cs = StandardCharsets.UTF_8;
		}
		catch (UnsupportedCharsetException e) {
			// Assume UTF-8 for person identities, usually this is correct.
			// If not decode() will fall back to the ISO-8859-1 encoding.
			cs = StandardCharsets.UTF_8;
		}
		int emailB = NextLF(raw, nameB, '<');
		int emailE = NextLF(raw, emailB, '>');
		if (emailB >= raw.Length || raw[emailB] == '\n' || (emailE >= raw.Length - 1 && raw[emailE - 1] != '>')) {
			return null;
		}
		int nameEnd = emailB - 2 >= nameB && raw[emailB - 2] == ' ' ? emailB - 2 : emailB - 1;
		string name = Decode(cs, raw, nameB, nameEnd);
		string email = Decode(cs, raw, emailB, emailE - 1);
		// Start searching from end of line, as after first name-email pair,
		// another name-email pair may occur. We will ignore all kinds of
		// "junk" following the first email.
		//
		// We've to use (emailE - 1) for the case that raw[email] is LF,
		// otherwise we would run too far. "-2" is necessary to position
		// before the LF in case of LF termination resp. the penultimate
		// character if there is no trailing LF.
		int tzBegin = LastIndexOfTrim(raw, ' ', NextLF(raw, emailE - 1) - 2) + 1;
		if (tzBegin <= emailE) {
			// No time/zone, still valid
			return new PersonIdent(name, email, Instant.EPOCH, ZoneOffset.UTC);
		}
		int whenBegin = JavaMath.Max(emailE, LastIndexOfTrim(raw, ' ', tzBegin - 1) + 1);
		if (whenBegin >= tzBegin - 1) {
			// No time/zone, still valid
			return new PersonIdent(name, email, Instant.EPOCH, ZoneOffset.UTC);
		}
		long when = ParseLongBase10(raw, whenBegin, null);
		return new PersonIdent(name, email, Instant.OfEpochSecond(when), ParseZoneOffset(raw, tzBegin, null));
	}

	/// <summary>Parse a name data (e.g. as within a reflog) into a PersonIdent.</summary>
	/// <param name="raw">the buffer to parse character data from.</param>
	/// <param name="nameB">
	/// first position of the identity information. This should be the
	///            first position after the space which delimits the header field
	///            name (e.g. "author" or "committer") from the rest of the
	///            identity line.
	/// </param>
	/// <returns>the parsed identity. Never null.</returns>
	/// <remarks>
	/// When passing in a value for <c>nameB</c> callers should use the
	/// return value of <see cref="RawParseUtils.Author"/> or
	/// <see cref="RawParseUtils.Committer"/>, as these methods provide the proper
	/// position within the buffer.
	/// </remarks>
	public static PersonIdent ParsePersonIdentOnly(byte[] raw, int nameB) {
		int stop = NextLF(raw, nameB);
		int emailB = NextLF(raw, nameB, '<');
		int emailE = NextLF(raw, emailB, '>');
		string name;
		string email;
		if (emailE < stop) {
			email = Decode(raw, emailB, emailE - 1);
		}
		else {
			email = "invalid";
			//$NON-NLS-1$
		}
		if (emailB < stop) {
			name = Decode(raw, nameB, emailB - 2);
		}
		else {
			name = Decode(raw, nameB, stop);
		}
		MutableInteger ptrout = new MutableInteger();
		Instant when;
		ZoneId tz;
		if (emailE < stop) {
			when = Instant.OfEpochSecond(ParseLongBase10(raw, emailE + 1, ptrout));
			tz = ParseZoneOffset(raw, ptrout.value, null);
		}
		else {
			when = Instant.EPOCH;
			tz = ZoneOffset.UTC;
		}
		return new PersonIdent(name, email, when, tz);
	}

	/// <summary>Locate the end of a footer line key string.</summary>
	/// <param name="raw">buffer to scan.</param>
	/// <param name="ptr">first position within raw to consider as a footer line key.</param>
	/// <returns>
	/// position of the ':' which terminates the footer line key if this
	///         is otherwise a valid footer line key; otherwise -1.
	/// </returns>
	/// <remarks>
	/// <para>
	/// If the region at <c>raw[ptr]</c> matches <c>^[A-Za-z0-9-]+:</c> (e.g.
	/// "Signed-off-by: A. U. Thor\n") then this method returns the position of
	/// the first ':'.
	/// </para><para>
	/// If the region at <c>raw[ptr]</c> does not match <c>^[A-Za-z0-9-]+:</c>
	/// then this method returns -1.</para>
	/// </remarks>
	public static int EndOfFooterLineKey(byte[] raw, int ptr) {
		try {
			for (; ; ) {
				byte c = raw[ptr];
				if (footerLineKeyChars[(sbyte)c] == 0) {
					if (c == ':') {
						return ptr;
					}
					return -1;
				}
				ptr++;
			}
		}
		catch (System.IndexOutOfRangeException e) {
			return -1;
		}
	}

	/// <summary>
	/// Decode a buffer under UTF-8, if possible.
	///
	/// If the byte stream cannot be decoded that way, the platform default is tried
	/// and if that too fails, the fail-safe ISO-8859-1 encoding is tried.
	/// </summary>
	/// <param name="buffer">buffer to pull raw bytes from.</param>
	/// <returns>
	/// a string representation of the range <c>[start,end)</c>,
	///         after decoding the region through the specified character set.
	/// </returns>
	public static string Decode(byte[] buffer) {
		return Decode(buffer, 0, buffer.Length);
	}

	/// <summary>
	/// Decode a buffer under UTF-8, if possible.
	///
	/// If the byte stream cannot be decoded that way, the platform default is
	/// tried and if that too fails, the fail-safe ISO-8859-1 encoding is tried.
	/// </summary>
	/// <param name="buffer">buffer to pull raw bytes from.</param>
	/// <param name="start">start position in buffer</param>
	/// <param name="end">
	/// one position past the last location within the buffer to take
	///            data from.
	/// </param>
	/// <returns>
	/// a string representation of the range <c>[start,end)</c>,
	///         after decoding the region through the specified character set.
	/// </returns>
	public static string Decode(byte[] buffer, int start, int end) {
		return Decode(StandardCharsets.UTF_8, buffer, start, end);
	}

	/// <summary>
	/// Decode a buffer under the specified character set if possible.
	///
	/// If the byte stream cannot be decoded that way, the platform default is tried
	/// and if that too fails, the fail-safe ISO-8859-1 encoding is tried.
	/// </summary>
	/// <param name="cs">character set to use when decoding the buffer.</param>
	/// <param name="buffer">buffer to pull raw bytes from.</param>
	/// <returns>
	/// a string representation of the range <c>[start,end)</c>,
	///         after decoding the region through the specified character set.
	/// </returns>
	public static string Decode(Charset cs, byte[] buffer) {
		return Decode(cs, buffer, 0, buffer.Length);
	}

	/// <summary>
	/// Decode a region of the buffer under the specified character set if possible.
	///
	/// If the byte stream cannot be decoded that way, the platform default is tried
	/// and if that too fails, the fail-safe ISO-8859-1 encoding is tried.
	/// </summary>
	/// <param name="cs">character set to use when decoding the buffer.</param>
	/// <param name="buffer">buffer to pull raw bytes from.</param>
	/// <param name="start">first position within the buffer to take data from.</param>
	/// <param name="end">
	/// one position past the last location within the buffer to take
	///            data from.
	/// </param>
	/// <returns>
	/// a string representation of the range <c>[start,end)</c>,
	///         after decoding the region through the specified character set.
	/// </returns>
	public static string Decode(Charset cs, byte[] buffer, int start, int end) {
		try {
			return DecodeNoFallback(cs, buffer, start, end);
		}
		catch (CharacterCodingException e) {
			// Fall back to an ISO-8859-1 style encoding. At least all of
			// the bytes will be present in the output.
			//
			return ExtractBinaryString(buffer, start, end);
		}
	}

	/// <summary>
	/// Decode a region of the buffer under the specified character set if
	/// possible.
	///
	/// If the byte stream cannot be decoded that way, the platform default is
	/// tried and if that too fails, an exception is thrown.
	/// </summary>
	/// <param name="cs">character set to use when decoding the buffer.</param>
	/// <param name="buffer">buffer to pull raw bytes from.</param>
	/// <param name="start">first position within the buffer to take data from.</param>
	/// <param name="end">
	/// one position past the last location within the buffer to take
	///            data from.
	/// </param>
	/// <returns>
	/// a string representation of the range <c>[start,end)</c>,
	///         after decoding the region through the specified character set.
	/// </returns>
	/// <remarks>
	/// Throws <c>java.nio.charset.CharacterCodingException</c> the input is not in any of the tested character sets.
	/// </remarks>
	public static string DecodeNoFallback(Charset cs, byte[] buffer, int start, int end) {
		ByteBuffer b = ByteBuffer.Wrap(buffer, start, end - start);
		b.Mark();
		// Try our built-in favorite. The assumption here is that
		// decoding will fail if the data is not actually encoded
		// using that encoder.
		try {
			return Decode(b, StandardCharsets.UTF_8);
		}
		catch (CharacterCodingException e) {
			b.Reset();
		}
		if (!cs.Equals(StandardCharsets.UTF_8)) {
			// Try the suggested encoding, it might be right since it was
			// provided by the caller.
			try {
				return Decode(b, cs);
			}
			catch (CharacterCodingException e) {
				b.Reset();
			}
		}
		// Try the default character set. A small group of people
		// might actually use the same (or very similar) locale.
		Charset defcs = SystemReader.GetInstance().DefaultCharset;
		if (!defcs.Equals(cs) && !defcs.Equals(StandardCharsets.UTF_8)) {
			try {
				return Decode(b, defcs);
			}
			catch (CharacterCodingException e) {
				b.Reset();
			}
		}
		throw new CharacterCodingException();
	}

	/// <summary>
	/// Decode a region of the buffer under the ISO-8859-1 encoding.
	///
	/// Each byte is treated as a single character in the 8859-1 character
	/// encoding, performing a raw binary-&gt;char conversion.
	/// </summary>
	/// <param name="buffer">buffer to pull raw bytes from.</param>
	/// <param name="start">first position within the buffer to take data from.</param>
	/// <param name="end">
	/// one position past the last location within the buffer to take
	///            data from.
	/// </param>
	/// <returns>a string representation of the range <c>[start,end)</c>.</returns>
	public static string ExtractBinaryString(byte[] buffer, int start, int end) {
		StringBuilder r = new StringBuilder(end - start);
		for (int i = start; i < end; i++) {
			r.Append((char)(buffer[i] & 0xff));
		}
		return r.ToString();
	}

	private static string Decode(ByteBuffer b, Charset charset) {
		CharsetDecoder d = charset.NewDecoder();
		d.OnMalformedInput(CodingErrorAction.REPORT);
		d.OnUnmappableCharacter(CodingErrorAction.REPORT);
		return d.Decode(b).ToString();
	}

	/// <summary>Locate the position of the commit message body.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">
	/// position in buffer to start the scan at. Most callers should
	///            pass 0 to ensure the scan starts from the beginning of the
	///            commit buffer.
	/// </param>
	/// <returns>position of the user's message buffer.</returns>
	public static int CommitMessage(byte[] b, int ptr) {
		int sz = b.Length;
		if (ptr == 0) {
			ptr += 46;
		}
		// skip the "tree ..." line.
		while (ptr < sz && b[ptr] == 'p') {
			ptr += 48;
		}
		// skip this parent.
		// Skip any remaining header lines, ignoring what their actual
		// header line type is. This is identical to the logic for a tag.
		//
		return TagMessage(b, ptr);
	}

	/// <summary>Locate the position of the tag message body.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="ptr">
	/// position in buffer to start the scan at. Most callers should
	///            pass 0 to ensure the scan starts from the beginning of the tag
	///            buffer.
	/// </param>
	/// <returns>position of the user's message buffer.</returns>
	public static int TagMessage(byte[] b, int ptr) {
		int sz = b.Length;
		if (ptr == 0) {
			ptr += 48;
		}
		// skip the "object ..." line.
		// Assume the rest of the current paragraph is all headers.
		while (ptr < sz && b[ptr] != '\n') {
			ptr = NextLF(b, ptr);
		}
		if (ptr < sz && b[ptr] == '\n') {
			return ptr + 1;
		}
		return -1;
	}

	/// <summary>Locate the end of a paragraph.</summary>
	/// <param name="b">buffer to scan.</param>
	/// <param name="start">
	/// position in buffer to start the scan at. Most callers will
	///            want to pass the first position of the commit message (as
	///            found by <see cref="RawParseUtils.CommitMessage"/>.
	/// </param>
	/// <returns>
	/// position of the LF at the end of the paragraph;
	///         <c>b.length</c> if no paragraph end could be located.
	/// </returns>
	/// <remarks>A paragraph is ended by two consecutive LF bytes or CRLF pairs</remarks>
	public static int EndOfParagraph(byte[] b, int start) {
		int ptr = start;
		int sz = b.Length;
		while (ptr < sz && (b[ptr] != '\n' && b[ptr] != '\r')) {
			ptr = NextLF(b, ptr);
		}
		if (ptr > start && b[ptr - 1] == '\n') {
			ptr--;
		}
		if (ptr > start && b[ptr - 1] == '\r') {
			ptr--;
		}
		return ptr;
	}

	/// <summary>Get last index of <c>ch</c> in raw, trimming spaces.</summary>
	/// <param name="raw">buffer to scan.</param>
	/// <param name="ch">character to find.</param>
	/// <param name="pos">starting position.</param>
	/// <returns>last index of <c>ch</c> in raw, trimming spaces.</returns>
	public static int LastIndexOfTrim(byte[] raw, char ch, int pos) {
		while (pos >= 0 && raw[pos] == ' ') {
			pos--;
		}
		while (pos >= 0 && (sbyte)raw[pos] != ch) {
			pos--;
		}
		return pos;
	}

	private static Charset CharsetForAlias(string name) {
		return encodingAliases.Get(StringUtils.ToLowerCase(name));
	}

	private RawParseUtils() {
		// Don't create instances of a static only utility.
	}

	static RawParseUtils() {
		{
			encodingAliases = new HashMap<string, Charset>();
			encodingAliases.Put("latin-1", StandardCharsets.ISO_8859_1);
			//$NON-NLS-1$
			encodingAliases.Put("iso-latin-1", StandardCharsets.ISO_8859_1);
			//$NON-NLS-1$
			digits10 = new byte['9' + 1];
			Arrays.Fill(digits10, unchecked((byte)(-1)));
			for (char i = '0'; i <= '9'; i++) {
				digits10[i] = (byte)(i - '0');
			}
			digits16 = new byte['f' + 1];
			Arrays.Fill(digits16, unchecked((byte)(-1)));
			for (char i = '0'; i <= '9'; i++) {
				digits16[i] = (byte)(i - '0');
			}
			for (char i = 'a'; i <= 'f'; i++) {
				digits16[i] = (byte)((i - 'a') + 10);
			}
			for (char i = 'A'; i <= 'F'; i++) {
				digits16[i] = (byte)((i - 'A') + 10);
			}
			footerLineKeyChars = new byte['z' + 1];
			footerLineKeyChars['-'] = 1;
			for (char i = '0'; i <= '9'; i++) {
				footerLineKeyChars[i] = 1;
			}
			for (char i = 'A'; i <= 'Z'; i++) {
				footerLineKeyChars[i] = 1;
			}
			for (char i = 'a'; i <= 'z'; i++) {
				footerLineKeyChars[i] = 1;
			}
		}
		base10byte = new byte[] { unchecked((byte)('0')), unchecked((byte)('1')), unchecked((byte)('2')), unchecked((byte)('3')), unchecked((byte)('4')), unchecked((byte)('5')), unchecked((byte)('6')), unchecked((byte)('7')), unchecked((byte)('8')), unchecked((byte)('9')) };
	}
}
