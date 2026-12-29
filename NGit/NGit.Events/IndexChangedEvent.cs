/*
 * Copyright (C) 2010, Google Inc. and others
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
 * Describes a change to one or more paths in the index file.
 */
public class IndexChangedEvent : RepositoryEvent<IndexChangedListener> {
	private bool @internal;

	/*
	 * Notify that the index changed
	 *
	 * @param internal
	 *                     {@code true} if the index was changed by the same
	 *                     JGit process
	 * @since 5.0
	 */
	public IndexChangedEvent(bool @internal) {
		this.@internal = @internal;
	}

	/*
	 * Whether the index was changed by the same JGit process
	 *
	 * @return {@code true} if the index was changed by the same JGit process
	 * @since 5.0
	 */
	public virtual bool IsInternal() {
		return @internal;
	}

	public override System.Type GetListenerType() {
		return typeof(IndexChangedListener);
	}

	public override void Dispatch(IndexChangedListener listener) {
		listener.OnIndexChanged(this);
	}
}
