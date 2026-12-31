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
using ConnectorFactory = NGit.Transport.Sshd.Agent.ConnectorFactory;
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using SshConfigStore = NGit.Transport.SshConfigStore;
using StringUtils = NGit.Util.StringUtils;

/*
 * A builder API to configure {@link SshdSessionFactory SshdSessionFactories}.
 *
 * @since 5.8
 */
public sealed class SshdSessionFactoryBuilder {
	private readonly SshdSessionFactoryBuilder.State state = new SshdSessionFactoryBuilder.State();

	/*
	 * Sets the {@link ProxyDataFactory} to use for {@link SshdSessionFactory
	 * SshdSessionFactories} created by {@link #build(KeyCache)}.
	 *
	 * @param proxyDataFactory
	 *            to use
	 * @return this {@link SshdSessionFactoryBuilder}
	 */
	public SshdSessionFactoryBuilder SetProxyDataFactory(ProxyDataFactory proxyDataFactory) {
		this.state.proxyDataFactory = proxyDataFactory;
		return this;
	}

	/*
	 * Sets the home directory to use for {@link SshdSessionFactory
	 * SshdSessionFactories} created by {@link #build(KeyCache)}.
	 *
	 * @param homeDirectory
	 *            to use; may be {@code null}, in which case the home directory
	 *            as defined by {@link org.eclipse.jgit.util.FS#userHome()
	 *            FS.userHome()} is assumed
	 * @return this {@link SshdSessionFactoryBuilder}
	 */
	public SshdSessionFactoryBuilder SetHomeDirectory(File homeDirectory) {
		this.state.homeDirectory = homeDirectory;
		return this;
	}

	/*
	 * Sets the SSH directory to use for {@link SshdSessionFactory
	 * SshdSessionFactories} created by {@link #build(KeyCache)}.
	 *
	 * @param sshDirectory
	 *            to use; may be {@code null}, in which case ".ssh" under the
	 *            {@link #setHomeDirectory(File) home directory} is assumed
	 * @return this {@link SshdSessionFactoryBuilder}
	 */
	public SshdSessionFactoryBuilder SetSshDirectory(File sshDirectory) {
		this.state.sshDirectory = sshDirectory;
		return this;
	}

	/*
	 * Sets the default preferred authentication mechanisms to use for
	 * {@link SshdSessionFactory SshdSessionFactories} created by
	 * {@link #build(KeyCache)}.
	 *
	 * @param authentications
	 *            comma-separated list of authentication mechanism names; if
	 *            {@code null} or empty, the default as specified by
	 *            {@link SshdSessionFactory#getDefaultPreferredAuthentications()}
	 *            will be used
	 * @return this {@link SshdSessionFactoryBuilder}
	 */
	public SshdSessionFactoryBuilder SetPreferredAuthentications(string authentications) {
		this.state.preferredAuthentications = authentications;
		return this;
	}

	/*
	 * Sets a function that returns the SSH config file, given the SSH
	 * directory. The function may return {@code null}, in which case no SSH
	 * config file will be used. If a non-null file is returned, it will be used
	 * when it exists. If no supplier has been set, or the supplier has been set
	 * explicitly to {@code null}, by default a file named
	 * {@link org.eclipse.jgit.transport.SshConstants#CONFIG
	 * SshConstants.CONFIG} in the {@link #setSshDirectory(File) SSH directory}
	 * is used.
	 *
	 * @param supplier
	 *            returning a {@link File} for the SSH config file to use, or
	 *            returning {@code null} if no config file is to be used
	 * @return this {@link SshdSessionFactoryBuilder}
	 */
	public SshdSessionFactoryBuilder SetConfigFile(Function<File, File> supplier) {
		this.state.configFileFinder = supplier;
		return this;
	}

	/*
	 * A factory interface for creating a {@link SshConfigStore}.
	 */
	public interface ConfigStoreFactory {
		/*
		 * Creates a {@link SshConfigStore}. May return {@code null} if none is
		 * to be used.
		 *
		 * @param homeDir
		 *            to use for ~-replacements
		 * @param configFile
		 *            to use, may be {@code null} if none
		 * @param localUserName
		 *            name of the current user in the local OS
		 * @return the {@link SshConfigStore}, or {@code null} if none is to be
		 *         used
		 */
		SshConfigStore Create(File homeDir, File configFile, string localUserName);
	}

	public sealed class ConfigStoreFactoryLambda(System.Func<File, File, string, SshConfigStore> body) : ConfigStoreFactory {
		public SshConfigStore Create(File a0, File a1, string a2) {
			return body(a0, a1, a2);
		}
	}

	/*
	 * Sets a factory for the {@link SshConfigStore} to use. If not set or
	 * explicitly set to {@code null}, the default as specified by
	 * {@link SshdSessionFactory#createSshConfigStore(File, File, String)} is
	 * used.
	 *
	 * @param factory
	 *            to set
	 * @return this {@link SshdSessionFactoryBuilder}
	 */
	public SshdSessionFactoryBuilder SetConfigStoreFactory(SshdSessionFactoryBuilder.ConfigStoreFactory factory) {
		this.state.configFactory = factory;
		return this;
	}

	/*
	 * Sets a function that returns the default known hosts files, given the SSH
	 * directory. If not set or explicitly set to {@code null}, the defaults as
	 * specified by {@link SshdSessionFactory#getDefaultKnownHostsFiles(File)}
	 * are used.
	 *
	 * @param supplier
	 *            to get the default known hosts files
	 * @return this {@link SshdSessionFactoryBuilder}
	 */
	public SshdSessionFactoryBuilder SetDefaultKnownHostsFiles(Function<File, List<Path>> supplier) {
		this.state.knownHostsFileFinder = supplier;
		return this;
	}

	/*
	 * Sets a function that returns the default private key files, given the SSH
	 * directory. If not set or explicitly set to {@code null}, the defaults as
	 * specified by {@link SshdSessionFactory#getDefaultIdentities(File)} are
	 * used.
	 *
	 * @param supplier
	 *            to get the default private key files
	 * @return this {@link SshdSessionFactoryBuilder}
	 */
	public SshdSessionFactoryBuilder SetDefaultIdentities(Function<File, List<Path>> supplier) {
		this.state.defaultKeyFileFinder = supplier;
		return this;
	}

	/*
	 * Sets a function that returns the default private keys, given the SSH
	 * directory. If not set or explicitly set to {@code null}, the defaults as
	 * specified by {@link SshdSessionFactory#getDefaultKeys(File)} are used.
	 *
	 * @param provider
	 *            to get the default private key files
	 * @return this {@link SshdSessionFactoryBuilder}
	 */
	public SshdSessionFactoryBuilder SetDefaultKeysProvider(Function<File, Iterable<KeyPair>> provider) {
		this.state.defaultKeysProvider = provider;
		return this;
	}

	/*
	 * Sets a factory function to create a {@link KeyPasswordProvider}. If not
	 * set or explicitly set to {@code null}, or if the factory returns
	 * {@code null}, the default as specified by
	 * {@link SshdSessionFactory#createKeyPasswordProvider(CredentialsProvider)}
	 * is used.
	 *
	 * @param factory
	 *            to create a {@link KeyPasswordProvider}
	 * @return this {@link SshdSessionFactoryBuilder}
	 */
	public SshdSessionFactoryBuilder SetKeyPasswordProvider(Function<CredentialsProvider, KeyPasswordProvider> factory) {
		this.state.passphraseProviderFactory = factory;
		return this;
	}

	/*
	 * Sets a function that creates a new {@link ServerKeyDatabase}, given the
	 * SSH and home directory. If not set or explicitly set to {@code null}, or
	 * if the {@code factory} returns {@code null}, the default as specified by
	 * {@link SshdSessionFactory#createServerKeyDatabase(File, File)} is used.
	 *
	 * @param factory
	 *            to create a {@link ServerKeyDatabase}
	 * @return this {@link SshdSessionFactoryBuilder}
	 */
	public SshdSessionFactoryBuilder SetServerKeyDatabase(BiFunction<File, File, ServerKeyDatabase> factory) {
		this.state.serverKeyDatabaseCreator = factory;
		return this;
	}

	/*
	 * Sets an explicit {@link ConnectorFactory}. If {@code null}, there will be
	 * no support for SSH agents.
	 * <p>
	 * If not set, the created {@link SshdSessionFactory} will use the
	 * {@link java.util.ServiceLoader} to find an {@link ConnectorFactory}.
	 * </p>
	 *
	 * @param factory
	 *            {@link ConnectorFactory} to use
	 * @return this {@link SshdSessionFactoryBuilder}
	 * @since 6.0
	 */
	public SshdSessionFactoryBuilder SetConnectorFactory(ConnectorFactory factory) {
		this.state.connectorFactory = factory;
		this.state.connectorFactorySet = true;
		return this;
	}

	/*
	 * Removes a previously set {@link ConnectorFactory}. The created
	 * {@link SshdSessionFactory} will use the {@link java.util.ServiceLoader}
	 * to find an {@link ConnectorFactory}. This is also the default if
	 * {@link #setConnectorFactory(ConnectorFactory)} isn't called at all.
	 *
	 * @return this {@link SshdSessionFactoryBuilder}
	 * @since 6.0
	 */
	public SshdSessionFactoryBuilder WithDefaultConnectorFactory() {
		this.state.connectorFactory = null;
		this.state.connectorFactorySet = false;
		return this;
	}

	/*
	 * Adds a {@link SshdSessionListener} to receive lifecycle, negotiation,
	 * disconnect, and failure events for SSH sessions created by built
	 * factories.
	 *
	 * @param listener
	 *            listener to add
	 * @return this {@link SshdSessionFactoryBuilder}
	 * @since 8.1
	 */
	public SshdSessionFactoryBuilder AddSessionListener(SshdSessionListener listener) {
		this.state.sessionListeners.Add(listener);
		return this;
	}

	/*
	 * Builds a {@link SshdSessionFactory} as configured, using the given
	 * {@link KeyCache} for caching keys.
	 * <p>
	 * Different {@link SshdSessionFactory SshdSessionFactories} should
	 * <em>not</em> share the same {@link KeyCache} since the cache is
	 * invalidated when the factory itself or when the last {@link SshdSession}
	 * created from the factory is closed.
	 * </p>
	 *
	 * @param cache
	 *            to use for caching ssh keys; may be {@code null} if no caching
	 *            is desired.
	 * @return the {@link SshdSessionFactory}
	 */
	public SshdSessionFactory Build(KeyCache cache) {
		// Use a copy to avoid that subsequent calls to setters affect an
		// already created SshdSessionFactory.
		return state.Copy().Build(cache);
	}

	internal class State {
		internal ProxyDataFactory proxyDataFactory;

		internal File homeDirectory;

		internal File sshDirectory;

		internal string preferredAuthentications;

		internal Function<File, File> configFileFinder;

		internal SshdSessionFactoryBuilder.ConfigStoreFactory configFactory;

		internal Function<CredentialsProvider, KeyPasswordProvider> passphraseProviderFactory;

		internal Function<File, List<Path>> knownHostsFileFinder;

		internal Function<File, List<Path>> defaultKeyFileFinder;

		internal Function<File, Iterable<KeyPair>> defaultKeysProvider;

		internal BiFunction<File, File, ServerKeyDatabase> serverKeyDatabaseCreator;

		internal ConnectorFactory connectorFactory;

		internal bool connectorFactorySet;

		internal readonly List<SshdSessionListener> sessionListeners = new ArrayList<SshdSessionListener>();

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

		internal virtual SshdSessionFactory Build(KeyCache cache) {
			SshdSessionFactory factory = new SshdSessionFactoryBuilder.State.SessionFactory(this, cache, proxyDataFactory);
			factory.HomeDirectory = homeDirectory;
			factory.SshDirectory = sshDirectory;
			return factory;
		}

		internal class SessionFactory : SshdSessionFactory {
			public SessionFactory(SshdSessionFactoryBuilder.State outer_, global::NGit.Transport.Sshd.KeyCache cache, ProxyDataFactory proxyDataFactory) : base(cache, proxyDataFactory) {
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

			protected internal override KeyPasswordProvider CreateKeyPasswordProvider(CredentialsProvider provider) {
				if (outer_.passphraseProviderFactory != null) {
					KeyPasswordProvider result = outer_.passphraseProviderFactory.Apply(provider);
					if (result != null) {
						return result;
					}
				}
				return base.CreateKeyPasswordProvider(provider);
			}

			protected internal override ServerKeyDatabase CreateServerKeyDatabase(File homeDir, File sshDir) {
				if (outer_.serverKeyDatabaseCreator != null) {
					ServerKeyDatabase result = outer_.serverKeyDatabaseCreator.Apply(homeDir, sshDir);
					if (result != null) {
						return result;
					}
				}
				return base.CreateServerKeyDatabase(homeDir, sshDir);
			}

			protected internal override SshConfigStore CreateSshConfigStore(File homeDir, File configFile, string localUserName) {
				if (outer_.configFactory != null) {
					return outer_.configFactory.Create(homeDir, configFile, localUserName);
				}
				return base.CreateSshConfigStore(homeDir, configFile, localUserName);
			}

			protected internal override global::NGit.Transport.Sshd.Agent.ConnectorFactory ConnectorFactory {
				get {
					if (outer_.connectorFactorySet) {
						return outer_.connectorFactory;
					}
					// Use default via ServiceLoader
					return base.ConnectorFactory;
				}
			}

			protected internal override List<SshdSessionListener> SessionListeners => Collections.UnmodifiableList<SshdSessionListener>(outer_.sessionListeners);

			internal readonly SshdSessionFactoryBuilder.State outer_;
		}
	}
}
