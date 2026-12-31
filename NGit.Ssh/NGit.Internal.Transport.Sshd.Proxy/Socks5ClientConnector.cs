/*
 * Copyright (C) 2018, 2026 Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd.Proxy;

using Sharpen;
using Buffer = SshdSharp.Common.Util.Buffer.Buffer;
using BufferUtils = SshdSharp.Common.Util.Buffer.BufferUtils;
using ByteArrayBuffer = SshdSharp.Common.Util.Buffer.ByteArrayBuffer;
using IClientSession = SshdSharp.Client.Session.IClientSession;
using ICloseFuture = SshdSharp.Common.Future.ICloseFuture;
using IIoSession = SshdSharp.Common.Io.IIoSession;
using IReadable = SshdSharp.Common.Util.IReadable;
using SshConstants = NGit.Transport.SshConstants;
using SshdText = NGit.Internal.Transport.Sshd.SshdText;

/// <summary>A <see cref="AbstractClientProxyConnector"/> to connect through a SOCKS5 proxy.</summary>
/// <seealso href="https://tools.ietf.org/html/rfc1928"/>
public class Socks5ClientConnector : AbstractClientProxyConnector {
	// private static final byte SOCKS_VERSION_4 = 4;
	[Sharpen.JavaName("SOCKS_VERSION_5")] private const byte SocksVersion5 = 5;

	[Sharpen.JavaName("SOCKS_CMD_CONNECT")] private const byte SocksCmdConnect = 1;

	// private static final byte SOCKS5_CMD_BIND = 2;
	// private static final byte SOCKS5_CMD_UDP_ASSOCIATE = 3;
	// Address types
	private const byte SOCKS_ADDRESS_IPv4 = 1;

	[Sharpen.JavaName("SOCKS_ADDRESS_FQDN")] private const byte SocksAddressFqdn = 3;

	private const byte SOCKS_ADDRESS_IPv6 = 4;

	// Reply codes
	[Sharpen.JavaName("SOCKS_REPLY_SUCCESS")] private const byte SocksReplySuccess = 0;

	[Sharpen.JavaName("SOCKS_REPLY_FAILURE")] private const byte SocksReplyFailure = 1;

	[Sharpen.JavaName("SOCKS_REPLY_FORBIDDEN")] private const byte SocksReplyForbidden = 2;

	[Sharpen.JavaName("SOCKS_REPLY_NETWORK_UNREACHABLE")] private const byte SocksReplyNetworkUnreachable = 3;

	[Sharpen.JavaName("SOCKS_REPLY_HOST_UNREACHABLE")] private const byte SocksReplyHostUnreachable = 4;

	[Sharpen.JavaName("SOCKS_REPLY_CONNECTION_REFUSED")] private const byte SocksReplyConnectionRefused = 5;

	[Sharpen.JavaName("SOCKS_REPLY_TTL_EXPIRED")] private const byte SocksReplyTtlExpired = 6;

	[Sharpen.JavaName("SOCKS_REPLY_COMMAND_UNSUPPORTED")] private const byte SocksReplyCommandUnsupported = 7;

	[Sharpen.JavaName("SOCKS_REPLY_ADDRESS_UNSUPPORTED")] private const byte SocksReplyAddressUnsupported = 8;

	/// <summary>Authentication methods for SOCKS5.</summary>
	/// <seealso href="https://www.iana.org/assignments/socks-methods/socks-methods.xhtml"/>
	internal class SocksAuthenticationMethod : Sharpen.Enum {
		[Sharpen.JavaName("ANONYMOUS")] public static readonly SocksAuthenticationMethod Anonymous = (SocksAuthenticationMethod)new SocksAuthenticationMethod(0).Init("ANONYMOUS", 0);

		// GSSAPI(1),
		[Sharpen.JavaName("PASSWORD")] public static readonly SocksAuthenticationMethod Password = (SocksAuthenticationMethod)new SocksAuthenticationMethod(2).Init("PASSWORD", 1);

		// CHALLENGE_HANDSHAKE(3),
		// CHALLENGE_RESPONSE(5),
		// SSL(6),
		// NDS(7),
		// MULTI_AUTH(8),
		// JSON(9),
		[Sharpen.JavaName("NONE_ACCEPTABLE")] public static readonly SocksAuthenticationMethod NoneAcceptable = (SocksAuthenticationMethod)new SocksAuthenticationMethod(0xFF).Init("NONE_ACCEPTABLE", 2);

		private static readonly SocksAuthenticationMethod[] values_ = { Anonymous, Password, NoneAcceptable };

		public static SocksAuthenticationMethod[] Values() {
			return (SocksAuthenticationMethod[])values_.Clone();
		}

		public static SocksAuthenticationMethod ValueOf(string name) {
			return (SocksAuthenticationMethod)Sharpen.Enum.ValueOf(typeof(SocksAuthenticationMethod), name);
		}

		internal readonly byte value;

		internal SocksAuthenticationMethod(int value) {
			this.value = (byte)value;
		}

		public virtual byte Value => value;
	}

	internal class ProtocolState : Sharpen.Enum {
		[Sharpen.JavaName("NONE")] public static readonly ProtocolState None = (ProtocolState)new ProtocolState().Init("NONE", 0);

		internal sealed class ProtocolState_1 : Socks5ClientConnector.ProtocolState {
			internal ProtocolState_1() {
			}

			public override void HandleMessage(Socks5ClientConnector connector, IIoSession session, Buffer data) {
				connector.VersionCheck(data.GetByte());
				Socks5ClientConnector.SocksAuthenticationMethod authMethod = connector.GetAuthMethod(data.GetByte());
				switch (authMethod.Ordinal()) {
				case 0 /* ANONYMOUS */:
					connector.SendConnectInfo(session);
					break;
				case 1 /* PASSWORD */:
					connector.DoPasswordAuth(session);
					break;
				default:
					throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxyCannotAuthenticate, connector.proxyAddress));
				}
			}
		}

		public static readonly ProtocolState INIT = (ProtocolState)new ProtocolState_1().Init("INIT", 1);

		internal sealed class ProtocolState_2 : Socks5ClientConnector.ProtocolState {
			internal ProtocolState_2() {
			}

			public override void HandleMessage(Socks5ClientConnector connector, IIoSession session, Buffer data) {
				connector.AuthStep(session, data);
			}
		}

		[Sharpen.JavaName("AUTHENTICATING")] public static readonly ProtocolState Authenticating = (ProtocolState)new ProtocolState_2().Init("AUTHENTICATING", 2);

		internal sealed class ProtocolState_3 : Socks5ClientConnector.ProtocolState {
			internal ProtocolState_3() {
			}

			public override void HandleMessage(Socks5ClientConnector connector, IIoSession session, Buffer data) {
				connector.ReceiveConnectReply(data);
			}
		}

		[Sharpen.JavaName("CONNECTING")] public static readonly ProtocolState Connecting = (ProtocolState)new ProtocolState_3().Init("CONNECTING", 3);

		[Sharpen.JavaName("CONNECTED")] public static readonly ProtocolState Connected = (ProtocolState)new ProtocolState().Init("CONNECTED", 4);

		[Sharpen.JavaName("FAILED")] public static readonly ProtocolState Failed = (ProtocolState)new ProtocolState().Init("FAILED", 5);

		private static readonly ProtocolState[] values_ = { None, INIT, Authenticating, Connecting, Connected, Failed };

		public static ProtocolState[] Values() {
			return (ProtocolState[])values_.Clone();
		}

		public static ProtocolState ValueOf(string name) {
			return (ProtocolState)Sharpen.Enum.ValueOf(typeof(ProtocolState), name);
		}

		public virtual void HandleMessage(Socks5ClientConnector connector, IIoSession session, Buffer data) {
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxySocksUnexpectedMessage, connector.proxyAddress, this, BufferUtils.ToHex(data.Array())));
		}
	}

	private Socks5ClientConnector.ProtocolState state;

	private global::NGit.Internal.Transport.Sshd.Auth.IAuthenticationHandler<Buffer, Buffer> authenticator;

	private byte[] authenticationProposals;

	// Part of the connect reply received so far, while it is incomplete
	private Buffer pendingReply;

	/// <summary>
	/// Creates a new <see cref="Socks5ClientConnector"/>. The connector supports
	/// anonymous connections as well as username-password authentication.
	/// </summary>
	/// <param name="proxyAddress">of the proxy server we're connecting to</param>
	/// <param name="remoteAddress">of the target server to connect to</param>
	public Socks5ClientConnector(InetSocketAddress proxyAddress, InetSocketAddress remoteAddress) : this(proxyAddress, remoteAddress, null, null) {
	}

	/// <summary>
	/// Creates a new <see cref="Socks5ClientConnector"/>. The connector supports
	/// anonymous connections as well as username-password authentication.
	/// </summary>
	/// <param name="proxyAddress">of the proxy server we're connecting to</param>
	/// <param name="remoteAddress">of the target server to connect to</param>
	/// <param name="proxyUser">to authenticate at the proxy with</param>
	/// <param name="proxyPassword">to authenticate at the proxy with</param>
	public Socks5ClientConnector(InetSocketAddress proxyAddress, InetSocketAddress remoteAddress, string proxyUser, char[] proxyPassword) : base(proxyAddress, remoteAddress, proxyUser, proxyPassword) {
		this.state = Socks5ClientConnector.ProtocolState.None;
	}

	public override void SendClientProxyMetadata(IClientSession sshSession) {
		Init(sshSession);
		IIoSession session = sshSession.IoSession;
		// Send the initial request
		Buffer buffer = new ByteArrayBuffer(5, false);
		buffer.PutByte(SocksVersion5);
		authenticationProposals = AuthenticationProposals;
		buffer.PutByte((byte)authenticationProposals.Length);
		buffer.PutRawBytes(authenticationProposals);
		state = Socks5ClientConnector.ProtocolState.INIT;
		session.WriteBuffer(buffer).Verify(Timeout);
	}

	private byte[] AuthenticationProposals {
		get {
			byte[] proposals = new byte[2];
			int i = 0;
			proposals[i++] = Socks5ClientConnector.SocksAuthenticationMethod.Anonymous.Value;
			proposals[i++] = Socks5ClientConnector.SocksAuthenticationMethod.Password.Value;
			if (i == proposals.Length) {
				return proposals;
			}
			byte[] result = new byte[i];
			JavaSystem.Arraycopy(proposals, 0, result, 0, i);
			return result;
		}
	}

	private void SendConnectInfo(IIoSession session) {
		byte[] rawAddress = GetRawAddress(remoteAddress);
		byte[] remoteName = null;
		byte type;
		int length = 0;
		if (rawAddress == null) {
			remoteName = remoteAddress.GetHostString().GetBytes(StandardCharsets.US_ASCII);
			if (remoteName == null || remoteName.Length == 0) {
				throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxySocksNoRemoteHostName, remoteAddress));
			}
			else if (remoteName.Length > 255) {
				// Should not occur; host names must not be longer than 255
				// US_ASCII characters. Internal error, no translation.
				throw new System.IO.IOException(MessageFormat.Format("Proxy host name too long for SOCKS (at most 255 characters): {0}", remoteAddress.GetHostString()));
			}
			type = SocksAddressFqdn;
			length = remoteName.Length + 1;
		}
		else {
			length = rawAddress.Length;
			type = length == 4 ? SOCKS_ADDRESS_IPv4 : SOCKS_ADDRESS_IPv6;
		}
		Buffer buffer = new ByteArrayBuffer(4 + length + 2, false);
		buffer.PutByte(SocksVersion5);
		buffer.PutByte(SocksCmdConnect);
		buffer.PutByte(unchecked((byte)(0)));
		// Reserved
		buffer.PutByte(type);
		if (remoteName != null) {
			buffer.PutByte((byte)remoteName.Length);
			buffer.PutRawBytes(remoteName);
		}
		else {
			buffer.PutRawBytes(rawAddress);
		}
		int port = remoteAddress.GetPort();
		if (port <= 0) {
			port = SshConstants.SshDefaultPort;
		}
		buffer.PutByte((byte)((port >> 8) & 0xFF));
		buffer.PutByte((byte)(port & 0xFF));
		state = Socks5ClientConnector.ProtocolState.Connecting;
		session.WriteBuffer(buffer).Verify(Timeout);
	}

	private void DoPasswordAuth(IIoSession session) {
		authenticator = new Socks5ClientConnector.SocksBasicAuthentication(this);
		session.AddCloseFutureListener(new global::SshdSharp.Common.Future.SshFutureListenerLambda<ICloseFuture>((_) => Close()));
		StartAuth(session);
	}

	private void Close() {
		global::NGit.Internal.Transport.Sshd.Auth.IAuthenticationHandler<Buffer, Buffer> handler = authenticator;
		authenticator = null;
		if (handler != null) {
			handler.Close();
		}
	}

	private void StartAuth(IIoSession session) {
		Buffer buffer = null;
		try {
			authenticator.SetParams(null);
			authenticator.Start();
			buffer = authenticator.Token;
			state = Socks5ClientConnector.ProtocolState.Authenticating;
			if (buffer == null) {
				// Internal error; no translation
				throw new System.IO.IOException("No data for proxy authentication with " + proxyAddress);
			}
			session.WriteBuffer(buffer).Verify(Timeout);
		}
		finally {
			if (buffer != null) {
				buffer.Clear(true);
			}
		}
	}

	private void AuthStep(IIoSession session, Buffer input) {
		Buffer buffer = null;
		try {
			authenticator.SetParams(input);
			authenticator.Process();
			buffer = authenticator.Token;
			if (buffer != null) {
				session.WriteBuffer(buffer).Verify(Timeout);
			}
		}
		finally {
			if (buffer != null) {
				buffer.Clear(true);
			}
		}
		if (authenticator.IsDone) {
			SendConnectInfo(session);
		}
	}

	// Accumulates the connect reply until it is complete, then hands only the
	// data following it (typically the server's SSH identification) to the
	// SSH session.
	//
	// Package-visible for a unit test.
	internal virtual void ReceiveConnectReply(Buffer data) {
		Buffer reply = data;
		if (pendingReply != null) {
			pendingReply.PutBuffer(data);
			reply = pendingReply;
		}
		if (reply.Available() == 0) {
			pendingReply = null;
			return;
		}
		VersionCheck(reply.RawByte(reply.Rpos()));
		if (reply.Available() >= 2 && reply.RawByte(reply.Rpos() + 1) != SocksReplySuccess) {
			// Fail at once; don't wait for the rest of a failure reply
			pendingReply = null;
			reply.GetByte();
			EstablishConnection(reply);
			return;
		}
		int length = GetReplyLength(reply);
		if (length < 0 || reply.Available() < length) {
			KeepReply(reply);
			return;
		}
		pendingReply = null;
		reply.GetByte();
		EstablishConnection(reply);
	}

	private void KeepReply(Buffer reply) {
		if (pendingReply == null) {
			pendingReply = new ByteArrayBuffer(reply.Available() + 64, false);
			pendingReply.PutBuffer(reply);
		}
	}

	// Length of the whole connect reply, or -1 if not enough of it has been
	// received yet to tell
	private int GetReplyLength(Buffer reply) {
		if (reply.Available() < 4) {
			return -1;
		}
		int pos = reply.Rpos();
		byte type = reply.RawByte(pos + 3);
		switch (type) {
		case SOCKS_ADDRESS_IPv4:
			return 4 + 4 + 2;
		case SOCKS_ADDRESS_IPv6:
			return 4 + 16 + 2;
		case SocksAddressFqdn:
			if (reply.Available() < 5) {
				return -1;
			}
			return 4 + 1 + (reply.RawByte(pos + 4) & 0xFF) + 2;
		default:
			// Internal error, no translation.
			throw new System.IO.IOException(MessageFormat.Format("Unexpected address type {0} in SOCKS connect reply from {1}", Integer.ToString(type & 0xFF), proxyAddress));
		}
	}

	// Skips RSV, ATYP, BND.ADDR and BND.PORT of a complete connect reply
	private static void SkipBoundAddress(Buffer data) {
		data.GetByte();
		// RSV
		byte type = data.GetByte();
		int length;
		if (type == SOCKS_ADDRESS_IPv4) {
			length = 4;
		}
		else if (type == SOCKS_ADDRESS_IPv6) {
			length = 16;
		}
		else {
			length = data.GetUByte();
		}
		data.Rpos(data.Rpos() + length + 2);
	}

	private void EstablishConnection(Buffer data) {
		byte reply = data.GetByte();
		switch (reply) {
		case SocksReplySuccess:
			SkipBoundAddress(data);
			state = Socks5ClientConnector.ProtocolState.Connected;
			SetDone(true, data);
			return;
		case SocksReplyFailure:
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxySocksFailureGeneral, proxyAddress));
		case SocksReplyForbidden:
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxySocksFailureForbidden, proxyAddress, remoteAddress));
		case SocksReplyNetworkUnreachable:
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxySocksFailureNetworkUnreachable, proxyAddress, remoteAddress));
		case SocksReplyHostUnreachable:
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxySocksFailureHostUnreachable, proxyAddress, remoteAddress));
		case SocksReplyConnectionRefused:
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxySocksFailureRefused, proxyAddress, remoteAddress));
		case SocksReplyTtlExpired:
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxySocksFailureTTL, proxyAddress));
		case SocksReplyCommandUnsupported:
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxySocksFailureUnsupportedCommand, proxyAddress));
		case SocksReplyAddressUnsupported:
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxySocksFailureUnsupportedAddress, proxyAddress));
		default:
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxySocksFailureUnspecified, proxyAddress));
		}
	}

	public override void MessageReceived(IIoSession session, IReadable buffer) {
		try {
			// Dispatch according to protocol state
			ByteArrayBuffer data = new ByteArrayBuffer(buffer.Available(), false);
			data.PutBuffer(buffer);
			data.Compact();
			state.HandleMessage(this, session, data);
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			state = Socks5ClientConnector.ProtocolState.Failed;
			pendingReply = null;
			if (authenticator != null) {
				authenticator.Close();
				authenticator = null;
			}
			try {
				SetDone(false, null);
			}
			catch (System.Exception inner) when (!Sharpen.Throwables.IsError(inner)) {
				e.AddSuppressed(inner);
			}
			throw e;
		}
	}

	private void VersionCheck(byte version) {
		if (version != SocksVersion5) {
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxySocksUnexpectedVersion, Integer.ToString(version & 0xFF)));
		}
	}

	private Socks5ClientConnector.SocksAuthenticationMethod GetAuthMethod(byte value) {
		if (value != Socks5ClientConnector.SocksAuthenticationMethod.NoneAcceptable.Value) {
			foreach (byte proposed in authenticationProposals) {
				if (proposed == value) {
					foreach (Socks5ClientConnector.SocksAuthenticationMethod method in Socks5ClientConnector.SocksAuthenticationMethod.Values()) {
						if (method.Value == value) {
							return method;
						}
					}
					break;
				}
			}
		}
		return Socks5ClientConnector.SocksAuthenticationMethod.NoneAcceptable;
	}

	private static byte[] GetRawAddress(InetSocketAddress address) {
		InetAddress ipAddress = address.GetAddress();
		if (ipAddress == null) {
			try {
				ipAddress = InetAddress.GetByName(address.GetHostString());
			}
			catch (UnknownHostException e) {
				return null;
			}
		}
		return ipAddress.GetAddress();
	}

	/// <seealso href="https://tools.ietf.org/html/rfc1929"/>
	internal class SocksBasicAuthentication : global::NGit.Internal.Transport.Sshd.Auth.BasicAuthentication<Buffer, Buffer> {
		[Sharpen.JavaName("SOCKS_BASIC_PROTOCOL_VERSION")] internal const byte SocksBasicProtocolVersion = 1;

		[Sharpen.JavaName("SOCKS_BASIC_AUTH_SUCCESS")] internal const byte SocksBasicAuthSuccess = 0;

		public SocksBasicAuthentication(Socks5ClientConnector outer_) : base(outer_.proxyAddress, outer_.proxyUser, outer_.proxyPassword) {
			this.outer_ = outer_;
		}

		public override void Process() {
			// Retries impossible. RFC 1929 specifies that the server MUST
			// close the connection if authentication is unsuccessful.
			done = true;
			if (@params.GetByte() != SocksBasicProtocolVersion || @params.GetByte() != SocksBasicAuthSuccess) {
				throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxySocksAuthenticationFailed, proxy));
			}
		}

		protected internal override void AskCredentials() {
			base.AskCredentials();
			outer_.AdjustTimeout();
		}

		public override Buffer Token {
			get {
				if (done) {
					return null;
				}
				try {
					byte[] rawUser = user.GetBytes(StandardCharsets.UTF_8);
					if (rawUser.Length > 255) {
						throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxySocksUsernameTooLong, proxy, Integer.ToString(rawUser.Length), user));
					}
					if (password.Length > 255) {
						throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxySocksPasswordTooLong, proxy, Integer.ToString(password.Length)));
					}
					ByteArrayBuffer buffer = new ByteArrayBuffer(3 + rawUser.Length + password.Length, false);
					buffer.PutByte(SocksBasicProtocolVersion);
					buffer.PutByte((byte)rawUser.Length);
					buffer.PutRawBytes(rawUser);
					buffer.PutByte((byte)password.Length);
					buffer.PutRawBytes(password);
					return buffer;
				}
				finally {
					ClearPassword();
					done = true;
				}
			}
		}

		internal readonly Socks5ClientConnector outer_;
	}
}
