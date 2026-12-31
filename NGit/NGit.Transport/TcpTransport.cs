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
using Repository = NGit.Repository;

/// <summary>
/// The base class for transports based on TCP sockets. This class
/// holds settings common for all TCP based transports.
/// </summary>
public abstract class TcpTransport : Transport {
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
	protected internal TcpTransport(Repository local, URIish uri) : base(local, uri) {
	}

	/// <summary>Create a new transport instance without a local repository.</summary>
	/// <param name="uri">
	/// the URI used to access the remote repository. This must be the
	///            URI passed to <see cref="Transport.Open"/>.
	/// </param>
	protected internal TcpTransport(URIish uri) : base(uri) {
	}
}
