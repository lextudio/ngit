/*
 * Copyright (C) 2010, 2013 Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Io;

using Sharpen;
using TemporaryBuffer = NGit.Util.TemporaryBuffer;

/// <summary>
/// Input stream that copies data read to another output stream.
///
/// This stream is primarily useful with a
/// <see cref="TemporaryBuffer"/>, where any data read or skipped
/// by the caller is also duplicated into the temporary buffer. Later the
/// temporary buffer can then be used instead of the original source stream.
///
/// During close this stream copies any remaining data from the source stream
/// into the destination stream.
/// </summary>
public class TeeInputStream : InputStream {
	private byte[] skipBuffer;

	private InputStream src;

	private OutputStream dst;

	/// <summary>Initialize a tee input stream.</summary>
	/// <param name="src">source stream to consume.</param>
	/// <param name="dst">
	/// destination to copy the source to as it is consumed. Typically
	///            this is a <see cref="TemporaryBuffer"/>.
	/// </param>
	public TeeInputStream(InputStream src, OutputStream dst) {
		this.src = src;
		this.dst = dst;
	}

	public override int Read() {
		byte[] b = SkipBuffer();
		int n = Read(b, 0, 1);
		return n == 1 ? b[0] & 0xff : -1;
	}

	public override long Skip(long count) {
		long skipped = 0;
		long cnt = count;
		byte[] b = SkipBuffer();
		while (0 < cnt) {
			int n = src.Read(b, 0, (int)JavaMath.Min(b.Length, cnt));
			if (n <= 0) {
				break;
			}
			dst.Write(b, 0, n);
			skipped += n;
			cnt -= n;
		}
		return skipped;
	}

	public override int Read(byte[] b, int off, int len) {
		if (len == 0) {
			return 0;
		}
		int n = src.Read(b, off, len);
		if (0 < n) {
			dst.Write(b, off, n);
		}
		return n;
	}

	public override void Close() {
		byte[] b = SkipBuffer();
		for (; ; ) {
			int n = src.Read(b);
			if (n <= 0) {
				break;
			}
			dst.Write(b, 0, n);
		}
		dst.Close();
		src.Close();
	}

	private byte[] SkipBuffer() {
		if (skipBuffer == null) {
			skipBuffer = new byte[2048];
		}
		return skipBuffer;
	}
}
