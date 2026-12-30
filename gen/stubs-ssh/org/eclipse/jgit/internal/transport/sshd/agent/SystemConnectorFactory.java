package org.eclipse.jgit.internal.transport.sshd.agent;

import java.io.File;
import java.io.IOException;
import java.util.Collection;

import org.eclipse.jgit.transport.sshd.agent.Connector;
import org.eclipse.jgit.transport.sshd.agent.ConnectorFactory;

/** The agent of OpenSSH, over a socket or a pipe. NGit.Ssh/own has it in C#. */
public final class SystemConnectorFactory implements ConnectorFactory {

	@Override
	public native Connector create(String identityAgent, File homeDir) throws IOException;

	@Override
	public native boolean isSupported();

	@Override
	public native String getName();

	@Override
	public native Collection<ConnectorDescriptor> getSupportedConnectors();

	@Override
	public native ConnectorDescriptor getDefaultConnector();
}
