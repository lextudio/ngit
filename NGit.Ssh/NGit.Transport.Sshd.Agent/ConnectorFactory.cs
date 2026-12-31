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
/// A factory for creating <see cref="IConnector"/>s. This is a service provider
/// interface; implementations are discovered via the
/// <c>java.util.ServiceLoader</c>, or can be set explicitly on a
/// <see cref="SshdSessionFactory"/>.
/// </summary>
[Sharpen.JavaName("ConnectorFactory")]
public interface IConnectorFactory {
	/// <summary>
	/// Retrieves the currently set default <see cref="IConnectorFactory"/>. This is the
	/// factory that is used unless overridden by the
	/// <see cref="SshdSessionFactory"/>.
	/// </summary>
	/// <returns>
	/// the current default factory; may be <c>null</c> if none is set
	///         and the <c>java.util.ServiceLoader</c> cannot find any suitable
	///         implementation
	/// </returns>
	public static IConnectorFactory GetDefault() {
		return ConnectorFactoryProvider.GetDefaultFactory();
	}

	/// <summary>
	/// Sets a default <see cref="IConnectorFactory"/>. This is the factory that is used
	/// unless overridden by the
	/// <see cref="SshdSessionFactory"/>.
	/// </summary>
	/// <param name="factory">
	/// <see cref="IConnectorFactory"/> to set, or <c>null</c> to revert to
	///            the default behavior of using the
	///            <c>java.util.ServiceLoader</c>.
	/// </param>
	/// <remarks>
	/// If no default factory is set programmatically, an implementation is
	/// discovered via the <c>java.util.ServiceLoader</c>.
	/// </remarks>
	public static void SetDefault(IConnectorFactory factory) {
		ConnectorFactoryProvider.SetDefaultFactory(factory);
	}

	/// <summary>Creates a new <see cref="IConnector"/>.</summary>
	/// <param name="identityAgent">
	/// identifies the wanted agent connection; if <c>null</c>, the
	///            factory is free to provide a <see cref="IConnector"/> to a default
	///            agent. The value will typically come from the
	///            <c>IdentityAgent</c> setting in <c>~/.ssh/config</c>.
	/// </param>
	/// <param name="homeDir">
	/// the current local user's home directory as configured in the
	///            <see cref="SshdSessionFactory"/>
	/// </param>
	/// <returns>a new <see cref="IConnector"/></returns>
	/// <exception cref="System.IO.IOException">if no connector can be created</exception>
	IConnector Create(string identityAgent, File homeDir);

	/// <summary>
	/// Tells whether this <see cref="IConnectorFactory"/> is applicable on the
	/// currently running platform.
	/// </summary>
	/// <value><c>true</c> if the factory can be used, <c>false</c> otherwise</value>
	bool IsSupported { get; }

	/// <summary>Retrieves a name for this factory.</summary>
	/// <value>the name</value>
	string Name { get; }

	/// <summary>
	/// <see cref="IConnectorFactory.IConnectorDescriptor"/>s describe available <see cref="IConnector"/>s a
	/// <see cref="IConnectorFactory"/> may provide.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A <see cref="IConnectorFactory"/> may support connecting to different SSH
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
	/// A particular <see cref="IConnectorFactory"/> may support more communication
	/// mechanisms or different agents. For instance, a factory on Windows might
	/// support Pageant, Win32-OpenSSH, or even git bash ssh-agent, and might
	/// accept internal names like "pageant", "openssh", "SSH_AUTH_SOCK" in
	/// <see cref="IConnectorFactory.Create"/> to choose among them.
	/// </para>
	/// The <see cref="IConnectorFactory.IConnectorDescriptor"/> interface and the
	/// <see cref="IConnectorFactory.SupportedConnectors"/> and
	/// <see cref="IConnectorFactory.DefaultConnector"/> methods provide a way for
	/// code using a <see cref="IConnectorFactory"/> to learn what the factory supports
	/// and thus implement some way by which a user can influence the default
	/// behavior if <c>IdentityAgent</c> is not set or
	/// <see cref="IConnectorFactory.Create"/> is called with
	/// <c>identityAgent == null</c>.
	/// </remarks>
	[Sharpen.JavaName("ConnectorDescriptor")]
	public interface IConnectorDescriptor {
		/// <summary>
		/// Retrieves the internal name of a supported <see cref="IConnector"/>. The
		/// internal name is the one a user can specify for instance in the
		/// <c>IdentityAgent</c> setting in <c>~/.ssh/config</c> to select the
		/// connector.
		/// </summary>
		/// <value>the internal name; not empty</value>
		string IdentityAgent { get; }

		/// <summary>
		/// Retrieves a display name for a <see cref="IConnector"/>, suitable for
		/// showing in a UI.
		/// </summary>
		/// <value>the display name; properly localized and not empty</value>
		string DisplayName { get; }
	}

	/// <summary>Tells which kinds of SSH agents this <see cref="IConnectorFactory"/> supports.</summary>
	/// <value>
	/// an immutable collection of <see cref="IConnectorFactory.IConnectorDescriptor"/>s,
	///         including <see cref="IConnectorFactory.DefaultConnector"/> and not including a
	///         descriptor for internal name "none"
	/// </value>
	/// <remarks>
	/// An implementation of this method should document the possible values it
	/// returns.
	/// </remarks>
	Collection<IConnectorFactory.IConnectorDescriptor> SupportedConnectors { get; }

	/// <summary>
	/// Tells what kind of <see cref="IConnector"/> this <see cref="IConnectorFactory"/>
	/// creates if <see cref="IConnectorFactory.Create"/> is called with
	/// <c>identityAgent == null</c>.
	/// </summary>
	/// <value>a <see cref="IConnectorFactory.IConnectorDescriptor"/> for the default connector</value>
	IConnectorFactory.IConnectorDescriptor DefaultConnector { get; }
}
