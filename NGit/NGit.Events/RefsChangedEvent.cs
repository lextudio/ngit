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
 * Describes a change to one or more references of a repository.
 */
public class RefsChangedEvent : RepositoryEvent<RefsChangedListener> {
	public override System.Type GetListenerType() {
		return typeof(RefsChangedListener);
	}

	public override void Dispatch(RefsChangedListener listener) {
		listener.OnRefsChanged(this);
	}
}
