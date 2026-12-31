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

/// <summary>
/// Describes a change to the list of packs in a
/// <see cref="DfsRepository"/>.
/// </summary>
public class DfsPacksChangedEvent : global::NGit.Events.RepositoryEvent<IDfsPacksChangedListener> {
	public override System.Type ListenerType => typeof(IDfsPacksChangedListener);

	public override void Dispatch(IDfsPacksChangedListener listener) {
		listener.OnPacksChanged(this);
	}
}
