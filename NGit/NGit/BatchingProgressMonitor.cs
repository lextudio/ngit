/*
 * Copyright (C) 2008-2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using SystemReader = NGit.Util.SystemReader;
using WorkQueue = NGit.Internal.WorkQueue;

/*
 * ProgressMonitor that batches update events.
 */
public abstract class BatchingProgressMonitor : ProgressMonitor {
	private static bool performanceTrace = SystemReader.GetInstance().IsPerformanceTraceEnabled();

	private long delayStartTime;

	private TimeUnit delayStartUnit = TimeUnit.MILLISECONDS;

	private BatchingProgressMonitor.Task task;

	private bool? showDuration;

	/*
	 * Set an optional delay before the first output.
	 *
	 * @param time
	 *            how long to wait before output. If 0 output begins on the
	 *            first {@link #update(int)} call.
	 * @param unit
	 *            time unit of {@code time}.
	 */
	public virtual void SetDelayStart(long time, TimeUnit unit) {
		delayStartTime = time;
		delayStartUnit = unit;
	}

	public virtual void Start(int totalTasks) {
		// Ignore the number of tasks.
	}

	public virtual void BeginTask(string title, int work) {
		EndTask();
		task = new BatchingProgressMonitor.Task(title, work);
		if (delayStartTime != 0) {
			task.Delay(delayStartTime, delayStartUnit);
		}
	}

	public virtual void Update(int completed) {
		if (task != null) {
			task.Update(this, completed);
		}
	}

	public virtual void EndTask() {
		if (task != null) {
			task.End(this);
			task = null;
		}
	}

	public virtual bool IsCancelled() {
		return false;
	}

	public virtual void ShowDuration(bool enabled) {
		showDuration = Boolean.ValueOf(enabled);
	}

	/*
	 * Update the progress monitor if the total work isn't known,
	 *
	 * @param taskName
	 *            name of the task.
	 * @param workCurr
	 *            number of units already completed.
	 * @param duration
	 *            how long this task runs
	 * @since 6.5
	 */
	protected internal abstract void OnUpdate(string taskName, int workCurr, Duration duration);

	/*
	 * Finish the progress monitor when the total wasn't known in advance.
	 *
	 * @param taskName
	 *            name of the task.
	 * @param workCurr
	 *            total number of units processed.
	 * @param duration
	 *            how long this task runs
	 * @since 6.5
	 */
	protected internal abstract void OnEndTask(string taskName, int workCurr, Duration duration);

	/*
	 * Update the progress monitor when the total is known in advance.
	 *
	 * @param taskName
	 *            name of the task.
	 * @param workCurr
	 *            number of units already completed.
	 * @param workTotal
	 *            estimated number of units to process.
	 * @param percentDone
	 *            {@code workCurr * 100 / workTotal}.
	 * @param duration
	 *            how long this task runs
	 * @since 6.5
	 */
	protected internal abstract void OnUpdate(string taskName, int workCurr, int workTotal, int percentDone, Duration duration);

	/*
	 * Finish the progress monitor when the total is known in advance.
	 *
	 * @param taskName
	 *            name of the task.
	 * @param workCurr
	 *            total number of units processed.
	 * @param workTotal
	 *            estimated number of units to process.
	 * @param percentDone
	 *            {@code workCurr * 100 / workTotal}.
	 * @param duration
	 *            duration of the task
	 * @since 6.5
	 */
	protected internal abstract void OnEndTask(string taskName, int workCurr, int workTotal, int percentDone, Duration duration);

	private bool ShowDuration() {
		return showDuration != null ? showDuration.BooleanValue() : performanceTrace;
	}

	/*
	 * Append formatted duration if system property or environment variable
	 * GIT_TRACE_PERFORMANCE is set to "true". If both are defined the system
	 * property takes precedence.
	 *
	 * @param s
	 *            StringBuilder to append the formatted duration to
	 * @param duration
	 *            duration to format
	 * @since 6.5
	 */
	protected internal virtual void AppendDuration(StringBuilder s, Duration duration) {
		if (!ShowDuration()) {
			return;
		}
		long hours = duration.ToHours();
		int minutes = duration.ToMinutesPart();
		int seconds = duration.ToSecondsPart();
		s.Append(" [");
		if (hours > 0) {
			s.Append(hours).Append(':');
			s.Append(Strings.Format("%02d", minutes)).Append(':');
			s.Append(Strings.Format("%02d", seconds));
		}
		else if (minutes > 0) {
			s.Append(minutes).Append(':');
			s.Append(Strings.Format("%02d", seconds));
		}
		else {
			s.Append(seconds);
		}
		s.Append('.').Append(Strings.Format("%03d", duration.ToMillisPart()));
		if (hours > 0) {
			s.Append('h');
		}
		else if (minutes > 0) {
			s.Append('m');
		}
		else {
			s.Append('s');
		}
		s.Append(']');
	}

	internal class Task : Runnable {
		/* Title of the current task. */
		internal readonly string taskName;

		/* Number of work units, or {@link ProgressMonitor#UNKNOWN}. */
		internal readonly int totalWork;

		/* True when timer expires and output should occur on next update. */
		internal volatile bool display;

		/* Scheduled timer, supporting cancellation if task ends early. */
		internal Future<object> timerFuture;

		/* True if the task has displayed anything. */
		internal bool output;

		/* Number of work units already completed. */
		internal int lastWork;

		/* Percentage of {@link #totalWork} that is done. */
		internal int lastPercent;

		internal readonly Instant startTime;

		internal Task(string taskName, int totalWork) {
			this.taskName = taskName;
			this.totalWork = totalWork;
			this.display = true;
			this.startTime = Instant.Now();
		}

		internal virtual void Delay(long time, TimeUnit unit) {
			display = false;
			timerFuture = WorkQueue.GetExecutor().Schedule(this, time, unit);
		}

		public virtual void Run() {
			display = true;
		}

		internal virtual void Update(BatchingProgressMonitor pm, int completed) {
			lastWork += completed;
			if (totalWork == ProgressMonitor.UNKNOWN) {
				// Only display once per second, as the alarm fires.
				if (display) {
					pm.OnUpdate(taskName, lastWork, ElapsedTime());
					output = true;
					RestartTimer();
				}
			}
			else {
				// Display once per second or when 1% is done.
				int currPercent = JavaMath.Round(lastWork * 100F / totalWork);
				if (display) {
					pm.OnUpdate(taskName, lastWork, totalWork, currPercent, ElapsedTime());
					output = true;
					RestartTimer();
					lastPercent = currPercent;
				}
				else if (currPercent != lastPercent) {
					pm.OnUpdate(taskName, lastWork, totalWork, currPercent, ElapsedTime());
					output = true;
					lastPercent = currPercent;
				}
			}
		}

		internal void RestartTimer() {
			display = false;
			timerFuture = WorkQueue.GetExecutor().Schedule(this, 1, TimeUnit.SECONDS);
		}

		internal virtual void End(BatchingProgressMonitor pm) {
			if (output) {
				if (totalWork == ProgressMonitor.UNKNOWN) {
					pm.OnEndTask(taskName, lastWork, ElapsedTime());
				}
				else {
					int currPercent = JavaMath.Round(lastWork * 100F / totalWork);
					pm.OnEndTask(taskName, lastWork, totalWork, currPercent, ElapsedTime());
				}
			}
			if (timerFuture != null) {
				timerFuture.Cancel(false);
			}
		}

		internal Duration ElapsedTime() {
			return Duration.Between(startTime, Instant.Now());
		}
	}
}
