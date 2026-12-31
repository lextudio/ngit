/*
 * Copyright (C) 2018, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd.Proxy;

using Sharpen;

/// <summary>
/// A simple representation of an authentication challenge as sent in a
/// "WWW-Authenticate" or "Proxy-Authenticate" header. Such challenges start with
/// a mechanism name, followed either by one single token, or by a list of
/// key=value pairs.
/// </summary>
/// <seealso href="https://tools.ietf.org/html/rfc7235#section-2.1"/>
public class AuthenticationChallenge {
	private readonly string mechanism;

	private string token;

	private Map<string, string> arguments;

	/// <summary>Create a new <see cref="AuthenticationChallenge"/> with the given mechanism.</summary>
	/// <param name="mechanism">for the challenge</param>
	public AuthenticationChallenge(string mechanism) {
		this.mechanism = mechanism;
	}

	/// <summary>
	/// Retrieves the authentication mechanism specified by this challenge, for
	/// instance "Basic".
	/// </summary>
	/// <value>the mechanism name</value>
	public virtual string Mechanism => mechanism;

	/// <summary>Retrieves the token of the challenge, if any.</summary>
	/// <value>the token, or <c>null</c> if there is none.</value>
	public virtual string Token => token;

	/// <summary>Retrieves the arguments of the challenge.</summary>
	/// <value>a possibly empty map of the key=value arguments of the challenge</value>
	public virtual Map<string, string> Arguments => arguments == null ? Collections.EmptyMap<string, string>() : arguments;

	internal virtual void AddArgument(string key, string value) {
		if (arguments == null) {
			arguments = new LinkedHashMap<string, string>();
		}
		arguments.Put(key, value);
	}

	internal virtual void SetToken(string token) {
		this.token = token;
	}

	public override string ToString() {
		return "AuthenticationChallenge[" + mechanism + ',' + token + ',' + (arguments == null ? "<none>" : arguments.ToString()) + ']';
		//$NON-NLS-1$
	}
}
