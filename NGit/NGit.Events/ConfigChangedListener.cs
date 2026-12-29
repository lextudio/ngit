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
 * Receives {@link org.eclipse.jgit.events.ConfigChangedEvent}s.
 */
public interface ConfigChangedListener : RepositoryListener {
	/*
	 * Invoked when any change is made to the configuration.
	 *
	 * @param event
	 *            information about the changes.
	 */
	void OnConfigChanged(ConfigChangedEvent @event);
}

public sealed class ConfigChangedListenerLambda(System.Action<ConfigChangedEvent> body) : ConfigChangedListener {
	public void OnConfigChanged(ConfigChangedEvent a0) {
		body(a0);
	}
}
