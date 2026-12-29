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
 * Tracks a previously registered {@link org.eclipse.jgit.events.RepositoryListener}.
 */
public class ListenerHandle {
	private readonly ListenerList parent;

	internal readonly System.Type type;

	internal readonly RepositoryListener listener;

	internal ListenerHandle(ListenerList parent, System.Type type, RepositoryListener listener) {
		this.parent = parent;
		this.type = type;
		this.listener = listener;
	}

	/*
	 * Remove the listener and stop receiving events.
	 */
	public virtual void Remove() {
		parent.Remove(this);
	}

	public override string ToString() {
		return type.GetSimpleName() + "[" + listener + "]";
	}
}
