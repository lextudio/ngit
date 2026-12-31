/*
 * Copyright (C) 2018, 2025 Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd;

using Sharpen;
using ClientFactoryManager = SshdSharp.Client.ClientFactoryManager;
using CredentialItem = NGit.Transport.CredentialItem;
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using FactoryManager = SshdSharp.Common.FactoryManager;
using GenericUtils = SshdSharp.Common.Util.GenericUtils;
using HostConfigEntry = SshdSharp.Client.Config.Hosts.HostConfigEntry;
using KeyAgentIdentity = SshdSharp.Client.Auth.Pubkey.KeyAgentIdentity;
using KeyUtils = SshdSharp.Common.Config.Keys.KeyUtils;
using OpenSshConfigFile = NGit.Internal.Transport.Ssh.OpenSshConfigFile;
using PublicKeyIdentity = SshdSharp.Client.Auth.Pubkey.PublicKeyIdentity;
using Signature = SshdSharp.Common.Signature.Signature;
using SignatureFactoriesHolder = SshdSharp.Common.Signature.SignatureFactoriesHolder;
using SignatureFactoriesManager = SshdSharp.Common.Signature.SignatureFactoriesManager;
using SshAgent = SshdSharp.Agent.SshAgent;
using SshAgentFactory = SshdSharp.Agent.SshAgentFactory;
using SshAgentKeyConstraint = SshdSharp.Agent.SshAgentKeyConstraint;
using SshConstants = NGit.Transport.SshConstants;
using StringUtils = NGit.Util.StringUtils;
using URIish = NGit.Transport.URIish;
using UserAuthPublicKey = SshdSharp.Client.Auth.Pubkey.UserAuthPublicKey;
using UserAuthPublicKeyIterator = SshdSharp.Client.Auth.Pubkey.UserAuthPublicKeyIterator;

/// <summary>
/// Custom <see cref="UserAuthPublicKey"/> implementation for handling SSH config
/// PubkeyAcceptedAlgorithms and interaction with the SSH agent and PKCS11
/// providers.
/// </summary>
public class JGitPublicKeyAuthentication : UserAuthPublicKey {
	[Sharpen.JavaName("LOG_FORMAT")] private const string LogFormat = "{}";

	//$NON-NLS-1$
	private SshAgent agent;

	private HostConfigEntry hostConfig;

	private bool addKeysToAgent;

	private bool askBeforeAdding;

	private string skProvider;

	private SshAgentKeyConstraint[] constraints;

	internal JGitPublicKeyAuthentication(List<global::SshdSharp.Common.NamedFactory<Signature>> factories) : base(factories) {
	}

	public override void Init(global::SshdSharp.Client.Session.ClientSession rawSession, string service) {
		if (!(rawSession is JGitClientSession)) {
			throw new System.InvalidOperationException("Wrong session type: " + rawSession.GetType().GetCanonicalName());
		}
		JGitClientSession session = (JGitClientSession)rawSession;
		hostConfig = session.HostConfigEntry;
		// Set signature algorithms for public key authentication
		string pubkeyAlgos = hostConfig.GetProperty(SshConstants.PubkeyAcceptedAlgorithms);
		if (!StringUtils.IsEmptyOrNull(pubkeyAlgos)) {
			List<string> signatures = ((SignatureFactoriesHolder)session).SignatureFactoriesNames;
			signatures = session.ModifyAlgorithmList(signatures, session.AllAvailableSignatureAlgorithms, pubkeyAlgos, SshConstants.PubkeyAcceptedAlgorithms);
			if (!signatures.IsEmpty()) {
				if (log.IsDebugEnabled()) {
					log.Debug(SshConstants.PubkeyAcceptedAlgorithms + ' ' + signatures);
				}
				((SignatureFactoriesManager)this).SetSignatureFactoriesNames(signatures);
				base.Init(session, service);
				return;
			}
			log.Warn(LogFormat, MessageFormat.Format(SshdText.Get().configNoKnownAlgorithms, SshConstants.PubkeyAcceptedAlgorithms, pubkeyAlgos));
		}
		// TODO: remove this once we're on an sshd version that has SSHD-1272
		// fixed
		List<global::SshdSharp.Common.NamedFactory<Signature>> localFactories = SignatureFactories;
		if (localFactories == null || localFactories.IsEmpty()) {
			((SignatureFactoriesManager)this).SetSignatureFactoriesNames(((SignatureFactoriesHolder)session).SignatureFactoriesNames);
		}
		base.Init(session, service);
	}

	protected override Iterator<PublicKeyIdentity> CreatePublicKeyIterator(global::SshdSharp.Client.Session.ClientSession session, SignatureFactoriesManager manager) {
		agent = GetAgent(session);
		if (agent != null) {
			ParseAddKeys(hostConfig);
			if (addKeysToAgent) {
				skProvider = hostConfig.GetProperty(SshConstants.SecurityKeyProvider);
			}
		}
		return new JGitPublicKeyAuthentication.KeyIterator(this, session, manager);
	}

	protected override PublicKeyIdentity ResolveAttemptedPublicKeyIdentity(global::SshdSharp.Client.Session.ClientSession session, string service) {
		PublicKeyIdentity id = base.ResolveAttemptedPublicKeyIdentity(session, service);
		if (addKeysToAgent && id != null && !(id is KeyAgentIdentity)) {
			KeyPair key = id.KeyIdentity;
			if (key != null && key.GetPublic() != null && key.GetPrivate() != null) {
				// We've just successfully loaded a key that wasn't in the
				// agent. Add it to the agent.
				//
				// Keys are added after loading, as in OpenSSH. The alternative
				// might be to add a key only after (partially) successful
				// authentication?
				PublicKey pk = key.GetPublic();
				string fingerprint = KeyUtils.GetFingerPrint(pk);
				string keyType = KeyUtils.GetKeyType(key);
				try {
					// Check that the key is not in the agent already.
					if (AgentHasKey(pk)) {
						return id;
					}
					if (askBeforeAdding && (session is JGitClientSession)) {
						CredentialsProvider provider = ((JGitClientSession)session).CredentialsProvider;
						CredentialItem.YesNoType question = new CredentialItem.YesNoType(MessageFormat.Format(SshdText.Get().pubkeyAuthAddKeyToAgentQuestion, keyType, fingerprint));
						bool result = provider != null && provider.Supports(question) && provider.Get(Uri, question);
						if (!result || !question.Value) {
							// Don't add the key.
							return id;
						}
					}
					SshAgentKeyConstraint[] rules = constraints;
					if (pk is global::SshdSharp.Common.Config.Keys.U2f.SecurityKeyPublicKey<PublicKey> && !StringUtils.IsEmptyOrNull(skProvider)) {
						rules = Arrays.CopyOf<SshAgentKeyConstraint>(rules, rules.Length + 1);
						rules[rules.Length - 1] = new SshAgentKeyConstraint.FidoProviderExtension(skProvider);
					}
					// Unfortunately a comment associated with the key is lost
					// by Apache MINA sshd, and there is also no way to get the
					// original file name for keys loaded from a file. So add it
					// without comment.
					agent.AddIdentity(key, null, rules);
				}
				catch (System.IO.IOException e) {
					// Do not re-throw: we don't want authentication to fail if
					// we cannot add the key to the agent.
					log.Error(LogFormat, MessageFormat.Format(SshdText.Get().pubkeyAuthAddKeyToAgentError, keyType, fingerprint), e);
					// Note that as of Win32-OpenSSH 8.6 and Pageant 0.76,
					// neither can handle key constraints. Pageant fails
					// gracefully, not adding the key and returning
					// SSH_AGENT_FAILURE. Win32-OpenSSH closes the connection
					// without even returning a failure message, which violates
					// the SSH agent protocol and makes all subsequent requests
					// to the agent fail.
				}
			}
		}
		return id;
	}

	private bool AgentHasKey(PublicKey pk) {
		Iterable<Map.Entry<PublicKey, string>> ids = agent.GetIdentities();
		if (ids == null) {
			return false;
		}
		Iterator<Map.Entry<PublicKey, string>> iter = ids.Iterator();
		while (iter.HasNext()) {
			if (KeyUtils.CompareKeys(iter.Next().GetKey(), pk)) {
				return true;
			}
		}
		return false;
	}

	private URIish Uri {
		get {
			string uri = SshConstants.SshScheme + "://";
			//$NON-NLS-1$
			string userName = hostConfig.Username;
			if (!StringUtils.IsEmptyOrNull(userName)) {
				uri += userName + '@';
			}
			uri += hostConfig.Host;
			int port = hostConfig.Port;
			if (port > 0 && port != SshConstants.SshDefaultPort) {
				uri += ":" + port;
				//$NON-NLS-1$
			}
			try {
				return new URIish(uri);
			}
			catch (URISyntaxException e) {
				log.Error(e.Message, e);
			}
			return new URIish();
		}
	}

	private SshAgent GetAgent(global::SshdSharp.Client.Session.ClientSession session) {
		FactoryManager manager = Objects.RequireNonNull<ClientFactoryManager>(session.FactoryManager, "No session factory manager");
		//$NON-NLS-1$
		SshAgentFactory factory = manager.AgentFactory;
		if (factory == null) {
			return null;
		}
		return factory.CreateClient(session, manager);
	}

	private void ParseAddKeys(HostConfigEntry config) {
		string value = config.GetProperty(SshConstants.AddKeysToAgent);
		if (StringUtils.IsEmptyOrNull(value)) {
			addKeysToAgent = false;
			return;
		}
		string[] values = value.SplitRegex(",");
		//$NON-NLS-1$
		List<SshAgentKeyConstraint> rules = new ArrayList<SshAgentKeyConstraint>(2);
		switch (values[0]) {
		case "yes":
			//$NON-NLS-1$
			addKeysToAgent = true;
			break;
		case "no":
			//$NON-NLS-1$
			addKeysToAgent = false;
			break;
		case "ask":
			//$NON-NLS-1$
			addKeysToAgent = true;
			askBeforeAdding = true;
			break;
		case "confirm":
			//$NON-NLS-1$
			addKeysToAgent = true;
			rules.Add(SshAgentKeyConstraint.Confirm);
			if (values.Length > 1) {
				int seconds = OpenSshConfigFile.TimeSpec(values[1]);
				if (seconds > 0) {
					rules.Add(new SshAgentKeyConstraint.LifeTime(seconds));
				}
			}
			break;
		default:
			int seconds_1 = OpenSshConfigFile.TimeSpec(values[0]);
			if (seconds_1 > 0) {
				addKeysToAgent = true;
				rules.Add(new SshAgentKeyConstraint.LifeTime(seconds_1));
			}
			break;
		}
		constraints = rules.ToArray<SshAgentKeyConstraint>(new SshAgentKeyConstraint[0]);
	}

	protected override void ReleaseKeys() {
		addKeysToAgent = false;
		askBeforeAdding = false;
		skProvider = null;
		constraints = null;
		try {
			if (agent != null) {
				try {
					agent.Close();
				}
				finally {
					agent = null;
				}
			}
		}
		finally {
			base.ReleaseKeys();
		}
	}

	internal class KeyIterator(JGitPublicKeyAuthentication outer_, global::SshdSharp.Client.Session.ClientSession session, SignatureFactoriesManager manager) : UserAuthPublicKeyIterator(session, manager) {
		[Sharpen.JavaName("PUB_KEY_SUFFIX")] internal const string PubKeySuffix = ".pub";

		//$NON-NLS-1$
		internal List<PublicKey> GetExplicitKeys(Collection<string> explicitFiles) {
			if (explicitFiles == null) {
				return null;
			}
			return explicitFiles.Stream().Map<PublicKey>(new FunctionLambda<string, PublicKey>((s) => {
				// assume the explicit key is a public key
				PublicKey publicKey = ReadPublicKey(s, false);
				if (publicKey == null && !s.EndsWithOrdinal(PubKeySuffix)) {
					// if this is not the case, try to lookup public key with
					// same filename and extension .pub
					publicKey = ReadPublicKey(s + PubKeySuffix, true);
				}
				return publicKey;
			})).Filter(new PredicateLambda<PublicKey>((a0_) => Objects.NonNull(a0_))).Collect<List<PublicKey>, object>(Collectors.ToList<PublicKey>());
		}

		/// <param name="keyFile">the path to a public key</param>
		/// <param name="isDerived">
		/// <c>false</c> in case the given <c>keyFile</c> is set in
		///            the SSH config as is, otherwise <c>false</c>
		/// </param>
		/// <returns>the public key read from the key file</returns>
		internal PublicKey ReadPublicKey(string keyFile, bool isDerived) {
			try {
				Path p = Paths.Get(keyFile);
				if (Files.IsRegularFile(p, LinkOption.NOFOLLOW_LINKS)) {
					return KeyUtils.LoadPublicKey(p);
				}
				// only warn about non-existing files in case the key file is
				// not derived
				if (!isDerived) {
					outer_.log.Warn(LogFormat, MessageFormat.Format(SshdText.Get().cannotReadPublicKey, keyFile));
				}
			}
			catch (GeneralSecurityException e) {
				// ignore in case this is not a derived key path, as in most
				// cases this specifies a private key
				if (isDerived) {
					outer_.log.Warn(LogFormat, MessageFormat.Format(SshdText.Get().cannotReadPublicKey, keyFile), e);
				}
			}
			catch (StreamCorruptedException e) {
				// ignore in case this is not a derived key path, as in most
				// cases this specifies a private key
				if (isDerived) {
					outer_.log.Warn(LogFormat, MessageFormat.Format(SshdText.Get().cannotReadPublicKey, keyFile), e);
				}
			}
			catch (InvalidPathException e) {
				outer_.log.Warn(LogFormat, MessageFormat.Format(SshdText.Get().cannotReadPublicKey, keyFile), e);
			}
			catch (System.IO.IOException e) {
				outer_.log.Warn(LogFormat, MessageFormat.Format(SshdText.Get().cannotReadPublicKey, keyFile), e);
			}
			return null;
		}

		protected override Iterable<KeyAgentIdentity> InitializeAgentIdentities(global::SshdSharp.Client.Session.ClientSession session) {
			Iterable<KeyAgentIdentity> allAgentKeys = GetAgentIdentities();
			if (allAgentKeys == null) {
				return null;
			}
			if (outer_.hostConfig == null) {
				return allAgentKeys;
			}
			Collection<PublicKey> explicitKeys = GetExplicitKeys(outer_.hostConfig.Identities);
			if (GenericUtils.IsEmpty(explicitKeys)) {
				if (outer_.hostConfig.IsIdentitiesOnly) {
					outer_.log.Warn(LogFormat, MessageFormat.Format(SshdText.Get().noExplicitKeys, outer_.hostConfig.Host));
					return Collections.EmptyList<KeyAgentIdentity>();
				}
				return allAgentKeys;
			}
			// Sort the identities such that the ones for the explicitly listed
			// keys come first, in the order listed.
			Map<string, KeyAgentIdentity> fromAgent = new LinkedHashMap<string, KeyAgentIdentity>();
			allAgentKeys.ForEach(new ConsumerLambda<KeyAgentIdentity>((k) => fromAgent.ComputeIfAbsent(KeyUtils.GetFingerPrint(k.KeyIdentity.GetPublic()), new FunctionLambda<string, KeyAgentIdentity>((_) => k))));
			List<KeyAgentIdentity> result = new ArrayList<KeyAgentIdentity>();
			foreach (PublicKey pk in explicitKeys) {
				KeyAgentIdentity id = fromAgent.Remove(KeyUtils.GetFingerPrint(pk));
				if (id != null) {
					result.Add(id);
				}
			}
			if (!outer_.hostConfig.IsIdentitiesOnly) {
				result.AddAll(fromAgent.Values());
			}
			return result;
		}

		internal sealed class Iterator_1 : Iterator<KeyAgentIdentity> {
			internal Iterator_1(JGitPublicKeyAuthentication.KeyIterator outer_, Iterable<Map.Entry<PublicKey, string>> val_agentKeys) {
				this.outer_ = outer_;
				this.val_agentKeys = val_agentKeys;
				Init_();
			}

			internal Iterator<Map.Entry<PublicKey, string>> iter;

			public bool HasNext() {
				return iter.HasNext();
			}

			public KeyAgentIdentity Next() {
				Map.Entry<PublicKey, string> next = iter.Next();
				return new KeyAgentIdentity(outer_.outer_.agent, next.GetKey(), next.GetValue());
			}

			private void Init_() {
				iter = val_agentKeys.Iterator();
			}

			internal readonly Iterable<Map.Entry<PublicKey, string>> val_agentKeys;

			internal readonly JGitPublicKeyAuthentication.KeyIterator outer_;
		}

		internal sealed class Iterator_2 : Iterator<KeyAgentIdentity> {
			internal Iterator_2(JGitPublicKeyAuthentication.KeyIterator outer_, Iterable<KeyAgentIdentity> val_pkcs11Keys, Iterable<KeyAgentIdentity> val_fromAgent) {
				this.outer_ = outer_;
				this.val_pkcs11Keys = val_pkcs11Keys;
				this.val_fromAgent = val_fromAgent;
				Init_();
			}

			internal Iterator<Iterator<KeyAgentIdentity>> keyIter;

			internal Iterator<KeyAgentIdentity> currentKeys;

			internal bool? hasElement;

			public bool HasNext() {
				if (hasElement != null) {
					return hasElement.BooleanValue();
				}
				while (currentKeys == null || !currentKeys.HasNext()) {
					if (keyIter.HasNext()) {
						currentKeys = keyIter.Next();
					}
					else {
						currentKeys = null;
						hasElement = Boolean.FALSE;
						return false;
					}
				}
				hasElement = Boolean.TRUE;
				return true;
			}

			public KeyAgentIdentity Next() {
				if ((hasElement == null && !HasNext()) || !hasElement.BooleanValue()) {
					throw new NoSuchElementException();
				}
				hasElement = null;
				KeyAgentIdentity result;
				try {
					result = currentKeys.Next();
				}
				catch (NoSuchElementException e) {
					result = null;
				}
				return result;
			}

			private void Init_() {
				keyIter = List.Of<Iterator<KeyAgentIdentity>>(val_pkcs11Keys.Iterator(), val_fromAgent.Iterator()).Iterator();
			}

			internal readonly Iterable<KeyAgentIdentity> val_pkcs11Keys;

			internal readonly Iterable<KeyAgentIdentity> val_fromAgent;

			internal readonly JGitPublicKeyAuthentication.KeyIterator outer_;
		}

		internal Iterable<KeyAgentIdentity> GetAgentIdentities() {
			Iterable<KeyAgentIdentity> pkcs11Keys = Pkcs11Keys;
			if (outer_.agent == null) {
				return pkcs11Keys;
			}
			Iterable<Map.Entry<PublicKey, string>> agentKeys = outer_.agent.GetIdentities();
			if (GenericUtils.IsEmpty<Map.Entry<PublicKey, string>>(agentKeys)) {
				return pkcs11Keys;
			}
			Iterable<KeyAgentIdentity> fromAgent = new IterableLambda<KeyAgentIdentity>(() => new Iterator_1(this, agentKeys));
			if (GenericUtils.IsEmpty<KeyAgentIdentity>(pkcs11Keys)) {
				return fromAgent;
			}
			return new IterableLambda<KeyAgentIdentity>(() => new Iterator_2(this, pkcs11Keys, fromAgent));
		}

		internal Iterable<KeyAgentIdentity> Pkcs11Keys {
			get {
				string value = outer_.hostConfig.GetProperty(SshConstants.Pkcs11Provider);
				if (StringUtils.IsEmptyOrNull(value) || SshConstants.None.Equals(value)) {
					return null;
				}
				throw new System.NotSupportedException(MessageFormat.Format(SshdText.Get().pkcs11Unsupported, outer_.hostConfig.Host, outer_.hostConfig.HostName, SshConstants.Pkcs11Provider, value));
			}
		}

		internal void CheckCancellation(System.Exception e) {
			System.Exception t = e;
			while (t != null) {
				if (t is AuthenticationCanceledException) {
					throw (AuthenticationCanceledException)t;
				}
				t = t.GetCause();
			}
		}

		internal readonly JGitPublicKeyAuthentication outer_ = outer_;
	}
}
