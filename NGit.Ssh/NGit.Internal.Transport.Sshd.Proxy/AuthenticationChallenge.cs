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

/*
 * A simple representation of an authentication challenge as sent in a
 * "WWW-Authenticate" or "Proxy-Authenticate" header. Such challenges start with
 * a mechanism name, followed either by one single token, or by a list of
 * key=value pairs.
 *
 * @see <a href="https://tools.ietf.org/html/rfc7235#section-2.1">RFC 7235, sec.
 *      2.1</a>
 */
public class AuthenticationChallenge {
	private readonly string mechanism;

	private string token;

	private Map<string, string> arguments;

	/*
	 * Create a new {@link AuthenticationChallenge} with the given mechanism.
	 *
	 * @param mechanism
	 *            for the challenge
	 */
	public AuthenticationChallenge(string mechanism) {
		this.mechanism = mechanism;
	}

	/*
	 * Retrieves the authentication mechanism specified by this challenge, for
	 * instance "Basic".
	 *
	 * @return the mechanism name
	 */
	public virtual string GetMechanism() {
		return mechanism;
	}

	/*
	 * Retrieves the token of the challenge, if any.
	 *
	 * @return the token, or {@code null} if there is none.
	 */
	public virtual string GetToken() {
		return token;
	}

	/*
	 * Retrieves the arguments of the challenge.
	 *
	 * @return a possibly empty map of the key=value arguments of the challenge
	 */
	public virtual Map<string, string> GetArguments() {
		return arguments == null ? Collections.EmptyMap<string, string>() : arguments;
	}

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
