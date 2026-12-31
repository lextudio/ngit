/*
 * Copyright (C) 2021, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Sshd.Agent;

using Sharpen;

/// <summary>
/// Simple interface for connecting to something and making RPC-style
/// request-reply calls.
/// </summary>
/// <seealso cref="IConnectorFactory"/>
[Sharpen.JavaName("Connector")]
public interface IConnector : Closeable {
	/// <summary>
	/// Connects to an SSH agent if there is one running. If called when already
	/// connected just returns <c>true</c>.
	/// </summary>
	/// <returns>
	/// <c>true</c> if an SSH agent is available and connected,
	///         <c>false</c> if no SSH agent is available
	/// </returns>
	/// <exception cref="System.IO.IOException">if connecting to the SSH agent failed</exception>
	bool Connect();

	/// <summary>Performs a remote call to the SSH agent and returns the result.</summary>
	/// <param name="command">to send</param>
	/// <param name="message">
	/// to send; must have at least 5 bytes, and must have 5 unused
	///            bytes at the front.
	/// </param>
	/// <returns>the result received</returns>
	/// <exception cref="System.IO.IOException">if an error occurs</exception>
	byte[] Rpc(byte command, byte[] message);

	/// <summary>
	/// Performs a remote call sending only a command without any parameters to
	/// the SSH agent and returns the result.
	/// </summary>
	/// <param name="command">to send</param>
	/// <returns>the result received</returns>
	/// <exception cref="System.IO.IOException">if an error occurs</exception>
	byte[] Rpc(byte command) {
		return Rpc(command, new byte[5]);
	}
}
