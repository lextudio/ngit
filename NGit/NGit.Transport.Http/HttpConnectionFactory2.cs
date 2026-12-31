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
/// A <see cref="HttpConnectionFactory"/> that supports client-side sessions that can
/// maintain state and configure connections.
/// </summary>
public interface HttpConnectionFactory2 : HttpConnectionFactory {
	/// <summary>
	/// Creates a new <see cref="HttpConnectionFactory2.GitSession"/> instance that can be used with
	/// connections created by this <see cref="HttpConnectionFactory"/> instance.
	/// </summary>
	/// <returns>a new <see cref="HttpConnectionFactory2.GitSession"/></returns>
	HttpConnectionFactory2.GitSession NewSession();

	/// <summary>
	/// A <c>GitSession</c> groups the multiple HTTP connections
	/// <see cref="TransportHttp">TransportHttp</see> uses for
	/// the requests it makes during a git fetch or push. A <c>GitSession</c>
	/// can maintain client-side HTTPS state and can configure individual
	/// connections.
	/// </summary>
	public interface GitSession {
		/// <summary>Configure a just created <see cref="HttpConnection"/>.</summary>
		/// <param name="connection">
		/// to configure; created by the same
		///            <see cref="HttpConnectionFactory"/> instance
		/// </param>
		/// <param name="sslVerify">whether SSL is to be verified</param>
		/// <returns>the configured <c>connection</c></returns>
		/// <exception cref="System.IO.IOException">if the connection cannot be configured</exception>
		/// <remarks>Throws <c>GeneralSecurityException</c> if the connection cannot be configured</remarks>
		HttpConnection Configure(HttpConnection connection, bool sslVerify);

		/// <summary>Closes the <see cref="HttpConnectionFactory2.GitSession"/>, releasing any internal state.</summary>
		void Close();
	}
}
