/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/*
 * Wrapper around the general {@link org.eclipse.jgit.lib.ProgressMonitor} to
 * make it thread safe.
 *
 * Updates to the underlying ProgressMonitor are made only from the thread that
 * allocated this wrapper. Callers are responsible for ensuring the allocating
 * thread uses {@link #pollForUpdates()} or {@link #waitForCompletion()} to
 * update the underlying ProgressMonitor.
 *
 * Only {@link #update(int)}, {@link #isCancelled()}, and {@link #endWorker()}
 * may be invoked from a worker thread. All other methods of the ProgressMonitor
 * interface can only be called from the thread that allocates this wrapper.
 */
public class ThreadSafeProgressMonitor : ProgressMonitor {
	private readonly ProgressMonitor pm;

	private readonly ReentrantLock @lock;

	private readonly Thread mainThread;

	private readonly AtomicInteger workers;

	private readonly AtomicInteger pendingUpdates;

	private readonly Semaphore process;

	/*
	 * Wrap a ProgressMonitor to be thread safe.
	 *
	 * @param pm
	 *            the underlying monitor to receive events.
	 */
	public ThreadSafeProgressMonitor(ProgressMonitor pm) {
		this.pm = pm;
		this.@lock = new ReentrantLock();
		this.mainThread = Thread.CurrentThread();
		this.workers = new AtomicInteger(0);
		this.pendingUpdates = new AtomicInteger(0);
		this.process = new Semaphore(0);
	}

	public virtual void Start(int totalTasks) {
		if (!IsMainThread()) {
			throw new System.InvalidOperationException();
		}
		pm.Start(totalTasks);
	}

	public virtual void BeginTask(string title, int totalWork) {
		if (!IsMainThread()) {
			throw new System.InvalidOperationException();
		}
		pm.BeginTask(title, totalWork);
	}

	/*
	 * Notify the monitor a worker is starting.
	 */
	public virtual void StartWorker() {
		StartWorkers(1);
	}

	/*
	 * Notify the monitor of workers starting.
	 *
	 * @param count
	 *            the number of worker threads that are starting.
	 */
	public virtual void StartWorkers(int count) {
		workers.AddAndGet(count);
	}

	/*
	 * Notify the monitor a worker is finished.
	 */
	public virtual void EndWorker() {
		if (workers.DecrementAndGet() == 0) {
			process.Release();
		}
	}

	/*
	 * Non-blocking poll for pending updates.
	 *
	 * This method can only be invoked by the same thread that allocated this
	 * ThreadSafeProgressMonior.
	 */
	public virtual void PollForUpdates() {
		System.Diagnostics.Debug.Assert(IsMainThread());
		DoUpdates();
	}

	/*
	 * Process pending updates and wait for workers to finish.
	 *
	 * This method can only be invoked by the same thread that allocated this
	 * ThreadSafeProgressMonior.
	 *
	 * @throws java.lang.InterruptedException
	 *             if the main thread is interrupted while waiting for
	 *             completion of workers.
	 */
	public virtual void WaitForCompletion() {
		System.Diagnostics.Debug.Assert(IsMainThread());
		while (0 < workers.Get()) {
			DoUpdates();
			process.Acquire();
		}
		DoUpdates();
	}

	private void DoUpdates() {
		int cnt = pendingUpdates.GetAndSet(0);
		if (0 < cnt) {
			pm.Update(cnt);
		}
	}

	public virtual void Update(int completed) {
		if (0 == pendingUpdates.GetAndAdd(completed)) {
			process.Release();
		}
	}

	public virtual bool IsCancelled() {
		@lock.Lock();
		try {
			return pm.IsCancelled();
		}
		finally {
			@lock.Unlock();
		}
	}

	public virtual void EndTask() {
		if (!IsMainThread()) {
			throw new System.InvalidOperationException();
		}
		pm.EndTask();
	}

	public virtual void ShowDuration(bool enabled) {
		pm.ShowDuration(enabled);
	}

	private bool IsMainThread() {
		return Thread.CurrentThread() == mainThread;
	}
}
