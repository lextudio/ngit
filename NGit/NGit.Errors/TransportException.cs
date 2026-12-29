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
public class TransportException : System.IO.IOException {
	/*
	 * Constructs an TransportException with the specified detail message
	 * prefixed with provided URI.
	 *
	 * @param uri
	 *            URI used for transport
	 * @param s
	 *            message
	 */
	public TransportException(URIish uri, string s) : base(uri.SetPass(null) + ": " + s) {
		//$NON-NLS-1$
	}

	/*
	 * Constructs an TransportException with the specified detail message
	 * prefixed with provided URI.
	 *
	 * @param uri
	 *            URI used for transport
	 * @param s
	 *            message
	 * @param cause
	 *            root cause exception
	 */
	public TransportException(URIish uri, string s, System.Exception cause) : this(uri.SetPass(null) + ": " + s, cause) {
		//$NON-NLS-1$
	}

	/*
	 * Constructs an TransportException with the specified detail message.
	 *
	 * @param s
	 *            message
	 */
	public TransportException(string s) : base(s) {
	}

	/*
	 * Constructs an TransportException with the specified detail message.
	 *
	 * @param s
	 *            message
	 * @param cause
	 *            root cause exception
	 */
	public TransportException(string s, System.Exception cause) : base(s) {
		this.InitCause(cause);
	}
}
