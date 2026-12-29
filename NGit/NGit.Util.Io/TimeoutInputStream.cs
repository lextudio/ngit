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
 * InputStream with a configurable timeout.
 */
public class TimeoutInputStream : FilterInputStream {
	private readonly InterruptTimer myTimer;

	private int timeout;

	/*
	 * Wrap an input stream with a timeout on all read operations.
	 *
	 * @param src
	 *            base input stream (to read from). The stream must be
	 *            interruptible (most socket streams are).
	 * @param timer
	 *            timer to manage the timeouts during reads.
	 */
	public TimeoutInputStream(InputStream src, InterruptTimer timer) : base(src) {
		myTimer = timer;
	}

	/*
	 * Get number of milliseconds before aborting a read.
	 *
	 * @return number of milliseconds before aborting a read.
	 */
	public virtual int GetTimeout() {
		return timeout;
	}

	/*
	 * Set number of milliseconds before aborting a read.
	 *
	 * @param millis
	 *            number of milliseconds before aborting a read. Must be &gt; 0.
	 */
	public virtual void SetTimeout(int millis) {
		if (millis < 0) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidTimeout, Integer.ValueOf(millis)));
		}
		timeout = millis;
	}

	public override int Read() {
		try {
			BeginRead();
			return base.Read();
		}
		catch (InterruptedIOException e) {
			throw ReadTimedOut(e);
		}
		finally {
			EndRead();
		}
	}

	public override int Read(byte[] buf) {
		return Read(buf, 0, buf.Length);
	}

	public override int Read(byte[] buf, int off, int cnt) {
		try {
			BeginRead();
			return base.Read(buf, off, cnt);
		}
		catch (InterruptedIOException e) {
			throw ReadTimedOut(e);
		}
		finally {
			EndRead();
		}
	}

	public override long Skip(long cnt) {
		try {
			BeginRead();
			return base.Skip(cnt);
		}
		catch (InterruptedIOException e) {
			throw ReadTimedOut(e);
		}
		finally {
			EndRead();
		}
	}

	private void BeginRead() {
		myTimer.Begin(timeout);
	}

	private void EndRead() {
		myTimer.End();
	}

	private InterruptedIOException ReadTimedOut(InterruptedIOException e) {
		InterruptedIOException interrupted = new InterruptedIOException(MessageFormat.Format(JGitText.Get().readTimedOut, Integer.ValueOf(timeout)));
		interrupted.InitCause(e);
		return interrupted;
	}
}
