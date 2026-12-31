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

/// <summary>
/// A default implementation of a <see cref="IProxyDataFactory"/> based on the standard
/// <c>java.net.ProxySelector</c>.
/// </summary>
public class DefaultProxyDataFactory : IProxyDataFactory {
	public virtual ProxyData Get(InetSocketAddress remoteAddress) {
		try {
			List<Proxy> proxies = ProxySelector.GetDefault().Select(new URI("socket://" + remoteAddress.GetHostString()));
			//$NON-NLS-1$
			ProxyData data = GetData(proxies, ProxyType.SOCKS);
			if (data == null) {
				proxies = ProxySelector.GetDefault().Select(new URI(ProxyType.HTTP.Name(), "//" + remoteAddress.GetHostString(), null));
				data = GetData(proxies, ProxyType.HTTP);
			}
			return data;
		}
		catch (URISyntaxException e) {
			return null;
		}
	}

	private ProxyData GetData(List<Proxy> proxies, Sharpen.ProxyType type) {
		Proxy proxy = proxies.Stream().Filter(new PredicateLambda<Proxy>((p) => type == p.Type())).FindFirst().OrElse(null);
		if (proxy == null) {
			return null;
		}
		SocketAddress address = proxy.Address();
		if (!(address is InetSocketAddress)) {
			return null;
		}
		switch (type.Ordinal()) {
		case 1 /* HTTP */:
			return new ProxyData(proxy);
		case 2 /* SOCKS */:
			return new ProxyData(proxy);
		default:
			return null;
		}
	}
}
