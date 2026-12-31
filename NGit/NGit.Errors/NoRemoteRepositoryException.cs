/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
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

/// <summary>Indicates a remote repository does not exist.</summary>
public class NoRemoteRepositoryException : TransportException {
	/// <summary>Constructs an exception indicating a repository does not exist.</summary>
	/// <param name="uri">URI used for transport</param>
	/// <param name="s">message</param>
	public NoRemoteRepositoryException(URIish uri, string s) : base(uri, s) {
	}

	/// <summary>Constructs an exception indicating a repository does not exist.</summary>
	/// <param name="uri">URI used for transport</param>
	/// <param name="s">message</param>
	/// <param name="cause">root cause exception</param>
	public NoRemoteRepositoryException(URIish uri, string s, System.Exception cause) : base(uri, s, cause) {
	}
}
