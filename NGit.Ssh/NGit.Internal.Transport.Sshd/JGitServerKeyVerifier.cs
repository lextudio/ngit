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

/*
 * A bridge between the {@link ServerKeyVerifier} from Apache MINA sshd and our
 * {@link ServerKeyDatabase}.
 */
public class JGitServerKeyVerifier : ServerKeyVerifier, ServerKeyLookup {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(JGitServerKeyVerifier));

	private readonly ServerKeyDatabase database;

	/*
	 * Creates a new {@link JGitServerKeyVerifier} using the given
	 * {@link ServerKeyDatabase}.
	 *
	 * @param database
	 *            to use
	 */
	public JGitServerKeyVerifier(ServerKeyDatabase database) {
		this.database = database;
	}

	public virtual List<PublicKey> Lookup(ClientSession session, SocketAddress remoteAddress) {
		if (!(session is JGitClientSession)) {
			LOG.Warn("Internal error: wrong session kind: " + session.GetType().GetName());
			return Collections.EmptyList<PublicKey>();
		}
		if (!(remoteAddress is InetSocketAddress)) {
			return Collections.EmptyList<PublicKey>();
		}
		JGitServerKeyVerifier.SessionConfig config = new JGitServerKeyVerifier.SessionConfig((JGitClientSession)session);
		SshdSocketAddress connectAddress = SshdSocketAddress.ToSshdSocketAddress(session.GetConnectAddress());
		string connect = KnownHostHashValue.CreateHostPattern(connectAddress.GetHostName(), connectAddress.GetPort());
		return database.Lookup(connect, (InetSocketAddress)remoteAddress, config);
	}

	public virtual bool VerifyServerKey(ClientSession session, SocketAddress remoteAddress, PublicKey serverKey) {
		if (!(session is JGitClientSession)) {
			LOG.Warn("Internal error: wrong session kind: " + session.GetType().GetName());
			return false;
		}
		if (!(remoteAddress is InetSocketAddress)) {
			return false;
		}
		JGitServerKeyVerifier.SessionConfig config = new JGitServerKeyVerifier.SessionConfig((JGitClientSession)session);
		SshdSocketAddress connectAddress = SshdSocketAddress.ToSshdSocketAddress(session.GetConnectAddress());
		string connect = KnownHostHashValue.CreateHostPattern(connectAddress.GetHostName(), connectAddress.GetPort());
		CredentialsProvider provider = ((JGitClientSession)session).GetCredentialsProvider();
		return database.Accept(connect, (InetSocketAddress)remoteAddress, serverKey, config, provider);
	}

	internal class SessionConfig : ServerKeyDatabase.Configuration {
		internal readonly JGitClientSession session;

		public SessionConfig(JGitClientSession session) {
			this.session = session;
		}

		internal List<string> Get(string key) {
			HostConfigEntry entry = session.GetHostConfigEntry();
			if (entry is JGitHostConfigEntry) {
				// Always true!
				return ((JGitHostConfigEntry)entry).GetMultiValuedOptions().Get(key);
			}
			return Collections.EmptyList<string>();
		}

		public virtual List<string> GetUserKnownHostsFiles() {
			return Get(SshConstants.USER_KNOWN_HOSTS_FILE);
		}

		public virtual List<string> GetGlobalKnownHostsFiles() {
			return Get(SshConstants.GLOBAL_KNOWN_HOSTS_FILE);
		}

		public virtual ServerKeyDatabase.Configuration.StrictHostKeyChecking GetStrictHostKeyChecking() {
			HostConfigEntry entry = session.GetHostConfigEntry();
			string value = entry.GetProperty(SshConstants.STRICT_HOST_KEY_CHECKING, "ask");
			//$NON-NLS-1$
			switch (value.ToLowerCase(Locale.ROOT)) {
			case SshConstants.YES:
			case SshConstants.ON:
				return ServerKeyDatabase.Configuration.StrictHostKeyChecking.REQUIRE_MATCH;
			case SshConstants.NO:
			case SshConstants.OFF:
				return ServerKeyDatabase.Configuration.StrictHostKeyChecking.ACCEPT_ANY;
			case "accept-new":
				//$NON-NLS-1$
				return ServerKeyDatabase.Configuration.StrictHostKeyChecking.ACCEPT_NEW;
			default:
				return ServerKeyDatabase.Configuration.StrictHostKeyChecking.ASK;
			}
		}

		public virtual bool GetHashKnownHosts() {
			HostConfigEntry entry = session.GetHostConfigEntry();
			return OpenSshConfigFile.Flag(entry.GetProperty(SshConstants.HASH_KNOWN_HOSTS));
		}

		public virtual string GetUsername() {
			return session.GetUsername();
		}
	}
}
