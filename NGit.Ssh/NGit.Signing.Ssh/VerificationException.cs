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

/// <summary>
/// An exception giving details about a failed
/// <see cref="ISigningKeyDatabase.IsAllowed"/>
/// validation.
/// </summary>
public class VerificationException : System.Exception {
	private readonly bool expired;

	private readonly string reason;

	/// <summary>Creates a new instance.</summary>
	/// <param name="expired">whether the checked public key or certificate was expired</param>
	/// <param name="reason">describing the check failure</param>
	public VerificationException(bool expired, string reason) {
		this.expired = expired;
		this.reason = reason;
	}

	public override string Message {
		get {
			return reason;
		}
	}

	/// <summary>Tells whether the check failed because the public key was expired.</summary>
	/// <value>
	/// <c>true</c> if the check failed because the public key was
	///         expired, <c>false</c> otherwise
	/// </value>
	public virtual bool IsExpired => expired;

	/// <summary>Retrieves the check failure reason.</summary>
	/// <value>the reason description</value>
	public virtual string Reason => reason;
}
