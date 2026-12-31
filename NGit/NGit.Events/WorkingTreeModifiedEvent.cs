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

/*
 * A {@link org.eclipse.jgit.events.RepositoryEvent} describing changes to the
 * working tree. It is fired whenever a
 * {@link org.eclipse.jgit.dircache.DirCacheCheckout} modifies
 * (adds/deletes/updates) files in the working tree.
 *
 * @since 4.9
 */
public class WorkingTreeModifiedEvent : RepositoryEvent<WorkingTreeModifiedListener> {
	private Collection<string> modified;

	private Collection<string> deleted;

	/*
	 * Creates a new {@link org.eclipse.jgit.events.WorkingTreeModifiedEvent}
	 * with the given collections.
	 *
	 * @param modified
	 *            repository-relative paths that were added or updated
	 * @param deleted
	 *            repository-relative paths that were deleted
	 */
	public WorkingTreeModifiedEvent(Collection<string> modified, Collection<string> deleted) {
		this.modified = modified;
		this.deleted = deleted;
	}

	/*
	 * Determines whether there are any changes recorded in this event.
	 *
	 * @return {@code true} if no files were modified or deleted, {@code false}
	 *         otherwise
	 */
	public virtual bool IsEmpty() {
		return (modified == null || modified.IsEmpty()) && (deleted == null || deleted.IsEmpty());
	}

	/*
	 * Retrieves the {@link java.util.Collection} of repository-relative paths
	 * of files that were modified (added or updated).
	 *
	 * @return the set
	 */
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

	/*
	 * Retrieves the {@link java.util.Collection} of repository-relative paths
	 * of files that were deleted.
	 *
	 * @return the set
	 */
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

	public override System.Type ListenerType => typeof(WorkingTreeModifiedListener);

	public override void Dispatch(WorkingTreeModifiedListener listener) {
		listener.OnWorkingTreeModified(this);
	}
}
