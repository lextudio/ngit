/*
 * Copyright (C) 2007 The Guava Authors
 * Copyright (C) 2014, Sasa Zivkov <sasa.zivkov@sap.com>, SAP AG and others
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

/// <summary>
/// Wraps a <c>java.io.InputStream</c>, limiting the number of bytes which can
/// be read.
///
/// This class was copied and modifed from the Google Guava 16.0. Differently
/// from the original Guava code, when a caller tries to read from this stream
/// past the given limit and the wrapped stream hasn't yet reached its EOF this
/// class will call the limitExceeded method instead of returning EOF.
/// </summary>
public abstract class LimitedInputStream : FilterInputStream {
	private long left;

	/// <summary>Max number of bytes to be read from the wrapped stream</summary>
	protected internal readonly long limit;

	private long mark = -1;

	/// <summary>Create a new LimitedInputStream</summary>
	/// <param name="in">an InputStream</param>
	/// <param name="limit">max number of bytes to read from the InputStream</param>
	protected internal LimitedInputStream(InputStream @in, long limit) : base(@in) {
		left = limit;
		this.limit = limit;
	}

	public override int Available() {
		return (int)JavaMath.Min(@in.Available(), left);
	}

	// it's okay to mark even if mark isn't supported, as reset won't work
	public override void Mark(int readLimit) {
		lock (this) {
			@in.Mark(readLimit);
			mark = left;
		}
	}

	public override int Read() {
		if (left == 0) {
			if (@in.Available() == 0) {
				return -1;
			}
			LimitExceeded();
		}
		int result = @in.Read();
		if (result != -1) {
			--left;
		}
		return result;
	}

	public override int Read(byte[] b, int off, int len) {
		if (left == 0) {
			if (@in.Available() == 0) {
				return -1;
			}
			LimitExceeded();
		}
		len = (int)JavaMath.Min(len, left);
		int result = @in.Read(b, off, len);
		if (result != -1) {
			left -= result;
		}
		return result;
	}

	public override void Reset() {
		lock (this) {
			if (!@in.MarkSupported()) {
				throw new System.IO.IOException(JGitText.Get().unsupportedMark);
			}
			if (mark == -1) {
				throw new System.IO.IOException(JGitText.Get().unsetMark);
			}
			@in.Reset();
			left = mark;
		}
	}

	public override long Skip(long n) {
		n = JavaMath.Min(n, left);
		long skipped = @in.Skip(n);
		left -= skipped;
		return skipped;
	}

	/// <summary>
	/// Called when trying to read past the given <see cref="LimitedInputStream.limit"/> and the wrapped
	/// InputStream <c>in</c> hasn't yet reached its EOF
	/// </summary>
	/// <exception cref="System.IO.IOException">
	/// subclasses can throw an <see cref="System.IO.IOException"/> when the
	///             limit is exceeded. The throws java.io.IOException will be
	///             forwarded back to the caller of the read method which read
	///             the stream past the limit.
	/// </exception>
	protected internal abstract void LimitExceeded();
}
