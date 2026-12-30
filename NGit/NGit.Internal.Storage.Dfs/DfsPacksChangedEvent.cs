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

/*
 * Describes a change to the list of packs in a
 * {@link org.eclipse.jgit.internal.storage.dfs.DfsRepository}.
 */
public class DfsPacksChangedEvent : global::NGit.Events.RepositoryEvent<DfsPacksChangedListener> {
	public override System.Type GetListenerType() {
		return typeof(DfsPacksChangedListener);
	}

	public override void Dispatch(DfsPacksChangedListener listener) {
		listener.OnPacksChanged(this);
	}
}
