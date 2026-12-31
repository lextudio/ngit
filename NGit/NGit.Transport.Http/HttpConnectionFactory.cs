/*
 * Copyright (C) 2013 Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Http;

using Sharpen;

/// <summary>
/// The interface of a factory returning
/// <see cref="IHttpConnection"/>
/// </summary>
[Sharpen.JavaName("HttpConnectionFactory")]
public interface IHttpConnectionFactory {
	/// <summary>
	/// Creates a new connection to a destination defined by a
	/// <c>java.net.URL</c>
	/// </summary>
	/// <param name="url">a <c>java.net.URL</c> object.</param>
	/// <returns>a <see cref="IHttpConnection"/></returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	IHttpConnection Create(URL url);

	/// <summary>
	/// Creates a new connection to a destination defined by a
	/// <c>java.net.URL</c> using a proxy
	/// </summary>
	/// <param name="url">a <c>java.net.URL</c> object.</param>
	/// <param name="proxy">the proxy to be used</param>
	/// <returns>a <see cref="IHttpConnection"/></returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	IHttpConnection Create(URL url, Proxy proxy);
}
