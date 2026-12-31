/*
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2008-2021, Johannes E. Schindelin <johannes.schindelin@gmx.de> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Diff;

using Sharpen;
using BinaryBlobException = NGit.Errors.BinaryBlobException;
using IO = NGit.Util.IO;
using IntList = NGit.Util.IntList;
using LargeObjectException = NGit.Errors.LargeObjectException;
using ObjectLoader = NGit.ObjectLoader;
using RawParseUtils = NGit.Util.RawParseUtils;

/*
 * A Sequence supporting UNIX formatted text in byte[] format.
 * <p>
 * Elements of the sequence are the lines of the file, as delimited by the UNIX
 * newline character ('\n'). The file content is treated as 8 bit binary text,
 * with no assumptions or requirements on character encoding.
 * <p>
 * Note that the first line of the file is element 0, as defined by the Sequence
 * interface API. Traditionally in a text editor a patch file the first line is
 * line number 1. Callers may need to subtract 1 prior to invoking methods if
 * they are converting from "line number" to "element index".
 */
public class RawText : Sequence {
	/* A RawText of length 0 */
	public static readonly RawText EMPTY_TEXT = new RawText(new byte[0]);

	/*
	 * Default and minimum for {@link #BUFFER_SIZE}.
	 */
	private const int FIRST_FEW_BYTES = 8 * 1024;

	/*
	 * Number of bytes to check for heuristics in {@link #isBinary(byte[])}.
	 */
	private static readonly AtomicInteger BUFFER_SIZE = new AtomicInteger(FIRST_FEW_BYTES);

	/* The file content for this sequence. */
	protected internal readonly byte[] content;

	/* Map of line number to starting position within {@link #content}. */
	protected internal readonly IntList lines;

	/*
	 * Create a new sequence from an existing content byte array.
	 * <p>
	 * The entire array (indexes 0 through length-1) is used as the content.
	 *
	 * @param input
	 *            the content array. The object retains a reference to this
	 *            array, so it should be immutable.
	 */
	public RawText(byte[] input) : this(input, RawParseUtils.LineMap(input, 0, input.Length)) {
	}

	/*
	 * Create a new sequence from the existing content byte array and the line
	 * map indicating line boundaries.
	 *
	 * @param input
	 *            the content array. The object retains a reference to this
	 *            array, so it should be immutable.
	 * @param lineMap
	 *            an array with 1-based offsets for the start of each line.
	 *            The first and last entries should be {@link Integer#MIN_VALUE}
	 *            and an offset one past the end of the last line, respectively.
	 * @since 5.0
	 */
	public RawText(byte[] input, IntList lineMap) {
		content = input;
		lines = lineMap;
	}

	/*
	 * Create a new sequence from a file.
	 * <p>
	 * The entire file contents are used.
	 *
	 * @param file
	 *            the text file.
	 * @throws java.io.IOException
	 *             if Exceptions occur while reading the file
	 */
	public RawText(File file) : this(IO.ReadFully(file)) {
	}

	/*
	 * Get the raw content
	 *
	 * @return the raw, unprocessed content read.
	 * @since 4.11
	 */
	public virtual byte[] RawContent => content;

	/* @return total number of items in the sequence. */
	public override int Size() {
		// The line map is always 2 entries larger than the number of lines in
		// the file. Index 0 is padded out/unused. The last index is the total
		// length of the buffer, and acts as a sentinel.
		//
		return lines.Size() - 2;
	}

	/*
	 * Write a specific line to the output stream, without its trailing LF.
	 * <p>
	 * The specified line is copied as-is, with no character encoding
	 * translation performed.
	 * <p>
	 * If the specified line ends with an LF ('\n'), the LF is <b>not</b>
	 * copied. It is up to the caller to write the LF, if desired, between
	 * output lines.
	 *
	 * @param out
	 *            stream to copy the line data onto.
	 * @param i
	 *            index of the line to extract. Note this is 0-based, so line
	 *            number 1 is actually index 0.
	 * @throws java.io.IOException
	 *             the stream write operation failed.
	 */
	public virtual void WriteLine(OutputStream @out, int i) {
		int start = GetStart(i);
		int end = GetEnd(i);
		if (content[end - 1] == '\n') {
			end--;
		}
		@out.Write(content, start, end - start);
	}

	/*
	 * Determine if the file ends with a LF ('\n').
	 *
	 * @return true if the last line has an LF; false otherwise.
	 */
	public virtual bool IsMissingNewlineAtEnd {
		get {
			int end = lines.Get(lines.Size() - 1);
			if (end == 0) {
				return true;
			}
			return content[end - 1] != '\n';
		}
	}

	/*
	 * Get the text for a single line.
	 *
	 * @param i
	 *            index of the line to extract. Note this is 0-based, so line
	 *            number 1 is actually index 0.
	 * @return the text for the line, without a trailing LF.
	 */
	public virtual string GetString(int i) {
		return GetString(i, i + 1, true);
	}

	/*
	 * Get the raw text for a single line.
	 *
	 * @param i
	 *            index of the line to extract. Note this is 0-based, so line
	 *            number 1 is actually index 0.
	 * @return the text for the line, without a trailing LF, as a
	 *         {@link ByteBuffer} that is backed by a slice of the
	 *         {@link #getRawContent() raw content}, with the buffer's position
	 *         on the start of the line and the limit at the end.
	 * @since 5.12
	 */
	public virtual ByteBuffer GetRawString(int i) {
		int s = GetStart(i);
		int e = GetEnd(i);
		if (e > 0 && content[e - 1] == '\n') {
			e--;
		}
		return ByteBuffer.Wrap(content, s, e - s);
	}

	/*
	 * Get the text for a region of lines.
	 *
	 * @param begin
	 *            index of the first line to extract. Note this is 0-based, so
	 *            line number 1 is actually index 0.
	 * @param end
	 *            index of one past the last line to extract.
	 * @param dropLF
	 *            if true the trailing LF ('\n') of the last returned line is
	 *            dropped, if present.
	 * @return the text for lines {@code [begin, end)}.
	 */
	public virtual string GetString(int begin, int end, bool dropLF) {
		if (begin == end) {
			return "";
		}
		//$NON-NLS-1$
		int s = GetStart(begin);
		int e = GetEnd(end - 1);
		if (dropLF && content[e - 1] == '\n') {
			e--;
		}
		return Decode(s, e);
	}

	/*
	 * Decode a region of the text into a String.
	 *
	 * The default implementation of this method tries to guess the character
	 * set by considering UTF-8, the platform default, and falling back on
	 * ISO-8859-1 if neither of those can correctly decode the region given.
	 *
	 * @param start
	 *            first byte of the content to decode.
	 * @param end
	 *            one past the last byte of the content to decode.
	 * @return the region {@code [start, end)} decoded as a String.
	 */
	protected internal virtual string Decode(int start, int end) {
		return RawParseUtils.Decode(content, start, end);
	}

	private int GetStart(int i) {
		return lines.Get(i + 1);
	}

	private int GetEnd(int i) {
		return lines.Get(i + 2);
	}

	/*
	 * Obtains the buffer size to use for analyzing whether certain content is
	 * text or binary, or what line endings are used if it's text.
	 *
	 * @return the buffer size, by default {@link #FIRST_FEW_BYTES} bytes
	 * @since 6.0
	 */
	public static int GetBufferSize() {
		return BUFFER_SIZE.Get();
	}

	/*
	 * Sets the buffer size to use for analyzing whether certain content is text
	 * or binary, or what line endings are used if it's text. If the given
	 * {@code bufferSize} is smaller than {@link #FIRST_FEW_BYTES} set the
	 * buffer size to {@link #FIRST_FEW_BYTES}.
	 *
	 * @param bufferSize
	 *            Size to set
	 * @return the size actually set
	 * @since 6.0
	 */
	public static int SetBufferSize(int bufferSize) {
		int newSize = JavaMath.Max(FIRST_FEW_BYTES, bufferSize);
		return BUFFER_SIZE.UpdateAndGet(new IntUnaryOperatorLambda((curr) => newSize));
	}

	/*
	 * Determine heuristically whether the bytes contained in a stream
	 * represents binary (as opposed to text) content.
	 *
	 * Note: Do not further use this stream after having called this method! The
	 * stream may not be fully read and will be left at an unknown position
	 * after consuming an unknown number of bytes. The caller is responsible for
	 * closing the stream.
	 *
	 * @param raw
	 *            input stream containing the raw file content.
	 * @return true if raw is likely to be a binary file, false otherwise
	 * @throws java.io.IOException
	 *             if input stream could not be read
	 */
	public static bool IsBinary(InputStream raw) {
		byte[] buffer = new byte[GetBufferSize() + 1];
		int cnt = 0;
		while (cnt < buffer.Length) {
			int n = raw.Read(buffer, cnt, buffer.Length - cnt);
			if (n == -1) {
				break;
			}
			cnt += n;
		}
		return IsBinary(buffer, cnt, cnt < buffer.Length);
	}

	/*
	 * Determine heuristically whether a byte array represents binary (as
	 * opposed to text) content.
	 *
	 * @param raw
	 *            the raw file content.
	 * @return true if raw is likely to be a binary file, false otherwise
	 */
	public static bool IsBinary(byte[] raw) {
		return IsBinary(raw, raw.Length);
	}

	/*
	 * Determine heuristically whether a byte array represents binary (as
	 * opposed to text) content.
	 *
	 * @param raw
	 *            the raw file content.
	 * @param length
	 *            number of bytes in {@code raw} to evaluate. This should be
	 *            {@code raw.length} unless {@code raw} was over-allocated by
	 *            the caller.
	 * @return true if raw is likely to be a binary file, false otherwise
	 */
	public static bool IsBinary(byte[] raw, int length) {
		return IsBinary(raw, length, false);
	}

	/*
	 * Determine heuristically whether a byte array represents binary (as
	 * opposed to text) content.
	 *
	 * @param raw
	 *            the raw file content.
	 * @param length
	 *            number of bytes in {@code raw} to evaluate. This should be
	 *            {@code raw.length} unless {@code raw} was over-allocated by
	 *            the caller.
	 * @param complete
	 *            whether {@code raw} contains the whole data
	 * @return true if raw is likely to be a binary file, false otherwise
	 * @since 6.0
	 */
	public static bool IsBinary(byte[] raw, int length, bool complete) {
		// Similar heuristic as C Git. Differences:
		// - limited buffer size; may be only the beginning of a large blob
		// - no counting of printable vs. non-printable bytes < 0x20 and 0x7F
		int maxLength = GetBufferSize();
		bool isComplete = complete;
		if (length > maxLength) {
			// We restrict the length in all cases to getBufferSize() to get
			// predictable behavior. Sometimes we load streams, and sometimes we
			// have the full data in memory. With streams, we never look at more
			// than the first getBufferSize() bytes. If we looked at more when
			// we have the full data, different code paths in JGit might come to
			// different conclusions.
			length = maxLength;
			isComplete = false;
		}
		int ptr = -1;
		byte current;
		while (ptr < length - 2) {
			current = raw[++ptr];
			if (current == '\u0000' || (current == '\r' && raw[++ptr] != '\n')) {
				return true;
			}
		}
		if (ptr == length - 2) {
			// if '\r' be last, then if isComplete then return binary
			current = raw[++ptr];
			return current == '\u0000' || (current == '\r' && isComplete);
		}
		return false;
	}

	/*
	 * Determines from the last two bytes read from a source if it looks like
	 * binary content.
	 *
	 * @param curr
	 *            the last byte, read after {@code prev}
	 * @param prev
	 *            the previous byte, read before {@code last}
	 * @return {@code true} if either byte is NUL, or if prev is CR and curr is
	 *         not LF, {@code false} otherwise
	 * @since 6.0
	 */
	public static bool IsBinary(byte curr, byte prev) {
		return curr == '\u0000' || (curr != '\n' && prev == '\r') || prev == '\u0000';
	}

	/*
	 * Determine heuristically whether a byte array represents text content
	 * using CR-LF as line separator.
	 *
	 * @param raw
	 *            the raw file content.
	 * @return {@code true} if raw is likely to be CR-LF delimited text,
	 *         {@code false} otherwise
	 * @since 5.3
	 */
	public static bool IsCrLfText(byte[] raw) {
		return IsCrLfText(raw, raw.Length);
	}

	/*
	 * Determine heuristically whether the bytes contained in a stream represent
	 * text content using CR-LF as line separator.
	 *
	 * Note: Do not further use this stream after having called this method! The
	 * stream may not be fully read and will be left at an unknown position
	 * after consuming an unknown number of bytes. The caller is responsible for
	 * closing the stream.
	 *
	 * @param raw
	 *            input stream containing the raw file content.
	 * @return {@code true} if raw is likely to be CR-LF delimited text,
	 *         {@code false} otherwise
	 * @throws java.io.IOException
	 *             if input stream could not be read
	 * @since 5.3
	 */
	public static bool IsCrLfText(InputStream raw) {
		byte[] buffer = new byte[GetBufferSize()];
		int cnt = 0;
		while (cnt < buffer.Length) {
			int n = raw.Read(buffer, cnt, buffer.Length - cnt);
			if (n == -1) {
				break;
			}
			cnt += n;
		}
		return IsCrLfText(buffer, cnt);
	}

	/*
	 * Determine heuristically whether a byte array represents text content
	 * using CR-LF as line separator.
	 *
	 * @param raw
	 *            the raw file content.
	 * @param length
	 *            number of bytes in {@code raw} to evaluate.
	 * @return {@code true} if raw is likely to be CR-LF delimited text,
	 *         {@code false} otherwise
	 * @since 5.3
	 */
	public static bool IsCrLfText(byte[] raw, int length) {
		return IsCrLfText(raw, length, false);
	}

	/*
	 * Determine heuristically whether a byte array represents text content
	 * using CR-LF as line separator.
	 *
	 * @param raw
	 *            the raw file content.
	 * @param length
	 *            number of bytes in {@code raw} to evaluate.
	 * @return {@code true} if raw is likely to be CR-LF delimited text,
	 *         {@code false} otherwise
	 * @param complete
	 *            whether {@code raw} contains the whole data
	 * @since 6.0
	 */
	public static bool IsCrLfText(byte[] raw, int length, bool complete) {
		bool has_crlf = false;
		int ptr = -1;
		byte current;
		while (ptr < length - 2) {
			current = raw[++ptr];
			if (current == '\u0000') {
				return false;
			}
			if (current == '\r') {
				if (raw[++ptr] != '\n') {
					return false;
				}
				has_crlf = true;
			}
		}
		if (ptr == length - 2) {
			// if '\r' be last, then if isComplete then return binary
			current = raw[++ptr];
			if (current == '\u0000' || (current == '\r' && complete)) {
				return false;
			}
		}
		return has_crlf;
	}

	/*
	 * Get the line delimiter for the first line.
	 *
	 * @since 2.0
	 * @return the line delimiter or <code>null</code>
	 */
	public virtual string LineDelimiter {
		get {
			if (Size() == 0) {
				return null;
			}
			int e = GetEnd(0);
			if (content[e - 1] != '\n') {
				return null;
			}
			if (content.Length > 1 && e > 1 && content[e - 2] == '\r') {
				return "\r\n";
				//$NON-NLS-1$
			}
			return "\n";
			//$NON-NLS-1$
		}
	}

	/*
	 * Read a blob object into RawText, or throw BinaryBlobException if the blob
	 * is binary.
	 *
	 * @param ldr
	 *            the ObjectLoader for the blob
	 * @param threshold
	 *            if the blob is larger than this size, it is always assumed to
	 *            be binary.
	 * @since 4.10
	 * @return the RawText representing the blob.
	 * @throws org.eclipse.jgit.errors.BinaryBlobException
	 *             if the blob contains binary data.
	 * @throws java.io.IOException
	 *             if the input could not be read.
	 */
	public static RawText Load(ObjectLoader ldr, int threshold) {
		long sz = ldr.Size;
		if (sz > threshold) {
			throw new BinaryBlobException();
		}
		int bufferSize = GetBufferSize();
		if (sz <= bufferSize) {
			byte[] data = ldr.GetCachedBytes(bufferSize);
			if (IsBinary(data, data.Length, true)) {
				throw new BinaryBlobException();
			}
			return new RawText(data);
		}
		byte[] head = new byte[bufferSize];
		using (InputStream stream = ldr.OpenStream())
		{
			int off = 0;
			int left = head.Length;
			byte last = unchecked((byte)('x'));
			// Just something inconspicuous
			while (left > 0) {
				int n = stream.Read(head, off, left);
				if (n < 0) {
					throw new System.IO.EndOfStreamException();
				}
				left -= n;
				while (n > 0) {
					byte curr = head[off];
					if (IsBinary(curr, last)) {
						throw new BinaryBlobException();
					}
					last = curr;
					off++;
					n--;
				}
			}
			byte[] data;
			try {
				data = new byte[(int)sz];
			}
			catch (System.OutOfMemoryException e) {
				throw new LargeObjectException.OutOfMemory(e);
			}
			JavaSystem.Arraycopy(head, 0, data, 0, head.Length);
			IO.ReadFully(stream, data, off, (int)(sz - off));
			return new RawText(data, RawParseUtils.LineMapOrBinary(data, 0, (int)sz));
		}
	}
}
