/*
 * Copyright (C) 2021, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd.Agent;

using Sharpen;
using HostConfigEntry = SshdSharp.Client.Config.Hosts.HostConfigEntry;
using IChannelFactory = SshdSharp.Common.Channel.IChannelFactory;
using IConnectionService = SshdSharp.Common.Session.IConnectionService;
using IConnectorFactory = NGit.Transport.Sshd.Agent.IConnectorFactory;
using IFactoryManager = SshdSharp.Common.IFactoryManager;
using ISession = SshdSharp.Common.Session.ISession;
using ISshAgent = SshdSharp.Agent.ISshAgent;
using ISshAgentFactory = SshdSharp.Agent.ISshAgentFactory;
using ISshAgentServer = SshdSharp.Agent.ISshAgentServer;
using JGitClientSession = NGit.Internal.Transport.Sshd.JGitClientSession;
using SshConstants = NGit.Transport.SshConstants;

/// <summary>A factory for creating <see cref="SshAgentClient"/>s.</summary>
public class JGitSshAgentFactory : ISshAgentFactory {
	private readonly IConnectorFactory factory;

	private readonly File homeDir;

	/// <summary>Creates a new <see cref="JGitSshAgentFactory"/>.</summary>
	/// <param name="factory"><see cref="JGitSshAgentFactory"/> to wrap</param>
	/// <param name="homeDir">for obtaining the current local user's home directory</param>
	public JGitSshAgentFactory(IConnectorFactory factory, File homeDir) {
		this.factory = factory;
		this.homeDir = homeDir;
	}

	public virtual List<IChannelFactory> GetChannelForwardingFactories(IFactoryManager manager) {
		// No agent forwarding supported.
		return Collections.EmptyList<IChannelFactory>();
	}

	public virtual ISshAgent CreateClient(ISession session, IFactoryManager manager) {
		string identityAgent = null;
		if (session is JGitClientSession) {
			HostConfigEntry hostConfig = ((JGitClientSession)session).HostConfigEntry;
			identityAgent = hostConfig.GetProperty(SshConstants.IdentityAgent, null);
		}
		if (SshConstants.None.Equals(identityAgent)) {
			return null;
		}
		return new SshAgentClient(factory.Create(identityAgent, homeDir));
	}

	public virtual ISshAgentServer CreateServer(IConnectionService service) {
		// This should be called in a server only.
		return null;
	}
}
