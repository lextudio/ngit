/*
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com> and others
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
 * Receives {@link org.eclipse.jgit.events.RefsChangedEvent}s.
 */
public interface RefsChangedListener : RepositoryListener {
	/*
	 * Invoked when any reference changes.
	 *
	 * @param event
	 *            information about the changes.
	 */
	void OnRefsChanged(RefsChangedEvent @event);
}

public sealed class RefsChangedListenerLambda(System.Action<RefsChangedEvent> body) : RefsChangedListener {
	public void OnRefsChanged(RefsChangedEvent a0) {
		body(a0);
	}
}
