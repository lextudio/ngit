/*
 * Copyright (C) 2008, 2009 Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, 2022 Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using Hooks = NGit.Hooks.Hooks;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;
using NotSupportedException = NGit.Errors.NotSupportedException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using PrePushHook = NGit.Hooks.PrePushHook;
using Repository = NGit.Repository;
using TransportException = NGit.Errors.TransportException;

/// <summary>Connects two Git repositories together and copies objects between them.</summary>
/// <remarks>
/// <para>
/// A transport can be used for either fetching (copying objects into the
/// caller's repository from the remote repository) or pushing (copying objects
/// into the remote repository from the caller's repository). Each transport
/// implementation is responsible for the details associated with establishing
/// the network connection(s) necessary for the copy, as well as actually
/// shuffling data back and forth.
/// </para><para>
/// Transport instances and the connections they create are not thread-safe.
/// Callers must ensure a transport is accessed by only one thread at a time.</para>
/// </remarks>
public abstract class Transport : AutoCloseable {
	/// <summary>Type of operation a Transport is being opened for.</summary>
	public class Operation : Sharpen.Enum {
		/// <summary>Transport is to fetch objects locally.</summary>
		[Sharpen.JavaName("FETCH")] public static readonly Operation Fetch = (Operation)new Operation().Init("FETCH", 0);

		/// <summary>Transport is to push objects remotely.</summary>
		[Sharpen.JavaName("PUSH")] public static readonly Operation Push = (Operation)new Operation().Init("PUSH", 1);

		private static readonly Operation[] values_ = { Fetch, Push };

		public static Operation[] Values() {
			return (Operation[])values_.Clone();
		}

		public static Operation ValueOf(string name) {
			return (Operation)Sharpen.Enum.ValueOf(typeof(Operation), name);
		}
	}

	// Use weak references to enable unloading dynamically loaded protocols
	private static readonly List<WeakReference<TransportProtocol>> protocols;

	private static void RegisterByService() {
		ClassLoader ldr = Thread.CurrentThread().GetContextClassLoader();
		if (ldr == null) {
			ldr = (typeof(Transport)).GetClassLoader();
		}
		Enumeration<URL> catalogs = Catalogs(ldr);
		while (catalogs.HasMoreElements()) {
			Scan(ldr, catalogs.NextElement());
		}
	}

	private static Enumeration<URL> Catalogs(ClassLoader ldr) {
		try {
			string prefix = "META-INF/services/";
			//$NON-NLS-1$
			string name = prefix + (typeof(Transport)).GetName();
			return ldr.GetResources(name);
		}
		catch (System.IO.IOException err) {
			return Collections.EmptyEnumeration<URL>();
		}
	}

	private static void Scan(ClassLoader ldr, URL url) {
		try {
			using (BufferedReader br = new BufferedReader(new InputStreamReader(url.OpenStream(), StandardCharsets.UTF_8)))
			{
				string line;
				while ((line = br.ReadLine()) != null) {
					line = line.TrimAscii();
					if (line.Length == 0) {
						continue;
					}
					int comment = line.IndexOfOrdinal('#');
					if (comment == 0) {
						continue;
					}
					if (comment != -1) {
						line = line.SubstringTo(0, comment).TrimAscii();
					}
					Load(ldr, line);
				}
			}
		}
		catch (System.IO.IOException e) {
			// Ignore errors
		}
	}

	private static void Load(ClassLoader ldr, string cn) {
		System.Type clazz;
		try {
			clazz = Classes.ForName(cn, false, ldr);
		}
		catch (ClassNotFoundException notBuiltin) {
			// Doesn't exist, even though the service entry is present.
			//
			return;
		}
		foreach (Field f in clazz.GetDeclaredFields()) {
			if ((f.GetModifiers() & Modifier.STATIC) == Modifier.STATIC && (typeof(TransportProtocol)).IsAssignableFrom(f.GetType())) {
				TransportProtocol proto;
				try {
					proto = (TransportProtocol)f.Get(null);
				}
				catch (System.ArgumentException e) {
					// If we cannot access the field, don't.
					continue;
				}
				catch (IllegalAccessException e) {
					// If we cannot access the field, don't.
					continue;
				}
				if (proto != null) {
					Register(proto);
				}
			}
		}
	}

	/// <summary>Register a TransportProtocol instance for use during open.</summary>
	/// <param name="proto">the protocol definition. Must not be null.</param>
	/// <remarks>
	/// <para>
	/// Protocol definitions are held by WeakReference, allowing them to be
	/// garbage collected when the calling application drops all strongly held
	/// references to the TransportProtocol. Therefore applications should use a
	/// singleton pattern as described in
	/// <see cref="TransportProtocol"/>'s class
	/// documentation to ensure their protocol does not get disabled by garbage
	/// collection earlier than expected.
	/// </para><para>
	/// The new protocol is registered in front of all earlier protocols, giving
	/// it higher priority than the built-in protocol definitions.</para>
	/// </remarks>
	public static void Register(TransportProtocol proto) {
		protocols.Add(0, new WeakReference<TransportProtocol>(proto));
	}

	/// <summary>Unregister a TransportProtocol instance.</summary>
	/// <param name="proto">the exact object previously given to register.</param>
	/// <remarks>
	/// Unregistering a protocol usually isn't necessary, as protocols are held
	/// by weak references and will automatically clear when they are garbage
	/// collected by the JVM. Matching is handled by reference equality, so the
	/// exact reference given to <see cref="Transport.Register"/> must be
	/// used.
	/// </remarks>
	public static void Unregister(TransportProtocol proto) {
		foreach (WeakReference<TransportProtocol> @ref in protocols) {
			TransportProtocol refProto = @ref.Get();
			if (refProto == null || refProto == proto) {
				protocols.Remove(@ref);
			}
		}
	}

	/// <summary>Obtain a copy of the registered protocols.</summary>
	/// <returns>an immutable copy of the currently registered protocols.</returns>
	public static List<TransportProtocol> GetTransportProtocols() {
		int cnt = protocols.Size();
		List<TransportProtocol> res = new ArrayList<TransportProtocol>(cnt);
		foreach (WeakReference<TransportProtocol> @ref in protocols) {
			TransportProtocol proto = @ref.Get();
			if (proto != null) {
				res.Add(proto);
			}
			else {
				protocols.Remove(@ref);
			}
		}
		return Collections.UnmodifiableList<TransportProtocol>(res);
	}

	/// <summary>Open a new transport instance to connect two repositories.</summary>
	/// <param name="local">existing local repository.</param>
	/// <param name="remote">
	/// location of the remote repository - may be URI or remote
	///            configuration name.
	/// </param>
	/// <returns>
	/// the new transport instance. Never null. In case of multiple URIs
	///         in remote configuration, only the first is chosen.
	/// </returns>
	/// <exception cref="NotSupportedException">the protocol specified is not supported.</exception>
	/// <exception cref="TransportException">the transport cannot open this URI.</exception>
	/// <remarks>
	/// <para>
	/// This method assumes
	/// <see cref="Transport.Operation.Fetch"/>.</para><para>Throws <c>java.net.URISyntaxException</c> the location is not a remote defined in the configuration
	///             file and is not a well-formed URL.</para>
	/// </remarks>
	public static Transport Open(Repository local, string remote) {
		return Open(local, remote, Transport.Operation.Fetch);
	}

	/// <summary>Open a new transport instance to connect two repositories.</summary>
	/// <param name="local">existing local repository.</param>
	/// <param name="remote">
	/// location of the remote repository - may be URI or remote
	///            configuration name.
	/// </param>
	/// <param name="op">
	/// planned use of the returned Transport; the URI may differ
	///            based on the type of connection desired.
	/// </param>
	/// <returns>
	/// the new transport instance. Never null. In case of multiple URIs
	///         in remote configuration, only the first is chosen.
	/// </returns>
	/// <exception cref="NotSupportedException">the protocol specified is not supported.</exception>
	/// <exception cref="TransportException">the transport cannot open this URI.</exception>
	/// <remarks>
	/// Throws <c>java.net.URISyntaxException</c> the location is not a remote defined in the configuration
	///             file and is not a well-formed URL.
	/// </remarks>
	public static Transport Open(Repository local, string remote, Transport.Operation op) {
		if (local != null) {
			RemoteConfig cfg = new RemoteConfig(local.GetConfig(), remote);
			if (DoesNotExist(cfg)) {
				return Open(local, new URIish(remote), null);
			}
			return Open(local, cfg, op);
		}
		return Open(new URIish(remote));
	}

	/// <summary>Open new transport instances to connect two repositories.</summary>
	/// <param name="local">existing local repository.</param>
	/// <param name="remote">
	/// location of the remote repository - may be URI or remote
	///            configuration name.
	/// </param>
	/// <returns>
	/// the list of new transport instances for every URI in remote
	///         configuration.
	/// </returns>
	/// <exception cref="NotSupportedException">the protocol specified is not supported.</exception>
	/// <exception cref="TransportException">the transport cannot open this URI.</exception>
	/// <remarks>
	/// <para>
	/// This method assumes
	/// <see cref="Transport.Operation.Fetch"/>.</para><para>Throws <c>java.net.URISyntaxException</c> the location is not a remote defined in the configuration
	///             file and is not a well-formed URL.</para>
	/// </remarks>
	public static List<Transport> OpenAll(Repository local, string remote) {
		return OpenAll(local, remote, Transport.Operation.Fetch);
	}

	/// <summary>Open new transport instances to connect two repositories.</summary>
	/// <param name="local">existing local repository.</param>
	/// <param name="remote">
	/// location of the remote repository - may be URI or remote
	///            configuration name.
	/// </param>
	/// <param name="op">
	/// planned use of the returned Transport; the URI may differ
	///            based on the type of connection desired.
	/// </param>
	/// <returns>
	/// the list of new transport instances for every URI in remote
	///         configuration.
	/// </returns>
	/// <exception cref="NotSupportedException">the protocol specified is not supported.</exception>
	/// <exception cref="TransportException">the transport cannot open this URI.</exception>
	/// <remarks>
	/// Throws <c>java.net.URISyntaxException</c> the location is not a remote defined in the configuration
	///             file and is not a well-formed URL.
	/// </remarks>
	public static List<Transport> OpenAll(Repository local, string remote, Transport.Operation op) {
		RemoteConfig cfg = new RemoteConfig(local.GetConfig(), remote);
		if (DoesNotExist(cfg)) {
			ArrayList<Transport> transports = new ArrayList<Transport>(1);
			transports.Add(Open(local, new URIish(remote), null));
			return transports;
		}
		return OpenAll(local, cfg, op);
	}

	/// <summary>Open a new transport instance to connect two repositories.</summary>
	/// <param name="local">existing local repository.</param>
	/// <param name="cfg">
	/// configuration describing how to connect to the remote
	///            repository.
	/// </param>
	/// <returns>
	/// the new transport instance. Never null. In case of multiple URIs
	///         in remote configuration, only the first is chosen.
	/// </returns>
	/// <exception cref="NotSupportedException">the protocol specified is not supported.</exception>
	/// <exception cref="TransportException">the transport cannot open this URI.</exception>
	/// <exception cref="System.ArgumentException">
	/// if provided remote configuration doesn't have any URI
	///             associated.
	/// </exception>
	/// <remarks>
	/// This method assumes
	/// <see cref="Transport.Operation.Fetch"/>.
	/// </remarks>
	public static Transport Open(Repository local, RemoteConfig cfg) {
		return Open(local, cfg, Transport.Operation.Fetch);
	}

	/// <summary>Open a new transport instance to connect two repositories.</summary>
	/// <param name="local">existing local repository.</param>
	/// <param name="cfg">
	/// configuration describing how to connect to the remote
	///            repository.
	/// </param>
	/// <param name="op">
	/// planned use of the returned Transport; the URI may differ
	///            based on the type of connection desired.
	/// </param>
	/// <returns>
	/// the new transport instance. Never null. In case of multiple URIs
	///         in remote configuration, only the first is chosen.
	/// </returns>
	/// <exception cref="NotSupportedException">the protocol specified is not supported.</exception>
	/// <exception cref="TransportException">the transport cannot open this URI.</exception>
	/// <exception cref="System.ArgumentException">
	/// if provided remote configuration doesn't have any URI
	///             associated.
	/// </exception>
	public static Transport Open(Repository local, RemoteConfig cfg, Transport.Operation op) {
		List<URIish> uris = GetURIs(cfg, op);
		if (uris.IsEmpty()) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().remoteConfigHasNoURIAssociated, cfg.Name));
		}
		Transport tn = Open(local, uris.Get(0), cfg.Name);
		tn.ApplyConfig(cfg);
		return tn;
	}

	/// <summary>Open new transport instances to connect two repositories.</summary>
	/// <param name="local">existing local repository.</param>
	/// <param name="cfg">
	/// configuration describing how to connect to the remote
	///            repository.
	/// </param>
	/// <returns>
	/// the list of new transport instances for every URI in remote
	///         configuration.
	/// </returns>
	/// <exception cref="NotSupportedException">the protocol specified is not supported.</exception>
	/// <exception cref="TransportException">the transport cannot open this URI.</exception>
	/// <remarks>
	/// This method assumes
	/// <see cref="Transport.Operation.Fetch"/>.
	/// </remarks>
	public static List<Transport> OpenAll(Repository local, RemoteConfig cfg) {
		return OpenAll(local, cfg, Transport.Operation.Fetch);
	}

	/// <summary>Open new transport instances to connect two repositories.</summary>
	/// <param name="local">existing local repository.</param>
	/// <param name="cfg">
	/// configuration describing how to connect to the remote
	///            repository.
	/// </param>
	/// <param name="op">
	/// planned use of the returned Transport; the URI may differ
	///            based on the type of connection desired.
	/// </param>
	/// <returns>
	/// the list of new transport instances for every URI in remote
	///         configuration.
	/// </returns>
	/// <exception cref="NotSupportedException">the protocol specified is not supported.</exception>
	/// <exception cref="TransportException">the transport cannot open this URI.</exception>
	public static List<Transport> OpenAll(Repository local, RemoteConfig cfg, Transport.Operation op) {
		List<URIish> uris = GetURIs(cfg, op);
		List<Transport> transports = new ArrayList<Transport>(uris.Size());
		foreach (URIish uri in uris) {
			Transport tn = Open(local, uri, cfg.Name);
			tn.ApplyConfig(cfg);
			transports.Add(tn);
		}
		return transports;
	}

	private static List<URIish> GetURIs(RemoteConfig cfg, Transport.Operation op) {
		switch (op.Ordinal()) {
		case 0 /* FETCH */:
			return cfg.URIs;
		case 1 /* PUSH */:
			{
				List<URIish> uris = cfg.PushURIs;
				if (uris.IsEmpty()) {
					uris = cfg.URIs;
				}
				return uris;
			}
		default:
			throw new System.ArgumentException(op.ToString());
		}
	}

	private static bool DoesNotExist(RemoteConfig cfg) {
		return cfg.URIs.IsEmpty() && cfg.PushURIs.IsEmpty();
	}

	/// <summary>Open a new transport instance to connect two repositories.</summary>
	/// <param name="local">existing local repository.</param>
	/// <param name="uri">location of the remote repository.</param>
	/// <returns>the new transport instance. Never null.</returns>
	/// <exception cref="NotSupportedException">the protocol specified is not supported.</exception>
	/// <exception cref="TransportException">the transport cannot open this URI.</exception>
	public static Transport Open(Repository local, URIish uri) {
		return Open(local, uri, null);
	}

	/// <summary>Open a new transport instance to connect two repositories.</summary>
	/// <param name="local">existing local repository.</param>
	/// <param name="uri">location of the remote repository.</param>
	/// <param name="remoteName">
	/// name of the remote, if the remote as configured in
	///            <c>local</c>; otherwise null.
	/// </param>
	/// <returns>the new transport instance. Never null.</returns>
	/// <exception cref="NotSupportedException">the protocol specified is not supported.</exception>
	/// <exception cref="TransportException">the transport cannot open this URI.</exception>
	public static Transport Open(Repository local, URIish uri, string remoteName) {
		foreach (WeakReference<TransportProtocol> @ref in protocols) {
			TransportProtocol proto = @ref.Get();
			if (proto == null) {
				protocols.Remove(@ref);
				continue;
			}
			if (proto.CanHandle(uri, local, remoteName)) {
				Transport tn = proto.Open(uri, local, remoteName);
				tn.remoteName = remoteName;
				return tn;
			}
		}
		throw new NotSupportedException(MessageFormat.Format(JGitText.Get().URINotSupported, uri));
	}

	/// <summary>Open a new transport with no local repository.</summary>
	/// <param name="uri">a <see cref="URIish"/> object.</param>
	/// <returns>new Transport instance</returns>
	/// <exception cref="NotSupportedException">case that is not supported by JGit</exception>
	/// <exception cref="TransportException">if transport failed</exception>
	/// <remarks>
	/// Note that the resulting transport instance can not be used for fetching
	/// or pushing, but only for reading remote refs.
	/// </remarks>
	public static Transport Open(URIish uri) {
		foreach (WeakReference<TransportProtocol> @ref in protocols) {
			TransportProtocol proto = @ref.Get();
			if (proto == null) {
				protocols.Remove(@ref);
				continue;
			}
			if (proto.CanHandle(uri, null, null)) {
				return proto.Open(uri);
			}
		}
		throw new NotSupportedException(MessageFormat.Format(JGitText.Get().URINotSupported, uri));
	}

	/// <summary>
	/// Convert push remote refs update specification from
	/// <see cref="RefSpec"/> form to
	/// <see cref="RemoteRefUpdate"/>. Conversion expands
	/// wildcards by matching source part to local refs. expectedOldObjectId in
	/// RemoteRefUpdate is set when specified in leases. Tracking branch is
	/// configured if RefSpec destination matches source of any fetch ref spec
	/// for this transport remote configuration.
	/// </summary>
	/// <param name="db">local database.</param>
	/// <param name="specs">collection of RefSpec to convert.</param>
	/// <param name="leases">map from ref to lease (containing expected old object id)</param>
	/// <param name="fetchSpecs">
	/// fetch specifications used for finding localtracking refs. May
	///            be null or empty collection.
	/// </param>
	/// <returns>
	/// collection of set up
	///         <see cref="RemoteRefUpdate"/>.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// when problem occurred during conversion or specification set
	///             up: most probably, missing objects or refs.
	/// </exception>
	public static Collection<RemoteRefUpdate> FindRemoteRefUpdatesFor(Repository db, Collection<RefSpec> specs, Map<string, RefLeaseSpec> leases, Collection<RefSpec> fetchSpecs) {
		if (fetchSpecs == null) {
			fetchSpecs = Collections.EmptyList<RefSpec>();
		}
		List<RemoteRefUpdate> result = new ArrayList<RemoteRefUpdate>();
		Collection<RefSpec> procRefs = ExpandPushWildcardsFor(db, specs);
		foreach (RefSpec spec in procRefs) {
			if (spec.IsMatching) {
				result.Add(new RemoteRefUpdate(db, spec.IsForceUpdate, fetchSpecs));
				continue;
			}
			string srcSpec = spec.Source;
			IRef srcRef = db.FindRef(srcSpec);
			if (srcRef != null) {
				srcSpec = srcRef.Name;
			}
			string destSpec = spec.Destination;
			if (destSpec == null) {
				// No destination (no-colon in ref-spec), DWIMery assumes src
				//
				destSpec = srcSpec;
			}
			if (srcRef != null && !destSpec.StartsWithOrdinal(Constants.RRefs)) {
				// Assume the same kind of ref at the destination, e.g.
				// "refs/heads/foo:master", DWIMery assumes master is also
				// under "refs/heads/".
				//
				string n = srcRef.Name;
				int kindEnd = n.IndexOfOrdinal('/', Constants.RRefs.Length);
				destSpec = n.SubstringTo(0, kindEnd + 1) + destSpec;
			}
			bool forceUpdate = spec.IsForceUpdate;
			string localName = FindTrackingRefName(destSpec, fetchSpecs);
			RefLeaseSpec leaseSpec = leases.Get(destSpec);
			ObjectId expected = leaseSpec == null ? null : db.Resolve(leaseSpec.Expected);
			RemoteRefUpdate rru = new RemoteRefUpdate(db, srcSpec, destSpec, forceUpdate, localName, expected);
			result.Add(rru);
		}
		return result;
	}

	/// <summary>
	/// Convert push remote refs update specification from
	/// <see cref="RefSpec"/> form to
	/// <see cref="RemoteRefUpdate"/>. Conversion expands
	/// wildcards by matching source part to local refs. expectedOldObjectId in
	/// RemoteRefUpdate is always set as null. Tracking branch is configured if
	/// RefSpec destination matches source of any fetch ref spec for this
	/// transport remote configuration.
	/// </summary>
	/// <param name="db">local database.</param>
	/// <param name="specs">collection of RefSpec to convert.</param>
	/// <param name="fetchSpecs">
	/// fetch specifications used for finding localtracking refs. May
	///            be null or empty collection.
	/// </param>
	/// <returns>
	/// collection of set up
	///         <see cref="RemoteRefUpdate"/>.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// when problem occurred during conversion or specification set
	///             up: most probably, missing objects or refs.
	/// </exception>
	public static Collection<RemoteRefUpdate> FindRemoteRefUpdatesFor(Repository db, Collection<RefSpec> specs, Collection<RefSpec> fetchSpecs) {
		return FindRemoteRefUpdatesFor(db, specs, Collections.EmptyMap<string, RefLeaseSpec>(), fetchSpecs);
	}

	private static Collection<RefSpec> ExpandPushWildcardsFor(Repository db, Collection<RefSpec> specs) {
		Collection<RefSpec> procRefs = new LinkedHashSet<RefSpec>();
		List<IRef> localRefs = null;
		foreach (RefSpec spec in specs) {
			if (!spec.IsMatching && spec.IsWildcard()) {
				if (localRefs == null) {
					localRefs = db.RefDatabase.GetRefs();
				}
				foreach (IRef localRef in localRefs) {
					if (spec.MatchSource(localRef)) {
						procRefs.Add(spec.ExpandFromSource(localRef));
					}
				}
			}
			else {
				procRefs.Add(spec);
			}
		}
		return procRefs;
	}

	internal static string FindTrackingRefName(string remoteName, Collection<RefSpec> fetchSpecs) {
		// try to find matching tracking refs
		foreach (RefSpec fetchSpec in fetchSpecs) {
			if (fetchSpec.MatchSource(remoteName)) {
				if (fetchSpec.IsWildcard()) {
					return fetchSpec.ExpandFromSource(remoteName).Destination;
				}
				return fetchSpec.Destination;
			}
		}
		return null;
	}

	/// <summary>Default setting for <c>fetchThin</c> option.</summary>
	[Sharpen.JavaName("DEFAULT_FETCH_THIN")] public const bool DefaultFetchThin = true;

	/// <summary>Default setting for <c>pushThin</c> option.</summary>
	[Sharpen.JavaName("DEFAULT_PUSH_THIN")] public const bool DefaultPushThin = false;

	/// <summary>Default setting for <c>pushUseBitmaps</c> option.</summary>
	[Sharpen.JavaName("DEFAULT_PUSH_USE_BITMAPS")] public const bool DefaultPushUseBitmaps = true;

	/// <summary>
	/// Specification for fetch or push operations, to fetch or push all tags.
	/// Acts as --tags.
	/// </summary>
	[Sharpen.JavaName("REFSPEC_TAGS")] public static readonly RefSpec RefspecTags;

	//$NON-NLS-1$
	/// <summary>
	/// Specification for push operation, to push all refs under refs/heads. Acts
	/// as --all.
	/// </summary>
	[Sharpen.JavaName("REFSPEC_PUSH_ALL")] public static readonly RefSpec RefspecPushAll;

	//$NON-NLS-1$
	/// <summary>The repository this transport fetches into, or pushes out of.</summary>
	protected internal readonly Repository local;

	/// <summary>The URI used to create this transport.</summary>
	protected internal readonly URIish uri;

	/// <summary>Name of the upload pack program, if it must be executed.</summary>
	private string optionUploadPack = RemoteConfig.DefaultUploadPack;

	/// <summary>Specifications to apply during fetch.</summary>
	private List<RefSpec> fetch = Collections.EmptyList<RefSpec>();

	/// <summary>How <see cref="Transport.Fetch"/> should handle tags.</summary>
	/// <remarks>
	/// We default to <see cref="global::NGit.Transport.TagOpt.NoTags"/> so as to avoid fetching annotated
	/// tags during one-shot fetches used for later merges. This prevents
	/// dragging down tags from repositories that we do not have established
	/// tracking branches for. If we do not track the source repository, we most
	/// likely do not care about any tags it publishes.
	/// </remarks>
	private global::NGit.Transport.TagOpt tagopt = global::NGit.Transport.TagOpt.NoTags;

	/// <summary>Should fetch request thin-pack if remote repository can produce it.</summary>
	private bool fetchThin = DefaultFetchThin;

	/// <summary>Name of the receive pack program, if it must be executed.</summary>
	private string optionReceivePack = RemoteConfig.DefaultReceivePack;

	/// <summary>Specifications to apply during push.</summary>
	private List<RefSpec> push = Collections.EmptyList<RefSpec>();

	/// <summary>Should push produce thin-pack when sending objects to remote repository.</summary>
	private bool pushThin = DefaultPushThin;

	/// <summary>Should push be all-or-nothing atomic behavior?</summary>
	private bool pushAtomic;

	/// <summary>Should push use bitmaps?</summary>
	private bool pushUseBitmaps = DefaultPushUseBitmaps;

	/// <summary>Should push just check for operation result, not really push.</summary>
	private bool dryRun;

	/// <summary>Should an incoming (fetch) transfer validate objects?</summary>
	private global::NGit.ObjectChecker objectChecker;

	/// <summary>Should refs no longer on the source be pruned from the destination?</summary>
	private bool removeDeletedRefs;

	private global::NGit.Transport.FilterSpec filterSpec = global::NGit.Transport.FilterSpec.NoFilter;

	/// <summary>Timeout in seconds to wait before aborting an IO read or write.</summary>
	private int timeout;

	/// <summary>Pack configuration used by this transport to make pack file.</summary>
	private global::NGit.Storage.Pack.PackConfig packConfig;

	/// <summary>Assists with authentication the connection.</summary>
	private global::NGit.Transport.CredentialsProvider credentialsProvider;

	/// <summary>The option strings associated with the push operation.</summary>
	private List<string> pushOptions;

	private PrintStream hookOutRedirect;

	private PrintStream hookErrRedirect;

	private string remoteName;

	private int? depth;

	private Instant deepenSince;

	private List<string> deepenNots = new ArrayList<string>();

	internal TransferConfig.ProtocolVersion protocol;

	/// <summary>Create a new transport instance.</summary>
	/// <param name="local">
	/// the repository this instance will fetch into, or push out of.
	///            This must be the repository passed to
	///            <see cref="Transport.Open"/>.
	/// </param>
	/// <param name="uri">
	/// the URI used to access the remote repository. This must be the
	///            URI passed to <see cref="Transport.Open"/>.
	/// </param>
	protected internal Transport(Repository local, URIish uri) {
		TransferConfig tc = local.GetConfig().Get<TransferConfig>(TransferConfig.Key);
		this.local = local;
		this.uri = uri;
		this.protocol = tc.protocolVersion;
		this.objectChecker = tc.NewObjectChecker();
		this.credentialsProvider = global::NGit.Transport.CredentialsProvider.GetDefault();
	}

	/// <summary>Create a minimal transport instance not tied to a single repository.</summary>
	/// <param name="uri">a <see cref="URIish"/> object.</param>
	protected internal Transport(URIish uri) {
		this.uri = uri;
		this.local = null;
		this.objectChecker = new global::NGit.ObjectChecker();
		this.credentialsProvider = global::NGit.Transport.CredentialsProvider.GetDefault();
	}

	/// <summary>Get the URI this transport connects to.</summary>
	/// <value>the URI describing the location of the remote repository.</value>
	/// <remarks>Each transport instance connects to at most one URI at any point in time.</remarks>
	public virtual URIish URI => uri;

	/// <summary>Get the name of the remote executable providing upload-pack service.</summary>
	/// <value>typically "git-upload-pack".</value>
	public virtual string OptionUploadPack {
		get {
			return optionUploadPack;
		}
		set {
			if (value != null && value.Length > 0) {
				optionUploadPack = value;
			}
			else {
				optionUploadPack = RemoteConfig.DefaultUploadPack;
			}
		}
	}

	/// <summary>
	/// Sets a <c>PrintStream</c> a <see cref="PrePushHook"/> may write its stdout to.
	/// If not set, <c>System.out</c> will be used.
	/// </summary>
	/// <param name="redirect">
	/// <c>PrintStream</c> to use; if <c>null</c>,
	///            <c>System.out</c> will be used
	/// </param>
	public virtual void SetHookOutputStream(PrintStream redirect) {
		hookOutRedirect = redirect;
	}

	/// <summary>
	/// Sets a <c>PrintStream</c> a <see cref="PrePushHook"/> may write its stderr to.
	/// If not set, <c>System.err</c> will be used.
	/// </summary>
	/// <param name="redirect">
	/// <c>PrintStream</c> to use; if <c>null</c>,
	///            <c>System.err</c> will be used
	/// </param>
	public virtual void SetHookErrorStream(PrintStream redirect) {
		hookErrRedirect = redirect;
	}

	/// <summary>Get the description of how annotated tags should be treated during fetch.</summary>
	/// <value>option indicating the behavior of annotated tags in fetch.</value>
	public virtual global::NGit.Transport.TagOpt TagOpt {
		get {
			return tagopt;
		}
		set {
			tagopt = value != null ? value : global::NGit.Transport.TagOpt.AutoFollow;
		}
	}

	/// <summary>Default setting is: <see cref="Transport.DefaultFetchThin"/></summary>
	/// <value>
	/// true if fetch should request thin-pack when possible; false
	///         otherwise
	/// </value>
	/// <seealso cref="IPackTransport"/>
	public virtual bool FetchThin {
		get {
			return fetchThin;
		}
		set {
			this.fetchThin = value;
		}
	}

	/// <summary>Whether fetch will verify if received objects are formatted correctly.</summary>
	/// <value>
	/// true if fetch will verify received objects are formatted
	///         correctly. Validating objects requires more CPU time on the
	///         client side of the connection.
	/// </value>
	public virtual bool CheckFetchedObjects {
		get {
			return ObjectChecker != null;
		}
		set {
			if (value && objectChecker == null) {
				ObjectChecker = new global::NGit.ObjectChecker();
			}
			else if (!value && objectChecker != null) {
				ObjectChecker = null;
			}
		}
	}

	/// <summary>Get configured object checker for received objects</summary>
	/// <value>configured object checker for received objects, or null.</value>
	public virtual global::NGit.ObjectChecker ObjectChecker {
		get {
			return objectChecker;
		}
		set {
			objectChecker = value;
		}
	}

	/// <summary>
	/// Default setting is:
	/// <see cref="RemoteConfig.DefaultReceivePack"/>
	/// </summary>
	/// <value>
	/// remote executable providing receive-pack service for pack
	///         transports.
	/// </value>
	/// <seealso cref="IPackTransport"/>
	public virtual string OptionReceivePack {
		get {
			return optionReceivePack;
		}
		set {
			if (value != null && value.Length > 0) {
				this.optionReceivePack = value;
			}
			else {
				this.optionReceivePack = RemoteConfig.DefaultReceivePack;
			}
		}
	}

	/// <summary>Default setting is: <c>#DEFAULT_PUSH_THIN</c></summary>
	/// <value>true if push should produce thin-pack in pack transports</value>
	/// <seealso cref="IPackTransport"/>
	public virtual bool IsPushThin {
		get {
			return pushThin;
		}
		set {
			this.pushThin = value;
		}
	}

	/// <summary>Default setting is false.</summary>
	/// <value>true if push requires all-or-nothing atomic behavior.</value>
	public virtual bool IsPushAtomic {
		get {
			return pushAtomic;
		}
		set {
			this.pushAtomic = value;
		}
	}

	/// <summary>Default setting is: <c>#DEFAULT_PUSH_USE_BITMAPS</c></summary>
	/// <value>true if push use bitmaps.</value>
	public virtual bool IsPushUseBitmaps {
		get {
			return pushUseBitmaps;
		}
		set {
			this.pushUseBitmaps = value;
		}
	}

	/// <summary>
	/// Whether destination refs should be removed if they no longer exist at the
	/// source repository.
	/// </summary>
	/// <value>
	/// true if destination refs should be removed if they no longer
	///         exist at the source repository.
	/// </value>
	public virtual bool RemoveDeletedRefs {
		get {
			return removeDeletedRefs;
		}
		set {
			removeDeletedRefs = value;
		}
	}

	/// <summary>Get filter spec</summary>
	/// <value>
	/// the last filter spec set with <see cref="Transport.FilterSpec"/>,
	///         or <see cref="global::NGit.Transport.FilterSpec.NoFilter"/> if it was never invoked.
	/// </value>
	public global::NGit.Transport.FilterSpec FilterSpec {
		get {
			return filterSpec;
		}
		set {
			filterSpec = Objects.RequireNonNull<global::NGit.Transport.FilterSpec>(value);
		}
	}

	/// <summary>Retrieves the depth for a shallow clone.</summary>
	/// <value>the depth, or <c>null</c> if none set</value>
	public int? Depth {
		get {
			return depth;
		}
		set {
			if (value != null && value.IntValue() < 1) {
				throw new System.ArgumentException(JGitText.Get().depthMustBeAt1);
			}
			this.depth = value;
		}
	}

	/// <summary>
	/// Limits fetching to the specified number of commits from the tip of each
	/// remote branch history.
	/// </summary>
	/// <param name="depth">the depth</param>
	public void SetDepth(int depth) {
		if (depth < 1) {
			throw new System.ArgumentException(JGitText.Get().depthMustBeAt1);
		}
		this.depth = Integer.ValueOf(depth);
	}

	/// <summary>Get deepen-since</summary>
	/// <value>the deepen-since for a shallow clone</value>
	public Instant DeepenSince {
		get {
			return deepenSince;
		}
		set {
			this.deepenSince = value;
		}
	}

	/// <summary>Get list of deepen-not</summary>
	/// <value>the list of deepen-not for a shallow clone</value>
	public List<string> DeepenNots {
		get {
			return deepenNots;
		}
		set {
			this.deepenNots = value;
		}
	}

	/// <summary>Apply provided remote configuration on this transport.</summary>
	/// <param name="cfg">configuration to apply on this transport.</param>
	public virtual void ApplyConfig(RemoteConfig cfg) {
		OptionUploadPack = cfg.UploadPack;
		OptionReceivePack = cfg.ReceivePack;
		TagOpt = cfg.TagOpt;
		fetch = cfg.FetchRefSpecs;
		push = cfg.PushRefSpecs;
		timeout = cfg.Timeout;
	}

	/// <summary>
	/// Whether push operation should just check for possible result and not
	/// really update remote refs
	/// </summary>
	/// <value>
	/// true if push operation should just check for possible result and
	///         not really update remote refs, false otherwise - when push should
	///         act normally.
	/// </value>
	public virtual bool IsDryRun {
		get {
			return dryRun;
		}
		set {
			this.dryRun = value;
		}
	}

	/// <summary>Get timeout (in seconds) before aborting an IO operation.</summary>
	/// <value>timeout (in seconds) before aborting an IO operation.</value>
	public virtual int Timeout {
		get {
			return timeout;
		}
		set {
			timeout = value;
		}
	}

	/// <summary>
	/// Get the configuration used by the pack generator to make packs.
	///
	/// If <see cref="Transport.PackConfig"/> was previously given null a new
	/// PackConfig is created on demand by this method using the source
	/// repository's settings.
	/// </summary>
	/// <value>the pack configuration. Never null.</value>
	public virtual global::NGit.Storage.Pack.PackConfig PackConfig {
		get {
			if (packConfig == null) {
				packConfig = new global::NGit.Storage.Pack.PackConfig(local);
			}
			return packConfig;
		}
		set {
			packConfig = value;
		}
	}

	/// <summary>The configured credentials provider.</summary>
	/// <value>
	/// the credentials provider, or null if no credentials provider is
	///         associated with this transport.
	/// </value>
	public virtual global::NGit.Transport.CredentialsProvider CredentialsProvider {
		get {
			return credentialsProvider;
		}
		set {
			this.credentialsProvider = value;
		}
	}

	/// <summary>Get the option strings associated with the push operation</summary>
	/// <value>the option strings associated with the push operation</value>
	public virtual List<string> PushOptions {
		get {
			return pushOptions;
		}
		set {
			this.pushOptions = value;
		}
	}

	/// <summary>Fetch objects and refs from the remote repository to the local one.</summary>
	/// <param name="monitor">
	/// progress monitor to inform the user about our processing
	///            activity. Must not be null. Use
	///            <see cref="NullProgressMonitor"/> if progress
	///            updates are not interesting or necessary.
	/// </param>
	/// <param name="toFetch">
	/// specification of refs to fetch locally. May be null or the
	///            empty collection to use the specifications from the
	///            RemoteConfig. May contains regular and negative
	///            <see cref="RefSpec"/>s. Source for each regular RefSpec can't
	///            be null.
	/// </param>
	/// <returns>information describing the tracking refs updated.</returns>
	/// <exception cref="NotSupportedException">
	/// this transport implementation does not support fetching
	///             objects.
	/// </exception>
	/// <exception cref="TransportException">
	/// the remote connection could not be established or object
	///             copying (if necessary) failed or update specification was
	///             incorrect.
	/// </exception>
	/// <remarks>
	/// This is a utility function providing standard fetch behavior. Local
	/// tracking refs associated with the remote repository are automatically
	/// updated if this transport was created from a
	/// <see cref="RemoteConfig"/> with fetch RefSpecs
	/// defined.
	/// </remarks>
	public virtual FetchResult Fetch(IProgressMonitor monitor, Collection<RefSpec> toFetch) {
		return Fetch(monitor, toFetch, null);
	}

	/// <summary>Fetch objects and refs from the remote repository to the local one.</summary>
	/// <param name="monitor">
	/// progress monitor to inform the user about our processing
	///            activity. Must not be null. Use
	///            <see cref="NullProgressMonitor"/> if progress
	///            updates are not interesting or necessary.
	/// </param>
	/// <param name="toFetch">
	/// specification of refs to fetch locally. May be null or the
	///            empty collection to use the specifications from the
	///            RemoteConfig. May contain regular and negative
	///            <see cref="RefSpec"/>s. Source for each regular RefSpec can't
	///            be null.
	/// </param>
	/// <param name="branch">
	/// the initial branch to check out when cloning the repository.
	///            Can be specified as ref name (<c>refs/heads/master</c>),
	///            branch name (<c>master</c>) or tag name
	///            (<c>v1.2.3</c>). The default is to use the branch
	///            pointed to by the cloned repository's HEAD and can be
	///            requested by passing <c>null</c> or <c>HEAD</c>.
	/// </param>
	/// <returns>information describing the tracking refs updated.</returns>
	/// <exception cref="NotSupportedException">
	/// this transport implementation does not support fetching
	///             objects.
	/// </exception>
	/// <exception cref="TransportException">
	/// the remote connection could not be established or object
	///             copying (if necessary) failed or update specification was
	///             incorrect.
	/// </exception>
	/// <remarks>
	/// This is a utility function providing standard fetch behavior. Local
	/// tracking refs associated with the remote repository are automatically
	/// updated if this transport was created from a
	/// <see cref="RemoteConfig"/> with fetch RefSpecs
	/// defined.
	/// </remarks>
	public virtual FetchResult Fetch(IProgressMonitor monitor, Collection<RefSpec> toFetch, string branch) {
		if (toFetch == null || toFetch.IsEmpty()) {
			// If the caller did not ask for anything use the defaults.
			//
			if (fetch.IsEmpty()) {
				throw new TransportException(JGitText.Get().nothingToFetch);
			}
			toFetch = fetch;
		}
		else if (!fetch.IsEmpty()) {
			// If the caller asked for something specific without giving
			// us the local tracking branch see if we can update any of
			// the local tracking branches without incurring additional
			// object transfer overheads.
			//
			Collection<RefSpec> tmp = new ArrayList<RefSpec>(toFetch);
			foreach (RefSpec requested in toFetch) {
				string reqSrc = requested.Source;
				foreach (RefSpec configured in fetch) {
					string cfgSrc = configured.Source;
					string cfgDst = configured.Destination;
					if (cfgSrc.Equals(reqSrc) && cfgDst != null) {
						tmp.Add(configured);
						break;
					}
				}
			}
			toFetch = tmp;
		}
		FetchResult result = new FetchResult();
		(new FetchProcess(this, toFetch)).Execute(monitor, result, branch);
		if (local.GetConfig().GetBoolean(ConfigConstants.ConfigFetchSection, ConfigConstants.ConfigKeyAutogc, true)) {
			local.AutoGC(monitor);
		}
		return result;
	}

	/// <summary>Push objects and refs from the local repository to the remote one.</summary>
	/// <seealso cref="RemoteRefUpdate"/>
	/// <param name="monitor">
	/// progress monitor to inform the user about our processing
	///            activity. Must not be null. Use
	///            <see cref="NullProgressMonitor"/> if progress
	///            updates are not interesting or necessary.
	/// </param>
	/// <param name="toPush">
	/// specification of refs to push. May be null or the empty
	///            collection to use the specifications from the RemoteConfig
	///            converted by <see cref="Transport.FindRemoteRefUpdatesFor"/>. No
	///            more than 1 RemoteRefUpdate with the same remoteName is
	///            allowed. These objects are modified during this call.
	/// </param>
	/// <param name="out">output stream to write messages to</param>
	/// <returns>
	/// information about results of remote refs updates, tracking refs
	///         updates and refs advertised by remote repository.
	/// </returns>
	/// <exception cref="NotSupportedException">
	/// this transport implementation does not support pushing
	///             objects.
	/// </exception>
	/// <exception cref="TransportException">
	/// the remote connection could not be established or object
	///             copying (if necessary) failed at I/O or protocol level or
	///             update specification was incorrect.
	/// </exception>
	/// <remarks>
	/// <para>
	/// This is a utility function providing standard push behavior. It updates
	/// remote refs and send there necessary objects according to remote ref
	/// update specification. After successful remote ref update, associated
	/// locally stored tracking branch is updated if set up accordingly. Detailed
	/// operation result is provided after execution.
	/// </para><para>
	/// For setting up remote ref update specification from ref spec, see helper
	/// method <see cref="Transport.FindRemoteRefUpdatesFor"/>, predefined refspecs
	/// (<see cref="Transport.RefspecTags"/>, <see cref="Transport.RefspecPushAll"/>) or consider using
	/// directly <see cref="RemoteRefUpdate"/> for more
	/// possibilities.
	/// </para><para>
	/// When <see cref="Transport.IsDryRun"/> is true, result of this operation is just
	/// estimation of real operation result, no real action is performed.</para>
	/// </remarks>
	public virtual PushResult Push(IProgressMonitor monitor, Collection<RemoteRefUpdate> toPush, OutputStream @out) {
		if (toPush == null || toPush.IsEmpty()) {
			// If the caller did not ask for anything use the defaults.
			try {
				toPush = FindRemoteRefUpdatesFor(push);
			}
			catch (System.IO.IOException e) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().problemWithResolvingPushRefSpecsLocally, e.Message), e);
			}
			if (toPush.IsEmpty()) {
				throw new TransportException(JGitText.Get().nothingToPush);
			}
		}
		PrePushHook prePush = null;
		if (local != null) {
			// Pushing will always have a local repository. But better safe than
			// sorry.
			prePush = Hooks.PrePush(local, hookOutRedirect, hookErrRedirect);
			prePush.SetRemoteLocation(uri.ToString());
			prePush.SetRemoteName(remoteName);
		}
		PushProcess pushProcess = new PushProcess(this, toPush, prePush, @out);
		return pushProcess.Execute(monitor);
	}

	/// <summary>Push objects and refs from the local repository to the remote one.</summary>
	/// <seealso cref="RemoteRefUpdate"/>
	/// <param name="monitor">
	/// progress monitor to inform the user about our processing
	///            activity. Must not be null. Use
	///            <see cref="NullProgressMonitor"/> if progress
	///            updates are not interesting or necessary.
	/// </param>
	/// <param name="toPush">
	/// specification of refs to push. May be null or the empty
	///            collection to use the specifications from the RemoteConfig
	///            converted by <see cref="Transport.FindRemoteRefUpdatesFor"/>. No
	///            more than 1 RemoteRefUpdate with the same remoteName is
	///            allowed. These objects are modified during this call.
	/// </param>
	/// <returns>
	/// information about results of remote refs updates, tracking refs
	///         updates and refs advertised by remote repository.
	/// </returns>
	/// <exception cref="NotSupportedException">
	/// this transport implementation does not support pushing
	///             objects.
	/// </exception>
	/// <exception cref="TransportException">
	/// the remote connection could not be established or object
	///             copying (if necessary) failed at I/O or protocol level or
	///             update specification was incorrect.
	/// </exception>
	/// <remarks>
	/// <para>
	/// This is a utility function providing standard push behavior. It updates
	/// remote refs and sends necessary objects according to remote ref update
	/// specification. After successful remote ref update, associated locally
	/// stored tracking branch is updated if set up accordingly. Detailed
	/// operation result is provided after execution.
	/// </para><para>
	/// For setting up remote ref update specification from ref spec, see helper
	/// method <see cref="Transport.FindRemoteRefUpdatesFor"/>, predefined refspecs
	/// (<see cref="Transport.RefspecTags"/>, <see cref="Transport.RefspecPushAll"/>) or consider using
	/// directly <see cref="RemoteRefUpdate"/> for more
	/// possibilities.
	/// </para><para>
	/// When <see cref="Transport.IsDryRun"/> is true, result of this operation is just
	/// estimation of real operation result, no real action is performed.</para>
	/// </remarks>
	public virtual PushResult Push(IProgressMonitor monitor, Collection<RemoteRefUpdate> toPush) {
		return Push(monitor, toPush, null);
	}

	/// <summary>
	/// Convert push remote refs update specification from
	/// <see cref="RefSpec"/> form to
	/// <see cref="RemoteRefUpdate"/>. Conversion expands
	/// wildcards by matching source part to local refs. expectedOldObjectId in
	/// RemoteRefUpdate is always set as null. Tracking branch is configured if
	/// RefSpec destination matches source of any fetch ref spec for this
	/// transport remote configuration.
	/// </summary>
	/// <param name="specs">collection of RefSpec to convert.</param>
	/// <returns>
	/// collection of set up
	///         <see cref="RemoteRefUpdate"/>.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// when problem occurred during conversion or specification set
	///             up: most probably, missing objects or refs.
	/// </exception>
	/// <remarks>
	/// Conversion is performed for context of this transport (database, fetch
	/// specifications).
	/// </remarks>
	public virtual Collection<RemoteRefUpdate> FindRemoteRefUpdatesFor(Collection<RefSpec> specs) {
		return FindRemoteRefUpdatesFor(local, specs, Collections.EmptyMap<string, RefLeaseSpec>(), fetch);
	}

	/// <summary>
	/// Convert push remote refs update specification from
	/// <see cref="RefSpec"/> form to
	/// <see cref="RemoteRefUpdate"/>. Conversion expands
	/// wildcards by matching source part to local refs. expectedOldObjectId in
	/// RemoteRefUpdate is set according to leases. Tracking branch is configured
	/// if RefSpec destination matches source of any fetch ref spec for this
	/// transport remote configuration.
	/// </summary>
	/// <param name="specs">collection of RefSpec to convert.</param>
	/// <param name="leases">map from ref to lease (containing expected old object id)</param>
	/// <returns>
	/// collection of set up
	///         <see cref="RemoteRefUpdate"/>.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// when problem occurred during conversion or specification set
	///             up: most probably, missing objects or refs.
	/// </exception>
	/// <remarks>
	/// Conversion is performed for context of this transport (database, fetch
	/// specifications).
	/// </remarks>
	public virtual Collection<RemoteRefUpdate> FindRemoteRefUpdatesFor(Collection<RefSpec> specs, Map<string, RefLeaseSpec> leases) {
		return FindRemoteRefUpdatesFor(local, specs, leases, fetch);
	}

	/// <summary>Begins a new connection for fetching from the remote repository.</summary>
	/// <returns>a fresh connection to fetch from the remote repository.</returns>
	/// <exception cref="NotSupportedException">the implementation does not support fetching.</exception>
	/// <exception cref="TransportException">the remote connection could not be established.</exception>
	/// <remarks>
	/// If the transport has no local repository, the fetch connection can only
	/// be used for reading remote refs.
	/// </remarks>
	public abstract IFetchConnection OpenFetch();

	/// <summary>Begins a new connection for fetching from the remote repository.</summary>
	/// <param name="refSpecs">
	/// that will be fetched via
	///            <see cref="IFetchConnection.Fetch"/> later
	/// </param>
	/// <param name="additionalPatterns">
	/// that will be set as ref prefixes if the server supports git
	///            protocol V2; <c>null</c> values are ignored
	/// </param>
	/// <returns>a fresh connection to fetch from the remote repository.</returns>
	/// <exception cref="NotSupportedException">the implementation does not support fetching.</exception>
	/// <exception cref="TransportException">the remote connection could not be established.</exception>
	/// <remarks>
	/// <para>
	/// If the transport has no local repository, the fetch connection can only
	/// be used for reading remote refs.
	/// </para>
	/// <para>
	/// If the server supports git protocol V2, the <see cref="RefSpec"/>s and the
	/// additional patterns, if any, are used to restrict the server's ref
	/// advertisement to matching refs only.
	/// </para>
	/// <para>
	/// Transports that want to support git protocol V2 must override
	/// this; the default implementation ignores its arguments and calls
	/// <see cref="Transport.OpenFetch"/>.
	/// </para>
	/// </remarks>
	public virtual IFetchConnection OpenFetch(Collection<RefSpec> refSpecs, params string[] additionalPatterns) {
		return OpenFetch();
	}

	/// <summary>Begins a new connection for pushing into the remote repository.</summary>
	/// <returns>a fresh connection to push into the remote repository.</returns>
	/// <exception cref="NotSupportedException">the implementation does not support pushing.</exception>
	/// <exception cref="TransportException">the remote connection could not be established</exception>
	public abstract IPushConnection OpenPush();

	/// <summary>Close any resources used by this transport.</summary>
	/// <remarks>
	/// <para>
	/// If the remote repository is contacted by a network socket this method
	/// must close that network socket, disconnecting the two peers. If the
	/// remote repository is actually local (same system) this method must close
	/// any open file handles used to read the "remote" repository.
	/// </para><para>
	/// <c>AutoClosable.close()</c> declares that it throws <see cref="System.Exception"/>.
	/// Implementers shouldn't throw checked exceptions. This override narrows
	/// the signature to prevent them from doing so.</para>
	/// </remarks>
	public abstract void Close();

	static Transport() {
		protocols = new CopyOnWriteArrayList<WeakReference<TransportProtocol>>();
		{
			// Registration goes backwards in order of priority.
			Register(TransportLocal.ProtoLocal);
			Register(TransportBundleFile.ProtoBundle);
			Register(TransportGitAnon.ProtoGit);
			Register(TransportSftp.ProtoSftp);
			Register(TransportHttp.ProtoFtp);
			Register(TransportHttp.ProtoHttp);
			Register(TransportGitSsh.ProtoSsh);
			RegisterByService();
		}
		RefspecTags = new RefSpec("refs/tags/*:refs/tags/*");
		RefspecPushAll = new RefSpec("refs/heads/*:refs/heads/*");
	}
}
