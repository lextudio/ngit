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

/*
 * An abstract implementation of a username-password authentication. It can be
 * given an initial known username-password pair; if so, this will be tried
 * first. Subsequent rounds will then try to obtain a user name and password via
 * the global {@link Authenticator}.
 *
 * @param <ParameterType>
 *            defining the parameter type for the authentication
 * @param <TokenType>
 *            defining the token type for the authentication
 */
public abstract class BasicAuthentication<ParameterType, TokenType> : AbstractAuthenticationHandler<ParameterType, TokenType> {
	/* The current user name. */
	protected internal string user;

	/* The current password. */
	protected internal byte[] password;

	/*
	 * Creates a new {@link BasicAuthentication} to authenticate with the given
	 * {@code proxy}.
	 *
	 * @param proxy
	 *            {@link InetSocketAddress} of the proxy to connect to
	 * @param initialUser
	 *            initial user name to try; may be {@code null}
	 * @param initialPassword
	 *            initial password to try, may be {@code null}
	 */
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

	/*
	 * Clears the {@link #password}.
	 */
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

	/*
	 * Asks for credentials via the global {@link Authenticator}.
	 */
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
