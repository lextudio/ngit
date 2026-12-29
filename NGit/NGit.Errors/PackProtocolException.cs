/*
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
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
 * Indicates a protocol error has occurred while fetching/pushing objects.
 */
public class PackProtocolException : TransportException {
	/*
	 * Constructs an PackProtocolException with the specified detail message
	 * prefixed with provided URI.
	 *
	 * @param uri
	 *            URI used for transport
	 * @param s
	 *            message, which may be shown to an end-user.
	 */
	public PackProtocolException(URIish uri, string s) : base(uri + ": " + s) {
		//$NON-NLS-1$
	}

	/*
	 * Constructs an PackProtocolException with the specified detail message
	 * prefixed with provided URI.
	 *
	 * @param uri
	 *            URI used for transport
	 * @param s
	 *            message, which may be shown to an end-user.
	 * @param cause
	 *            root cause exception
	 */
	public PackProtocolException(URIish uri, string s, System.Exception cause) : this(uri + ": " + s, cause) {
		//$NON-NLS-1$
	}

	/*
	 * Constructs an PackProtocolException with the specified detail message.
	 *
	 * @param s
	 *            message, which may be shown to an end-user.
	 */
	public PackProtocolException(string s) : base(s) {
	}

	/*
	 * Constructs an PackProtocolException with the specified detail message.
	 *
	 * @param s
	 *            message, which may be shown to an end-user.
	 * @param cause
	 *            root cause exception
	 */
	public PackProtocolException(string s, System.Exception cause) : base(s) {
		this.InitCause(cause);
	}
}
