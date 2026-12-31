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
/// An <c>AuthenticationHandler</c> encapsulates a possibly multi-step
/// authentication protocol. Intended usage:
/// </summary>
/// <typeparam name="ParameterType">
/// defining the parameter type for <see cref="IAuthenticationHandler{ParameterType,TokenType}.SetParams"/>
/// </typeparam>
/// <typeparam name="TokenType">
/// defining the token type for <see cref="IAuthenticationHandler{ParameterType,TokenType}.Token"/>
/// </typeparam>
/// <remarks>
/// <code>
/// setParams(something);
/// start();
/// sendToken(getToken());
/// while (!isDone()) {
/// 	setParams(receiveMessageAndExtractParams());
/// 	process();
/// 	Object t = getToken();
/// 	if (t != null) {
/// 		sendToken(t);
/// 	}
/// }
/// </code>
///
/// An <c>AuthenticationHandler</c> may be stateful and therefore is a
/// <c>Closeable</c>.
/// </remarks>
[Sharpen.JavaName("AuthenticationHandler")]
public interface IAuthenticationHandler<ParameterType, out TokenType> : Closeable {
	/// <summary>
	/// Produces the initial authentication token that can be then retrieved via
	/// <see cref="IAuthenticationHandler{ParameterType,TokenType}.Token"/>.
	/// </summary>
	/// <exception cref="System.Exception">if an error occurs</exception>
	void Start();

	/// <summary>Produces the next authentication token, if any.</summary>
	/// <exception cref="System.Exception">if an error occurs</exception>
	void Process();

	/// <summary>
	/// Sets the parameters for the next token generation via <see cref="IAuthenticationHandler{ParameterType,TokenType}.Start"/> or
	/// <see cref="IAuthenticationHandler{ParameterType,TokenType}.Process"/>.
	/// </summary>
	/// <param name="input">to set, may be <c>null</c></param>
	void SetParams(ParameterType input);

	/// <summary>Retrieves the last token generated.</summary>
	/// <value>the token, or <c>null</c> if there is none</value>
	/// <exception cref="System.Exception">if an error occurs</exception>
	TokenType Token { get; }

	/// <summary>
	/// Tells whether is authentication mechanism is done (successfully or
	/// unsuccessfully).
	/// </summary>
	/// <value>whether this authentication is done</value>
	bool IsDone { get; }
}
