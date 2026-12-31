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

/// <summary>Tracks a previously registered <see cref="IRepositoryListener"/>.</summary>
public class ListenerHandle {
	private readonly ListenerList parent;

	internal readonly System.Type type;

	internal readonly IRepositoryListener listener;

	internal ListenerHandle(ListenerList parent, System.Type type, IRepositoryListener listener) {
		this.parent = parent;
		this.type = type;
		this.listener = listener;
	}

	/// <summary>Remove the listener and stop receiving events.</summary>
	public virtual void Remove() {
		parent.Remove(this);
	}

	public override string ToString() {
		return type.GetSimpleName() + "[" + listener + "]";
	}
}
