/*
 * Copyright (C) 2015, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/// <summary>A simple spinner connected to an <c>OutputStream</c>.</summary>
/// <remarks>
/// This is class is not thread-safe. The update method may only be used from a
/// single thread. Updates are sent only as frequently as <see cref="ProgressSpinner.Update"/> is
/// invoked by the caller, and are capped at no more than 2 times per second by
/// requiring at least 500 milliseconds between updates.
/// </remarks>
public class ProgressSpinner {
	[Sharpen.JavaName("MIN_REFRESH_MILLIS")] private const long MinRefreshMillis = 500;

	[Sharpen.JavaName("STATES")] private static readonly char[] States = new char[] { '-', '\\', '|', '/' };

	private readonly OutputStream @out;

	private string msg;

	private int state;

	private bool write;

	private bool shown;

	private long nextUpdateMillis;

	/// <summary>Initialize a new spinner.</summary>
	/// <param name="out">where to send output to.</param>
	public ProgressSpinner(OutputStream @out) {
		this.@out = @out;
		this.write = true;
	}

	/// <summary>Begin a time consuming task.</summary>
	/// <param name="title">description of the task, suitable for human viewing.</param>
	/// <param name="delay">delay to wait before displaying anything at all.</param>
	/// <param name="delayUnits">unit for <c>delay</c>.</param>
	public virtual void BeginTask(string title, long delay, TimeUnit delayUnits) {
		msg = title;
		state = 0;
		shown = false;
		long now = JavaSystem.CurrentTimeMillis();
		if (delay > 0) {
			nextUpdateMillis = now + delayUnits.ToMillis(delay);
		}
		else {
			Send(now);
		}
	}

	/// <summary>Update the spinner if it is showing.</summary>
	public virtual void Update() {
		long now = JavaSystem.CurrentTimeMillis();
		if (now >= nextUpdateMillis) {
			Send(now);
			state = (state + 1) % States.Length;
		}
	}

	private void Send(long now) {
		StringBuilder buf = new StringBuilder(msg.Length + 16);
		buf.Append('\r').Append(msg).Append("... (");
		//$NON-NLS-1$
		buf.Append(States[state]);
		buf.Append(")  ");
		//$NON-NLS-1$
		shown = true;
		Write(buf.ToString());
		nextUpdateMillis = now + MinRefreshMillis;
	}

	/// <summary>Denote the current task completed.</summary>
	/// <param name="result">
	/// text to print after the task's title
	///            <c>"$title ... $result"</c>.
	/// </param>
	public virtual void EndTask(string result) {
		if (shown) {
			Write('\r' + msg + "... " + result + "\n");
			//$NON-NLS-1$ //$NON-NLS-2$
		}
	}

	private void Write(string s) {
		if (write) {
			try {
				@out.Write(s.GetBytes(StandardCharsets.UTF_8));
				@out.Flush();
			}
			catch (System.IO.IOException e) {
				write = false;
			}
		}
	}
}
