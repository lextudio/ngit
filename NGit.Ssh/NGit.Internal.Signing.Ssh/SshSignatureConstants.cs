/*
 * Copyright (C) 2024, Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Signing.Ssh;

using Sharpen;
using Constants = NGit.Constants;

/// <summary>Defines common constants for SSH signatures.</summary>
internal sealed class SshSignatureConstants {
	[Sharpen.JavaName("SIGNATURE_END")] private const string SignatureEnd = "-----END SSH SIGNATURE-----";

	//$NON-NLS-1$
	[Sharpen.JavaName("MAGIC")] internal static readonly byte[] Magic = new byte[] { unchecked((byte)('S')), unchecked((byte)('S')), unchecked((byte)('H')), unchecked((byte)('S')), unchecked((byte)('I')), unchecked((byte)('G')) };

	[Sharpen.JavaName("VERSION")] internal const int Version = 1;

	[Sharpen.JavaName("NAMESPACE")] internal const string Namespace = "git";

	//$NON-NLS-1$
	[Sharpen.JavaName("ARMOR_HEAD")] internal static readonly byte[] ArmorHead = Constants.SshSignaturePrefix.GetBytes(StandardCharsets.US_ASCII);

	[Sharpen.JavaName("ARMOR_END")] internal static readonly byte[] ArmorEnd = SignatureEnd.GetBytes(StandardCharsets.US_ASCII);

	private SshSignatureConstants() {
		// No instantiation
	}
}
