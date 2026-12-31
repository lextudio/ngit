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
using Base64 = NGit.Util.Base64;
using Buffer = SshdSharp.Common.Util.Buffer.Buffer;
using ByteArrayBuffer = SshdSharp.Common.Util.Buffer.ByteArrayBuffer;
using IClientSession = SshdSharp.Client.Session.IClientSession;
using ICloseFuture = SshdSharp.Common.Future.ICloseFuture;
using IIoSession = SshdSharp.Common.Io.IIoSession;
using IReadable = SshdSharp.Common.Util.IReadable;
using SshdText = NGit.Internal.Transport.Sshd.SshdText;

/// <summary>Simple HTTP proxy connector using Basic Authentication.</summary>
public class HttpClientConnector : AbstractClientProxyConnector {
	[Sharpen.JavaName("HTTP_HEADER_PROXY_AUTHENTICATION")] private const string HttpHeaderProxyAuthentication = "Proxy-Authentication:";

	//$NON-NLS-1$
	[Sharpen.JavaName("HTTP_HEADER_PROXY_AUTHORIZATION")] private const string HttpHeaderProxyAuthorization = "Proxy-Authorization:";

	//$NON-NLS-1$
	/// <summary>
	/// Maximum allowed length of the HTTP reply (status line + headers,
	/// including the final CRLF).
	/// </summary>
	[Sharpen.JavaName("MAX_REPLY_LENGTH")] private const int MaxReplyLength = 32 * 1024;

	private HttpClientConnector.IHttpAuthenticationHandler basic;

	private List<HttpClientConnector.IHttpAuthenticationHandler> availableAuthentications;

	private Iterator<HttpClientConnector.IHttpAuthenticationHandler> clientAuthentications;

	private HttpClientConnector.IHttpAuthenticationHandler authenticator;

	private bool ongoing;

	private Accumulator data;

	/// <summary>
	/// Creates a new <see cref="HttpClientConnector"/>. The connector supports
	/// anonymous proxy connections as well as Basic authentication.
	/// </summary>
	/// <param name="proxyAddress">of the proxy server we're connecting to</param>
	/// <param name="remoteAddress">of the target server to connect to</param>
	public HttpClientConnector(InetSocketAddress proxyAddress, InetSocketAddress remoteAddress) : this(proxyAddress, remoteAddress, null, null) {
	}

	/// <summary>
	/// Creates a new <see cref="HttpClientConnector"/>. The connector supports
	/// anonymous proxy connections as well as Basic authentication. If a user name and password are given, the connector
	/// tries pre-emptive Basic authentication.
	/// </summary>
	/// <param name="proxyAddress">of the proxy server we're connecting to</param>
	/// <param name="remoteAddress">of the target server to connect to</param>
	/// <param name="proxyUser">to authenticate at the proxy with</param>
	/// <param name="proxyPassword">to authenticate at the proxy with</param>
	public HttpClientConnector(InetSocketAddress proxyAddress, InetSocketAddress remoteAddress, string proxyUser, char[] proxyPassword) : base(proxyAddress, remoteAddress, proxyUser, proxyPassword) {
		basic = new HttpClientConnector.HttpBasicAuthentication(this);
		availableAuthentications = new ArrayList<HttpClientConnector.IHttpAuthenticationHandler>(2);
		availableAuthentications.Add(basic);
		clientAuthentications = availableAuthentications.Iterator();
		data = new Accumulator(MaxReplyLength, new byte[] { unchecked((byte)('\r')), unchecked((byte)('\n')), unchecked((byte)('\r')), unchecked((byte)('\n')) }, SshdText.Get().proxyHttpHeadersTooLong);
	}

	private void Close() {
		HttpClientConnector.IHttpAuthenticationHandler current = authenticator;
		authenticator = null;
		if (current != null) {
			current.Close();
		}
	}

	public override void SendClientProxyMetadata(IClientSession sshSession) {
		Init(sshSession);
		IIoSession session = sshSession.IoSession;
		session.AddCloseFutureListener(new global::SshdSharp.Common.Future.SshFutureListenerLambda<ICloseFuture>((_) => Close()));
		StringBuilder msg = Connect();
		if ((proxyUser != null && !proxyUser.IsEmpty()) || (proxyPassword != null && proxyPassword.Length > 0)) {
			authenticator = basic;
			basic.SetParams(null);
			basic.Start();
			msg = Authenticate(msg, basic.Token);
			ClearPassword();
			proxyUser = null;
		}
		ongoing = true;
		try {
			Send(msg, session);
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			ongoing = false;
			throw e;
		}
	}

	private void Send(StringBuilder msg, IIoSession session) {
		byte[] toSend = Eol(msg).ToString().GetBytes(StandardCharsets.US_ASCII);
		Buffer buffer = new ByteArrayBuffer(toSend.Length, false);
		buffer.PutRawBytes(toSend);
		session.WriteBuffer(buffer).Verify(Timeout);
	}

	private StringBuilder Connect() {
		StringBuilder msg = new StringBuilder();
		// Persistent connections are the default in HTTP 1.1 (see RFC 2616),
		// but let's be explicit.
		return msg.Append(MessageFormat.Format("CONNECT {0}:{1} HTTP/1.1\r\nProxy-Connection: keep-alive\r\nConnection: keep-alive\r\nHost: {0}:{1}\r\n", remoteAddress.GetHostString(), Integer.ToString(remoteAddress.GetPort())));
	}

	private StringBuilder Authenticate(StringBuilder msg, string token) {
		msg.Append(HttpHeaderProxyAuthorization).Append(' ').Append(token);
		return Eol(msg);
	}

	private StringBuilder Eol(StringBuilder msg) {
		return msg.Append('\r').Append('\n');
	}

	public override void MessageReceived(IIoSession session, IReadable buffer) {
		try {
			if (!data.Accumulate(buffer)) {
				// Need more input
				return;
			}
			byte[] headers = data.Data;
			byte[] body = data.Rest;
			data.Clear();
			Buffer rest = null;
			if (body.Length > 0) {
				rest = new ByteArrayBuffer(body);
			}
			string[] reply = (Strings.New(headers, StandardCharsets.US_ASCII)).SplitRegex("\r\n");
			//$NON-NLS-1$
			bool isDone = HandleMessage(session, Arrays.AsList<string>(reply));
			if (isDone) {
				SetDone(true, rest);
			}
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			if (authenticator != null) {
				authenticator.Close();
				authenticator = null;
			}
			ongoing = false;
			try {
				SetDone(false, null);
			}
			catch (System.Exception inner) when (!Sharpen.Throwables.IsError(inner)) {
				e.AddSuppressed(inner);
			}
			throw e;
		}
	}

	private bool HandleMessage(IIoSession session, List<string> reply) {
		if (reply.IsEmpty() || reply.Get(0).IsEmpty()) {
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxyHttpUnexpectedReply, proxyAddress, "<empty>"));
			//$NON-NLS-1$
		}
		try {
			StatusLine status = HttpParser.ParseStatusLine(reply.Get(0));
			if (!ongoing) {
				throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxyHttpUnexpectedReply, proxyAddress, Integer.ToString(status.ResultCode), status.Reason));
			}
			switch (status.ResultCode) {
			case HttpURLConnection.HTTP_OK:
				if (authenticator != null) {
					authenticator.Close();
				}
				authenticator = null;
				ongoing = false;
				return true;
			case HttpURLConnection.HTTP_PROXY_AUTH:
				List<AuthenticationChallenge> challenges = HttpParser.GetAuthenticationHeaders(reply, HttpHeaderProxyAuthentication);
				authenticator = SelectProtocol(challenges, authenticator);
				if (authenticator == null) {
					throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxyCannotAuthenticate, proxyAddress));
				}
				string token = authenticator.Token;
				if (token == null) {
					throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxyCannotAuthenticate, proxyAddress));
				}
				Send(Authenticate(Connect(), token), session);
				return false;
			default:
				throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxyHttpFailure, proxyAddress, Integer.ToString(status.ResultCode), status.Reason));
			}
		}
		catch (HttpParser.ParseException e) {
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxyHttpUnexpectedReply, proxyAddress, reply.Get(0)), e);
		}
	}

	private HttpClientConnector.IHttpAuthenticationHandler SelectProtocol(List<AuthenticationChallenge> challenges, HttpClientConnector.IHttpAuthenticationHandler current) {
		if (current != null && !current.IsDone) {
			AuthenticationChallenge challenge = GetByName(challenges, current.Name);
			if (challenge != null) {
				current.SetParams(challenge);
				current.Process();
				return current;
			}
		}
		if (current != null) {
			current.Close();
		}
		while (clientAuthentications.HasNext()) {
			HttpClientConnector.IHttpAuthenticationHandler next = clientAuthentications.Next();
			if (!next.IsDone) {
				AuthenticationChallenge challenge = GetByName(challenges, next.Name);
				if (challenge != null) {
					next.SetParams(challenge);
					next.Start();
					return next;
				}
			}
		}
		return null;
	}

	private AuthenticationChallenge GetByName(List<AuthenticationChallenge> challenges, string name) {
		return challenges.Stream().Filter(new PredicateLambda<AuthenticationChallenge>((c) => c.Mechanism.EqualsIgnoreCase(name))).FindFirst().OrElse(null);
	}

	[Sharpen.JavaName("HttpAuthenticationHandler")]
	internal interface IHttpAuthenticationHandler : global::NGit.Internal.Transport.Sshd.Auth.IAuthenticationHandler<AuthenticationChallenge, string> {
		string Name { get; }
	}

	/// <seealso href="https://tools.ietf.org/html/rfc7617"/>
	internal class HttpBasicAuthentication : global::NGit.Internal.Transport.Sshd.Auth.BasicAuthentication<AuthenticationChallenge, string>, HttpClientConnector.IHttpAuthenticationHandler {
		internal bool asked;

		public HttpBasicAuthentication(HttpClientConnector outer_) : base(outer_.proxyAddress, outer_.proxyUser, outer_.proxyPassword) {
			this.outer_ = outer_;
		}

		public virtual string Name {
			get {
				return "Basic";
				//$NON-NLS-1$
			}
		}

		protected internal override void AskCredentials() {
			// We ask only once.
			if (asked) {
				throw new System.InvalidOperationException("Basic auth: already asked user for password");
				//$NON-NLS-1$
			}
			asked = true;
			base.AskCredentials();
			done = true;
		}

		public override string Token {
			get {
				if (user.IndexOfOrdinal(':') >= 0) {
					throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxyHttpInvalidUserName, proxy, user));
				}
				byte[] rawUser = user.GetBytes(StandardCharsets.UTF_8);
				byte[] toEncode = new byte[rawUser.Length + 1 + password.Length];
				JavaSystem.Arraycopy(rawUser, 0, toEncode, 0, rawUser.Length);
				toEncode[rawUser.Length] = unchecked((byte)(':'));
				JavaSystem.Arraycopy(password, 0, toEncode, rawUser.Length + 1, password.Length);
				Arrays.Fill(password, unchecked((byte)(0)));
				string result = Base64.EncodeBytes(toEncode);
				Arrays.Fill(toEncode, unchecked((byte)(0)));
				return Name + ' ' + result;
			}
		}

		internal readonly HttpClientConnector outer_;
	}
}
