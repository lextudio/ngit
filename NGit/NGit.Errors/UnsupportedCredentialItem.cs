/*
 * Copyright (C) 2010, Christian Halstrick <christian.halstrick@sap.com>,
 * Copyright (C) 2010, Stefan Lay <stefan.lay@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;
using CredentialItem = NGit.Transport.CredentialItem;
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using URIish = NGit.Transport.URIish;

/// <summary>
/// An exception thrown when a <see cref="CredentialItem"/>
/// is requested from a <see cref="CredentialsProvider"/>
/// which is not supported by this provider.
/// </summary>
public class UnsupportedCredentialItem : Sharpen.RuntimeException {
	/// <summary>
	/// Constructs an UnsupportedCredentialItem with the specified detail message
	/// prefixed with provided URI.
	/// </summary>
	/// <param name="uri">URI used for transport</param>
	/// <param name="s">message</param>
	public UnsupportedCredentialItem(URIish uri, string s) : base(uri.SetPass(null) + ": " + s) {
		//$NON-NLS-1$
	}
}
