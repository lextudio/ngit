/*
 * Copyright (C) 2015, Ivan Motsch <ivan.motsch@bsiag.com>
 * Copyright (C) 2020, Thomas Wolf <thomas.wolf@paranor.ch> and others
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

/*
 * An OutputStream that reduces CRLF to LF.
 * <p>
 * Existing single CR are not changed to LF, but retained as is.
 * </p>
 * <p>
 * A binary check on the first {@link RawText#getBufferSize()} bytes is
 * performed and in case of binary files, canonicalization is turned off (for
 * the complete file). If the binary check determines that the input is not
 * binary but text with CR/LF, canonicalization is also turned off.
 * </p>
 *
 * @since 4.3
 */
public class AutoLFOutputStream : OutputStream {
	private readonly OutputStream @out;

	private int buf = -1;

	private byte[] binbuf = new byte[RawText.GetBufferSize()];

	private byte[] onebytebuf = new byte[1];

	private int binbufcnt = 0;

	private bool detectBinary;

	private bool isBinary;

	/*
	 * Constructor for AutoLFOutputStream.
	 *
	 * @param out
	 *            an {@link java.io.OutputStream} object.
	 */
	public AutoLFOutputStream(OutputStream @out) : this(@out, true) {
	}

	/*
	 * Constructor for AutoLFOutputStream.
	 *
	 * @param out
	 *            an {@link java.io.OutputStream} object.
	 * @param detectBinary
	 *            whether binaries should be detected
	 */
	public AutoLFOutputStream(OutputStream @out, bool detectBinary) {
		this.@out = @out;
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
		if (overflow <= 0) {
			return;
		}
		int off = startOff + startLen - overflow;
		int len = overflow;
		int lastw = off;
		if (isBinary) {
			@out.Write(b, off, len);
			return;
		}
		for (int i = off; i < off + len; ++i) {
			byte c = b[i];
			switch (c) {
			case unchecked((byte)('\r')):
				// skip write r but backlog r
				if (lastw < i) {
					@out.Write(b, lastw, i - lastw);
				}
				lastw = i + 1;
				buf = '\r';
				break;
			case unchecked((byte)('\n')):
				if (buf == '\r') {
					@out.Write('\n');
					lastw = i + 1;
					buf = -1;
				}
				else {
					if (lastw < i + 1) {
						@out.Write(b, lastw, i + 1 - lastw);
					}
					lastw = i + 1;
				}
				break;
			default:
				if (buf == '\r') {
					@out.Write('\r');
					lastw = i;
				}
				buf = -1;
				break;
			}
		}
		if (lastw < off + len) {
			@out.Write(b, lastw, off + len - lastw);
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
		@out.Flush();
	}

	public override void Close() {
		Flush();
		if (buf == '\r') {
			@out.Write(buf);
			buf = -1;
		}
		@out.Close();
	}
}
