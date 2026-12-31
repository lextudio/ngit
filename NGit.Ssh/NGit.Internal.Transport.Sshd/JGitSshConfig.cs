/*
 * Copyright (C) 2018, 2020 Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd;

using Sharpen;
using AttributeRepository = SshdSharp.Common.AttributeRepository;
using HostConfigEntry = SshdSharp.Client.Config.Hosts.HostConfigEntry;
using HostConfigEntryResolver = SshdSharp.Client.Config.Hosts.HostConfigEntryResolver;
using OpenSshConfigFile = NGit.Internal.Transport.Ssh.OpenSshConfigFile;
using SshConfigStore = NGit.Transport.SshConfigStore;
using SshConstants = NGit.Transport.SshConstants;
using SshSessionFactory = NGit.Transport.SshSessionFactory;
using SshdSocketAddress = SshdSharp.Common.Util.Net.SshdSocketAddress;

/// <summary>
/// A bridge between a JGit <see cref="SshConfigStore"/> and the Apache MINA sshd
/// <see cref="HostConfigEntryResolver"/>.
/// </summary>
public class JGitSshConfig : HostConfigEntryResolver {
	private readonly SshConfigStore configFile;

	/// <summary>
	/// Creates a new <see cref="JGitSshConfig"/> that will read the config from the
	/// given <see cref="SshConfigStore"/>.
	/// </summary>
	/// <param name="store">to use</param>
	public JGitSshConfig(SshConfigStore store) {
		configFile = store;
	}

	public virtual HostConfigEntry ResolveEffectiveHost(string host, int port, SocketAddress localAddress, string username, string proxyJump, AttributeRepository attributes) {
		SshConfigStore.HostConfig entry = configFile == null ? SshConfigStore.EMPTY_CONFIG : configFile.Lookup(host, port, username);
		JGitHostConfigEntry config = new JGitHostConfigEntry();
		// Apache MINA conflates all keys, even multi-valued ones, in one map
		// and puts multiple values separated by commas in one string. See
		// the javadoc on HostConfigEntry.
		Map<string, string> allOptions = new TreeMap<string, string>(Strings.CASE_INSENSITIVE_ORDER);
		allOptions.PutAll(entry.Options);
		// And what if a value contains a comma??
		entry.MultiValuedOptions.EntrySet().Stream().ForEach(new ConsumerLambda<Map.Entry<string, List<string>>>((e) => allOptions.Put(e.GetKey(), Strings.Join(",", e.GetValue()))));
		//$NON-NLS-1$
		config.Properties = allOptions;
		// The following is an extension from JGitHostConfigEntry
		config.MultiValuedOptions = entry.MultiValuedOptions;
		// Also make sure the underlying properties are set
		string hostName = entry.GetValue(SshConstants.HOST_NAME);
		if (hostName == null || hostName.IsEmpty()) {
			hostName = host;
		}
		config.HostName = hostName;
		config.SetProperty(SshConstants.HOST_NAME, hostName);
		config.Host = SshdSocketAddress.IsIPv6Address(hostName) ? "" : hostName;
		//$NON-NLS-1$
		string user = username != null && !username.IsEmpty() ? username : entry.GetValue(SshConstants.USER);
		if (user == null || user.IsEmpty()) {
			user = SshSessionFactory.GetLocalUserName();
		}
		config.SetUsername(user);
		config.SetProperty(SshConstants.USER, user);
		int p = port >= 0 ? port : OpenSshConfigFile.Positive(entry.GetValue(SshConstants.PORT));
		config.Port = p >= 0 ? p : SshConstants.SSH_DEFAULT_PORT;
		config.SetProperty(SshConstants.PORT, Integer.ToString(config.Port));
		config.Identities = entry.GetValues(SshConstants.IDENTITY_FILE);
		config.IsIdentitiesOnly = OpenSshConfigFile.Flag(entry.GetValue(SshConstants.IDENTITIES_ONLY));
		return config;
	}
}
