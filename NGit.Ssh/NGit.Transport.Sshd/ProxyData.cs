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

/// <summary>A DTO encapsulating the data needed to connect through a proxy server.</summary>
public class ProxyData {
	private readonly global::Sharpen.Proxy proxy;

	private readonly string proxyUser;

	private readonly char[] proxyPassword;

	/// <summary>Creates a new <see cref="ProxyData"/> instance without user name or password.</summary>
	/// <param name="proxy">
	/// to connect to; must not be <c>java.net.Proxy.Type.DIRECT</c>
	///            and must have an <c>InetSocketAddress</c>.
	/// </param>
	public ProxyData(global::Sharpen.Proxy proxy) : this(proxy, null, null) {
	}

	/// <summary>Creates a new <see cref="ProxyData"/> instance.</summary>
	/// <param name="proxy">
	/// to connect to; must not be <c>java.net.Proxy.Type.DIRECT</c>
	///            and must have an <c>InetSocketAddress</c>.
	/// </param>
	/// <param name="proxyUser">to use for log-in to the proxy, may be <c>null</c></param>
	/// <param name="proxyPassword">to use for log-in to the proxy, may be <c>null</c></param>
	public ProxyData(global::Sharpen.Proxy proxy, string proxyUser, char[] proxyPassword) {
		this.proxy = proxy;
		if (!(proxy.Address() is InetSocketAddress)) {
			// Internal error not translated
			throw new System.ArgumentException("Proxy does not have an InetSocketAddress");
			//$NON-NLS-1$
		}
		this.proxyUser = proxyUser;
		this.proxyPassword = proxyPassword == null ? null : ((char[])proxyPassword.Clone());
	}

	/// <summary>Obtains the remote <c>InetSocketAddress</c> of the proxy to connect to.</summary>
	/// <value>the remote address of the proxy</value>
	public virtual global::Sharpen.Proxy Proxy => proxy;

	/// <summary>Obtains the user to log in at the proxy with.</summary>
	/// <value>the user name, or <c>null</c> if none</value>
	public virtual string User => proxyUser;

	/// <summary>Obtains a copy of the internally stored password.</summary>
	/// <value>the password or <c>null</c> if none</value>
	public virtual char[] Password => proxyPassword == null ? null : ((char[])proxyPassword.Clone());

	/// <summary>Clears the stored password, if any.</summary>
	public virtual void ClearPassword() {
		if (proxyPassword != null) {
			Arrays.Fill(proxyPassword, '\u0000');
		}
	}
}
