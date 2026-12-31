/*
 * Copyright (C) 2012, Robin Rosenberg
 * Copyright (C) 2010, 2013 Marc Strapetz <marc.strapetz@syntevo.com> and others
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
/// An InputStream that expands LF to CRLF.
///
/// Existing CRLF are not expanded to CRCRLF, but retained as is.
///
/// Optionally, a binary check on the first <see cref="RawText.GetBufferSize"/> bytes
/// is performed and in case of binary files, canonicalization is turned off (for
/// the complete file).
/// </summary>
public class AutoCRLFInputStream : InputStream {
	private readonly byte[] single = new byte[1];

	private readonly byte[] buf = new byte[RawText.GetBufferSize()];

	private readonly InputStream @in;

	private int cnt;

	private int ptr;

	private bool isBinary;

	private bool detectBinary;

	private byte last;

	/// <summary>Creates a new InputStream, wrapping the specified stream</summary>
	/// <param name="in">raw input stream</param>
	/// <param name="detectBinary">whether binaries should be detected</param>
	public AutoCRLFInputStream(InputStream @in, bool detectBinary) {
		this.@in = @in;
		this.detectBinary = detectBinary;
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
			if (isBinary || b != '\n') {
				// Logic for binary files ends here
				bs[i++] = last = b;
				continue;
			}
			if (b == '\n') {
				if (last == '\r') {
					bs[i++] = last = b;
					continue;
				}
				bs[i++] = last = unchecked((byte)('\r'));
				ptr--;
			}
			else {
				bs[i++] = last = b;
			}
		}
		int n = i == off ? -1 : i - off;
		if (n > 0) {
			last = bs[i - 1];
		}
		return n;
	}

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
			detectBinary = false;
		}
		ptr = 0;
		return true;
	}
}
