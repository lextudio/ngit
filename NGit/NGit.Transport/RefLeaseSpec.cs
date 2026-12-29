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

/*
 * Describes the expected value for a ref being pushed.
 *
 * @since 4.7
 */
public class RefLeaseSpec {
	/* Name of the ref whose value we want to check. */
	private readonly string @ref;

	/* Local commitish to get expected value from. */
	private readonly string expected;

	/*
	 * <p>Constructor for RefLeaseSpec.</p>
	 *
	 * @param ref
	 *            ref being pushed
	 * @param expected
	 *            the expected value of the ref
	 */
	public RefLeaseSpec(string @ref, string expected) {
		this.@ref = @ref;
		this.expected = expected;
	}

	/*
	 * Get the ref to protect.
	 *
	 * @return name of ref to check.
	 */
	public virtual string GetRef() {
		return @ref;
	}

	/*
	 * Get the expected value of the ref, in the form
	 * of a local committish
	 *
	 * @return expected ref value.
	 */
	public virtual string GetExpected() {
		return expected;
	}

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		r.Append(GetRef());
		r.Append(':');
		r.Append(GetExpected());
		return r.ToString();
	}
}
