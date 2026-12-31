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

/// <summary>OutputStream with a configurable timeout.</summary>
public class TimeoutOutputStream : OutputStream {
	private readonly OutputStream dst;

	private readonly InterruptTimer myTimer;

	private int timeout;

	/// <summary>Wrap an output stream with a timeout on all write operations.</summary>
	/// <param name="destination">
	/// base input stream (to write to). The stream must be
	///            interruptible (most socket streams are).
	/// </param>
	/// <param name="timer">timer to manage the timeouts during writes.</param>
	public TimeoutOutputStream(OutputStream destination, InterruptTimer timer) {
		dst = destination;
		myTimer = timer;
	}

	/// <summary>Get number of milliseconds before aborting a write.</summary>
	/// <value>number of milliseconds before aborting a write.</value>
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
