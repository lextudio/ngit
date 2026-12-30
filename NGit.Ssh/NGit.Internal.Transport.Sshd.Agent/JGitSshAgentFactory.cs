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
using ChannelFactory = SshdSharp.Common.Channel.ChannelFactory;
using ConnectionService = SshdSharp.Common.Session.ConnectionService;
using ConnectorFactory = NGit.Transport.Sshd.Agent.ConnectorFactory;
using FactoryManager = SshdSharp.Common.FactoryManager;
using HostConfigEntry = SshdSharp.Client.Config.Hosts.HostConfigEntry;
using JGitClientSession = NGit.Internal.Transport.Sshd.JGitClientSession;
using Session = SshdSharp.Common.Session.Session;
using SshAgent = SshdSharp.Agent.SshAgent;
using SshAgentFactory = SshdSharp.Agent.SshAgentFactory;
using SshAgentServer = SshdSharp.Agent.SshAgentServer;
using SshConstants = NGit.Transport.SshConstants;

/*
 * A factory for creating {@link SshAgentClient}s.
 */
public class JGitSshAgentFactory : SshAgentFactory {
	private readonly ConnectorFactory factory;

	private readonly File homeDir;

	/*
	 * Creates a new {@link JGitSshAgentFactory}.
	 *
	 * @param factory
	 *            {@link JGitSshAgentFactory} to wrap
	 * @param homeDir
	 *            for obtaining the current local user's home directory
	 */
	public JGitSshAgentFactory(ConnectorFactory factory, File homeDir) {
		this.factory = factory;
		this.homeDir = homeDir;
	}

	public virtual List<ChannelFactory> GetChannelForwardingFactories(FactoryManager manager) {
		// No agent forwarding supported.
		return Collections.EmptyList<ChannelFactory>();
	}

	public virtual SshAgent CreateClient(Session session, FactoryManager manager) {
		string identityAgent = null;
		if (session is JGitClientSession) {
			HostConfigEntry hostConfig = ((JGitClientSession)session).GetHostConfigEntry();
			identityAgent = hostConfig.GetProperty(SshConstants.IDENTITY_AGENT, null);
		}
		if (SshConstants.NONE.Equals(identityAgent)) {
			return null;
		}
		return new SshAgentClient(factory.Create(identityAgent, homeDir));
	}

	public virtual SshAgentServer CreateServer(ConnectionService service) {
		// This should be called in a server only.
		return null;
	}
}
