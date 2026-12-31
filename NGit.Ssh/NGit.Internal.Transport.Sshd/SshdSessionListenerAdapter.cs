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
using KexProposalOption = SshdSharp.Common.Kex.KexProposalOption;
using Session = SshdSharp.Common.Session.Session;
using SessionListener = SshdSharp.Common.Session.SessionListener;
using SshdSessionContext = NGit.Transport.Sshd.SshdSessionContext;
using SshdSessionListener = NGit.Transport.Sshd.SshdSessionListener;

/// <summary>
/// Bridges Apache MINA sshd <see cref="SessionListener"/> callbacks to a public
/// <see cref="SshdSessionListener"/> without exposing Apache MINA sshd types.
/// </summary>
public sealed class SshdSessionListenerAdapter : SessionListener {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(SshdSessionListenerAdapter));

	private readonly SshdSessionListener listener;

	/// <summary>
	/// Creates an adapter forwarding Apache MINA sshd session events to the
	/// given listener.
	/// </summary>
	/// <param name="listener">delegate JGit <see cref="SshdSessionListener"/></param>
	public SshdSessionListenerAdapter(SshdSessionListener listener) {
		this.listener = listener;
	}

	public void SessionCreated(Session session) {
		Dispatch(session, new ConsumerLambda<SshdSessionContext>((ctx) => listener.SessionCreated(ctx)));
	}

	public void SessionPeerIdentificationLine(Session session, string line, List<string> extraLines) {
		Dispatch(session, new ConsumerLambda<SshdSessionContext>((ctx) => listener.SessionPeerIdentificationLine(ctx, line, extraLines)));
	}

	public void SessionPeerIdentificationReceived(Session session, string version, List<string> extraLines) {
		Dispatch(session, new ConsumerLambda<SshdSessionContext>((ctx) => listener.SessionPeerIdentificationReceived(ctx, version, extraLines)));
	}

	public void SessionNegotiationOptionsCreated(Session session, Map<KexProposalOption, string> proposal) {
		Dispatch(session, new ConsumerLambda<SshdSessionContext>((ctx) => listener.SessionNegotiationOptionsCreated(ctx, KexProposalOptionConverter.FromApacheMap(proposal))));
	}

	public void SessionNegotiationStart(Session session, Map<KexProposalOption, string> clientProposal, Map<KexProposalOption, string> serverProposal) {
		Dispatch(session, new ConsumerLambda<SshdSessionContext>((ctx) => listener.SessionNegotiationStart(ctx, KexProposalOptionConverter.FromApacheMap(clientProposal), KexProposalOptionConverter.FromApacheMap(serverProposal))));
	}

	public void SessionNegotiationEnd(Session session, Map<KexProposalOption, string> clientProposal, Map<KexProposalOption, string> serverProposal, Map<KexProposalOption, string> negotiatedOptions, System.Exception reason) {
		Dispatch(session, new ConsumerLambda<SshdSessionContext>((ctx) => listener.SessionNegotiationEnd(ctx, KexProposalOptionConverter.FromApacheMap(clientProposal), KexProposalOptionConverter.FromApacheMap(serverProposal), KexProposalOptionConverter.FromApacheMap(negotiatedOptions), reason)));
	}

	public void SessionEvent(Session session, SessionListener.Event @event) {
		SshdSessionListener.Event mapped = SshdSessionListenerEventConverter.FromApache(@event);
		if (mapped != null) {
			Dispatch(session, new ConsumerLambda<SshdSessionContext>((ctx) => listener.SessionEvent(ctx, mapped)));
		}
	}

	public void SessionException(Session session, System.Exception t) {
		Dispatch(session, new ConsumerLambda<SshdSessionContext>((ctx) => listener.SessionException(ctx, t)));
	}

	public void SessionDisconnect(Session session, int reason, string msg, string language, bool initiator) {
		Dispatch(session, new ConsumerLambda<SshdSessionContext>((ctx) => listener.SessionDisconnect(ctx, reason, msg, language, initiator)));
	}

	public void SessionClosed(Session session) {
		Dispatch(session, new ConsumerLambda<SshdSessionContext>((ctx) => listener.SessionClosed(ctx)));
	}

	private void Dispatch(Session session, Consumer<SshdSessionContext> action) {
		if (!(session is ClientSession clientSession)) {
			Log.Warn("Expected ClientSession, got {}", session != null ? session.GetType().GetName() : "null");
			//$NON-NLS-1$
			return;
		}
		action.Accept(SshdSessionContextConverter.FromApache(clientSession));
	}
}
