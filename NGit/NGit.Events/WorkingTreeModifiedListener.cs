/*
 * Copyright (C) 2017, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Events;

using Sharpen;
using DirCacheCheckout = NGit.Dircache.DirCacheCheckout;

/// <summary>
/// Receives <see cref="WorkingTreeModifiedEvent"/>s, which are
/// fired whenever a <see cref="DirCacheCheckout"/> modifies
/// (adds/deletes/updates) files in the working tree.
/// </summary>
public interface WorkingTreeModifiedListener : RepositoryListener {
	/// <summary>Respond to working tree modifications.</summary>
	/// <param name="event">
	/// a <see cref="WorkingTreeModifiedEvent"/>
	///            object.
	/// </param>
	void OnWorkingTreeModified(WorkingTreeModifiedEvent @event);
}

public sealed class WorkingTreeModifiedListenerLambda(System.Action<WorkingTreeModifiedEvent> body) : WorkingTreeModifiedListener {
	public void OnWorkingTreeModified(WorkingTreeModifiedEvent a0) {
		body(a0);
	}
}
