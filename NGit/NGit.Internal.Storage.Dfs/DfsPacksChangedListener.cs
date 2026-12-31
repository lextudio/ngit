/*
 * Copyright (C) 2011, Google Inc. and others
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

/// <summary>Receives <see cref="DfsPacksChangedEvent"/>s.</summary>
[Sharpen.JavaName("DfsPacksChangedListener")]
public interface IDfsPacksChangedListener : IRepositoryListener {
	/// <summary>Invoked when all packs in a repository are listed.</summary>
	/// <param name="event">information about the packs.</param>
	void OnPacksChanged(DfsPacksChangedEvent @event);

	/// <summary>A listener that calls what it is given.</summary>
	public sealed class Handlers : IDfsPacksChangedListener {
		public System.Action<DfsPacksChangedEvent> WhenPacksChanged { get; set; }
		public void OnPacksChanged(DfsPacksChangedEvent a0) => WhenPacksChanged?.Invoke(a0);
	}
}

public sealed class DfsPacksChangedListenerLambda(System.Action<DfsPacksChangedEvent> body) : IDfsPacksChangedListener {
	public void OnPacksChanged(DfsPacksChangedEvent a0) {
		body(a0);
	}
}
