/*
 * Copyright (C) 2026 Google LLC and others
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
using SshdSessionContext = NGit.Transport.Sshd.SshdSessionContext;

/// <summary>
/// Converts an Apache MINA sshd <see cref="IClientSession"/> into an immutable
/// <see cref="SshdSessionContext"/> snapshot without exposing Apache MINA sshd types.
/// </summary>
internal sealed class SshdSessionContextConverter {
	private SshdSessionContextConverter() {
		// No instantiation
	}

	internal static SshdSessionContext FromApache(IClientSession session) {
		if (session == null) {
			return null;
		}
		return SshdSessionContext.DoBuilder().ConnectAddress(session.ConnectAddress).LocalAddress(session.LocalAddress).RemoteAddress(session.RemoteAddress).Username(session.Username).ClientVersion(session.ClientVersion).ServerVersion(session.ServerVersion).SessionId(session.SessionId).KexNegotiationResult(KexProposalOptionConverter.FromApacheMap(session.KexNegotiationResult)).Authenticated(session.IsAuthenticated).Open(session.IsOpen()).Build();
	}
}
