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

/// <summary>A structure for holding GPG signature together with additional related data.</summary>
public class GpgSignature {
	private byte[] signature;

	/// <summary>Creates a new instance with the specified signature</summary>
	/// <param name="signature">the signature</param>
	public GpgSignature(byte[] signature) {
		this.signature = signature;
	}

	/// <summary>Format for Git storage.</summary>
	/// <returns>a string of the signature ready to be embedded in a Git object</returns>
	/// <remarks>
	/// This returns the ASCII Armor as per
	/// https://tools.ietf.org/html/rfc4880#section-6.2.
	/// </remarks>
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
