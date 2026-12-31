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

/// <summary>
/// Wrapper around the general <see cref="IProgressMonitor"/> to
/// make it thread safe.
///
/// Updates to the underlying ProgressMonitor are made only from the thread that
/// allocated this wrapper. Callers are responsible for ensuring the allocating
/// thread uses <see cref="ThreadSafeProgressMonitor.PollForUpdates"/> or <see cref="ThreadSafeProgressMonitor.WaitForCompletion"/> to
/// update the underlying ProgressMonitor.
///
/// Only <see cref="ThreadSafeProgressMonitor.Update"/>, <see cref="ThreadSafeProgressMonitor.IsCancelled"/>, and <see cref="ThreadSafeProgressMonitor.EndWorker"/>
/// may be invoked from a worker thread. All other methods of the ProgressMonitor
/// interface can only be called from the thread that allocates this wrapper.
/// </summary>
public class ThreadSafeProgressMonitor : IProgressMonitor {
	private readonly IProgressMonitor pm;

	private readonly ReentrantLock @lock;

	private readonly Thread mainThread;

	private readonly AtomicInteger workers;

	private readonly AtomicInteger pendingUpdates;

	private readonly Semaphore process;

	/// <summary>Wrap a ProgressMonitor to be thread safe.</summary>
	/// <param name="pm">the underlying monitor to receive events.</param>
	public ThreadSafeProgressMonitor(IProgressMonitor pm) {
		this.pm = pm;
		this.@lock = new ReentrantLock();
		this.mainThread = Thread.CurrentThread();
		this.workers = new AtomicInteger(0);
		this.pendingUpdates = new AtomicInteger(0);
		this.process = new Semaphore(0);
	}

	public virtual void Start(int totalTasks) {
		if (!IsMainThread) {
			throw new System.InvalidOperationException();
		}
		pm.Start(totalTasks);
	}

	public virtual void BeginTask(string title, int totalWork) {
		if (!IsMainThread) {
			throw new System.InvalidOperationException();
		}
		pm.BeginTask(title, totalWork);
	}

	/// <summary>Notify the monitor a worker is starting.</summary>
	public virtual void StartWorker() {
		StartWorkers(1);
	}

	/// <summary>Notify the monitor of workers starting.</summary>
	/// <param name="count">the number of worker threads that are starting.</param>
	public virtual void StartWorkers(int count) {
		workers.AddAndGet(count);
	}

	/// <summary>Notify the monitor a worker is finished.</summary>
	public virtual void EndWorker() {
		if (workers.DecrementAndGet() == 0) {
			process.Release();
		}
	}

	/// <summary>
	/// Non-blocking poll for pending updates.
	///
	/// This method can only be invoked by the same thread that allocated this
	/// ThreadSafeProgressMonior.
	/// </summary>
	public virtual void PollForUpdates() {
		System.Diagnostics.Debug.Assert(IsMainThread);
		DoUpdates();
	}

	/// <summary>
	/// Process pending updates and wait for workers to finish.
	///
	/// This method can only be invoked by the same thread that allocated this
	/// ThreadSafeProgressMonior.
	/// </summary>
	/// <exception cref="System.Threading.ThreadInterruptedException">
	/// if the main thread is interrupted while waiting for
	///             completion of workers.
	/// </exception>
	public virtual void WaitForCompletion() {
		System.Diagnostics.Debug.Assert(IsMainThread);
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

	public virtual bool IsCancelled {
		get {
			@lock.Lock();
			try {
				return pm.IsCancelled;
			}
			finally {
				@lock.Unlock();
			}
		}
	}

	public virtual void EndTask() {
		if (!IsMainThread) {
			throw new System.InvalidOperationException();
		}
		pm.EndTask();
	}

	public virtual void ShowDuration(bool enabled) {
		pm.ShowDuration(enabled);
	}

	private bool IsMainThread => Thread.CurrentThread() == mainThread;
}
