/*
 * Copyright (C) 2009, Constantine Plotnikov <constantine.plotnikov@gmail.com>
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2009, Google, Inc.
 * Copyright (C) 2009, JetBrains s.r.o.
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, 2020 Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/// <summary>An abstraction of a remote "session" for executing remote commands.</summary>
[Sharpen.JavaName("RemoteSession")]
public interface IRemoteSession {
	/// <summary>
	/// Creates a new remote <c>Process</c> to execute the given command. The
	/// returned process's streams exist and are connected, and execution of the
	/// process is already started.
	/// </summary>
	/// <param name="commandName">command to execute</param>
	/// <param name="timeout">timeout value, in seconds, for creating the remote process</param>
	/// <returns>a new remote process, already started</returns>
	/// <exception cref="System.IO.IOException">
	/// may be thrown in several cases. For example, on problems
	///             opening input or output streams or on problems connecting or
	///             communicating with the remote host. For the latter two cases,
	///             a TransportException may be thrown (a subclass of
	///             java.io.IOException).
	/// </exception>
	Process Exec(string commandName, int timeout);

	/// <summary>
	/// Obtains an <see cref="IFtpChannel"/> for performing FTP operations over this
	/// <see cref="IRemoteSession"/>. The default implementation returns <c>null</c>.
	/// </summary>
	/// <value>the <see cref="IFtpChannel"/></value>
	IFtpChannel FtpChannel => null;

	/// <summary>Disconnects the remote session.</summary>
	void Disconnect();
}
