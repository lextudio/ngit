/*
 * Copyright (C) 2009-2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Io;

using Sharpen;

/// <summary>Thread to copy from an input stream to an output stream.</summary>
public class StreamCopyThread : Thread {
	[Sharpen.JavaName("BUFFER_SIZE")] private const int BufferSize = 1024;

	private readonly InputStream src;

	private readonly OutputStream dst;

	private volatile bool done;

	/// <summary>Lock held by flush to avoid interrupting a write.</summary>
	private readonly object writeLock;

	/// <summary>Create a thread to copy data from an input stream to an output stream.</summary>
	/// <param name="i">
	/// stream to copy from. The thread terminates when this stream
	///            reaches EOF. The thread closes this stream before it exits.
	/// </param>
	/// <param name="o">
	/// stream to copy into. The destination stream is automatically
	///            closed when the thread terminates.
	/// </param>
	public StreamCopyThread(InputStream i, OutputStream o) {
		SetName(Thread.CurrentThread().GetName() + "-StreamCopy");
		//$NON-NLS-1$
		src = i;
		dst = o;
		writeLock = new object();
	}

	/// <summary>Request that the thread terminate, and wait for it.</summary>
	/// <exception cref="System.Threading.ThreadInterruptedException">the calling thread was interrupted.</exception>
	/// <remarks>
	/// This method signals to the copy thread that it should stop as soon as
	/// there is no more IO occurring.
	/// </remarks>
	public virtual void Halt() {
		for (; ; ) {
			Join(250);
			if (IsAlive()) {
				done = true;
				Interrupt();
			}
			else {
				break;
			}
		}
	}

	public override void Run() {
		try {
			byte[] buf = new byte[BufferSize];
			bool readInterrupted = false;
			for (; ; ) {
				try {
					if (readInterrupted) {
						lock (writeLock) {
							bool interruptedAgain = Thread.Interrupted();
							dst.Flush();
							if (interruptedAgain) {
								Interrupt();
							}
						}
						readInterrupted = false;
					}
					if (done) {
						break;
					}
					int n;
					try {
						n = src.Read(buf);
					}
					catch (InterruptedIOException wakey) {
						readInterrupted = true;
						continue;
					}
					if (n < 0) {
						break;
					}
					lock (writeLock) {
						bool writeInterrupted = Thread.Interrupted();
						dst.Write(buf, 0, n);
						if (writeInterrupted) {
							Interrupt();
						}
					}
				}
				catch (System.IO.IOException e) {
					break;
				}
			}
		}
		finally {
			try {
				src.Close();
			}
			catch (System.IO.IOException e) {
				// Ignore IO errors on close
			}
			try {
				dst.Close();
			}
			catch (System.IO.IOException e) {
				// Ignore IO errors on close
			}
		}
	}
}
