/*
 * Copyright (C) 2011, Sasa Zivkov <sasa.zivkov@sap.com> and others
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

/// <summary>Thrown when PackParser finds an object larger than a predefined limit</summary>
public class TooLargeObjectInPackException : TransportException {
	/// <summary>
	/// Construct a too large object in pack exception when the exact size of the
	/// too large object is not available. This will be used when we find out
	/// that a delta sequence is already larger than the maxObjectSizeLimit but
	/// don't want to inflate the delta just to find out the exact size of the
	/// resulting object.
	/// </summary>
	/// <param name="maxObjectSizeLimit">the maximum object size limit</param>
	public TooLargeObjectInPackException(long maxObjectSizeLimit) : base(MessageFormat.Format(JGitText.Get().receivePackObjectTooLarge1, Long.ValueOf(maxObjectSizeLimit))) {
	}

	/// <summary>
	/// Construct a too large object in pack exception when the exact size of the
	/// too large object is known.
	/// </summary>
	/// <param name="objectSize">a long.</param>
	/// <param name="maxObjectSizeLimit">a long.</param>
	public TooLargeObjectInPackException(long objectSize, long maxObjectSizeLimit) : base(MessageFormat.Format(JGitText.Get().receivePackObjectTooLarge2, Long.ValueOf(objectSize), Long.ValueOf(maxObjectSizeLimit))) {
	}

	/// <summary>Construct a too large object in pack exception.</summary>
	/// <param name="uri">URI used for transport</param>
	/// <param name="s">message</param>
	public TooLargeObjectInPackException(URIish uri, string s) : base(uri.SetPass(null) + ": " + s) {
		//$NON-NLS-1$
	}
}
