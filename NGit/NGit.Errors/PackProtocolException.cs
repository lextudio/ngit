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

/// <summary>Indicates a protocol error has occurred while fetching/pushing objects.</summary>
public class PackProtocolException : TransportException {
	/// <summary>
	/// Constructs an PackProtocolException with the specified detail message
	/// prefixed with provided URI.
	/// </summary>
	/// <param name="uri">URI used for transport</param>
	/// <param name="s">message, which may be shown to an end-user.</param>
	public PackProtocolException(URIish uri, string s) : base(uri + ": " + s) {
		//$NON-NLS-1$
	}

	/// <summary>
	/// Constructs an PackProtocolException with the specified detail message
	/// prefixed with provided URI.
	/// </summary>
	/// <param name="uri">URI used for transport</param>
	/// <param name="s">message, which may be shown to an end-user.</param>
	/// <param name="cause">root cause exception</param>
	public PackProtocolException(URIish uri, string s, System.Exception cause) : this(uri + ": " + s, cause) {
		//$NON-NLS-1$
	}

	/// <summary>Constructs an PackProtocolException with the specified detail message.</summary>
	/// <param name="s">message, which may be shown to an end-user.</param>
	public PackProtocolException(string s) : base(s) {
	}

	/// <summary>Constructs an PackProtocolException with the specified detail message.</summary>
	/// <param name="s">message, which may be shown to an end-user.</param>
	/// <param name="cause">root cause exception</param>
	public PackProtocolException(string s, System.Exception cause) : base(s) {
		this.InitCause(cause);
	}
}
