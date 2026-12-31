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

/// <summary>
/// An interface for a database of known server keys, supporting finding all
/// known keys and also deciding whether a server key is to be accepted.
/// </summary>
/// <remarks>
/// Connection addresses are given as strings of the format
/// <c>[hostName]:port</c> if using a non-standard port (i.e., not port 22),
/// otherwise just <c>hostname</c>.
/// </remarks>
[Sharpen.JavaName("ServerKeyDatabase")]
public interface IServerKeyDatabase {
	/// <summary>Retrieves all known and not revoked host keys for the given addresses.</summary>
	/// <param name="connectAddress">IP address the session tried to connect to</param>
	/// <param name="remoteAddress">IP address as reported for the remote end point</param>
	/// <param name="config">
	/// giving access to potentially interesting configuration
	///            settings
	/// </param>
	/// <returns>the list of known and not revoked keys for the given addresses</returns>
	List<PublicKey> Lookup(string connectAddress, InetSocketAddress remoteAddress, IServerKeyDatabase.IConfiguration config);

	/// <summary>Determines whether to accept a received server host key.</summary>
	/// <param name="connectAddress">IP address the session tried to connect to</param>
	/// <param name="remoteAddress">IP address as reported for the remote end point</param>
	/// <param name="serverKey">received from the remote end</param>
	/// <param name="config">
	/// giving access to potentially interesting configuration
	///            settings
	/// </param>
	/// <param name="provider">
	/// for interacting with the user, if required; may be
	///            <c>null</c>
	/// </param>
	/// <returns>
	/// <c>true</c> if the serverKey is accepted, <c>false</c>
	///         otherwise
	/// </returns>
	bool Accept(string connectAddress, InetSocketAddress remoteAddress, PublicKey serverKey, IServerKeyDatabase.IConfiguration config, CredentialsProvider provider);

	/// <summary>
	/// A simple provider for ssh config settings related to host key checking.
	/// An instance is created by the JGit sshd framework and passed into
	/// <see cref="IServerKeyDatabase.Lookup"/>
	/// and
	/// <see cref="IServerKeyDatabase.Accept"/>.
	/// </summary>
	[Sharpen.JavaName("Configuration")]
	public interface IConfiguration {
		/// <summary>
		/// Retrieves the list of file names from the "UserKnownHostsFile" ssh
		/// config.
		/// </summary>
		/// <value>the list as configured, with ~ already replaced</value>
		List<string> UserKnownHostsFiles { get; }

		/// <summary>
		/// Retrieves the list of file names from the "GlobalKnownHostsFile" ssh
		/// config.
		/// </summary>
		/// <value>the list as configured, with ~ already replaced</value>
		List<string> GlobalKnownHostsFiles { get; }

		/// <summary>The possible values for the "StrictHostKeyChecking" ssh config.</summary>
		public class StrictHostKeyChecking : Sharpen.Enum {
			/// <summary>
			/// "ask"; default: ask the user whether to accept (and store) a new
			/// or mismatched key.
			/// </summary>
			[Sharpen.JavaName("ASK")] public static readonly StrictHostKeyChecking Ask = (StrictHostKeyChecking)new StrictHostKeyChecking().Init("ASK", 0);

			/// <summary>"yes", "on": never accept new or mismatched keys.</summary>
			[Sharpen.JavaName("REQUIRE_MATCH")] public static readonly StrictHostKeyChecking RequireMatch = (StrictHostKeyChecking)new StrictHostKeyChecking().Init("REQUIRE_MATCH", 1);

			/// <summary>"no", "off": always accept new or mismatched keys.</summary>
			[Sharpen.JavaName("ACCEPT_ANY")] public static readonly StrictHostKeyChecking AcceptAny = (StrictHostKeyChecking)new StrictHostKeyChecking().Init("ACCEPT_ANY", 2);

			/// <summary>"accept-new": accept new keys, but never accept modified keys.</summary>
			[Sharpen.JavaName("ACCEPT_NEW")] public static readonly StrictHostKeyChecking AcceptNew = (StrictHostKeyChecking)new StrictHostKeyChecking().Init("ACCEPT_NEW", 3);

			private static readonly StrictHostKeyChecking[] values_ = { Ask, RequireMatch, AcceptAny, AcceptNew };

			public static StrictHostKeyChecking[] Values() {
				return (StrictHostKeyChecking[])values_.Clone();
			}

			public static StrictHostKeyChecking ValueOf(string name) {
				return (StrictHostKeyChecking)Sharpen.Enum.ValueOf(typeof(StrictHostKeyChecking), name);
			}
		}

		/// <summary>Obtains the value of the "StrictHostKeyChecking" ssh config.</summary>
		/// <returns>the <see cref="IServerKeyDatabase.IConfiguration.StrictHostKeyChecking"/></returns>
		IServerKeyDatabase.IConfiguration.StrictHostKeyChecking GetStrictHostKeyChecking();

		/// <summary>Obtains the value of the "HashKnownHosts" ssh config.</summary>
		/// <value>
		/// <c>true</c> if new entries should be stored with hashed host
		///         information, <c>false</c> otherwise
		/// </value>
		bool HashKnownHosts { get; }

		/// <summary>Obtains the user name used in the connection attempt.</summary>
		/// <value>the user name</value>
		string Username { get; }
	}
}
