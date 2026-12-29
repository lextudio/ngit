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

/*
 * Indicates a remote repository does not exist.
 */
public class NoRemoteRepositoryException : TransportException {
	/*
	 * Constructs an exception indicating a repository does not exist.
	 *
	 * @param uri
	 *            URI used for transport
	 * @param s
	 *            message
	 */
	public NoRemoteRepositoryException(URIish uri, string s) : base(uri, s) {
	}

	/*
	 * Constructs an exception indicating a repository does not exist.
	 *
	 * @param uri
	 *            URI used for transport
	 * @param s
	 *            message
	 * @param cause
	 *            root cause exception
	 * @since 5.13.1
	 */
	public NoRemoteRepositoryException(URIish uri, string s, System.Exception cause) : base(uri, s, cause) {
	}
}
