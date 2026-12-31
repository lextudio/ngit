/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2008, Mike Ralphson <mike@abacus.co.uk>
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

/// <summary>Lists known refs from the remote and copies objects of selected refs.</summary>
/// <seealso cref="Transport"/>
/// <remarks>
/// <para>
/// A fetch connection typically connects to the <c>git-upload-pack</c>
/// service running where the remote repository is stored. This provides a
/// one-way object transfer service to copy objects from the remote repository
/// into this local repository.
/// </para><para>
/// Instances of a FetchConnection must be created by a
/// <see cref="Transport"/> that implements a specific
/// object transfer protocol that both sides of the connection understand.
/// </para><para>
/// FetchConnection instances are not thread safe and may be accessed by only one
/// thread at a time.</para>
/// </remarks>
[Sharpen.JavaName("FetchConnection")]
public interface IFetchConnection : IConnection {
	/// <summary>Fetch objects we don't have but that are reachable from advertised refs.</summary>
	/// <param name="monitor">
	/// progress monitor to inform the end-user about the amount of
	///            work completed, or to indicate cancellation. Implementations
	///            should poll the monitor at regular intervals to look for
	///            cancellation requests from the user.
	/// </param>
	/// <param name="want">
	/// one or more refs advertised by this connection that the caller
	///            wants to store locally.
	/// </param>
	/// <param name="have">
	/// additional objects known to exist in the destination
	///            repository, especially if they aren't yet reachable by the ref
	///            database. Connections should take this set as an addition to
	///            what is reachable through all Refs, not in replace of it.
	/// </param>
	/// <exception cref="TransportException">
	/// objects could not be copied due to a network failure,
	///             protocol error, or error on remote side, or connection was
	///             already used for fetch.
	/// </exception>
	/// <remarks>
	/// <para>
	/// Only one call per connection is allowed. Subsequent calls will result in
	/// <see cref="TransportException"/>.
	/// </para>
	/// <para>
	/// Implementations are free to use network connections as necessary to
	/// efficiently (for both client and server) transfer objects from the remote
	/// repository into this repository. When possible implementations should
	/// avoid replacing/overwriting/duplicating an object already available in
	/// the local destination repository. Locally available objects and packs
	/// should always be preferred over remotely available objects and packs.
	/// <see cref="Transport.FetchThin"/> should be
	/// honored if applicable.
	/// </para>
	/// </remarks>
	void Fetch(IProgressMonitor monitor, Collection<IRef> want, Set<ObjectId> have);

	/// <summary>Fetch objects we don't have but that are reachable from advertised refs.</summary>
	/// <param name="monitor">
	/// progress monitor to inform the end-user about the amount of
	///            work completed, or to indicate cancellation. Implementations
	///            should poll the monitor at regular intervals to look for
	///            cancellation requests from the user.
	/// </param>
	/// <param name="want">
	/// one or more refs advertised by this connection that the caller
	///            wants to store locally.
	/// </param>
	/// <param name="have">
	/// additional objects known to exist in the destination
	///            repository, especially if they aren't yet reachable by the ref
	///            database. Connections should take this set as an addition to
	///            what is reachable through all Refs, not in replace of it.
	/// </param>
	/// <param name="out">OutputStream to write sideband messages to</param>
	/// <exception cref="TransportException">
	/// objects could not be copied due to a network failure,
	///             protocol error, or error on remote side, or connection was
	///             already used for fetch.
	/// </exception>
	/// <remarks>
	/// <para>
	/// Only one call per connection is allowed. Subsequent calls will result in
	/// <see cref="TransportException"/>.
	/// </para>
	/// <para>
	/// Implementations are free to use network connections as necessary to
	/// efficiently (for both client and server) transfer objects from the remote
	/// repository into this repository. When possible implementations should
	/// avoid replacing/overwriting/duplicating an object already available in
	/// the local destination repository. Locally available objects and packs
	/// should always be preferred over remotely available objects and packs.
	/// <see cref="Transport.FetchThin"/> should be
	/// honored if applicable.
	/// </para>
	/// </remarks>
	void Fetch(IProgressMonitor monitor, Collection<IRef> want, Set<ObjectId> have, OutputStream @out);

	/// <summary>Did the last <see cref="IFetchConnection.Fetch"/> get tags?</summary>
	/// <returns>
	/// true if the last fetch call implicitly included tag objects;
	///         false if tags were not implicitly obtained.
	/// </returns>
	/// <remarks>
	/// <para>
	/// Some Git aware transports are able to implicitly grab an annotated tag if
	/// <see cref="TagOpt.AutoFollow"/> or
	/// <see cref="TagOpt.FetchTags"/> was selected and the
	/// object the tag peels to (references) was transferred as part of the last
	/// <see cref="IFetchConnection.Fetch"/> call. If it is possible
	/// for such tags to have been included in the transfer this method returns
	/// true, allowing the caller to attempt tag discovery.
	/// </para><para>
	/// By returning only true/false (and not the actual list of tags obtained)
	/// the transport itself does not need to be aware of whether or not tags
	/// were included in the transfer.</para>
	/// </remarks>
	bool DidFetchIncludeTags();

	/// <summary>
	/// Did the last <see cref="IFetchConnection.Fetch"/> validate
	/// graph?
	/// </summary>
	/// <returns>
	/// true if the last fetch had to perform a connectivity check on the
	///         client side in order to succeed; false if the last fetch assumed
	///         the remote peer supplied a complete graph.
	/// </returns>
	/// <remarks>
	/// <para>
	/// Some transports walk the object graph on the client side, with the client
	/// looking for what objects it is missing and requesting them individually
	/// from the remote peer. By virtue of completing the fetch call the client
	/// implicitly tested the object connectivity, as every object in the graph
	/// was either already local or was requested successfully from the peer. In
	/// such transports this method returns true.
	/// </para><para>
	/// Some transports assume the remote peer knows the Git object graph and is
	/// able to supply a fully connected graph to the client (although it may
	/// only be transferring the parts the client does not yet have). Its faster
	/// to assume such remote peers are well behaved and send the correct
	/// response to the client. In such transports this method returns false.</para>
	/// </remarks>
	bool DidFetchTestConnectivity();

	/// <summary>Set the lock message used when holding a pack out of garbage collection.</summary>
	/// <param name="message">message to use when holding a pack in place.</param>
	/// <remarks>
	/// Callers that set a lock message must ensure they call
	/// <see cref="IFetchConnection.PackLocks"/> after
	/// <see cref="IFetchConnection.Fetch"/>, even if an exception
	/// was thrown, and release the locks that are held.
	/// </remarks>
	void SetPackLockMessage(string message);

	/// <summary>
	/// All locks created by the last
	/// <see cref="IFetchConnection.Fetch"/> call.
	/// </summary>
	/// <value>
	/// collection (possibly empty) of locks created by the last call to
	///         fetch. The caller must release these after refs are updated in
	///         order to safely permit garbage collection.
	/// </value>
	Collection<IPackLock> PackLocks { get; }
}
