/*
 * Copyright (C) 2022, Tencent.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Io;

using Sharpen;
using Constants = NGit.Constants;
using ProgressMonitor = NGit.ProgressMonitor;

/*
 * An OutputStream that keeps a digest and checks every N bytes for
 * cancellation.
 */
public class CancellableDigestOutputStream : FilterOutputStream {
	/* The OutputStream checks every this value for cancellation **/
	public const int BYTES_TO_WRITE_BEFORE_CANCEL_CHECK = 128 * 1024;

	private readonly ProgressMonitor writeMonitor;

	private readonly MessageDigest md = Constants.NewMessageDigest();

	private long count;

	private long checkCancelAt;

	/*
	 * Initialize a CancellableDigestOutputStream.
	 *
	 * @param writeMonitor
	 *            monitor to update on output progress and check cancel.
	 * @param out
	 *            target stream to receive all contents.
	 */
	public CancellableDigestOutputStream(ProgressMonitor writeMonitor, OutputStream @out) : base(@out) {
		this.writeMonitor = writeMonitor;
		this.checkCancelAt = BYTES_TO_WRITE_BEFORE_CANCEL_CHECK;
	}

	/*
	 * Get the monitor which is used to update on output progress and check
	 * cancel.
	 *
	 * @return the monitor
	 */
	public ProgressMonitor GetWriteMonitor() {
		return writeMonitor;
	}

	/*
	 * Obtain the current SHA-1 digest.
	 *
	 * @return SHA-1 digest
	 */
	public byte[] GetDigest() {
		return md.Digest();
	}

	/*
	 * Get total number of bytes written since stream start.
	 *
	 * @return total number of bytes written since stream start.
	 */
	public long Length() {
		return count;
	}

	public sealed override void Write(int b) {
		if (checkCancelAt <= count) {
			if (writeMonitor.IsCancelled()) {
				throw new InterruptedIOException();
			}
			checkCancelAt = count + BYTES_TO_WRITE_BEFORE_CANCEL_CHECK;
		}
		@out.Write(b);
		md.Update((byte)b);
		count++;
	}

	public sealed override void Write(byte[] b, int off, int len) {
		while (0 < len) {
			if (checkCancelAt <= count) {
				if (writeMonitor.IsCancelled()) {
					throw new InterruptedIOException();
				}
				checkCancelAt = count + BYTES_TO_WRITE_BEFORE_CANCEL_CHECK;
			}
			int n = JavaMath.Min(len, BYTES_TO_WRITE_BEFORE_CANCEL_CHECK);
			@out.Write(b, off, n);
			md.Update(b, off, n);
			count += n;
			off += n;
			len -= n;
		}
	}
}
