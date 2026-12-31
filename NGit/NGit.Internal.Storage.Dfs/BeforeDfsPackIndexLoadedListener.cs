/*
 * Copyright (C) 2012, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using IRepositoryListener = NGit.Events.IRepositoryListener;

/// <summary>
/// Receives
/// <see cref="BeforeDfsPackIndexLoadedEvent"/>s.
/// </summary>
[Sharpen.JavaName("BeforeDfsPackIndexLoadedListener")]
public interface IBeforeDfsPackIndexLoadedListener : IRepositoryListener {
	/// <summary>Invoked just before a pack index is loaded from the block cache.</summary>
	/// <param name="event">information about the packs.</param>
	void OnBeforeDfsPackIndexLoaded(BeforeDfsPackIndexLoadedEvent @event);

	/// <summary>A listener that calls what it is given.</summary>
	public sealed class Handlers : IBeforeDfsPackIndexLoadedListener {
		public System.Action<BeforeDfsPackIndexLoadedEvent> WhenBeforeDfsPackIndexLoaded { get; set; }
		public void OnBeforeDfsPackIndexLoaded(BeforeDfsPackIndexLoadedEvent a0) => WhenBeforeDfsPackIndexLoaded?.Invoke(a0);
	}
}

public sealed class BeforeDfsPackIndexLoadedListenerLambda(System.Action<BeforeDfsPackIndexLoadedEvent> body) : IBeforeDfsPackIndexLoadedListener {
	public void OnBeforeDfsPackIndexLoaded(BeforeDfsPackIndexLoadedEvent a0) {
		body(a0);
	}
}
