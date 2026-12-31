/*
 * Copyright (C) 2015, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/// <summary>Internal API to assist <c>org.eclipse.jgit.http.server</c>.</summary>
/// <remarks>Do not call.</remarks>
public class InternalHttpServerGlue {
	/// <summary>Apply a default user agent for a request.</summary>
	/// <param name="up">current UploadPack instance.</param>
	/// <param name="agent">user agent string from the HTTP headers.</param>
	public static void SetPeerUserAgent(UploadPack up, string agent) {
		up.userAgent = agent;
	}

	/// <summary>Apply a default user agent for a request.</summary>
	/// <param name="rp">current ReceivePack instance.</param>
	/// <param name="agent">user agent string from the HTTP headers.</param>
	public static void SetPeerUserAgent(ReceivePack rp, string agent) {
		rp.userAgent = agent;
	}

	private InternalHttpServerGlue() {
	}
}
