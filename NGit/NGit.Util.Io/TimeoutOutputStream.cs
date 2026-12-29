/*
 * Copyright (C) 2009, 2013 Google Inc. and others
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

/*
 * OutputStream with a configurable timeout.
 */
public class TimeoutOutputStream : OutputStream {
	private readonly OutputStream dst;

	private readonly InterruptTimer myTimer;

	private int timeout;

	/*
	 * Wrap an output stream with a timeout on all write operations.
	 *
	 * @param destination
	 *            base input stream (to write to). The stream must be
	 *            interruptible (most socket streams are).
	 * @param timer
	 *            timer to manage the timeouts during writes.
	 */
	public TimeoutOutputStream(OutputStream destination, InterruptTimer timer) {
		dst = destination;
		myTimer = timer;
	}

	/*
	 * Get number of milliseconds before aborting a write.
	 *
	 * @return number of milliseconds before aborting a write.
	 */
	public virtual int GetTimeout() {
		return timeout;
	}

	/*
	 * Set number of milliseconds before aborting a write.
	 *
	 * @param millis
	 *            number of milliseconds before aborting a write. Must be &gt;
	 *            0.
	 */
	public virtual void SetTimeout(int millis) {
		if (millis < 0) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidTimeout, Integer.ValueOf(millis)));
		}
		timeout = millis;
	}

	public override void Write(int b) {
		try {
			BeginWrite();
			dst.Write(b);
		}
		catch (InterruptedIOException e) {
			throw WriteTimedOut(e);
		}
		finally {
			EndWrite();
		}
	}

	public override void Write(byte[] buf) {
		Write(buf, 0, buf.Length);
	}

	public override void Write(byte[] buf, int off, int len) {
		try {
			BeginWrite();
			dst.Write(buf, off, len);
		}
		catch (InterruptedIOException e) {
			throw WriteTimedOut(e);
		}
		finally {
			EndWrite();
		}
	}

	public override void Flush() {
		try {
			BeginWrite();
			dst.Flush();
		}
		catch (InterruptedIOException e) {
			throw WriteTimedOut(e);
		}
		finally {
			EndWrite();
		}
	}

	public override void Close() {
		try {
			BeginWrite();
			dst.Close();
		}
		catch (InterruptedIOException e) {
			throw WriteTimedOut(e);
		}
		finally {
			EndWrite();
		}
	}

	private void BeginWrite() {
		myTimer.Begin(timeout);
	}

	private void EndWrite() {
		myTimer.End();
	}

	private InterruptedIOException WriteTimedOut(InterruptedIOException cause) {
		InterruptedIOException e = new InterruptedIOException(MessageFormat.Format(JGitText.Get().writeTimedOut, Integer.ValueOf(timeout)));
		e.InitCause(cause);
		return e;
	}
}
