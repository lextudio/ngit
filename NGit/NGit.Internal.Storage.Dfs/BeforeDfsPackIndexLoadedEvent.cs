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
using Repository = NGit.Repository;

/// <summary>
/// Describes the <see cref="DfsPackFile"/> just
/// before its index is loaded. Currently, DfsPackFile directly dispatches the
/// event on <see cref="Repository.GetGlobalListenerList"/>. Which
/// means the call to <see cref="global::NGit.Events.RepositoryEvent{T}.Repository"/> will always return null.
/// </summary>
public class BeforeDfsPackIndexLoadedEvent : global::NGit.Events.RepositoryEvent<IBeforeDfsPackIndexLoadedListener> {
	private readonly DfsPackFile pack;

	/// <summary>A new event triggered before a PackFile index is loaded.</summary>
	/// <param name="pack">the pack</param>
	public BeforeDfsPackIndexLoadedEvent(DfsPackFile pack) {
		this.pack = pack;
	}

	/// <summary>Get the PackFile containing the index that will be loaded.</summary>
	/// <value>the PackFile containing the index that will be loaded.</value>
	public virtual DfsPackFile PackFile => pack;

	public override System.Type ListenerType => typeof(IBeforeDfsPackIndexLoadedListener);

	public override void Dispatch(IBeforeDfsPackIndexLoadedListener listener) {
		listener.OnBeforeDfsPackIndexLoaded(this);
	}
}
