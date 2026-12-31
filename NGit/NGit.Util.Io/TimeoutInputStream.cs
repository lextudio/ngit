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

/// <summary>InputStream with a configurable timeout.</summary>
public class TimeoutInputStream : FilterInputStream {
	private readonly InterruptTimer myTimer;

	private int timeout;

	/// <summary>Wrap an input stream with a timeout on all read operations.</summary>
	/// <param name="src">
	/// base input stream (to read from). The stream must be
	///            interruptible (most socket streams are).
	/// </param>
	/// <param name="timer">timer to manage the timeouts during reads.</param>
	public TimeoutInputStream(InputStream src, InterruptTimer timer) : base(src) {
		myTimer = timer;
	}

	/// <summary>Get number of milliseconds before aborting a read.</summary>
	/// <value>number of milliseconds before aborting a read.</value>
	public virtual int Timeout {
		get {
			return timeout;
		}
		set {
			if (value < 0) {
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidTimeout, Integer.ValueOf(value)));
			}
			timeout = value;
		}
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
