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
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using ObjectId = NGit.ObjectId;
using TransportException = NGit.Errors.TransportException;

/// <summary>
/// Base helper class for fetch connection implementations. Provides some common
/// typical structures and methods used during fetch connection.
/// </summary>
/// <remarks>
/// Implementors of fetch over pack-based protocols should consider using
/// <see cref="BasePackFetchConnection"/> instead.
/// </remarks>
internal abstract class BaseFetchConnection : BaseConnection, IFetchConnection {
	public void Fetch(IProgressMonitor monitor, Collection<IRef> want, Set<ObjectId> have) {
		Fetch(monitor, want, have, null);
	}

	public void Fetch(IProgressMonitor monitor, Collection<IRef> want, Set<ObjectId> have, OutputStream @out) {
		MarkStartedOperation();
		DoFetch(monitor, want, have);
	}

	/// <summary>
	/// Default implementation of <see cref="IFetchConnection.DidFetchIncludeTags"/> -
	/// returning false.
	/// </summary>
	public virtual bool DidFetchIncludeTags() {
		return false;
	}

	/// <summary>
	/// Implementation of <see cref="BaseFetchConnection.Fetch"/>
	/// without checking for multiple fetch.
	/// </summary>
	/// <param name="monitor">as in <see cref="BaseFetchConnection.Fetch"/></param>
	/// <param name="want">as in <see cref="BaseFetchConnection.Fetch"/></param>
	/// <param name="have">as in <see cref="BaseFetchConnection.Fetch"/></param>
	/// <exception cref="TransportException">
	/// as in <see cref="BaseFetchConnection.Fetch"/>, but
	///             implementation doesn't have to care about multiple
	///             <see cref="BaseFetchConnection.Fetch"/> calls, as it
	///             is checked in this class.
	/// </exception>
	protected internal abstract void DoFetch(IProgressMonitor monitor, Collection<IRef> want, Set<ObjectId> have);

	public abstract bool DidFetchTestConnectivity();

	public abstract Collection<IPackLock> PackLocks { get; }

	public abstract void SetPackLockMessage(string a0);
}
