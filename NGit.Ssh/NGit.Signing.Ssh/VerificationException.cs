/*
 * Copyright (C) 2024, Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Signing.Ssh;

using Sharpen;

/*
 * An exception giving details about a failed
 * {@link SigningKeyDatabase#isAllowed(org.eclipse.jgit.lib.Repository, org.eclipse.jgit.lib.GpgConfig, java.security.PublicKey, String, org.eclipse.jgit.lib.PersonIdent)}
 * validation.
 *
 * @since 7.1
 */
public class VerificationException : System.Exception {
	private readonly bool expired;

	private readonly string reason;

	/*
	 * Creates a new instance.
	 *
	 * @param expired
	 *            whether the checked public key or certificate was expired
	 * @param reason
	 *            describing the check failure
	 */
	public VerificationException(bool expired, string reason) {
		this.expired = expired;
		this.reason = reason;
	}

	public override string Message {
		get {
			return reason;
		}
	}

	/*
	 * Tells whether the check failed because the public key was expired.
	 *
	 * @return {@code true} if the check failed because the public key was
	 *         expired, {@code false} otherwise
	 */
	public virtual bool IsExpired() {
		return expired;
	}

	/*
	 * Retrieves the check failure reason.
	 *
	 * @return the reason description
	 */
	public virtual string GetReason() {
		return reason;
	}
}
