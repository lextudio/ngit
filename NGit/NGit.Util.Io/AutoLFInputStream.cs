/*
 * Copyright (C) 2010, 2013 Marc Strapetz <marc.strapetz@syntevo.com>
 * Copyright (C) 2015, 2020 Ivan Motsch <ivan.motsch@bsiag.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Io;

using Sharpen;
using RawText = NGit.Diff.RawText;

/// <summary>An InputStream that normalizes CRLF to LF.</summary>
/// <remarks>
/// <para>
/// Existing single CR are not changed to LF but are retained as is.
/// </para>
/// <para>
/// Optionally, a binary check on the first <see cref="RawText.GetBufferSize"/> bytes
/// is performed and in case of binary files, canonicalization is turned off (for
/// the complete file). If binary checking determines that the input is
/// CR/LF-delimited text and the stream has been created for checkout,
/// canonicalization is also turned off.
/// </para>
/// </remarks>
public class AutoLFInputStream : InputStream {
	// This is the former EolCanonicalizingInputStream with a new name in order
	// to have same naming for all LF / CRLF streams.
	/// <summary>
	/// Flags for controlling auto-detection of binary vs. text content (for
	/// text=auto).
	/// </summary>
	public class StreamFlag : Sharpen.Enum {
		/// <summary>
		/// Check the first 8kB for binary content and switch off
		/// canonicalization off for the whole file if so.
		/// </summary>
		[Sharpen.JavaName("DETECT_BINARY")] public static readonly StreamFlag DetectBinary = (StreamFlag)new StreamFlag().Init("DETECT_BINARY", 0);

		/// <summary>
		/// If <see cref="AutoLFInputStream.StreamFlag.DetectBinary"/> is set, throw an <see cref="AutoLFInputStream.IsBinaryException"/>
		/// if binary content is detected.
		/// </summary>
		[Sharpen.JavaName("ABORT_IF_BINARY")] public static readonly StreamFlag AbortIfBinary = (StreamFlag)new StreamFlag().Init("ABORT_IF_BINARY", 1);

		/// <summary>
		/// If <see cref="AutoLFInputStream.StreamFlag.DetectBinary"/> is set and content is found to be CR-LF
		/// delimited text, switch off canonicalization.
		/// </summary>
		[Sharpen.JavaName("FOR_CHECKOUT")] public static readonly StreamFlag ForCheckout = (StreamFlag)new StreamFlag().Init("FOR_CHECKOUT", 2);

		private static readonly StreamFlag[] values_ = { DetectBinary, AbortIfBinary, ForCheckout };

		public static StreamFlag[] Values() {
			return (StreamFlag[])values_.Clone();
		}

		public static StreamFlag ValueOf(string name) {
			return (StreamFlag)Sharpen.Enum.ValueOf(typeof(StreamFlag), name);
		}
	}

	private readonly byte[] single = new byte[1];

	private readonly byte[] buf = new byte[RawText.GetBufferSize()];

	private readonly InputStream @in;

	private int cnt;

	private int ptr;

	/// <summary>
	/// Set to <c>true</c> if no CR/LF processing is to be done: if the input is
	/// binary data, or CR/LF-delimited text and <see cref="AutoLFInputStream.StreamFlag.ForCheckout"/>
	/// was given.
	/// </summary>
	private bool passAsIs;

	/// <summary>Set to <c>true</c> if the input was detected to be binary data.</summary>
	private bool isBinary;

	private bool detectBinary;

	private readonly bool abortIfBinary;

	private readonly bool forCheckout;

	/// <summary>
	/// A special exception thrown when <see cref="AutoLFInputStream"/> is told to
	/// throw an exception when attempting to read a binary file. The exception
	/// may be thrown at any stage during reading.
	/// </summary>
	public class IsBinaryException : System.IO.IOException {
		internal IsBinaryException() {
		}
	}

	/// <summary>
	/// Factory method for creating an <see cref="AutoLFInputStream"/> with the
	/// specified <see cref="AutoLFInputStream.StreamFlag">flags</see>.
	/// </summary>
	/// <param name="in">raw input stream</param>
	/// <param name="flags"><see cref="AutoLFInputStream.StreamFlag"/>s controlling the stream behavior</param>
	/// <returns>a new <see cref="AutoLFInputStream"/></returns>
	public static AutoLFInputStream Create(InputStream @in, params AutoLFInputStream.StreamFlag[] flags) {
		if (flags == null) {
			return new AutoLFInputStream(@in, null);
		}
		EnumSet<AutoLFInputStream.StreamFlag> set = EnumSet.NoneOf<AutoLFInputStream.StreamFlag>(typeof(AutoLFInputStream.StreamFlag));
		set.AddAll(Arrays.AsList<AutoLFInputStream.StreamFlag>(flags));
		return new AutoLFInputStream(@in, set);
	}

	/// <summary>Creates a new InputStream, wrapping the specified stream.</summary>
	/// <param name="in">raw input stream</param>
	/// <param name="flags">
	/// <see cref="AutoLFInputStream.StreamFlag"/>s controlling the stream behavior;
	///            <c>null</c> is treated as an empty set
	/// </param>
	public AutoLFInputStream(InputStream @in, Set<AutoLFInputStream.StreamFlag> flags) {
		this.@in = @in;
		this.detectBinary = flags != null && flags.Contains(AutoLFInputStream.StreamFlag.DetectBinary);
		this.abortIfBinary = flags != null && flags.Contains(AutoLFInputStream.StreamFlag.AbortIfBinary);
		this.forCheckout = flags != null && flags.Contains(AutoLFInputStream.StreamFlag.ForCheckout);
	}

	public override int Read() {
		int read = Read(single, 0, 1);
		return read == 1 ? single[0] & 0xff : -1;
	}

	public override int Read(byte[] bs, int off, int len) {
		if (len == 0) {
			return 0;
		}
		if (cnt == -1) {
			return -1;
		}
		int i = off;
		int end = off + len;
		while (i < end) {
			if (ptr == cnt && !FillBuffer()) {
				break;
			}
			byte b = buf[ptr++];
			if (passAsIs || b != '\r') {
				// Logic for binary files ends here
				bs[i++] = b;
				continue;
			}
			if (ptr == cnt && !FillBuffer()) {
				bs[i++] = unchecked((byte)('\r'));
				break;
			}
			if (buf[ptr] == '\n') {
				bs[i++] = unchecked((byte)('\n'));
				ptr++;
			}
			else {
				bs[i++] = unchecked((byte)('\r'));
			}
		}
		return i == off ? -1 : i - off;
	}

	/// <summary>Whether the stream has detected as a binary so far.</summary>
	/// <value>true if the stream has detected as a binary so far.</value>
	public virtual bool IsBinary => isBinary;

	public override void Close() {
		@in.Close();
	}

	private bool FillBuffer() {
		cnt = 0;
		while (cnt < buf.Length) {
			int n = @in.Read(buf, cnt, buf.Length - cnt);
			if (n < 0) {
				break;
			}
			cnt += n;
		}
		if (cnt < 1) {
			cnt = -1;
			return false;
		}
		if (detectBinary) {
			isBinary = RawText.IsBinary(buf, cnt, cnt < buf.Length);
			passAsIs = isBinary;
			detectBinary = false;
			if (isBinary && abortIfBinary) {
				throw new AutoLFInputStream.IsBinaryException();
			}
			if (!passAsIs && forCheckout) {
				passAsIs = RawText.IsCrLfText(buf, cnt, cnt < buf.Length);
			}
		}
		ptr = 0;
		return true;
	}
}
