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
[Sharpen.JavaName("ConfigChangedListener")]
public interface IConfigChangedListener : IRepositoryListener {
	/// <summary>Invoked when any change is made to the configuration.</summary>
	/// <param name="event">information about the changes.</param>
	void OnConfigChanged(ConfigChangedEvent @event);

	/// <summary>A listener that calls what it is given.</summary>
	public sealed class Handlers : IConfigChangedListener {
		public System.Action<ConfigChangedEvent> WhenConfigChanged { get; set; }
		public void OnConfigChanged(ConfigChangedEvent a0) => WhenConfigChanged?.Invoke(a0);
	}
}

public sealed class ConfigChangedListenerLambda(System.Action<ConfigChangedEvent> body) : IConfigChangedListener {
	public void OnConfigChanged(ConfigChangedEvent a0) {
		body(a0);
	}
}
