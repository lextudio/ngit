/*
 * Copyright (C) 2019 Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd;

using Sharpen;
using ClientSession = SshdSharp.Client.Session.ClientSession;
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using HostConfigEntry = SshdSharp.Client.Config.Hosts.HostConfigEntry;
using KnownHostHashValue = SshdSharp.Client.Config.Hosts.KnownHostHashValue;
using OpenSshConfigFile = NGit.Internal.Transport.Ssh.OpenSshConfigFile;
using ServerKeyDatabase = NGit.Transport.Sshd.ServerKeyDatabase;
using ServerKeyVerifier = SshdSharp.Client.Keyverifier.ServerKeyVerifier;
using SshConstants = NGit.Transport.SshConstants;
using SshdSocketAddress = SshdSharp.Common.Util.Net.SshdSocketAddress;

/// <summary>
/// A bridge between the <see cref="ServerKeyVerifier"/> from Apache MINA sshd and our
/// <see cref="ServerKeyDatabase"/>.
/// </summary>
public class JGitServerKeyVerifier : ServerKeyVerifier, ServerKeyLookup {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(JGitServerKeyVerifier));

	private readonly ServerKeyDatabase database;

	/// <summary>
	/// Creates a new <see cref="JGitServerKeyVerifier"/> using the given
	/// <see cref="ServerKeyDatabase"/>.
	/// </summary>
	/// <param name="database">to use</param>
	public JGitServerKeyVerifier(ServerKeyDatabase database) {
		this.database = database;
	}

	public virtual List<PublicKey> Lookup(ClientSession session, SocketAddress remoteAddress) {
		if (!(session is JGitClientSession)) {
			Log.Warn("Internal error: wrong session kind: " + session.GetType().GetName());
			return Collections.EmptyList<PublicKey>();
		}
		if (!(remoteAddress is InetSocketAddress)) {
			return Collections.EmptyList<PublicKey>();
		}
		JGitServerKeyVerifier.SessionConfig config = new JGitServerKeyVerifier.SessionConfig((JGitClientSession)session);
		SshdSocketAddress connectAddress = SshdSocketAddress.ToSshdSocketAddress(session.ConnectAddress);
		string connect = KnownHostHashValue.CreateHostPattern(connectAddress.HostName, connectAddress.Port);
		return database.Lookup(connect, (InetSocketAddress)remoteAddress, config);
	}

	public virtual bool VerifyServerKey(ClientSession session, SocketAddress remoteAddress, PublicKey serverKey) {
		if (!(session is JGitClientSession)) {
			Log.Warn("Internal error: wrong session kind: " + session.GetType().GetName());
			return false;
		}
		if (!(remoteAddress is InetSocketAddress)) {
			return false;
		}
		JGitServerKeyVerifier.SessionConfig config = new JGitServerKeyVerifier.SessionConfig((JGitClientSession)session);
		SshdSocketAddress connectAddress = SshdSocketAddress.ToSshdSocketAddress(session.ConnectAddress);
		string connect = KnownHostHashValue.CreateHostPattern(connectAddress.HostName, connectAddress.Port);
		CredentialsProvider provider = ((JGitClientSession)session).CredentialsProvider;
		return database.Accept(connect, (InetSocketAddress)remoteAddress, serverKey, config, provider);
	}

	internal class SessionConfig : ServerKeyDatabase.Configuration {
		internal readonly JGitClientSession session;

		public SessionConfig(JGitClientSession session) {
			this.session = session;
		}

		internal List<string> Get(string key) {
			HostConfigEntry entry = session.HostConfigEntry;
			if (entry is JGitHostConfigEntry) {
				// Always true!
				return ((JGitHostConfigEntry)entry).MultiValuedOptions.Get(key);
			}
			return Collections.EmptyList<string>();
		}

		public virtual List<string> UserKnownHostsFiles => Get(SshConstants.UserKnownHostsFile);

		public virtual List<string> GlobalKnownHostsFiles => Get(SshConstants.GlobalKnownHostsFile);

		public virtual ServerKeyDatabase.Configuration.StrictHostKeyChecking GetStrictHostKeyChecking() {
			HostConfigEntry entry = session.HostConfigEntry;
			string value = entry.GetProperty(SshConstants.StrictHostKeyChecking, "ask");
			//$NON-NLS-1$
			switch (value.ToLowerCase(Locale.ROOT)) {
			case SshConstants.Yes:
			case SshConstants.On:
				return ServerKeyDatabase.Configuration.StrictHostKeyChecking.RequireMatch;
			case SshConstants.No:
			case SshConstants.Off:
				return ServerKeyDatabase.Configuration.StrictHostKeyChecking.AcceptAny;
			case "accept-new":
				//$NON-NLS-1$
				return ServerKeyDatabase.Configuration.StrictHostKeyChecking.AcceptNew;
			default:
				return ServerKeyDatabase.Configuration.StrictHostKeyChecking.Ask;
			}
		}

		public virtual bool HashKnownHosts {
			get {
				HostConfigEntry entry = session.HostConfigEntry;
				return OpenSshConfigFile.Flag(entry.GetProperty(SshConstants.HashKnownHosts));
			}
		}

		public virtual string Username => session.Username;
	}
}
