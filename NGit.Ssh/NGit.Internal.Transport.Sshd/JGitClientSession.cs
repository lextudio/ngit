/*
 * Copyright (C) 2018, 2021 Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd;

using Sharpen;
using AttributeRepository = SshdSharp.Common.AttributeRepository;
using Buffer = SshdSharp.Common.Util.Buffer.Buffer;
using BuiltinCiphers = SshdSharp.Common.Cipher.BuiltinCiphers;
using BuiltinDHFactories = SshdSharp.Common.Kex.BuiltinDHFactories;
using BuiltinSignatures = SshdSharp.Common.Signature.BuiltinSignatures;
using Cipher = SshdSharp.Common.Cipher.Cipher;
using CipherFactory = SshdSharp.Common.Cipher.CipherFactory;
using ClientBuilder = SshdSharp.Client.ClientBuilder;
using ClientFactoryManager = SshdSharp.Client.ClientFactoryManager;
using ClientSession = SshdSharp.Client.Session.ClientSession;
using ClientSessionImpl = SshdSharp.Client.Session.ClientSessionImpl;
using CoreModuleProperties = SshdSharp.Core.CoreModuleProperties;
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using DHFactory = SshdSharp.Common.Kex.DHFactory;
using FileNameMatcher = NGit.Fnmatch.FileNameMatcher;
using HostConfigEntry = SshdSharp.Client.Config.Hosts.HostConfigEntry;
using InvalidPatternException = NGit.Errors.InvalidPatternException;
using IoWriteFuture = SshdSharp.Common.Io.IoWriteFuture;
using KexExtensions = SshdSharp.Common.Kex.Extension.KexExtensions;
using KeyExchangeFactory = SshdSharp.Common.Kex.KeyExchangeFactory;
using KeyPairProvider = SshdSharp.Common.Keyprovider.KeyPairProvider;
using KeyPasswordProvider = NGit.Transport.Sshd.KeyPasswordProvider;
using KeyUtils = SshdSharp.Common.Config.Keys.KeyUtils;
using NamedResource = SshdSharp.Common.NamedResource;
using PropertyResolver = SshdSharp.Common.PropertyResolver;
using Readable = SshdSharp.Common.Util.Readable;
using Session = SshdSharp.Common.Session.Session;
using SignatureFactoriesHolder = SshdSharp.Common.Signature.SignatureFactoriesHolder;
using SignatureFactoriesManager = SshdSharp.Common.Signature.SignatureFactoriesManager;
using SignatureFactory = SshdSharp.Common.Signature.SignatureFactory;
using SshConstants = NGit.Transport.SshConstants;
using StatefulProxyConnector = NGit.Internal.Transport.Sshd.Proxy.StatefulProxyConnector;
using StringUtils = NGit.Util.StringUtils;

/// <summary>
/// A <see cref="ClientSession">ClientSession</see> that can
/// be associated with the <see cref="HostConfigEntry"/> the session was created for.
/// The <see cref="JGitSshClient"/> creates such sessions and sets this association.
/// </summary>
/// <remarks>
/// Also provides for associating a JGit <see cref="CredentialsProvider"/> with a
/// session.
/// </remarks>
public class JGitClientSession : ClientSessionImpl {
	/// <summary>
	/// Attribute set by <see cref="JGitSshClient"/> to make the
	/// <see cref="KeyPasswordProvider"/> factory accessible via the session.
	/// </summary>
	[Sharpen.JavaName("KEY_PASSWORD_PROVIDER_FACTORY")] public static readonly AttributeRepository.AttributeKey<Supplier<KeyPasswordProvider>> KeyPasswordProviderFactory = new AttributeRepository.AttributeKey<Supplier<KeyPasswordProvider>>();

	/// <summary>
	/// Default setting for the maximum number of bytes to read in the initial
	/// protocol version exchange. 64kb is what OpenSSH &lt; 8.0 read; OpenSSH
	/// 8.0 changed it to 8Mb, but that seems excessive for the purpose stated in
	/// RFC 4253. The Apache MINA sshd default in
	/// <see cref="CoreModuleProperties.MaxIdentificationSize"/>
	/// is 16kb.
	/// </summary>
	[Sharpen.JavaName("DEFAULT_MAX_IDENTIFICATION_SIZE")] private const int DefaultMaxIdentificationSize = 64 * 1024;

	/// <summary>
	/// Cipher implementations that we never ever want to use, even if Apache
	/// MINA SSHD has implementations for them.
	/// </summary>
	[Sharpen.JavaName("FORBIDDEN_CIPHERS")] private static readonly Set<CipherFactory> ForbiddenCiphers = Collections.Singleton<CipherFactory>(BuiltinCiphers.none);

	private global::SshdSharp.Client.Config.Hosts.HostConfigEntry hostConfig;

	private global::NGit.Transport.CredentialsProvider credentialsProvider;

	private bool isInitialKex = true;

	private List<global::SshdSharp.Common.NamedFactory<Cipher>> ciphers;

	private volatile StatefulProxyConnector proxyHandler;

	/// <param name="manager">client factory manager</param>
	/// <param name="session">the session</param>
	/// <exception cref="System.Exception">an error occurred</exception>
	public JGitClientSession(ClientFactoryManager manager, global::SshdSharp.Common.Io.IoSession session) : base(manager, session) {
	}

	/// <summary>
	/// Retrieves the <see cref="global::SshdSharp.Client.Config.Hosts.HostConfigEntry"/> this session was created for.
	/// </summary>
	/// <value>
	/// the <see cref="global::SshdSharp.Client.Config.Hosts.HostConfigEntry"/>, or <c>null</c> if none set
	/// </value>
	public virtual global::SshdSharp.Client.Config.Hosts.HostConfigEntry HostConfigEntry {
		get {
			return hostConfig;
		}
		set {
			this.hostConfig = value;
		}
	}

	/// <summary>Retrieves the <see cref="global::NGit.Transport.CredentialsProvider"/> set for this session.</summary>
	/// <value>the provider, or <c>null</c> if none is set.</value>
	public virtual global::NGit.Transport.CredentialsProvider CredentialsProvider {
		get {
			return credentialsProvider;
		}
		set {
			credentialsProvider = value;
		}
	}

	/// <summary>
	/// Sets a <see cref="StatefulProxyConnector"/> to handle proxy connection
	/// protocols.
	/// </summary>
	/// <param name="handler">to set</param>
	public virtual void SetProxyHandler(StatefulProxyConnector handler) {
		proxyHandler = handler;
	}

	protected override IoWriteFuture SendIdentification(string ident, List<string> extraLines) {
		StatefulProxyConnector proxy = proxyHandler;
		if (proxy != null) {
			// We must not block here; the framework starts reading messages
			// from the peer only once the initial sendKexInit() following
			// this call to sendIdentification() has returned!
			proxy.RunWhenDone(new CallableLambda<object>(() => {
				base.SendIdentification(ident, extraLines);
				return null;
			}));
			// Called only from the ClientSessionImpl constructor, where the
			// return value is ignored.
			return null;
		}
		return base.SendIdentification(ident, extraLines);
	}

	protected override byte[] SendKexInit() {
		StatefulProxyConnector proxy = proxyHandler;
		if (proxy != null) {
			// We must not block here; the framework starts reading messages
			// from the peer only once the initial sendKexInit() has
			// returned!
			proxy.RunWhenDone(new CallableLambda<object>(() => {
				base.SendKexInit();
				return null;
			}));
			// This is called only from the ClientSessionImpl
			// constructor, where the return value is ignored.
			return null;
		}
		return base.SendKexInit();
	}

	/// <summary>
	/// As long as we're still setting up the proxy connection, diverts messages
	/// to the <see cref="StatefulProxyConnector"/>.
	/// </summary>
	public override void MessageReceived(Readable buffer) {
		StatefulProxyConnector proxy = proxyHandler;
		if (proxy != null) {
			proxy.MessageReceived(IoSession, buffer);
		}
		else {
			base.MessageReceived(buffer);
		}
	}

	internal virtual Set<string> AllAvailableSignatureAlgorithms {
		get {
			Set<string> allAvailable = new HashSet<string>();
			BuiltinSignatures.VALUES.ForEach(new ConsumerLambda<BuiltinSignatures>((s) => allAvailable.Add(s.Name)));
			BuiltinSignatures.GetRegisteredExtensions().ForEach(new ConsumerLambda<SignatureFactory>((s) => allAvailable.Add(s.Name)));
			return allAvailable;
		}
	}

	private void SetNewFactories(Collection<string> defaultFactories, Collection<string> finalFactories) {
		// If new factory names were added make sure we actually have factories
		// for them all.
		//
		// But add new ones at the end: we don't want to change the order for
		// pubkey auth, and any new ones added here were not included in the
		// default set for some reason, such as being deprecated or weak.
		//
		// The order for KEX is determined by the order in the proposal string,
		// but the order in pubkey auth is determined by the order in the
		// factory list (possibly overridden via ssh config
		// PubkeyAcceptedAlgorithms; see JGitPublicKeyAuthentication).
		Set<string> resultSet = new LinkedHashSet<string>(defaultFactories);
		resultSet.AddAll(finalFactories);
		((SignatureFactoriesManager)this).SetSignatureFactoriesNames(resultSet);
	}

	protected override string ResolveAvailableSignaturesProposal(global::SshdSharp.Common.FactoryManager manager) {
		List<string> defaultSignatures = ((SignatureFactoriesHolder)this).SignatureFactoriesNames;
		global::SshdSharp.Client.Config.Hosts.HostConfigEntry config = ((Session)this).ResolveAttribute<global::SshdSharp.Client.Config.Hosts.HostConfigEntry>(JGitSshClient.HostConfigEntry);
		string algorithms = config.GetProperty(SshConstants.HostKeyAlgorithms);
		if (!StringUtils.IsEmptyOrNull(algorithms)) {
			List<string> result = ModifyAlgorithmList(defaultSignatures, AllAvailableSignatureAlgorithms, algorithms, SshConstants.HostKeyAlgorithms);
			if (!result.IsEmpty()) {
				if (log.IsDebugEnabled()) {
					log.Debug(SshConstants.HostKeyAlgorithms + ' ' + result);
				}
				SetNewFactories(defaultSignatures, result);
				return Strings.Join(",", result);
				//$NON-NLS-1$
			}
			log.Warn(MessageFormat.Format(SshdText.Get().configNoKnownAlgorithms, SshConstants.HostKeyAlgorithms, algorithms));
		}
		// No HostKeyAlgorithms; using default -- change order to put existing
		// keys first.
		global::SshdSharp.Client.Keyverifier.ServerKeyVerifier verifier = ServerKeyVerifier;
		if (verifier is ServerKeyLookup) {
			SocketAddress remoteAddress = ResolvePeerAddress(((Session)this).ResolveAttribute<InetSocketAddress>(JGitSshClient.OriginalRemoteAddress));
			List<PublicKey> allKnownKeys = ((ServerKeyLookup)verifier).Lookup(this, remoteAddress);
			Set<string> reordered = new LinkedHashSet<string>();
			foreach (PublicKey key in allKnownKeys) {
				if (key != null) {
					string keyType = KeyUtils.GetKeyType(key);
					if (keyType != null) {
						if (KeyPairProvider.SshRsa.Equals(keyType)) {
							// Add all available signatures for ssh-rsa.
							reordered.Add(KeyUtils.RsaSha512KeyTypeAlias);
							reordered.Add(KeyUtils.RsaSha256KeyTypeAlias);
						}
						reordered.Add(keyType);
					}
				}
			}
			reordered.AddAll(defaultSignatures);
			if (log.IsDebugEnabled()) {
				log.Debug(SshConstants.HostKeyAlgorithms + ' ' + reordered);
			}
			// Make sure we actually have factories for them all.
			if (reordered.Size() > defaultSignatures.Size()) {
				SetNewFactories(defaultSignatures, reordered);
			}
			return Strings.Join(",", reordered);
			//$NON-NLS-1$
		}
		if (log.IsDebugEnabled()) {
			log.Debug(SshConstants.HostKeyAlgorithms + ' ' + defaultSignatures);
		}
		return Strings.Join(",", defaultSignatures);
		//$NON-NLS-1$
	}

	private List<string> DetermineKexProposal() {
		List<KeyExchangeFactory> kexFactories = KeyExchangeFactories;
		List<string> defaultKexMethods = NamedResource.GetNameList<KeyExchangeFactory>(kexFactories);
		global::SshdSharp.Client.Config.Hosts.HostConfigEntry config = ((Session)this).ResolveAttribute<global::SshdSharp.Client.Config.Hosts.HostConfigEntry>(JGitSshClient.HostConfigEntry);
		string algorithms = config.GetProperty(SshConstants.KexAlgorithms);
		if (!StringUtils.IsEmptyOrNull(algorithms)) {
			Set<string> allAvailable = new HashSet<string>();
			BuiltinDHFactories.VALUES.ForEach(new ConsumerLambda<BuiltinDHFactories>((s) => allAvailable.Add(s.Name)));
			BuiltinDHFactories.GetRegisteredExtensions().ForEach(new ConsumerLambda<DHFactory>((s) => allAvailable.Add(s.Name)));
			List<string> result = ModifyAlgorithmList(defaultKexMethods, allAvailable, algorithms, SshConstants.KexAlgorithms);
			if (!result.IsEmpty()) {
				// If new ones were added, update the installed factories
				Set<string> configuredKexMethods = new HashSet<string>(defaultKexMethods);
				List<KeyExchangeFactory> newKexFactories = new ArrayList<KeyExchangeFactory>();
				result.ForEach(new ConsumerLambda<string>((name) => {
					if (!configuredKexMethods.Contains(name)) {
						DHFactory factory = BuiltinDHFactories.ResolveFactory(name);
						if (factory == null) {
							// Should not occur here
							if (log.IsDebugEnabled()) {
								log.Debug("determineKexProposal({}) unknown KEX algorithm {} ignored", this, name);
							}
						}
						else {
							newKexFactories.Add(ClientBuilder.Dh2kex.Apply(factory));
						}
					}
				}));
				if (!newKexFactories.IsEmpty()) {
					newKexFactories.AddAll(kexFactories);
					KeyExchangeFactories = newKexFactories;
				}
				return result;
			}
			log.Warn(MessageFormat.Format(SshdText.Get().configNoKnownAlgorithms, SshConstants.KexAlgorithms, algorithms));
		}
		return defaultKexMethods;
	}

	protected override string ResolveSessionKexProposal(string hostKeyTypes) {
		string kexMethods = Strings.Join(",", DetermineKexProposal());
		//$NON-NLS-1$
		if (isInitialKex) {
			// First time
			global::SshdSharp.Common.Kex.Extension.KexExtensionHandler extHandler = KexExtensionHandler;
			if (extHandler != null && extHandler.IsKexExtensionsAvailable(this, global::SshdSharp.Common.Kex.Extension.KexExtensionHandler.AvailabilityPhase.Proposal)) {
				if (kexMethods.IsEmpty()) {
					kexMethods = KexExtensions.ClientKexExtension;
				}
				else {
					kexMethods += ',' + KexExtensions.ClientKexExtension;
				}
			}
			isInitialKex = false;
		}
		if (log.IsDebugEnabled()) {
			log.Debug(SshConstants.KexAlgorithms + ' ' + kexMethods);
		}
		return kexMethods;
	}

	public override List<global::SshdSharp.Common.NamedFactory<Cipher>> CipherFactories {
		get {
			if (ciphers == null) {
				List<global::SshdSharp.Common.NamedFactory<Cipher>> defaultCiphers = base.CipherFactories;
				global::SshdSharp.Client.Config.Hosts.HostConfigEntry config = ((Session)this).ResolveAttribute<global::SshdSharp.Client.Config.Hosts.HostConfigEntry>(JGitSshClient.HostConfigEntry);
				string algorithms = config.GetProperty(SshConstants.Ciphers);
				if (!StringUtils.IsEmptyOrNull(algorithms)) {
					List<string> defaultCipherNames = defaultCiphers.Stream().Map<string>(new FunctionLambda<global::SshdSharp.Common.NamedFactory<Cipher>, string>((a0_) => a0_.Name)).Collect<ArrayList<string>, object>(Collectors.ToCollection<string, ArrayList<string>>(new SupplierLambda<ArrayList<string>>(() => new ArrayList<string>())));
					Set<string> allKnownCiphers = new HashSet<string>();
					BuiltinCiphers.VALUES.Stream().Filter(new PredicateLambda<BuiltinCiphers>((c) => !ForbiddenCiphers.Contains(c))).Filter(new PredicateLambda<BuiltinCiphers>((a0_) => a0_.IsSupported)).ForEach(new ConsumerLambda<BuiltinCiphers>((c) => allKnownCiphers.Add(c.Name)));
					BuiltinCiphers.GetRegisteredExtensions().Stream().Filter(new PredicateLambda<CipherFactory>((a0_) => a0_.IsSupported)).ForEach(new ConsumerLambda<CipherFactory>((c) => allKnownCiphers.Add(c.Name)));
					List<string> sessionCipherNames = ModifyAlgorithmList(defaultCipherNames, allKnownCiphers, algorithms, SshConstants.Ciphers);
					if (sessionCipherNames.IsEmpty()) {
						log.Warn(MessageFormat.Format(SshdText.Get().configNoKnownAlgorithms, SshConstants.Ciphers, algorithms));
						ciphers = defaultCiphers;
					}
					else {
						List<global::SshdSharp.Common.NamedFactory<Cipher>> sessionCiphers = new ArrayList<global::SshdSharp.Common.NamedFactory<Cipher>>(sessionCipherNames.Size());
						sessionCipherNames.ForEach(new ConsumerLambda<string>((name) => sessionCiphers.Add(BuiltinCiphers.ResolveFactory(name))));
						ciphers = sessionCiphers;
					}
				}
				else {
					ciphers = defaultCiphers;
				}
			}
			return ciphers;
		}
	}

	/// <summary>
	/// Modifies a given algorithm list according to a list from the ssh config,
	/// including add ('+'), remove ('-') and reordering ('^') operators.
	/// </summary>
	/// <param name="defaultList">to modify</param>
	/// <param name="allAvailable">all available values</param>
	/// <param name="fromConfig">
	/// telling how to modify the <c>defaultList</c>, must not be
	///            <c>null</c> or empty
	/// </param>
	/// <param name="overrideKey">ssh config key; used for logging</param>
	/// <returns>
	/// the modified list or <c>null</c> if <c>overrideKey</c> is not
	///         set
	/// </returns>
	public virtual List<string> ModifyAlgorithmList(List<string> defaultList, Set<string> allAvailable, string fromConfig, string overrideKey) {
		Set<string> defaults = new LinkedHashSet<string>();
		defaults.AddAll(defaultList);
		switch (fromConfig[0]) {
		case '+':
			List<string> newSignatures = FilteredList(allAvailable, overrideKey, fromConfig.Substring(1));
			defaults.AddAll(newSignatures);
			return new ArrayList<string>(defaults);
		case '-':
			// This takes wildcard patterns!
			RemoveFromList(defaults, overrideKey, fromConfig.Substring(1));
			return new ArrayList<string>(defaults);
		case '^':
			// Specified entries go to the front of the default list
			List<string> allSignatures = FilteredList(allAvailable, overrideKey, fromConfig.Substring(1));
			Set<string> atFront = new HashSet<string>(allSignatures);
			foreach (string sig in defaults) {
				if (!atFront.Contains(sig)) {
					allSignatures.Add(sig);
				}
			}
			return allSignatures;
		default:
			// Default is overridden -- only accept the ones for which we do
			// have an implementation.
			return FilteredList(allAvailable, overrideKey, fromConfig);
		}
	}

	private void RemoveFromList(Set<string> current, string key, string patterns) {
		foreach (string toRemove in patterns.SplitRegex("\\s*,\\s*")) {
			//$NON-NLS-1$
			if (toRemove.IndexOfOrdinal('*') < 0 && toRemove.IndexOfOrdinal('?') < 0) {
				current.Remove(toRemove);
				continue;
			}
			try {
				FileNameMatcher matcher = new FileNameMatcher(toRemove, null);
				for (Iterator<string> i = current.Iterator(); i.HasNext(); ) {
					matcher.Reset();
					matcher.Append(i.Next());
					if (matcher.IsMatch()) {
						i.Remove();
					}
				}
			}
			catch (InvalidPatternException e) {
				log.Warn(MessageFormat.Format(SshdText.Get().configInvalidPattern, key, toRemove));
			}
		}
	}

	private List<string> FilteredList(Set<string> known, string key, string values) {
		List<string> newNames = new ArrayList<string>();
		foreach (string newValue in values.SplitRegex("\\s*,\\s*")) {
			//$NON-NLS-1$
			if (known.Contains(newValue)) {
				newNames.Add(newValue);
			}
			else {
				log.Warn(MessageFormat.Format(SshdText.Get().configUnknownAlgorithm, this, newValue, key, values));
			}
		}
		return newNames;
	}

	/// <summary>
	/// Reads the RFC 4253, section 4.2 protocol version identification. The
	/// Apache MINA sshd default implementation checks for NUL bytes also in any
	/// preceding lines, whereas RFC 4253 requires such a check only for the
	/// actual identification string starting with "SSH-". Likewise, the 255
	/// character limit exists only for the identification string, not for the
	/// preceding lines. CR-LF handling is also relaxed.
	/// </summary>
	/// <param name="buffer">to read from</param>
	/// <param name="server">whether we're an SSH server (should always be <c>false</c>)</param>
	/// <returns>
	/// the lines read, with the server identification line last, or
	///         <c>null</c> if no identification line was found and more bytes
	///         are needed
	/// </returns>
	/// <seealso href="https://tools.ietf.org/html/rfc4253#section-4.2"/>
	/// <remarks>Throws <c>StreamCorruptedException</c> if the identification is malformed</remarks>
	protected override List<string> DoReadIdentification(Buffer buffer, bool server) {
		if (server) {
			// Should never happen. No translation; internal bug.
			throw new System.InvalidOperationException("doReadIdentification of client called with server=true");
			//$NON-NLS-1$
		}
		int? maxIdentLength = CoreModuleProperties.MaxIdentificationSize.Get(this).OrElse(null);
		int maxIdentSize;
		if (maxIdentLength == null || maxIdentLength.IntValue() < DefaultMaxIdentificationSize) {
			maxIdentSize = DefaultMaxIdentificationSize;
			CoreModuleProperties.MaxIdentificationSize.Set(this, Integer.ValueOf(maxIdentSize));
		}
		else {
			maxIdentSize = maxIdentLength.IntValue();
		}
		int current = buffer.Rpos();
		int end = current + buffer.Available();
		if (current >= end) {
			return null;
		}
		byte[] raw = buffer.Array();
		List<string> ident = new ArrayList<string>();
		int start = current;
		bool hasNul = false;
		for (int i = current; i < end; i++) {
			switch (raw[i]) {
			case 0:
				hasNul = true;
				break;
			case unchecked((byte)('\n')):
				int eol = 1;
				if (i > start && raw[i - 1] == '\r') {
					eol++;
				}
				string line = Strings.New(raw, start, i + 1 - eol - start, StandardCharsets.UTF_8);
				start = i + 1;
				if (log.IsDebugEnabled()) {
					log.Debug(MessageFormat.Format("doReadIdentification({0}) line: ", this) + StringUtils.EscapeControls(line));
				}
				ident.Add(line);
				if (line.StartsWithOrdinal("SSH-")) {
					//$NON-NLS-1$
					if (hasNul) {
						throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().serverIdWithNul, StringUtils.EscapeControls(line)));
					}
					if (line.Length + eol > 255) {
						throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().serverIdTooLong, StringUtils.EscapeControls(line)));
					}
					buffer.Rpos(start);
					return ident;
				}
				// If this were a server, we could throw an exception here: a
				// client is not supposed to send any extra lines before its
				// identification string.
				hasNul = false;
				break;
			default:
				break;
			}
			if (i - current + 1 >= maxIdentSize) {
				string msg = MessageFormat.Format(SshdText.Get().serverIdNotReceived, Integer.ToString(maxIdentSize));
				if (log.IsDebugEnabled()) {
					log.Debug(msg);
					log.Debug(buffer.ToHex());
				}
				throw new StreamCorruptedException(msg);
			}
		}
		// Need more data
		return null;
	}

	public override T GetAttribute<T>(AttributeRepository.AttributeKey<T> key) {
		T value = base.GetAttribute<T>(key);
		if (value == null) {
			global::SshdSharp.Common.Io.IoSession ioSession = IoSession;
			if (ioSession != null) {
				object obj = ioSession.GetAttribute(typeof(AttributeRepository));
				if (obj is AttributeRepository) {
					AttributeRepository sessionAttributes = (AttributeRepository)obj;
					value = sessionAttributes.ResolveAttribute<T>(key);
				}
			}
		}
		return value;
	}

	public override PropertyResolver ParentPropertyResolver {
		get {
			global::SshdSharp.Common.Io.IoSession ioSession = IoSession;
			if (ioSession != null) {
				object obj = ioSession.GetAttribute(typeof(AttributeRepository));
				if (obj is PropertyResolver) {
					return (PropertyResolver)obj;
				}
			}
			return base.ParentPropertyResolver;
		}
	}

	/// <summary>
	/// An <see cref="AttributeRepository"/> that chains together two other attribute
	/// sources in a hierarchy.
	/// </summary>
	public class ChainingAttributes : AttributeRepository {
		internal readonly AttributeRepository @delegate;

		internal readonly AttributeRepository parent;

		/// <summary>Create a new <see cref="JGitClientSession.ChainingAttributes"/> attribute source.</summary>
		/// <param name="self">to search for attributes first</param>
		/// <param name="parent">to search for attributes if not found in <c>self</c></param>
		public ChainingAttributes(AttributeRepository self, AttributeRepository parent) {
			this.@delegate = self;
			this.parent = parent;
		}

		public virtual int AttributesCount => @delegate.AttributesCount;

		public virtual T GetAttribute<T>(AttributeRepository.AttributeKey<T> key) {
			return @delegate.GetAttribute<T>(Objects.RequireNonNull<AttributeRepository.AttributeKey<T>>(key));
		}

		public virtual Collection<object> AttributeKeys() {
			return @delegate.AttributeKeys();
		}

		public virtual T ResolveAttribute<T>(AttributeRepository.AttributeKey<T> key) {
			T value = GetAttribute<T>(Objects.RequireNonNull<AttributeRepository.AttributeKey<T>>(key));
			if (value == null) {
				return parent.GetAttribute<T>(key);
			}
			return value;
		}
	}

	/// <summary>
	/// A <see cref="JGitClientSession.ChainingAttributes"/> repository that doubles as a
	/// <see cref="PropertyResolver"/>. The property map can be set via the attribute
	/// key <see cref="JGitClientSession.SessionAttributes.PROPERTIES"/>.
	/// </summary>
	public class SessionAttributes : JGitClientSession.ChainingAttributes, PropertyResolver {
		/// <summary>Key for storing a map of properties in the attributes.</summary>
		public static readonly AttributeRepository.AttributeKey<Map<string, object>> PROPERTIES = new AttributeRepository.AttributeKey<Map<string, object>>();

		internal readonly PropertyResolver parentProperties;

		/// <summary>
		/// Creates a new <see cref="JGitClientSession.SessionAttributes"/> attribute and property
		/// source.
		/// </summary>
		/// <param name="self">to search for attributes first</param>
		/// <param name="parent">to search for attributes if not found in <c>self</c></param>
		/// <param name="parentProperties">to search for properties if not found in <c>self</c></param>
		public SessionAttributes(AttributeRepository self, AttributeRepository parent, PropertyResolver parentProperties) : base(self, parent) {
			this.parentProperties = parentProperties;
		}

		public virtual PropertyResolver ParentPropertyResolver => parentProperties;

		public virtual Map<string, object> Properties {
			get {
				Map<string, object> props = GetAttribute<Map<string, object>>(PROPERTIES);
				return props == null ? Collections.EmptyMap<string, object>() : props;
			}
		}
	}
}
