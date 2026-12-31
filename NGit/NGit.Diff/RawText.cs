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

/// <summary>A Sequence supporting UNIX formatted text in byte[] format.</summary>
/// <remarks>
/// <para>
/// Elements of the sequence are the lines of the file, as delimited by the UNIX
/// newline character ('\n'). The file content is treated as 8 bit binary text,
/// with no assumptions or requirements on character encoding.
/// </para><para>
/// Note that the first line of the file is element 0, as defined by the Sequence
/// interface API. Traditionally in a text editor a patch file the first line is
/// line number 1. Callers may need to subtract 1 prior to invoking methods if
/// they are converting from "line number" to "element index".</para>
/// </remarks>
public class RawText : Sequence {
	/// <summary>A RawText of length 0</summary>
	[Sharpen.JavaName("EMPTY_TEXT")] public static readonly RawText EmptyText = new RawText(new byte[0]);

	/// <summary>Default and minimum for <c>BUFFER_SIZE</c>.</summary>
	[Sharpen.JavaName("FIRST_FEW_BYTES")] private const int FirstFewBytes = 8 * 1024;

	/// <summary>Number of bytes to check for heuristics in <see cref="RawText.IsBinary"/>.</summary>
	[Sharpen.JavaName("BUFFER_SIZE")] private static readonly AtomicInteger BufferSize = new AtomicInteger(FirstFewBytes);

	/// <summary>The file content for this sequence.</summary>
	protected internal readonly byte[] content;

	/// <summary>Map of line number to starting position within <see cref="RawText.content"/>.</summary>
	protected internal readonly IntList lines;

	/// <summary>Create a new sequence from an existing content byte array.</summary>
	/// <param name="input">
	/// the content array. The object retains a reference to this
	///            array, so it should be immutable.
	/// </param>
	/// <remarks>The entire array (indexes 0 through length-1) is used as the content.</remarks>
	public RawText(byte[] input) : this(input, RawParseUtils.LineMap(input, 0, input.Length)) {
	}

	/// <summary>
	/// Create a new sequence from the existing content byte array and the line
	/// map indicating line boundaries.
	/// </summary>
	/// <param name="input">
	/// the content array. The object retains a reference to this
	///            array, so it should be immutable.
	/// </param>
	/// <param name="lineMap">
	/// an array with 1-based offsets for the start of each line.
	///            The first and last entries should be <c>Integer.MIN_VALUE</c>
	///            and an offset one past the end of the last line, respectively.
	/// </param>
	public RawText(byte[] input, IntList lineMap) {
		content = input;
		lines = lineMap;
	}

	/// <summary>Create a new sequence from a file.</summary>
	/// <param name="file">the text file.</param>
	/// <exception cref="System.IO.IOException">if Exceptions occur while reading the file</exception>
	/// <remarks>The entire file contents are used.</remarks>
	public RawText(File file) : this(IO.ReadFully(file)) {
	}

	/// <summary>Get the raw content</summary>
	/// <value>the raw, unprocessed content read.</value>
	public virtual byte[] RawContent => content;

	/// <returns>total number of items in the sequence.</returns>
	public override int Size() {
		// The line map is always 2 entries larger than the number of lines in
		// the file. Index 0 is padded out/unused. The last index is the total
		// length of the buffer, and acts as a sentinel.
		//
		return lines.Size() - 2;
	}

	/// <summary>Write a specific line to the output stream, without its trailing LF.</summary>
	/// <param name="out">stream to copy the line data onto.</param>
	/// <param name="i">
	/// index of the line to extract. Note this is 0-based, so line
	///            number 1 is actually index 0.
	/// </param>
	/// <exception cref="System.IO.IOException">the stream write operation failed.</exception>
	/// <remarks>
	/// <para>
	/// The specified line is copied as-is, with no character encoding
	/// translation performed.
	/// </para><para>
	/// If the specified line ends with an LF ('\n'), the LF is not
	/// copied. It is up to the caller to write the LF, if desired, between
	/// output lines.</para>
	/// </remarks>
	public virtual void WriteLine(OutputStream @out, int i) {
		int start = GetStart(i);
		int end = GetEnd(i);
		if (content[end - 1] == '\n') {
			end--;
		}
		@out.Write(content, start, end - start);
	}

	/// <summary>Determine if the file ends with a LF ('\n').</summary>
	/// <value>true if the last line has an LF; false otherwise.</value>
	public virtual bool IsMissingNewlineAtEnd {
		get {
			int end = lines.Get(lines.Size() - 1);
			if (end == 0) {
				return true;
			}
			return content[end - 1] != '\n';
		}
	}

	/// <summary>Get the text for a single line.</summary>
	/// <param name="i">
	/// index of the line to extract. Note this is 0-based, so line
	///            number 1 is actually index 0.
	/// </param>
	/// <returns>the text for the line, without a trailing LF.</returns>
	public virtual string GetString(int i) {
		return GetString(i, i + 1, true);
	}

	/// <summary>Get the raw text for a single line.</summary>
	/// <param name="i">
	/// index of the line to extract. Note this is 0-based, so line
	///            number 1 is actually index 0.
	/// </param>
	/// <returns>
	/// the text for the line, without a trailing LF, as a
	///         <c>ByteBuffer</c> that is backed by a slice of the
	///         <see cref="RawText.RawContent">raw content</see>, with the buffer's position
	///         on the start of the line and the limit at the end.
	/// </returns>
	public virtual ByteBuffer GetRawString(int i) {
		int s = GetStart(i);
		int e = GetEnd(i);
		if (e > 0 && content[e - 1] == '\n') {
			e--;
		}
		return ByteBuffer.Wrap(content, s, e - s);
	}

	/// <summary>Get the text for a region of lines.</summary>
	/// <param name="begin">
	/// index of the first line to extract. Note this is 0-based, so
	///            line number 1 is actually index 0.
	/// </param>
	/// <param name="end">index of one past the last line to extract.</param>
	/// <param name="dropLF">
	/// if true the trailing LF ('\n') of the last returned line is
	///            dropped, if present.
	/// </param>
	/// <returns>the text for lines <c>[begin, end)</c>.</returns>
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

	/// <summary>
	/// Decode a region of the text into a String.
	///
	/// The default implementation of this method tries to guess the character
	/// set by considering UTF-8, the platform default, and falling back on
	/// ISO-8859-1 if neither of those can correctly decode the region given.
	/// </summary>
	/// <param name="start">first byte of the content to decode.</param>
	/// <param name="end">one past the last byte of the content to decode.</param>
	/// <returns>the region <c>[start, end)</c> decoded as a String.</returns>
	protected internal virtual string Decode(int start, int end) {
		return RawParseUtils.Decode(content, start, end);
	}

	private int GetStart(int i) {
		return lines.Get(i + 1);
	}

	private int GetEnd(int i) {
		return lines.Get(i + 2);
	}

	/// <summary>
	/// Obtains the buffer size to use for analyzing whether certain content is
	/// text or binary, or what line endings are used if it's text.
	/// </summary>
	/// <returns>the buffer size, by default <c>FIRST_FEW_BYTES</c> bytes</returns>
	public static int GetBufferSize() {
		return BufferSize.Get();
	}

	/// <summary>
	/// Sets the buffer size to use for analyzing whether certain content is text
	/// or binary, or what line endings are used if it's text. If the given
	/// <c>bufferSize</c> is smaller than <c>FIRST_FEW_BYTES</c> set the
	/// buffer size to <c>FIRST_FEW_BYTES</c>.
	/// </summary>
	/// <param name="bufferSize">Size to set</param>
	/// <returns>the size actually set</returns>
	public static int SetBufferSize(int bufferSize) {
		int newSize = JavaMath.Max(FirstFewBytes, bufferSize);
		return BufferSize.UpdateAndGet(new IntUnaryOperatorLambda((curr) => newSize));
	}

	/// <summary>
	/// Determine heuristically whether the bytes contained in a stream
	/// represents binary (as opposed to text) content.
	///
	/// Note: Do not further use this stream after having called this method! The
	/// stream may not be fully read and will be left at an unknown position
	/// after consuming an unknown number of bytes. The caller is responsible for
	/// closing the stream.
	/// </summary>
	/// <param name="raw">input stream containing the raw file content.</param>
	/// <returns>true if raw is likely to be a binary file, false otherwise</returns>
	/// <exception cref="System.IO.IOException">if input stream could not be read</exception>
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

	/// <summary>
	/// Determine heuristically whether a byte array represents binary (as
	/// opposed to text) content.
	/// </summary>
	/// <param name="raw">the raw file content.</param>
	/// <returns>true if raw is likely to be a binary file, false otherwise</returns>
	public static bool IsBinary(byte[] raw) {
		return IsBinary(raw, raw.Length);
	}

	/// <summary>
	/// Determine heuristically whether a byte array represents binary (as
	/// opposed to text) content.
	/// </summary>
	/// <param name="raw">the raw file content.</param>
	/// <param name="length">
	/// number of bytes in <c>raw</c> to evaluate. This should be
	///            <c>raw.length</c> unless <c>raw</c> was over-allocated by
	///            the caller.
	/// </param>
	/// <returns>true if raw is likely to be a binary file, false otherwise</returns>
	public static bool IsBinary(byte[] raw, int length) {
		return IsBinary(raw, length, false);
	}

	/// <summary>
	/// Determine heuristically whether a byte array represents binary (as
	/// opposed to text) content.
	/// </summary>
	/// <param name="raw">the raw file content.</param>
	/// <param name="length">
	/// number of bytes in <c>raw</c> to evaluate. This should be
	///            <c>raw.length</c> unless <c>raw</c> was over-allocated by
	///            the caller.
	/// </param>
	/// <param name="complete">whether <c>raw</c> contains the whole data</param>
	/// <returns>true if raw is likely to be a binary file, false otherwise</returns>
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

	/// <summary>
	/// Determines from the last two bytes read from a source if it looks like
	/// binary content.
	/// </summary>
	/// <param name="curr">the last byte, read after <c>prev</c></param>
	/// <param name="prev">the previous byte, read before <c>last</c></param>
	/// <returns>
	/// <c>true</c> if either byte is NUL, or if prev is CR and curr is
	///         not LF, <c>false</c> otherwise
	/// </returns>
	public static bool IsBinary(byte curr, byte prev) {
		return curr == '\u0000' || (curr != '\n' && prev == '\r') || prev == '\u0000';
	}

	/// <summary>
	/// Determine heuristically whether a byte array represents text content
	/// using CR-LF as line separator.
	/// </summary>
	/// <param name="raw">the raw file content.</param>
	/// <returns>
	/// <c>true</c> if raw is likely to be CR-LF delimited text,
	///         <c>false</c> otherwise
	/// </returns>
	public static bool IsCrLfText(byte[] raw) {
		return IsCrLfText(raw, raw.Length);
	}

	/// <summary>
	/// Determine heuristically whether the bytes contained in a stream represent
	/// text content using CR-LF as line separator.
	///
	/// Note: Do not further use this stream after having called this method! The
	/// stream may not be fully read and will be left at an unknown position
	/// after consuming an unknown number of bytes. The caller is responsible for
	/// closing the stream.
	/// </summary>
	/// <param name="raw">input stream containing the raw file content.</param>
	/// <returns>
	/// <c>true</c> if raw is likely to be CR-LF delimited text,
	///         <c>false</c> otherwise
	/// </returns>
	/// <exception cref="System.IO.IOException">if input stream could not be read</exception>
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

	/// <summary>
	/// Determine heuristically whether a byte array represents text content
	/// using CR-LF as line separator.
	/// </summary>
	/// <param name="raw">the raw file content.</param>
	/// <param name="length">number of bytes in <c>raw</c> to evaluate.</param>
	/// <returns>
	/// <c>true</c> if raw is likely to be CR-LF delimited text,
	///         <c>false</c> otherwise
	/// </returns>
	public static bool IsCrLfText(byte[] raw, int length) {
		return IsCrLfText(raw, length, false);
	}

	/// <summary>
	/// Determine heuristically whether a byte array represents text content
	/// using CR-LF as line separator.
	/// </summary>
	/// <param name="raw">the raw file content.</param>
	/// <param name="length">number of bytes in <c>raw</c> to evaluate.</param>
	/// <returns>
	/// <c>true</c> if raw is likely to be CR-LF delimited text,
	///         <c>false</c> otherwise
	/// </returns>
	/// <param name="complete">whether <c>raw</c> contains the whole data</param>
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

	/// <summary>Get the line delimiter for the first line.</summary>
	/// <value>the line delimiter or <c>null</c></value>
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

	/// <summary>
	/// Read a blob object into RawText, or throw BinaryBlobException if the blob
	/// is binary.
	/// </summary>
	/// <param name="ldr">the ObjectLoader for the blob</param>
	/// <param name="threshold">
	/// if the blob is larger than this size, it is always assumed to
	///            be binary.
	/// </param>
	/// <returns>the RawText representing the blob.</returns>
	/// <exception cref="BinaryBlobException">if the blob contains binary data.</exception>
	/// <exception cref="System.IO.IOException">if the input could not be read.</exception>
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
