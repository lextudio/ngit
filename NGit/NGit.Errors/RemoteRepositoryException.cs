/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;
using URIish = NGit.Transport.URIish;

/// <summary>Contains a message from the remote repository indicating a problem.</summary>
/// <remarks>
/// Some remote repositories may send customized error messages describing why
/// they cannot be accessed. These messages are wrapped up in this exception and
/// thrown to the caller of the transport operation.
/// </remarks>
public class RemoteRepositoryException : TransportException {
	/// <summary>Constructs a RemoteRepositoryException for a message.</summary>
	/// <param name="uri">URI used for transport</param>
	/// <param name="message">
	/// message, exactly as supplied by the remote repository. May
	///            contain LFs (newlines) if the remote formatted it that way.
	/// </param>
	public RemoteRepositoryException(URIish uri, string message) : base(uri, message) {
	}
}
