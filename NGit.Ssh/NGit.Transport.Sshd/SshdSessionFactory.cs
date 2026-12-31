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
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using FS = NGit.Util.FS;
using ICompression = SshdSharp.Common.Compression.ICompression;
using IConnector = NGit.Transport.Sshd.Agent.IConnector;
using IConnectorFactory = NGit.Transport.Sshd.Agent.IConnectorFactory;
using IFilePasswordProvider = SshdSharp.Common.Config.Keys.IFilePasswordProvider;
using IHostConfigEntryResolver = SshdSharp.Client.Config.Hosts.IHostConfigEntryResolver;
using IKeyIdentityProvider = SshdSharp.Common.Keyprovider.IKeyIdentityProvider;
using ISignature = SshdSharp.Common.Signature.ISignature;
using ISshConfigStore = NGit.Transport.ISshConfigStore;
using IUserAuthFactory = SshdSharp.Client.Auth.IUserAuthFactory;
using JGitPublicKeyAuthFactory = NGit.Internal.Transport.Sshd.JGitPublicKeyAuthFactory;
using JGitServerKeyVerifier = NGit.Internal.Transport.Sshd.JGitServerKeyVerifier;
using JGitSshAgentFactory = NGit.Internal.Transport.Sshd.Agent.JGitSshAgentFactory;
using JGitSshClient = NGit.Internal.Transport.Sshd.JGitSshClient;
using JGitSshConfig = NGit.Internal.Transport.Sshd.JGitSshConfig;
using JGitUserInteraction = NGit.Internal.Transport.Sshd.JGitUserInteraction;
using KeyIdentityProviderLambda = SshdSharp.Common.Keyprovider.KeyIdentityProviderLambda;
using OpenSshConfigFile = NGit.Internal.Transport.Ssh.OpenSshConfigFile;
using OpenSshServerKeyDatabase = NGit.Internal.Transport.Sshd.OpenSshServerKeyDatabase;
using PasswordProviderWrapper = NGit.Internal.Transport.Sshd.PasswordProviderWrapper;
using SshClient = SshdSharp.Client.SshClient;
using SshConstants = NGit.Transport.SshConstants;
using SshSessionFactory = NGit.Transport.SshSessionFactory;
using SshdSessionListenerAdapter = NGit.Internal.Transport.Sshd.SshdSessionListenerAdapter;
using SshdText = NGit.Internal.Transport.Sshd.SshdText;
using TransportException = NGit.Errors.TransportException;
using URIish = NGit.Transport.URIish;
using UserAuthKeyboardInteractiveFactory = SshdSharp.Client.Auth.Keyboard.UserAuthKeyboardInteractiveFactory;
using UserAuthPasswordFactory = SshdSharp.Client.Auth.Password.UserAuthPasswordFactory;

/// <summary>
/// A <see cref="SshSessionFactory"/> that uses Apache MINA sshd. Classes from Apache
/// MINA sshd are kept private to avoid API evolution problems when Apache MINA
/// sshd interfaces change.
/// </summary>
public class SshdSessionFactory : SshSessionFactory, Closeable {
	[Sharpen.JavaName("MINA_SSHD")] private const string MinaSshd = "mina-sshd";

	//$NON-NLS-1$
	private readonly AtomicBoolean closing = new AtomicBoolean();

	private readonly Set<SshdSession> sessions = new HashSet<SshdSession>();

	private readonly Map<SshdSessionFactory.Tuple, IHostConfigEntryResolver> defaultHostConfigEntryResolver = new ConcurrentHashMap<SshdSessionFactory.Tuple, IHostConfigEntryResolver>();

	private readonly Map<SshdSessionFactory.Tuple, IServerKeyDatabase> defaultServerKeyDatabase = new ConcurrentHashMap<SshdSessionFactory.Tuple, IServerKeyDatabase>();

	private readonly Map<SshdSessionFactory.Tuple, Iterable<KeyPair>> defaultKeys = new ConcurrentHashMap<SshdSessionFactory.Tuple, Iterable<KeyPair>>();

	private readonly IKeyCache keyCache;

	private readonly IProxyDataFactory proxies;

	private File sshDirectory;

	private File homeDirectory;

	/// <summary>
	/// Creates a new <see cref="SshdSessionFactory"/> without key cache and a
	/// <see cref="DefaultProxyDataFactory"/>.
	/// </summary>
	public SshdSessionFactory() : this(null, new DefaultProxyDataFactory()) {
	}

	/// <summary>
	/// Creates a new <see cref="SshdSessionFactory"/> using the given <see cref="IKeyCache"/>
	/// and <see cref="IProxyDataFactory"/>. The <c>keyCache</c> is used for all
	/// sessions created through this session factory; cached keys are destroyed
	/// when the session factory is <c>closed</c>.
	/// </summary>
	/// <param name="keyCache">
	/// <see cref="IKeyCache"/> to use for caching ssh keys, or <c>null</c>
	///            to not use a key cache
	/// </param>
	/// <param name="proxies">
	/// <see cref="IProxyDataFactory"/> to use, or <c>null</c> to not use a
	///            proxy database (in which case connections through proxies will
	///            not be possible)
	/// </param>
	/// <remarks>
	/// <para>
	/// Caching ssh keys in memory for an extended period of time is generally
	/// considered bad practice, but there may be circumstances where using a
	/// <see cref="IKeyCache"/> is still the right choice, for instance to avoid that a
	/// user gets prompted several times for the same password for the same key.
	/// In general, however, it is preferable not to use a key cache but
	/// to use a <see cref="SshdSessionFactory.CreateKeyPasswordProvider">KeyPasswordProvider</see> that has access to some secure storage and can save
	/// and retrieve passwords from there without user interaction. Another
	/// approach is to use an SSH agent.
	/// </para>
	/// <para>
	/// Note that the underlying ssh library (Apache MINA sshd) may or may not
	/// keep ssh keys in memory for unspecified periods of time irrespective of
	/// the use of a <see cref="IKeyCache"/>.
	/// </para>
	/// <para>
	/// By default, the factory uses the <c>java.util.ServiceLoader</c> to find
	/// a <see cref="IConnectorFactory"/> for creating a <see cref="IConnector"/> to connect to
	/// a running SSH agent. If it finds one, the SSH agent is used in publickey
	/// authentication. If there is none, no SSH agent will ever be contacted.
	/// Note that one can define <c>IdentitiesOnly yes</c> for a host entry in
	/// the <c>~/.ssh/config</c> file to bypass the SSH agent in any case.
	/// </para>
	/// </remarks>
	public SshdSessionFactory(IKeyCache keyCache, IProxyDataFactory proxies) {
		this.keyCache = keyCache;
		this.proxies = proxies;
		// sshd limits the number of BCrypt KDF rounds to 255 by default.
		// Decrypting such a key takes about two seconds on my machine.
		// I consider this limit too low. The time increases linearly with the
		// number of rounds.
		BCryptKdfOptions.SetMaxAllowedRounds(16384);
	}

	public override string Type => MinaSshd;

	/// <summary>A simple general map key.</summary>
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
				File home = HomeDirectory;
				if (home == null) {
					// Always use the detected filesystem for the user home!
					// It makes no sense to have different "user home"
					// directories depending on what file system a repository
					// is.
					home = FS.Detected.UserHome();
				}
				File sshDir = SshDirectory;
				if (sshDir == null) {
					sshDir = new File(home, SshConstants.SshDir);
				}
				IHostConfigEntryResolver configFile = GetHostConfigEntryResolver(home, sshDir);
				IKeyIdentityProvider defaultKeysProvider = ToKeyIdentityProvider(GetDefaultKeys(sshDir));
				Supplier<IKeyPasswordProvider> keyPasswordProvider = NewKeyPasswordProvider(credentialsProvider);
				SshClient client = ClientBuilder.Builder().Factory(new global::SshdSharp.Common.FactoryLambda<SshClient>(() => new JGitSshClient())).FilePasswordProvider(CreateFilePasswordProvider(keyPasswordProvider)).HostConfigEntryResolver(configFile).ServerKeyVerifier(new JGitServerKeyVerifier(GetServerKeyDatabase(home, sshDir))).SignatureFactories(GetSignatureFactories()).CompressionFactories(new ArrayList<global::SshdSharp.Common.INamedFactory<ICompression>>(Collections.ListOf<global::SshdSharp.Common.INamedFactory<ICompression>>(BuiltinCompressions.VALUES))).Build();
				client.UserInteraction = new JGitUserInteraction(credentialsProvider);
				client.UserAuthFactories = UserAuthFactories;
				client.KeyIdentityProvider = defaultKeysProvider;
				IConnectorFactory connectors = ConnectorFactory;
				if (connectors != null) {
					client.SetAgentFactory(new JGitSshAgentFactory(connectors, home));
				}
				// JGit-specific things:
				JGitSshClient jgitClient = (JGitSshClient)client;
				jgitClient.SetKeyCache(KeyCache);
				jgitClient.CredentialsProvider = credentialsProvider;
				jgitClient.SetProxyDatabase(proxies);
				jgitClient.KeyPasswordProviderFactory = keyPasswordProvider;
				string defaultAuths = DefaultPreferredAuthentications;
				if (defaultAuths != null) {
					jgitClient.SetAttribute<string>(JGitSshClient.PreferredAuthentications, defaultAuths);
				}
				if (home != null) {
					try {
						jgitClient.SetAttribute<Path>(JGitSshClient.HomeDirectory, home.GetAbsoluteFile().ToPath());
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
			IKeyCache cache = KeyCache;
			if (cache != null) {
				cache.Close();
			}
		}
	}

	private void AddSessionListeners(SshClient client) {
		foreach (ISshdSessionListener listener in SessionListeners) {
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
			IKeyCache cache = KeyCache;
			if (cache != null) {
				cache.Close();
			}
		}
	}

	/// <summary>Retrieves the global user home directory</summary>
	/// <value>the directory, or <c>null</c> if not set</value>
	public virtual File HomeDirectory {
		get {
			return homeDirectory;
		}
		set {
			if (value.IsAbsolute()) {
				homeDirectory = value;
			}
			else {
				homeDirectory = value.GetAbsoluteFile();
			}
		}
	}

	/// <summary>Retrieves the global .ssh directory</summary>
	/// <value>the directory, or <c>null</c> if not set</value>
	public virtual File SshDirectory {
		get {
			return sshDirectory;
		}
		set {
			if (value.IsAbsolute()) {
				sshDirectory = value;
			}
			else {
				sshDirectory = value.GetAbsoluteFile();
			}
		}
	}

	/// <summary>
	/// Obtain a <see cref="IHostConfigEntryResolver"/> to read the ssh config file and
	/// to determine host entries for connections.
	/// </summary>
	/// <param name="homeDir">home directory to use for ~ replacement</param>
	/// <param name="sshDir">to use for looking for the config file</param>
	/// <returns>the resolver</returns>
	private IHostConfigEntryResolver GetHostConfigEntryResolver(File homeDir, File sshDir) {
		return defaultHostConfigEntryResolver.ComputeIfAbsent(new SshdSessionFactory.Tuple(new object[] { homeDir, sshDir }), new FunctionLambda<SshdSessionFactory.Tuple, IHostConfigEntryResolver>((_) => new JGitSshConfig(CreateSshConfigStore(homeDir, GetSshConfig(sshDir), SshSessionFactory.GetLocalUserName()))));
	}

	/// <summary>
	/// Determines the ssh config file. The default implementation returns
	/// ~/.ssh/config. If the file does not exist and is created later it will be
	/// picked up. To not use a config file at all, return <c>null</c>.
	/// </summary>
	/// <param name="sshDir">representing ~/.ssh/</param>
	/// <returns>
	/// the file (need not exist), or <c>null</c> if no config file
	///         shall be used
	/// </returns>
	protected internal virtual File GetSshConfig(File sshDir) {
		return new File(sshDir, SshConstants.Config);
	}

	/// <summary>
	/// Obtains a <see cref="ISshConfigStore"/>, or <c>null</c> if no SSH config is to
	/// be used. The default implementation returns <c>null</c> if
	/// <c>configFile == null</c> and otherwise an OpenSSH-compatible store
	/// reading host entries from the given file.
	/// </summary>
	/// <param name="homeDir">may be used for ~-replacements by the returned config store</param>
	/// <param name="configFile">to use, or <c>null</c> if none</param>
	/// <param name="localUserName">user name of the current user on the local OS</param>
	/// <returns>A <see cref="ISshConfigStore"/>, or <c>null</c> if none is to be used</returns>
	protected internal virtual ISshConfigStore CreateSshConfigStore(File homeDir, File configFile, string localUserName) {
		return configFile == null ? null : new OpenSshConfigFile(homeDir, configFile, localUserName);
	}

	/// <summary>
	/// Obtains a <see cref="IServerKeyDatabase"/> to verify server host keys. The
	/// default implementation returns a <see cref="IServerKeyDatabase"/> that
	/// recognizes the two openssh standard files <c>~/.ssh/known_hosts</c> and
	/// <c>~/.ssh/known_hosts2</c> as well as any files configured via the
	/// <c>UserKnownHostsFile</c> option in the ssh config file.
	/// </summary>
	/// <param name="homeDir">home directory to use for ~ replacement</param>
	/// <param name="sshDir">representing ~/.ssh/</param>
	/// <returns>the <see cref="IServerKeyDatabase"/></returns>
	protected internal virtual IServerKeyDatabase GetServerKeyDatabase(File homeDir, File sshDir) {
		return defaultServerKeyDatabase.ComputeIfAbsent(new SshdSessionFactory.Tuple(new object[] { homeDir, sshDir }), new FunctionLambda<SshdSessionFactory.Tuple, IServerKeyDatabase>((_) => CreateServerKeyDatabase(homeDir, sshDir)));
	}

	/// <summary>
	/// Creates a <see cref="IServerKeyDatabase"/> to verify server host keys. The
	/// default implementation returns a <see cref="IServerKeyDatabase"/> that
	/// recognizes the two openssh standard files <c>~/.ssh/known_hosts</c> and
	/// <c>~/.ssh/known_hosts2</c> as well as any files configured via the
	/// <c>UserKnownHostsFile</c> option in the ssh config file.
	/// </summary>
	/// <param name="homeDir">home directory to use for ~ replacement</param>
	/// <param name="sshDir">representing ~/.ssh/</param>
	/// <returns>the <see cref="IServerKeyDatabase"/></returns>
	protected internal virtual IServerKeyDatabase CreateServerKeyDatabase(File homeDir, File sshDir) {
		return new OpenSshServerKeyDatabase(true, GetDefaultKnownHostsFiles(sshDir));
	}

	/// <summary>
	/// Gets a <see cref="IConnectorFactory"/>. If this returns <c>null</c>, SSH agents
	/// are not supported.
	/// </summary>
	/// <value>the factory, or <c>null</c> if no SSH agent support is desired</value>
	/// <remarks>The default implementation uses <see cref="IConnectorFactory.GetDefault"/></remarks>
	protected internal virtual IConnectorFactory ConnectorFactory => IConnectorFactory.GetDefault();

	/// <summary>
	/// Gets the list of default user known hosts files. The default returns
	/// ~/.ssh/known_hosts and ~/.ssh/known_hosts2. The ssh config
	/// <c>UserKnownHostsFile</c> overrides this default.
	/// </summary>
	/// <param name="sshDir">directory containing ssh configurations</param>
	/// <returns>the possibly empty list of default known host file paths.</returns>
	protected internal virtual List<Path> GetDefaultKnownHostsFiles(File sshDir) {
		return Arrays.AsList<Path>(sshDir.ToPath().Resolve(SshConstants.KnownHosts), sshDir.ToPath().Resolve(SshConstants.KnownHosts + '2'));
	}

	/// <summary>
	/// Determines the default keys. The default implementation will lazy load
	/// the <see cref="SshdSessionFactory.GetDefaultIdentities">default identity files</see>.
	/// </summary>
	/// <param name="sshDir">to look in for keys</param>
	/// <returns>an <c>Iterable</c> over the default keys</returns>
	/// <remarks>
	/// <para>
	/// Subclasses may override and return an <c>Iterable</c> of whatever keys
	/// are appropriate. If the returned iterable lazily loads keys, it should be
	/// an instance of
	/// <see cref="global::SshdSharp.Common.Keyprovider.AbstractResourceKeyPairProvider{R}">AbstractResourceKeyPairProvider</see> so that the session can later pass it
	/// the <see cref="SshdSessionFactory.CreateKeyPasswordProvider">password provider</see> wrapped as a <see cref="IFilePasswordProvider"/> via
	/// <see cref="global::SshdSharp.Common.Keyprovider.AbstractResourceKeyPairProvider{R}.PasswordFinder">AbstractResourceKeyPairProvider#setPasswordFinder(FilePasswordProvider)</see>
	/// so that encrypted, password-protected keys can be loaded.
	/// </para>
	/// <para>
	/// The default implementation uses exactly this mechanism; class
	/// <see cref="CachingKeyPairProvider"/> may serve as a model for a customized
	/// lazy-loading <c>Iterable</c> implementation
	/// </para>
	/// <para>
	/// If the <c>Iterable</c> returned has the keys already pre-loaded or
	/// otherwise doesn't need to decrypt encrypted keys, it can be any
	/// <c>Iterable</c>, for instance a simple <c>List</c>.
	/// </para>
	/// </remarks>
	protected internal virtual Iterable<KeyPair> GetDefaultKeys(File sshDir) {
		List<Path> defaultIdentities = GetDefaultIdentities(sshDir);
		return defaultKeys.ComputeIfAbsent(new SshdSessionFactory.Tuple(defaultIdentities.ToArray<Path>(new Path[0])), new FunctionLambda<SshdSessionFactory.Tuple, Iterable<KeyPair>>((_) => new CachingKeyPairProvider(defaultIdentities, KeyCache)));
	}

	/// <summary>
	/// Converts an <c>Iterable</c> of {link KeyPair}s into a
	/// <see cref="IKeyIdentityProvider"/>.
	/// </summary>
	/// <param name="keys">to provide via the returned <see cref="IKeyIdentityProvider"/></param>
	/// <returns>
	/// a <see cref="IKeyIdentityProvider"/> that provides the given
	///         <c>keys</c>
	/// </returns>
	private IKeyIdentityProvider ToKeyIdentityProvider(Iterable<KeyPair> keys) {
		if (keys is IKeyIdentityProvider) {
			return (IKeyIdentityProvider)(object)keys;
		}
		return new KeyIdentityProviderLambda((_) => keys);
	}

	/// <summary>
	/// Gets a list of default identities, i.e., private key files that shall
	/// always be tried for public key authentication. Typically those are
	/// ~/.ssh/id_dsa, ~/.ssh/id_rsa, and so on. The default implementation
	/// returns the files defined in <see cref="SshConstants.DefaultIdentities"/>.
	/// </summary>
	/// <param name="sshDir">the directory that represents ~/.ssh/</param>
	/// <returns>
	/// a possibly empty list of paths containing default identities
	///         (private keys)
	/// </returns>
	protected internal virtual List<Path> GetDefaultIdentities(File sshDir) {
		return Arrays.AsList<string>(SshConstants.DefaultIdentities).Stream().Map<Path>(new FunctionLambda<string, Path>((s) => (new File(sshDir, s)).ToPath())).Filter(new PredicateLambda<Path>((a0_) => Files.Exists(a0_))).Collect<List<Path>, object>(Collectors.ToList<Path>());
	}

	/// <summary>Obtains the <see cref="IKeyCache"/> to use to cache loaded keys.</summary>
	/// <value>the <see cref="IKeyCache"/>, or <c>null</c> if none.</value>
	protected internal IKeyCache KeyCache => keyCache;

	/// <summary>Creates a <see cref="IKeyPasswordProvider"/> for a new session.</summary>
	/// <param name="provider">
	/// the <see cref="CredentialsProvider"/> to delegate to for user
	///            interactions
	/// </param>
	/// <returns>
	/// a new <see cref="IKeyPasswordProvider"/>, or <c>null</c> to use the
	///         global <see cref="KeyPasswordProviderFactory"/>
	/// </returns>
	protected internal virtual IKeyPasswordProvider CreateKeyPasswordProvider(CredentialsProvider provider) {
		return null;
	}

	private Supplier<IKeyPasswordProvider> NewKeyPasswordProvider(CredentialsProvider credentials) {
		return new SupplierLambda<IKeyPasswordProvider>(() => {
			IKeyPasswordProvider provider = CreateKeyPasswordProvider(credentials);
			if (provider != null) {
				return provider;
			}
			return KeyPasswordProviderFactory.GetInstance().Apply(credentials);
		});
	}

	/// <summary>Creates a <see cref="IFilePasswordProvider"/> for a new session.</summary>
	/// <param name="providerFactory">providing the <see cref="IKeyPasswordProvider"/> to delegate to</param>
	/// <returns>a new <see cref="IFilePasswordProvider"/></returns>
	private IFilePasswordProvider CreateFilePasswordProvider(Supplier<IKeyPasswordProvider> providerFactory) {
		return new PasswordProviderWrapper(providerFactory);
	}

	/// <summary>
	/// Gets the user authentication mechanisms (or rather, factories for them).
	/// By default this returns public-key, password, and
	/// keyboard-interactive, in that order. The order is only significant if the
	/// ssh config does not set <c>PreferredAuthentications</c>; if it
	/// is set, the order defined there will be taken.
	/// </summary>
	/// <value>the non-empty list of factories.</value>
	private List<IUserAuthFactory> UserAuthFactories {
		get {
			// About the order of password and keyboard-interactive, see upstream
			// bug https://issues.apache.org/jira/projects/SSHD/issues/SSHD-866 .
			// Password auth doesn't have this problem.
			return Collections.UnmodifiableList<IUserAuthFactory>(Collections.ListOf<IUserAuthFactory>(Arrays.AsList<AbstractUserAuthFactory>(JGitPublicKeyAuthFactory.Factory, UserAuthPasswordFactory.Instance, UserAuthKeyboardInteractiveFactory.Instance)));
		}
	}

	/// <summary>
	/// Gets the list of default preferred authentication mechanisms. If
	/// <c>null</c> is returned the openssh default list will be in effect. If
	/// the ssh config defines <c>PreferredAuthentications</c> the value from
	/// the ssh config takes precedence.
	/// </summary>
	/// <value>
	/// a comma-separated list of mechanism names, or <c>null</c> if
	///         none
	/// </value>
	protected internal virtual string DefaultPreferredAuthentications => null;

	/// <summary>
	/// Returns listeners to be notified of lifecycle, negotiation, disconnect,
	/// and failure events for SSH sessions created by this factory.
	/// </summary>
	/// <value>a non-null list of <see cref="ISshdSessionListener"/> instances</value>
	protected internal virtual List<ISshdSessionListener> SessionListeners => Collections.EmptyList<ISshdSessionListener>();

	/// <summary>
	/// Apache MINA sshd 2.6.0 has removed DSA, DSA_CERT and RSA_CERT. We have to
	/// set it up explicitly to still allow users to connect with DSA keys.
	/// </summary>
	/// <returns>a list of supported signature factories</returns>
	private static List<global::SshdSharp.Common.INamedFactory<ISignature>> GetSignatureFactories() {
		// @formatter:off
		return Arrays.AsList<global::SshdSharp.Common.INamedFactory<ISignature>>(BuiltinSignatures.nistp256_cert, BuiltinSignatures.nistp384_cert, BuiltinSignatures.nistp521_cert, BuiltinSignatures.ed25519_cert, BuiltinSignatures.rsaSHA512_cert, BuiltinSignatures.rsaSHA256_cert, BuiltinSignatures.rsa_cert, BuiltinSignatures.nistp256, BuiltinSignatures.nistp384, BuiltinSignatures.nistp521, BuiltinSignatures.ed25519, BuiltinSignatures.sk_ecdsa_sha2_nistp256, BuiltinSignatures.sk_ssh_ed25519, BuiltinSignatures.rsaSHA512, BuiltinSignatures.rsaSHA256, BuiltinSignatures.rsa, BuiltinSignatures.dsa_cert, BuiltinSignatures.dsa);
		// @formatter:on
	}
}
