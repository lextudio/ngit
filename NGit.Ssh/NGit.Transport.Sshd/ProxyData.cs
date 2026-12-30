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

/*
 * A DTO encapsulating the data needed to connect through a proxy server.
 *
 * @since 5.2
 */
public class ProxyData {
	private readonly Proxy proxy;

	private readonly string proxyUser;

	private readonly char[] proxyPassword;

	/*
	 * Creates a new {@link ProxyData} instance without user name or password.
	 *
	 * @param proxy
	 *            to connect to; must not be {@link java.net.Proxy.Type#DIRECT}
	 *            and must have an {@link InetSocketAddress}.
	 */
	public ProxyData(Proxy proxy) : this(proxy, null, null) {
	}

	/*
	 * Creates a new {@link ProxyData} instance.
	 *
	 * @param proxy
	 *            to connect to; must not be {@link java.net.Proxy.Type#DIRECT}
	 *            and must have an {@link InetSocketAddress}.
	 * @param proxyUser
	 *            to use for log-in to the proxy, may be {@code null}
	 * @param proxyPassword
	 *            to use for log-in to the proxy, may be {@code null}
	 */
	public ProxyData(Proxy proxy, string proxyUser, char[] proxyPassword) {
		this.proxy = proxy;
		if (!(proxy.Address() is InetSocketAddress)) {
			// Internal error not translated
			throw new System.ArgumentException("Proxy does not have an InetSocketAddress");
			//$NON-NLS-1$
		}
		this.proxyUser = proxyUser;
		this.proxyPassword = proxyPassword == null ? null : ((char[])proxyPassword.Clone());
	}

	/*
	 * Obtains the remote {@link InetSocketAddress} of the proxy to connect to.
	 *
	 * @return the remote address of the proxy
	 */
	public virtual Proxy GetProxy() {
		return proxy;
	}

	/*
	 * Obtains the user to log in at the proxy with.
	 *
	 * @return the user name, or {@code null} if none
	 */
	public virtual string GetUser() {
		return proxyUser;
	}

	/*
	 * Obtains a copy of the internally stored password.
	 *
	 * @return the password or {@code null} if none
	 */
	public virtual char[] GetPassword() {
		return proxyPassword == null ? null : ((char[])proxyPassword.Clone());
	}

	/*
	 * Clears the stored password, if any.
	 */
	public virtual void ClearPassword() {
		if (proxyPassword != null) {
			Arrays.Fill(proxyPassword, '\u0000');
		}
	}
}
