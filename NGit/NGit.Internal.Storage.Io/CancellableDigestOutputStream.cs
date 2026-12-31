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
using IProgressMonitor = NGit.IProgressMonitor;

/// <summary>
/// An OutputStream that keeps a digest and checks every N bytes for
/// cancellation.
/// </summary>
public class CancellableDigestOutputStream : FilterOutputStream {
	/// <summary>The OutputStream checks every this value for cancellation *</summary>
	[Sharpen.JavaName("BYTES_TO_WRITE_BEFORE_CANCEL_CHECK")] public const int BytesToWriteBeforeCancelCheck = 128 * 1024;

	private readonly IProgressMonitor writeMonitor;

	private readonly MessageDigest md = Constants.NewMessageDigest();

	private long count;

	private long checkCancelAt;

	/// <summary>Initialize a CancellableDigestOutputStream.</summary>
	/// <param name="writeMonitor">monitor to update on output progress and check cancel.</param>
	/// <param name="out">target stream to receive all contents.</param>
	public CancellableDigestOutputStream(IProgressMonitor writeMonitor, OutputStream @out) : base(@out) {
		this.writeMonitor = writeMonitor;
		this.checkCancelAt = BytesToWriteBeforeCancelCheck;
	}

	/// <summary>
	/// Get the monitor which is used to update on output progress and check
	/// cancel.
	/// </summary>
	/// <value>the monitor</value>
	public IProgressMonitor WriteMonitor => writeMonitor;

	/// <summary>Obtain the current SHA-1 digest.</summary>
	/// <value>SHA-1 digest</value>
	public byte[] Digest => md.Digest();

	/// <summary>Get total number of bytes written since stream start.</summary>
	/// <returns>total number of bytes written since stream start.</returns>
	public long Length() {
		return count;
	}

	public sealed override void Write(int b) {
		if (checkCancelAt <= count) {
			if (writeMonitor.IsCancelled) {
				throw new InterruptedIOException();
			}
			checkCancelAt = count + BytesToWriteBeforeCancelCheck;
		}
		@out.Write(b);
		md.Update((byte)b);
		count++;
	}

	public sealed override void Write(byte[] b, int off, int len) {
		while (0 < len) {
			if (checkCancelAt <= count) {
				if (writeMonitor.IsCancelled) {
					throw new InterruptedIOException();
				}
				checkCancelAt = count + BytesToWriteBeforeCancelCheck;
			}
			int n = JavaMath.Min(len, BytesToWriteBeforeCancelCheck);
			@out.Write(b, off, n);
			md.Update(b, off, n);
			count += n;
			off += n;
			len -= n;
		}
	}
}
