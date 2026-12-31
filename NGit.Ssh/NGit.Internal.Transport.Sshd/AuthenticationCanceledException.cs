/*
 * Copyright (C) 2020, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd;

using Sharpen;

/// <summary>An exception to report that the user canceled the SSH authentication.</summary>
public class AuthenticationCanceledException : CancellationException {
	// If this is not a CancellationException sshd will try other authentication
	// mechanisms.
	/// <summary>Creates a new <see cref="AuthenticationCanceledException"/>.</summary>
	public AuthenticationCanceledException() : base(SshdText.Get().authenticationCanceled) {
	}
}
