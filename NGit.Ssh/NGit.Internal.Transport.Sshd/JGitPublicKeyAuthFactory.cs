/*
 * Copyright (C) 2018, 2021 Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd;

using Sharpen;
using IClientSession = SshdSharp.Client.Session.IClientSession;
using ISignature = SshdSharp.Common.Signature.ISignature;
using UserAuthPublicKey = SshdSharp.Client.Auth.Pubkey.UserAuthPublicKey;
using UserAuthPublicKeyFactory = SshdSharp.Client.Auth.Pubkey.UserAuthPublicKeyFactory;

/// <summary>A customized authentication factory for public key user authentication.</summary>
public class JGitPublicKeyAuthFactory : UserAuthPublicKeyFactory {
	/// <summary>The singleton <see cref="JGitPublicKeyAuthFactory"/>.</summary>
	[Sharpen.JavaName("FACTORY")] public static readonly JGitPublicKeyAuthFactory Factory = new JGitPublicKeyAuthFactory();

	private JGitPublicKeyAuthFactory() {
	}

	public override UserAuthPublicKey CreateUserAuth(IClientSession session) {
		return new JGitPublicKeyAuthentication(SignatureFactories);
	}
}
