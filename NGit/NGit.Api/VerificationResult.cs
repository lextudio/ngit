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
using ISignatureVerifier = NGit.ISignatureVerifier;
using RevObject = NGit.Revwalk.RevObject;

/// <summary>
/// A <c>VerificationResult</c> describes the outcome of a signature
/// verification.
/// </summary>
/// <seealso cref="VerifySignatureCommand"/>
[Sharpen.JavaName("VerificationResult")]
public interface IVerificationResult {
	/// <summary>
	/// If an error occurred during signature verification, this retrieves the
	/// exception.
	/// </summary>
	/// <value>the exception, or <c>null</c> if none occurred</value>
	System.Exception Exception { get; }

	/// <summary>Retrieves the signature verification result.</summary>
	/// <value>the result, or <c>null</c> if none was computed</value>
	ISignatureVerifier.SignatureVerification Verification { get; }

	/// <summary>Retrieves the git object of which the signature was verified.</summary>
	/// <value>the git object</value>
	RevObject Object { get; }
}
