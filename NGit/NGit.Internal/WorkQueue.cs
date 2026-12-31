/*
 * Copyright (C) 2008-2016, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal;

using Sharpen;

/// <summary>Simple work queue to run tasks in the background</summary>
public class WorkQueue {
	private static readonly ScheduledThreadPoolExecutor executor;

	internal static readonly object executorKiller;

	internal sealed class ThreadFactory_1 : ThreadFactory {
		internal ThreadFactory_1() {
		}

		internal readonly ThreadFactory baseFactory = Executors.DefaultThreadFactory();

		public Thread NewThread(Runnable taskBody) {
			Thread thr = baseFactory.NewThread(taskBody);
			thr.SetName("JGit-WorkQueue");
			//$NON-NLS-1$
			thr.SetContextClassLoader(null);
			thr.SetDaemon(true);
			return thr;
		}
	}

	internal sealed class Object_2 {
		internal Object_2() {
		}

	}

	/// <summary>Get the WorkQueue's executor</summary>
	/// <returns>the WorkQueue's executor</returns>
	public static ScheduledThreadPoolExecutor GetExecutor() {
		return executor;
	}

	static WorkQueue() {
		{
			// To support garbage collection, start our thread but
			// swap out the thread factory. When our class is GC'd
			// the executorKiller will finalize and ask the executor
			// to shutdown, ending the worker.
			//
			int threads = 1;
			executor = new ScheduledThreadPoolExecutor(threads, new ThreadFactory_1());
			executor.SetRemoveOnCancelPolicy(true);
			executor.SetContinueExistingPeriodicTasksAfterShutdownPolicy(false);
			executor.SetExecuteExistingDelayedTasksAfterShutdownPolicy(false);
			executor.PrestartAllCoreThreads();
			// Now that the threads are running, its critical to swap out
			// our own thread factory for one that isn't in the ClassLoader.
			// This allows the class to GC.
			//
			executor.SetThreadFactory(Executors.DefaultThreadFactory());
			executorKiller = new Object_2();
		}
	}
}
