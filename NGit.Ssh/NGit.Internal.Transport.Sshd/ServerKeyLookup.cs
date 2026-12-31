/*
 * Copyright (C) 2018, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd;

using Sharpen;
using IClientSession = SshdSharp.Client.Session.IClientSession;

/// <summary>Offers operations to retrieve server keys from known_hosts files.</summary>
[Sharpen.JavaName("ServerKeyLookup")]
public interface IServerKeyLookup {
	/// <summary>Retrieves all public keys known for a given remote.</summary>
	/// <param name="session">
	/// needed to determine the config files if specified in the ssh
	///            config
	/// </param>
	/// <param name="remote">to find entries for</param>
	/// <returns>a possibly empty list of entries found, including revoked ones</returns>
	List<PublicKey> Lookup(IClientSession session, SocketAddress remote);
}

public sealed class ServerKeyLookupLambda(System.Func<IClientSession, SocketAddress, List<PublicKey>> body) : IServerKeyLookup {
	public List<PublicKey> Lookup(IClientSession a0, SocketAddress a1) {
		return body(a0, a1);
	}
}
