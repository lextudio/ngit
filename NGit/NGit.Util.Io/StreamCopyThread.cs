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

/*
 * Thread to copy from an input stream to an output stream.
 */
public class StreamCopyThread : Thread {
	private const int BUFFER_SIZE = 1024;

	private readonly InputStream src;

	private readonly OutputStream dst;

	private volatile bool done;

	/* Lock held by flush to avoid interrupting a write. */
	private readonly object writeLock;

	/*
	 * Create a thread to copy data from an input stream to an output stream.
	 *
	 * @param i
	 *            stream to copy from. The thread terminates when this stream
	 *            reaches EOF. The thread closes this stream before it exits.
	 * @param o
	 *            stream to copy into. The destination stream is automatically
	 *            closed when the thread terminates.
	 */
	public StreamCopyThread(InputStream i, OutputStream o) {
		SetName(Thread.CurrentThread().GetName() + "-StreamCopy");
		//$NON-NLS-1$
		src = i;
		dst = o;
		writeLock = new object();
	}

	/*
	 * Request that the thread terminate, and wait for it.
	 * <p>
	 * This method signals to the copy thread that it should stop as soon as
	 * there is no more IO occurring.
	 *
	 * @throws java.lang.InterruptedException
	 *             the calling thread was interrupted.
	 */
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
			byte[] buf = new byte[BUFFER_SIZE];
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
