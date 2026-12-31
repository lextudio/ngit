/*
 * Copyright (C) 2009, Google Inc. and others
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

/// <summary>Triggers an interrupt on the calling thread if it doesn't complete a block.</summary>
/// <seealso cref="TimeoutInputStream"/>
/// <remarks>
/// <para>
/// Classes can use this to trip an alarm interrupting the calling thread if it
/// doesn't complete a block within the specified timeout. Typical calling
/// pattern is:
///
/// <code>
/// private InterruptTimer myTimer = ...;
/// void foo() {
///   try {
///     myTimer.begin(timeout);
///     // work
///   } finally {
///     myTimer.end();
///   }
/// }
/// </code>
/// </para><para>
/// An InterruptTimer is not recursive. To implement recursive timers,
/// independent InterruptTimer instances are required. A single InterruptTimer
/// may be shared between objects which won't recursively call each other.
/// </para><para>
/// Each InterruptTimer spawns one background thread to sleep the specified time
/// and interrupt the thread which called <see cref="InterruptTimer.Begin"/>. It is up to the
/// caller to ensure that the operations within the work block between the
/// matched begin and end calls tests the interrupt flag (most IO operations do).
/// </para><para>
/// To terminate the background thread, use <see cref="InterruptTimer.Terminate"/>. If the
/// application fails to terminate the thread, it will (eventually) terminate
/// itself when the InterruptTimer instance is garbage collected.</para>
/// </remarks>
public sealed class InterruptTimer {
	private readonly InterruptTimer.AlarmState state;

	private readonly InterruptTimer.AlarmThread thread;

	internal readonly InterruptTimer.AutoKiller autoKiller;

	/// <summary>Create a new timer with a default thread name.</summary>
	public InterruptTimer() : this("JGit-InterruptTimer") {
		//$NON-NLS-1$
	}

	/// <summary>Create a new timer to signal on interrupt on the caller.</summary>
	/// <param name="threadName">name of the timer thread.</param>
	/// <remarks>The timer thread is created in the calling thread's ThreadGroup.</remarks>
	public InterruptTimer(string threadName) {
		state = new InterruptTimer.AlarmState();
		autoKiller = new InterruptTimer.AutoKiller(state);
		thread = new InterruptTimer.AlarmThread(threadName, state);
		thread.Start();
	}

	/// <summary>Arm the interrupt timer before entering a blocking operation.</summary>
	/// <param name="timeout">
	/// number of milliseconds before the interrupt should trigger.
	///            Must be &gt; 0.
	/// </param>
	public void Begin(int timeout) {
		if (timeout <= 0) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidTimeout, Integer.ValueOf(timeout)));
		}
		Thread.Interrupted();
		state.Begin(timeout);
	}

	/// <summary>Disable the interrupt timer, as the operation is complete.</summary>
	public void End() {
		state.End();
	}

	/// <summary>Shutdown the timer thread, and wait for it to terminate.</summary>
	public void Terminate() {
		state.Terminate();
		bool interrupted = false;
		try {
			while (true) {
				try {
					thread.Join();
					return;
				}
				catch (System.Threading.ThreadInterruptedException e) {
					interrupted = true;
				}
			}
		}
		finally {
			if (interrupted) {
				Thread.CurrentThread().Interrupt();
			}
		}
	}

	internal sealed class AlarmThread : Thread {
		internal AlarmThread(string name, InterruptTimer.AlarmState q) : base(q) {
			SetName(name);
			SetDaemon(true);
		}
	}

	// The trick here is, the AlarmThread does not have a reference to the
	// AutoKiller instance, only the InterruptTimer itself does. Thus when
	// the InterruptTimer is GC'd, the AutoKiller is also unreachable and
	// can be GC'd. When it gets finalized, it tells the AlarmThread to
	// terminate, triggering the thread to exit gracefully.
	//
	internal sealed class AutoKiller {
		internal readonly InterruptTimer.AlarmState state;

		internal AutoKiller(InterruptTimer.AlarmState s) {
			state = s;
		}
	}

	internal sealed class AlarmState : Runnable {
		internal Thread callingThread;

		internal int lastTimeout;

		internal long deadline;

		// Absolute time when the current idle wait will expire; 0 when not idle.
		internal long idleWakeAt;

		internal bool terminated;

		internal AlarmState() {
			callingThread = Thread.CurrentThread();
		}

		public void Run() {
			lock (this) {
				while (!terminated && callingThread.IsAlive()) {
					try {
						if (deadline > 0) {
							long delay = deadline - Now();
							if (delay <= 0) {
								deadline = 0;
								callingThread.Interrupt();
							}
							else {
								Sharpen.Monitors.Wait(this, delay);
							}
						}
						else {
							// When the timer is not running, avoid waking up more than once a second
							long idleMs = lastTimeout == 0 ? 1000 : lastTimeout;
							idleWakeAt = Now() + idleMs;
							try {
								Sharpen.Monitors.Wait(this, idleMs);
							}
							finally {
								idleWakeAt = 0;
								lastTimeout = 0;
							}
						}
					}
					catch (System.Threading.ThreadInterruptedException e) {
						// Treat an interrupt as notice to examine state.
					}
				}
			}
		}

		internal void Begin(int timeout) {
			lock (this) {
				if (terminated) {
					throw new System.InvalidOperationException(JGitText.Get().timerAlreadyTerminated);
				}
				callingThread = Thread.CurrentThread();
				deadline = Now() + timeout;
				if (lastTimeout != timeout) {
					bool isNotify = lastTimeout == 0 || lastTimeout > timeout;
					lastTimeout = timeout;
					if (isNotify) {
						Sharpen.Monitors.NotifyAll(this);
					}
					// else avoid the expensive notify when the runloop will already timeout in time
				}
				else if (idleWakeAt > 0 && idleWakeAt >= deadline) {
					// Same timeout as before, but the idle wait could expire at or
					// after the new deadline — wake the thread so it re-arms with
					// the correct deadline.
					Sharpen.Monitors.NotifyAll(this);
				}
			}
		}

		internal void End() {
			lock (this) {
				if (0 == deadline) {
					Thread.Interrupted();
				}
				else {
					deadline = 0;
				}
			}
		}

		internal void Terminate() {
			lock (this) {
				if (!terminated) {
					deadline = 0;
					terminated = true;
					Sharpen.Monitors.NotifyAll(this);
				}
			}
		}

		internal static long Now() {
			return JavaSystem.CurrentTimeMillis();
		}
	}
}
