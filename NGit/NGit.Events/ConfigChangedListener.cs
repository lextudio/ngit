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

/// <summary>Receives <see cref="ConfigChangedEvent"/>s.</summary>
public interface ConfigChangedListener : RepositoryListener {
	/// <summary>Invoked when any change is made to the configuration.</summary>
	/// <param name="event">information about the changes.</param>
	void OnConfigChanged(ConfigChangedEvent @event);
}

public sealed class ConfigChangedListenerLambda(System.Action<ConfigChangedEvent> body) : ConfigChangedListener {
	public void OnConfigChanged(ConfigChangedEvent a0) {
		body(a0);
	}
}
