/*
 * Copyright (C) 2020 Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Http;

using Sharpen;
using TransportHttp = NGit.Transport.TransportHttp;

/// <summary>
/// A <see cref="IHttpConnectionFactory"/> that supports client-side sessions that can
/// maintain state and configure connections.
/// </summary>
[Sharpen.JavaName("HttpConnectionFactory2")]
public interface IHttpConnectionFactory2 : IHttpConnectionFactory {
	/// <summary>
	/// Creates a new <see cref="IHttpConnectionFactory2.IGitSession"/> instance that can be used with
	/// connections created by this <see cref="IHttpConnectionFactory"/> instance.
	/// </summary>
	/// <returns>a new <see cref="IHttpConnectionFactory2.IGitSession"/></returns>
	IHttpConnectionFactory2.IGitSession NewSession();

	/// <summary>
	/// A <c>GitSession</c> groups the multiple HTTP connections
	/// <see cref="TransportHttp">TransportHttp</see> uses for
	/// the requests it makes during a git fetch or push. A <c>GitSession</c>
	/// can maintain client-side HTTPS state and can configure individual
	/// connections.
	/// </summary>
	[Sharpen.JavaName("GitSession")]
	public interface IGitSession {
		/// <summary>Configure a just created <see cref="IHttpConnection"/>.</summary>
		/// <param name="connection">
		/// to configure; created by the same
		///            <see cref="IHttpConnectionFactory"/> instance
		/// </param>
		/// <param name="sslVerify">whether SSL is to be verified</param>
		/// <returns>the configured <c>connection</c></returns>
		/// <exception cref="System.IO.IOException">if the connection cannot be configured</exception>
		/// <remarks>Throws <c>GeneralSecurityException</c> if the connection cannot be configured</remarks>
		IHttpConnection Configure(IHttpConnection connection, bool sslVerify);

		/// <summary>Closes the <see cref="IHttpConnectionFactory2.IGitSession"/>, releasing any internal state.</summary>
		void Close();
	}
}
