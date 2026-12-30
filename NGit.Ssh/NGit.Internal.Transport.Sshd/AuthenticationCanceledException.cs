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

/*
 * An exception to report that the user canceled the SSH authentication.
 */
public class AuthenticationCanceledException : CancellationException {
	// If this is not a CancellationException sshd will try other authentication
	// mechanisms.
	/*
	 * Creates a new {@link AuthenticationCanceledException}.
	 */
	public AuthenticationCanceledException() : base(SshdText.Get().authenticationCanceled) {
	}
}
