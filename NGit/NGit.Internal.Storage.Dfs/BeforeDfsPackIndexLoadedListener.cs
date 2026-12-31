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
using RepositoryListener = NGit.Events.RepositoryListener;

/// <summary>
/// Receives
/// <see cref="BeforeDfsPackIndexLoadedEvent"/>s.
/// </summary>
public interface BeforeDfsPackIndexLoadedListener : RepositoryListener {
	/// <summary>Invoked just before a pack index is loaded from the block cache.</summary>
	/// <param name="event">information about the packs.</param>
	void OnBeforeDfsPackIndexLoaded(BeforeDfsPackIndexLoadedEvent @event);
}

public sealed class BeforeDfsPackIndexLoadedListenerLambda(System.Action<BeforeDfsPackIndexLoadedEvent> body) : BeforeDfsPackIndexLoadedListener {
	public void OnBeforeDfsPackIndexLoaded(BeforeDfsPackIndexLoadedEvent a0) {
		body(a0);
	}
}
