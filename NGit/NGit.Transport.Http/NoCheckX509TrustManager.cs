/*
 * Copyright (C) 2016, 2020 JGit contributors
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 *
 * Contributors:
 *    Saša Živkov 2016 - initial API
 *    Thomas Wolf 2020 - extracted from HttpSupport
 */
namespace NGit.Transport.Http;

using Sharpen;

/// <summary>
/// A <c>X509TrustManager</c> that doesn't verify anything. Can be used for
/// skipping SSL checks.
/// </summary>
public class NoCheckX509TrustManager : X509TrustManager {
	public virtual X509Certificate[] GetAcceptedIssuers() {
		return null;
	}

	public virtual void CheckClientTrusted(X509Certificate[] certs, string authType) {
		// no check
	}

	public virtual void CheckServerTrusted(X509Certificate[] certs, string authType) {
		// no check
	}
}
