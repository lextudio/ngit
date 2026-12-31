/*
 * Copyright (C) 2009, Constantine Plotnikov <constantine.plotnikov@gmail.com>
 * Copyright (C) 2009, JetBrains s.r.o.
 * Copyright (C) 2009, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using IHttpConnectionFactory = NGit.Transport.Http.IHttpConnectionFactory;
using JDKHttpConnectionFactory = NGit.Transport.Http.JDKHttpConnectionFactory;
using Repository = NGit.Repository;

/// <summary>
/// The base class for transports that use HTTP as underlying protocol. This class
/// allows customizing HTTP connection settings.
/// </summary>
public abstract class HttpTransport : Transport {
	/// <summary>factory for creating HTTP connections</summary>
	protected internal static volatile IHttpConnectionFactory connectionFactory = new JDKHttpConnectionFactory();

	/// <summary>
	/// Get the <see cref="IHttpConnectionFactory"/>
	/// used to create new connections
	/// </summary>
	/// <returns>
	/// the <see cref="IHttpConnectionFactory"/>
	///         used to create new connections
	/// </returns>
	public static IHttpConnectionFactory GetConnectionFactory() {
		return connectionFactory;
	}

	/// <summary>
	/// Set the <see cref="IHttpConnectionFactory"/> to
	/// be used to create new connections
	/// </summary>
	/// <param name="cf">connection factory</param>
	public static void SetConnectionFactory(IHttpConnectionFactory cf) {
		connectionFactory = cf;
	}

	/// <summary>Create a new transport instance.</summary>
	/// <param name="local">
	/// the repository this instance will fetch into, or push out of.
	///            This must be the repository passed to
	///            <see cref="Transport.Open"/>.
	/// </param>
	/// <param name="uri">
	/// the URI used to access the remote repository. This must be the
	///            URI passed to <see cref="Transport.Open"/>.
	/// </param>
	protected internal HttpTransport(Repository local, URIish uri) : base(local, uri) {
	}

	/// <summary>Create a minimal HTTP transport instance not tied to a single repository.</summary>
	/// <param name="uri">a <see cref="URIish"/> object.</param>
	protected internal HttpTransport(URIish uri) : base(uri) {
	}
}
