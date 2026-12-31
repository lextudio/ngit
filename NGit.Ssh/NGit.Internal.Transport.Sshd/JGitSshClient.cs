/*
 * Copyright (C) 2018, 2022 Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd;

using Sharpen;
using AbstractSession = SshdSharp.Common.Session.Helpers.AbstractSession;
using ClientSessionImpl = SshdSharp.Client.Session.ClientSessionImpl;
using CoreModuleProperties = SshdSharp.Core.CoreModuleProperties;
using DefaultConnectFuture = SshdSharp.Client.Future.DefaultConnectFuture;
using HostConfigEntry = SshdSharp.Client.Config.Hosts.HostConfigEntry;
using HttpClientConnector = NGit.Internal.Transport.Sshd.Proxy.HttpClientConnector;
using IAttributeRepository = SshdSharp.Common.IAttributeRepository;
using IClientSessionCreator = SshdSharp.Client.Session.IClientSessionCreator;
using IConnectFuture = SshdSharp.Client.Future.IConnectFuture;
using IFactoryManager = SshdSharp.Common.IFactoryManager;
using IFilePasswordProvider = SshdSharp.Common.Config.Keys.IFilePasswordProvider;
using IFilePasswordProviderManager = SshdSharp.Common.Config.Keys.IFilePasswordProviderManager;
using IIoConnectFuture = SshdSharp.Common.Io.IIoConnectFuture;
using IIoSession = SshdSharp.Common.Io.IIoSession;
using IKeyCache = NGit.Transport.Sshd.IKeyCache;
using IKeyIdentityProvider = SshdSharp.Common.Keyprovider.IKeyIdentityProvider;
using IKeyPasswordProvider = NGit.Transport.Sshd.IKeyPasswordProvider;
using IProxyDataFactory = NGit.Transport.Sshd.IProxyDataFactory;
using ISessionContext = SshdSharp.Common.Session.ISessionContext;
using OpenSshConfigFile = NGit.Internal.Transport.Ssh.OpenSshConfigFile;
using ProxyData = NGit.Transport.Sshd.ProxyData;
using Socks5ClientConnector = NGit.Internal.Transport.Sshd.Proxy.Socks5ClientConnector;
using SshClient = SshdSharp.Client.SshClient;
using SshConstants = NGit.Transport.SshConstants;
using SshdSocketAddress = SshdSharp.Common.Util.Net.SshdSocketAddress;
using StringUtils = NGit.Util.StringUtils;
using ValidateUtils = SshdSharp.Common.Util.ValidateUtils;

/// <summary>
/// Customized <see cref="SshClient"/> for JGit. It creates specialized
/// <see cref="JGitClientSession"/>s that know about the <see cref="HostConfigEntry"/> they
/// were created for, and it loads all KeyPair identities lazily.
/// </summary>
public class JGitSshClient : SshClient {
	/// <summary>
	/// We need access to this during the constructor of the ClientSession,
	/// before setConnectAddress() can have been called. So we have to remember
	/// it in an attribute on the SshClient, from where we can then retrieve it.
	/// </summary>
	[Sharpen.JavaName("HOST_CONFIG_ENTRY")] internal static readonly IAttributeRepository.AttributeKey<global::SshdSharp.Client.Config.Hosts.HostConfigEntry> HostConfigEntry = new IAttributeRepository.AttributeKey<global::SshdSharp.Client.Config.Hosts.HostConfigEntry>();

	[Sharpen.JavaName("ORIGINAL_REMOTE_ADDRESS")] internal static readonly IAttributeRepository.AttributeKey<InetSocketAddress> OriginalRemoteAddress = new IAttributeRepository.AttributeKey<InetSocketAddress>();

	/// <summary>
	/// An attribute key for the comma-separated list of default preferred
	/// authentication mechanisms.
	/// </summary>
	[Sharpen.JavaName("PREFERRED_AUTHENTICATIONS")] public static readonly IAttributeRepository.AttributeKey<string> PreferredAuthentications = new IAttributeRepository.AttributeKey<string>();

	/// <summary>An attribute key for the home directory.</summary>
	[Sharpen.JavaName("HOME_DIRECTORY")] public static readonly IAttributeRepository.AttributeKey<Path> HomeDirectory = new IAttributeRepository.AttributeKey<Path>();

	/// <summary>
	/// An attribute key for storing an alternate local address to connect to if
	/// a local forward from a ProxyJump ssh config is present. If set,
	/// <see cref="JGitSshClient.Connect"/>
	/// will not connect to the address obtained from the <see cref="global::SshdSharp.Client.Config.Hosts.HostConfigEntry"/>
	/// but to the address stored in this key (which is assumed to forward the
	/// <c>HostConfigEntry</c> address).
	/// </summary>
	[Sharpen.JavaName("LOCAL_FORWARD_ADDRESS")] public static readonly IAttributeRepository.AttributeKey<SshdSocketAddress> LocalForwardAddress = new IAttributeRepository.AttributeKey<SshdSocketAddress>();

	private IKeyCache keyCache;

	private global::NGit.Transport.CredentialsProvider credentialsProvider;

	private Supplier<IKeyPasswordProvider> keyPasswordProviderFactory;

	private IProxyDataFactory proxyDatabase;

	protected override global::SshdSharp.Client.Session.SessionFactory CreateSessionFactory() {
		// Override the parent's default
		return new JGitSshClient.JGitSessionFactory(this);
	}

	public override IConnectFuture Connect(global::SshdSharp.Client.Config.Hosts.HostConfigEntry hostConfig, IAttributeRepository context, SocketAddress localAddress) {
		if (connector == null) {
			throw new System.InvalidOperationException("SshClient not started.");
			//$NON-NLS-1$
		}
		Objects.RequireNonNull<global::SshdSharp.Client.Config.Hosts.HostConfigEntry>(hostConfig, "No host configuration");
		//$NON-NLS-1$
		string originalHost = ValidateUtils.CheckNotNullAndNotEmpty(hostConfig.HostName, "No target host");
		//$NON-NLS-1$
		int originalPort = hostConfig.Port;
		ValidateUtils.CheckTrue(originalPort > 0, "Invalid port: %d", originalPort);
		InetSocketAddress originalAddress = new InetSocketAddress(originalHost, originalPort);
		InetSocketAddress targetAddress = originalAddress;
		string userName = hostConfig.Username;
		string id = userName + '@' + originalAddress;
		IAttributeRepository attributes = Chain(context, this);
		SshdSocketAddress localForward = attributes.ResolveAttribute<SshdSocketAddress>(LocalForwardAddress);
		if (localForward != null) {
			targetAddress = new InetSocketAddress(localForward.HostName, localForward.Port);
			id += '/' + targetAddress.ToString();
		}
		IConnectFuture connectFuture = new DefaultConnectFuture(id, null);
		global::SshdSharp.Common.Future.ISshFutureListener<IIoConnectFuture> listener = CreateConnectCompletionListener(connectFuture, userName, originalAddress, hostConfig);
		attributes = SessionAttributes(attributes, hostConfig, originalAddress);
		// Proxy support
		if (localForward == null) {
			ProxyData proxy = GetProxyData(targetAddress);
			if (proxy != null) {
				targetAddress = ConfigureProxy(proxy, targetAddress);
				proxy.ClearPassword();
			}
		}
		connector.Connect(targetAddress, attributes, localAddress).AddListener(listener);
		return connectFuture;
	}

	private IAttributeRepository Chain(IAttributeRepository self, IAttributeRepository parent) {
		if (self == null) {
			return Objects.RequireNonNull<IAttributeRepository>(parent);
		}
		if (parent == null || parent == self) {
			return self;
		}
		return new JGitClientSession.ChainingAttributes(self, parent);
	}

	private IAttributeRepository SessionAttributes(IAttributeRepository parent, global::SshdSharp.Client.Config.Hosts.HostConfigEntry hostConfig, InetSocketAddress originalAddress) {
		// sshd needs some entries from the host config already in the
		// constructor of the session. Put those into a dedicated
		// AttributeRepository for the new session where it will find them.
		// We can set the host config only once the session object has been
		// created.
		Map<object, object> data = new HashMap<object, object>();
		data.Put(HostConfigEntry, hostConfig);
		data.Put(OriginalRemoteAddress, originalAddress);
		data.Put(IClientSessionCreator.TargetServer, new SshdSocketAddress(originalAddress));
		string preferredAuths = hostConfig.GetProperty(SshConstants.PreferredAuthentications, ((IFactoryManager)this).ResolveAttribute<string>(PreferredAuthentications));
		if (!StringUtils.IsEmptyOrNull(preferredAuths)) {
			data.Put(JGitClientSession.SessionAttributes.PROPERTIES, Collections.SingletonMap<string, string>(CoreModuleProperties.PreferredAuths.Name, preferredAuths));
		}
		return new JGitClientSession.SessionAttributes(IAttributeRepository.OfAttributesMap(data), parent, this);
	}

	private ProxyData GetProxyData(InetSocketAddress remoteAddress) {
		IProxyDataFactory factory = ProxyDatabase;
		return factory == null ? null : factory.Get(remoteAddress);
	}

	private InetSocketAddress ConfigureProxy(ProxyData proxyData, InetSocketAddress remoteAddress) {
		global::Sharpen.Proxy proxy = proxyData.Proxy;
		if (proxy.Type() == ProxyType.DIRECT || !(proxy.Address() is InetSocketAddress)) {
			return remoteAddress;
		}
		InetSocketAddress address = (InetSocketAddress)proxy.Address();
		if (address.IsUnresolved()) {
			address = new InetSocketAddress(address.GetHostName(), address.GetPort());
		}
		switch (proxy.Type().Ordinal()) {
		case 1 /* HTTP */:
			ClientProxyConnector = new HttpClientConnector(address, remoteAddress, proxyData.User, proxyData.Password);
			return address;
		case 2 /* SOCKS */:
			ClientProxyConnector = new Socks5ClientConnector(address, remoteAddress, proxyData.User, proxyData.Password);
			return address;
		default:
			log.Warn(MessageFormat.Format(SshdText.Get().unknownProxyProtocol, proxy.Type().Name()));
			return remoteAddress;
		}
	}

	internal sealed class SshFutureListener_1 : global::SshdSharp.Common.Future.ISshFutureListener<IIoConnectFuture> {
		internal SshFutureListener_1(JGitSshClient outer_, IConnectFuture val_connectFuture, string val_username, InetSocketAddress val_address, global::SshdSharp.Client.Config.Hosts.HostConfigEntry val_hostConfig) {
			this.outer_ = outer_;
			this.val_connectFuture = val_connectFuture;
			this.val_username = val_username;
			this.val_address = val_address;
			this.val_hostConfig = val_hostConfig;
		}

		public void OperationComplete(IIoConnectFuture future) {
			if (future.IsCanceled) {
				val_connectFuture.Cancel();
				return;
			}
			System.Exception t = future.Exception;
			if (t != null) {
				val_connectFuture.SetException(t);
				return;
			}
			IIoSession ioSession = future.Session;
			try {
				JGitClientSession session = outer_.CreateSession(ioSession, val_username, val_address, val_hostConfig);
				val_connectFuture.SetSession(session);
			}
			catch (System.Exception e) when (Sharpen.Throwables.IsRuntime(e)) {
				val_connectFuture.SetException(e);
				ioSession.Close(true);
			}
		}

		public override string ToString() {
			return "JGitSshClient$ConnectCompletionListener[" + val_username + '@' + val_address + ']';
		}

		internal readonly IConnectFuture val_connectFuture;

		internal readonly string val_username;

		internal readonly InetSocketAddress val_address;

		internal readonly global::SshdSharp.Client.Config.Hosts.HostConfigEntry val_hostConfig;

		internal readonly JGitSshClient outer_;
	}

	private global::SshdSharp.Common.Future.ISshFutureListener<IIoConnectFuture> CreateConnectCompletionListener(IConnectFuture connectFuture, string username, InetSocketAddress address, global::SshdSharp.Client.Config.Hosts.HostConfigEntry hostConfig) {
		return new SshFutureListener_1(this, connectFuture, username, address, hostConfig);
	}

	private JGitClientSession CreateSession(IIoSession ioSession, string username, InetSocketAddress address, global::SshdSharp.Client.Config.Hosts.HostConfigEntry hostConfig) {
		AbstractSession rawSession = AbstractSession.GetSession(ioSession);
		if (!(rawSession is JGitClientSession)) {
			throw new System.InvalidOperationException("Wrong session type: " + rawSession.GetType().GetCanonicalName());
		}
		JGitClientSession session = (JGitClientSession)rawSession;
		session.SetUsername(username);
		session.SetConnectAddress(address);
		session.HostConfigEntry = hostConfig;
		if (session.CredentialsProvider == null) {
			session.CredentialsProvider = CredentialsProvider;
		}
		int numberOfPasswordPrompts = GetNumberOfPasswordPrompts(hostConfig);
		CoreModuleProperties.PasswordPrompts.Set(session, Integer.ValueOf(numberOfPasswordPrompts));
		session.SetAttribute<Supplier<IKeyPasswordProvider>>(JGitClientSession.KeyPasswordProviderFactory, KeyPasswordProviderFactory);
		List<Path> identities = hostConfig.Identities.Stream().Map<Path>(new FunctionLambda<string, Path>((s) => {
			try {
				return Paths.Get(s);
			}
			catch (InvalidPathException e) {
				log.Warn(MessageFormat.Format(SshdText.Get().configInvalidPath, SshConstants.IdentityFile, s), e);
				return null;
			}
		})).Filter(new PredicateLambda<Path>((p) => p != null && Files.Exists(p))).Collect<List<Path>, object>(Collectors.ToList<Path>());
		CachingKeyPairProvider ourConfiguredKeysProvider = new CachingKeyPairProvider(identities, keyCache);
		IFilePasswordProvider passwordProvider = FilePasswordProvider;
		ourConfiguredKeysProvider.PasswordFinder = passwordProvider;
		if (hostConfig.IsIdentitiesOnly) {
			session.KeyIdentityProvider = ourConfiguredKeysProvider;
		}
		else {
			IKeyIdentityProvider defaultKeysProvider = KeyIdentityProvider;
			if (defaultKeysProvider is IFilePasswordProviderManager) {
				((IFilePasswordProviderManager)defaultKeysProvider).SetFilePasswordProvider(passwordProvider);
			}
			IKeyIdentityProvider combinedProvider = new JGitSshClient.CombinedKeyIdentityProvider(ourConfiguredKeysProvider, defaultKeysProvider);
			session.KeyIdentityProvider = combinedProvider;
		}
		return session;
	}

	private int GetNumberOfPasswordPrompts(global::SshdSharp.Client.Config.Hosts.HostConfigEntry hostConfig) {
		string prompts = hostConfig.GetProperty(SshConstants.NumberOfPasswordPrompts);
		if (prompts != null) {
			prompts = prompts.TrimAscii();
			int value = OpenSshConfigFile.Positive(prompts);
			if (value > 0) {
				return value;
			}
			log.Warn(MessageFormat.Format(SshdText.Get().configInvalidPositive, SshConstants.NumberOfPasswordPrompts, prompts));
		}
		return CoreModuleProperties.PasswordPrompts.RequiredDefault.IntValue();
	}

	/// <summary>
	/// Set a cache for loaded keys. Newly discovered keys will be added when
	/// IdentityFile host entries from the ssh config file are used during
	/// session authentication.
	/// </summary>
	/// <param name="cache">to use</param>
	public virtual void SetKeyCache(IKeyCache cache) {
		keyCache = cache;
	}

	/// <summary>Sets a <see cref="IProxyDataFactory"/> for connecting through proxies.</summary>
	/// <param name="factory">
	/// to use, or <c>null</c> if proxying is not desired or
	///            supported
	/// </param>
	public virtual void SetProxyDatabase(IProxyDataFactory factory) {
		proxyDatabase = factory;
	}

	/// <summary>Retrieves the <see cref="IProxyDataFactory"/>.</summary>
	/// <value>the factory, or <c>null</c> if none is set</value>
	protected internal virtual IProxyDataFactory ProxyDatabase => proxyDatabase;

	/// <summary>Retrieves the <see cref="global::NGit.Transport.CredentialsProvider"/> set for this client.</summary>
	/// <value>the provider, or <c>null</c> if none is set.</value>
	public virtual global::NGit.Transport.CredentialsProvider CredentialsProvider {
		get {
			return credentialsProvider;
		}
		set {
			credentialsProvider = value;
		}
	}

	/// <summary>Retrieves the <see cref="IKeyPasswordProvider"/> factory of this client.</summary>
	/// <value>a factory to create <see cref="IKeyPasswordProvider"/>s</value>
	public virtual Supplier<IKeyPasswordProvider> KeyPasswordProviderFactory {
		get {
			return keyPasswordProviderFactory;
		}
		set {
			keyPasswordProviderFactory = value;
		}
	}

	/// <summary>
	/// A <see cref="global::SshdSharp.Client.Session.SessionFactory"/> to create our own specialized
	/// <see cref="JGitClientSession"/>s.
	/// </summary>
	internal class JGitSessionFactory : global::SshdSharp.Client.Session.SessionFactory {
		public JGitSessionFactory(JGitSshClient client) : base(client) {
		}

		protected override ClientSessionImpl DoCreateSession(IIoSession ioSession) {
			return new JGitClientSession(Client, ioSession);
		}
	}

	/// <summary>
	/// A <see cref="IKeyIdentityProvider"/> that iterates over the <c>Iterable</c>s
	/// returned by other <see cref="IKeyIdentityProvider"/>s.
	/// </summary>
	internal class CombinedKeyIdentityProvider : IKeyIdentityProvider {
		internal readonly List<IKeyIdentityProvider> providers;

		public CombinedKeyIdentityProvider(params IKeyIdentityProvider[] providers) : this(Arrays.Stream<IKeyIdentityProvider>(providers).Filter(new PredicateLambda<IKeyIdentityProvider>((a0_) => Objects.NonNull(a0_))).Collect<List<IKeyIdentityProvider>, object>(Collectors.ToList<IKeyIdentityProvider>())) {
		}

		public CombinedKeyIdentityProvider(List<IKeyIdentityProvider> providers) {
			this.providers = providers;
		}

		internal sealed class Iterator_2 : Iterator<KeyPair> {
			internal Iterator_2(JGitSshClient.CombinedKeyIdentityProvider outer_, ISessionContext val_context) {
				this.outer_ = outer_;
				this.val_context = val_context;
				Init_();
			}

			internal Iterator<IKeyIdentityProvider> factories;

			internal Iterator<KeyPair> current;

			internal bool? hasElement;

			public bool HasNext() {
				if (hasElement != null) {
					return hasElement.BooleanValue();
				}
				while (current == null || !current.HasNext()) {
					if (factories.HasNext()) {
						try {
							current = factories.Next().LoadKeys(val_context).Iterator();
						}
						catch (System.IO.IOException e) {
							throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
						}
						catch (GeneralSecurityException e) {
							throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
						}
					}
					else {
						current = null;
						hasElement = Boolean.FALSE;
						return false;
					}
				}
				hasElement = Boolean.TRUE;
				return true;
			}

			public KeyPair Next() {
				if ((hasElement == null && !HasNext()) || !hasElement.BooleanValue()) {
					throw new NoSuchElementException();
				}
				hasElement = null;
				KeyPair result;
				try {
					result = current.Next();
				}
				catch (NoSuchElementException e) {
					result = null;
				}
				return result;
			}

			private void Init_() {
				factories = outer_.providers.Iterator();
			}

			internal readonly ISessionContext val_context;

			internal readonly JGitSshClient.CombinedKeyIdentityProvider outer_;
		}

		public virtual Iterable<KeyPair> LoadKeys(ISessionContext context) {
			return new IterableLambda<KeyPair>(() => new Iterator_2(this, context));
		}
	}
}
