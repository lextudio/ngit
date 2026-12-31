/*
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/// <summary>A progress reporting interface.</summary>
[Sharpen.JavaName("ProgressMonitor")]
public interface IProgressMonitor {
	/// <summary>Constant indicating the total work units cannot be predicted.</summary>
	[Sharpen.JavaName("UNKNOWN")] public const int Unknown = 0;

	/// <summary>Advise the monitor of the total number of subtasks.</summary>
	/// <param name="totalTasks">
	/// the total number of tasks the caller will need to complete
	///            their processing.
	/// </param>
	/// <remarks>This should be invoked at most once per progress monitor interface.</remarks>
	void Start(int totalTasks);

	/// <summary>Begin processing a single task.</summary>
	/// <param name="title">
	/// title to describe the task. Callers should publish these as
	///            stable string constants that implementations could match
	///            against for translation support.
	/// </param>
	/// <param name="totalWork">
	/// total number of work units the application will perform;
	///            <see cref="IProgressMonitor.Unknown"/> if it cannot be predicted in advance.
	/// </param>
	void BeginTask(string title, int totalWork);

	/// <summary>Denote that some work units have been completed.</summary>
	/// <param name="completed">the number of work units completed since the last call.</param>
	/// <remarks>
	/// This is an incremental update; if invoked once per work unit the correct
	/// value for our argument is <c>1</c>, to indicate a single unit of
	/// work has been finished by the caller.
	/// </remarks>
	void Update(int completed);

	/// <summary>Finish the current task, so the next can begin.</summary>
	void EndTask();

	/// <summary>Check for user task cancellation.</summary>
	/// <value>true if the user asked the process to stop working.</value>
	bool IsCancelled { get; }

	/// <summary>Set whether the monitor should show elapsed time per task</summary>
	/// <param name="enabled">whether to show elapsed time per task</param>
	void ShowDuration(bool enabled);
}
