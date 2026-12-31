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

/// <summary>Describes a change to one or more references of a repository.</summary>
public class RefsChangedEvent : RepositoryEvent<IRefsChangedListener> {
	public override System.Type ListenerType => typeof(IRefsChangedListener);

	public override void Dispatch(IRefsChangedListener listener) {
		listener.OnRefsChanged(this);
	}
}
