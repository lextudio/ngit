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
/// A <see cref="RepositoryEvent{T}"/> describing changes to the
/// working tree. It is fired whenever a
/// <see cref="DirCacheCheckout"/> modifies
/// (adds/deletes/updates) files in the working tree.
/// </summary>
public class WorkingTreeModifiedEvent : RepositoryEvent<IWorkingTreeModifiedListener> {
	private Collection<string> modified;

	private Collection<string> deleted;

	/// <summary>
	/// Creates a new <see cref="WorkingTreeModifiedEvent"/>
	/// with the given collections.
	/// </summary>
	/// <param name="modified">repository-relative paths that were added or updated</param>
	/// <param name="deleted">repository-relative paths that were deleted</param>
	public WorkingTreeModifiedEvent(Collection<string> modified, Collection<string> deleted) {
		this.modified = modified;
		this.deleted = deleted;
	}

	/// <summary>Determines whether there are any changes recorded in this event.</summary>
	/// <returns>
	/// <c>true</c> if no files were modified or deleted, <c>false</c>
	///         otherwise
	/// </returns>
	public virtual bool IsEmpty() {
		return (modified == null || modified.IsEmpty()) && (deleted == null || deleted.IsEmpty());
	}

	/// <summary>
	/// Retrieves the <c>java.util.Collection</c> of repository-relative paths
	/// of files that were modified (added or updated).
	/// </summary>
	/// <value>the set</value>
	public virtual Collection<string> Modified {
		get {
			Collection<string> result = modified;
			if (result == null) {
				result = Collections.EmptyList<string>();
				modified = result;
			}
			return result;
		}
	}

	/// <summary>
	/// Retrieves the <c>java.util.Collection</c> of repository-relative paths
	/// of files that were deleted.
	/// </summary>
	/// <value>the set</value>
	public virtual Collection<string> Deleted {
		get {
			Collection<string> result = deleted;
			if (result == null) {
				result = Collections.EmptyList<string>();
				deleted = result;
			}
			return result;
		}
	}

	public override System.Type ListenerType => typeof(IWorkingTreeModifiedListener);

	public override void Dispatch(IWorkingTreeModifiedListener listener) {
		listener.OnWorkingTreeModified(this);
	}
}
