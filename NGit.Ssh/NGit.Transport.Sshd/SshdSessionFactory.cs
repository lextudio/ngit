/*
 * Copyright (C) 2018, 2024 Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Sshd;

using Sharpen;
using AbstractUserAuthFactory = SshdSharp.Client.Auth.AbstractUserAuthFactory;
using BCryptKdfOptions = SshdSharp.Common.Config.Keys.Loader.Openssh.Kdf.BCryptKdfOptions;
using BuiltinCompressions = SshdSharp.Common.Compression.BuiltinCompressions;
using BuiltinSignatures = SshdSharp.Common.Signature.BuiltinSignatures;
using CachingKeyPairProvider = NGit.Internal.Transport.Sshd.CachingKeyPairProvider;
using ClientBuilder = SshdSharp.Client.ClientBuilder;
using Compression = SshdSharp.Common.Compression.Compression;
using ConnectorFactory = NGit.Transport.Sshd.Agent.ConnectorFactory;
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using FS = NGit.Util.FS;
using FilePasswordProvider = SshdSharp.Common.Config.Keys.FilePasswordProvider;
using HostConfigEntryResolver = SshdSharp.Client.Config.Hosts.HostConfigEntryResolver;
using JGitPublicKeyAuthFactory = NGit.Internal.Transport.Sshd.JGitPublicKeyAuthFactory;
using JGitServerKeyVerifier = NGit.Internal.Transport.Sshd.JGitServerKeyVerifier;
using JGitSshAgentFactory = NGit.Internal.Transport.Sshd.Agent.JGitSshAgentFactory;
using JGitSshClient = NGit.Internal.Transport.Sshd.JGitSshClient;
using JGitSshConfig = NGit.Internal.Transport.Sshd.JGitSshConfig;
using JGitUserInteraction = NGit.Internal.Transport.Sshd.JGitUserInteraction;
using KeyIdentityProvider = SshdSharp.Common.Keyprovider.KeyIdentityProvider;
using KeyIdentityProviderLambda = SshdSharp.Common.Keyprovider.KeyIdentityProviderLambda;
using OpenSshConfigFile = NGit.Internal.Transport.Ssh.OpenSshConfigFile;
using OpenSshServerKeyDatabase = NGit.Internal.Transport.Sshd.OpenSshServerKeyDatabase;
using PasswordProviderWrapper = NGit.Internal.Transport.Sshd.PasswordProviderWrapper;
using Signature = SshdSharp.Common.Signature.Signature;
using SshClient = SshdSharp.Client.SshClient;
using SshConfigStore = NGit.Transport.SshConfigStore;
using SshConstants = NGit.Transport.SshConstants;
using SshSessionFactory = NGit.Transport.SshSessionFactory;
using SshdSessionListenerAdapter = NGit.Internal.Transport.Sshd.SshdSessionListenerAdapter;
using SshdText = NGit.Internal.Transport.Sshd.SshdText;
using TransportException = NGit.Errors.TransportException;
using URIish = NGit.Transport.URIish;
using UserAuthFactory = SshdSharp.Client.Auth.UserAuthFactory;
using UserAuthKeyboardInteractiveFactory = SshdSharp.Client.Auth.Keyboard.UserAuthKeyboardInteractiveFactory;
using UserAuthPasswordFactory = SshdSharp.Client.Auth.Password.UserAuthPasswordFactory;

/*
 * A {@link SshSessionFactory} that uses Apache MINA sshd. Classes from Apache
 * MINA sshd are kept private to avoid API evolution problems when Apache MINA
 * sshd interfaces change.
 *
 * @since 5.2
 */
public class SshdSessionFactory : SshSessionFactory, Closeable {
	private const string MINA_SSHD = "mina-sshd";

	//$NON-NLS-1$
	private readonly AtomicBoolean closing = new AtomicBoolean();

	private readonly Set<SshdSession> sessions = new HashSet<SshdSession>();

	private readonly Map<SshdSessionFactory.Tuple, HostConfigEntryResolver> defaultHostConfigEntryResolver = new ConcurrentHashMap<SshdSessionFactory.Tuple, HostConfigEntryResolver>();

	private readonly Map<SshdSessionFactory.Tuple, ServerKeyDatabase> defaultServerKeyDatabase = new ConcurrentHashMap<SshdSessionFactory.Tuple, ServerKeyDatabase>();

	private readonly Map<SshdSessionFactory.Tuple, Iterable<KeyPair>> defaultKeys = new ConcurrentHashMap<SshdSessionFactory.Tuple, Iterable<KeyPair>>();

	private readonly KeyCache keyCache;

	private readonly ProxyDataFactory proxies;

	private File sshDirectory;

	private File homeDirectory;

	/*
	 * Creates a new {@link SshdSessionFactory} without key cache and a
	 * {@link DefaultProxyDataFactory}.
	 */
	public SshdSessionFactory() : this(null, new DefaultProxyDataFactory()) {
	}

	/*
	 * Creates a new {@link SshdSessionFactory} using the given {@link KeyCache}
	 * and {@link ProxyDataFactory}. The {@code keyCache} is used for all
	 * sessions created through this session factory; cached keys are destroyed
	 * when the session factory is {@link #close() closed}.
	 * <p>
	 * Caching ssh keys in memory for an extended period of time is generally
	 * considered bad practice, but there may be circumstances where using a
	 * {@link KeyCache} is still the right choice, for instance to avoid that a
	 * user gets prompted several times for the same password for the same key.
	 * In general, however, it is preferable <em>not</em> to use a key cache but
	 * to use a {@link #createKeyPasswordProvider(CredentialsProvider)
	 * KeyPasswordProvider} that has access to some secure storage and can save
	 * and retrieve passwords from there without user interaction. Another
	 * approach is to use an SSH agent.
	 * </p>
	 * <p>
	 * Note that the underlying ssh library (Apache MINA sshd) may or may not
	 * keep ssh keys in memory for unspecified periods of time irrespective of
	 * the use of a {@link KeyCache}.
	 * </p>
	 * <p>
	 * By default, the factory uses the {@link java.util.ServiceLoader} to find
	 * a {@link ConnectorFactory} for creating a {@link Connector} to connect to
	 * a running SSH agent. If it finds one, the SSH agent is used in publickey
	 * authentication. If there is none, no SSH agent will ever be contacted.
	 * Note that one can define {@code IdentitiesOnly yes} for a host entry in
	 * the {@code ~/.ssh/config} file to bypass the SSH agent in any case.
	 * </p>
	 *
	 * @param keyCache
	 *            {@link KeyCache} to use for caching ssh keys, or {@code null}
	 *            to not use a key cache
	 * @param proxies
	 *            {@link ProxyDataFactory} to use, or {@code null} to not use a
	 *            proxy database (in which case connections through proxies will
	 *            not be possible)
	 */
	public SshdSessionFactory(KeyCache keyCache, ProxyDataFactory proxies) {
		this.keyCache = keyCache;
		this.proxies = proxies;
		// sshd limits the number of BCrypt KDF rounds to 255 by default.
		// Decrypting such a key takes about two seconds on my machine.
		// I consider this limit too low. The time increases linearly with the
		// number of rounds.
		BCryptKdfOptions.SetMaxAllowedRounds(16384);
	}

	public override string GetType() {
		return MINA_SSHD;
	}

	/* A simple general map key. */
	internal sealed class Tuple {
		internal object[] objects;

		public Tuple(object[] objects) {
			this.objects = objects;
		}

		public override bool Equals(object obj) {
			if ((object)obj == (object)this) {
				return true;
			}
			if (obj != null && obj.GetType() == typeof(SshdSessionFactory.Tuple)) {
				SshdSessionFactory.Tuple other = (SshdSessionFactory.Tuple)obj;
				return Arrays.Equals(objects, other.objects);
			}
			return false;
		}

		public override int GetHashCode() {
			return Arrays.HashCode(objects);
		}
	}

	// We can't really use a single client. Clients need to be stopped
	// properly, and we don't really know when to do that. Instead we use
	// a dedicated SshClient instance per session. We need a bit of caching to
	// avoid re-loading the ssh config and keys repeatedly.
	public override SshdSession GetSession(URIish uri, CredentialsProvider credentialsProvider, FS fs, int tms) {
		SshdSession session = null;
		try {
			session = new SshdSession(uri, new SupplierLambda<SshClient>(() => {
				File home = GetHomeDirectory();
				if (home == null) {
					// Always use the detected filesystem for the user home!
					// It makes no sense to have different "user home"
					// directories depending on what file system a repository
					// is.
					home = FS.DETECTED.UserHome();
				}
				File sshDir = GetSshDirectory();
				if (sshDir == null) {
					sshDir = new File(home, SshConstants.SSH_DIR);
				}
				HostConfigEntryResolver configFile = GetHostConfigEntryResolver(home, sshDir);
				KeyIdentityProvider defaultKeysProvider = ToKeyIdentityProvider(GetDefaultKeys(sshDir));
				Supplier<KeyPasswordProvider> keyPasswordProvider = NewKeyPasswordProvider(credentialsProvider);
				SshClient client = ClientBuilder.Builder().Factory(new global::SshdSharp.Common.FactoryLambda<SshClient>(() => new JGitSshClient())).FilePasswordProvider(CreateFilePasswordProvider(keyPasswordProvider)).HostConfigEntryResolver(configFile).ServerKeyVerifier(new JGitServerKeyVerifier(GetServerKeyDatabase(home, sshDir))).SignatureFactories(GetSignatureFactories()).CompressionFactories(new ArrayList<global::SshdSharp.Common.NamedFactory<Compression>>(Collections.ListOf<global::SshdSharp.Common.NamedFactory<Compression>>(BuiltinCompressions.VALUES))).Build();
				client.SetUserInteraction(new JGitUserInteraction(credentialsProvider));
				client.SetUserAuthFactories(GetUserAuthFactories());
				client.SetKeyIdentityProvider(defaultKeysProvider);
				ConnectorFactory connectors = GetConnectorFactory();
				if (connectors != null) {
					client.SetAgentFactory(new JGitSshAgentFactory(connectors, home));
				}
				// JGit-specific things:
				JGitSshClient jgitClient = (JGitSshClient)client;
				jgitClient.SetKeyCache(GetKeyCache());
				jgitClient.SetCredentialsProvider(credentialsProvider);
				jgitClient.SetProxyDatabase(proxies);
				jgitClient.SetKeyPasswordProviderFactory(keyPasswordProvider);
				string defaultAuths = GetDefaultPreferredAuthentications();
				if (defaultAuths != null) {
					jgitClient.SetAttribute<string>(JGitSshClient.PREFERRED_AUTHENTICATIONS, defaultAuths);
				}
				if (home != null) {
					try {
						jgitClient.SetAttribute<Path>(JGitSshClient.HOME_DIRECTORY, home.GetAbsoluteFile().ToPath());
					}
					catch (System.Security.SecurityException e) {
						// Ignore
					}
					catch (InvalidPathException e) {
						// Ignore
					}
				}
				AddSessionListeners(client);
				// Other things?
				return client;
			}));
			session.AddCloseListener(new SessionCloseListenerLambda((s) => Unregister(s)));
			Register(session);
			session.Connect(Duration.OfMillis(tms));
			return session;
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			Unregister(session);
			if (e is TransportException) {
				throw (TransportException)e;
			}
			throw new TransportException(uri, e.Message, e);
		}
	}

	public virtual void Close() {
		closing.Set(true);
		bool cleanKeys = false;
		lock (this) {
			cleanKeys = sessions.IsEmpty();
		}
		if (cleanKeys) {
			KeyCache cache = GetKeyCache();
			if (cache != null) {
				cache.Close();
			}
		}
	}

	private void AddSessionListeners(SshClient client) {
		foreach (SshdSessionListener listener in GetSessionListeners()) {
			if (listener != null) {
				client.AddSessionListener(new SshdSessionListenerAdapter(listener));
			}
		}
	}

	private void Register(SshdSession newSession) {
		if (newSession == null) {
			return;
		}
		if (closing.Get()) {
			throw new System.IO.IOException(SshdText.Get().sshClosingDown);
		}
		lock (this) {
			sessions.Add(newSession);
		}
	}

	private void Unregister(SshdSession oldSession) {
		bool cleanKeys = false;
		lock (this) {
			sessions.Remove(oldSession);
			cleanKeys = closing.Get() && sessions.IsEmpty();
		}
		if (cleanKeys) {
			KeyCache cache = GetKeyCache();
			if (cache != null) {
				cache.Close();
			}
		}
	}

	/*
	 * Set a global directory to use as the user's home directory
	 *
	 * @param homeDir
	 *            to use
	 */
	public virtual void SetHomeDirectory(File homeDir) {
		if (homeDir.IsAbsolute()) {
			homeDirectory = homeDir;
		}
		else {
			homeDirectory = homeDir.GetAbsoluteFile();
		}
	}

	/*
	 * Retrieves the global user home directory
	 *
	 * @return the directory, or {@code null} if not set
	 */
	public virtual File GetHomeDirectory() {
		return homeDirectory;
	}

	/*
	 * Set a global directory to use as the .ssh directory
	 *
	 * @param sshDir
	 *            to use
	 */
	public virtual void SetSshDirectory(File sshDir) {
		if (sshDir.IsAbsolute()) {
			sshDirectory = sshDir;
		}
		else {
			sshDirectory = sshDir.GetAbsoluteFile();
		}
	}

	/*
	 * Retrieves the global .ssh directory
	 *
	 * @return the directory, or {@code null} if not set
	 */
	public virtual File GetSshDirectory() {
		return sshDirectory;
	}

	/*
	 * Obtain a {@link HostConfigEntryResolver} to read the ssh config file and
	 * to determine host entries for connections.
	 *
	 * @param homeDir
	 *            home directory to use for ~ replacement
	 * @param sshDir
	 *            to use for looking for the config file
	 * @return the resolver
	 */
	private HostConfigEntryResolver GetHostConfigEntryResolver(File homeDir, File sshDir) {
		return defaultHostConfigEntryResolver.ComputeIfAbsent(new SshdSessionFactory.Tuple(new object[] { homeDir, sshDir }), new FunctionLambda<SshdSessionFactory.Tuple, HostConfigEntryResolver>((_) => new JGitSshConfig(CreateSshConfigStore(homeDir, GetSshConfig(sshDir), SshSessionFactory.GetLocalUserName()))));
	}

	/*
	 * Determines the ssh config file. The default implementation returns
	 * ~/.ssh/config. If the file does not exist and is created later it will be
	 * picked up. To not use a config file at all, return {@code null}.
	 *
	 * @param sshDir
	 *            representing ~/.ssh/
	 * @return the file (need not exist), or {@code null} if no config file
	 *         shall be used
	 * @since 5.5
	 */
	protected internal virtual File GetSshConfig(File sshDir) {
		return new File(sshDir, SshConstants.CONFIG);
	}

	/*
	 * Obtains a {@link SshConfigStore}, or {@code null} if no SSH config is to
	 * be used. The default implementation returns {@code null} if
	 * {@code configFile == null} and otherwise an OpenSSH-compatible store
	 * reading host entries from the given file.
	 *
	 * @param homeDir
	 *            may be used for ~-replacements by the returned config store
	 * @param configFile
	 *            to use, or {@code null} if none
	 * @param localUserName
	 *            user name of the current user on the local OS
	 * @return A {@link SshConfigStore}, or {@code null} if none is to be used
	 *
	 * @since 5.8
	 */
	protected internal virtual SshConfigStore CreateSshConfigStore(File homeDir, File configFile, string localUserName) {
		return configFile == null ? null : new OpenSshConfigFile(homeDir, configFile, localUserName);
	}

	/*
	 * Obtains a {@link ServerKeyDatabase} to verify server host keys. The
	 * default implementation returns a {@link ServerKeyDatabase} that
	 * recognizes the two openssh standard files {@code ~/.ssh/known_hosts} and
	 * {@code ~/.ssh/known_hosts2} as well as any files configured via the
	 * {@code UserKnownHostsFile} option in the ssh config file.
	 *
	 * @param homeDir
	 *            home directory to use for ~ replacement
	 * @param sshDir
	 *            representing ~/.ssh/
	 * @return the {@link ServerKeyDatabase}
	 * @since 5.5
	 */
	protected internal virtual ServerKeyDatabase GetServerKeyDatabase(File homeDir, File sshDir) {
		return defaultServerKeyDatabase.ComputeIfAbsent(new SshdSessionFactory.Tuple(new object[] { homeDir, sshDir }), new FunctionLambda<SshdSessionFactory.Tuple, ServerKeyDatabase>((_) => CreateServerKeyDatabase(homeDir, sshDir)));
	}

	/*
	 * Creates a {@link ServerKeyDatabase} to verify server host keys. The
	 * default implementation returns a {@link ServerKeyDatabase} that
	 * recognizes the two openssh standard files {@code ~/.ssh/known_hosts} and
	 * {@code ~/.ssh/known_hosts2} as well as any files configured via the
	 * {@code UserKnownHostsFile} option in the ssh config file.
	 *
	 * @param homeDir
	 *            home directory to use for ~ replacement
	 * @param sshDir
	 *            representing ~/.ssh/
	 * @return the {@link ServerKeyDatabase}
	 * @since 5.8
	 */
	protected internal virtual ServerKeyDatabase CreateServerKeyDatabase(File homeDir, File sshDir) {
		return new OpenSshServerKeyDatabase(true, GetDefaultKnownHostsFiles(sshDir));
	}

	/*
	 * Gets a {@link ConnectorFactory}. If this returns {@code null}, SSH agents
	 * are not supported.
	 * <p>
	 * The default implementation uses {@link ConnectorFactory#getDefault()}
	 * </p>
	 *
	 * @return the factory, or {@code null} if no SSH agent support is desired
	 * @since 6.0
	 */
	protected internal virtual ConnectorFactory GetConnectorFactory() {
		return ConnectorFactory.GetDefault();
	}

	/*
	 * Gets the list of default user known hosts files. The default returns
	 * ~/.ssh/known_hosts and ~/.ssh/known_hosts2. The ssh config
	 * {@code UserKnownHostsFile} overrides this default.
	 *
	 * @param sshDir
	 *            directory containing ssh configurations
	 * @return the possibly empty list of default known host file paths.
	 */
	protected internal virtual List<Path> GetDefaultKnownHostsFiles(File sshDir) {
		return Arrays.AsList<Path>(sshDir.ToPath().Resolve(SshConstants.KNOWN_HOSTS), sshDir.ToPath().Resolve(SshConstants.KNOWN_HOSTS + '2'));
	}

	/*
	 * Determines the default keys. The default implementation will lazy load
	 * the {@link #getDefaultIdentities(File) default identity files}.
	 * <p>
	 * Subclasses may override and return an {@link Iterable} of whatever keys
	 * are appropriate. If the returned iterable lazily loads keys, it should be
	 * an instance of
	 * {@link org.apache.sshd.common.keyprovider.AbstractResourceKeyPairProvider
	 * AbstractResourceKeyPairProvider} so that the session can later pass it
	 * the {@link #createKeyPasswordProvider(CredentialsProvider) password
	 * provider} wrapped as a {@link FilePasswordProvider} via
	 * {@link org.apache.sshd.common.keyprovider.AbstractResourceKeyPairProvider#setPasswordFinder(FilePasswordProvider)
	 * AbstractResourceKeyPairProvider#setPasswordFinder(FilePasswordProvider)}
	 * so that encrypted, password-protected keys can be loaded.
	 * </p>
	 * <p>
	 * The default implementation uses exactly this mechanism; class
	 * {@link CachingKeyPairProvider} may serve as a model for a customized
	 * lazy-loading {@link Iterable} implementation
	 * </p>
	 * <p>
	 * If the {@link Iterable} returned has the keys already pre-loaded or
	 * otherwise doesn't need to decrypt encrypted keys, it can be any
	 * {@link Iterable}, for instance a simple {@link java.util.List List}.
	 * </p>
	 *
	 * @param sshDir
	 *            to look in for keys
	 * @return an {@link Iterable} over the default keys
	 * @since 5.3
	 */
	protected internal virtual Iterable<KeyPair> GetDefaultKeys(File sshDir) {
		List<Path> defaultIdentities = GetDefaultIdentities(sshDir);
		return defaultKeys.ComputeIfAbsent(new SshdSessionFactory.Tuple(defaultIdentities.ToArray<Path>(new Path[0])), new FunctionLambda<SshdSessionFactory.Tuple, Iterable<KeyPair>>((_) => new CachingKeyPairProvider(defaultIdentities, GetKeyCache())));
	}

	/*
	 * Converts an {@link Iterable} of {link KeyPair}s into a
	 * {@link KeyIdentityProvider}.
	 *
	 * @param keys
	 *            to provide via the returned {@link KeyIdentityProvider}
	 * @return a {@link KeyIdentityProvider} that provides the given
	 *         {@code keys}
	 */
	private KeyIdentityProvider ToKeyIdentityProvider(Iterable<KeyPair> keys) {
		if (keys is KeyIdentityProvider) {
			return (KeyIdentityProvider)(object)keys;
		}
		return new KeyIdentityProviderLambda((_) => keys);
	}

	/*
	 * Gets a list of default identities, i.e., private key files that shall
	 * always be tried for public key authentication. Typically those are
	 * ~/.ssh/id_dsa, ~/.ssh/id_rsa, and so on. The default implementation
	 * returns the files defined in {@link SshConstants#DEFAULT_IDENTITIES}.
	 *
	 * @param sshDir
	 *            the directory that represents ~/.ssh/
	 * @return a possibly empty list of paths containing default identities
	 *         (private keys)
	 */
	protected internal virtual List<Path> GetDefaultIdentities(File sshDir) {
		return Arrays.AsList<string>(SshConstants.DEFAULT_IDENTITIES).Stream().Map<Path>(new FunctionLambda<string, Path>((s) => (new File(sshDir, s)).ToPath())).Filter(new PredicateLambda<Path>((a0_) => Files.Exists(a0_))).Collect<List<Path>, object>(Collectors.ToList<Path>());
	}

	/*
	 * Obtains the {@link KeyCache} to use to cache loaded keys.
	 *
	 * @return the {@link KeyCache}, or {@code null} if none.
	 */
	protected internal KeyCache GetKeyCache() {
		return keyCache;
	}

	/*
	 * Creates a {@link KeyPasswordProvider} for a new session.
	 *
	 * @param provider
	 *            the {@link CredentialsProvider} to delegate to for user
	 *            interactions
	 * @return a new {@link KeyPasswordProvider}, or {@code null} to use the
	 *         global {@link KeyPasswordProviderFactory}
	 */
	protected internal virtual KeyPasswordProvider CreateKeyPasswordProvider(CredentialsProvider provider) {
		return null;
	}

	private Supplier<KeyPasswordProvider> NewKeyPasswordProvider(CredentialsProvider credentials) {
		return new SupplierLambda<KeyPasswordProvider>(() => {
			KeyPasswordProvider provider = CreateKeyPasswordProvider(credentials);
			if (provider != null) {
				return provider;
			}
			return KeyPasswordProviderFactory.GetInstance().Apply(credentials);
		});
	}

	/*
	 * Creates a {@link FilePasswordProvider} for a new session.
	 *
	 * @param providerFactory
	 *            providing the {@link KeyPasswordProvider} to delegate to
	 * @return a new {@link FilePasswordProvider}
	 */
	private FilePasswordProvider CreateFilePasswordProvider(Supplier<KeyPasswordProvider> providerFactory) {
		return new PasswordProviderWrapper(providerFactory);
	}

	/*
	 * Gets the user authentication mechanisms (or rather, factories for them).
	 * By default this returns public-key, password, and
	 * keyboard-interactive, in that order. The order is only significant if the
	 * ssh config does <em>not</em> set {@code PreferredAuthentications}; if it
	 * is set, the order defined there will be taken.
	 *
	 * @return the non-empty list of factories.
	 */
	private List<UserAuthFactory> GetUserAuthFactories() {
		// About the order of password and keyboard-interactive, see upstream
		// bug https://issues.apache.org/jira/projects/SSHD/issues/SSHD-866 .
		// Password auth doesn't have this problem.
		return Collections.UnmodifiableList<UserAuthFactory>(Collections.ListOf<UserAuthFactory>(Arrays.AsList<AbstractUserAuthFactory>(JGitPublicKeyAuthFactory.FACTORY, UserAuthPasswordFactory.INSTANCE, UserAuthKeyboardInteractiveFactory.INSTANCE)));
	}

	/*
	 * Gets the list of default preferred authentication mechanisms. If
	 * {@code null} is returned the openssh default list will be in effect. If
	 * the ssh config defines {@code PreferredAuthentications} the value from
	 * the ssh config takes precedence.
	 *
	 * @return a comma-separated list of mechanism names, or {@code null} if
	 *         none
	 */
	protected internal virtual string GetDefaultPreferredAuthentications() {
		return null;
	}

	/*
	 * Returns listeners to be notified of lifecycle, negotiation, disconnect,
	 * and failure events for SSH sessions created by this factory.
	 *
	 * @return a non-null list of {@link SshdSessionListener} instances
	 * @since 8.1
	 */
	protected internal virtual List<SshdSessionListener> GetSessionListeners() {
		return Collections.EmptyList<SshdSessionListener>();
	}

	/*
	 * Apache MINA sshd 2.6.0 has removed DSA, DSA_CERT and RSA_CERT. We have to
	 * set it up explicitly to still allow users to connect with DSA keys.
	 *
	 * @return a list of supported signature factories
	 */
	private static List<global::SshdSharp.Common.NamedFactory<Signature>> GetSignatureFactories() {
		// @formatter:off
		return Arrays.AsList<global::SshdSharp.Common.NamedFactory<Signature>>(BuiltinSignatures.nistp256_cert, BuiltinSignatures.nistp384_cert, BuiltinSignatures.nistp521_cert, BuiltinSignatures.ed25519_cert, BuiltinSignatures.rsaSHA512_cert, BuiltinSignatures.rsaSHA256_cert, BuiltinSignatures.rsa_cert, BuiltinSignatures.nistp256, BuiltinSignatures.nistp384, BuiltinSignatures.nistp521, BuiltinSignatures.ed25519, BuiltinSignatures.sk_ecdsa_sha2_nistp256, BuiltinSignatures.sk_ssh_ed25519, BuiltinSignatures.rsaSHA512, BuiltinSignatures.rsaSHA256, BuiltinSignatures.rsa, BuiltinSignatures.dsa_cert, BuiltinSignatures.dsa);
		// @formatter:on
	}
}
