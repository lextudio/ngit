/*
 * Copyright (C) 2018, Salesforce. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/*
 * A structure for holding GPG signature together with additional related data.
 *
 * @since 5.3
 */
public class GpgSignature {
	private byte[] signature;

	/*
	 * Creates a new instance with the specified signature
	 *
	 * @param signature
	 *            the signature
	 */
	public GpgSignature(byte[] signature) {
		this.signature = signature;
	}

	/*
	 * Format for Git storage.
	 * <p>
	 * This returns the ASCII Armor as per
	 * https://tools.ietf.org/html/rfc4880#section-6.2.
	 * </p>
	 *
	 * @return a string of the signature ready to be embedded in a Git object
	 */
	public virtual string ToExternalString() {
		return Strings.New(signature, StandardCharsets.US_ASCII);
	}

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		r.Append("GpgSignature[");
		r.Append(this.signature != null ? "length " + signature.Length : "null");
		r.Append("]");
		return r.ToString();
	}
}
