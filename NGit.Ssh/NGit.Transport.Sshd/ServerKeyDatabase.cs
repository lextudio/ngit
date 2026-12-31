/*
 * Copyright (C) 2019 Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Sshd;

using Sharpen;
using CredentialsProvider = NGit.Transport.CredentialsProvider;

/*
 * An interface for a database of known server keys, supporting finding all
 * known keys and also deciding whether a server key is to be accepted.
 * <p>
 * Connection addresses are given as strings of the format
 * {@code [hostName]:port} if using a non-standard port (i.e., not port 22),
 * otherwise just {@code hostname}.
 * </p>
 *
 * @since 5.5
 */
public interface ServerKeyDatabase {
	/*
	 * Retrieves all known and not revoked host keys for the given addresses.
	 *
	 * @param connectAddress
	 *            IP address the session tried to connect to
	 * @param remoteAddress
	 *            IP address as reported for the remote end point
	 * @param config
	 *            giving access to potentially interesting configuration
	 *            settings
	 * @return the list of known and not revoked keys for the given addresses
	 */
	List<PublicKey> Lookup(string connectAddress, InetSocketAddress remoteAddress, ServerKeyDatabase.Configuration config);

	/*
	 * Determines whether to accept a received server host key.
	 *
	 * @param connectAddress
	 *            IP address the session tried to connect to
	 * @param remoteAddress
	 *            IP address as reported for the remote end point
	 * @param serverKey
	 *            received from the remote end
	 * @param config
	 *            giving access to potentially interesting configuration
	 *            settings
	 * @param provider
	 *            for interacting with the user, if required; may be
	 *            {@code null}
	 * @return {@code true} if the serverKey is accepted, {@code false}
	 *         otherwise
	 */
	bool Accept(string connectAddress, InetSocketAddress remoteAddress, PublicKey serverKey, ServerKeyDatabase.Configuration config, CredentialsProvider provider);

	/*
	 * A simple provider for ssh config settings related to host key checking.
	 * An instance is created by the JGit sshd framework and passed into
	 * {@link ServerKeyDatabase#lookup(String, InetSocketAddress, Configuration)}
	 * and
	 * {@link ServerKeyDatabase#accept(String, InetSocketAddress, PublicKey, Configuration, CredentialsProvider)}.
	 */
	public interface Configuration {
		/*
		 * Retrieves the list of file names from the "UserKnownHostsFile" ssh
		 * config.
		 *
		 * @return the list as configured, with ~ already replaced
		 */
		List<string> UserKnownHostsFiles { get; }

		/*
		 * Retrieves the list of file names from the "GlobalKnownHostsFile" ssh
		 * config.
		 *
		 * @return the list as configured, with ~ already replaced
		 */
		List<string> GlobalKnownHostsFiles { get; }

		/*
		 * The possible values for the "StrictHostKeyChecking" ssh config.
		 */
		public class StrictHostKeyChecking : Sharpen.Enum {
			/*
			 * "ask"; default: ask the user whether to accept (and store) a new
			 * or mismatched key.
			 */
			public static readonly StrictHostKeyChecking ASK = (StrictHostKeyChecking)new StrictHostKeyChecking().Init("ASK", 0);

			/*
			 * "yes", "on": never accept new or mismatched keys.
			 */
			public static readonly StrictHostKeyChecking REQUIRE_MATCH = (StrictHostKeyChecking)new StrictHostKeyChecking().Init("REQUIRE_MATCH", 1);

			/*
			 * "no", "off": always accept new or mismatched keys.
			 */
			public static readonly StrictHostKeyChecking ACCEPT_ANY = (StrictHostKeyChecking)new StrictHostKeyChecking().Init("ACCEPT_ANY", 2);

			/*
			 * "accept-new": accept new keys, but never accept modified keys.
			 */
			public static readonly StrictHostKeyChecking ACCEPT_NEW = (StrictHostKeyChecking)new StrictHostKeyChecking().Init("ACCEPT_NEW", 3);

			private static readonly StrictHostKeyChecking[] values_ = { ASK, REQUIRE_MATCH, ACCEPT_ANY, ACCEPT_NEW };

			public static StrictHostKeyChecking[] Values() {
				return (StrictHostKeyChecking[])values_.Clone();
			}

			public static StrictHostKeyChecking ValueOf(string name) {
				return (StrictHostKeyChecking)Sharpen.Enum.ValueOf(typeof(StrictHostKeyChecking), name);
			}
		}

		/*
		 * Obtains the value of the "StrictHostKeyChecking" ssh config.
		 *
		 * @return the {@link StrictHostKeyChecking}
		 */
		ServerKeyDatabase.Configuration.StrictHostKeyChecking GetStrictHostKeyChecking();

		/*
		 * Obtains the value of the "HashKnownHosts" ssh config.
		 *
		 * @return {@code true} if new entries should be stored with hashed host
		 *         information, {@code false} otherwise
		 */
		bool HashKnownHosts { get; }

		/*
		 * Obtains the user name used in the connection attempt.
		 *
		 * @return the user name
		 */
		string Username { get; }
	}
}
