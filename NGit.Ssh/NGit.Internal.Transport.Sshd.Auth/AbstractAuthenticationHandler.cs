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

/// <summary>
/// Abstract base class for <see cref="IAuthenticationHandler{ParameterType,TokenType}"/>s encapsulating basic
/// common things.
/// </summary>
/// <typeparam name="ParameterType">defining the parameter type for the authentication</typeparam>
/// <typeparam name="TokenType">defining the token type for the authentication</typeparam>
public abstract class AbstractAuthenticationHandler<ParameterType, TokenType> : IAuthenticationHandler<ParameterType, TokenType> {
	/// <summary>The <c>InetSocketAddress</c> or the proxy to connect to.</summary>
	protected internal InetSocketAddress proxy;

	/// <summary>The last set parameters.</summary>
	protected internal ParameterType @params;

	/// <summary>A flag telling whether this authentication is done.</summary>
	protected internal bool done;

	/// <summary>
	/// Creates a new <see cref="AbstractAuthenticationHandler{ParameterType,TokenType}"/> to authenticate with
	/// the given <c>proxy</c>.
	/// </summary>
	/// <param name="proxy">the <c>InetSocketAddress</c> of the proxy to connect to</param>
	public AbstractAuthenticationHandler(InetSocketAddress proxy) {
		this.proxy = proxy;
	}

	public void SetParams(ParameterType input) {
		@params = input;
	}

	public bool IsDone => done;

	public abstract void Close();

	public abstract TokenType Token { get; }

	public abstract void Process();

	public abstract void Start();
}
