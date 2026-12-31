/*
 * Copyright (C) 2011, 2013 Robin Rosenberg and others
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

/// <summary>
/// An OutputStream that expands LF to CRLF.
///
/// Existing CRLF are not expanded to CRCRLF, but retained as is.
///
/// A binary check on the first <see cref="RawText.GetBufferSize"/> bytes is
/// performed and in case of binary files, canonicalization is turned off (for
/// the complete file).
/// </summary>
public class AutoCRLFOutputStream : OutputStream {
	private readonly OutputStream @out;

	private int buf = -1;

	private byte[] binbuf = new byte[RawText.GetBufferSize()];

	private byte[] onebytebuf = new byte[1];

	private int binbufcnt = 0;

	private bool detectBinary;

	private bool isBinary;

	/// <summary>Constructor for AutoCRLFOutputStream.</summary>
	/// <param name="out">a <c>java.io.OutputStream</c> object.</param>
	public AutoCRLFOutputStream(OutputStream @out) : this(@out, true) {
	}

	/// <summary>Constructor for AutoCRLFOutputStream.</summary>
	/// <param name="out">a <c>java.io.OutputStream</c> object.</param>
	/// <param name="detectBinary">whether binaries should be detected</param>
	public AutoCRLFOutputStream(OutputStream @out, bool detectBinary) {
		// avoid to write single lines directly to FileOutputStream:
		this.@out = @out is BufferedOutputStream ? @out : new BufferedOutputStream(@out);
		this.detectBinary = detectBinary;
	}

	public override void Write(int b) {
		onebytebuf[0] = (byte)b;
		Write(onebytebuf, 0, 1);
	}

	public override void Write(byte[] b) {
		int overflow = Buffer(b, 0, b.Length);
		if (overflow > 0) {
			Write(b, b.Length - overflow, overflow);
		}
	}

	public override void Write(byte[] b, int startOff, int startLen) {
		int overflow = Buffer(b, startOff, startLen);
		if (overflow < 0) {
			return;
		}
		int off = startOff + startLen - overflow;
		int len = overflow;
		if (len == 0) {
			return;
		}
		int lastw = off;
		if (isBinary) {
			@out.Write(b, off, len);
			return;
		}
		for (int i = off; i < off + len; ++i) {
			byte c = b[i];
			switch (c) {
			case unchecked((byte)('\r')):
				buf = '\r';
				break;
			case unchecked((byte)('\n')):
				if (buf != '\r') {
					if (lastw < i) {
						@out.Write(b, lastw, i - lastw);
					}
					@out.Write('\r');
					lastw = i;
				}
				buf = -1;
				break;
			default:
				buf = -1;
				break;
			}
		}
		if (lastw < off + len) {
			@out.Write(b, lastw, off + len - lastw);
		}
		if (b[off + len - 1] == '\r') {
			buf = '\r';
		}
	}

	private int Buffer(byte[] b, int off, int len) {
		if (binbufcnt > binbuf.Length) {
			return len;
		}
		int copy = JavaMath.Min(binbuf.Length - binbufcnt, len);
		JavaSystem.Arraycopy(b, off, binbuf, binbufcnt, copy);
		binbufcnt += copy;
		int remaining = len - copy;
		if (remaining > 0) {
			DecideMode(false);
		}
		return remaining;
	}

	private void DecideMode(bool complete) {
		if (detectBinary) {
			isBinary = RawText.IsBinary(binbuf, binbufcnt, complete);
			if (!isBinary) {
				isBinary = RawText.IsCrLfText(binbuf, binbufcnt, complete);
			}
			detectBinary = false;
		}
		int cachedLen = binbufcnt;
		binbufcnt = binbuf.Length + 1;
		// full!
		Write(binbuf, 0, cachedLen);
	}

	public override void Flush() {
		if (binbufcnt <= binbuf.Length) {
			DecideMode(true);
		}
		buf = -1;
		@out.Flush();
	}

	public override void Close() {
		Flush();
		@out.Close();
	}
}
