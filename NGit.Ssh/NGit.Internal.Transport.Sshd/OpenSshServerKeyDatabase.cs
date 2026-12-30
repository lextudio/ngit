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
using AuthorizedKeyEntry = SshdSharp.Common.Config.Keys.AuthorizedKeyEntry;
using BuiltinDigests = SshdSharp.Common.Digest.BuiltinDigests;
using CredentialItem = NGit.Transport.CredentialItem;
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using HostPatternsHolder = SshdSharp.Client.Config.Hosts.HostPatternsHolder;
using KeyUtils = SshdSharp.Common.Config.Keys.KeyUtils;
using KnownHostDigest = SshdSharp.Client.Config.Hosts.KnownHostDigest;
using KnownHostEntry = SshdSharp.Client.Config.Hosts.KnownHostEntry;
using KnownHostHashValue = SshdSharp.Client.Config.Hosts.KnownHostHashValue;
using KnownHostsServerKeyVerifier = SshdSharp.Client.Keyverifier.KnownHostsServerKeyVerifier;
using LockFile = NGit.Internal.Storage.File.LockFile;
using Mac = SshdSharp.Common.Mac.Mac;
using ModifiableFileWatcher = SshdSharp.Common.Util.Io.ModifiableFileWatcher;
using OpenSshCertificate = SshdSharp.Common.Config.Keys.OpenSshCertificate;
using PublicKeyEntry = SshdSharp.Common.Config.Keys.PublicKeyEntry;
using PublicKeyEntryResolver = SshdSharp.Common.Config.Keys.PublicKeyEntryResolver;
using ServerKeyDatabase = NGit.Transport.Sshd.ServerKeyDatabase;
using SshConstants = SshdSharp.Common.SshConstants;
using SshdSocketAddress = SshdSharp.Common.Util.Net.SshdSocketAddress;
using URIish = NGit.Transport.URIish;
using UnsupportedSshPublicKey = SshdSharp.Common.Config.Keys.UnsupportedSshPublicKey;

/*
 * A sever host key verifier that honors the {@code StrictHostKeyChecking} and
 * {@code UserKnownHostsFile} values from the ssh configuration.
 * <p>
 * The verifier can be given default known_hosts files in the constructor, which
 * will be used if the ssh config does not specify a {@code UserKnownHostsFile}.
 * If the ssh config <em>does</em> set {@code UserKnownHostsFile}, the verifier
 * uses the given files in the order given. Non-existing or unreadable files are
 * ignored.
 * <p>
 * {@code StrictHostKeyChecking} accepts the following values:
 * <dl>
 * <dt>ask</dt>
 * <dd>Ask the user whether new or changed keys shall be accepted and be added
 * to the known_hosts file.</dd>
 * <dt>yes/true</dt>
 * <dd>Accept only keys listed in the known_hosts file.</dd>
 * <dt>no/false</dt>
 * <dd>Silently accept all new or changed keys, add new keys to the known_hosts
 * file.</dd>
 * <dt>accept-new</dt>
 * <dd>Silently accept keys for new hosts and add them to the known_hosts
 * file.</dd>
 * </dl>
 * <p>
 * If {@code StrictHostKeyChecking} is not set, or set to any other value, the
 * default value <b>ask</b> is active.
 * <p>
 * This implementation relies on the {@link ClientSession} being a
 * {@link JGitClientSession}. By default Apache MINA sshd does not forward the
 * config file host entry to the session, so it would be unknown here which
 * entry it was and what setting of {@code StrictHostKeyChecking} should be
 * used. If used with some other session type, the implementation assumes
 * "<b>ask</b>".
 * <p>
 * Asking the user is done via a {@link CredentialsProvider} obtained from the
 * session. If none is set, the implementation falls back to strict host key
 * checking ("<b>yes</b>").
 * <p>
 * Note that adding a key to the known hosts file may create the file. You can
 * specify in the constructor whether the user shall be asked about that, too.
 * If the user declines updating the file, but the key was otherwise
 * accepted (user confirmed for "<b>ask</b>", or "no" or "accept-new" are
 * active), the key is accepted for this session only.
 * <p>
 * If several known hosts files are specified, a new key is always added to the
 * first file (even if it doesn't exist yet; see the note about file creation
 * above).
 *
 * @see <a href="http://man.openbsd.org/OpenBSD-current/man5/ssh_config.5">man
 *      ssh-config</a>
 */
public class OpenSshServerKeyDatabase : ServerKeyDatabase {
	// TODO: GlobalKnownHostsFile? May need some kind of LRU caching; these
	// files may be large!
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(OpenSshServerKeyDatabase));

	/* Can be used to mark revoked known host lines. */
	private const string MARKER_REVOKED = "revoked";

	//$NON-NLS-1$
	/* Marks CA keys used for SSH certificates. */
	private const string MARKER_CA = "cert-authority";

	//$NON-NLS-1$
	private readonly bool askAboutNewFile;

	private readonly Map<Path, OpenSshServerKeyDatabase.HostKeyFile> knownHostsFiles = new ConcurrentHashMap<Path, OpenSshServerKeyDatabase.HostKeyFile>();

	private readonly List<OpenSshServerKeyDatabase.HostKeyFile> defaultFiles = new ArrayList<OpenSshServerKeyDatabase.HostKeyFile>();

	private Random prng;

	/*
	 * Creates a new {@link OpenSshServerKeyDatabase}.
	 *
	 * @param askAboutNewFile
	 *            whether to ask the user, if possible, about creating a new
	 *            non-existing known_hosts file
	 * @param defaultFiles
	 *            typically ~/.ssh/known_hosts and ~/.ssh/known_hosts2. May be
	 *            empty or {@code null}, in which case no default files are
	 *            installed. The files need not exist.
	 */
	public OpenSshServerKeyDatabase(bool askAboutNewFile, List<Path> defaultFiles) {
		if (defaultFiles != null) {
			foreach (Path file in defaultFiles) {
				OpenSshServerKeyDatabase.HostKeyFile newFile = new OpenSshServerKeyDatabase.HostKeyFile(file);
				knownHostsFiles.Put(file, newFile);
				this.defaultFiles.Add(newFile);
			}
		}
		this.askAboutNewFile = askAboutNewFile;
	}

	private List<OpenSshServerKeyDatabase.HostKeyFile> GetFilesToUse(ServerKeyDatabase.Configuration config) {
		List<OpenSshServerKeyDatabase.HostKeyFile> filesToUse = defaultFiles;
		List<OpenSshServerKeyDatabase.HostKeyFile> userFiles = AddUserHostKeyFiles(config.GetUserKnownHostsFiles());
		if (!userFiles.IsEmpty()) {
			filesToUse = userFiles;
		}
		return filesToUse;
	}

	public virtual List<PublicKey> Lookup(string connectAddress, InetSocketAddress remoteAddress, ServerKeyDatabase.Configuration config) {
		List<OpenSshServerKeyDatabase.HostKeyFile> filesToUse = GetFilesToUse(config);
		List<PublicKey> result = new ArrayList<PublicKey>();
		Collection<SshdSocketAddress> candidates = GetCandidates(connectAddress, remoteAddress);
		foreach (OpenSshServerKeyDatabase.HostKeyFile file in filesToUse) {
			foreach (KnownHostsServerKeyVerifier.HostEntryPair current in file.Get()) {
				KnownHostEntry entry = current.GetHostEntry();
				if (current.GetServerKey() is UnsupportedSshPublicKey) {
					continue;
				}
				if (!IsRevoked(entry) && !IsCertificateAuthority(entry)) {
					foreach (SshdSocketAddress host in candidates) {
						if (entry.IsHostMatch(host.GetHostName(), host.GetPort())) {
							result.Add(current.GetServerKey());
							break;
						}
					}
				}
			}
		}
		return result;
	}

	public virtual bool Accept(string connectAddress, InetSocketAddress remoteAddress, PublicKey serverKey, ServerKeyDatabase.Configuration config, CredentialsProvider provider) {
		List<OpenSshServerKeyDatabase.HostKeyFile> filesToUse = GetFilesToUse(config);
		OpenSshServerKeyDatabase.AskUser ask = new OpenSshServerKeyDatabase.AskUser(config, provider);
		Collection<SshdSocketAddress> candidates = GetCandidates(connectAddress, remoteAddress);
		if (AcceptKey(remoteAddress, candidates, serverKey, filesToUse, config, ask)) {
			if (serverKey is OpenSshCertificate certificate) {
				if (IsRevoked(remoteAddress, candidates, filesToUse, certificate.GetCertPubKey(), ask)) {
					return false;
				}
			}
			return true;
		}
		return false;
	}

	private bool AcceptKey(InetSocketAddress remoteAddress, Collection<SshdSocketAddress> candidates, PublicKey serverKey, List<OpenSshServerKeyDatabase.HostKeyFile> filesToUse, ServerKeyDatabase.Configuration config, OpenSshServerKeyDatabase.AskUser ask) {
		KnownHostsServerKeyVerifier.HostEntryPair[] modified = new KnownHostsServerKeyVerifier.HostEntryPair[] { null };
		Path path = null;
		foreach (OpenSshServerKeyDatabase.HostKeyFile file in filesToUse) {
			KnownHostsServerKeyVerifier.HostEntryPair lastModified = modified[0];
			try {
				if (Find(candidates, serverKey, file.Get(), modified)) {
					return true;
				}
			}
			catch (OpenSshServerKeyDatabase.RevokedKeyException e) {
				ask.RevokedKey(remoteAddress, serverKey, file.GetPath());
				return false;
			}
			if (modified[0] != lastModified) {
				// Remember the file in which we might need to update the
				// entry
				path = file.GetPath();
			}
		}
		if (serverKey is OpenSshCertificate) {
			return false;
		}
		if (modified[0] != null) {
			// We found an entry, but with a different key.
			OpenSshServerKeyDatabase.AskUser.ModifiedKeyHandling toDo = ask.AcceptModifiedServerKey(remoteAddress, modified[0].GetServerKey(), serverKey, path);
			if (toDo == OpenSshServerKeyDatabase.AskUser.ModifiedKeyHandling.ALLOW_AND_STORE) {
				if (modified[0].GetServerKey() is UnsupportedSshPublicKey) {
					// Never update a line containing an unknown key type,
					// always add.
					AddKeyToFile(filesToUse.Get(0), candidates, serverKey, ask, config);
				}
				else {
					try {
						UpdateModifiedServerKey(serverKey, modified[0], path);
						knownHostsFiles.Get(path).ResetReloadAttributes();
					}
					catch (System.IO.IOException e) {
						LOG.Warn(MessageFormat.Format(SshdText.Get().knownHostsCouldNotUpdate, path));
					}
				}
			}
			if (toDo == OpenSshServerKeyDatabase.AskUser.ModifiedKeyHandling.DENY) {
				return false;
			}
			// TODO: OpenSsh disables password and keyboard-interactive
			// authentication in this case. Also agent and local port forwarding
			// are switched off. (Plus a few other things such as X11 forwarding
			// that are of no interest to a git client.)
			return true;
		}
		else if (ask.AcceptUnknownKey(remoteAddress, serverKey)) {
			if (!filesToUse.IsEmpty()) {
				AddKeyToFile(filesToUse.Get(0), candidates, serverKey, ask, config);
			}
			return true;
		}
		return false;
	}

	internal class RevokedKeyException : System.Exception {
	}

	private static bool IsRevoked(KnownHostEntry entry) {
		return MARKER_REVOKED.Equals(entry.GetMarker());
	}

	private static bool IsCertificateAuthority(KnownHostEntry entry) {
		return MARKER_CA.Equals(entry.GetMarker());
	}

	private static bool IsRevoked(InetSocketAddress remoteAddress, Collection<SshdSocketAddress> candidates, List<OpenSshServerKeyDatabase.HostKeyFile> filesToUse, PublicKey serverKey, OpenSshServerKeyDatabase.AskUser ask) {
		KnownHostsServerKeyVerifier.HostEntryPair[] dummy = new KnownHostsServerKeyVerifier.HostEntryPair[] { null };
		foreach (OpenSshServerKeyDatabase.HostKeyFile file in filesToUse) {
			try {
				if (Find(candidates, serverKey, file.Get(), dummy)) {
					// It's definitely not revoked.
					return false;
				}
			}
			catch (OpenSshServerKeyDatabase.RevokedKeyException e) {
				ask.RevokedKey(remoteAddress, serverKey, file.GetPath());
				return true;
			}
		}
		// Not found, so it is not revoked
		return false;
	}

	private static bool Find(Collection<SshdSocketAddress> candidates, PublicKey serverKey, List<KnownHostsServerKeyVerifier.HostEntryPair> entries, KnownHostsServerKeyVerifier.HostEntryPair[] modified) {
		PublicKey keyToCheck = serverKey;
		bool isCert = false;
		string keyType = KeyUtils.GetKeyType(keyToCheck);
		string modifiedKeyType = null;
		if (modified[0] != null) {
			modifiedKeyType = modified[0].GetHostEntry().GetKeyEntry().GetKeyType();
		}
		if (serverKey is OpenSshCertificate) {
			keyToCheck = ((OpenSshCertificate)serverKey).GetCaPubKey();
			isCert = true;
		}
		foreach (KnownHostsServerKeyVerifier.HostEntryPair current in entries) {
			KnownHostEntry entry = current.GetHostEntry();
			if (candidates.Stream().AnyMatch(new PredicateLambda<SshdSocketAddress>((host) => entry.IsHostMatch(host.GetHostName(), host.GetPort())))) {
				bool revoked = IsRevoked(entry);
				bool haveCert = IsCertificateAuthority(entry);
				if (KeyUtils.CompareKeys(keyToCheck, current.GetServerKey())) {
					// Exact match
					if (revoked) {
						throw new OpenSshServerKeyDatabase.RevokedKeyException();
					}
					if (haveCert == isCert) {
						modified[0] = null;
						return true;
					}
				}
				if (haveCert == isCert && !haveCert && !revoked) {
					// Server sent a different key.
					if (modifiedKeyType == null) {
						modified[0] = current;
						modifiedKeyType = entry.GetKeyEntry().GetKeyType();
					}
					else if (!keyType.Equals(modifiedKeyType)) {
						string thisKeyType = entry.GetKeyEntry().GetKeyType();
						if (IsBetterMatch(keyType, thisKeyType, modifiedKeyType)) {
							// Since we may replace the modified[0] key,
							// prefer to report a key of the same key type
							// as having been modified.
							modified[0] = current;
							modifiedKeyType = keyType;
						}
					}
					// Keep going -- maybe there's another entry for this
					// host
				}
			}
		}
		return false;
	}

	private static bool IsBetterMatch(string keyType, string thisType, string modifiedType) {
		if (keyType.Equals(thisType)) {
			return true;
		}
		// EC keys are a bit special because they encode the curve in the key
		// type. If we have no exactly matching EC key type in known_hosts, we
		// still prefer to update an existing EC key type over some other key
		// type.
		if (!keyType.StartsWithOrdinal("ecdsa") || !thisType.StartsWithOrdinal("ecdsa")) {
			//$NON-NLS-1$ //$NON-NLS-2$
			return false;
		}
		if (!modifiedType.StartsWithOrdinal("ecdsa")) {
			//$NON-NLS-1$
			return true;
		}
		// All three are EC keys. thisType doesn't match the size of keyType
		// (otherwise the two would have compared equal above already), so it is
		// not better than modifiedType.
		return false;
	}

	private List<OpenSshServerKeyDatabase.HostKeyFile> AddUserHostKeyFiles(List<string> fileNames) {
		if (fileNames == null || fileNames.IsEmpty()) {
			return Collections.EmptyList<OpenSshServerKeyDatabase.HostKeyFile>();
		}
		List<OpenSshServerKeyDatabase.HostKeyFile> userFiles = new ArrayList<OpenSshServerKeyDatabase.HostKeyFile>();
		foreach (string name in fileNames) {
			try {
				Path path = Paths.Get(name);
				OpenSshServerKeyDatabase.HostKeyFile file = knownHostsFiles.ComputeIfAbsent(path, new FunctionLambda<Path, OpenSshServerKeyDatabase.HostKeyFile>((p) => new OpenSshServerKeyDatabase.HostKeyFile(p)));
				userFiles.Add(file);
			}
			catch (InvalidPathException e) {
				LOG.Warn(MessageFormat.Format(SshdText.Get().knownHostsInvalidPath, name));
			}
		}
		return userFiles;
	}

	private void AddKeyToFile(OpenSshServerKeyDatabase.HostKeyFile file, Collection<SshdSocketAddress> candidates, PublicKey serverKey, OpenSshServerKeyDatabase.AskUser ask, ServerKeyDatabase.Configuration config) {
		Path path = file.GetPath();
		try {
			if (Files.Exists(path) || !askAboutNewFile || ask.CreateNewFile(path)) {
				UpdateKnownHostsFile(candidates, serverKey, path, config);
				file.ResetReloadAttributes();
			}
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			LOG.Warn(MessageFormat.Format(SshdText.Get().knownHostsCouldNotUpdate, path), e);
		}
	}

	private void UpdateKnownHostsFile(Collection<SshdSocketAddress> candidates, PublicKey serverKey, Path path, ServerKeyDatabase.Configuration config) {
		string newEntry = CreateHostKeyLine(candidates, serverKey, config);
		if (newEntry == null) {
			return;
		}
		LockFile @lock = new LockFile(path.ToFile());
		if (@lock.LockForAppend()) {
			try {
				using (BufferedWriter writer = new BufferedWriter(new OutputStreamWriter(@lock.GetOutputStream(), StandardCharsets.UTF_8)))
				{
					writer.NewLine();
					writer.Write(newEntry);
					writer.NewLine();
				}
				@lock.Commit();
			}
			catch (System.IO.IOException e) {
				@lock.Unlock();
				throw e;
			}
		}
		else {
			LOG.Warn(MessageFormat.Format(SshdText.Get().knownHostsFileLockedUpdate, path));
		}
	}

	private void UpdateModifiedServerKey(PublicKey serverKey, KnownHostsServerKeyVerifier.HostEntryPair entry, Path path) {
		KnownHostEntry hostEntry = entry.GetHostEntry();
		string oldLine = hostEntry.GetConfigLine();
		if (oldLine == null) {
			return;
		}
		string newLine = UpdateHostKeyLine(oldLine, serverKey);
		if (newLine == null || newLine.IsEmpty()) {
			return;
		}
		if (oldLine.IsEmpty() || newLine.Equals(oldLine)) {
			// Shouldn't happen.
			return;
		}
		LockFile @lock = new LockFile(path.ToFile());
		if (@lock.Lock()) {
			try {
				using (BufferedWriter writer = new BufferedWriter(new OutputStreamWriter(@lock.GetOutputStream(), StandardCharsets.UTF_8)))
				using (BufferedReader reader = Files.NewBufferedReader(path, StandardCharsets.UTF_8))
				{
					bool done = false;
					string line;
					while ((line = reader.ReadLine()) != null) {
						string toWrite = line;
						if (!done) {
							int pos = line.IndexOfOrdinal('#');
							string toTest = pos < 0 ? line : line.SubstringTo(0, pos);
							if (toTest.TrimAscii().Equals(oldLine)) {
								toWrite = newLine;
								done = true;
							}
						}
						writer.Write(toWrite);
						writer.NewLine();
					}
				}
				@lock.Commit();
			}
			catch (System.IO.IOException e) {
				@lock.Unlock();
				throw e;
			}
		}
		else {
			LOG.Warn(MessageFormat.Format(SshdText.Get().knownHostsFileLockedUpdate, path));
		}
	}

	internal class AskUser {
		public class ModifiedKeyHandling : Sharpen.Enum {
			public static readonly ModifiedKeyHandling DENY = (ModifiedKeyHandling)new ModifiedKeyHandling().Init("DENY", 0);

			public static readonly ModifiedKeyHandling ALLOW = (ModifiedKeyHandling)new ModifiedKeyHandling().Init("ALLOW", 1);

			public static readonly ModifiedKeyHandling ALLOW_AND_STORE = (ModifiedKeyHandling)new ModifiedKeyHandling().Init("ALLOW_AND_STORE", 2);

			private static readonly ModifiedKeyHandling[] values_ = { DENY, ALLOW, ALLOW_AND_STORE };

			public static ModifiedKeyHandling[] Values() {
				return (ModifiedKeyHandling[])values_.Clone();
			}

			public static ModifiedKeyHandling ValueOf(string name) {
				return (ModifiedKeyHandling)Sharpen.Enum.ValueOf(typeof(ModifiedKeyHandling), name);
			}
		}

		internal class Check : Sharpen.Enum {
			public static readonly Check ASK = (Check)new Check().Init("ASK", 0);

			public static readonly Check DENY = (Check)new Check().Init("DENY", 1);

			public static readonly Check ALLOW = (Check)new Check().Init("ALLOW", 2);

			private static readonly Check[] values_ = { ASK, DENY, ALLOW };

			public static Check[] Values() {
				return (Check[])values_.Clone();
			}

			public static Check ValueOf(string name) {
				return (Check)Sharpen.Enum.ValueOf(typeof(Check), name);
			}
		}

		internal readonly ServerKeyDatabase.Configuration config;

		internal readonly CredentialsProvider provider;

		public AskUser(ServerKeyDatabase.Configuration config, CredentialsProvider provider) {
			this.config = config;
			this.provider = provider;
		}

		internal static bool DoAskUser(CredentialsProvider provider, URIish uri, string prompt, params string[] messages) {
			List<CredentialItem> items = new ArrayList<CredentialItem>(messages.Length + 1);
			foreach (string message in messages) {
				items.Add(new CredentialItem.InformationalMessage(message));
			}
			if (prompt != null) {
				CredentialItem.YesNoType answer = new CredentialItem.YesNoType(prompt);
				items.Add(answer);
				return provider.Get(uri, items) && answer.GetValue();
			}
			return provider.Get(uri, items);
		}

		internal OpenSshServerKeyDatabase.AskUser.Check CheckMode(SocketAddress remoteAddress, bool changed) {
			if (!(remoteAddress is InetSocketAddress)) {
				return OpenSshServerKeyDatabase.AskUser.Check.DENY;
			}
			switch (config.GetStrictHostKeyChecking().Ordinal()) {
			case 1 /* REQUIRE_MATCH */:
				return OpenSshServerKeyDatabase.AskUser.Check.DENY;
			case 2 /* ACCEPT_ANY */:
				return OpenSshServerKeyDatabase.AskUser.Check.ALLOW;
			case 3 /* ACCEPT_NEW */:
				return changed ? OpenSshServerKeyDatabase.AskUser.Check.DENY : OpenSshServerKeyDatabase.AskUser.Check.ALLOW;
			default:
				return provider == null ? OpenSshServerKeyDatabase.AskUser.Check.DENY : OpenSshServerKeyDatabase.AskUser.Check.ASK;
			}
		}

		public virtual void RevokedKey(SocketAddress remoteAddress, PublicKey serverKey, Path path) {
			if (provider == null) {
				return;
			}
			InetSocketAddress remote = (InetSocketAddress)remoteAddress;
			bool isCert = serverKey is OpenSshCertificate;
			PublicKey keyToReport = isCert ? ((OpenSshCertificate)serverKey).GetCaPubKey() : serverKey;
			URIish uri = JGitUserInteraction.ToURI(config.GetUsername(), remote);
			string sha256 = KeyUtils.GetFingerPrint(BuiltinDigests.sha256, keyToReport);
			string md5 = KeyUtils.GetFingerPrint(BuiltinDigests.md5, keyToReport);
			string keyAlgorithm = keyToReport.GetAlgorithm();
			string msg = isCert ? SshdText.Get().knownHostsRevokedCertificateMsg : SshdText.Get().knownHostsRevokedKeyMsg;
			DoAskUser(provider, uri, null, MessageFormat.Format(msg, remote.GetHostString(), path), MessageFormat.Format(SshdText.Get().knownHostsKeyFingerprints, keyAlgorithm), md5, sha256);
		}

		public virtual bool AcceptUnknownKey(SocketAddress remoteAddress, PublicKey serverKey) {
			OpenSshServerKeyDatabase.AskUser.Check check = CheckMode(remoteAddress, false);
			if (check != OpenSshServerKeyDatabase.AskUser.Check.ASK) {
				return check == OpenSshServerKeyDatabase.AskUser.Check.ALLOW;
			}
			InetSocketAddress remote = (InetSocketAddress)remoteAddress;
			// Ask the user
			string sha256 = KeyUtils.GetFingerPrint(BuiltinDigests.sha256, serverKey);
			string md5 = KeyUtils.GetFingerPrint(BuiltinDigests.md5, serverKey);
			string keyAlgorithm = serverKey.GetAlgorithm();
			string remoteHost = remote.GetHostString();
			URIish uri = JGitUserInteraction.ToURI(config.GetUsername(), remote);
			string prompt = SshdText.Get().knownHostsUnknownKeyPrompt;
			return DoAskUser(provider, uri, prompt, MessageFormat.Format(SshdText.Get().knownHostsUnknownKeyMsg, remoteHost), MessageFormat.Format(SshdText.Get().knownHostsKeyFingerprints, keyAlgorithm), md5, sha256);
		}

		public virtual OpenSshServerKeyDatabase.AskUser.ModifiedKeyHandling AcceptModifiedServerKey(InetSocketAddress remoteAddress, PublicKey expected, PublicKey actual, Path path) {
			OpenSshServerKeyDatabase.AskUser.Check check = CheckMode(remoteAddress, true);
			if (check == OpenSshServerKeyDatabase.AskUser.Check.ALLOW) {
				// Never auto-store on CHECK.ALLOW
				return OpenSshServerKeyDatabase.AskUser.ModifiedKeyHandling.ALLOW;
			}
			string keyAlgorithm = actual.GetAlgorithm();
			string remoteHost = remoteAddress.GetHostString();
			URIish uri = JGitUserInteraction.ToURI(config.GetUsername(), remoteAddress);
			List<string> messages = new ArrayList<string>();
			string warning = MessageFormat.Format(SshdText.Get().knownHostsModifiedKeyWarning, keyAlgorithm, expected.GetAlgorithm(), remoteHost, KeyUtils.GetFingerPrint(BuiltinDigests.md5, expected), KeyUtils.GetFingerPrint(BuiltinDigests.sha256, expected), KeyUtils.GetFingerPrint(BuiltinDigests.md5, actual), KeyUtils.GetFingerPrint(BuiltinDigests.sha256, actual));
			messages.AddAll(Arrays.AsList<string>(warning.SplitRegex("\n")));
			//$NON-NLS-1$
			if (check == OpenSshServerKeyDatabase.AskUser.Check.DENY) {
				if (provider != null) {
					messages.Add(MessageFormat.Format(SshdText.Get().knownHostsModifiedKeyDenyMsg, path));
					DoAskUser(provider, uri, null, messages.ToArray<string>(new string[0]));
				}
				return OpenSshServerKeyDatabase.AskUser.ModifiedKeyHandling.DENY;
			}
			// ASK -- two questions: procceed? and store?
			List<CredentialItem> items = new ArrayList<CredentialItem>(messages.Size() + 2);
			foreach (string message in messages) {
				items.Add(new CredentialItem.InformationalMessage(message));
			}
			CredentialItem.YesNoType proceed = new CredentialItem.YesNoType(SshdText.Get().knownHostsModifiedKeyAcceptPrompt);
			CredentialItem.YesNoType store = new CredentialItem.YesNoType(SshdText.Get().knownHostsModifiedKeyStorePrompt);
			items.Add(proceed);
			items.Add(store);
			if (provider.Get(uri, items) && proceed.GetValue()) {
				return store.GetValue() ? OpenSshServerKeyDatabase.AskUser.ModifiedKeyHandling.ALLOW_AND_STORE : OpenSshServerKeyDatabase.AskUser.ModifiedKeyHandling.ALLOW;
			}
			return OpenSshServerKeyDatabase.AskUser.ModifiedKeyHandling.DENY;
		}

		public virtual bool CreateNewFile(Path path) {
			if (provider == null) {
				// We can't ask, so don't create the file
				return false;
			}
			URIish uri = (new URIish()).SetPath(path.ToString());
			return DoAskUser(provider, uri, MessageFormat.Format(SshdText.Get().knownHostsUserAskCreationPrompt, path), MessageFormat.Format(SshdText.Get().knownHostsUserAskCreationMsg, path));
		}
	}

	internal class HostKeyFile : ModifiableFileWatcher, Supplier<List<KnownHostsServerKeyVerifier.HostEntryPair>> {
		internal List<KnownHostsServerKeyVerifier.HostEntryPair> entries = Collections.EmptyList<KnownHostsServerKeyVerifier.HostEntryPair>();

		public HostKeyFile(Path path) : base(path) {
		}

		public virtual List<KnownHostsServerKeyVerifier.HostEntryPair> Get() {
			Path path = GetPath();
			lock (this) {
				try {
					if (CheckReloadRequired()) {
						entries = Reload(GetPath());
					}
				}
				catch (System.IO.IOException e) {
					LOG.Warn(MessageFormat.Format(SshdText.Get().knownHostsFileReadFailed, path));
				}
				return Collections.UnmodifiableList<KnownHostsServerKeyVerifier.HostEntryPair>(entries);
			}
		}

		internal List<KnownHostsServerKeyVerifier.HostEntryPair> Reload(Path path) {
			try {
				List<KnownHostEntry> rawEntries = KnownHostEntryReader.ReadFromFile(path);
				UpdateReloadAttributes();
				if (rawEntries == null || rawEntries.IsEmpty()) {
					return Collections.EmptyList<KnownHostsServerKeyVerifier.HostEntryPair>();
				}
				List<KnownHostsServerKeyVerifier.HostEntryPair> newEntries = new ArrayList<KnownHostsServerKeyVerifier.HostEntryPair>();
				foreach (KnownHostEntry entry in rawEntries) {
					AuthorizedKeyEntry keyPart = entry.GetKeyEntry();
					if (keyPart == null) {
						continue;
					}
					try {
						PublicKey serverKey = keyPart.ResolvePublicKey(null, PublicKeyEntryResolver.UNSUPPORTED);
						if (serverKey == null) {
							LOG.Warn(MessageFormat.Format(SshdText.Get().knownHostsUnknownKeyType, path, entry.GetConfigLine()));
						}
						else {
							newEntries.Add(new KnownHostsServerKeyVerifier.HostEntryPair(entry, serverKey));
						}
					}
					catch (GeneralSecurityException e) {
						LOG.Warn(MessageFormat.Format(SshdText.Get().knownHostsInvalidLine, path, entry.GetConfigLine()));
					}
				}
				return newEntries;
			}
			catch (System.IO.FileNotFoundException e) {
				ResetReloadAttributes();
				return Collections.EmptyList<KnownHostsServerKeyVerifier.HostEntryPair>();
			}
			catch (NoSuchFileException e) {
				ResetReloadAttributes();
				return Collections.EmptyList<KnownHostsServerKeyVerifier.HostEntryPair>();
			}
		}
	}

	private int ParsePort(string s) {
		try {
			return Integer.ParseInt(s);
		}
		catch (NumberFormatException e) {
			return -1;
		}
	}

	private SshdSocketAddress ToSshdSocketAddress(string address) {
		string host = null;
		int port = SshConstants.DEFAULT_PORT;
		if (HostPatternsHolder.NON_STANDARD_PORT_PATTERN_ENCLOSURE_START_DELIM == address[0]) {
			int end = address.IndexOfOrdinal(HostPatternsHolder.NON_STANDARD_PORT_PATTERN_ENCLOSURE_END_DELIM);
			if (end <= 1) {
				return null;
				// Invalid
			}
			host = address.SubstringTo(1, end);
			if (end < address.Length - 1 && HostPatternsHolder.PORT_VALUE_DELIMITER == address[end + 1]) {
				port = ParsePort(address.Substring(end + 2));
			}
		}
		else {
			int i = address.LastIndexOfOrdinal(HostPatternsHolder.PORT_VALUE_DELIMITER);
			if (i > 0) {
				port = ParsePort(address.Substring(i + 1));
				host = address.SubstringTo(0, i);
			}
			else {
				host = address;
			}
		}
		if (port < 0 || port > 65535) {
			return null;
		}
		return new SshdSocketAddress(host, port);
	}

	private Collection<SshdSocketAddress> GetCandidates(string connectAddress, InetSocketAddress remoteAddress) {
		Collection<SshdSocketAddress> candidates = new TreeSet<SshdSocketAddress>(SshdSocketAddress.BY_HOST_AND_PORT);
		candidates.Add(SshdSocketAddress.ToSshdSocketAddress(remoteAddress));
		SshdSocketAddress address = ToSshdSocketAddress(connectAddress);
		if (address != null) {
			candidates.Add(address);
		}
		List<SshdSocketAddress> result = new ArrayList<SshdSocketAddress>();
		result.AddAll(candidates);
		if (!remoteAddress.IsUnresolved()) {
			SshdSocketAddress ip = new SshdSocketAddress(remoteAddress.GetAddress().GetHostAddress(), remoteAddress.GetPort());
			if (candidates.Add(ip)) {
				result.Add(ip);
			}
		}
		return result;
	}

	private string CreateHostKeyLine(Collection<SshdSocketAddress> patterns, PublicKey key, ServerKeyDatabase.Configuration config) {
		StringBuilder result = new StringBuilder();
		Set<string> knownNames = new HashSet<string>();
		if (config.GetHashKnownHosts()) {
			// SHA1 is the only algorithm for host name hashing known to OpenSSH
			// or to Apache MINA sshd.
			global::SshdSharp.Common.NamedFactory<Mac> digester = KnownHostDigest.SHA1;
			Mac mac = digester.Create();
			if (prng == null) {
				prng = new SecureRandom();
			}
			byte[] salt = new byte[mac.GetDefaultBlockSize()];
			// For hashed hostnames, only one hashed pattern is allowed per
			// https://man.openbsd.org/sshd.8#SSH_KNOWN_HOSTS_FILE_FORMAT
			if (!patterns.IsEmpty()) {
				SshdSocketAddress address = patterns.Iterator().Next();
				prng.NextBytes(salt);
				KnownHostHashValue.Append<StringBuilder>(result, digester, salt, KnownHostHashValue.CalculateHashValue(address.GetHostName(), address.GetPort(), mac, salt));
			}
		}
		else {
			foreach (SshdSocketAddress address in patterns) {
				string tgt = address.GetHostName() + ':' + address.GetPort();
				if (!knownNames.Add(tgt)) {
					continue;
				}
				if (result.Length() > 0) {
					result.Append(',');
				}
				KnownHostHashValue.AppendHostPattern<StringBuilder>(result, address.GetHostName(), address.GetPort());
			}
		}
		result.Append(' ');
		PublicKeyEntry.AppendPublicKeyEntry<StringBuilder>(result, key);
		return result.ToString();
	}

	private string UpdateHostKeyLine(string line, PublicKey newKey) {
		// Replaces an existing public key by the new key
		int pos = line.IndexOfOrdinal(' ');
		if (pos > 0 && line[0] == KnownHostEntry.MARKER_INDICATOR) {
			// We're at the end of the marker. Skip ahead to the next blank.
			pos = line.IndexOfOrdinal(' ', pos + 1);
		}
		if (pos < 0) {
			// Don't update if bogus format
			return null;
		}
		StringBuilder result = new StringBuilder(line.SubstringTo(0, pos + 1));
		PublicKeyEntry.AppendPublicKeyEntry<StringBuilder>(result, newKey);
		return result.ToString();
	}
}
