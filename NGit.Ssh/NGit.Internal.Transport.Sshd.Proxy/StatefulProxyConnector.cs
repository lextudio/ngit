/*
 * Copyright (C) 2018, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd.Proxy;

using Sharpen;
using IClientProxyConnector = SshdSharp.Client.Session.IClientProxyConnector;
using IIoSession = SshdSharp.Common.Io.IIoSession;
using IReadable = SshdSharp.Common.Util.IReadable;

/// <summary>
/// Some proxy connections are stateful and require the exchange of multiple
/// request-reply messages. The default <see cref="IClientProxyConnector"/> has only
/// support for sending a message; replies get routed through the Ssh session,
/// and don't get back to this proxy connector. Augment the interface so that the
/// session can know when to route messages received to the proxy connector, and
/// when to start handling them itself.
/// </summary>
[Sharpen.JavaName("StatefulProxyConnector")]
public interface IStatefulProxyConnector : IClientProxyConnector {
	/// <summary>
	/// A property key for a session property defining the timeout for setting up
	/// the proxy connection.
	/// </summary>
	[Sharpen.JavaName("TIMEOUT_PROPERTY")] public static readonly string TimeoutProperty = (typeof(IStatefulProxyConnector)).GetName() + "-timeout";

	//$NON-NLS-1$
	/// <summary>Handle a received message.</summary>
	/// <param name="session">to use for writing data</param>
	/// <param name="buffer">received data</param>
	/// <exception cref="System.Exception">if data cannot be read, or the connection attempt fails</exception>
	void MessageReceived(IIoSession session, IReadable buffer);

	/// <summary>
	/// Runs <c>command</c> once the proxy connection is established. May be
	/// called multiple times; commands are run sequentially. If the proxy
	/// connection is already established, <c>command</c> is executed directly
	/// synchronously.
	/// </summary>
	/// <param name="command">operation to run</param>
	/// <exception cref="System.Exception">if the operation is run synchronously and throws an exception</exception>
	void RunWhenDone(Callable<object> command);
}
