/*
 * Copyright (C) 2020, 2021 Thomas Wolf <thomas.wolf@paranor.ch> and others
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
using FS = NGit.Util.FS;
using IConnectorFactory = NGit.Transport.Sshd.Agent.IConnectorFactory;
using ISshConfigStore = NGit.Transport.ISshConfigStore;
using SshConstants = NGit.Transport.SshConstants;
using StringUtils = NGit.Util.StringUtils;

/// <summary>A builder API to configure <see cref="SshdSessionFactory">SshdSessionFactories</see>.</summary>
public sealed class SshdSessionFactoryBuilder {
	private readonly SshdSessionFactoryBuilder.State state = new SshdSessionFactoryBuilder.State();

	/// <summary>
	/// Sets the <see cref="IProxyDataFactory"/> to use for <see cref="SshdSessionFactory">SshdSessionFactories</see> created by <see cref="SshdSessionFactoryBuilder.Build"/>.
	/// </summary>
	/// <param name="proxyDataFactory">to use</param>
	/// <returns>this <see cref="SshdSessionFactoryBuilder"/></returns>
	public SshdSessionFactoryBuilder SetProxyDataFactory(IProxyDataFactory proxyDataFactory) {
		this.state.proxyDataFactory = proxyDataFactory;
		return this;
	}

	/// <summary>
	/// Sets the home directory to use for <see cref="SshdSessionFactory">SshdSessionFactories</see> created by <see cref="SshdSessionFactoryBuilder.Build"/>.
	/// </summary>
	/// <param name="homeDirectory">
	/// to use; may be <c>null</c>, in which case the home directory
	///            as defined by <see cref="FS.UserHome">FS.userHome()</see> is assumed
	/// </param>
	/// <returns>this <see cref="SshdSessionFactoryBuilder"/></returns>
	public SshdSessionFactoryBuilder SetHomeDirectory(File homeDirectory) {
		this.state.homeDirectory = homeDirectory;
		return this;
	}

	/// <summary>
	/// Sets the SSH directory to use for <see cref="SshdSessionFactory">SshdSessionFactories</see> created by <see cref="SshdSessionFactoryBuilder.Build"/>.
	/// </summary>
	/// <param name="sshDirectory">
	/// to use; may be <c>null</c>, in which case ".ssh" under the
	///            <see cref="SshdSessionFactoryBuilder.SetHomeDirectory">home directory</see> is assumed
	/// </param>
	/// <returns>this <see cref="SshdSessionFactoryBuilder"/></returns>
	public SshdSessionFactoryBuilder SetSshDirectory(File sshDirectory) {
		this.state.sshDirectory = sshDirectory;
		return this;
	}

	/// <summary>
	/// Sets the default preferred authentication mechanisms to use for
	/// <see cref="SshdSessionFactory">SshdSessionFactories</see> created by
	/// <see cref="SshdSessionFactoryBuilder.Build"/>.
	/// </summary>
	/// <param name="authentications">
	/// comma-separated list of authentication mechanism names; if
	///            <c>null</c> or empty, the default as specified by
	///            <see cref="SshdSessionFactory.DefaultPreferredAuthentications"/>
	///            will be used
	/// </param>
	/// <returns>this <see cref="SshdSessionFactoryBuilder"/></returns>
	public SshdSessionFactoryBuilder SetPreferredAuthentications(string authentications) {
		this.state.preferredAuthentications = authentications;
		return this;
	}

	/// <summary>
	/// Sets a function that returns the SSH config file, given the SSH
	/// directory. The function may return <c>null</c>, in which case no SSH
	/// config file will be used. If a non-null file is returned, it will be used
	/// when it exists. If no supplier has been set, or the supplier has been set
	/// explicitly to <c>null</c>, by default a file named
	/// <see cref="SshConstants.Config">SshConstants.CONFIG</see> in the <see cref="SshdSessionFactoryBuilder.SetSshDirectory">SSH directory</see>
	/// is used.
	/// </summary>
	/// <param name="supplier">
	/// returning a <c>File</c> for the SSH config file to use, or
	///            returning <c>null</c> if no config file is to be used
	/// </param>
	/// <returns>this <see cref="SshdSessionFactoryBuilder"/></returns>
	public SshdSessionFactoryBuilder SetConfigFile(Function<File, File> supplier) {
		this.state.configFileFinder = supplier;
		return this;
	}

	/// <summary>A factory interface for creating a <see cref="ISshConfigStore"/>.</summary>
	[Sharpen.JavaName("ConfigStoreFactory")]
	public interface IConfigStoreFactory {
		/// <summary>
		/// Creates a <see cref="ISshConfigStore"/>. May return <c>null</c> if none is
		/// to be used.
		/// </summary>
		/// <param name="homeDir">to use for ~-replacements</param>
		/// <param name="configFile">to use, may be <c>null</c> if none</param>
		/// <param name="localUserName">name of the current user in the local OS</param>
		/// <returns>
		/// the <see cref="ISshConfigStore"/>, or <c>null</c> if none is to be
		///         used
		/// </returns>
		ISshConfigStore Create(File homeDir, File configFile, string localUserName);
	}

	public sealed class ConfigStoreFactoryLambda(System.Func<File, File, string, ISshConfigStore> body) : IConfigStoreFactory {
		public ISshConfigStore Create(File a0, File a1, string a2) {
			return body(a0, a1, a2);
		}
	}

	/// <summary>
	/// Sets a factory for the <see cref="ISshConfigStore"/> to use. If not set or
	/// explicitly set to <c>null</c>, the default as specified by
	/// <see cref="SshdSessionFactory.CreateSshConfigStore"/> is
	/// used.
	/// </summary>
	/// <param name="factory">to set</param>
	/// <returns>this <see cref="SshdSessionFactoryBuilder"/></returns>
	public SshdSessionFactoryBuilder SetConfigStoreFactory(SshdSessionFactoryBuilder.IConfigStoreFactory factory) {
		this.state.configFactory = factory;
		return this;
	}

	/// <summary>
	/// Sets a function that returns the default known hosts files, given the SSH
	/// directory. If not set or explicitly set to <c>null</c>, the defaults as
	/// specified by <see cref="SshdSessionFactory.GetDefaultKnownHostsFiles"/>
	/// are used.
	/// </summary>
	/// <param name="supplier">to get the default known hosts files</param>
	/// <returns>this <see cref="SshdSessionFactoryBuilder"/></returns>
	public SshdSessionFactoryBuilder SetDefaultKnownHostsFiles(Function<File, List<Path>> supplier) {
		this.state.knownHostsFileFinder = supplier;
		return this;
	}

	/// <summary>
	/// Sets a function that returns the default private key files, given the SSH
	/// directory. If not set or explicitly set to <c>null</c>, the defaults as
	/// specified by <see cref="SshdSessionFactory.GetDefaultIdentities"/> are
	/// used.
	/// </summary>
	/// <param name="supplier">to get the default private key files</param>
	/// <returns>this <see cref="SshdSessionFactoryBuilder"/></returns>
	public SshdSessionFactoryBuilder SetDefaultIdentities(Function<File, List<Path>> supplier) {
		this.state.defaultKeyFileFinder = supplier;
		return this;
	}

	/// <summary>
	/// Sets a function that returns the default private keys, given the SSH
	/// directory. If not set or explicitly set to <c>null</c>, the defaults as
	/// specified by <see cref="SshdSessionFactory.GetDefaultKeys"/> are used.
	/// </summary>
	/// <param name="provider">to get the default private key files</param>
	/// <returns>this <see cref="SshdSessionFactoryBuilder"/></returns>
	public SshdSessionFactoryBuilder SetDefaultKeysProvider(Function<File, Iterable<KeyPair>> provider) {
		this.state.defaultKeysProvider = provider;
		return this;
	}

	/// <summary>
	/// Sets a factory function to create a <see cref="IKeyPasswordProvider"/>. If not
	/// set or explicitly set to <c>null</c>, or if the factory returns
	/// <c>null</c>, the default as specified by
	/// <see cref="SshdSessionFactory.CreateKeyPasswordProvider"/>
	/// is used.
	/// </summary>
	/// <param name="factory">to create a <see cref="IKeyPasswordProvider"/></param>
	/// <returns>this <see cref="SshdSessionFactoryBuilder"/></returns>
	public SshdSessionFactoryBuilder SetKeyPasswordProvider(Function<CredentialsProvider, IKeyPasswordProvider> factory) {
		this.state.passphraseProviderFactory = factory;
		return this;
	}

	/// <summary>
	/// Sets a function that creates a new <see cref="IServerKeyDatabase"/>, given the
	/// SSH and home directory. If not set or explicitly set to <c>null</c>, or
	/// if the <c>factory</c> returns <c>null</c>, the default as specified by
	/// <see cref="SshdSessionFactory.CreateServerKeyDatabase"/> is used.
	/// </summary>
	/// <param name="factory">to create a <see cref="IServerKeyDatabase"/></param>
	/// <returns>this <see cref="SshdSessionFactoryBuilder"/></returns>
	public SshdSessionFactoryBuilder SetServerKeyDatabase(BiFunction<File, File, IServerKeyDatabase> factory) {
		this.state.serverKeyDatabaseCreator = factory;
		return this;
	}

	/// <summary>
	/// Sets an explicit <see cref="IConnectorFactory"/>. If <c>null</c>, there will be
	/// no support for SSH agents.
	/// </summary>
	/// <param name="factory"><see cref="IConnectorFactory"/> to use</param>
	/// <returns>this <see cref="SshdSessionFactoryBuilder"/></returns>
	/// <remarks>
	/// If not set, the created <see cref="SshdSessionFactory"/> will use the
	/// <c>java.util.ServiceLoader</c> to find an <see cref="IConnectorFactory"/>.
	/// </remarks>
	public SshdSessionFactoryBuilder SetConnectorFactory(IConnectorFactory factory) {
		this.state.connectorFactory = factory;
		this.state.connectorFactorySet = true;
		return this;
	}

	/// <summary>
	/// Removes a previously set <see cref="IConnectorFactory"/>. The created
	/// <see cref="SshdSessionFactory"/> will use the <c>java.util.ServiceLoader</c>
	/// to find an <see cref="IConnectorFactory"/>. This is also the default if
	/// <see cref="SshdSessionFactoryBuilder.SetConnectorFactory"/> isn't called at all.
	/// </summary>
	/// <returns>this <see cref="SshdSessionFactoryBuilder"/></returns>
	public SshdSessionFactoryBuilder WithDefaultConnectorFactory() {
		this.state.connectorFactory = null;
		this.state.connectorFactorySet = false;
		return this;
	}

	/// <summary>
	/// Adds a <see cref="ISshdSessionListener"/> to receive lifecycle, negotiation,
	/// disconnect, and failure events for SSH sessions created by built
	/// factories.
	/// </summary>
	/// <param name="listener">listener to add</param>
	/// <returns>this <see cref="SshdSessionFactoryBuilder"/></returns>
	public SshdSessionFactoryBuilder AddSessionListener(ISshdSessionListener listener) {
		this.state.sessionListeners.Add(listener);
		return this;
	}

	/// <summary>
	/// Builds a <see cref="SshdSessionFactory"/> as configured, using the given
	/// <see cref="IKeyCache"/> for caching keys.
	/// </summary>
	/// <param name="cache">
	/// to use for caching ssh keys; may be <c>null</c> if no caching
	///            is desired.
	/// </param>
	/// <returns>the <see cref="SshdSessionFactory"/></returns>
	/// <remarks>
	/// Different <see cref="SshdSessionFactory">SshdSessionFactories</see> should
	/// not share the same <see cref="IKeyCache"/> since the cache is
	/// invalidated when the factory itself or when the last <see cref="SshdSession"/>
	/// created from the factory is closed.
	/// </remarks>
	public SshdSessionFactory Build(IKeyCache cache) {
		// Use a copy to avoid that subsequent calls to setters affect an
		// already created SshdSessionFactory.
		return state.Copy().Build(cache);
	}

	internal class State {
		internal IProxyDataFactory proxyDataFactory;

		internal File homeDirectory;

		internal File sshDirectory;

		internal string preferredAuthentications;

		internal Function<File, File> configFileFinder;

		internal SshdSessionFactoryBuilder.IConfigStoreFactory configFactory;

		internal Function<CredentialsProvider, IKeyPasswordProvider> passphraseProviderFactory;

		internal Function<File, List<Path>> knownHostsFileFinder;

		internal Function<File, List<Path>> defaultKeyFileFinder;

		internal Function<File, Iterable<KeyPair>> defaultKeysProvider;

		internal BiFunction<File, File, IServerKeyDatabase> serverKeyDatabaseCreator;

		internal IConnectorFactory connectorFactory;

		internal bool connectorFactorySet;

		internal readonly List<ISshdSessionListener> sessionListeners = new ArrayList<ISshdSessionListener>();

		internal virtual SshdSessionFactoryBuilder.State Copy() {
			SshdSessionFactoryBuilder.State c = new SshdSessionFactoryBuilder.State();
			c.proxyDataFactory = proxyDataFactory;
			c.homeDirectory = homeDirectory;
			c.sshDirectory = sshDirectory;
			c.preferredAuthentications = preferredAuthentications;
			c.configFileFinder = configFileFinder;
			c.configFactory = configFactory;
			c.passphraseProviderFactory = passphraseProviderFactory;
			c.knownHostsFileFinder = knownHostsFileFinder;
			c.defaultKeyFileFinder = defaultKeyFileFinder;
			c.defaultKeysProvider = defaultKeysProvider;
			c.serverKeyDatabaseCreator = serverKeyDatabaseCreator;
			c.connectorFactory = connectorFactory;
			c.connectorFactorySet = connectorFactorySet;
			c.sessionListeners.AddAll(sessionListeners);
			return c;
		}

		internal virtual SshdSessionFactory Build(IKeyCache cache) {
			SshdSessionFactory factory = new SshdSessionFactoryBuilder.State.SessionFactory(this, cache, proxyDataFactory);
			factory.HomeDirectory = homeDirectory;
			factory.SshDirectory = sshDirectory;
			return factory;
		}

		internal class SessionFactory : SshdSessionFactory {
			public SessionFactory(SshdSessionFactoryBuilder.State outer_, IKeyCache cache, IProxyDataFactory proxyDataFactory) : base(cache, proxyDataFactory) {
				this.outer_ = outer_;
			}

			protected internal override File GetSshConfig(File sshDir) {
				if (outer_.configFileFinder != null) {
					return outer_.configFileFinder.Apply(sshDir);
				}
				return base.GetSshConfig(sshDir);
			}

			protected internal override List<Path> GetDefaultKnownHostsFiles(File sshDir) {
				if (outer_.knownHostsFileFinder != null) {
					List<Path> result = outer_.knownHostsFileFinder.Apply(sshDir);
					return result == null ? Collections.EmptyList<Path>() : result;
				}
				return base.GetDefaultKnownHostsFiles(sshDir);
			}

			protected internal override List<Path> GetDefaultIdentities(File sshDir) {
				if (outer_.defaultKeyFileFinder != null) {
					List<Path> result = outer_.defaultKeyFileFinder.Apply(sshDir);
					return result == null ? Collections.EmptyList<Path>() : result;
				}
				return base.GetDefaultIdentities(sshDir);
			}

			protected internal override string DefaultPreferredAuthentications {
				get {
					if (!StringUtils.IsEmptyOrNull(outer_.preferredAuthentications)) {
						return outer_.preferredAuthentications;
					}
					return base.DefaultPreferredAuthentications;
				}
			}

			protected internal override Iterable<KeyPair> GetDefaultKeys(File sshDir) {
				if (outer_.defaultKeysProvider != null) {
					Iterable<KeyPair> result = outer_.defaultKeysProvider.Apply(sshDir);
					return result == null ? Collections.EmptyList<KeyPair>() : result;
				}
				return base.GetDefaultKeys(sshDir);
			}

			protected internal override IKeyPasswordProvider CreateKeyPasswordProvider(CredentialsProvider provider) {
				if (outer_.passphraseProviderFactory != null) {
					IKeyPasswordProvider result = outer_.passphraseProviderFactory.Apply(provider);
					if (result != null) {
						return result;
					}
				}
				return base.CreateKeyPasswordProvider(provider);
			}

			protected internal override IServerKeyDatabase CreateServerKeyDatabase(File homeDir, File sshDir) {
				if (outer_.serverKeyDatabaseCreator != null) {
					IServerKeyDatabase result = outer_.serverKeyDatabaseCreator.Apply(homeDir, sshDir);
					if (result != null) {
						return result;
					}
				}
				return base.CreateServerKeyDatabase(homeDir, sshDir);
			}

			protected internal override ISshConfigStore CreateSshConfigStore(File homeDir, File configFile, string localUserName) {
				if (outer_.configFactory != null) {
					return outer_.configFactory.Create(homeDir, configFile, localUserName);
				}
				return base.CreateSshConfigStore(homeDir, configFile, localUserName);
			}

			protected internal override IConnectorFactory ConnectorFactory {
				get {
					if (outer_.connectorFactorySet) {
						return outer_.connectorFactory;
					}
					// Use default via ServiceLoader
					return base.ConnectorFactory;
				}
			}

			protected internal override List<ISshdSessionListener> SessionListeners => Collections.UnmodifiableList<ISshdSessionListener>(outer_.sessionListeners);

			internal readonly SshdSessionFactoryBuilder.State outer_;
		}
	}
}
