/*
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
using TransportException = NGit.Errors.TransportException;

/// <summary>Lists known refs from the remote and sends objects to the remote.</summary>
/// <seealso cref="Transport"/>
/// <remarks>
/// <para>
/// A push connection typically connects to the <c>git-receive-pack</c>
/// service running where the remote repository is stored. This provides a
/// one-way object transfer service to copy objects from the local repository
/// into the remote repository, as well as a way to modify the refs stored by the
/// remote repository.
/// </para><para>
/// Instances of a PushConnection must be created by a
/// <see cref="Transport"/> that implements a specific
/// object transfer protocol that both sides of the connection understand.
/// </para><para>
/// PushConnection instances are not thread safe and may be accessed by only one
/// thread at a time.</para>
/// </remarks>
[Sharpen.JavaName("PushConnection")]
public interface IPushConnection : IConnection {
	/// <summary>
	/// Pushes to the remote repository basing on provided specification. This
	/// possibly result in update/creation/deletion of refs on remote repository
	/// and sending objects that remote repository need to have a consistent
	/// objects graph from new refs.
	/// </summary>
	/// <param name="monitor">
	/// progress monitor to update the end-user about the amount of
	///            work completed, or to indicate cancellation. Implementors
	///            should poll the monitor at regular intervals to look for
	///            cancellation requests from the user.
	/// </param>
	/// <param name="refUpdates">
	/// map of remote refnames to remote refs update
	///            specifications/statuses. Can't be empty. This indicate what
	///            refs caller want to update on remote side. Only refs updates
	///            with
	///            <see cref="RemoteRefUpdate.Status.NotAttempted"/>
	///            should passed. Implementation must ensure that and appropriate
	///            status with optional message should be set during call. No
	///            refUpdate with
	///            <see cref="RemoteRefUpdate.Status.AwaitingReport"/>
	///            or
	///            <see cref="RemoteRefUpdate.Status.NotAttempted"/>
	///            can be leaved by implementation after return from this call.
	/// </param>
	/// <exception cref="TransportException">
	/// objects could not be copied due to a network failure,
	///             critical protocol error, or error on remote side, or
	///             connection was already used for push - new connection must be
	///             created. Non-critical errors concerning only isolated refs
	///             should be placed in refUpdates.
	/// </exception>
	/// <remarks>
	/// <para>
	/// Only one call per connection is allowed. Subsequent calls will result in
	/// <see cref="TransportException"/>.
	/// </para><para>
	/// Implementation may use local repository to send a minimum set of objects
	/// needed by remote repository in efficient way.
	/// <see cref="Transport.IsPushThin"/> should be
	/// honored if applicable. refUpdates should be filled with information about
	/// status of each update.</para>
	/// </remarks>
	void Push(IProgressMonitor monitor, Map<string, RemoteRefUpdate> refUpdates);

	/// <summary>
	/// Pushes to the remote repository basing on provided specification. This
	/// possibly result in update/creation/deletion of refs on remote repository
	/// and sending objects that remote repository need to have a consistent
	/// objects graph from new refs.
	/// </summary>
	/// <param name="monitor">
	/// progress monitor to update the end-user about the amount of
	///            work completed, or to indicate cancellation. Implementors
	///            should poll the monitor at regular intervals to look for
	///            cancellation requests from the user.
	/// </param>
	/// <param name="refUpdates">
	/// map of remote refnames to remote refs update
	///            specifications/statuses. Can't be empty. This indicate what
	///            refs caller want to update on remote side. Only refs updates
	///            with
	///            <see cref="RemoteRefUpdate.Status.NotAttempted"/>
	///            should passed. Implementation must ensure that and appropriate
	///            status with optional message should be set during call. No
	///            refUpdate with
	///            <see cref="RemoteRefUpdate.Status.AwaitingReport"/>
	///            or
	///            <see cref="RemoteRefUpdate.Status.NotAttempted"/>
	///            can be leaved by implementation after return from this call.
	/// </param>
	/// <param name="out">output stream to write sideband messages to</param>
	/// <exception cref="TransportException">
	/// objects could not be copied due to a network failure,
	///             critical protocol error, or error on remote side, or
	///             connection was already used for push - new connection must be
	///             created. Non-critical errors concerning only isolated refs
	///             should be placed in refUpdates.
	/// </exception>
	/// <remarks>
	/// <para>
	/// Only one call per connection is allowed. Subsequent calls will result in
	/// <see cref="TransportException"/>.
	/// </para><para>
	/// Implementation may use local repository to send a minimum set of objects
	/// needed by remote repository in efficient way.
	/// <see cref="Transport.IsPushThin"/> should be
	/// honored if applicable. refUpdates should be filled with information about
	/// status of each update.</para>
	/// </remarks>
	void Push(IProgressMonitor monitor, Map<string, RemoteRefUpdate> refUpdates, OutputStream @out);
}
