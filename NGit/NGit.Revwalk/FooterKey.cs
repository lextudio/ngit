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

/*
 * Case insensitive key for a {@link org.eclipse.jgit.revwalk.FooterLine}.
 */
public sealed class FooterKey {
	/* Standard {@code Signed-off-by} */
	public static readonly FooterKey SIGNED_OFF_BY = new FooterKey("Signed-off-by");

	//$NON-NLS-1$
	/* Standard {@code Acked-by} */
	public static readonly FooterKey ACKED_BY = new FooterKey("Acked-by");

	//$NON-NLS-1$
	/* Standard {@code CC} */
	public static readonly FooterKey CC = new FooterKey("CC");

	//$NON-NLS-1$
	private readonly string name;

	internal readonly byte[] raw;

	/*
	 * Create a key for a specific footer line.
	 *
	 * @param keyName
	 *            name of the footer line.
	 */
	public FooterKey(string keyName) {
		name = keyName;
		raw = Constants.Encode(keyName.ToLowerCase(Locale.ROOT));
	}

	/*
	 * Get name of this footer line.
	 *
	 * @return name of this footer line.
	 */
	public string GetName() {
		return name;
	}

	public override string ToString() {
		return "FooterKey[" + name + "]";
	}
}
