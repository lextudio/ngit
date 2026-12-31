/*
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2009, Robin Rosenberg <robin.rosenberg@dewire.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/// <summary>
/// Result of push operation to the remote repository. Holding information of
/// <see cref="OperationResult"/> and remote refs updates
/// status.
/// </summary>
/// <seealso cref="Transport.Push"/>
public class PushResult : OperationResult {
	private Map<string, RemoteRefUpdate> remoteUpdates = Collections.EmptyMap<string, RemoteRefUpdate>();

	/// <summary>
	/// Get status of remote refs updates. Together with
	/// <see cref="OperationResult.AdvertisedRefs"/> it provides full description/status of each
	/// ref update.
	/// </summary>
	/// <value>collection of remote refs updates</value>
	/// <remarks>Returned collection is not sorted in any order.</remarks>
	public virtual Collection<RemoteRefUpdate> RemoteUpdates => Collections.UnmodifiableCollection<RemoteRefUpdate>(remoteUpdates.Values());

	/// <summary>
	/// Get status of specific remote ref update by remote ref name. Together
	/// with <see cref="OperationResult.GetAdvertisedRef"/> it provide full description/status
	/// of this ref update.
	/// </summary>
	/// <param name="refName">remote ref name</param>
	/// <returns>status of remote ref update</returns>
	public virtual RemoteRefUpdate GetRemoteUpdate(string refName) {
		return remoteUpdates.Get(refName);
	}

	internal virtual void SetRemoteUpdates(Map<string, RemoteRefUpdate> remoteUpdates) {
		this.remoteUpdates = remoteUpdates;
	}
}
