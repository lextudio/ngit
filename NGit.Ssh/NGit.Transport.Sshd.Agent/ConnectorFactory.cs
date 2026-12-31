/*
 * Copyright (C) 2021, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Sshd.Agent;

using Sharpen;
using ConnectorFactoryProvider = NGit.Internal.Transport.Sshd.Agent.ConnectorFactoryProvider;
using SshdSessionFactory = NGit.Transport.Sshd.SshdSessionFactory;

/// <summary>
/// A factory for creating <see cref="Connector"/>s. This is a service provider
/// interface; implementations are discovered via the
/// <c>java.util.ServiceLoader</c>, or can be set explicitly on a
/// <see cref="SshdSessionFactory"/>.
/// </summary>
public interface ConnectorFactory {
	/// <summary>
	/// Retrieves the currently set default <see cref="ConnectorFactory"/>. This is the
	/// factory that is used unless overridden by the
	/// <see cref="SshdSessionFactory"/>.
	/// </summary>
	/// <returns>
	/// the current default factory; may be <c>null</c> if none is set
	///         and the <c>java.util.ServiceLoader</c> cannot find any suitable
	///         implementation
	/// </returns>
	public static ConnectorFactory GetDefault() {
		return ConnectorFactoryProvider.GetDefaultFactory();
	}

	/// <summary>
	/// Sets a default <see cref="ConnectorFactory"/>. This is the factory that is used
	/// unless overridden by the
	/// <see cref="SshdSessionFactory"/>.
	/// </summary>
	/// <param name="factory">
	/// <see cref="ConnectorFactory"/> to set, or <c>null</c> to revert to
	///            the default behavior of using the
	///            <c>java.util.ServiceLoader</c>.
	/// </param>
	/// <remarks>
	/// If no default factory is set programmatically, an implementation is
	/// discovered via the <c>java.util.ServiceLoader</c>.
	/// </remarks>
	public static void SetDefault(ConnectorFactory factory) {
		ConnectorFactoryProvider.SetDefaultFactory(factory);
	}

	/// <summary>Creates a new <see cref="Connector"/>.</summary>
	/// <param name="identityAgent">
	/// identifies the wanted agent connection; if <c>null</c>, the
	///            factory is free to provide a <see cref="Connector"/> to a default
	///            agent. The value will typically come from the
	///            <c>IdentityAgent</c> setting in <c>~/.ssh/config</c>.
	/// </param>
	/// <param name="homeDir">
	/// the current local user's home directory as configured in the
	///            <see cref="SshdSessionFactory"/>
	/// </param>
	/// <returns>a new <see cref="Connector"/></returns>
	/// <exception cref="System.IO.IOException">if no connector can be created</exception>
	Connector Create(string identityAgent, File homeDir);

	/// <summary>
	/// Tells whether this <see cref="ConnectorFactory"/> is applicable on the
	/// currently running platform.
	/// </summary>
	/// <value><c>true</c> if the factory can be used, <c>false</c> otherwise</value>
	bool IsSupported { get; }

	/// <summary>Retrieves a name for this factory.</summary>
	/// <value>the name</value>
	string Name { get; }

	/// <summary>
	/// <see cref="ConnectorFactory.ConnectorDescriptor"/>s describe available <see cref="Connector"/>s a
	/// <see cref="ConnectorFactory"/> may provide.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A <see cref="ConnectorFactory"/> may support connecting to different SSH
	/// agents. Agents are identified by name; a user can choose a specific agent
	/// for instance via the <c>IdentityAgent</c> setting in
	/// <c>~/.ssh/config</c>.
	/// </para>
	/// <para>
	/// OpenSSH knows two built-in names: "none" for not using any agent, and
	/// "SSH_AUTH_SOCK" for using an agent that communicates over a Unix domain
	/// socket given by the value of environment variable <c>SSH_AUTH_SOCK</c>.
	/// Other agents can be specified in OpenSSH by specifying the socket file
	/// directly. (The "standard" OpenBSD OpenSSH knows only this communication
	/// mechanism.) "SSH_AUTH_SOCK" is also the default in OpenBSD OpenSSH if
	/// nothing is configured.
	/// </para>
	/// <para>
	/// A particular <see cref="ConnectorFactory"/> may support more communication
	/// mechanisms or different agents. For instance, a factory on Windows might
	/// support Pageant, Win32-OpenSSH, or even git bash ssh-agent, and might
	/// accept internal names like "pageant", "openssh", "SSH_AUTH_SOCK" in
	/// <see cref="ConnectorFactory.Create"/> to choose among them.
	/// </para>
	/// The <see cref="ConnectorFactory.ConnectorDescriptor"/> interface and the
	/// <see cref="ConnectorFactory.SupportedConnectors"/> and
	/// <see cref="ConnectorFactory.DefaultConnector"/> methods provide a way for
	/// code using a <see cref="ConnectorFactory"/> to learn what the factory supports
	/// and thus implement some way by which a user can influence the default
	/// behavior if <c>IdentityAgent</c> is not set or
	/// <see cref="ConnectorFactory.Create"/> is called with
	/// <c>identityAgent == null</c>.
	/// </remarks>
	public interface ConnectorDescriptor {
		/// <summary>
		/// Retrieves the internal name of a supported <see cref="Connector"/>. The
		/// internal name is the one a user can specify for instance in the
		/// <c>IdentityAgent</c> setting in <c>~/.ssh/config</c> to select the
		/// connector.
		/// </summary>
		/// <value>the internal name; not empty</value>
		string IdentityAgent { get; }

		/// <summary>
		/// Retrieves a display name for a <see cref="Connector"/>, suitable for
		/// showing in a UI.
		/// </summary>
		/// <value>the display name; properly localized and not empty</value>
		string DisplayName { get; }
	}

	/// <summary>Tells which kinds of SSH agents this <see cref="ConnectorFactory"/> supports.</summary>
	/// <value>
	/// an immutable collection of <see cref="ConnectorFactory.ConnectorDescriptor"/>s,
	///         including <see cref="ConnectorFactory.DefaultConnector"/> and not including a
	///         descriptor for internal name "none"
	/// </value>
	/// <remarks>
	/// An implementation of this method should document the possible values it
	/// returns.
	/// </remarks>
	Collection<ConnectorFactory.ConnectorDescriptor> SupportedConnectors { get; }

	/// <summary>
	/// Tells what kind of <see cref="Connector"/> this <see cref="ConnectorFactory"/>
	/// creates if <see cref="ConnectorFactory.Create"/> is called with
	/// <c>identityAgent == null</c>.
	/// </summary>
	/// <value>a <see cref="ConnectorFactory.ConnectorDescriptor"/> for the default connector</value>
	ConnectorFactory.ConnectorDescriptor DefaultConnector { get; }
}
