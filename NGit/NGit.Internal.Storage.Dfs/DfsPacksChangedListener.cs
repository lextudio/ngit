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
using RepositoryListener = NGit.Events.RepositoryListener;

/*
 * Receives {@link org.eclipse.jgit.internal.storage.dfs.DfsPacksChangedEvent}s.
 */
public interface DfsPacksChangedListener : RepositoryListener {
	/*
	 * Invoked when all packs in a repository are listed.
	 *
	 * @param event
	 *            information about the packs.
	 */
	void OnPacksChanged(DfsPacksChangedEvent @event);
}

public sealed class DfsPacksChangedListenerLambda(System.Action<DfsPacksChangedEvent> body) : DfsPacksChangedListener {
	public void OnPacksChanged(DfsPacksChangedEvent a0) {
		body(a0);
	}
}
