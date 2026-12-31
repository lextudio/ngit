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
	private const string SIGNATURE_END = "-----END SSH SIGNATURE-----";

	//$NON-NLS-1$
	internal static readonly byte[] MAGIC = new byte[] { unchecked((byte)('S')), unchecked((byte)('S')), unchecked((byte)('H')), unchecked((byte)('S')), unchecked((byte)('I')), unchecked((byte)('G')) };

	internal const int VERSION = 1;

	internal const string NAMESPACE = "git";

	//$NON-NLS-1$
	internal static readonly byte[] ARMOR_HEAD = Constants.SSH_SIGNATURE_PREFIX.GetBytes(StandardCharsets.US_ASCII);

	internal static readonly byte[] ARMOR_END = SIGNATURE_END.GetBytes(StandardCharsets.US_ASCII);

	private SshSignatureConstants() {
		// No instantiation
	}
}
