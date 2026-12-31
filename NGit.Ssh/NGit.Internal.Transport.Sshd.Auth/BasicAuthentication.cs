/*
 * Copyright (C) 2018, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd.Auth;

using Sharpen;
using SshConstants = NGit.Transport.SshConstants;
using SshdText = NGit.Internal.Transport.Sshd.SshdText;

/// <summary>
/// An abstract implementation of a username-password authentication. It can be
/// given an initial known username-password pair; if so, this will be tried
/// first. Subsequent rounds will then try to obtain a user name and password via
/// the global <c>Authenticator</c>.
/// </summary>
/// <typeparam name="ParameterType">defining the parameter type for the authentication</typeparam>
/// <typeparam name="TokenType">defining the token type for the authentication</typeparam>
public abstract class BasicAuthentication<ParameterType, TokenType> : AbstractAuthenticationHandler<ParameterType, TokenType> {
	/// <summary>The current user name.</summary>
	protected internal string user;

	/// <summary>The current password.</summary>
	protected internal byte[] password;

	/// <summary>
	/// Creates a new <see cref="BasicAuthentication{ParameterType,TokenType}"/> to authenticate with the given
	/// <c>proxy</c>.
	/// </summary>
	/// <param name="proxy"><c>InetSocketAddress</c> of the proxy to connect to</param>
	/// <param name="initialUser">initial user name to try; may be <c>null</c></param>
	/// <param name="initialPassword">initial password to try, may be <c>null</c></param>
	public BasicAuthentication(InetSocketAddress proxy, string initialUser, char[] initialPassword) : base(proxy) {
		this.user = initialUser;
		this.password = Convert(initialPassword);
	}

	internal byte[] Convert(char[] pass) {
		if (pass == null) {
			return new byte[0];
		}
		ByteBuffer bytes = StandardCharsets.UTF_8.Encode(CharBuffer.Wrap(pass));
		byte[] pwd = new byte[bytes.Remaining()];
		bytes.Get(pwd);
		if (bytes.HasArray()) {
			Arrays.Fill(bytes.Array(), unchecked((byte)(0)));
		}
		Arrays.Fill(pass, '\u0000');
		return pwd;
	}

	/// <summary>Clears the <see cref="BasicAuthentication{ParameterType,TokenType}.password"/>.</summary>
	protected internal virtual void ClearPassword() {
		if (password != null) {
			Arrays.Fill(password, unchecked((byte)(0)));
		}
		password = new byte[0];
	}

	public sealed override void Close() {
		ClearPassword();
		done = true;
	}

	public sealed override void Start() {
		if ((user != null && !user.IsEmpty()) || (password != null && password.Length > 0)) {
			return;
		}
		AskCredentials();
	}

	public override void Process() {
		AskCredentials();
	}

	/// <summary>Asks for credentials via the global <c>Authenticator</c>.</summary>
	protected internal virtual void AskCredentials() {
		ClearPassword();
		PasswordAuthentication auth = Authenticator.RequestPasswordAuthentication(proxy.GetHostString(), proxy.GetAddress(), proxy.GetPort(), SshConstants.SSH_SCHEME, SshdText.Get().proxyPasswordPrompt, "Basic", null, AuthenticatorRequestorType.PROXY);
		if (auth == null) {
			user = "";
			//$NON-NLS-1$
			throw new CancellationException(SshdText.Get().authenticationCanceled);
		}
		user = auth.GetUserName();
		password = Convert(auth.GetPassword());
	}
}
