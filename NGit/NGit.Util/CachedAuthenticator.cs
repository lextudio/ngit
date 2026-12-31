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

/// <summary>Abstract authenticator which remembers prior authentications.</summary>
public abstract class CachedAuthenticator : Authenticator {
	private static readonly Collection<CachedAuthenticator.CachedAuthentication> cached = new CopyOnWriteArrayList<CachedAuthenticator.CachedAuthentication>();

	/// <summary>Add a cached authentication for future use.</summary>
	/// <param name="ca">the information we should remember.</param>
	public static void Add(CachedAuthenticator.CachedAuthentication ca) {
		cached.Add(ca);
	}

	protected sealed override PasswordAuthentication GetPasswordAuthentication() {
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

	/// <summary>Prompt for and request authentication from the end-user.</summary>
	/// <returns>
	/// the authentication data; null if the user canceled the request
	///         and does not want to continue.
	/// </returns>
	protected internal abstract PasswordAuthentication PromptPasswordAuthentication();

	/// <summary>Authentication data to remember and reuse.</summary>
	public class CachedAuthentication {
		internal readonly string host;

		internal readonly int port;

		internal readonly string user;

		internal readonly string pass;

		/// <summary>Create a new cached authentication.</summary>
		/// <param name="aHost">system this is for.</param>
		/// <param name="aPort">port number of the service.</param>
		/// <param name="aUser">username at the service.</param>
		/// <param name="aPass">password at the service.</param>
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
