/*
 * Copyright (C) 2023, SAP SE and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Io;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>An <c>InputStream</c> backed by a <c>ByteBuffer</c>.</summary>
public class ByteBufferInputStream : InputStream {
	private ByteBuffer buf;

	/// <summary>Creates a <see cref="ByteBufferInputStream"/></summary>
	/// <param name="buf">the ByteBuffer backing the stream</param>
	public ByteBufferInputStream(ByteBuffer buf) {
		this.buf = buf;
	}

	public override int Read() {
		NullCheck();
		if (buf.HasRemaining()) {
			return buf.Get() & 0xFF;
		}
		return -1;
	}

	public override int Read(byte[] b) {
		NullCheck();
		return Read(b, 0, b.Length);
	}

	public override int Read(byte[] b, int off, int len) {
		NullCheck();
		Objects.CheckFromIndexSize(off, len, b.Length);
		if (len == 0) {
			return 0;
		}
		int length = JavaMath.Min(buf.Remaining(), len);
		if (length == 0) {
			return -1;
		}
		buf.Get(b, off, length);
		return length;
	}

	public override byte[] ReadAllBytes() {
		return ReadNBytes(buf.Remaining());
	}

	public override byte[] ReadNBytes(int len) {
		int l = JavaMath.Min(len, buf.Remaining());
		byte[] b = new byte[l];
		Read(b);
		return b;
	}

	public override int ReadNBytes(byte[] b, int off, int len) {
		return Read(b, off, len);
	}

	public override long Skip(long n) {
		NullCheck();
		if (n <= 0) {
			return 0;
		}
		// ByteBuffer index has type int
		int delta = n > Integer.MAX_VALUE ? buf.Remaining() : JavaMath.Min((int)n, buf.Remaining());
		buf.Position(buf.Position() + delta);
		return delta;
	}

	public override int Available() {
		NullCheck();
		return buf.Remaining();
	}

	public override void Close() {
		buf = null;
	}

	public override void Mark(int readlimit) {
		lock (this) {
			buf.Mark();
		}
	}

	public override void Reset() {
		lock (this) {
			try {
				buf.Reset();
			}
			catch (InvalidMarkException e) {
				throw new System.IO.IOException(Throwables.TextOf(e), e);
			}
		}
	}

	public override bool MarkSupported() {
		return true;
	}

	private void NullCheck() {
		if (buf == null) {
			throw new System.IO.IOException(JGitText.Get().inputStreamClosed);
		}
	}
}
