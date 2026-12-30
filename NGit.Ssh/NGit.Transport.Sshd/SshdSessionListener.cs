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

/*
 * Listener notified of read-only lifecycle, identification, key-exchange
 * negotiation, disconnect, and exception events for SSH sessions created by
 * {@link SshdSessionFactory}. Mirrors Apache MINA sshd's
 * {@code SessionListener} callbacks using JGit and JDK types only.
 * Implementations should be quick and non-blocking because callbacks are
 * invoked synchronously on SSH I/O or connection threads.
 *
 * @since 8.1
 */
public interface SshdSessionListener {
	/*
	 * SSH session milestone events reported via
	 * {@link #sessionEvent(SshdSessionContext, Event)}.
	 */
	public class Event : Sharpen.Enum {
		/*
		 * Fired at the end of a key exchange once both parties have handled the
		 * peer's {@code SSH_MSG_NEWKEYS} message.
		 */
		public static readonly Event KEY_ESTABLISHED = (Event)new Event().Init("KEY_ESTABLISHED", 0);

		/* Fired when the session is fully authenticated. */
		public static readonly Event AUTHENTICATED = (Event)new Event().Init("AUTHENTICATED", 1);

		/*
		 * Fired at the end of KEX negotiation, once both proposals have been
		 * handled and key exchange is initialized.
		 */
		public static readonly Event KEX_COMPLETED = (Event)new Event().Init("KEX_COMPLETED", 2);

		private static readonly Event[] values_ = { KEY_ESTABLISHED, AUTHENTICATED, KEX_COMPLETED };

		public static Event[] Values() {
			return (Event[])values_.Clone();
		}

		public static Event ValueOf(string name) {
			return (Event)Sharpen.Enum.ValueOf(typeof(Event), name);
		}
	}

	/*
	 * A new session has just been created.
	 *
	 * @param context
	 *            read-only snapshot of the created SSH session
	 */
	void SessionCreated(SshdSessionContext context) {
		// Default no-op
	}

	/*
	 * Read a line as part of the initial peer identification (RFC 4253 section
	 * 4.2).
	 *
	 * @param context
	 *            read-only snapshot of the SSH session
	 * @param line
	 *            data read so far (may not be a full line or may be repeated
	 *            due to packet segmentation and re-assembly)
	 * @param extraLines
	 *            previous lines before this one (may be repeated due to packet
	 *            segmentation and re-assembly)
	 */
	void SessionPeerIdentificationLine(SshdSessionContext context, string line, List<string> extraLines) {
		// Default no-op
	}

	/*
	 * The peer's identification version was received (RFC 4253 section 4.2).
	 *
	 * @param context
	 *            read-only snapshot of the SSH session
	 * @param version
	 *            retrieved identification version
	 * @param extraLines
	 *            extra data preceding the identification
	 */
	void SessionPeerIdentificationReceived(SshdSessionContext context, string version, List<string> extraLines) {
		// Default no-op
	}

	/*
	 * Invoked when the local SSH key-exchange proposal is created, exposed as a
	 * read-only snapshot.
	 *
	 * @param context
	 *            read-only snapshot of the SSH session
	 * @param proposal
	 *            unmodifiable snapshot of proposals to be sent to the peer
	 */
	void SessionNegotiationOptionsCreated(SshdSessionContext context, Map<KexProposalOption, string> proposal) {
		// Default no-op
	}

	/*
	 * Signals the start of key-exchange negotiation options handling.
	 *
	 * @param context
	 *            read-only snapshot of the SSH session
	 * @param clientProposal
	 *            client proposal options (unmodifiable)
	 * @param serverProposal
	 *            server proposal options (unmodifiable)
	 */
	void SessionNegotiationStart(SshdSessionContext context, Map<KexProposalOption, string> clientProposal, Map<KexProposalOption, string> serverProposal) {
		// Default no-op
	}

	/*
	 * Signals the end of key-exchange negotiation options handling.
	 *
	 * @param context
	 *            read-only snapshot of the SSH session
	 * @param clientProposal
	 *            client proposal options (unmodifiable)
	 * @param serverProposal
	 *            server proposal options (unmodifiable)
	 * @param negotiatedOptions
	 *            successfully negotiated options so far - even if an exception
	 *            occurred (unmodifiable)
	 * @param reason
	 *            negotiation end reason - {@code null} if successful
	 */
	void SessionNegotiationEnd(SshdSessionContext context, Map<KexProposalOption, string> clientProposal, Map<KexProposalOption, string> serverProposal, Map<KexProposalOption, string> negotiatedOptions, System.Exception reason) {
		// Default no-op
	}

	/*
	 * An SSH session milestone {@link Event} has been triggered.
	 *
	 * @param context
	 *            read-only snapshot of the SSH session
	 * @param event
	 *            generated {@link Event}
	 */
	void SessionEvent(SshdSessionContext context, SshdSessionListener.Event @event) {
		// Default no-op
	}

	/*
	 * An exception was caught and the session will be closed (if not already
	 * so). There is no guarantee whether {@link #sessionClosed} has already
	 * been called or will be called subsequently.
	 *
	 * @param context
	 *            read-only snapshot of the SSH session
	 * @param t
	 *            caught exception
	 */
	void SessionException(SshdSessionContext context, System.Exception t) {
		// Default no-op
	}

	/*
	 * Invoked when an {@code SSH_MSG_DISCONNECT} message was sent or received
	 * (RFC 4253 section 11.1).
	 *
	 * @param context
	 *            read-only snapshot of the SSH session
	 * @param reason
	 *            signaled RFC 4253 reason code
	 * @param msg
	 *            provided description message (may be empty)
	 * @param language
	 *            language tag indicator (may be empty)
	 * @param initiator
	 *            {@code true} if the session is the sender of the disconnect
	 */
	void SessionDisconnect(SshdSessionContext context, int reason, string msg, string language, bool initiator) {
		// Default no-op
	}

	/*
	 * The SSH session has been closed.
	 *
	 * @param context
	 *            read-only snapshot of the closed SSH session
	 */
	void SessionClosed(SshdSessionContext context) {
		// Default no-op
	}
}
