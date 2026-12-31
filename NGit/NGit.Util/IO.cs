/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2009, Robin Rosenberg <robin.rosenberg@dewire.com>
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
using JGitText = NGit.Internal.JGitText;
using SilentFileInputStream = NGit.Util.Io.SilentFileInputStream;

/// <summary>Input/Output utilities</summary>
// clashes with java.lang.IO, new in Java 25
public class IO {
	/// <summary>Read an entire local file into memory as a byte array.</summary>
	/// <param name="path">location of the file to read.</param>
	/// <returns>complete contents of the requested local file.</returns>
	/// <exception cref="System.IO.FileNotFoundException">the file does not exist.</exception>
	/// <exception cref="System.IO.IOException">the file exists, but its contents cannot be read.</exception>
	public static byte[] ReadFully(File path) {
		return ReadFully(path, Integer.MAX_VALUE);
	}

	/// <summary>Read at most limit bytes from the local file into memory as a byte array.</summary>
	/// <param name="path">location of the file to read.</param>
	/// <param name="limit">
	/// maximum number of bytes to read, if the file is larger than
	///            only the first limit number of bytes are returned
	/// </param>
	/// <returns>
	/// complete contents of the requested local file. If the contents
	///         exceeds the limit, then only the limit is returned.
	/// </returns>
	/// <exception cref="System.IO.FileNotFoundException">the file does not exist.</exception>
	/// <exception cref="System.IO.IOException">the file exists, but its contents cannot be read.</exception>
	public static byte[] ReadSome(File path, int limit) {
		using (SilentFileInputStream @in = new SilentFileInputStream(path))
		{
			return @in.ReadNBytes(limit);
		}
	}

	/// <summary>Read an entire local file into memory as a byte array.</summary>
	/// <param name="path">location of the file to read.</param>
	/// <param name="max">
	/// maximum number of bytes to read, if the file is larger than
	///            this limit an IOException is thrown.
	/// </param>
	/// <returns>complete contents of the requested local file.</returns>
	/// <exception cref="System.IO.FileNotFoundException">the file does not exist.</exception>
	/// <exception cref="System.IO.IOException">the file exists, but its contents cannot be read.</exception>
	public static byte[] ReadFully(File path, int max) {
		using (SilentFileInputStream @in = new SilentFileInputStream(path))
		{
			byte[] buf = @in.ReadNBytes(max);
			if (@in.Read() != -1) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().fileIsTooLarge, path));
			}
			return buf;
		}
	}

	/// <summary>
	/// Read an entire input stream into memory as a ByteBuffer.
	///
	/// Note: The stream is read to its end and is not usable after calling this
	/// method. The caller is responsible for closing the stream.
	/// </summary>
	/// <param name="in">input stream to be read.</param>
	/// <param name="sizeHint">
	/// a hint on the approximate number of bytes contained in the
	///            stream, used to allocate temporary buffers more efficiently
	/// </param>
	/// <returns>
	/// complete contents of the input stream. The ByteBuffer always has
	///         a writable backing array, with <c>position() == 0</c> and
	///         <c>limit()</c> equal to the actual length read. Callers may rely
	///         on obtaining the underlying array for efficient data access. If
	///         <c>sizeHint</c> was too large, the array may be over-allocated,
	///         resulting in <c>limit() &lt; array().length</c>.
	/// </returns>
	/// <exception cref="System.IO.IOException">there was an error reading from the stream.</exception>
	public static ByteBuffer ReadWholeStream(InputStream @in, int sizeHint) {
		return ByteBuffer.Wrap(@in.ReadAllBytes());
	}

	/// <summary>Read the entire byte array into memory, or throw an exception.</summary>
	/// <param name="fd">input stream to read the data from.</param>
	/// <param name="dst">buffer that must be fully populated, [off, off+len).</param>
	/// <param name="off">position within the buffer to start writing to.</param>
	/// <param name="len">number of bytes that must be read.</param>
	/// <exception cref="System.IO.EndOfStreamException">the stream ended before dst was fully populated.</exception>
	/// <exception cref="System.IO.IOException">there was an error reading from the stream.</exception>
	public static void ReadFully(InputStream fd, byte[] dst, int off, int len) {
		int read = fd.ReadNBytes(dst, off, len);
		if (read != len) {
			throw new System.IO.EndOfStreamException(JGitText.Get().shortReadOfBlock);
		}
	}

	/// <summary>
	/// Read from input until the entire byte array filled, or throw an exception
	/// if stream ends first.
	/// </summary>
	/// <param name="fd">input stream to read the data from.</param>
	/// <param name="dst">buffer that must be fully populated</param>
	/// <exception cref="System.IO.EndOfStreamException">the stream ended before dst was fully populated.</exception>
	/// <exception cref="System.IO.IOException">there was an error reading from the stream.</exception>
	public static void ReadFully(InputStream fd, byte[] dst) {
		ReadFully(fd, dst, 0, dst.Length);
	}

	/// <summary>Read as much of the array as possible from a channel.</summary>
	/// <param name="channel">channel to read data from.</param>
	/// <param name="dst">buffer that must be fully populated, [off, off+len).</param>
	/// <param name="off">position within the buffer to start writing to.</param>
	/// <param name="len">number of bytes that should be read.</param>
	/// <returns>number of bytes actually read.</returns>
	/// <exception cref="System.IO.IOException">there was an error reading from the channel.</exception>
	public static int Read(ReadableByteChannel channel, byte[] dst, int off, int len) {
		if (len == 0) {
			return 0;
		}
		int cnt = 0;
		while (0 < len) {
			int r = channel.Read(ByteBuffer.Wrap(dst, off, len));
			if (r <= 0) {
				break;
			}
			off += r;
			len -= r;
			cnt += r;
		}
		return cnt != 0 ? cnt : -1;
	}

	/// <summary>Read the entire byte array into memory, unless input is shorter</summary>
	/// <param name="fd">input stream to read the data from.</param>
	/// <param name="dst">buffer that must be fully populated, [off, off+len).</param>
	/// <param name="off">position within the buffer to start writing to.</param>
	/// <returns>number of bytes read</returns>
	/// <exception cref="System.IO.IOException">there was an error reading from the stream.</exception>
	public static int ReadFully(InputStream fd, byte[] dst, int off) {
		return fd.ReadNBytes(dst, off, dst.Length - off);
	}

	/// <summary>Skip an entire region of an input stream.</summary>
	/// <param name="fd">the stream to skip bytes from.</param>
	/// <param name="toSkip">total number of bytes to be discarded. Must be &gt;= 0.</param>
	/// <exception cref="System.IO.EndOfStreamException">
	/// the stream ended before the requested number of bytes were
	///             skipped.
	/// </exception>
	/// <exception cref="System.IO.IOException">there was an error reading from the stream.</exception>
	/// <remarks>
	/// The input stream's position is moved forward by the number of requested
	/// bytes, discarding them from the input. This method does not return until
	/// the exact number of bytes requested has been skipped.
	/// </remarks>
	public static void SkipFully(InputStream fd, long toSkip) {
		// same as fd.skipNBytes(toSkip) of JDK 12;
		while (toSkip > 0) {
			long r = fd.Skip(toSkip);
			if (r <= 0) {
				throw new System.IO.EndOfStreamException(JGitText.Get().shortSkipOfBlock);
			}
			toSkip -= r;
		}
	}

	/// <summary>Divides the given string into lines.</summary>
	/// <param name="s">the string to read</param>
	/// <returns>the string divided into lines</returns>
	public static List<string> ReadLines(string s) {
		List<string> l = new ArrayList<string>();
		StringBuilder sb = new StringBuilder();
		for (int i = 0; i < s.Length; i++) {
			char c = s[i];
			if (c == '\n') {
				l.Add(sb.ToString());
				sb.SetLength(0);
				continue;
			}
			if (c == '\r') {
				if (i + 1 < s.Length) {
					c = s[++i];
					l.Add(sb.ToString());
					sb.SetLength(0);
					if (c != '\n') {
						sb.Append(c);
					}
					continue;
				}
				// EOF
				l.Add(sb.ToString());
				break;
			}
			sb.Append(c);
		}
		l.Add(sb.ToString());
		return l;
	}

	/// <summary>Read the next line from a reader.</summary>
	/// <param name="in">the reader to read from.</param>
	/// <param name="sizeHint">hint for buffer sizing; 0 or negative for default.</param>
	/// <returns>
	/// the next line from the input, always ending in <c>\n</c> unless
	///         EOF was reached.
	/// </returns>
	/// <exception cref="System.IO.IOException">there was an error reading from the stream.</exception>
	/// <remarks>
	/// Like <c>java.io.BufferedReader.readLine()</c>, but only treats
	/// <c>\n</c> as end-of-line, and includes the trailing newline.
	/// </remarks>
	public static string ReadLine(Reader @in, int sizeHint) {
		if (@in.MarkSupported()) {
			if (sizeHint <= 0) {
				sizeHint = 1024;
			}
			StringBuilder sb = new StringBuilder(sizeHint);
			char[] buf = new char[sizeHint];
			while (true) {
				@in.Mark(sizeHint);
				int n = @in.Read(buf);
				if (n < 0) {
					@in.Reset();
					return sb.ToString();
				}
				for (int i = 0; i < n; i++) {
					if (buf[i] == '\n') {
						ResetAndSkipFully(@in, ++i);
						sb.Append(buf, 0, i);
						return sb.ToString();
					}
				}
				if (n > 0) {
					sb.Append(buf, 0, n);
				}
				ResetAndSkipFully(@in, n);
			}
		}
		StringBuilder buf_1 = sizeHint > 0 ? new StringBuilder(sizeHint) : new StringBuilder();
		int i_1;
		while ((i_1 = @in.Read()) != -1) {
			char c = (char)i_1;
			buf_1.Append(c);
			if (c == '\n') {
				break;
			}
		}
		return buf_1.ToString();
	}

	private static void ResetAndSkipFully(Reader fd, long toSkip) {
		fd.Reset();
		while (toSkip > 0) {
			long r = fd.Skip(toSkip);
			if (r <= 0) {
				throw new System.IO.EndOfStreamException(JGitText.Get().shortSkipOfBlock);
			}
			toSkip -= r;
		}
	}

	private IO() {
		// Don't create instances of a static only utility.
	}
}
