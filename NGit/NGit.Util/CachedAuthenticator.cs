/*
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;

/*
 * Abstract authenticator which remembers prior authentications.
 */
public abstract class CachedAuthenticator : Authenticator {
	private static readonly Collection<CachedAuthenticator.CachedAuthentication> cached = new CopyOnWriteArrayList<CachedAuthenticator.CachedAuthentication>();

	/*
	 * Add a cached authentication for future use.
	 *
	 * @param ca
	 *            the information we should remember.
	 */
	public static void Add(CachedAuthenticator.CachedAuthentication ca) {
		cached.Add(ca);
	}

	protected internal sealed override PasswordAuthentication GetPasswordAuthentication() {
		string host = GetRequestingHost();
		int port = GetRequestingPort();
		foreach (CachedAuthenticator.CachedAuthentication ca in cached) {
			if (ca.host.Equals(host) && ca.port == port) {
				return ca.ToPasswordAuthentication();
			}
		}
		PasswordAuthentication pa = PromptPasswordAuthentication();
		if (pa != null) {
			CachedAuthenticator.CachedAuthentication ca = new CachedAuthenticator.CachedAuthentication(host, port, pa.GetUserName(), Strings.New(pa.GetPassword()));
			Add(ca);
			return ca.ToPasswordAuthentication();
		}
		return null;
	}

	/*
	 * Prompt for and request authentication from the end-user.
	 *
	 * @return the authentication data; null if the user canceled the request
	 *         and does not want to continue.
	 */
	protected internal abstract PasswordAuthentication PromptPasswordAuthentication();

	/* Authentication data to remember and reuse. */
	public class CachedAuthentication {
		internal readonly string host;

		internal readonly int port;

		internal readonly string user;

		internal readonly string pass;

		/*
		 * Create a new cached authentication.
		 *
		 * @param aHost
		 *            system this is for.
		 * @param aPort
		 *            port number of the service.
		 * @param aUser
		 *            username at the service.
		 * @param aPass
		 *            password at the service.
		 */
		public CachedAuthentication(string aHost, int aPort, string aUser, string aPass) {
			host = aHost;
			port = aPort;
			user = aUser;
			pass = aPass;
		}

		internal virtual PasswordAuthentication ToPasswordAuthentication() {
			return new PasswordAuthentication(user, pass.ToCharArray());
		}
	}
}
