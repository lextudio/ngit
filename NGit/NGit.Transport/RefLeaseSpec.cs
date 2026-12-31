/*
 * Copyright (C) 2017 Two Sigma Open Source and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/// <summary>Describes the expected value for a ref being pushed.</summary>
public class RefLeaseSpec {
	/// <summary>Name of the ref whose value we want to check.</summary>
	private readonly string @ref;

	/// <summary>Local commitish to get expected value from.</summary>
	private readonly string expected;

	/// <summary>Constructor for RefLeaseSpec.</summary>
	/// <param name="ref">ref being pushed</param>
	/// <param name="expected">the expected value of the ref</param>
	public RefLeaseSpec(string @ref, string expected) {
		this.@ref = @ref;
		this.expected = expected;
	}

	/// <summary>Get the ref to protect.</summary>
	/// <value>name of ref to check.</value>
	public virtual string Ref => @ref;

	/// <summary>
	/// Get the expected value of the ref, in the form
	/// of a local committish
	/// </summary>
	/// <value>expected ref value.</value>
	public virtual string Expected => expected;

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		r.Append(Ref);
		r.Append(':');
		r.Append(Expected);
		return r.ToString();
	}
}
