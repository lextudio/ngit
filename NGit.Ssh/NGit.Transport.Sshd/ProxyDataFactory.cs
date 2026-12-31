/*
 * Copyright (C) 2018, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Sshd;

using Sharpen;

/// <summary>Interface for obtaining <see cref="ProxyData"/> to connect through some proxy.</summary>
[Sharpen.JavaName("ProxyDataFactory")]
public interface IProxyDataFactory {
	/// <summary>
	/// Get the <see cref="ProxyData"/> to connect to a proxy. It should return a
	/// new <see cref="ProxyData"/> instance every time; if the returned
	/// <see cref="ProxyData"/> contains a password, the <see cref="SshdSession"/> will clear
	/// it once it is no longer needed.
	/// </summary>
	/// <param name="remoteAddress">to connect to</param>
	/// <returns>
	/// the <see cref="ProxyData"/> or <c>null</c> if a direct connection is
	///         to be made
	/// </returns>
	ProxyData Get(InetSocketAddress remoteAddress);
}

public sealed class ProxyDataFactoryLambda(System.Func<InetSocketAddress, ProxyData> body) : IProxyDataFactory {
	public ProxyData Get(InetSocketAddress a0) {
		return body(a0);
	}
}
