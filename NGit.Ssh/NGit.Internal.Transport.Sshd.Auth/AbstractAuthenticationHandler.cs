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

/*
 * Abstract base class for {@link AuthenticationHandler}s encapsulating basic
 * common things.
 *
 * @param <ParameterType>
 *            defining the parameter type for the authentication
 * @param <TokenType>
 *            defining the token type for the authentication
 */
public abstract class AbstractAuthenticationHandler<ParameterType, TokenType> : AuthenticationHandler<ParameterType, TokenType> {
	/* The {@link InetSocketAddress} or the proxy to connect to. */
	protected internal InetSocketAddress proxy;

	/* The last set parameters. */
	protected internal ParameterType @params;

	/* A flag telling whether this authentication is done. */
	protected internal bool done;

	/*
	 * Creates a new {@link AbstractAuthenticationHandler} to authenticate with
	 * the given {@code proxy}.
	 *
	 * @param proxy
	 *            the {@link InetSocketAddress} of the proxy to connect to
	 */
	public AbstractAuthenticationHandler(InetSocketAddress proxy) {
		this.proxy = proxy;
	}

	public void SetParams(ParameterType input) {
		@params = input;
	}

	public bool IsDone() {
		return done;
	}

	public abstract void Close();

	public abstract TokenType GetToken();

	public abstract void Process();

	public abstract void Start();
}
