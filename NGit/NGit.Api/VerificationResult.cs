/*
 * Copyright (C) 2021, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using RevObject = NGit.Revwalk.RevObject;
using SignatureVerifier = NGit.SignatureVerifier;

/*
 * A {@code VerificationResult} describes the outcome of a signature
 * verification.
 *
 * @see VerifySignatureCommand
 *
 * @since 5.11
 */
public interface VerificationResult {
	/*
	 * If an error occurred during signature verification, this retrieves the
	 * exception.
	 *
	 * @return the exception, or {@code null} if none occurred
	 */
	System.Exception Exception { get; }

	/*
	 * Retrieves the signature verification result.
	 *
	 * @return the result, or {@code null} if none was computed
	 * @since 7.0
	 */
	SignatureVerifier.SignatureVerification Verification { get; }

	/*
	 * Retrieves the git object of which the signature was verified.
	 *
	 * @return the git object
	 */
	RevObject Object { get; }
}
