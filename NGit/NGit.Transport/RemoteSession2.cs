/*
 * Copyright (C) 2020, Thomas Wolf <thomas.wolf@paranor.ch> and others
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
/// A <see cref="IRemoteSession"/> that supports passing environment variables to
/// commands.
/// </summary>
[Sharpen.JavaName("RemoteSession2")]
public interface IRemoteSession2 : IRemoteSession {
	/// <summary>
	/// Creates a new remote <c>Process</c> to execute the given command. The
	/// returned process's streams exist and are connected, and execution of the
	/// process is already started.
	/// </summary>
	/// <param name="commandName">command to execute</param>
	/// <param name="environment">environment variables to pass on</param>
	/// <param name="timeout">timeout value, in seconds, for creating the remote process</param>
	/// <returns>a new remote process, already started</returns>
	/// <exception cref="System.IO.IOException">
	/// may be thrown in several cases. For example, on problems
	///             opening input or output streams or on problems connecting or
	///             communicating with the remote host. For the latter two cases,
	///             a TransportException may be thrown (a subclass of
	///             java.io.IOException).
	/// </exception>
	Process Exec(string commandName, Map<string, string> environment, int timeout);
}
