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
 * Read-only snapshot of an SSH session's identity, endpoints, protocol
 * versions, negotiated key-exchange parameters, and state at the time a
 * {@link SshdSessionListener} event was emitted. Mirrors the read-only metadata
 * of Apache MINA sshd's {@code SessionContext} and {@code ClientSession}
 * without exposing Apache MINA sshd types.
 *
 * @since 8.1
 */
public sealed class SshdSessionContext {
	private readonly SocketAddress connectAddress;

	private readonly SocketAddress localAddress;

	private readonly SocketAddress remoteAddress;

	private readonly string username;

	private readonly string clientVersion;

	private readonly string serverVersion;

	private readonly byte[] sessionId;

	private readonly Map<KexProposalOption, string> kexNegotiationResult;

	private readonly bool authenticated;

	private readonly bool open;

	private SshdSessionContext(SshdSessionContext.Builder builder) {
		this.connectAddress = builder.connectAddress;
		this.localAddress = builder.localAddress;
		this.remoteAddress = builder.remoteAddress;
		this.username = builder.username;
		this.clientVersion = builder.clientVersion;
		this.serverVersion = builder.serverVersion;
		this.sessionId = builder.sessionId != null ? ((byte[])builder.sessionId.Clone()) : null;
		this.kexNegotiationResult = Collections.UnmodifiableMap<KexProposalOption, string>(new EnumMap<KexProposalOption, string>(builder.kexNegotiationResult));
		this.authenticated = builder.authenticated;
		this.open = builder.open;
	}

	/*
	 * Creates a new {@link Builder} for constructing an
	 * {@link SshdSessionContext} snapshot.
	 *
	 * @return a new {@link Builder}
	 */
	public static SshdSessionContext.Builder DoBuilder() {
		return new SshdSessionContext.Builder();
	}

	/*
	 * Returns the original address (after host configuration translation, if
	 * any) requested to connect. Contains the original host or address string
	 * that was used, which may differ from {@link #getRemoteAddress()}.
	 *
	 * @return the original requested {@link SocketAddress}, or {@code null} if
	 *         not available
	 */
	public SocketAddress GetConnectAddress() {
		return connectAddress;
	}

	/*
	 * Returns the socket address of the local machine associated with this
	 * session.
	 *
	 * @return the local {@link SocketAddress}, or {@code null} if not available
	 */
	public SocketAddress GetLocalAddress() {
		return localAddress;
	}

	/*
	 * Returns the socket address of the remote peer. For {@code ProxyJump}
	 * configurations this identifies the specific hop or target connection.
	 *
	 * @return the peer {@link SocketAddress}, or {@code null} if not available
	 */
	public SocketAddress GetRemoteAddress() {
		return remoteAddress;
	}

	/*
	 * Returns the attached SSH username.
	 *
	 * @return the attached username - may be {@code null}/empty if not yet
	 *         initialized
	 */
	public string GetUsername() {
		return username;
	}

	/*
	 * Returns the client SSH identification version for this session.
	 *
	 * @return the client version - may be {@code null}/empty if versions are
	 *         not yet exchanged
	 */
	public string GetClientVersion() {
		return clientVersion;
	}

	/*
	 * Returns the server SSH identification version for this session.
	 *
	 * @return the server version - may be {@code null}/empty if versions are
	 *         not yet exchanged
	 */
	public string GetServerVersion() {
		return serverVersion;
	}

	/*
	 * Returns a clone of the established session identifier.
	 *
	 * @return a clone of the established session identifier - {@code null} if
	 *         not yet established
	 */
	public byte[] GetSessionId() {
		return sessionId != null ? ((byte[])sessionId.Clone()) : null;
	}

	/*
	 * Returns an unmodifiable map of the negotiated key-exchange parameters.
	 *
	 * @return unmodifiable map of negotiated key-exchange parameters (empty if
	 *         key exchange has not yet completed)
	 */
	public Map<KexProposalOption, string> GetKexNegotiationResult() {
		return kexNegotiationResult;
	}

	/*
	 * Retrieves one of the negotiated values from the KEX stage.
	 *
	 * @param paramType
	 *            the requested {@link KexProposalOption} value - ignored if
	 *            {@code null}
	 * @return the negotiated parameter value - {@code null} if invalid
	 *         parameter or no negotiated value
	 */
	public string GetNegotiatedKexParameter(KexProposalOption paramType) {
		return paramType != null ? GetKexNegotiationResult().Get(paramType) : null;
	}

	/*
	 * Returns whether the session has successfully completed the authentication
	 * phase.
	 *
	 * @return {@code true} if authenticated
	 */
	public bool IsAuthenticated() {
		return authenticated;
	}

	/*
	 * Returns whether the underlying session was open when this snapshot was
	 * taken.
	 *
	 * @return {@code true} if open
	 */
	public bool IsOpen() {
		return open;
	}

	/*
	 * Builder for {@link SshdSessionContext}.
	 */
	public sealed class Builder {
		internal SocketAddress connectAddress;

		internal SocketAddress localAddress;

		internal SocketAddress remoteAddress;

		internal string username;

		internal string clientVersion;

		internal string serverVersion;

		internal byte[] sessionId;

		internal readonly EnumMap<KexProposalOption, string> kexNegotiationResult = new EnumMap<KexProposalOption, string>(typeof(KexProposalOption));

		internal bool authenticated;

		internal bool open;

		internal Builder() {
			// Use SshdSessionContext.builder()
		}

		/*
		 * Sets the original requested connect address.
		 *
		 * @param value
		 *            original requested {@link SocketAddress}, or {@code null}
		 * @return this {@link Builder}
		 */
		public SshdSessionContext.Builder ConnectAddress(SocketAddress value) {
			this.connectAddress = value;
			return this;
		}

		/*
		 * Sets the local socket address.
		 *
		 * @param value
		 *            local {@link SocketAddress}, or {@code null}
		 * @return this {@link Builder}
		 */
		public SshdSessionContext.Builder LocalAddress(SocketAddress value) {
			this.localAddress = value;
			return this;
		}

		/*
		 * Sets the remote peer socket address.
		 *
		 * @param value
		 *            remote peer {@link SocketAddress}, or {@code null}
		 * @return this {@link Builder}
		 */
		public SshdSessionContext.Builder RemoteAddress(SocketAddress value) {
			this.remoteAddress = value;
			return this;
		}

		/*
		 * Sets the attached SSH username.
		 *
		 * @param value
		 *            attached username, or {@code null}
		 * @return this {@link Builder}
		 */
		public SshdSessionContext.Builder Username(string value) {
			this.username = value;
			return this;
		}

		/*
		 * Sets the client SSH identification version.
		 *
		 * @param value
		 *            client identification version, or {@code null}
		 * @return this {@link Builder}
		 */
		public SshdSessionContext.Builder ClientVersion(string value) {
			this.clientVersion = value;
			return this;
		}

		/*
		 * Sets the server SSH identification version.
		 *
		 * @param value
		 *            server identification version, or {@code null}
		 * @return this {@link Builder}
		 */
		public SshdSessionContext.Builder ServerVersion(string value) {
			this.serverVersion = value;
			return this;
		}

		/*
		 * Sets the established session identifier (defensively copied).
		 *
		 * @param value
		 *            session identifier bytes, or {@code null}
		 * @return this {@link Builder}
		 */
		public SshdSessionContext.Builder SessionId(byte[] value) {
			this.sessionId = value != null ? ((byte[])value.Clone()) : null;
			return this;
		}

		/*
		 * Sets the negotiated key-exchange parameters (copied on
		 * {@link #build()}).
		 *
		 * @param value
		 *            negotiated key-exchange parameters, or {@code null} to
		 *            clear
		 * @return this {@link Builder}
		 */
		public SshdSessionContext.Builder KexNegotiationResult(Map<KexProposalOption, string> value) {
			this.kexNegotiationResult.Clear();
			if (value != null) {
				this.kexNegotiationResult.PutAll(value);
			}
			return this;
		}

		/*
		 * Sets whether the session is authenticated.
		 *
		 * @param value
		 *            {@code true} if authenticated
		 * @return this {@link Builder}
		 */
		public SshdSessionContext.Builder Authenticated(bool value) {
			this.authenticated = value;
			return this;
		}

		/*
		 * Sets whether the session is open.
		 *
		 * @param value
		 *            {@code true} if open
		 * @return this {@link Builder}
		 */
		public SshdSessionContext.Builder Open(bool value) {
			this.open = value;
			return this;
		}

		/*
		 * Builds an immutable {@link SshdSessionContext} snapshot.
		 *
		 * @return the built {@link SshdSessionContext}
		 */
		public SshdSessionContext Build() {
			return new SshdSessionContext(this);
		}
	}
}
