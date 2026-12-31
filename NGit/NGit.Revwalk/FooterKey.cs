/*
 * Copyright (C) 2009, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using Constants = NGit.Constants;

/// <summary>Case insensitive key for a <see cref="FooterLine"/>.</summary>
public sealed class FooterKey {
	/// <summary>Standard <c>Signed-off-by</c></summary>
	[Sharpen.JavaName("SIGNED_OFF_BY")] public static readonly FooterKey SignedOffBy = new FooterKey("Signed-off-by");

	//$NON-NLS-1$
	/// <summary>Standard <c>Acked-by</c></summary>
	[Sharpen.JavaName("ACKED_BY")] public static readonly FooterKey AckedBy = new FooterKey("Acked-by");

	//$NON-NLS-1$
	/// <summary>Standard <c>CC</c></summary>
	[Sharpen.JavaName("CC")] public static readonly FooterKey Cc = new FooterKey("CC");

	//$NON-NLS-1$
	private readonly string name;

	internal readonly byte[] raw;

	/// <summary>Create a key for a specific footer line.</summary>
	/// <param name="keyName">name of the footer line.</param>
	public FooterKey(string keyName) {
		name = keyName;
		raw = Constants.Encode(keyName.ToLowerCase(Locale.ROOT));
	}

	/// <summary>Get name of this footer line.</summary>
	/// <value>name of this footer line.</value>
	public string Name => name;

	public override string ToString() {
		return "FooterKey[" + name + "]";
	}
}
