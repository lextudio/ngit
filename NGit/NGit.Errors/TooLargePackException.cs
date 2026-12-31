/*
 * Copyright (C) 2014, Sasa Zivkov <sasa.zivkov@sap.com>, SAP AG and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using URIish = NGit.Transport.URIish;

/// <summary>Thrown when a pack exceeds a given size limit</summary>
public class TooLargePackException : TransportException {
	/// <summary>Construct a too large pack exception.</summary>
	/// <param name="packSizeLimit">the pack size limit (in bytes) that was exceeded</param>
	public TooLargePackException(long packSizeLimit) : base(MessageFormat.Format(JGitText.Get().receivePackTooLarge, Long.ValueOf(packSizeLimit))) {
	}

	/// <summary>Construct a too large pack exception.</summary>
	/// <param name="uri">URI used for transport</param>
	/// <param name="s">message</param>
	public TooLargePackException(URIish uri, string s) : base(uri.SetPass(null) + ": " + s) {
		//$NON-NLS-1$
	}
}
