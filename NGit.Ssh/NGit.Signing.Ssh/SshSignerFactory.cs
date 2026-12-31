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
using ISigner = NGit.ISigner;
using ISignerFactory = NGit.ISignerFactory;
using SshSigner = NGit.Internal.Signing.Ssh.SshSigner;

/// <summary>Factory creating <see cref="SshSigner"/>s.</summary>
public sealed class SshSignerFactory : ISignerFactory {
	public GpgConfig.GpgFormat Type => GpgConfig.GpgFormat.Ssh;

	public ISigner Create() {
		return new SshSigner();
	}
}
