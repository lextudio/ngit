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
using GpgConfig = NGit.GpgConfig;
using SignatureVerifier = NGit.SignatureVerifier;
using SignatureVerifierFactory = NGit.SignatureVerifierFactory;
using SshSignatureVerifier = NGit.Internal.Signing.Ssh.SshSignatureVerifier;

/*
 * Factory creating {@link SshSignatureVerifier}s.
 *
 * @since 7.1
 */
public sealed class SshSignatureVerifierFactory : SignatureVerifierFactory {
	public GpgConfig.GpgFormat GetType() {
		return GpgConfig.GpgFormat.SSH;
	}

	public SignatureVerifier Create() {
		return new SshSignatureVerifier();
	}
}
