/*
 * Copyright (C) 2015, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using StringUtils = NGit.Util.StringUtils;

/*
 * User agent to be reported by this JGit client and server on the network.
 * <p>
 * On HTTP transports this user agent string is always supplied by the JGit
 * client in the {@code User-Agent} HTTP header.
 * <p>
 * On native transports this user agent string is always sent when JGit is a
 * server. When JGit is a client the user agent string will be supplied to the
 * remote server only if the remote server advertises its own agent identity.
 *
 * @since 4.0
 */
public class UserAgent {
	private static volatile string userAgent = ComputeUserAgent();

	private static string ComputeUserAgent() {
		return Clean("JGit/" + ComputeVersion());
		//$NON-NLS-1$
	}

	private static string ComputeVersion() {
		Package pkg = (typeof(UserAgent)).GetPackage();
		if (pkg != null) {
			string ver = pkg.GetImplementationVersion();
			if (!StringUtils.IsEmptyOrNull(ver)) {
				return ver;
			}
		}
		return "unknown";
		//$NON-NLS-1$
	}

	internal static string Clean(string s) {
		s = s.TrimAscii();
		StringBuilder b = new StringBuilder(s.Length);
		for (int i = 0; i < s.Length; i++) {
			char c = s[i];
			if (c <= 32 || c >= 127) {
				if (b.Length() > 0 && b.CharAt(b.Length() - 1) == '.') {
					continue;
				}
				c = '.';
			}
			b.Append(c);
		}
		return b.Length() > 0 ? b.ToString() : null;
	}

	/*
	 * Get the user agent string advertised by JGit.
	 *
	 * @return a string similar to {@code "JGit/4.0"}; null if the agent has
	 *         been cleared and should not be shared with a peer.
	 */
	public static string Get() {
		return userAgent;
	}

	/*
	 * Change the user agent string advertised by JGit.
	 * <p>
	 * The new string should start with {@code "JGit/"} (for example
	 * {@code "JGit/4.0"}) to advertise the implementation as JGit based.
	 * <p>
	 * Spaces and other whitespace should be avoided as these will be
	 * automatically converted to {@code "."}.
	 * <p>
	 * User agent strings are restricted to printable ASCII.
	 *
	 * @param agent
	 *            new user agent string for this running JGit library. Setting
	 *            to null or empty string will avoid sending any identification
	 *            to the peer.
	 */
	public static void Set(string agent) {
		userAgent = StringUtils.IsEmptyOrNull(agent) ? null : Clean(agent);
	}

	private UserAgent() {
	}
}
