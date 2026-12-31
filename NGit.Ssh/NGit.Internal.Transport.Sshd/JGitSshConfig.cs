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
using HostConfigEntry = SshdSharp.Client.Config.Hosts.HostConfigEntry;
using IAttributeRepository = SshdSharp.Common.IAttributeRepository;
using IHostConfigEntryResolver = SshdSharp.Client.Config.Hosts.IHostConfigEntryResolver;
using ISshConfigStore = NGit.Transport.ISshConfigStore;
using OpenSshConfigFile = NGit.Internal.Transport.Ssh.OpenSshConfigFile;
using SshConstants = NGit.Transport.SshConstants;
using SshSessionFactory = NGit.Transport.SshSessionFactory;
using SshdSocketAddress = SshdSharp.Common.Util.Net.SshdSocketAddress;

/// <summary>
/// A bridge between a JGit <see cref="ISshConfigStore"/> and the Apache MINA sshd
/// <see cref="IHostConfigEntryResolver"/>.
/// </summary>
public class JGitSshConfig : IHostConfigEntryResolver {
	private readonly ISshConfigStore configFile;

	/// <summary>
	/// Creates a new <see cref="JGitSshConfig"/> that will read the config from the
	/// given <see cref="ISshConfigStore"/>.
	/// </summary>
	/// <param name="store">to use</param>
	public JGitSshConfig(ISshConfigStore store) {
		configFile = store;
	}

	public virtual HostConfigEntry ResolveEffectiveHost(string host, int port, SocketAddress localAddress, string username, string proxyJump, IAttributeRepository attributes) {
		ISshConfigStore.IHostConfig entry = configFile == null ? ISshConfigStore.EmptyConfig : configFile.Lookup(host, port, username);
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
		string hostName = entry.GetValue(SshConstants.HostName);
		if (hostName == null || hostName.IsEmpty()) {
			hostName = host;
		}
		config.HostName = hostName;
		config.SetProperty(SshConstants.HostName, hostName);
		config.Host = SshdSocketAddress.IsIPv6Address(hostName) ? "" : hostName;
		//$NON-NLS-1$
		string user = username != null && !username.IsEmpty() ? username : entry.GetValue(SshConstants.User);
		if (user == null || user.IsEmpty()) {
			user = SshSessionFactory.GetLocalUserName();
		}
		config.SetUsername(user);
		config.SetProperty(SshConstants.User, user);
		int p = port >= 0 ? port : OpenSshConfigFile.Positive(entry.GetValue(SshConstants.Port));
		config.Port = p >= 0 ? p : SshConstants.SshDefaultPort;
		config.SetProperty(SshConstants.Port, Integer.ToString(config.Port));
		config.Identities = entry.GetValues(SshConstants.IdentityFile);
		config.IsIdentitiesOnly = OpenSshConfigFile.Flag(entry.GetValue(SshConstants.IdentitiesOnly));
		return config;
	}
}
