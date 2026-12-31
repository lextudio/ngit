/*
 * Copyright (C) 2009, Alex Blewitt <alex.blewitt@gmail.com>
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

/// <summary>A NullProgressMonitor does not report progress anywhere.</summary>
public class NullProgressMonitor : IProgressMonitor {
	/// <summary>Immutable instance of a null progress monitor.</summary>
	[Sharpen.JavaName("INSTANCE")] public static readonly NullProgressMonitor Instance = new NullProgressMonitor();

	private NullProgressMonitor() {
		// Do not let others instantiate
	}

	public virtual void Start(int totalTasks) {
		// Do not report.
	}

	public virtual void BeginTask(string title, int totalWork) {
		// Do not report.
	}

	public virtual void Update(int completed) {
		// Do not report.
	}

	public virtual bool IsCancelled => false;

	public virtual void EndTask() {
		// Do not report.
	}

	public virtual void ShowDuration(bool enabled) {
		// don't show
	}
}
