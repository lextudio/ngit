/*
 * Copyright (C) 2008, Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using ObjectId = NGit.ObjectId;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;

/*
 * Base helper class for fetch connection implementations. Provides some common
 * typical structures and methods used during fetch connection.
 * <p>
 * Implementors of fetch over pack-based protocols should consider using
 * {@link BasePackFetchConnection} instead.
 * </p>
 */
internal abstract class BaseFetchConnection : BaseConnection, FetchConnection {
	public void Fetch(ProgressMonitor monitor, Collection<Ref> want, Set<ObjectId> have) {
		Fetch(monitor, want, have, null);
	}

	public void Fetch(ProgressMonitor monitor, Collection<Ref> want, Set<ObjectId> have, OutputStream @out) {
		MarkStartedOperation();
		DoFetch(monitor, want, have);
	}

	/*
	 * {@inheritDoc}
	 *
	 * Default implementation of {@link FetchConnection#didFetchIncludeTags()} -
	 * returning false.
	 */
	public virtual bool DidFetchIncludeTags() {
		return false;
	}

	/*
	 * Implementation of {@link #fetch(ProgressMonitor, Collection, Set)}
	 * without checking for multiple fetch.
	 *
	 * @param monitor
	 *            as in {@link #fetch(ProgressMonitor, Collection, Set)}
	 * @param want
	 *            as in {@link #fetch(ProgressMonitor, Collection, Set)}
	 * @param have
	 *            as in {@link #fetch(ProgressMonitor, Collection, Set)}
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             as in {@link #fetch(ProgressMonitor, Collection, Set)}, but
	 *             implementation doesn't have to care about multiple
	 *             {@link #fetch(ProgressMonitor, Collection, Set)} calls, as it
	 *             is checked in this class.
	 */
	protected internal abstract void DoFetch(ProgressMonitor monitor, Collection<Ref> want, Set<ObjectId> have);

	public abstract bool DidFetchTestConnectivity();

	public abstract Collection<PackLock> PackLocks { get; }

	public abstract void SetPackLockMessage(string a0);
}
