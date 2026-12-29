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

/*
 * Handy utility functions to parse raw object contents.
 */
public sealed class RawParseUtils {
	private static readonly byte[] digits10;

	private static readonly byte[] digits16;

	private static readonly byte[] footerLineKeyChars;

	private static readonly Map<string, Charset> encodingAliases;

	/*
	 * Determine if b[ptr] matches src.
	 *
	 * @param b
	 *            the buffer to scan.
	 * @param ptr
	 *            first position within b, this should match src[0].
	 * @param src
	 *            the buffer to test for equality with b.
	 * @return ptr + src.length if b[ptr..src.length] == src; else -1.
	 */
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

	/*
	 * Format a base 10 numeric into a temporary buffer.
	 * <p>
	 * Formatting is performed backwards. The method starts at offset
	 * <code>o-1</code> and ends at <code>o-1-digits</code>, where
	 * <code>digits</code> is the number of positions necessary to store the
	 * base 10 value.
	 * <p>
	 * The argument and return values from this method make it easy to chain
	 * writing, for example:
	 * </p>
	 *
	 * <pre>
	 * final byte[] tmp = new byte[64];
	 * int ptr = tmp.length;
	 * tmp[--ptr] = '\n';
	 * ptr = RawParseUtils.formatBase10(tmp, ptr, 32);
	 * tmp[--ptr] = ' ';
	 * ptr = RawParseUtils.formatBase10(tmp, ptr, 18);
	 * tmp[--ptr] = 0;
	 * final String str = new String(tmp, ptr, tmp.length - ptr);
	 * </pre>
	 *
	 * @param b
	 *            buffer to write into.
	 * @param o
	 *            one offset past the location where writing will begin; writing
	 *            proceeds towards lower index values.
	 * @param value
	 *            the value to store.
	 * @return the new offset value <code>o</code>. This is the position of
	 *         the last byte written. Additional writing should start at one
	 *         position earlier.
	 */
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

	/*
	 * Parse a base 10 numeric from a sequence of ASCII digits into an int.
	 * <p>
	 * Digit sequences can begin with an optional run of spaces before the
	 * sequence, and may start with a '+' or a '-' to indicate sign position.
	 * Any other characters will cause the method to stop and return the current
	 * result to the caller.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position within buffer to start parsing digits at.
	 * @param ptrResult
	 *            optional location to return the new ptr value through. If null
	 *            the ptr value will be discarded.
	 * @return the value at this location; 0 if the location is not a valid
	 *         numeric.
	 */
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

	/*
	 * Parse a base 10 numeric from a sequence of ASCII digits into a long.
	 * <p>
	 * Digit sequences can begin with an optional run of spaces before the
	 * sequence, and may start with a '+' or a '-' to indicate sign position.
	 * Any other characters will cause the method to stop and return the current
	 * result to the caller.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position within buffer to start parsing digits at.
	 * @param ptrResult
	 *            optional location to return the new ptr value through. If null
	 *            the ptr value will be discarded.
	 * @return the value at this location; 0 if the location is not a valid
	 *         numeric.
	 */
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

	/*
	 * Parse 4 character base 16 (hex) formatted string to unsigned integer.
	 * <p>
	 * The number is read in network byte order, that is, most significant
	 * nybble first.
	 *
	 * @param bs
	 *            buffer to parse digits from; positions {@code [p, p+4)} will
	 *            be parsed.
	 * @param p
	 *            first position within the buffer to parse.
	 * @return the integer value.
	 * @throws java.lang.ArrayIndexOutOfBoundsException
	 *             if the string is not hex formatted.
	 */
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

	/*
	 * Parse 8 character base 16 (hex) formatted string to unsigned integer.
	 * <p>
	 * The number is read in network byte order, that is, most significant
	 * nybble first.
	 *
	 * @param bs
	 *            buffer to parse digits from; positions {@code [p, p+8)} will
	 *            be parsed.
	 * @param p
	 *            first position within the buffer to parse.
	 * @return the integer value.
	 * @throws java.lang.ArrayIndexOutOfBoundsException
	 *             if the string is not hex formatted.
	 */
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

	/*
	 * Parse 16 character base 16 (hex) formatted string to unsigned long.
	 * <p>
	 * The number is read in network byte order, that is, most significant
	 * nibble first.
	 *
	 * @param bs
	 *            buffer to parse digits from; positions {@code [p, p+16)} will
	 *            be parsed.
	 * @param p
	 *            first position within the buffer to parse.
	 * @return the integer value.
	 * @throws java.lang.ArrayIndexOutOfBoundsException
	 *             if the string is not hex formatted.
	 * @since 4.3
	 */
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

	/*
	 * Parse a single hex digit to its numeric value (0-15).
	 *
	 * @param digit
	 *            hex character to parse.
	 * @return numeric value, in the range 0-15.
	 * @throws java.lang.ArrayIndexOutOfBoundsException
	 *             if the input digit is not a valid hex digit.
	 */
	public static int ParseHexInt4(byte digit) {
		byte r = digits16[(sbyte)digit];
		if ((sbyte)r < 0) {
			throw new System.IndexOutOfRangeException();
		}
		return (sbyte)r;
	}

	/*
	 * Parse a Git style timezone string.
	 * <p>
	 * The sequence "-0315" will be parsed as the numeric value -195, as the
	 * lower two positions count minutes, not 100ths of an hour.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position within buffer to start parsing digits at.
	 * @return the timezone at this location, expressed in minutes.
	 */
	public static int ParseTimeZoneOffset(byte[] b, int ptr) {
		return ParseTimeZoneOffset(b, ptr, null);
	}

	/*
	 * Parse a Git style timezone string.
	 * <p>
	 * The sequence "-0315" will be parsed as the numeric value -195, as the
	 * lower two positions count minutes, not 100ths of an hour.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position within buffer to start parsing digits at.
	 * @param ptrResult
	 *            optional location to return the new ptr value through. If null
	 *            the ptr value will be discarded.
	 * @return the timezone at this location, expressed in minutes.
	 * @since 4.1
	 */
	public static int ParseTimeZoneOffset(byte[] b, int ptr, MutableInteger ptrResult) {
		int v = ParseBase10(b, ptr, ptrResult);
		int tzMins = v % 100;
		int tzHours = v / 100;
		return tzHours * 60 + tzMins;
	}

	/*
	 * Parse a Git style timezone string in [+-]hhmm format
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position within buffer to start parsing digits at.
	 * @param ptrResult
	 *            optional location to return the new ptr value through. If null
	 *            the ptr value will be discarded.
	 * @return the ZoneOffset represention of the timezone offset string.
	 *         Invalid offsets default to UTC.
	 */
	private static ZoneId ParseZoneOffset(byte[] b, int ptr, MutableInteger ptrResult) {
		int hhmm = ParseBase10(b, ptr, ptrResult);
		try {
			return ZoneOffset.OfHoursMinutes(hhmm / 100, hhmm % 100);
		}
		catch (DateTimeException e) {
			return ZoneOffset.UTC;
		}
	}

	/*
	 * Locate the first position after a given character.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position within buffer to start looking for chrA at.
	 * @param chrA
	 *            character to find.
	 * @return new position just after chrA.
	 */
	public static int Next(byte[] b, int ptr, char chrA) {
		int sz = b.Length;
		while (ptr < sz) {
			if ((sbyte)b[ptr++] == chrA) {
				return ptr;
			}
		}
		return ptr;
	}

	/*
	 * Locate the first position after the next LF.
	 * <p>
	 * This method stops on the first '\n' it finds.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position within buffer to start looking for LF at.
	 * @return new position just after the first LF found.
	 */
	public static int NextLF(byte[] b, int ptr) {
		return Next(b, ptr, '\n');
	}

	/*
	 * Locate the first position after either the given character or LF.
	 * <p>
	 * This method stops on the first match it finds from either chrA or '\n'.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position within buffer to start looking for chrA or LF at.
	 * @param chrA
	 *            character to find.
	 * @return new position just after the first chrA or LF to be found.
	 */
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

	/*
	 * Locate the first end of line after the given position, while treating
	 * following lines which are starting with spaces as part of the current
	 * line.
	 * <p>
	 * For example, {@code nextLfSkippingSplitLines(
	 * "row \n with space at beginning of a following line\nThe actual next line",
	 * 0)} will return the position of {@code "\nThe actual next line"}.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position within buffer to start looking for the next line.
	 * @return new position just after the line end of the last line-split. This
	 *         is either b.length, or the index of the current split-line's
	 *         terminating newline.
	 * @since 6.9
	 */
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

	/*
	 * Extract a part of a buffer as a header value, removing the single blanks
	 * at the front of continuation lines.
	 *
	 * @param b
	 *            buffer to extract the header from
	 * @param start
	 *            of the header value, see
	 *            {@link #headerStart(byte[], byte[], int)}
	 * @param end
	 *            of the header; see
	 *            {@link #nextLfSkippingSplitLines(byte[], int)}
	 * @return the header value, with blanks indicating continuation lines
	 *         stripped
	 * @since 6.9
	 */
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

	/*
	 * Locate the first end of header after the given position. Note that
	 * headers may be more than one line long.
	 * <p>
	 * Also note that there might be multiple headers. If you wish to find the
	 * last header's end - call this in a loop.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position within buffer to start looking for the header
	 *            (normally a new-line).
	 * @return new position just after the line end. This is either b.length, or
	 *         the index of the header's terminating newline.
	 * @since 5.1
	 * @deprecated use {{@link #nextLfSkippingSplitLines}} directly instead
	 */
	public static int HeaderEnd(byte[] b, int ptr) {
		return NextLfSkippingSplitLines(b, ptr);
	}

	/*
	 * Find the start of the contents of a given header.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param headerName
	 *            header to search for
	 * @param ptr
	 *            position within buffer to start looking for header at.
	 * @return new position at the start of the header's contents, -1 for
	 *         not found
	 * @since 5.1
	 */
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

	/*
	 * Returns whether the message starts with any known headers.
	 *
	 * @param b
	 *            buffer to scan.
	 * @return whether the message starts with any known headers
	 * @since 6.9
	 */
	public static bool HasAnyKnownHeaders(byte[] b) {
		return Match(b, 0, ObjectChecker.tree) != -1 || Match(b, 0, ObjectChecker.parent) != -1 || Match(b, 0, ObjectChecker.author) != -1 || Match(b, 0, ObjectChecker.committer) != -1 || Match(b, 0, ObjectChecker.encoding) != -1 || Match(b, 0, ObjectChecker.@object) != -1 || Match(b, 0, ObjectChecker.type) != -1 || Match(b, 0, ObjectChecker.tag) != -1 || Match(b, 0, ObjectChecker.tagger) != -1;
	}

	/*
	 * Locate the first position before a given character.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position within buffer to start looking for chrA at.
	 * @param chrA
	 *            character to find.
	 * @return new position just before chrA, -1 for not found
	 */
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

	/*
	 * Locate the first position before the previous LF.
	 * <p>
	 * This method stops on the first '\n' it finds.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position within buffer to start looking for LF at.
	 * @return new position just before the first LF found, -1 for not found
	 */
	public static int PrevLF(byte[] b, int ptr) {
		return Prev(b, ptr, '\n');
	}

	/*
	 * Locate the previous position before either the given character or LF.
	 * <p>
	 * This method stops on the first match it finds from either chrA or '\n'.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position within buffer to start looking for chrA or LF at.
	 * @param chrA
	 *            character to find.
	 * @return new position just before the first chrA or LF to be found, -1 for
	 *         not found
	 */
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

	/*
	 * Index the region between <code>[ptr, end)</code> to find line starts.
	 * <p>
	 * The returned list is 1 indexed. Index 0 contains
	 * {@link java.lang.Integer#MIN_VALUE} to pad the list out.
	 * <p>
	 * Using a 1 indexed list means that line numbers can be directly accessed
	 * from the list, so <code>list.get(1)</code> (aka get line 1) returns
	 * <code>ptr</code>.
	 * <p>
	 * The last element (index <code>map.size()-1</code>) always contains
	 * <code>end</code>.
	 *
	 * @param buf
	 *            buffer to scan.
	 * @param ptr
	 *            position within the buffer corresponding to the first byte of
	 *            line 1.
	 * @param end
	 *            1 past the end of the content within <code>buf</code>.
	 * @return a line map indicating the starting position of each line.
	 */
	public static IntList LineMap(byte[] buf, int ptr, int end) {
		IntList map = new IntList((end - ptr) / 36);
		map.FillTo(1, Integer.MIN_VALUE);
		for (; ptr < end; ptr = NextLF(buf, ptr)) {
			map.Add(ptr);
		}
		map.Add(end);
		return map;
	}

	/*
	 * Like {@link #lineMap(byte[], int, int)} but throw
	 * {@link BinaryBlobException} if a NUL byte is encountered.
	 *
	 * @param buf
	 *            buffer to scan.
	 * @param ptr
	 *            position within the buffer corresponding to the first byte of
	 *            line 1.
	 * @param end
	 *            1 past the end of the content within <code>buf</code>.
	 * @return a line map indicating the starting position of each line.
	 * @throws BinaryBlobException
	 *             if a NUL byte or a lone CR is found.
	 * @since 5.0
	 */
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

	/*
	 * Locate the "author " header line data.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position in buffer to start the scan at. Most callers should
	 *            pass 0 to ensure the scan starts from the beginning of the
	 *            commit buffer and does not accidentally look at message body.
	 * @return position just after the space in "author ", so the first
	 *         character of the author's name. If no author header can be
	 *         located -1 is returned.
	 */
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

	/*
	 * Locate the "committer " header line data.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position in buffer to start the scan at. Most callers should
	 *            pass 0 to ensure the scan starts from the beginning of the
	 *            commit buffer and does not accidentally look at message body.
	 * @return position just after the space in "committer ", so the first
	 *         character of the committer's name. If no committer header can be
	 *         located -1 is returned.
	 */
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

	/*
	 * Locate the "tagger " header line data.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position in buffer to start the scan at. Most callers should
	 *            pass 0 to ensure the scan starts from the beginning of the tag
	 *            buffer and does not accidentally look at message body.
	 * @return position just after the space in "tagger ", so the first
	 *         character of the tagger's name. If no tagger header can be
	 *         located -1 is returned.
	 */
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

	/*
	 * Locate the "encoding " header line.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position in buffer to start the scan at. Most callers should
	 *            pass 0 to ensure the scan starts from the beginning of the
	 *            buffer and does not accidentally look at the message body.
	 * @return position just after the space in "encoding ", so the first
	 *         character of the encoding's name. If no encoding header can be
	 *         located -1 is returned (and UTF-8 should be assumed).
	 */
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

	/*
	 * Parse the "encoding " header as a string.
	 * <p>
	 * Locates the "encoding " header (if present) and returns its value.
	 *
	 * @param b
	 *            buffer to scan.
	 * @return the encoding header as specified in the commit; null if the
	 *         header was not present and should be assumed.
	 * @since 4.2
	 */
	public static string ParseEncodingName(byte[] b) {
		int enc = Encoding(b, 0);
		if (enc < 0) {
			return null;
		}
		int lf = NextLF(b, enc);
		return Decode(StandardCharsets.UTF_8, b, enc, lf - 1);
	}

	/*
	 * Parse the "encoding " header into a character set reference.
	 * <p>
	 * Locates the "encoding " header (if present) by first calling
	 * {@link #encoding(byte[], int)} and then returns the proper character set
	 * to apply to this buffer to evaluate its contents as character data.
	 * <p>
	 * If no encoding header is present {@code UTF-8} is assumed.
	 *
	 * @param b
	 *            buffer to scan.
	 * @return the Java character set representation. Never null.
	 * @throws IllegalCharsetNameException
	 *             if the character set requested by the encoding header is
	 *             malformed and unsupportable.
	 * @throws UnsupportedCharsetException
	 *             if the JRE does not support the character set requested by
	 *             the encoding header.
	 */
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

	/*
	 * Parse the "encoding " header into a character set reference.
	 * <p>
	 * If unsuccessful, return UTF-8.
	 *
	 * @param buffer
	 *            buffer to scan.
	 * @return the Java character set representation. Never null. Default to
	 *         UTF-8.
	 * @see #parseEncoding(byte[])
	 * @since 6.7
	 */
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

	/*
	 * Parse a name string (e.g. author, committer, tagger) into a PersonIdent.
	 * <p>
	 * Leading spaces won't be trimmed from the string, i.e. will show up in the
	 * parsed name afterwards.
	 *
	 * @param in
	 *            the string to parse a name from.
	 * @return the parsed identity or null in case the identity could not be
	 *         parsed.
	 */
	public static PersonIdent ParsePersonIdent(string @in) {
		return ParsePersonIdent(Constants.Encode(@in), 0);
	}

	/*
	 * Parse a name line (e.g. author, committer, tagger) into a PersonIdent.
	 * <p>
	 * When passing in a value for <code>nameB</code> callers should use the
	 * return value of {@link #author(byte[], int)} or
	 * {@link #committer(byte[], int)}, as these methods provide the proper
	 * position within the buffer.
	 *
	 * @param raw
	 *            the buffer to parse character data from.
	 * @param nameB
	 *            first position of the identity information. This should be the
	 *            first position after the space which delimits the header field
	 *            name (e.g. "author" or "committer") from the rest of the
	 *            identity line.
	 * @return the parsed identity or null in case the identity could not be
	 *         parsed.
	 */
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

	/*
	 * Parse a name data (e.g. as within a reflog) into a PersonIdent.
	 * <p>
	 * When passing in a value for <code>nameB</code> callers should use the
	 * return value of {@link #author(byte[], int)} or
	 * {@link #committer(byte[], int)}, as these methods provide the proper
	 * position within the buffer.
	 *
	 * @param raw
	 *            the buffer to parse character data from.
	 * @param nameB
	 *            first position of the identity information. This should be the
	 *            first position after the space which delimits the header field
	 *            name (e.g. "author" or "committer") from the rest of the
	 *            identity line.
	 * @return the parsed identity. Never null.
	 */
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

	/*
	 * Locate the end of a footer line key string.
	 * <p>
	 * If the region at {@code raw[ptr]} matches {@code ^[A-Za-z0-9-]+:} (e.g.
	 * "Signed-off-by: A. U. Thor\n") then this method returns the position of
	 * the first ':'.
	 * <p>
	 * If the region at {@code raw[ptr]} does not match {@code ^[A-Za-z0-9-]+:}
	 * then this method returns -1.
	 *
	 * @param raw
	 *            buffer to scan.
	 * @param ptr
	 *            first position within raw to consider as a footer line key.
	 * @return position of the ':' which terminates the footer line key if this
	 *         is otherwise a valid footer line key; otherwise -1.
	 */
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

	/*
	 * Decode a buffer under UTF-8, if possible.
	 *
	 * If the byte stream cannot be decoded that way, the platform default is tried
	 * and if that too fails, the fail-safe ISO-8859-1 encoding is tried.
	 *
	 * @param buffer
	 *            buffer to pull raw bytes from.
	 * @return a string representation of the range <code>[start,end)</code>,
	 *         after decoding the region through the specified character set.
	 */
	public static string Decode(byte[] buffer) {
		return Decode(buffer, 0, buffer.Length);
	}

	/*
	 * Decode a buffer under UTF-8, if possible.
	 *
	 * If the byte stream cannot be decoded that way, the platform default is
	 * tried and if that too fails, the fail-safe ISO-8859-1 encoding is tried.
	 *
	 * @param buffer
	 *            buffer to pull raw bytes from.
	 * @param start
	 *            start position in buffer
	 * @param end
	 *            one position past the last location within the buffer to take
	 *            data from.
	 * @return a string representation of the range <code>[start,end)</code>,
	 *         after decoding the region through the specified character set.
	 */
	public static string Decode(byte[] buffer, int start, int end) {
		return Decode(StandardCharsets.UTF_8, buffer, start, end);
	}

	/*
	 * Decode a buffer under the specified character set if possible.
	 *
	 * If the byte stream cannot be decoded that way, the platform default is tried
	 * and if that too fails, the fail-safe ISO-8859-1 encoding is tried.
	 *
	 * @param cs
	 *            character set to use when decoding the buffer.
	 * @param buffer
	 *            buffer to pull raw bytes from.
	 * @return a string representation of the range <code>[start,end)</code>,
	 *         after decoding the region through the specified character set.
	 */
	public static string Decode(Charset cs, byte[] buffer) {
		return Decode(cs, buffer, 0, buffer.Length);
	}

	/*
	 * Decode a region of the buffer under the specified character set if possible.
	 *
	 * If the byte stream cannot be decoded that way, the platform default is tried
	 * and if that too fails, the fail-safe ISO-8859-1 encoding is tried.
	 *
	 * @param cs
	 *            character set to use when decoding the buffer.
	 * @param buffer
	 *            buffer to pull raw bytes from.
	 * @param start
	 *            first position within the buffer to take data from.
	 * @param end
	 *            one position past the last location within the buffer to take
	 *            data from.
	 * @return a string representation of the range <code>[start,end)</code>,
	 *         after decoding the region through the specified character set.
	 */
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

	/*
	 * Decode a region of the buffer under the specified character set if
	 * possible.
	 *
	 * If the byte stream cannot be decoded that way, the platform default is
	 * tried and if that too fails, an exception is thrown.
	 *
	 * @param cs
	 *            character set to use when decoding the buffer.
	 * @param buffer
	 *            buffer to pull raw bytes from.
	 * @param start
	 *            first position within the buffer to take data from.
	 * @param end
	 *            one position past the last location within the buffer to take
	 *            data from.
	 * @return a string representation of the range <code>[start,end)</code>,
	 *         after decoding the region through the specified character set.
	 * @throws java.nio.charset.CharacterCodingException
	 *             the input is not in any of the tested character sets.
	 */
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
		Charset defcs = SystemReader.GetInstance().GetDefaultCharset();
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

	/*
	 * Decode a region of the buffer under the ISO-8859-1 encoding.
	 *
	 * Each byte is treated as a single character in the 8859-1 character
	 * encoding, performing a raw binary-&gt;char conversion.
	 *
	 * @param buffer
	 *            buffer to pull raw bytes from.
	 * @param start
	 *            first position within the buffer to take data from.
	 * @param end
	 *            one position past the last location within the buffer to take
	 *            data from.
	 * @return a string representation of the range <code>[start,end)</code>.
	 */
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

	/*
	 * Locate the position of the commit message body.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position in buffer to start the scan at. Most callers should
	 *            pass 0 to ensure the scan starts from the beginning of the
	 *            commit buffer.
	 * @return position of the user's message buffer.
	 */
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

	/*
	 * Locate the position of the tag message body.
	 *
	 * @param b
	 *            buffer to scan.
	 * @param ptr
	 *            position in buffer to start the scan at. Most callers should
	 *            pass 0 to ensure the scan starts from the beginning of the tag
	 *            buffer.
	 * @return position of the user's message buffer.
	 */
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

	/*
	 * Locate the end of a paragraph.
	 * <p>
	 * A paragraph is ended by two consecutive LF bytes or CRLF pairs
	 *
	 * @param b
	 *            buffer to scan.
	 * @param start
	 *            position in buffer to start the scan at. Most callers will
	 *            want to pass the first position of the commit message (as
	 *            found by {@link #commitMessage(byte[], int)}.
	 * @return position of the LF at the end of the paragraph;
	 *         <code>b.length</code> if no paragraph end could be located.
	 */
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

	/*
	 * Get last index of {@code ch} in raw, trimming spaces.
	 *
	 * @param raw
	 *            buffer to scan.
	 * @param ch
	 *            character to find.
	 * @param pos
	 *            starting position.
	 * @return last index of {@code ch} in raw, trimming spaces.
	 * @since 4.1
	 */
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
