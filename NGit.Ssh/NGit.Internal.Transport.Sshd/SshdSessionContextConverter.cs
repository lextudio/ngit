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
using ClientSession = SshdSharp.Client.Session.ClientSession;
using SshdSessionContext = NGit.Transport.Sshd.SshdSessionContext;

/*
 * Converts an Apache MINA sshd {@link ClientSession} into an immutable
 * {@link SshdSessionContext} snapshot without exposing Apache MINA sshd types.
 */
internal sealed class SshdSessionContextConverter {
	private SshdSessionContextConverter() {
		// No instantiation
	}

	internal static SshdSessionContext FromApache(ClientSession session) {
		if (session == null) {
			return null;
		}
		return SshdSessionContext.DoBuilder().ConnectAddress(session.GetConnectAddress()).LocalAddress(session.GetLocalAddress()).RemoteAddress(session.GetRemoteAddress()).Username(session.GetUsername()).ClientVersion(session.GetClientVersion()).ServerVersion(session.GetServerVersion()).SessionId(session.GetSessionId()).KexNegotiationResult(KexProposalOptionConverter.FromApacheMap(session.GetKexNegotiationResult())).Authenticated(session.IsAuthenticated()).Open(session.IsOpen()).Build();
	}
}
