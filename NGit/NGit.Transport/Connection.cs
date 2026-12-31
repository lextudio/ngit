/*
 * Copyright (C) 2010, Google Inc.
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
using IRef = NGit.IRef;

/// <summary>Represent connection for operation on a remote repository.</summary>
/// <seealso cref="Transport"/>
/// <remarks>
/// Currently all operations on remote repository (fetch and push) provide
/// information about remote refs. Every connection is able to be closed and
/// should be closed - this is a connection client responsibility.
/// </remarks>
[Sharpen.JavaName("Connection")]
public interface IConnection : AutoCloseable {
	/// <summary>
	/// Get the complete map of refs advertised as available for fetching or
	/// pushing.
	/// </summary>
	/// <value>
	/// available/advertised refs: map of refname to ref. Never null. Not
	///         modifiable. The collection can be empty if the remote side has no
	///         refs (it is an empty/newly created repository).
	/// </value>
	Map<string, IRef> RefsMap { get; }

	/// <summary>
	/// Get the complete list of refs advertised as available for fetching or
	/// pushing.
	/// </summary>
	/// <value>
	/// available/advertised refs. Never null. Not modifiable. The
	///         collection can be empty if the remote side has no refs (it is an
	///         empty/newly created repository).
	/// </value>
	/// <remarks>
	/// The returned refs may appear in any order. If the caller needs these to
	/// be sorted, they should be copied into a new array or List and then sorted
	/// by the caller as necessary.
	/// </remarks>
	Collection<IRef> Refs { get; }

	/// <summary>Get a single advertised ref by name.</summary>
	/// <param name="name">name of the ref to obtain.</param>
	/// <returns>the requested ref; null if the remote did not advertise this ref.</returns>
	/// <remarks>
	/// The name supplied should be valid ref name. To get a peeled value for a
	/// ref (aka <c>refs/tags/v1.0^{}</c>) use the base name (without
	/// the <c>^{}</c> suffix) and look at the peeled object id.
	/// </remarks>
	IRef GetRef(string name);

	/// <summary>Get the additional messages, if any, returned by the remote process.</summary>
	/// <returns>
	/// the messages returned by the remote, most likely terminated by a
	///         newline (LF) character. The empty string is returned if the
	///         remote produced no additional messages.
	/// </returns>
	/// <remarks>
	/// <para>
	/// These messages are most likely informational or error messages, sent by
	/// the remote peer, to help the end-user correct any problems that may have
	/// prevented the operation from completing successfully. Application UIs
	/// should try to show these in an appropriate context.
	/// </para><para>
	/// The message buffer is available after <c>close()</c> has been called.
	/// Prior to closing the connection, the message buffer may be empty.</para>
	/// </remarks>
	string GetMessages();

	/// <summary>User agent advertised by the remote server.</summary>
	/// <value>
	/// agent (version of Git) running on the remote server. Null if the
	///         server does not advertise this version.
	/// </value>
	string PeerUserAgent { get; }
}
