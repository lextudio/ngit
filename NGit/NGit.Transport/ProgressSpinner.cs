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

/*
 * A simple spinner connected to an {@code OutputStream}.
 * <p>
 * This is class is not thread-safe. The update method may only be used from a
 * single thread. Updates are sent only as frequently as {@link #update()} is
 * invoked by the caller, and are capped at no more than 2 times per second by
 * requiring at least 500 milliseconds between updates.
 *
 * @since 4.2
 */
public class ProgressSpinner {
	private const long MIN_REFRESH_MILLIS = 500;

	private static readonly char[] STATES = new char[] { '-', '\\', '|', '/' };

	private readonly OutputStream @out;

	private string msg;

	private int state;

	private bool write;

	private bool shown;

	private long nextUpdateMillis;

	/*
	 * Initialize a new spinner.
	 *
	 * @param out
	 *            where to send output to.
	 */
	public ProgressSpinner(OutputStream @out) {
		this.@out = @out;
		this.write = true;
	}

	/*
	 * Begin a time consuming task.
	 *
	 * @param title
	 *            description of the task, suitable for human viewing.
	 * @param delay
	 *            delay to wait before displaying anything at all.
	 * @param delayUnits
	 *            unit for {@code delay}.
	 */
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

	/*
	 * Update the spinner if it is showing.
	 */
	public virtual void Update() {
		long now = JavaSystem.CurrentTimeMillis();
		if (now >= nextUpdateMillis) {
			Send(now);
			state = (state + 1) % STATES.Length;
		}
	}

	private void Send(long now) {
		StringBuilder buf = new StringBuilder(msg.Length + 16);
		buf.Append('\r').Append(msg).Append("... (");
		//$NON-NLS-1$
		buf.Append(STATES[state]);
		buf.Append(")  ");
		//$NON-NLS-1$
		shown = true;
		Write(buf.ToString());
		nextUpdateMillis = now + MIN_REFRESH_MILLIS;
	}

	/*
	 * Denote the current task completed.
	 *
	 * @param result
	 *            text to print after the task's title
	 *            {@code "$title ... $result"}.
	 */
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
