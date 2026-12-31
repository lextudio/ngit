/*
 * Copyright (C) 2012, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/// <summary>Indicates that a client request has not yet been read from the wire.</summary>
public class RequestNotYetReadException : System.InvalidOperationException {
	/// <summary>Initialize with no message.</summary>
	public RequestNotYetReadException() {
		// Do not set a message.
	}

	/// <summary>Constructor for RequestNotYetReadException.</summary>
	/// <param name="msg">
	/// a message explaining the state. This message should not
	///            be shown to an end-user.
	/// </param>
	public RequestNotYetReadException(string msg) : base(msg) {
	}
}
