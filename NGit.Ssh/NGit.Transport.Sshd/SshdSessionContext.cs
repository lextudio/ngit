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
/// Read-only snapshot of an SSH session's identity, endpoints, protocol
/// versions, negotiated key-exchange parameters, and state at the time a
/// <see cref="ISshdSessionListener"/> event was emitted. Mirrors the read-only metadata
/// of Apache MINA sshd's <c>SessionContext</c> and <c>ClientSession</c>
/// without exposing Apache MINA sshd types.
/// </summary>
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

	/// <summary>
	/// Creates a new <see cref="SshdSessionContext.Builder"/> for constructing an
	/// <see cref="SshdSessionContext"/> snapshot.
	/// </summary>
	/// <returns>a new <see cref="SshdSessionContext.Builder"/></returns>
	public static SshdSessionContext.Builder DoBuilder() {
		return new SshdSessionContext.Builder();
	}

	/// <summary>
	/// Returns the original address (after host configuration translation, if
	/// any) requested to connect. Contains the original host or address string
	/// that was used, which may differ from <see cref="SshdSessionContext.RemoteAddress"/>.
	/// </summary>
	/// <value>
	/// the original requested <c>SocketAddress</c>, or <c>null</c> if
	///         not available
	/// </value>
	public SocketAddress ConnectAddress => connectAddress;

	/// <summary>
	/// Returns the socket address of the local machine associated with this
	/// session.
	/// </summary>
	/// <value>the local <c>SocketAddress</c>, or <c>null</c> if not available</value>
	public SocketAddress LocalAddress => localAddress;

	/// <summary>
	/// Returns the socket address of the remote peer. For <c>ProxyJump</c>
	/// configurations this identifies the specific hop or target connection.
	/// </summary>
	/// <value>the peer <c>SocketAddress</c>, or <c>null</c> if not available</value>
	public SocketAddress RemoteAddress => remoteAddress;

	/// <summary>Returns the attached SSH username.</summary>
	/// <value>
	/// the attached username - may be <c>null</c>/empty if not yet
	///         initialized
	/// </value>
	public string Username => username;

	/// <summary>Returns the client SSH identification version for this session.</summary>
	/// <value>
	/// the client version - may be <c>null</c>/empty if versions are
	///         not yet exchanged
	/// </value>
	public string ClientVersion => clientVersion;

	/// <summary>Returns the server SSH identification version for this session.</summary>
	/// <value>
	/// the server version - may be <c>null</c>/empty if versions are
	///         not yet exchanged
	/// </value>
	public string ServerVersion => serverVersion;

	/// <summary>Returns a clone of the established session identifier.</summary>
	/// <value>
	/// a clone of the established session identifier - <c>null</c> if
	///         not yet established
	/// </value>
	public byte[] SessionId => sessionId != null ? ((byte[])sessionId.Clone()) : null;

	/// <summary>Returns an unmodifiable map of the negotiated key-exchange parameters.</summary>
	/// <value>
	/// unmodifiable map of negotiated key-exchange parameters (empty if
	///         key exchange has not yet completed)
	/// </value>
	public Map<KexProposalOption, string> KexNegotiationResult => kexNegotiationResult;

	/// <summary>Retrieves one of the negotiated values from the KEX stage.</summary>
	/// <param name="paramType">
	/// the requested <see cref="KexProposalOption"/> value - ignored if
	///            <c>null</c>
	/// </param>
	/// <returns>
	/// the negotiated parameter value - <c>null</c> if invalid
	///         parameter or no negotiated value
	/// </returns>
	public string GetNegotiatedKexParameter(KexProposalOption paramType) {
		return paramType != null ? KexNegotiationResult.Get(paramType) : null;
	}

	/// <summary>
	/// Returns whether the session has successfully completed the authentication
	/// phase.
	/// </summary>
	/// <value><c>true</c> if authenticated</value>
	public bool IsAuthenticated => authenticated;

	/// <summary>
	/// Returns whether the underlying session was open when this snapshot was
	/// taken.
	/// </summary>
	/// <value><c>true</c> if open</value>
	public bool IsOpen => open;

	/// <summary>Builder for <see cref="SshdSessionContext"/>.</summary>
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

		/// <summary>Sets the original requested connect address.</summary>
		/// <param name="value">original requested <c>SocketAddress</c>, or <c>null</c></param>
		/// <returns>this <see cref="SshdSessionContext.Builder"/></returns>
		public SshdSessionContext.Builder ConnectAddress(SocketAddress value) {
			this.connectAddress = value;
			return this;
		}

		/// <summary>Sets the local socket address.</summary>
		/// <param name="value">local <c>SocketAddress</c>, or <c>null</c></param>
		/// <returns>this <see cref="SshdSessionContext.Builder"/></returns>
		public SshdSessionContext.Builder LocalAddress(SocketAddress value) {
			this.localAddress = value;
			return this;
		}

		/// <summary>Sets the remote peer socket address.</summary>
		/// <param name="value">remote peer <c>SocketAddress</c>, or <c>null</c></param>
		/// <returns>this <see cref="SshdSessionContext.Builder"/></returns>
		public SshdSessionContext.Builder RemoteAddress(SocketAddress value) {
			this.remoteAddress = value;
			return this;
		}

		/// <summary>Sets the attached SSH username.</summary>
		/// <param name="value">attached username, or <c>null</c></param>
		/// <returns>this <see cref="SshdSessionContext.Builder"/></returns>
		public SshdSessionContext.Builder Username(string value) {
			this.username = value;
			return this;
		}

		/// <summary>Sets the client SSH identification version.</summary>
		/// <param name="value">client identification version, or <c>null</c></param>
		/// <returns>this <see cref="SshdSessionContext.Builder"/></returns>
		public SshdSessionContext.Builder ClientVersion(string value) {
			this.clientVersion = value;
			return this;
		}

		/// <summary>Sets the server SSH identification version.</summary>
		/// <param name="value">server identification version, or <c>null</c></param>
		/// <returns>this <see cref="SshdSessionContext.Builder"/></returns>
		public SshdSessionContext.Builder ServerVersion(string value) {
			this.serverVersion = value;
			return this;
		}

		/// <summary>Sets the established session identifier (defensively copied).</summary>
		/// <param name="value">session identifier bytes, or <c>null</c></param>
		/// <returns>this <see cref="SshdSessionContext.Builder"/></returns>
		public SshdSessionContext.Builder SessionId(byte[] value) {
			this.sessionId = value != null ? ((byte[])value.Clone()) : null;
			return this;
		}

		/// <summary>
		/// Sets the negotiated key-exchange parameters (copied on
		/// <see cref="SshdSessionContext.Builder.Build"/>).
		/// </summary>
		/// <param name="value">
		/// negotiated key-exchange parameters, or <c>null</c> to
		///            clear
		/// </param>
		/// <returns>this <see cref="SshdSessionContext.Builder"/></returns>
		public SshdSessionContext.Builder KexNegotiationResult(Map<KexProposalOption, string> value) {
			this.kexNegotiationResult.Clear();
			if (value != null) {
				this.kexNegotiationResult.PutAll(value);
			}
			return this;
		}

		/// <summary>Sets whether the session is authenticated.</summary>
		/// <param name="value"><c>true</c> if authenticated</param>
		/// <returns>this <see cref="SshdSessionContext.Builder"/></returns>
		public SshdSessionContext.Builder Authenticated(bool value) {
			this.authenticated = value;
			return this;
		}

		/// <summary>Sets whether the session is open.</summary>
		/// <param name="value"><c>true</c> if open</param>
		/// <returns>this <see cref="SshdSessionContext.Builder"/></returns>
		public SshdSessionContext.Builder Open(bool value) {
			this.open = value;
			return this;
		}

		/// <summary>Builds an immutable <see cref="SshdSessionContext"/> snapshot.</summary>
		/// <returns>the built <see cref="SshdSessionContext"/></returns>
		public SshdSessionContext Build() {
			return new SshdSessionContext(this);
		}
	}
}
