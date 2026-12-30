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
using Signer = NGit.Signer;
using SignerFactory = NGit.SignerFactory;
using SshSigner = NGit.Internal.Signing.Ssh.SshSigner;

/*
 * Factory creating {@link SshSigner}s.
 *
 * @since 7.1
 */
public sealed class SshSignerFactory : SignerFactory {
	public GpgConfig.GpgFormat GetType() {
		return GpgConfig.GpgFormat.SSH;
	}

	public Signer Create() {
		return new SshSigner();
	}
}
