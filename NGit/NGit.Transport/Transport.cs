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
using JGitText = NGit.Internal.JGitText;
using NotSupportedException = NGit.Errors.NotSupportedException;
using ObjectChecker = NGit.ObjectChecker;
using ObjectId = NGit.ObjectId;
using PackConfig = NGit.Storage.Pack.PackConfig;
using PrePushHook = NGit.Hooks.PrePushHook;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using Repository = NGit.Repository;
using TransportException = NGit.Errors.TransportException;

/*
 * Connects two Git repositories together and copies objects between them.
 * <p>
 * A transport can be used for either fetching (copying objects into the
 * caller's repository from the remote repository) or pushing (copying objects
 * into the remote repository from the caller's repository). Each transport
 * implementation is responsible for the details associated with establishing
 * the network connection(s) necessary for the copy, as well as actually
 * shuffling data back and forth.
 * <p>
 * Transport instances and the connections they create are not thread-safe.
 * Callers must ensure a transport is accessed by only one thread at a time.
 */
public abstract class Transport : AutoCloseable {
	/* Type of operation a Transport is being opened for. */
	public class Operation : Sharpen.Enum {
		/* Transport is to fetch objects locally. */
		public static readonly Operation FETCH = (Operation)new Operation().Init("FETCH", 0);

		/* Transport is to push objects remotely. */
		public static readonly Operation PUSH = (Operation)new Operation().Init("PUSH", 1);

		private static readonly Operation[] values_ = { FETCH, PUSH };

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

	/*
	 * Register a TransportProtocol instance for use during open.
	 * <p>
	 * Protocol definitions are held by WeakReference, allowing them to be
	 * garbage collected when the calling application drops all strongly held
	 * references to the TransportProtocol. Therefore applications should use a
	 * singleton pattern as described in
	 * {@link org.eclipse.jgit.transport.TransportProtocol}'s class
	 * documentation to ensure their protocol does not get disabled by garbage
	 * collection earlier than expected.
	 * <p>
	 * The new protocol is registered in front of all earlier protocols, giving
	 * it higher priority than the built-in protocol definitions.
	 *
	 * @param proto
	 *            the protocol definition. Must not be null.
	 */
	public static void Register(TransportProtocol proto) {
		protocols.Add(0, new WeakReference<TransportProtocol>(proto));
	}

	/*
	 * Unregister a TransportProtocol instance.
	 * <p>
	 * Unregistering a protocol usually isn't necessary, as protocols are held
	 * by weak references and will automatically clear when they are garbage
	 * collected by the JVM. Matching is handled by reference equality, so the
	 * exact reference given to {@link #register(TransportProtocol)} must be
	 * used.
	 *
	 * @param proto
	 *            the exact object previously given to register.
	 */
	public static void Unregister(TransportProtocol proto) {
		foreach (WeakReference<TransportProtocol> @ref in protocols) {
			TransportProtocol refProto = @ref.Get();
			if (refProto == null || refProto == proto) {
				protocols.Remove(@ref);
			}
		}
	}

	/*
	 * Obtain a copy of the registered protocols.
	 *
	 * @return an immutable copy of the currently registered protocols.
	 */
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

	/*
	 * Open a new transport instance to connect two repositories.
	 * <p>
	 * This method assumes
	 * {@link org.eclipse.jgit.transport.Transport.Operation#FETCH}.
	 *
	 * @param local
	 *            existing local repository.
	 * @param remote
	 *            location of the remote repository - may be URI or remote
	 *            configuration name.
	 * @return the new transport instance. Never null. In case of multiple URIs
	 *         in remote configuration, only the first is chosen.
	 * @throws java.net.URISyntaxException
	 *             the location is not a remote defined in the configuration
	 *             file and is not a well-formed URL.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             the protocol specified is not supported.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the transport cannot open this URI.
	 */
	public static Transport Open(Repository local, string remote) {
		return Open(local, remote, Transport.Operation.FETCH);
	}

	/*
	 * Open a new transport instance to connect two repositories.
	 *
	 * @param local
	 *            existing local repository.
	 * @param remote
	 *            location of the remote repository - may be URI or remote
	 *            configuration name.
	 * @param op
	 *            planned use of the returned Transport; the URI may differ
	 *            based on the type of connection desired.
	 * @return the new transport instance. Never null. In case of multiple URIs
	 *         in remote configuration, only the first is chosen.
	 * @throws java.net.URISyntaxException
	 *             the location is not a remote defined in the configuration
	 *             file and is not a well-formed URL.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             the protocol specified is not supported.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the transport cannot open this URI.
	 */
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

	/*
	 * Open new transport instances to connect two repositories.
	 * <p>
	 * This method assumes
	 * {@link org.eclipse.jgit.transport.Transport.Operation#FETCH}.
	 *
	 * @param local
	 *            existing local repository.
	 * @param remote
	 *            location of the remote repository - may be URI or remote
	 *            configuration name.
	 * @return the list of new transport instances for every URI in remote
	 *         configuration.
	 * @throws java.net.URISyntaxException
	 *             the location is not a remote defined in the configuration
	 *             file and is not a well-formed URL.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             the protocol specified is not supported.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the transport cannot open this URI.
	 */
	public static List<Transport> OpenAll(Repository local, string remote) {
		return OpenAll(local, remote, Transport.Operation.FETCH);
	}

	/*
	 * Open new transport instances to connect two repositories.
	 *
	 * @param local
	 *            existing local repository.
	 * @param remote
	 *            location of the remote repository - may be URI or remote
	 *            configuration name.
	 * @param op
	 *            planned use of the returned Transport; the URI may differ
	 *            based on the type of connection desired.
	 * @return the list of new transport instances for every URI in remote
	 *         configuration.
	 * @throws java.net.URISyntaxException
	 *             the location is not a remote defined in the configuration
	 *             file and is not a well-formed URL.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             the protocol specified is not supported.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the transport cannot open this URI.
	 */
	public static List<Transport> OpenAll(Repository local, string remote, Transport.Operation op) {
		RemoteConfig cfg = new RemoteConfig(local.GetConfig(), remote);
		if (DoesNotExist(cfg)) {
			ArrayList<Transport> transports = new ArrayList<Transport>(1);
			transports.Add(Open(local, new URIish(remote), null));
			return transports;
		}
		return OpenAll(local, cfg, op);
	}

	/*
	 * Open a new transport instance to connect two repositories.
	 * <p>
	 * This method assumes
	 * {@link org.eclipse.jgit.transport.Transport.Operation#FETCH}.
	 *
	 * @param local
	 *            existing local repository.
	 * @param cfg
	 *            configuration describing how to connect to the remote
	 *            repository.
	 * @return the new transport instance. Never null. In case of multiple URIs
	 *         in remote configuration, only the first is chosen.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             the protocol specified is not supported.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the transport cannot open this URI.
	 * @throws java.lang.IllegalArgumentException
	 *             if provided remote configuration doesn't have any URI
	 *             associated.
	 */
	public static Transport Open(Repository local, RemoteConfig cfg) {
		return Open(local, cfg, Transport.Operation.FETCH);
	}

	/*
	 * Open a new transport instance to connect two repositories.
	 *
	 * @param local
	 *            existing local repository.
	 * @param cfg
	 *            configuration describing how to connect to the remote
	 *            repository.
	 * @param op
	 *            planned use of the returned Transport; the URI may differ
	 *            based on the type of connection desired.
	 * @return the new transport instance. Never null. In case of multiple URIs
	 *         in remote configuration, only the first is chosen.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             the protocol specified is not supported.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the transport cannot open this URI.
	 * @throws java.lang.IllegalArgumentException
	 *             if provided remote configuration doesn't have any URI
	 *             associated.
	 */
	public static Transport Open(Repository local, RemoteConfig cfg, Transport.Operation op) {
		List<URIish> uris = GetURIs(cfg, op);
		if (uris.IsEmpty()) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().remoteConfigHasNoURIAssociated, cfg.GetName()));
		}
		Transport tn = Open(local, uris.Get(0), cfg.GetName());
		tn.ApplyConfig(cfg);
		return tn;
	}

	/*
	 * Open new transport instances to connect two repositories.
	 * <p>
	 * This method assumes
	 * {@link org.eclipse.jgit.transport.Transport.Operation#FETCH}.
	 *
	 * @param local
	 *            existing local repository.
	 * @param cfg
	 *            configuration describing how to connect to the remote
	 *            repository.
	 * @return the list of new transport instances for every URI in remote
	 *         configuration.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             the protocol specified is not supported.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the transport cannot open this URI.
	 */
	public static List<Transport> OpenAll(Repository local, RemoteConfig cfg) {
		return OpenAll(local, cfg, Transport.Operation.FETCH);
	}

	/*
	 * Open new transport instances to connect two repositories.
	 *
	 * @param local
	 *            existing local repository.
	 * @param cfg
	 *            configuration describing how to connect to the remote
	 *            repository.
	 * @param op
	 *            planned use of the returned Transport; the URI may differ
	 *            based on the type of connection desired.
	 * @return the list of new transport instances for every URI in remote
	 *         configuration.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             the protocol specified is not supported.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the transport cannot open this URI.
	 */
	public static List<Transport> OpenAll(Repository local, RemoteConfig cfg, Transport.Operation op) {
		List<URIish> uris = GetURIs(cfg, op);
		List<Transport> transports = new ArrayList<Transport>(uris.Size());
		foreach (URIish uri in uris) {
			Transport tn = Open(local, uri, cfg.GetName());
			tn.ApplyConfig(cfg);
			transports.Add(tn);
		}
		return transports;
	}

	private static List<URIish> GetURIs(RemoteConfig cfg, Transport.Operation op) {
		switch (op.Ordinal()) {
		case 0 /* FETCH */:
			return cfg.GetURIs();
		case 1 /* PUSH */:
			{
				List<URIish> uris = cfg.GetPushURIs();
				if (uris.IsEmpty()) {
					uris = cfg.GetURIs();
				}
				return uris;
			}
		default:
			throw new System.ArgumentException(op.ToString());
		}
	}

	private static bool DoesNotExist(RemoteConfig cfg) {
		return cfg.GetURIs().IsEmpty() && cfg.GetPushURIs().IsEmpty();
	}

	/*
	 * Open a new transport instance to connect two repositories.
	 *
	 * @param local
	 *            existing local repository.
	 * @param uri
	 *            location of the remote repository.
	 * @return the new transport instance. Never null.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             the protocol specified is not supported.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the transport cannot open this URI.
	 */
	public static Transport Open(Repository local, URIish uri) {
		return Open(local, uri, null);
	}

	/*
	 * Open a new transport instance to connect two repositories.
	 *
	 * @param local
	 *            existing local repository.
	 * @param uri
	 *            location of the remote repository.
	 * @param remoteName
	 *            name of the remote, if the remote as configured in
	 *            {@code local}; otherwise null.
	 * @return the new transport instance. Never null.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             the protocol specified is not supported.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the transport cannot open this URI.
	 */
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

	/*
	 * Open a new transport with no local repository.
	 * <p>
	 * Note that the resulting transport instance can not be used for fetching
	 * or pushing, but only for reading remote refs.
	 *
	 * @param uri
	 *            a {@link org.eclipse.jgit.transport.URIish} object.
	 * @return new Transport instance
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             case that is not supported by JGit
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             if transport failed
	 */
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

	/*
	 * Convert push remote refs update specification from
	 * {@link org.eclipse.jgit.transport.RefSpec} form to
	 * {@link org.eclipse.jgit.transport.RemoteRefUpdate}. Conversion expands
	 * wildcards by matching source part to local refs. expectedOldObjectId in
	 * RemoteRefUpdate is set when specified in leases. Tracking branch is
	 * configured if RefSpec destination matches source of any fetch ref spec
	 * for this transport remote configuration.
	 *
	 * @param db
	 *            local database.
	 * @param specs
	 *            collection of RefSpec to convert.
	 * @param leases
	 *            map from ref to lease (containing expected old object id)
	 * @param fetchSpecs
	 *            fetch specifications used for finding localtracking refs. May
	 *            be null or empty collection.
	 * @return collection of set up
	 *         {@link org.eclipse.jgit.transport.RemoteRefUpdate}.
	 * @throws java.io.IOException
	 *             when problem occurred during conversion or specification set
	 *             up: most probably, missing objects or refs.
	 * @since 4.7
	 */
	public static Collection<RemoteRefUpdate> FindRemoteRefUpdatesFor(Repository db, Collection<RefSpec> specs, Map<string, RefLeaseSpec> leases, Collection<RefSpec> fetchSpecs) {
		if (fetchSpecs == null) {
			fetchSpecs = Collections.EmptyList<RefSpec>();
		}
		List<RemoteRefUpdate> result = new ArrayList<RemoteRefUpdate>();
		Collection<RefSpec> procRefs = ExpandPushWildcardsFor(db, specs);
		foreach (RefSpec spec in procRefs) {
			if (spec.IsMatching()) {
				result.Add(new RemoteRefUpdate(db, spec.IsForceUpdate(), fetchSpecs));
				continue;
			}
			string srcSpec = spec.GetSource();
			Ref srcRef = db.FindRef(srcSpec);
			if (srcRef != null) {
				srcSpec = srcRef.GetName();
			}
			string destSpec = spec.GetDestination();
			if (destSpec == null) {
				// No destination (no-colon in ref-spec), DWIMery assumes src
				//
				destSpec = srcSpec;
			}
			if (srcRef != null && !destSpec.StartsWithOrdinal(Constants.R_REFS)) {
				// Assume the same kind of ref at the destination, e.g.
				// "refs/heads/foo:master", DWIMery assumes master is also
				// under "refs/heads/".
				//
				string n = srcRef.GetName();
				int kindEnd = n.IndexOfOrdinal('/', Constants.R_REFS.Length);
				destSpec = n.SubstringTo(0, kindEnd + 1) + destSpec;
			}
			bool forceUpdate = spec.IsForceUpdate();
			string localName = FindTrackingRefName(destSpec, fetchSpecs);
			RefLeaseSpec leaseSpec = leases.Get(destSpec);
			ObjectId expected = leaseSpec == null ? null : db.Resolve(leaseSpec.GetExpected());
			RemoteRefUpdate rru = new RemoteRefUpdate(db, srcSpec, destSpec, forceUpdate, localName, expected);
			result.Add(rru);
		}
		return result;
	}

	/*
	 * Convert push remote refs update specification from
	 * {@link org.eclipse.jgit.transport.RefSpec} form to
	 * {@link org.eclipse.jgit.transport.RemoteRefUpdate}. Conversion expands
	 * wildcards by matching source part to local refs. expectedOldObjectId in
	 * RemoteRefUpdate is always set as null. Tracking branch is configured if
	 * RefSpec destination matches source of any fetch ref spec for this
	 * transport remote configuration.
	 *
	 * @param db
	 *            local database.
	 * @param specs
	 *            collection of RefSpec to convert.
	 * @param fetchSpecs
	 *            fetch specifications used for finding localtracking refs. May
	 *            be null or empty collection.
	 * @return collection of set up
	 *         {@link org.eclipse.jgit.transport.RemoteRefUpdate}.
	 * @throws java.io.IOException
	 *             when problem occurred during conversion or specification set
	 *             up: most probably, missing objects or refs.
	 */
	public static Collection<RemoteRefUpdate> FindRemoteRefUpdatesFor(Repository db, Collection<RefSpec> specs, Collection<RefSpec> fetchSpecs) {
		return FindRemoteRefUpdatesFor(db, specs, Collections.EmptyMap<string, RefLeaseSpec>(), fetchSpecs);
	}

	private static Collection<RefSpec> ExpandPushWildcardsFor(Repository db, Collection<RefSpec> specs) {
		Collection<RefSpec> procRefs = new LinkedHashSet<RefSpec>();
		List<Ref> localRefs = null;
		foreach (RefSpec spec in specs) {
			if (!spec.IsMatching() && spec.IsWildcard()) {
				if (localRefs == null) {
					localRefs = db.GetRefDatabase().GetRefs();
				}
				foreach (Ref localRef in localRefs) {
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
					return fetchSpec.ExpandFromSource(remoteName).GetDestination();
				}
				return fetchSpec.GetDestination();
			}
		}
		return null;
	}

	/*
	 * Default setting for {@link #fetchThin} option.
	 */
	public const bool DEFAULT_FETCH_THIN = true;

	/*
	 * Default setting for {@link #pushThin} option.
	 */
	public const bool DEFAULT_PUSH_THIN = false;

	/*
	 * Default setting for {@link #pushUseBitmaps} option.
	 *
	 * @since 6.4
	 */
	public const bool DEFAULT_PUSH_USE_BITMAPS = true;

	/*
	 * Specification for fetch or push operations, to fetch or push all tags.
	 * Acts as --tags.
	 */
	public static readonly RefSpec REFSPEC_TAGS;

	//$NON-NLS-1$
	/*
	 * Specification for push operation, to push all refs under refs/heads. Acts
	 * as --all.
	 */
	public static readonly RefSpec REFSPEC_PUSH_ALL;

	//$NON-NLS-1$
	/* The repository this transport fetches into, or pushes out of. */
	protected internal readonly Repository local;

	/* The URI used to create this transport. */
	protected internal readonly URIish uri;

	/* Name of the upload pack program, if it must be executed. */
	private string optionUploadPack = RemoteConfig.DEFAULT_UPLOAD_PACK;

	/* Specifications to apply during fetch. */
	private List<RefSpec> fetch = Collections.EmptyList<RefSpec>();

	/*
	 * How {@link #fetch(ProgressMonitor, Collection)} should handle tags.
	 * <p>
	 * We default to {@link TagOpt#NO_TAGS} so as to avoid fetching annotated
	 * tags during one-shot fetches used for later merges. This prevents
	 * dragging down tags from repositories that we do not have established
	 * tracking branches for. If we do not track the source repository, we most
	 * likely do not care about any tags it publishes.
	 */
	private TagOpt tagopt = TagOpt.NO_TAGS;

	/* Should fetch request thin-pack if remote repository can produce it. */
	private bool fetchThin = DEFAULT_FETCH_THIN;

	/* Name of the receive pack program, if it must be executed. */
	private string optionReceivePack = RemoteConfig.DEFAULT_RECEIVE_PACK;

	/* Specifications to apply during push. */
	private List<RefSpec> push = Collections.EmptyList<RefSpec>();

	/* Should push produce thin-pack when sending objects to remote repository. */
	private bool pushThin = DEFAULT_PUSH_THIN;

	/* Should push be all-or-nothing atomic behavior? */
	private bool pushAtomic;

	/* Should push use bitmaps? */
	private bool pushUseBitmaps = DEFAULT_PUSH_USE_BITMAPS;

	/* Should push just check for operation result, not really push. */
	private bool dryRun;

	/* Should an incoming (fetch) transfer validate objects? */
	private ObjectChecker objectChecker;

	/* Should refs no longer on the source be pruned from the destination? */
	private bool removeDeletedRefs;

	private FilterSpec filterSpec = FilterSpec.NO_FILTER;

	/* Timeout in seconds to wait before aborting an IO read or write. */
	private int timeout;

	/* Pack configuration used by this transport to make pack file. */
	private PackConfig packConfig;

	/* Assists with authentication the connection. */
	private CredentialsProvider credentialsProvider;

	/* The option strings associated with the push operation. */
	private List<string> pushOptions;

	private PrintStream hookOutRedirect;

	private PrintStream hookErrRedirect;

	private string remoteName;

	private int? depth;

	private Instant deepenSince;

	private List<string> deepenNots = new ArrayList<string>();

	internal TransferConfig.ProtocolVersion protocol;

	/*
	 * Create a new transport instance.
	 *
	 * @param local
	 *            the repository this instance will fetch into, or push out of.
	 *            This must be the repository passed to
	 *            {@link #open(Repository, URIish)}.
	 * @param uri
	 *            the URI used to access the remote repository. This must be the
	 *            URI passed to {@link #open(Repository, URIish)}.
	 */
	protected internal Transport(Repository local, URIish uri) {
		TransferConfig tc = local.GetConfig().Get<TransferConfig>(TransferConfig.KEY);
		this.local = local;
		this.uri = uri;
		this.protocol = tc.protocolVersion;
		this.objectChecker = tc.NewObjectChecker();
		this.credentialsProvider = CredentialsProvider.GetDefault();
	}

	/*
	 * Create a minimal transport instance not tied to a single repository.
	 *
	 * @param uri
	 *            a {@link org.eclipse.jgit.transport.URIish} object.
	 */
	protected internal Transport(URIish uri) {
		this.uri = uri;
		this.local = null;
		this.objectChecker = new ObjectChecker();
		this.credentialsProvider = CredentialsProvider.GetDefault();
	}

	/*
	 * Get the URI this transport connects to.
	 * <p>
	 * Each transport instance connects to at most one URI at any point in time.
	 *
	 * @return the URI describing the location of the remote repository.
	 */
	public virtual URIish GetURI() {
		return uri;
	}

	/*
	 * Get the name of the remote executable providing upload-pack service.
	 *
	 * @return typically "git-upload-pack".
	 */
	public virtual string GetOptionUploadPack() {
		return optionUploadPack;
	}

	/*
	 * Set the name of the remote executable providing upload-pack services.
	 *
	 * @param where
	 *            name of the executable.
	 */
	public virtual void SetOptionUploadPack(string where) {
		if (where != null && where.Length > 0) {
			optionUploadPack = where;
		}
		else {
			optionUploadPack = RemoteConfig.DEFAULT_UPLOAD_PACK;
		}
	}

	/*
	 * Sets a {@link PrintStream} a {@link PrePushHook} may write its stdout to.
	 * If not set, {@link System#out} will be used.
	 *
	 * @param redirect
	 *            {@link PrintStream} to use; if {@code null},
	 *            {@link System#out} will be used
	 * @since 6.4
	 */
	public virtual void SetHookOutputStream(PrintStream redirect) {
		hookOutRedirect = redirect;
	}

	/*
	 * Sets a {@link PrintStream} a {@link PrePushHook} may write its stderr to.
	 * If not set, {@link System#err} will be used.
	 *
	 * @param redirect
	 *            {@link PrintStream} to use; if {@code null},
	 *            {@link System#err} will be used
	 * @since 6.4
	 */
	public virtual void SetHookErrorStream(PrintStream redirect) {
		hookErrRedirect = redirect;
	}

	/*
	 * Get the description of how annotated tags should be treated during fetch.
	 *
	 * @return option indicating the behavior of annotated tags in fetch.
	 */
	public virtual TagOpt GetTagOpt() {
		return tagopt;
	}

	/*
	 * Set the description of how annotated tags should be treated on fetch.
	 *
	 * @param option
	 *            method to use when handling annotated tags.
	 */
	public virtual void SetTagOpt(TagOpt option) {
		tagopt = option != null ? option : TagOpt.AUTO_FOLLOW;
	}

	/*
	 * Default setting is: {@link #DEFAULT_FETCH_THIN}
	 *
	 * @return true if fetch should request thin-pack when possible; false
	 *         otherwise
	 * @see PackTransport
	 */
	public virtual bool IsFetchThin() {
		return fetchThin;
	}

	/*
	 * Set the thin-pack preference for fetch operation. Default setting is:
	 * {@link #DEFAULT_FETCH_THIN}
	 *
	 * @param fetchThin
	 *            true when fetch should request thin-pack when possible; false
	 *            when it shouldn't
	 * @see PackTransport
	 */
	public virtual void SetFetchThin(bool fetchThin) {
		this.fetchThin = fetchThin;
	}

	/*
	 * Whether fetch will verify if received objects are formatted correctly.
	 *
	 * @return true if fetch will verify received objects are formatted
	 *         correctly. Validating objects requires more CPU time on the
	 *         client side of the connection.
	 */
	public virtual bool IsCheckFetchedObjects() {
		return GetObjectChecker() != null;
	}

	/*
	 * Configure if checking received objects is enabled
	 *
	 * @param check
	 *            true to enable checking received objects; false to assume all
	 *            received objects are valid.
	 * @see #setObjectChecker(ObjectChecker)
	 */
	public virtual void SetCheckFetchedObjects(bool check) {
		if (check && objectChecker == null) {
			SetObjectChecker(new ObjectChecker());
		}
		else if (!check && objectChecker != null) {
			SetObjectChecker(null);
		}
	}

	/*
	 * Get configured object checker for received objects
	 *
	 * @return configured object checker for received objects, or null.
	 * @since 3.6
	 */
	public virtual ObjectChecker GetObjectChecker() {
		return objectChecker;
	}

	/*
	 * Set the object checker to verify each received object with
	 *
	 * @param impl
	 *            if non-null the object checking instance to verify each
	 *            received object with; null to disable object checking.
	 * @since 3.6
	 */
	public virtual void SetObjectChecker(ObjectChecker impl) {
		objectChecker = impl;
	}

	/*
	 * Default setting is:
	 * {@link org.eclipse.jgit.transport.RemoteConfig#DEFAULT_RECEIVE_PACK}
	 *
	 * @return remote executable providing receive-pack service for pack
	 *         transports.
	 * @see PackTransport
	 */
	public virtual string GetOptionReceivePack() {
		return optionReceivePack;
	}

	/*
	 * Set remote executable providing receive-pack service for pack transports.
	 * Default setting is:
	 * {@link org.eclipse.jgit.transport.RemoteConfig#DEFAULT_RECEIVE_PACK}
	 *
	 * @param optionReceivePack
	 *            remote executable, if null or empty default one is set;
	 */
	public virtual void SetOptionReceivePack(string optionReceivePack) {
		if (optionReceivePack != null && optionReceivePack.Length > 0) {
			this.optionReceivePack = optionReceivePack;
		}
		else {
			this.optionReceivePack = RemoteConfig.DEFAULT_RECEIVE_PACK;
		}
	}

	/*
	 * Default setting is: {@value #DEFAULT_PUSH_THIN}
	 *
	 * @return true if push should produce thin-pack in pack transports
	 * @see PackTransport
	 */
	public virtual bool IsPushThin() {
		return pushThin;
	}

	/*
	 * Set thin-pack preference for push operation. Default setting is:
	 * {@value #DEFAULT_PUSH_THIN}
	 *
	 * @param pushThin
	 *            true when push should produce thin-pack in pack transports;
	 *            false when it shouldn't
	 * @see PackTransport
	 */
	public virtual void SetPushThin(bool pushThin) {
		this.pushThin = pushThin;
	}

	/*
	 * Default setting is false.
	 *
	 * @return true if push requires all-or-nothing atomic behavior.
	 * @since 4.2
	 */
	public virtual bool IsPushAtomic() {
		return pushAtomic;
	}

	/*
	 * Request atomic push (all references succeed, or none do).
	 * <p>
	 * Server must also support atomic push. If the server does not support the
	 * feature the push will abort without making changes.
	 *
	 * @param atomic
	 *            true when push should be an all-or-nothing operation.
	 * @see PackTransport
	 * @since 4.2
	 */
	public virtual void SetPushAtomic(bool atomic) {
		this.pushAtomic = atomic;
	}

	/*
	 * Default setting is: {@value #DEFAULT_PUSH_USE_BITMAPS}
	 *
	 * @return true if push use bitmaps.
	 * @since 6.4
	 */
	public virtual bool IsPushUseBitmaps() {
		return pushUseBitmaps;
	}

	/*
	 * Set whether to use bitmaps for push. Default setting is:
	 * {@value #DEFAULT_PUSH_USE_BITMAPS}
	 *
	 * @param useBitmaps
	 *            false to disable use of bitmaps for push, true otherwise.
	 * @since 6.4
	 */
	public virtual void SetPushUseBitmaps(bool useBitmaps) {
		this.pushUseBitmaps = useBitmaps;
	}

	/*
	 * Whether destination refs should be removed if they no longer exist at the
	 * source repository.
	 *
	 * @return true if destination refs should be removed if they no longer
	 *         exist at the source repository.
	 */
	public virtual bool IsRemoveDeletedRefs() {
		return removeDeletedRefs;
	}

	/*
	 * Set whether or not to remove refs which no longer exist in the source.
	 * <p>
	 * If true, refs at the destination repository (local for fetch, remote for
	 * push) are deleted if they no longer exist on the source side (remote for
	 * fetch, local for push).
	 * <p>
	 * False by default, as this may cause data to become unreachable, and
	 * eventually be deleted on the next GC.
	 *
	 * @param remove true to remove refs that no longer exist.
	 */
	public virtual void SetRemoveDeletedRefs(bool remove) {
		removeDeletedRefs = remove;
	}

	/*
	 * Get filter spec
	 *
	 * @return the last filter spec set with {@link #setFilterSpec(FilterSpec)},
	 *         or {@link FilterSpec#NO_FILTER} if it was never invoked.
	 * @since 5.4
	 */
	public FilterSpec GetFilterSpec() {
		return filterSpec;
	}

	/*
	 * Set filter spec
	 *
	 * @param filter
	 *            a new filter to use for this transport
	 * @since 5.4
	 */
	public void SetFilterSpec(FilterSpec filter) {
		filterSpec = Objects.RequireNonNull<FilterSpec>(filter);
	}

	/*
	 * Retrieves the depth for a shallow clone.
	 *
	 * @return the depth, or {@code null} if none set
	 * @since 6.3
	 */
	public int? GetDepth() {
		return depth;
	}

	/*
	 * Limits fetching to the specified number of commits from the tip of each
	 * remote branch history.
	 *
	 * @param depth
	 *            the depth
	 * @since 6.3
	 */
	public void SetDepth(int depth) {
		if (depth < 1) {
			throw new System.ArgumentException(JGitText.Get().depthMustBeAt1);
		}
		this.depth = Integer.ValueOf(depth);
	}

	/*
	 * Limits fetching to the specified number of commits from the tip of each
	 * remote branch history.
	 *
	 * @param depth
	 *            the depth, or {@code null} to unset the depth
	 * @since 6.3
	 */
	public void SetDepth(int? depth) {
		if (depth != null && depth.IntValue() < 1) {
			throw new System.ArgumentException(JGitText.Get().depthMustBeAt1);
		}
		this.depth = depth;
	}

	/*
	 * Get deepen-since
	 *
	 * @return the deepen-since for a shallow clone
	 * @since 6.3
	 */
	public Instant GetDeepenSince() {
		return deepenSince;
	}

	/*
	 * Deepen or shorten the history of a shallow repository to include all reachable commits after a specified time.
	 *
	 * @param deepenSince the deepen-since. Must not be {@code null}
	 * @since 6.3
	 */
	public void SetDeepenSince(Instant deepenSince) {
		this.deepenSince = deepenSince;
	}

	/*
	 * Get list of deepen-not
	 *
	 * @return the list of deepen-not for a shallow clone
	 * @since 6.3
	 */
	public List<string> GetDeepenNots() {
		return deepenNots;
	}

	/*
	 * Deepen or shorten the history of a shallow repository to exclude commits reachable from a specified remote branch or tag.
	 *
	 * @param deepenNots the deepen-not. Must not be {@code null}
	 * @since 6.3
	 */
	public void SetDeepenNots(List<string> deepenNots) {
		this.deepenNots = deepenNots;
	}

	/*
	 * Apply provided remote configuration on this transport.
	 *
	 * @param cfg
	 *            configuration to apply on this transport.
	 */
	public virtual void ApplyConfig(RemoteConfig cfg) {
		SetOptionUploadPack(cfg.GetUploadPack());
		SetOptionReceivePack(cfg.GetReceivePack());
		SetTagOpt(cfg.GetTagOpt());
		fetch = cfg.GetFetchRefSpecs();
		push = cfg.GetPushRefSpecs();
		timeout = cfg.GetTimeout();
	}

	/*
	 * Whether push operation should just check for possible result and not
	 * really update remote refs
	 *
	 * @return true if push operation should just check for possible result and
	 *         not really update remote refs, false otherwise - when push should
	 *         act normally.
	 */
	public virtual bool IsDryRun() {
		return dryRun;
	}

	/*
	 * Set dry run option for push operation.
	 *
	 * @param dryRun
	 *            true if push operation should just check for possible result
	 *            and not really update remote refs, false otherwise - when push
	 *            should act normally.
	 */
	public virtual void SetDryRun(bool dryRun) {
		this.dryRun = dryRun;
	}

	/*
	 * Get timeout (in seconds) before aborting an IO operation.
	 *
	 * @return timeout (in seconds) before aborting an IO operation.
	 */
	public virtual int GetTimeout() {
		return timeout;
	}

	/*
	 * Set the timeout before willing to abort an IO call.
	 *
	 * @param seconds
	 *            number of seconds to wait (with no data transfer occurring)
	 *            before aborting an IO read or write operation with this
	 *            remote.
	 */
	public virtual void SetTimeout(int seconds) {
		timeout = seconds;
	}

	/*
	 * Get the configuration used by the pack generator to make packs.
	 *
	 * If {@link #setPackConfig(PackConfig)} was previously given null a new
	 * PackConfig is created on demand by this method using the source
	 * repository's settings.
	 *
	 * @return the pack configuration. Never null.
	 */
	public virtual PackConfig GetPackConfig() {
		if (packConfig == null) {
			packConfig = new PackConfig(local);
		}
		return packConfig;
	}

	/*
	 * Set the configuration used by the pack generator.
	 *
	 * @param pc
	 *            configuration controlling packing parameters. If null the
	 *            source repository's settings will be used.
	 */
	public virtual void SetPackConfig(PackConfig pc) {
		packConfig = pc;
	}

	/*
	 * A credentials provider to assist with authentication connections..
	 *
	 * @param credentialsProvider
	 *            the credentials provider, or null if there is none
	 */
	public virtual void SetCredentialsProvider(CredentialsProvider credentialsProvider) {
		this.credentialsProvider = credentialsProvider;
	}

	/*
	 * The configured credentials provider.
	 *
	 * @return the credentials provider, or null if no credentials provider is
	 *         associated with this transport.
	 */
	public virtual CredentialsProvider GetCredentialsProvider() {
		return credentialsProvider;
	}

	/*
	 * Get the option strings associated with the push operation
	 *
	 * @return the option strings associated with the push operation
	 * @since 4.5
	 */
	public virtual List<string> GetPushOptions() {
		return pushOptions;
	}

	/*
	 * Sets the option strings associated with the push operation.
	 *
	 * @param pushOptions
	 *            null if push options are unsupported
	 * @since 4.5
	 */
	public virtual void SetPushOptions(List<string> pushOptions) {
		this.pushOptions = pushOptions;
	}

	/*
	 * Fetch objects and refs from the remote repository to the local one.
	 * <p>
	 * This is a utility function providing standard fetch behavior. Local
	 * tracking refs associated with the remote repository are automatically
	 * updated if this transport was created from a
	 * {@link org.eclipse.jgit.transport.RemoteConfig} with fetch RefSpecs
	 * defined.
	 *
	 * @param monitor
	 *            progress monitor to inform the user about our processing
	 *            activity. Must not be null. Use
	 *            {@link org.eclipse.jgit.lib.NullProgressMonitor} if progress
	 *            updates are not interesting or necessary.
	 * @param toFetch
	 *            specification of refs to fetch locally. May be null or the
	 *            empty collection to use the specifications from the
	 *            RemoteConfig. May contains regular and negative
	 *            {@link RefSpec}s. Source for each regular RefSpec can't
	 *            be null.
	 * @return information describing the tracking refs updated.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             this transport implementation does not support fetching
	 *             objects.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the remote connection could not be established or object
	 *             copying (if necessary) failed or update specification was
	 *             incorrect.
	 * @since 5.11
	 */
	public virtual FetchResult Fetch(ProgressMonitor monitor, Collection<RefSpec> toFetch) {
		return Fetch(monitor, toFetch, null);
	}

	/*
	 * Fetch objects and refs from the remote repository to the local one.
	 * <p>
	 * This is a utility function providing standard fetch behavior. Local
	 * tracking refs associated with the remote repository are automatically
	 * updated if this transport was created from a
	 * {@link org.eclipse.jgit.transport.RemoteConfig} with fetch RefSpecs
	 * defined.
	 *
	 * @param monitor
	 *            progress monitor to inform the user about our processing
	 *            activity. Must not be null. Use
	 *            {@link org.eclipse.jgit.lib.NullProgressMonitor} if progress
	 *            updates are not interesting or necessary.
	 * @param toFetch
	 *            specification of refs to fetch locally. May be null or the
	 *            empty collection to use the specifications from the
	 *            RemoteConfig. May contain regular and negative
	 *            {@link RefSpec}s. Source for each regular RefSpec can't
	 *            be null.
	 * @param branch
	 *            the initial branch to check out when cloning the repository.
	 *            Can be specified as ref name (<code>refs/heads/master</code>),
	 *            branch name (<code>master</code>) or tag name
	 *            (<code>v1.2.3</code>). The default is to use the branch
	 *            pointed to by the cloned repository's HEAD and can be
	 *            requested by passing {@code null} or <code>HEAD</code>.
	 * @return information describing the tracking refs updated.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             this transport implementation does not support fetching
	 *             objects.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the remote connection could not be established or object
	 *             copying (if necessary) failed or update specification was
	 *             incorrect.
	 * @since 5.11
	 */
	public virtual FetchResult Fetch(ProgressMonitor monitor, Collection<RefSpec> toFetch, string branch) {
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
				string reqSrc = requested.GetSource();
				foreach (RefSpec configured in fetch) {
					string cfgSrc = configured.GetSource();
					string cfgDst = configured.GetDestination();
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
		if (local.GetConfig().GetBoolean(ConfigConstants.CONFIG_FETCH_SECTION, ConfigConstants.CONFIG_KEY_AUTOGC, true)) {
			local.AutoGC(monitor);
		}
		return result;
	}

	/*
	 * Push objects and refs from the local repository to the remote one.
	 * <p>
	 * This is a utility function providing standard push behavior. It updates
	 * remote refs and send there necessary objects according to remote ref
	 * update specification. After successful remote ref update, associated
	 * locally stored tracking branch is updated if set up accordingly. Detailed
	 * operation result is provided after execution.
	 * <p>
	 * For setting up remote ref update specification from ref spec, see helper
	 * method {@link #findRemoteRefUpdatesFor(Collection)}, predefined refspecs
	 * ({@link #REFSPEC_TAGS}, {@link #REFSPEC_PUSH_ALL}) or consider using
	 * directly {@link org.eclipse.jgit.transport.RemoteRefUpdate} for more
	 * possibilities.
	 * <p>
	 * When {@link #isDryRun()} is true, result of this operation is just
	 * estimation of real operation result, no real action is performed.
	 *
	 * @see RemoteRefUpdate
	 * @param monitor
	 *            progress monitor to inform the user about our processing
	 *            activity. Must not be null. Use
	 *            {@link org.eclipse.jgit.lib.NullProgressMonitor} if progress
	 *            updates are not interesting or necessary.
	 * @param toPush
	 *            specification of refs to push. May be null or the empty
	 *            collection to use the specifications from the RemoteConfig
	 *            converted by {@link #findRemoteRefUpdatesFor(Collection)}. No
	 *            more than 1 RemoteRefUpdate with the same remoteName is
	 *            allowed. These objects are modified during this call.
	 * @param out
	 *            output stream to write messages to
	 * @return information about results of remote refs updates, tracking refs
	 *         updates and refs advertised by remote repository.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             this transport implementation does not support pushing
	 *             objects.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the remote connection could not be established or object
	 *             copying (if necessary) failed at I/O or protocol level or
	 *             update specification was incorrect.
	 * @since 3.0
	 */
	public virtual PushResult Push(ProgressMonitor monitor, Collection<RemoteRefUpdate> toPush, OutputStream @out) {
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

	/*
	 * Push objects and refs from the local repository to the remote one.
	 * <p>
	 * This is a utility function providing standard push behavior. It updates
	 * remote refs and sends necessary objects according to remote ref update
	 * specification. After successful remote ref update, associated locally
	 * stored tracking branch is updated if set up accordingly. Detailed
	 * operation result is provided after execution.
	 * <p>
	 * For setting up remote ref update specification from ref spec, see helper
	 * method {@link #findRemoteRefUpdatesFor(Collection)}, predefined refspecs
	 * ({@link #REFSPEC_TAGS}, {@link #REFSPEC_PUSH_ALL}) or consider using
	 * directly {@link org.eclipse.jgit.transport.RemoteRefUpdate} for more
	 * possibilities.
	 * <p>
	 * When {@link #isDryRun()} is true, result of this operation is just
	 * estimation of real operation result, no real action is performed.
	 *
	 * @see RemoteRefUpdate
	 * @param monitor
	 *            progress monitor to inform the user about our processing
	 *            activity. Must not be null. Use
	 *            {@link org.eclipse.jgit.lib.NullProgressMonitor} if progress
	 *            updates are not interesting or necessary.
	 * @param toPush
	 *            specification of refs to push. May be null or the empty
	 *            collection to use the specifications from the RemoteConfig
	 *            converted by {@link #findRemoteRefUpdatesFor(Collection)}. No
	 *            more than 1 RemoteRefUpdate with the same remoteName is
	 *            allowed. These objects are modified during this call.
	 * @return information about results of remote refs updates, tracking refs
	 *         updates and refs advertised by remote repository.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             this transport implementation does not support pushing
	 *             objects.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the remote connection could not be established or object
	 *             copying (if necessary) failed at I/O or protocol level or
	 *             update specification was incorrect.
	 */
	public virtual PushResult Push(ProgressMonitor monitor, Collection<RemoteRefUpdate> toPush) {
		return Push(monitor, toPush, null);
	}

	/*
	 * Convert push remote refs update specification from
	 * {@link org.eclipse.jgit.transport.RefSpec} form to
	 * {@link org.eclipse.jgit.transport.RemoteRefUpdate}. Conversion expands
	 * wildcards by matching source part to local refs. expectedOldObjectId in
	 * RemoteRefUpdate is always set as null. Tracking branch is configured if
	 * RefSpec destination matches source of any fetch ref spec for this
	 * transport remote configuration.
	 * <p>
	 * Conversion is performed for context of this transport (database, fetch
	 * specifications).
	 *
	 * @param specs
	 *            collection of RefSpec to convert.
	 * @return collection of set up
	 *         {@link org.eclipse.jgit.transport.RemoteRefUpdate}.
	 * @throws java.io.IOException
	 *             when problem occurred during conversion or specification set
	 *             up: most probably, missing objects or refs.
	 */
	public virtual Collection<RemoteRefUpdate> FindRemoteRefUpdatesFor(Collection<RefSpec> specs) {
		return FindRemoteRefUpdatesFor(local, specs, Collections.EmptyMap<string, RefLeaseSpec>(), fetch);
	}

	/*
	 * Convert push remote refs update specification from
	 * {@link org.eclipse.jgit.transport.RefSpec} form to
	 * {@link org.eclipse.jgit.transport.RemoteRefUpdate}. Conversion expands
	 * wildcards by matching source part to local refs. expectedOldObjectId in
	 * RemoteRefUpdate is set according to leases. Tracking branch is configured
	 * if RefSpec destination matches source of any fetch ref spec for this
	 * transport remote configuration.
	 * <p>
	 * Conversion is performed for context of this transport (database, fetch
	 * specifications).
	 *
	 * @param specs
	 *            collection of RefSpec to convert.
	 * @param leases
	 *            map from ref to lease (containing expected old object id)
	 * @return collection of set up
	 *         {@link org.eclipse.jgit.transport.RemoteRefUpdate}.
	 * @throws java.io.IOException
	 *             when problem occurred during conversion or specification set
	 *             up: most probably, missing objects or refs.
	 * @since 4.7
	 */
	public virtual Collection<RemoteRefUpdate> FindRemoteRefUpdatesFor(Collection<RefSpec> specs, Map<string, RefLeaseSpec> leases) {
		return FindRemoteRefUpdatesFor(local, specs, leases, fetch);
	}

	/*
	 * Begins a new connection for fetching from the remote repository.
	 * <p>
	 * If the transport has no local repository, the fetch connection can only
	 * be used for reading remote refs.
	 *
	 * @return a fresh connection to fetch from the remote repository.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             the implementation does not support fetching.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the remote connection could not be established.
	 */
	public abstract FetchConnection OpenFetch();

	/*
	 * Begins a new connection for fetching from the remote repository.
	 * <p>
	 * If the transport has no local repository, the fetch connection can only
	 * be used for reading remote refs.
	 * </p>
	 * <p>
	 * If the server supports git protocol V2, the {@link RefSpec}s and the
	 * additional patterns, if any, are used to restrict the server's ref
	 * advertisement to matching refs only.
	 * </p>
	 * <p>
	 * Transports that want to support git protocol V2 <em>must</em> override
	 * this; the default implementation ignores its arguments and calls
	 * {@link #openFetch()}.
	 * </p>
	 *
	 * @param refSpecs
	 *            that will be fetched via
	 *            {@link FetchConnection#fetch(ProgressMonitor, Collection, java.util.Set, OutputStream)} later
	 * @param additionalPatterns
	 *            that will be set as ref prefixes if the server supports git
	 *            protocol V2; {@code null} values are ignored
	 *
	 * @return a fresh connection to fetch from the remote repository.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             the implementation does not support fetching.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the remote connection could not be established.
	 * @since 5.11
	 */
	public virtual FetchConnection OpenFetch(Collection<RefSpec> refSpecs, params string[] additionalPatterns) {
		return OpenFetch();
	}

	/*
	 * Begins a new connection for pushing into the remote repository.
	 *
	 * @return a fresh connection to push into the remote repository.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             the implementation does not support pushing.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the remote connection could not be established
	 */
	public abstract PushConnection OpenPush();

	/*
	 * {@inheritDoc}
	 * <p>
	 * Close any resources used by this transport.
	 * <p>
	 * If the remote repository is contacted by a network socket this method
	 * must close that network socket, disconnecting the two peers. If the
	 * remote repository is actually local (same system) this method must close
	 * any open file handles used to read the "remote" repository.
	 * <p>
	 * {@code AutoClosable.close()} declares that it throws {@link Exception}.
	 * Implementers shouldn't throw checked exceptions. This override narrows
	 * the signature to prevent them from doing so.
	 */
	public abstract void Close();

	static Transport() {
		protocols = new CopyOnWriteArrayList<WeakReference<TransportProtocol>>();
		{
			// Registration goes backwards in order of priority.
			Register(TransportLocal.PROTO_LOCAL);
			Register(TransportBundleFile.PROTO_BUNDLE);
			Register(TransportGitAnon.PROTO_GIT);
			Register(TransportSftp.PROTO_SFTP);
			Register(TransportHttp.PROTO_FTP);
			Register(TransportHttp.PROTO_HTTP);
			Register(TransportGitSsh.PROTO_SSH);
			RegisterByService();
		}
		REFSPEC_TAGS = new RefSpec("refs/tags/*:refs/tags/*");
		REFSPEC_PUSH_ALL = new RefSpec("refs/heads/*:refs/heads/*");
	}
}
