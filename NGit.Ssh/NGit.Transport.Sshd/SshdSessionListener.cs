/*
 * Copyright (C) 2026 Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Sshd;

using Sharpen;

/// <summary>
/// Listener notified of read-only lifecycle, identification, key-exchange
/// negotiation, disconnect, and exception events for SSH sessions created by
/// <see cref="SshdSessionFactory"/>. Mirrors Apache MINA sshd's
/// <c>SessionListener</c> callbacks using JGit and JDK types only.
/// Implementations should be quick and non-blocking because callbacks are
/// invoked synchronously on SSH I/O or connection threads.
/// </summary>
[Sharpen.JavaName("SshdSessionListener")]
public interface ISshdSessionListener {
	/// <summary>
	/// SSH session milestone events reported via
	/// <see cref="ISshdSessionListener.SessionEvent"/>.
	/// </summary>
	public class Event : Sharpen.Enum {
		/// <summary>
		/// Fired at the end of a key exchange once both parties have handled the
		/// peer's <c>SSH_MSG_NEWKEYS</c> message.
		/// </summary>
		[Sharpen.JavaName("KEY_ESTABLISHED")] public static readonly Event KeyEstablished = (Event)new Event().Init("KEY_ESTABLISHED", 0);

		/// <summary>Fired when the session is fully authenticated.</summary>
		[Sharpen.JavaName("AUTHENTICATED")] public static readonly Event Authenticated = (Event)new Event().Init("AUTHENTICATED", 1);

		/// <summary>
		/// Fired at the end of KEX negotiation, once both proposals have been
		/// handled and key exchange is initialized.
		/// </summary>
		[Sharpen.JavaName("KEX_COMPLETED")] public static readonly Event KexCompleted = (Event)new Event().Init("KEX_COMPLETED", 2);

		private static readonly Event[] values_ = { KeyEstablished, Authenticated, KexCompleted };

		public static Event[] Values() {
			return (Event[])values_.Clone();
		}

		public static Event ValueOf(string name) {
			return (Event)Sharpen.Enum.ValueOf(typeof(Event), name);
		}
	}

	/// <summary>A new session has just been created.</summary>
	/// <param name="context">read-only snapshot of the created SSH session</param>
	void SessionCreated(SshdSessionContext context) {
		// Default no-op
	}

	/// <summary>
	/// Read a line as part of the initial peer identification (RFC 4253 section
	/// 4.2).
	/// </summary>
	/// <param name="context">read-only snapshot of the SSH session</param>
	/// <param name="line">
	/// data read so far (may not be a full line or may be repeated
	///            due to packet segmentation and re-assembly)
	/// </param>
	/// <param name="extraLines">
	/// previous lines before this one (may be repeated due to packet
	///            segmentation and re-assembly)
	/// </param>
	void SessionPeerIdentificationLine(SshdSessionContext context, string line, List<string> extraLines) {
		// Default no-op
	}

	/// <summary>The peer's identification version was received (RFC 4253 section 4.2).</summary>
	/// <param name="context">read-only snapshot of the SSH session</param>
	/// <param name="version">retrieved identification version</param>
	/// <param name="extraLines">extra data preceding the identification</param>
	void SessionPeerIdentificationReceived(SshdSessionContext context, string version, List<string> extraLines) {
		// Default no-op
	}

	/// <summary>
	/// Invoked when the local SSH key-exchange proposal is created, exposed as a
	/// read-only snapshot.
	/// </summary>
	/// <param name="context">read-only snapshot of the SSH session</param>
	/// <param name="proposal">unmodifiable snapshot of proposals to be sent to the peer</param>
	void SessionNegotiationOptionsCreated(SshdSessionContext context, Map<KexProposalOption, string> proposal) {
		// Default no-op
	}

	/// <summary>Signals the start of key-exchange negotiation options handling.</summary>
	/// <param name="context">read-only snapshot of the SSH session</param>
	/// <param name="clientProposal">client proposal options (unmodifiable)</param>
	/// <param name="serverProposal">server proposal options (unmodifiable)</param>
	void SessionNegotiationStart(SshdSessionContext context, Map<KexProposalOption, string> clientProposal, Map<KexProposalOption, string> serverProposal) {
		// Default no-op
	}

	/// <summary>Signals the end of key-exchange negotiation options handling.</summary>
	/// <param name="context">read-only snapshot of the SSH session</param>
	/// <param name="clientProposal">client proposal options (unmodifiable)</param>
	/// <param name="serverProposal">server proposal options (unmodifiable)</param>
	/// <param name="negotiatedOptions">
	/// successfully negotiated options so far - even if an exception
	///            occurred (unmodifiable)
	/// </param>
	/// <param name="reason">negotiation end reason - <c>null</c> if successful</param>
	void SessionNegotiationEnd(SshdSessionContext context, Map<KexProposalOption, string> clientProposal, Map<KexProposalOption, string> serverProposal, Map<KexProposalOption, string> negotiatedOptions, System.Exception reason) {
		// Default no-op
	}

	/// <summary>An SSH session milestone <see cref="ISshdSessionListener.Event"/> has been triggered.</summary>
	/// <param name="context">read-only snapshot of the SSH session</param>
	/// <param name="event">generated <see cref="ISshdSessionListener.Event"/></param>
	void SessionEvent(SshdSessionContext context, ISshdSessionListener.Event @event) {
		// Default no-op
	}

	/// <summary>
	/// An exception was caught and the session will be closed (if not already
	/// so). There is no guarantee whether <see cref="ISshdSessionListener.SessionClosed"/> has already
	/// been called or will be called subsequently.
	/// </summary>
	/// <param name="context">read-only snapshot of the SSH session</param>
	/// <param name="t">caught exception</param>
	void SessionException(SshdSessionContext context, System.Exception t) {
		// Default no-op
	}

	/// <summary>
	/// Invoked when an <c>SSH_MSG_DISCONNECT</c> message was sent or received
	/// (RFC 4253 section 11.1).
	/// </summary>
	/// <param name="context">read-only snapshot of the SSH session</param>
	/// <param name="reason">signaled RFC 4253 reason code</param>
	/// <param name="msg">provided description message (may be empty)</param>
	/// <param name="language">language tag indicator (may be empty)</param>
	/// <param name="initiator"><c>true</c> if the session is the sender of the disconnect</param>
	void SessionDisconnect(SshdSessionContext context, int reason, string msg, string language, bool initiator) {
		// Default no-op
	}

	/// <summary>The SSH session has been closed.</summary>
	/// <param name="context">read-only snapshot of the closed SSH session</param>
	void SessionClosed(SshdSessionContext context) {
		// Default no-op
	}

	/// <summary>A listener that calls what it is given.</summary>
	public sealed class Handlers : ISshdSessionListener {
		public System.Action<SshdSessionContext> WhenSessionClosed { get; set; }
		public void SessionClosed(SshdSessionContext a0) => WhenSessionClosed?.Invoke(a0);
		public System.Action<SshdSessionContext> WhenSessionCreated { get; set; }
		public void SessionCreated(SshdSessionContext a0) => WhenSessionCreated?.Invoke(a0);
		public System.Action<SshdSessionContext, int, string, string, bool> WhenSessionDisconnect { get; set; }
		public void SessionDisconnect(SshdSessionContext a0, int a1, string a2, string a3, bool a4) => WhenSessionDisconnect?.Invoke(a0, a1, a2, a3, a4);
		public System.Action<SshdSessionContext, ISshdSessionListener.Event> WhenSessionEvent { get; set; }
		public void SessionEvent(SshdSessionContext a0, ISshdSessionListener.Event a1) => WhenSessionEvent?.Invoke(a0, a1);
		public System.Action<SshdSessionContext, System.Exception> WhenSessionException { get; set; }
		public void SessionException(SshdSessionContext a0, System.Exception a1) => WhenSessionException?.Invoke(a0, a1);
		public System.Action<SshdSessionContext, Map<KexProposalOption, string>, Map<KexProposalOption, string>, Map<KexProposalOption, string>, System.Exception> WhenSessionNegotiationEnd { get; set; }
		public void SessionNegotiationEnd(SshdSessionContext a0, Map<KexProposalOption, string> a1, Map<KexProposalOption, string> a2, Map<KexProposalOption, string> a3, System.Exception a4) => WhenSessionNegotiationEnd?.Invoke(a0, a1, a2, a3, a4);
		public System.Action<SshdSessionContext, Map<KexProposalOption, string>> WhenSessionNegotiationOptionsCreated { get; set; }
		public void SessionNegotiationOptionsCreated(SshdSessionContext a0, Map<KexProposalOption, string> a1) => WhenSessionNegotiationOptionsCreated?.Invoke(a0, a1);
		public System.Action<SshdSessionContext, Map<KexProposalOption, string>, Map<KexProposalOption, string>> WhenSessionNegotiationStart { get; set; }
		public void SessionNegotiationStart(SshdSessionContext a0, Map<KexProposalOption, string> a1, Map<KexProposalOption, string> a2) => WhenSessionNegotiationStart?.Invoke(a0, a1, a2);
		public System.Action<SshdSessionContext, string, List<string>> WhenSessionPeerIdentificationLine { get; set; }
		public void SessionPeerIdentificationLine(SshdSessionContext a0, string a1, List<string> a2) => WhenSessionPeerIdentificationLine?.Invoke(a0, a1, a2);
		public System.Action<SshdSessionContext, string, List<string>> WhenSessionPeerIdentificationReceived { get; set; }
		public void SessionPeerIdentificationReceived(SshdSessionContext a0, string a1, List<string> a2) => WhenSessionPeerIdentificationReceived?.Invoke(a0, a1, a2);
	}
}
