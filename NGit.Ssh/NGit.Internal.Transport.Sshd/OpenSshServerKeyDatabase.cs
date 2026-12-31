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
using IClientSession = SshdSharp.Client.Session.IClientSession;
using IMac = SshdSharp.Common.Mac.IMac;
using IOpenSshCertificate = SshdSharp.Common.Config.Keys.IOpenSshCertificate;
using IPublicKeyEntryResolver = SshdSharp.Common.Config.Keys.IPublicKeyEntryResolver;
using IServerKeyDatabase = NGit.Transport.Sshd.IServerKeyDatabase;
using KeyUtils = SshdSharp.Common.Config.Keys.KeyUtils;
using KnownHostDigest = SshdSharp.Client.Config.Hosts.KnownHostDigest;
using KnownHostEntry = SshdSharp.Client.Config.Hosts.KnownHostEntry;
using KnownHostHashValue = SshdSharp.Client.Config.Hosts.KnownHostHashValue;
using KnownHostsServerKeyVerifier = SshdSharp.Client.Keyverifier.KnownHostsServerKeyVerifier;
using LockFile = NGit.Internal.Storage.File.LockFile;
using ModifiableFileWatcher = SshdSharp.Common.Util.Io.ModifiableFileWatcher;
using PublicKeyEntry = SshdSharp.Common.Config.Keys.PublicKeyEntry;
using SshConstants = SshdSharp.Common.SshConstants;
using SshdSocketAddress = SshdSharp.Common.Util.Net.SshdSocketAddress;
using URIish = NGit.Transport.URIish;
using UnsupportedSshPublicKey = SshdSharp.Common.Config.Keys.UnsupportedSshPublicKey;

/// <summary>
/// A sever host key verifier that honors the <c>StrictHostKeyChecking</c> and
/// <c>UserKnownHostsFile</c> values from the ssh configuration.
/// </summary>
/// <seealso href="http://man.openbsd.org/OpenBSD-current/man5/ssh_config.5"/>
/// <remarks>
/// <para>
/// The verifier can be given default known_hosts files in the constructor, which
/// will be used if the ssh config does not specify a <c>UserKnownHostsFile</c>.
/// If the ssh config does set <c>UserKnownHostsFile</c>, the verifier
/// uses the given files in the order given. Non-existing or unreadable files are
/// ignored.
/// </para><para>
/// <c>StrictHostKeyChecking</c> accepts the following values:
///
/// ask
/// Ask the user whether new or changed keys shall be accepted and be added
/// to the known_hosts file.
/// yes/true
/// Accept only keys listed in the known_hosts file.
/// no/false
/// Silently accept all new or changed keys, add new keys to the known_hosts
/// file.
/// accept-new
/// Silently accept keys for new hosts and add them to the known_hosts
/// file.
///
/// </para><para>
/// If <c>StrictHostKeyChecking</c> is not set, or set to any other value, the
/// default value ask is active.
/// </para><para>
/// This implementation relies on the <see cref="IClientSession"/> being a
/// <see cref="JGitClientSession"/>. By default Apache MINA sshd does not forward the
/// config file host entry to the session, so it would be unknown here which
/// entry it was and what setting of <c>StrictHostKeyChecking</c> should be
/// used. If used with some other session type, the implementation assumes
/// "ask".
/// </para><para>
/// Asking the user is done via a <see cref="CredentialsProvider"/> obtained from the
/// session. If none is set, the implementation falls back to strict host key
/// checking ("yes").
/// </para><para>
/// Note that adding a key to the known hosts file may create the file. You can
/// specify in the constructor whether the user shall be asked about that, too.
/// If the user declines updating the file, but the key was otherwise
/// accepted (user confirmed for "ask", or "no" or "accept-new" are
/// active), the key is accepted for this session only.
/// </para><para>
/// If several known hosts files are specified, a new key is always added to the
/// first file (even if it doesn't exist yet; see the note about file creation
/// above).</para>
/// </remarks>
public class OpenSshServerKeyDatabase : IServerKeyDatabase {
	// TODO: GlobalKnownHostsFile? May need some kind of LRU caching; these
	// files may be large!
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(OpenSshServerKeyDatabase));

	/// <summary>Can be used to mark revoked known host lines.</summary>
	[Sharpen.JavaName("MARKER_REVOKED")] private const string MarkerRevoked = "revoked";

	//$NON-NLS-1$
	/// <summary>Marks CA keys used for SSH certificates.</summary>
	[Sharpen.JavaName("MARKER_CA")] private const string MarkerCa = "cert-authority";

	//$NON-NLS-1$
	private readonly bool askAboutNewFile;

	private readonly Map<Path, OpenSshServerKeyDatabase.HostKeyFile> knownHostsFiles = new ConcurrentHashMap<Path, OpenSshServerKeyDatabase.HostKeyFile>();

	private readonly List<OpenSshServerKeyDatabase.HostKeyFile> defaultFiles = new ArrayList<OpenSshServerKeyDatabase.HostKeyFile>();

	private Random prng;

	/// <summary>Creates a new <see cref="OpenSshServerKeyDatabase"/>.</summary>
	/// <param name="askAboutNewFile">
	/// whether to ask the user, if possible, about creating a new
	///            non-existing known_hosts file
	/// </param>
	/// <param name="defaultFiles">
	/// typically ~/.ssh/known_hosts and ~/.ssh/known_hosts2. May be
	///            empty or <c>null</c>, in which case no default files are
	///            installed. The files need not exist.
	/// </param>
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

	private List<OpenSshServerKeyDatabase.HostKeyFile> GetFilesToUse(IServerKeyDatabase.IConfiguration config) {
		List<OpenSshServerKeyDatabase.HostKeyFile> filesToUse = defaultFiles;
		List<OpenSshServerKeyDatabase.HostKeyFile> userFiles = AddUserHostKeyFiles(config.UserKnownHostsFiles);
		if (!userFiles.IsEmpty()) {
			filesToUse = userFiles;
		}
		return filesToUse;
	}

	public virtual List<PublicKey> Lookup(string connectAddress, InetSocketAddress remoteAddress, IServerKeyDatabase.IConfiguration config) {
		List<OpenSshServerKeyDatabase.HostKeyFile> filesToUse = GetFilesToUse(config);
		List<PublicKey> result = new ArrayList<PublicKey>();
		Collection<SshdSocketAddress> candidates = GetCandidates(connectAddress, remoteAddress);
		foreach (OpenSshServerKeyDatabase.HostKeyFile file in filesToUse) {
			foreach (KnownHostsServerKeyVerifier.HostEntryPair current in file.Get()) {
				KnownHostEntry entry = current.HostEntry;
				if (current.ServerKey is UnsupportedSshPublicKey) {
					continue;
				}
				if (!IsRevoked(entry) && !IsCertificateAuthority(entry)) {
					foreach (SshdSocketAddress host in candidates) {
						if (entry.IsHostMatch(host.HostName, host.Port)) {
							result.Add(current.ServerKey);
							break;
						}
					}
				}
			}
		}
		return result;
	}

	public virtual bool Accept(string connectAddress, InetSocketAddress remoteAddress, PublicKey serverKey, IServerKeyDatabase.IConfiguration config, CredentialsProvider provider) {
		List<OpenSshServerKeyDatabase.HostKeyFile> filesToUse = GetFilesToUse(config);
		OpenSshServerKeyDatabase.AskUser ask = new OpenSshServerKeyDatabase.AskUser(config, provider);
		Collection<SshdSocketAddress> candidates = GetCandidates(connectAddress, remoteAddress);
		if (AcceptKey(remoteAddress, candidates, serverKey, filesToUse, config, ask)) {
			if (serverKey is IOpenSshCertificate certificate) {
				if (IsRevoked(remoteAddress, candidates, filesToUse, certificate.CertPubKey, ask)) {
					return false;
				}
			}
			return true;
		}
		return false;
	}

	private bool AcceptKey(InetSocketAddress remoteAddress, Collection<SshdSocketAddress> candidates, PublicKey serverKey, List<OpenSshServerKeyDatabase.HostKeyFile> filesToUse, IServerKeyDatabase.IConfiguration config, OpenSshServerKeyDatabase.AskUser ask) {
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
				ask.RevokedKey(remoteAddress, serverKey, file.Path);
				return false;
			}
			if (modified[0] != lastModified) {
				// Remember the file in which we might need to update the
				// entry
				path = file.Path;
			}
		}
		if (serverKey is IOpenSshCertificate) {
			return false;
		}
		if (modified[0] != null) {
			// We found an entry, but with a different key.
			OpenSshServerKeyDatabase.AskUser.ModifiedKeyHandling toDo = ask.AcceptModifiedServerKey(remoteAddress, modified[0].ServerKey, serverKey, path);
			if (toDo == OpenSshServerKeyDatabase.AskUser.ModifiedKeyHandling.AllowAndStore) {
				if (modified[0].ServerKey is UnsupportedSshPublicKey) {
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
						Log.Warn(MessageFormat.Format(SshdText.Get().knownHostsCouldNotUpdate, path));
					}
				}
			}
			if (toDo == OpenSshServerKeyDatabase.AskUser.ModifiedKeyHandling.Deny) {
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
		return MarkerRevoked.Equals(entry.Marker);
	}

	private static bool IsCertificateAuthority(KnownHostEntry entry) {
		return MarkerCa.Equals(entry.Marker);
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
				ask.RevokedKey(remoteAddress, serverKey, file.Path);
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
			modifiedKeyType = modified[0].HostEntry.KeyEntry.KeyType;
		}
		if (serverKey is IOpenSshCertificate) {
			keyToCheck = ((IOpenSshCertificate)serverKey).CaPubKey;
			isCert = true;
		}
		foreach (KnownHostsServerKeyVerifier.HostEntryPair current in entries) {
			KnownHostEntry entry = current.HostEntry;
			if (candidates.Stream().AnyMatch(new PredicateLambda<SshdSocketAddress>((host) => entry.IsHostMatch(host.HostName, host.Port)))) {
				bool revoked = IsRevoked(entry);
				bool haveCert = IsCertificateAuthority(entry);
				if (KeyUtils.CompareKeys(keyToCheck, current.ServerKey)) {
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
						modifiedKeyType = entry.KeyEntry.KeyType;
					}
					else if (!keyType.Equals(modifiedKeyType)) {
						string thisKeyType = entry.KeyEntry.KeyType;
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
				Log.Warn(MessageFormat.Format(SshdText.Get().knownHostsInvalidPath, name));
			}
		}
		return userFiles;
	}

	private void AddKeyToFile(OpenSshServerKeyDatabase.HostKeyFile file, Collection<SshdSocketAddress> candidates, PublicKey serverKey, OpenSshServerKeyDatabase.AskUser ask, IServerKeyDatabase.IConfiguration config) {
		Path path = file.Path;
		try {
			if (Files.Exists(path) || !askAboutNewFile || ask.CreateNewFile(path)) {
				UpdateKnownHostsFile(candidates, serverKey, path, config);
				file.ResetReloadAttributes();
			}
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			Log.Warn(MessageFormat.Format(SshdText.Get().knownHostsCouldNotUpdate, path), e);
		}
	}

	private void UpdateKnownHostsFile(Collection<SshdSocketAddress> candidates, PublicKey serverKey, Path path, IServerKeyDatabase.IConfiguration config) {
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
			Log.Warn(MessageFormat.Format(SshdText.Get().knownHostsFileLockedUpdate, path));
		}
	}

	private void UpdateModifiedServerKey(PublicKey serverKey, KnownHostsServerKeyVerifier.HostEntryPair entry, Path path) {
		KnownHostEntry hostEntry = entry.HostEntry;
		string oldLine = hostEntry.ConfigLine;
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
			Log.Warn(MessageFormat.Format(SshdText.Get().knownHostsFileLockedUpdate, path));
		}
	}

	internal class AskUser {
		public class ModifiedKeyHandling : Sharpen.Enum {
			[Sharpen.JavaName("DENY")] public static readonly ModifiedKeyHandling Deny = (ModifiedKeyHandling)new ModifiedKeyHandling().Init("DENY", 0);

			[Sharpen.JavaName("ALLOW")] public static readonly ModifiedKeyHandling Allow = (ModifiedKeyHandling)new ModifiedKeyHandling().Init("ALLOW", 1);

			[Sharpen.JavaName("ALLOW_AND_STORE")] public static readonly ModifiedKeyHandling AllowAndStore = (ModifiedKeyHandling)new ModifiedKeyHandling().Init("ALLOW_AND_STORE", 2);

			private static readonly ModifiedKeyHandling[] values_ = { Deny, Allow, AllowAndStore };

			public static ModifiedKeyHandling[] Values() {
				return (ModifiedKeyHandling[])values_.Clone();
			}

			public static ModifiedKeyHandling ValueOf(string name) {
				return (ModifiedKeyHandling)Sharpen.Enum.ValueOf(typeof(ModifiedKeyHandling), name);
			}
		}

		internal class Check : Sharpen.Enum {
			[Sharpen.JavaName("ASK")] public static readonly Check Ask = (Check)new Check().Init("ASK", 0);

			[Sharpen.JavaName("DENY")] public static readonly Check Deny = (Check)new Check().Init("DENY", 1);

			[Sharpen.JavaName("ALLOW")] public static readonly Check Allow = (Check)new Check().Init("ALLOW", 2);

			private static readonly Check[] values_ = { Ask, Deny, Allow };

			public static Check[] Values() {
				return (Check[])values_.Clone();
			}

			public static Check ValueOf(string name) {
				return (Check)Sharpen.Enum.ValueOf(typeof(Check), name);
			}
		}

		internal readonly IServerKeyDatabase.IConfiguration config;

		internal readonly CredentialsProvider provider;

		public AskUser(IServerKeyDatabase.IConfiguration config, CredentialsProvider provider) {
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
				return provider.Get(uri, items) && answer.Value;
			}
			return provider.Get(uri, items);
		}

		internal OpenSshServerKeyDatabase.AskUser.Check CheckMode(SocketAddress remoteAddress, bool changed) {
			if (!(remoteAddress is InetSocketAddress)) {
				return OpenSshServerKeyDatabase.AskUser.Check.Deny;
			}
			switch (config.GetStrictHostKeyChecking().Ordinal()) {
			case 1 /* REQUIRE_MATCH */:
				return OpenSshServerKeyDatabase.AskUser.Check.Deny;
			case 2 /* ACCEPT_ANY */:
				return OpenSshServerKeyDatabase.AskUser.Check.Allow;
			case 3 /* ACCEPT_NEW */:
				return changed ? OpenSshServerKeyDatabase.AskUser.Check.Deny : OpenSshServerKeyDatabase.AskUser.Check.Allow;
			default:
				return provider == null ? OpenSshServerKeyDatabase.AskUser.Check.Deny : OpenSshServerKeyDatabase.AskUser.Check.Ask;
			}
		}

		public virtual void RevokedKey(SocketAddress remoteAddress, PublicKey serverKey, Path path) {
			if (provider == null) {
				return;
			}
			InetSocketAddress remote = (InetSocketAddress)remoteAddress;
			bool isCert = serverKey is IOpenSshCertificate;
			PublicKey keyToReport = isCert ? ((IOpenSshCertificate)serverKey).CaPubKey : serverKey;
			URIish uri = JGitUserInteraction.ToURI(config.Username, remote);
			string sha256 = KeyUtils.GetFingerPrint(BuiltinDigests.sha256, keyToReport);
			string md5 = KeyUtils.GetFingerPrint(BuiltinDigests.md5, keyToReport);
			string keyAlgorithm = keyToReport.GetAlgorithm();
			string msg = isCert ? SshdText.Get().knownHostsRevokedCertificateMsg : SshdText.Get().knownHostsRevokedKeyMsg;
			DoAskUser(provider, uri, null, MessageFormat.Format(msg, remote.GetHostString(), path), MessageFormat.Format(SshdText.Get().knownHostsKeyFingerprints, keyAlgorithm), md5, sha256);
		}

		public virtual bool AcceptUnknownKey(SocketAddress remoteAddress, PublicKey serverKey) {
			OpenSshServerKeyDatabase.AskUser.Check check = CheckMode(remoteAddress, false);
			if (check != OpenSshServerKeyDatabase.AskUser.Check.Ask) {
				return check == OpenSshServerKeyDatabase.AskUser.Check.Allow;
			}
			InetSocketAddress remote = (InetSocketAddress)remoteAddress;
			// Ask the user
			string sha256 = KeyUtils.GetFingerPrint(BuiltinDigests.sha256, serverKey);
			string md5 = KeyUtils.GetFingerPrint(BuiltinDigests.md5, serverKey);
			string keyAlgorithm = serverKey.GetAlgorithm();
			string remoteHost = remote.GetHostString();
			URIish uri = JGitUserInteraction.ToURI(config.Username, remote);
			string prompt = SshdText.Get().knownHostsUnknownKeyPrompt;
			return DoAskUser(provider, uri, prompt, MessageFormat.Format(SshdText.Get().knownHostsUnknownKeyMsg, remoteHost), MessageFormat.Format(SshdText.Get().knownHostsKeyFingerprints, keyAlgorithm), md5, sha256);
		}

		public virtual OpenSshServerKeyDatabase.AskUser.ModifiedKeyHandling AcceptModifiedServerKey(InetSocketAddress remoteAddress, PublicKey expected, PublicKey actual, Path path) {
			OpenSshServerKeyDatabase.AskUser.Check check = CheckMode(remoteAddress, true);
			if (check == OpenSshServerKeyDatabase.AskUser.Check.Allow) {
				// Never auto-store on CHECK.ALLOW
				return OpenSshServerKeyDatabase.AskUser.ModifiedKeyHandling.Allow;
			}
			string keyAlgorithm = actual.GetAlgorithm();
			string remoteHost = remoteAddress.GetHostString();
			URIish uri = JGitUserInteraction.ToURI(config.Username, remoteAddress);
			List<string> messages = new ArrayList<string>();
			string warning = MessageFormat.Format(SshdText.Get().knownHostsModifiedKeyWarning, keyAlgorithm, expected.GetAlgorithm(), remoteHost, KeyUtils.GetFingerPrint(BuiltinDigests.md5, expected), KeyUtils.GetFingerPrint(BuiltinDigests.sha256, expected), KeyUtils.GetFingerPrint(BuiltinDigests.md5, actual), KeyUtils.GetFingerPrint(BuiltinDigests.sha256, actual));
			messages.AddAll(Arrays.AsList<string>(warning.SplitRegex("\n")));
			//$NON-NLS-1$
			if (check == OpenSshServerKeyDatabase.AskUser.Check.Deny) {
				if (provider != null) {
					messages.Add(MessageFormat.Format(SshdText.Get().knownHostsModifiedKeyDenyMsg, path));
					DoAskUser(provider, uri, null, messages.ToArray<string>(new string[0]));
				}
				return OpenSshServerKeyDatabase.AskUser.ModifiedKeyHandling.Deny;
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
			if (provider.Get(uri, items) && proceed.Value) {
				return store.Value ? OpenSshServerKeyDatabase.AskUser.ModifiedKeyHandling.AllowAndStore : OpenSshServerKeyDatabase.AskUser.ModifiedKeyHandling.Allow;
			}
			return OpenSshServerKeyDatabase.AskUser.ModifiedKeyHandling.Deny;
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

		public HostKeyFile(global::Sharpen.Path path) : base(path) {
		}

		public virtual List<KnownHostsServerKeyVerifier.HostEntryPair> Get() {
			global::Sharpen.Path path = Path;
			lock (this) {
				try {
					if (CheckReloadRequired()) {
						entries = Reload(Path);
					}
				}
				catch (System.IO.IOException e) {
					Log.Warn(MessageFormat.Format(SshdText.Get().knownHostsFileReadFailed, path));
				}
				return Collections.UnmodifiableList<KnownHostsServerKeyVerifier.HostEntryPair>(entries);
			}
		}

		internal List<KnownHostsServerKeyVerifier.HostEntryPair> Reload(global::Sharpen.Path path) {
			try {
				List<KnownHostEntry> rawEntries = KnownHostEntryReader.ReadFromFile(path);
				UpdateReloadAttributes();
				if (rawEntries == null || rawEntries.IsEmpty()) {
					return Collections.EmptyList<KnownHostsServerKeyVerifier.HostEntryPair>();
				}
				List<KnownHostsServerKeyVerifier.HostEntryPair> newEntries = new ArrayList<KnownHostsServerKeyVerifier.HostEntryPair>();
				foreach (KnownHostEntry entry in rawEntries) {
					AuthorizedKeyEntry keyPart = entry.KeyEntry;
					if (keyPart == null) {
						continue;
					}
					try {
						PublicKey serverKey = keyPart.ResolvePublicKey(null, IPublicKeyEntryResolver.Unsupported);
						if (serverKey == null) {
							Log.Warn(MessageFormat.Format(SshdText.Get().knownHostsUnknownKeyType, path, entry.ConfigLine));
						}
						else {
							newEntries.Add(new KnownHostsServerKeyVerifier.HostEntryPair(entry, serverKey));
						}
					}
					catch (GeneralSecurityException e) {
						Log.Warn(MessageFormat.Format(SshdText.Get().knownHostsInvalidLine, path, entry.ConfigLine));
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
		int port = SshConstants.DefaultPort;
		if (HostPatternsHolder.NonStandardPortPatternEnclosureStartDelim == address[0]) {
			int end = address.IndexOfOrdinal(HostPatternsHolder.NonStandardPortPatternEnclosureEndDelim);
			if (end <= 1) {
				return null;
				// Invalid
			}
			host = address.SubstringTo(1, end);
			if (end < address.Length - 1 && HostPatternsHolder.PortValueDelimiter == address[end + 1]) {
				port = ParsePort(address.Substring(end + 2));
			}
		}
		else {
			int i = address.LastIndexOfOrdinal(HostPatternsHolder.PortValueDelimiter);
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
		Collection<SshdSocketAddress> candidates = new TreeSet<SshdSocketAddress>(SshdSocketAddress.ByHostAndPort);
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

	private string CreateHostKeyLine(Collection<SshdSocketAddress> patterns, PublicKey key, IServerKeyDatabase.IConfiguration config) {
		StringBuilder result = new StringBuilder();
		Set<string> knownNames = new HashSet<string>();
		if (config.HashKnownHosts) {
			// SHA1 is the only algorithm for host name hashing known to OpenSSH
			// or to Apache MINA sshd.
			global::SshdSharp.Common.INamedFactory<IMac> digester = KnownHostDigest.Sha1;
			IMac mac = digester.Create();
			if (prng == null) {
				prng = new SecureRandom();
			}
			byte[] salt = new byte[mac.DefaultBlockSize];
			// For hashed hostnames, only one hashed pattern is allowed per
			// https://man.openbsd.org/sshd.8#SSH_KNOWN_HOSTS_FILE_FORMAT
			if (!patterns.IsEmpty()) {
				SshdSocketAddress address = patterns.Iterator().Next();
				prng.NextBytes(salt);
				KnownHostHashValue.Append<StringBuilder>(result, digester, salt, KnownHostHashValue.CalculateHashValue(address.HostName, address.Port, mac, salt));
			}
		}
		else {
			foreach (SshdSocketAddress address in patterns) {
				string tgt = address.HostName + ':' + address.Port;
				if (!knownNames.Add(tgt)) {
					continue;
				}
				if (result.Length() > 0) {
					result.Append(',');
				}
				KnownHostHashValue.AppendHostPattern<StringBuilder>(result, address.HostName, address.Port);
			}
		}
		result.Append(' ');
		PublicKeyEntry.AppendPublicKeyEntry<StringBuilder>(result, key);
		return result.ToString();
	}

	private string UpdateHostKeyLine(string line, PublicKey newKey) {
		// Replaces an existing public key by the new key
		int pos = line.IndexOfOrdinal(' ');
		if (pos > 0 && line[0] == KnownHostEntry.MarkerIndicator) {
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
