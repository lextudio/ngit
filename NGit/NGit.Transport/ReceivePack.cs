/*
 * Copyright (C) 2008-2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using BatchRefUpdate = NGit.BatchRefUpdate;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using FirstCommand = NGit.Internal.Transport.Parser.FirstCommand;
using FullConnectivityChecker = NGit.Internal.Transport.Connectivity.FullConnectivityChecker;
using GitmoduleEntry = NGit.GitmoduleEntry;
using InterruptTimer = NGit.Util.Io.InterruptTimer;
using InvalidObjectIdException = NGit.Errors.InvalidObjectIdException;
using JGitText = NGit.Internal.JGitText;
using LimitedInputStream = NGit.Util.Io.LimitedInputStream;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectChecker = NGit.ObjectChecker;
using ObjectDatabase = NGit.ObjectDatabase;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectLoader = NGit.ObjectLoader;
using PackProtocolException = NGit.Errors.PackProtocolException;
using PersonIdent = NGit.PersonIdent;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;
using SubmoduleValidator = NGit.Internal.Submodule.SubmoduleValidator;
using TimeoutInputStream = NGit.Util.Io.TimeoutInputStream;
using TimeoutOutputStream = NGit.Util.Io.TimeoutOutputStream;
using TooLargePackException = NGit.Errors.TooLargePackException;
using UnpackException = NGit.Errors.UnpackException;

/*
 * Implements the server side of a push connection, receiving objects.
 */
public class ReceivePack {
	/* Database we write the stored objects into. */
	private readonly Repository db;

	/* Revision traversal support over {@link #db}. */
	private readonly RevWalk walk;

	/*
	 * Is the client connection a bi-directional socket or pipe?
	 * <p>
	 * If true, this class assumes it can perform multiple read and write cycles
	 * with the client over the input and output streams. This matches the
	 * functionality available with a standard TCP/IP connection, or a local
	 * operating system or in-memory pipe.
	 * <p>
	 * If false, this class runs in a read everything then output results mode,
	 * making it suitable for single round-trip systems RPCs such as HTTP.
	 */
	private bool biDirectionalPipe = true;

	/* Expecting data after the pack footer */
	private bool expectDataAfterPackFooter;

	/* Should an incoming transfer validate objects? */
	private ObjectChecker objectChecker;

	/* Should an incoming transfer permit create requests? */
	private bool allowCreates;

	/* Should an incoming transfer permit delete requests? */
	private bool allowAnyDeletes;

	private bool allowBranchDeletes;

	/* Should an incoming transfer permit non-fast-forward requests? */
	private bool allowNonFastForwards;

	/* Should an incoming transfer permit push options? **/
	private bool allowPushOptions;

	/*
	 * Should the requested ref updates be performed as a single atomic
	 * transaction?
	 */
	private bool atomic;

	private bool allowOfsDelta;

	private bool allowQuiet = true;

	/* Should the server advertise and accept the session-id capability. */
	private bool allowReceiveClientSID;

	/* Identity to record action as within the reflog. */
	private PersonIdent refLogIdent;

	/* Hook used while advertising the refs to the client. */
	private AdvertiseRefsHook advertiseRefsHook;

	/* Filter used while advertising the refs to the client. */
	private RefFilter refFilter;

	/* Timeout in seconds to wait for client interaction. */
	private int timeout;

	/* Timer to manage {@link #timeout}. */
	private InterruptTimer timer;

	private TimeoutInputStream timeoutIn;

	// Original stream passed to init(), since rawOut may be wrapped in a
	// sideband.
	private OutputStream origOut;

	/* Raw input stream. */
	private InputStream rawIn;

	/* Raw output stream. */
	private OutputStream rawOut;

	/* Optional message output stream. */
	private OutputStream msgOut;

	private SideBandOutputStream errOut;

	/* Packet line input stream around {@link #rawIn}. */
	private PacketLineIn pckIn;

	/* Packet line output stream around {@link #rawOut}. */
	private PacketLineOut pckOut;

	private ReceivePack.MessageOutputWrapper msgOutWrapper;

	private PackParser parser;

	/* The refs we advertised as existing at the start of the connection. */
	private Map<string, Ref> refs;

	/* All SHA-1s shown to the client, which can be possible edges. */
	private Set<ObjectId> advertisedHaves;

	/* Capabilities requested by the client. */
	private Map<string, string> enabledCapabilities;

	/* Session ID sent from the client. Null if none was received. */
	private string clientSID;

	internal string userAgent;

	private Set<ObjectId> clientShallowCommits;

	private List<ReceiveCommand> commands;

	private long maxCommandBytes;

	private long maxDiscardBytes;

	private StringBuilder advertiseError;

	/*
	 * If {@link BasePackPushConnection#CAPABILITY_SIDE_BAND_64K} is enabled.
	 */
	private bool sideBand;

	private bool quiet;

	/* Lock around the received pack file, while updating refs. */
	private PackLock packLock;

	private bool checkReferencedAreReachable;

	private bool retainParsedObjectIDs;

	/* Git object size limit */
	private long maxObjectSizeLimit;

	/* Total pack size limit */
	private long maxPackSizeLimit = -1;

	/* The size of the received pack, including index size */
	private long? packSize;

	private PushCertificateParser pushCertificateParser;

	private SignedPushConfig signedPushConfig;

	private PushCertificate pushCert;

	private ReceivedPackStatistics stats;

	private long timeReceiving;

	private long timeCheckingConnectivity;

	/*
	 * Connectivity checker to use.
	 * @since 5.7
	 */
	protected internal ConnectivityChecker connectivityChecker = new FullConnectivityChecker();

	/* Hook to validate the update commands before execution. */
	private PreReceiveHook preReceive;

	internal sealed class ReceiveCommandErrorHandler_1 : ReceiveCommandErrorHandler {
		internal ReceiveCommandErrorHandler_1(ReceivePack outer_) {
			this.outer_ = outer_;
		}

		internal readonly ReceivePack outer_;
	}

	private ReceiveCommandErrorHandler receiveCommandErrorHandler;

	private UnpackErrorHandler unpackErrorHandler;

	/* Hook to report on the commands after execution. */
	private PostReceiveHook postReceive;

	/* If {@link BasePackPushConnection#CAPABILITY_REPORT_STATUS} is enabled. */
	private bool reportStatus;

	/* Whether the client intends to use push options. */
	private bool usePushOptions;

	private List<string> pushOptions;

	/*
	 * Create a new pack receive for an open repository.
	 *
	 * @param into
	 *            the destination repository.
	 */
	public ReceivePack(Repository into) {
		Init_();
		db = into;
		walk = new RevWalk(db);
		walk.SetRetainBody(false);
		TransferConfig tc = db.GetConfig().Get<TransferConfig>(TransferConfig.KEY);
		objectChecker = tc.NewReceiveObjectChecker();
		allowReceiveClientSID = tc.IsAllowReceiveClientSID();
		ReceivePack.ReceiveConfig rc = db.GetConfig().Get<ReceivePack.ReceiveConfig>(new Config.SectionParserLambda<ReceivePack.ReceiveConfig>((a0_) => new ReceivePack.ReceiveConfig(a0_)));
		allowCreates = rc.allowCreates;
		allowAnyDeletes = true;
		allowBranchDeletes = rc.allowDeletes;
		allowNonFastForwards = rc.allowNonFastForwards;
		allowOfsDelta = rc.allowOfsDelta;
		allowPushOptions = rc.allowPushOptions;
		maxCommandBytes = rc.maxCommandBytes;
		maxDiscardBytes = rc.maxDiscardBytes;
		advertiseRefsHook = AdvertiseRefsHook.DEFAULT;
		refFilter = RefFilter.DEFAULT;
		advertisedHaves = new HashSet<ObjectId>();
		clientShallowCommits = new HashSet<ObjectId>();
		signedPushConfig = rc.signedPush;
		preReceive = PreReceiveHook.NULL;
		postReceive = PostReceiveHook.NULL;
	}

	/* Configuration for receive operations. */
	internal class ReceiveConfig {
		internal readonly bool allowCreates;

		internal readonly bool allowDeletes;

		internal readonly bool allowNonFastForwards;

		internal readonly bool allowOfsDelta;

		internal readonly bool allowPushOptions;

		internal readonly long maxCommandBytes;

		internal readonly long maxDiscardBytes;

		internal readonly SignedPushConfig signedPush;

		internal ReceiveConfig(Config config) {
			allowCreates = true;
			allowDeletes = !config.GetBoolean("receive", "denydeletes", false);
			//$NON-NLS-1$ //$NON-NLS-2$
			allowNonFastForwards = !config.GetBoolean("receive", "denynonfastforwards", false);
			//$NON-NLS-1$
			allowOfsDelta = config.GetBoolean("repack", "usedeltabaseoffset", true);
			allowPushOptions = config.GetBoolean("receive", "pushoptions", false);
			maxCommandBytes = config.GetLong("receive", "maxCommandBytes", 3 << 20);
			maxDiscardBytes = config.GetLong("receive", "maxCommandDiscardBytes", -1);
			signedPush = SignedPushConfig.KEY.Parse(config);
		}
	}

	/*
	 * Output stream that wraps the current {@link #msgOut}.
	 * <p>
	 * We don't want to expose {@link #msgOut} directly because it can change
	 * several times over the course of a session.
	 */
	internal class MessageOutputWrapper : OutputStream {
		public override void Write(int ch) {
			if (outer_.msgOut != null) {
				try {
					outer_.msgOut.Write(ch);
				}
				catch (System.IO.IOException e) {
					// Ignore write failures.
				}
			}
		}

		public override void Write(byte[] b, int off, int len) {
			if (outer_.msgOut != null) {
				try {
					outer_.msgOut.Write(b, off, len);
				}
				catch (System.IO.IOException e) {
					// Ignore write failures.
				}
			}
		}

		public override void Write(byte[] b) {
			Write(b, 0, b.Length);
		}

		public override void Flush() {
			if (outer_.msgOut != null) {
				try {
					outer_.msgOut.Flush();
				}
				catch (System.IO.IOException e) {
					// Ignore write failures.
				}
			}
		}

		public MessageOutputWrapper(ReceivePack outer_) {
			this.outer_ = outer_;
		}

		internal readonly ReceivePack outer_;
	}

	/*
	 * Get the repository this receive completes into.
	 *
	 * @return the repository this receive completes into.
	 */
	public virtual Repository GetRepository() {
		return db;
	}

	/*
	 * Get the RevWalk instance used by this connection.
	 *
	 * @return the RevWalk instance used by this connection.
	 */
	public virtual RevWalk GetRevWalk() {
		return walk;
	}

	/*
	 * Get refs which were advertised to the client.
	 *
	 * @return all refs which were advertised to the client, or null if
	 *         {@link #setAdvertisedRefs(Map, Set)} has not been called yet.
	 */
	public virtual Map<string, Ref> GetAdvertisedRefs() {
		return refs;
	}

	/*
	 * Set the refs advertised by this ReceivePack.
	 * <p>
	 * Intended to be called from a
	 * {@link org.eclipse.jgit.transport.PreReceiveHook}.
	 *
	 * @param allRefs
	 *            explicit set of references to claim as advertised by this
	 *            ReceivePack instance. This overrides any references that may
	 *            exist in the source repository. The map is passed to the
	 *            configured {@link #getRefFilter()}. If null, assumes all refs
	 *            were advertised.
	 * @param additionalHaves
	 *            explicit set of additional haves to claim as advertised. If
	 *            null, assumes the default set of additional haves from the
	 *            repository.
	 * @throws IOException
	 *             if an IO error occurred
	 */
	public virtual void SetAdvertisedRefs(Map<string, Ref> allRefs, Set<ObjectId> additionalHaves) {
		refs = allRefs != null ? allRefs : GetAllRefs();
		refs = refFilter.Filter(refs);
		advertisedHaves.Clear();
		Ref head = refs.Get(Constants.HEAD);
		if (head != null && head.IsSymbolic()) {
			refs.Remove(Constants.HEAD);
		}
		foreach (Ref @ref in refs.Values()) {
			if (@ref.GetObjectId() != null) {
				advertisedHaves.Add(@ref.GetObjectId());
			}
		}
		if (additionalHaves != null) {
			advertisedHaves.AddAll(additionalHaves);
		}
		else {
			advertisedHaves.AddAll(db.GetAdditionalHaves());
		}
	}

	/*
	 * Get objects advertised to the client.
	 *
	 * @return the set of objects advertised to the as present in this
	 *         repository, or null if {@link #setAdvertisedRefs(Map, Set)} has
	 *         not been called yet.
	 */
	public Set<ObjectId> GetAdvertisedObjects() {
		return advertisedHaves;
	}

	/*
	 * Whether this instance will validate all referenced, but not supplied by
	 * the client, objects are reachable from another reference.
	 *
	 * @return true if this instance will validate all referenced, but not
	 *         supplied by the client, objects are reachable from another
	 *         reference.
	 */
	public virtual bool IsCheckReferencedObjectsAreReachable() {
		return checkReferencedAreReachable;
	}

	/*
	 * Validate all referenced but not supplied objects are reachable.
	 * <p>
	 * If enabled, this instance will verify that references to objects not
	 * contained within the received pack are already reachable through at least
	 * one other reference displayed as part of {@link #getAdvertisedRefs()}.
	 * <p>
	 * This feature is useful when the application doesn't trust the client to
	 * not provide a forged SHA-1 reference to an object, in an attempt to
	 * access parts of the DAG that they aren't allowed to see and which have
	 * been hidden from them via the configured
	 * {@link org.eclipse.jgit.transport.AdvertiseRefsHook} or
	 * {@link org.eclipse.jgit.transport.RefFilter}.
	 * <p>
	 * Enabling this feature may imply at least some, if not all, of the same
	 * functionality performed by {@link #setCheckReceivedObjects(boolean)}.
	 * Applications are encouraged to enable both features, if desired.
	 *
	 * @param b
	 *            {@code true} to enable the additional check.
	 */
	public virtual void SetCheckReferencedObjectsAreReachable(bool b) {
		this.checkReferencedAreReachable = b;
	}

	/*
	 * Whether the {@code PackParser} should retain object IDs.
	 *
	 * @return {@code true} if the parsed object IDs should be retained.
	 * @since 7.7
	 */
	public virtual bool IsRetainParsedObjectIDs() {
		return retainParsedObjectIDs;
	}

	/*
	 * Set whether the {@code PackParser} should retain object IDs.
	 *
	 * @param retain
	 *            {@code true} to retain the parsed object IDs.
	 * @since 7.7
	 */
	public virtual void SetRetainParsedObjectIDs(bool retain) {
		this.retainParsedObjectIDs = retain;
	}

	/*
	 * Whether this class expects a bi-directional pipe opened between the
	 * client and itself.
	 *
	 * @return true if this class expects a bi-directional pipe opened between
	 *         the client and itself. The default is true.
	 */
	public virtual bool IsBiDirectionalPipe() {
		return biDirectionalPipe;
	}

	/*
	 * Whether this class will assume the socket is a fully bidirectional pipe
	 * between the two peers and takes advantage of that by first transmitting
	 * the known refs, then waiting to read commands.
	 *
	 * @param twoWay
	 *            if true, this class will assume the socket is a fully
	 *            bidirectional pipe between the two peers and takes advantage
	 *            of that by first transmitting the known refs, then waiting to
	 *            read commands. If false, this class assumes it must read the
	 *            commands before writing output and does not perform the
	 *            initial advertising.
	 */
	public virtual void SetBiDirectionalPipe(bool twoWay) {
		biDirectionalPipe = twoWay;
	}

	/*
	 * Whether there is data expected after the pack footer.
	 *
	 * @return {@code true} if there is data expected after the pack footer.
	 */
	public virtual bool IsExpectDataAfterPackFooter() {
		return expectDataAfterPackFooter;
	}

	/*
	 * Whether there is additional data in InputStream after pack.
	 *
	 * @param e
	 *            {@code true} if there is additional data in InputStream after
	 *            pack.
	 */
	public virtual void SetExpectDataAfterPackFooter(bool e) {
		expectDataAfterPackFooter = e;
	}

	/*
	 * Whether this instance will verify received objects are formatted
	 * correctly.
	 *
	 * @return {@code true} if this instance will verify received objects are
	 *         formatted correctly. Validating objects requires more CPU time on
	 *         this side of the connection.
	 */
	public virtual bool IsCheckReceivedObjects() {
		return objectChecker != null;
	}

	/*
	 * Whether to enable checking received objects
	 *
	 * @param check
	 *            {@code true} to enable checking received objects; false to
	 *            assume all received objects are valid.
	 * @see #setObjectChecker(ObjectChecker)
	 */
	public virtual void SetCheckReceivedObjects(bool check) {
		if (check && objectChecker == null) {
			SetObjectChecker(new ObjectChecker());
		}
		else if (!check && objectChecker != null) {
			SetObjectChecker(null);
		}
	}

	/*
	 * Set the object checking instance to verify each received object with
	 *
	 * @param impl
	 *            if non-null the object checking instance to verify each
	 *            received object with; null to disable object checking.
	 * @since 3.4
	 */
	public virtual void SetObjectChecker(ObjectChecker impl) {
		objectChecker = impl;
	}

	/*
	 * Whether the client can request refs to be created.
	 *
	 * @return {@code true} if the client can request refs to be created.
	 */
	public virtual bool IsAllowCreates() {
		return allowCreates;
	}

	/*
	 * Whether to permit create ref commands to be processed.
	 *
	 * @param canCreate
	 *            {@code true} to permit create ref commands to be processed.
	 */
	public virtual void SetAllowCreates(bool canCreate) {
		allowCreates = canCreate;
	}

	/*
	 * Whether the client can request refs to be deleted.
	 *
	 * @return {@code true} if the client can request refs to be deleted.
	 */
	public virtual bool IsAllowDeletes() {
		return allowAnyDeletes;
	}

	/*
	 * Whether to permit delete ref commands to be processed.
	 *
	 * @param canDelete
	 *            {@code true} to permit delete ref commands to be processed.
	 */
	public virtual void SetAllowDeletes(bool canDelete) {
		allowAnyDeletes = canDelete;
	}

	/*
	 * Whether the client can delete from {@code refs/heads/}.
	 *
	 * @return {@code true} if the client can delete from {@code refs/heads/}.
	 * @since 3.6
	 */
	public virtual bool IsAllowBranchDeletes() {
		return allowBranchDeletes;
	}

	/*
	 * Configure whether to permit deletion of branches from the
	 * {@code refs/heads/} namespace.
	 *
	 * @param canDelete
	 *            {@code true} to permit deletion of branches from the
	 *            {@code refs/heads/} namespace.
	 * @since 3.6
	 */
	public virtual void SetAllowBranchDeletes(bool canDelete) {
		allowBranchDeletes = canDelete;
	}

	/*
	 * Whether the client can request non-fast-forward updates of a ref,
	 * possibly making objects unreachable.
	 *
	 * @return {@code true} if the client can request non-fast-forward updates
	 *         of a ref, possibly making objects unreachable.
	 */
	public virtual bool IsAllowNonFastForwards() {
		return allowNonFastForwards;
	}

	/*
	 * Configure whether to permit the client to ask for non-fast-forward
	 * updates of an existing ref.
	 *
	 * @param canRewind
	 *            {@code true} to permit the client to ask for non-fast-forward
	 *            updates of an existing ref.
	 */
	public virtual void SetAllowNonFastForwards(bool canRewind) {
		allowNonFastForwards = canRewind;
	}

	/*
	 * Whether the client's commands should be performed as a single atomic
	 * transaction.
	 *
	 * @return {@code true} if the client's commands should be performed as a
	 *         single atomic transaction.
	 * @since 4.4
	 */
	public virtual bool IsAtomic() {
		return atomic;
	}

	/*
	 * Configure whether to perform the client's commands as a single atomic
	 * transaction.
	 *
	 * @param atomic
	 *            {@code true} to perform the client's commands as a single
	 *            atomic transaction.
	 * @since 4.4
	 */
	public virtual void SetAtomic(bool atomic) {
		this.atomic = atomic;
	}

	/*
	 * Get identity of the user making the changes in the reflog.
	 *
	 * @return identity of the user making the changes in the reflog.
	 */
	public virtual PersonIdent GetRefLogIdent() {
		return refLogIdent;
	}

	/*
	 * Set the identity of the user appearing in the affected reflogs.
	 * <p>
	 * The timestamp portion of the identity is ignored. A new identity with the
	 * current timestamp will be created automatically when the updates occur
	 * and the log records are written.
	 *
	 * @param pi
	 *            identity of the user. If null the identity will be
	 *            automatically determined based on the repository
	 *            configuration.
	 */
	public virtual void SetRefLogIdent(PersonIdent pi) {
		refLogIdent = pi;
	}

	/*
	 * Get the hook used while advertising the refs to the client
	 *
	 * @return the hook used while advertising the refs to the client
	 */
	public virtual AdvertiseRefsHook GetAdvertiseRefsHook() {
		return advertiseRefsHook;
	}

	/*
	 * Get the filter used while advertising the refs to the client
	 *
	 * @return the filter used while advertising the refs to the client
	 */
	public virtual RefFilter GetRefFilter() {
		return refFilter;
	}

	/*
	 * Set the hook used while advertising the refs to the client.
	 * <p>
	 * If the {@link org.eclipse.jgit.transport.AdvertiseRefsHook} chooses to
	 * call {@link #setAdvertisedRefs(Map,Set)}, only refs set by this hook
	 * <em>and</em> selected by the {@link org.eclipse.jgit.transport.RefFilter}
	 * will be shown to the client. Clients may still attempt to create or
	 * update a reference not advertised by the configured
	 * {@link org.eclipse.jgit.transport.AdvertiseRefsHook}. These attempts
	 * should be rejected by a matching
	 * {@link org.eclipse.jgit.transport.PreReceiveHook}.
	 *
	 * @param advertiseRefsHook
	 *            the hook; may be null to show all refs.
	 */
	public virtual void SetAdvertiseRefsHook(AdvertiseRefsHook advertiseRefsHook) {
		if (advertiseRefsHook != null) {
			this.advertiseRefsHook = advertiseRefsHook;
		}
		else {
			this.advertiseRefsHook = AdvertiseRefsHook.DEFAULT;
		}
	}

	/*
	 * Set the filter used while advertising the refs to the client.
	 * <p>
	 * Only refs allowed by this filter will be shown to the client. The filter
	 * is run against the refs specified by the
	 * {@link org.eclipse.jgit.transport.AdvertiseRefsHook} (if applicable).
	 *
	 * @param refFilter
	 *            the filter; may be null to show all refs.
	 */
	public virtual void SetRefFilter(RefFilter refFilter) {
		this.refFilter = refFilter != null ? refFilter : RefFilter.DEFAULT;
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
	 *            before aborting an IO read or write operation with the
	 *            connected client.
	 */
	public virtual void SetTimeout(int seconds) {
		timeout = seconds;
	}

	/*
	 * Set the maximum number of command bytes to read from the client.
	 *
	 * @param limit
	 *            command limit in bytes; if 0 there is no limit.
	 * @since 4.7
	 */
	public virtual void SetMaxCommandBytes(long limit) {
		maxCommandBytes = limit;
	}

	/*
	 * Set the maximum number of command bytes to discard from the client.
	 * <p>
	 * Discarding remaining bytes allows this instance to consume the rest of
	 * the command block and send a human readable over-limit error via the
	 * side-band channel. If the client sends an excessive number of bytes this
	 * limit kicks in and the instance disconnects, resulting in a non-specific
	 * 'pipe closed', 'end of stream', or similar generic error at the client.
	 * <p>
	 * When the limit is set to {@code -1} the implementation will default to
	 * the larger of {@code 3 * maxCommandBytes} or {@code 3 MiB}.
	 *
	 * @param limit
	 *            discard limit in bytes; if 0 there is no limit; if -1 the
	 *            implementation tries to set a reasonable default.
	 * @since 4.7
	 */
	public virtual void SetMaxCommandDiscardBytes(long limit) {
		maxDiscardBytes = limit;
	}

	/*
	 * Set the maximum allowed Git object size.
	 * <p>
	 * If an object is larger than the given size the pack-parsing will throw an
	 * exception aborting the receive-pack operation.
	 *
	 * @param limit
	 *            the Git object size limit. If zero then there is not limit.
	 */
	public virtual void SetMaxObjectSizeLimit(long limit) {
		maxObjectSizeLimit = limit;
	}

	/*
	 * Set the maximum allowed pack size.
	 * <p>
	 * A pack exceeding this size will be rejected.
	 *
	 * @param limit
	 *            the pack size limit, in bytes
	 * @since 3.3
	 */
	public virtual void SetMaxPackSizeLimit(long limit) {
		if (limit < 0) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().receivePackInvalidLimit, Long.ValueOf(limit)));
		}
		maxPackSizeLimit = limit;
	}

	/*
	 * Check whether the client expects a side-band stream.
	 *
	 * @return true if the client has advertised a side-band capability, false
	 *         otherwise.
	 * @throws org.eclipse.jgit.transport.RequestNotYetReadException
	 *             if the client's request has not yet been read from the wire,
	 *             so we do not know if they expect side-band. Note that the
	 *             client may have already written the request, it just has not
	 *             been read.
	 */
	public virtual bool IsSideBand() {
		CheckRequestWasRead();
		return enabledCapabilities.ContainsKey(GitProtocolConstants.CAPABILITY_SIDE_BAND_64K);
	}

	/*
	 * Whether clients may request avoiding noisy progress messages.
	 *
	 * @return true if clients may request avoiding noisy progress messages.
	 * @since 4.0
	 */
	public virtual bool IsAllowQuiet() {
		return allowQuiet;
	}

	/*
	 * Configure if clients may request the server skip noisy messages.
	 *
	 * @param allow
	 *            true to allow clients to request quiet behavior; false to
	 *            refuse quiet behavior and send messages anyway. This may be
	 *            necessary if processing is slow and the client-server network
	 *            connection can timeout.
	 * @since 4.0
	 */
	public virtual void SetAllowQuiet(bool allow) {
		allowQuiet = allow;
	}

	/*
	 * Whether the server supports receiving push options.
	 *
	 * @return true if the server supports receiving push options.
	 * @since 4.5
	 */
	public virtual bool IsAllowPushOptions() {
		return allowPushOptions;
	}

	/*
	 * Configure if the server supports receiving push options.
	 *
	 * @param allow
	 *            true to optionally accept option strings from the client.
	 * @since 4.5
	 */
	public virtual void SetAllowPushOptions(bool allow) {
		allowPushOptions = allow;
	}

	/*
	 * True if the client wants less verbose output.
	 *
	 * @return true if the client has requested the server to be less verbose.
	 * @throws org.eclipse.jgit.transport.RequestNotYetReadException
	 *             if the client's request has not yet been read from the wire,
	 *             so we do not know if they expect side-band. Note that the
	 *             client may have already written the request, it just has not
	 *             been read.
	 * @since 4.0
	 */
	public virtual bool IsQuiet() {
		CheckRequestWasRead();
		return quiet;
	}

	/*
	 * Set the configuration for push certificate verification.
	 *
	 * @param cfg
	 *            new configuration; if this object is null or its
	 *            {@link SignedPushConfig#getCertNonceSeed()} is null, push
	 *            certificate verification will be disabled.
	 * @since 4.1
	 */
	public virtual void SetSignedPushConfig(SignedPushConfig cfg) {
		signedPushConfig = cfg;
	}

	private PushCertificateParser GetPushCertificateParser() {
		if (pushCertificateParser == null) {
			pushCertificateParser = new PushCertificateParser(db, signedPushConfig);
		}
		return pushCertificateParser;
	}

	/*
	 * Get the user agent of the client.
	 * <p>
	 * If the client is new enough to use {@code agent=} capability that value
	 * will be returned. Older HTTP clients may also supply their version using
	 * the HTTP {@code User-Agent} header. The capability overrides the HTTP
	 * header if both are available.
	 * <p>
	 * When an HTTP request has been received this method returns the HTTP
	 * {@code User-Agent} header value until capabilities have been parsed.
	 *
	 * @return user agent supplied by the client. Available only if the client
	 *         is new enough to advertise its user agent.
	 * @since 4.0
	 */
	public virtual string GetPeerUserAgent() {
		if (enabledCapabilities == null || enabledCapabilities.IsEmpty()) {
			return userAgent;
		}
		return enabledCapabilities.GetOrDefault(GitProtocolConstants.OPTION_AGENT, userAgent);
	}

	/*
	 * Get all of the command received by the current request.
	 *
	 * @return all of the command received by the current request.
	 */
	public virtual List<ReceiveCommand> GetAllCommands() {
		return Collections.UnmodifiableList<ReceiveCommand>(commands);
	}

	/*
	 * Set an error handler for {@link ReceiveCommand}.
	 *
	 * @param receiveCommandErrorHandler
	 *            the error handler
	 * @since 5.7
	 */
	public virtual void SetReceiveCommandErrorHandler(ReceiveCommandErrorHandler receiveCommandErrorHandler) {
		this.receiveCommandErrorHandler = receiveCommandErrorHandler;
	}

	/*
	 * Send an error message to the client.
	 * <p>
	 * If any error messages are sent before the references are advertised to
	 * the client, the errors will be sent instead of the advertisement and the
	 * receive operation will be aborted. All clients should receive and display
	 * such early stage errors.
	 * <p>
	 * If the reference advertisements have already been sent, messages are sent
	 * in a side channel. If the client doesn't support receiving messages, the
	 * message will be discarded, with no other indication to the caller or to
	 * the client.
	 * <p>
	 * {@link org.eclipse.jgit.transport.PreReceiveHook}s should always try to
	 * use
	 * {@link org.eclipse.jgit.transport.ReceiveCommand#setResult(Result, String)}
	 * with a result status of
	 * {@link org.eclipse.jgit.transport.ReceiveCommand.Result#REJECTED_OTHER_REASON}
	 * to indicate any reasons for rejecting an update. Messages attached to a
	 * command are much more likely to be returned to the client.
	 *
	 * @param what
	 *            string describing the problem identified by the hook. The
	 *            string must not end with an LF, and must not contain an LF.
	 */
	public virtual void SendError(string what) {
		if (refs == null) {
			if (advertiseError == null) {
				advertiseError = new StringBuilder();
			}
			advertiseError.Append(what).Append('\n');
		}
		else {
			msgOutWrapper.Write(Constants.Encode("error: " + what + "\n"));
			//$NON-NLS-1$ //$NON-NLS-2$
		}
	}

	private void FatalError(string msg) {
		if (errOut != null) {
			try {
				errOut.Write(Constants.Encode(msg));
				errOut.Flush();
			}
			catch (System.IO.IOException e) {
				// Ignore write failures
			}
		}
		else {
			SendError(msg);
		}
	}

	/*
	 * Send a message to the client, if it supports receiving them.
	 * <p>
	 * If the client doesn't support receiving messages, the message will be
	 * discarded, with no other indication to the caller or to the client.
	 *
	 * @param what
	 *            string describing the problem identified by the hook. The
	 *            string must not end with an LF, and must not contain an LF.
	 */
	public virtual void SendMessage(string what) {
		msgOutWrapper.Write(Constants.Encode(what + "\n"));
		//$NON-NLS-1$
	}

	/*
	 * Get an underlying stream for sending messages to the client.
	 *
	 * @return an underlying stream for sending messages to the client.
	 */
	public virtual OutputStream GetMessageOutputStream() {
		return msgOutWrapper;
	}

	/*
	 * Get whether or not a pack has been received.
	 *
	 * This can be called before calling {@link #getPackSize()} to avoid causing
	 * {@code IllegalStateException} when the pack size was not set because no
	 * pack was received.
	 *
	 * @return true if a pack has been received.
	 * @since 5.6
	 */
	public virtual bool HasReceivedPack() {
		return packSize != null;
	}

	/*
	 * Get the size of the received pack file including the index size.
	 *
	 * This can only be called if the pack is already received.
	 *
	 * @return the size of the received pack including index size
	 * @throws java.lang.IllegalStateException
	 *             if called before the pack has been received
	 * @since 3.3
	 */
	public virtual long GetPackSize() {
		if (packSize != null) {
			return packSize.LongValue();
		}
		throw new System.InvalidOperationException(JGitText.Get().packSizeNotSetYet);
	}

	/*
	 * Get the commits from the client's shallow file.
	 *
	 * @return if the client is a shallow repository, the list of edge commits
	 *         that define the client's shallow boundary. Empty set if the
	 *         client is earlier than Git 1.9, or is a full clone.
	 * @since 7.7
	 */
	protected internal virtual Set<ObjectId> GetClientShallowCommits() {
		return clientShallowCommits;
	}

	/*
	 * Whether any commands to be executed have been read.
	 *
	 * @return {@code true} if any commands to be executed have been read.
	 */
	private bool HasCommands() {
		return !commands.IsEmpty();
	}

	/*
	 * Whether an error occurred that should be advertised.
	 *
	 * @return true if an error occurred that should be advertised.
	 */
	private bool HasError() {
		return advertiseError != null;
	}

	/*
	 * Initialize the instance with the given streams.
	 *
	 * Visible for out-of-tree subclasses (e.g. tests that need to set the
	 * streams without going through the {@link #service()} method).
	 *
	 * @param input
	 *            raw input to read client commands and pack data from. Caller
	 *            must ensure the input is buffered, otherwise read performance
	 *            may suffer.
	 * @param output
	 *            response back to the Git network client. Caller must ensure
	 *            the output is buffered, otherwise write performance may
	 *            suffer.
	 * @param messages
	 *            secondary "notice" channel to send additional messages out
	 *            through. When run over SSH this should be tied back to the
	 *            standard error channel of the command execution. For most
	 *            other network connections this should be null.
	 */
	protected internal virtual void Init(InputStream input, OutputStream output, OutputStream messages) {
		origOut = output;
		rawIn = input;
		rawOut = output;
		msgOut = messages;
		if (timeout > 0) {
			Thread caller = Thread.CurrentThread();
			timer = new InterruptTimer(caller.GetName() + "-Timer");
			//$NON-NLS-1$
			timeoutIn = new TimeoutInputStream(rawIn, timer);
			TimeoutOutputStream o = new TimeoutOutputStream(rawOut, timer);
			timeoutIn.SetTimeout(timeout * 1000);
			o.SetTimeout(timeout * 1000);
			rawIn = timeoutIn;
			rawOut = o;
		}
		pckIn = new PacketLineIn(rawIn);
		pckOut = new PacketLineOut(rawOut);
		pckOut.SetFlushOnEnd(false);
		enabledCapabilities = new HashMap<string, string>();
		commands = new ArrayList<ReceiveCommand>();
	}

	/*
	 * Get advertised refs, or the default if not explicitly advertised.
	 *
	 * @return advertised refs, or the default if not explicitly advertised.
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private Map<string, Ref> GetAdvertisedOrDefaultRefs() {
		if (refs == null) {
			SetAdvertisedRefs(null, null);
		}
		return refs;
	}

	/*
	 * Receive a pack from the stream and check connectivity if necessary.
	 *
	 * Visible for out-of-tree subclasses. Subclasses overriding this method
	 * should invoke this implementation, as it alters the instance state (e.g.
	 * it reads the pack from the input and parses it before running the
	 * connectivity checks).
	 *
	 * @throws java.io.IOException
	 *             an error occurred during unpacking or connectivity checking.
	 * @throws LargeObjectException
	 *             an large object needs to be opened for the check.
	 * @throws SubmoduleValidationException
	 *             fails to validate the submodule.
	 */
	protected internal virtual void ReceivePackAndCheckConnectivity() {
		Instant start = Instant.Now();
		DoReceivePack();
		timeReceiving = Duration.Between(start, Instant.Now()).ToMillis();
		if (NeedCheckConnectivity()) {
			CheckSubmodules();
			CheckConnectivity();
		}
		timeCheckingConnectivity = Duration.Between(start, Instant.Now()).ToMillis() - timeReceiving;
		parser = null;
	}

	/*
	 * Unlock the pack written by this object.
	 *
	 * @throws java.io.IOException
	 *             the pack could not be unlocked.
	 */
	private void UnlockPack() {
		if (packLock != null) {
			packLock.Unlock();
			packLock = null;
		}
	}

	/*
	 * Generate an advertisement of available refs and capabilities.
	 *
	 * @param adv
	 *            the advertisement formatter.
	 * @throws java.io.IOException
	 *             the formatter failed to write an advertisement.
	 * @throws org.eclipse.jgit.transport.ServiceMayNotContinueException
	 *             the hook denied advertisement.
	 */
	public virtual void SendAdvertisedRefs(RefAdvertiser adv) {
		if (advertiseError != null) {
			adv.WriteOne(Strings.Chars(GitProtocolConstants.PACKET_ERR + advertiseError));
			return;
		}
		try {
			advertiseRefsHook.AdvertiseRefs(this);
		}
		catch (ServiceMayNotContinueException fail) {
			if (fail.Message != null) {
				adv.WriteOne(Strings.Chars(GitProtocolConstants.PACKET_ERR + fail.Message));
				fail.SetOutput();
			}
			throw fail;
		}
		adv.Init(db);
		adv.AdvertiseCapability(GitProtocolConstants.CAPABILITY_SIDE_BAND_64K);
		adv.AdvertiseCapability(GitProtocolConstants.CAPABILITY_DELETE_REFS);
		adv.AdvertiseCapability(GitProtocolConstants.CAPABILITY_REPORT_STATUS);
		if (allowReceiveClientSID) {
			adv.AdvertiseCapability(GitProtocolConstants.OPTION_SESSION_ID);
		}
		if (allowQuiet) {
			adv.AdvertiseCapability(GitProtocolConstants.CAPABILITY_QUIET);
		}
		string nonce = GetPushCertificateParser().GetAdvertiseNonce();
		if (nonce != null) {
			adv.AdvertiseCapability(nonce);
		}
		if (db.GetRefDatabase().PerformsAtomicTransactions()) {
			adv.AdvertiseCapability(GitProtocolConstants.CAPABILITY_ATOMIC);
		}
		if (allowOfsDelta) {
			adv.AdvertiseCapability(GitProtocolConstants.CAPABILITY_OFS_DELTA);
		}
		if (allowPushOptions) {
			adv.AdvertiseCapability(GitProtocolConstants.CAPABILITY_PUSH_OPTIONS);
		}
		adv.AdvertiseCapability(GitProtocolConstants.OPTION_AGENT, UserAgent.Get());
		adv.Send(GetAdvertisedOrDefaultRefs().Values());
		foreach (ObjectId obj in advertisedHaves) {
			adv.AdvertiseHave(obj);
		}
		if (adv.IsEmpty()) {
			adv.AdvertiseId(ObjectId.ZeroId(), "capabilities^{}");
			//$NON-NLS-1$
		}
		adv.End();
	}

	/*
	 * Returns the statistics on the received pack if available. This should be
	 * called after {@link #receivePack} is called.
	 *
	 * @return ReceivedPackStatistics
	 * @since 4.6
	 */
	public virtual ReceivedPackStatistics GetReceivedPackStatistics() {
		return stats;
	}

	/*
	 * Extract the full list of refs from the ref-db.
	 *
	 * @return Map of all refname/ref
	 */
	private Map<string, Ref> GetAllRefs() {
		try {
			return db.GetRefDatabase().GetRefs().Stream().Collect<Map<string, Ref>, object>(Collectors.ToMap<Ref, string, Ref>(new FunctionLambda<Ref, string>((a0_) => a0_.GetName()), Function.Identity<Ref>()));
		}
		catch (System.IO.IOException e) {
			throw new UncheckedIOException(e);
		}
	}

	/*
	 * Receive a list of commands from the input.
	 *
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private void RecvCommands() {
		PacketLineIn pck = maxCommandBytes > 0 ? new PacketLineIn(rawIn, maxCommandBytes) : pckIn;
		PushCertificateParser certParser = GetPushCertificateParser();
		bool firstPkt = true;
		try {
			for (; ; ) {
				string line;
				try {
					line = pck.ReadString();
				}
				catch (System.IO.EndOfStreamException eof) {
					if (commands.IsEmpty()) {
						return;
					}
					throw eof;
				}
				if (PacketLineIn.IsEnd(line)) {
					break;
				}
				int len = GitProtocolConstants.PACKET_SHALLOW.Length + 40;
				if (line.Length >= len && line.StartsWithOrdinal(GitProtocolConstants.PACKET_SHALLOW)) {
					ParseShallow(line.SubstringTo(GitProtocolConstants.PACKET_SHALLOW.Length, len));
					continue;
				}
				if (firstPkt) {
					firstPkt = false;
					FirstCommand firstLine = FirstCommand.FromLine(line);
					enabledCapabilities = firstLine.GetCapabilities();
					line = firstLine.GetLine();
					EnableCapabilities();
					if (line.Equals(GitProtocolConstants.OPTION_PUSH_CERT)) {
						certParser.ReceiveHeader(pck, !IsBiDirectionalPipe());
						continue;
					}
				}
				if (line.Equals(PushCertificateParser.BEGIN_SIGNATURE)) {
					certParser.ReceiveSignature(pck);
					continue;
				}
				ReceiveCommand cmd = ParseCommand(line);
				if (cmd.GetRefName().Equals(Constants.HEAD)) {
					cmd.SetResult(ReceiveCommand.Result.REJECTED_CURRENT_BRANCH);
				}
				else {
					cmd.SetRef(refs.Get(cmd.GetRefName()));
				}
				commands.Add(cmd);
				if (certParser.Enabled()) {
					certParser.AddCommand(cmd);
				}
			}
			pushCert = certParser.Build();
			if (HasCommands()) {
				ReadPostCommands(pck);
			}
			// Verify that push options in the certificate match the post-command ones.
			if (pushCert != null) {
				ValidateCertificatePushOptions(pushCert.GetPushOptions(), pushOptions, commands);
			}
		}
		catch (System.Exception t) {
			DiscardCommands();
			throw t;
		}
	}

	private void DiscardCommands() {
		if (sideBand) {
			long max = maxDiscardBytes;
			if (max < 0) {
				max = JavaMath.Max(3 * maxCommandBytes, 3L << 20);
			}
			try {
				(new PacketLineIn(rawIn, max)).DiscardUntilEnd();
			}
			catch (System.IO.IOException e) {
				// Ignore read failures attempting to discard.
			}
		}
	}

	private void ParseShallow(string idStr) {
		ObjectId id;
		try {
			id = ObjectId.FromString(idStr);
		}
		catch (InvalidObjectIdException e) {
			throw new PackProtocolException(e.Message, e);
		}
		clientShallowCommits.Add(id);
	}

	/*
	 * Validates that push options in the certificate match the post-command
	 * push options. If they don't match, marks all commands as rejected.
	 * <p>
	 * This prevents tampering with signed push certificates by ensuring the
	 * options that were signed match exactly the options sent after the
	 * commands.
	 *
	 * @param certPushOptions
	 *            the push options from the certificate
	 * @param postCommandPushOptions
	 *            the push options sent after commands (may be null)
	 * @param commands
	 *            the list of commands to reject if validation fails
	 */
	internal static void ValidateCertificatePushOptions(List<string> certPushOptions, List<string> postCommandPushOptions, List<ReceiveCommand> commands) {
		List<string> postOptions = postCommandPushOptions == null ? Collections.EmptyList<string>() : postCommandPushOptions;
		if (!Objects.Equals(certPushOptions, postOptions)) {
			// Mark all commands as rejected like in C Git.
			foreach (ReceiveCommand cmd in commands) {
				cmd.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, JGitText.Get().pushCertificateInconsistentPushOptions);
			}
		}
	}

	/*
	 * @param in
	 *            request stream.
	 * @throws IOException
	 *             request line cannot be read.
	 */
	internal virtual void ReadPostCommands(PacketLineIn @in) {
		if (usePushOptions) {
			pushOptions = new ArrayList<string>(4);
			for (; ; ) {
				string option = @in.ReadString();
				if (PacketLineIn.IsEnd(option)) {
					break;
				}
				pushOptions.Add(option);
			}
		}
	}

	/*
	 * Enable capabilities based on a previously read capabilities line.
	 */
	private void EnableCapabilities() {
		reportStatus = IsCapabilityEnabled(GitProtocolConstants.CAPABILITY_REPORT_STATUS);
		usePushOptions = IsCapabilityEnabled(GitProtocolConstants.CAPABILITY_PUSH_OPTIONS);
		sideBand = IsCapabilityEnabled(GitProtocolConstants.CAPABILITY_SIDE_BAND_64K);
		quiet = allowQuiet && IsCapabilityEnabled(GitProtocolConstants.CAPABILITY_QUIET);
		clientSID = enabledCapabilities.Get(GitProtocolConstants.OPTION_SESSION_ID);
		if (sideBand) {
			OutputStream @out = rawOut;
			rawOut = new SideBandOutputStream(SideBandOutputStream.CH_DATA, SideBandOutputStream.MAX_BUF, @out);
			msgOut = new SideBandOutputStream(SideBandOutputStream.CH_PROGRESS, SideBandOutputStream.MAX_BUF, @out);
			errOut = new SideBandOutputStream(SideBandOutputStream.CH_ERROR, SideBandOutputStream.MAX_BUF, @out);
			pckOut = new PacketLineOut(rawOut);
			pckOut.SetFlushOnEnd(false);
		}
	}

	/*
	 * Check if the peer requested a capability.
	 *
	 * @param name
	 *            protocol name identifying the capability.
	 * @return true if the peer requested the capability to be enabled.
	 */
	private bool IsCapabilityEnabled(string name) {
		return enabledCapabilities.ContainsKey(name);
	}

	private void CheckRequestWasRead() {
		if (enabledCapabilities == null) {
			throw new RequestNotYetReadException();
		}
	}

	/*
	 * Whether a pack is expected based on the list of commands.
	 *
	 * @return {@code true} if a pack is expected based on the list of commands.
	 */
	private bool NeedPack() {
		foreach (ReceiveCommand cmd in commands) {
			if (cmd.GetType() != ReceiveCommand.Type.DELETE) {
				return true;
			}
		}
		return false;
	}

	/*
	 * Receive a pack from the input and store it in the repository.
	 *
	 * @throws IOException
	 *             an error occurred reading or indexing the pack.
	 */
	private void DoReceivePack() {
		// It might take the client a while to pack the objects it needs
		// to send to us. We should increase our timeout so we don't
		// abort while the client is computing.
		//
		if (timeoutIn != null) {
			timeoutIn.SetTimeout(10 * timeout * 1000);
		}
		ProgressMonitor receiving = NullProgressMonitor.INSTANCE;
		ProgressMonitor resolving = NullProgressMonitor.INSTANCE;
		if (sideBand && !quiet) {
			resolving = new SideBandProgressMonitor(msgOut);
		}
		using (ObjectInserter ins = db.NewObjectInserter())
		{
			string lockMsg = "jgit receive-pack";
			//$NON-NLS-1$
			if (GetRefLogIdent() != null) {
				lockMsg += " from " + GetRefLogIdent().ToExternalString();
			}
			//$NON-NLS-1$
			parser = ins.NewPackParser(PackInputStream());
			parser.SetAllowThin(true);
			parser.SetNeedNewObjectIds(checkReferencedAreReachable || retainParsedObjectIDs);
			parser.SetNeedBaseObjectIds(checkReferencedAreReachable);
			parser.SetCheckEofAfterPackFooter(!biDirectionalPipe && !IsExpectDataAfterPackFooter());
			parser.SetExpectDataAfterPackFooter(IsExpectDataAfterPackFooter());
			parser.SetObjectChecker(objectChecker);
			parser.SetLockMessage(lockMsg);
			parser.SetMaxObjectSizeLimit(maxObjectSizeLimit);
			packLock = parser.Parse(receiving, resolving);
			packSize = Long.ValueOf(parser.GetPackSize());
			stats = parser.GetReceivedPackStatistics();
			ins.Flush();
		}
		if (timeoutIn != null) {
			timeoutIn.SetTimeout(timeout * 1000);
		}
	}

	internal sealed class LimitedInputStream_2 : LimitedInputStream {
		internal LimitedInputStream_2(ReceivePack outer_, InputStream base0_, long base1_) : base(base0_, base1_) {
			this.outer_ = outer_;
		}

		protected internal override void LimitExceeded() {
			throw new TooLargePackException(limit);
		}

		internal readonly ReceivePack outer_;
	}

	private InputStream PackInputStream() {
		InputStream packIn = rawIn;
		if (maxPackSizeLimit >= 0) {
			packIn = new LimitedInputStream_2(this, packIn, maxPackSizeLimit);
		}
		return packIn;
	}

	private bool NeedCheckConnectivity() {
		return IsCheckReceivedObjects() || IsCheckReferencedObjectsAreReachable() || !GetClientShallowCommits().IsEmpty();
	}

	private void CheckSubmodules() {
		ObjectDatabase odb = db.GetObjectDatabase();
		if (objectChecker == null) {
			return;
		}
		foreach (GitmoduleEntry entry in objectChecker.GetGitsubmodules()) {
			AnyObjectId blobId = entry.GetBlobId();
			ObjectLoader blob = odb.Open(blobId, Constants.OBJ_BLOB);
			SubmoduleValidator.AssertValidGitModulesFile(Strings.New(blob.GetBytes(), StandardCharsets.UTF_8));
		}
	}

	private void CheckConnectivity() {
		ProgressMonitor checking = NullProgressMonitor.INSTANCE;
		if (sideBand && !quiet) {
			SideBandProgressMonitor m = new SideBandProgressMonitor(msgOut);
			m.SetDelayStart(750, TimeUnit.MILLISECONDS);
			checking = m;
		}
		connectivityChecker.CheckConnectivity(CreateConnectivityCheckInfo(), advertisedHaves, checking);
	}

	private ConnectivityChecker.ConnectivityCheckInfo CreateConnectivityCheckInfo() {
		ConnectivityChecker.ConnectivityCheckInfo info = new ConnectivityChecker.ConnectivityCheckInfo();
		info.SetCheckObjects(checkReferencedAreReachable);
		info.SetCommands(GetAllCommands());
		info.SetRepository(db);
		info.SetParser(parser);
		info.SetWalk(walk);
		return info;
	}

	/*
	 * Validate the command list.
	 */
	private void ValidateCommands() {
		foreach (ReceiveCommand cmd in commands) {
			Ref @ref = cmd.GetRef();
			if (cmd.GetResult() != ReceiveCommand.Result.NOT_ATTEMPTED) {
				continue;
			}
			if (cmd.GetType() == ReceiveCommand.Type.DELETE) {
				if (!IsAllowDeletes()) {
					// Deletes are not supported on this repository.
					cmd.SetResult(ReceiveCommand.Result.REJECTED_NODELETE);
					continue;
				}
				if (!IsAllowBranchDeletes() && @ref.GetName().StartsWithOrdinal(Constants.R_HEADS)) {
					// Branches cannot be deleted, but other refs can.
					cmd.SetResult(ReceiveCommand.Result.REJECTED_NODELETE);
					continue;
				}
			}
			if (cmd.GetType() == ReceiveCommand.Type.CREATE) {
				if (!IsAllowCreates()) {
					cmd.SetResult(ReceiveCommand.Result.REJECTED_NOCREATE);
					continue;
				}
				if (@ref != null && !IsAllowNonFastForwards()) {
					// Creation over an existing ref is certainly not going
					// to be a fast-forward update. We can reject it early.
					//
					cmd.SetResult(ReceiveCommand.Result.REJECTED_NONFASTFORWARD);
					continue;
				}
				if (cmd.GetRefName().StartsWithOrdinal(Constants.R_REFS) && !Repository.IsValidRefName(cmd.GetRefName().Substring(Constants.R_REFS.Length))) {
					// Reject the creation of one level references such as
					// refs/master to match cgit implementation.
					cmd.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, JGitText.Get().funnyRefname);
					continue;
				}
				if (@ref != null) {
					// A well behaved client shouldn't have sent us a
					// create command for a ref we advertised to it.
					//
					cmd.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, JGitText.Get().refAlreadyExists);
					continue;
				}
			}
			if (cmd.GetType() == ReceiveCommand.Type.DELETE && @ref != null) {
				ObjectId id = @ref.GetObjectId();
				if (id == null) {
					id = ObjectId.ZeroId();
				}
				if (!ObjectId.ZeroId().Equals(cmd.GetOldId()) && !id.Equals(cmd.GetOldId())) {
					// Delete commands can be sent with the old id matching our
					// advertised value, *OR* with the old id being 0{40}. Any
					// other requested old id is invalid.
					//
					cmd.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, JGitText.Get().invalidOldIdSent);
					continue;
				}
			}
			if (cmd.GetType() == ReceiveCommand.Type.UPDATE) {
				if (@ref == null) {
					// The ref must have been advertised in order to be updated.
					//
					cmd.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, JGitText.Get().noSuchRef);
					continue;
				}
				ObjectId id = @ref.GetObjectId();
				if (id == null) {
					// We cannot update unborn branch
					cmd.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, JGitText.Get().cannotUpdateUnbornBranch);
					continue;
				}
				if (!id.Equals(cmd.GetOldId())) {
					// A properly functioning client will send the same
					// object id we advertised.
					//
					cmd.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, JGitText.Get().invalidOldIdSent);
					continue;
				}
				// Is this possibly a non-fast-forward style update?
				//
				RevObject oldObj;
				RevObject newObj;
				try {
					oldObj = walk.ParseAny(cmd.GetOldId());
				}
				catch (System.IO.IOException e) {
					receiveCommandErrorHandler.HandleOldIdValidationException(cmd, e);
					continue;
				}
				try {
					newObj = walk.ParseAny(cmd.GetNewId());
				}
				catch (System.IO.IOException e) {
					receiveCommandErrorHandler.HandleNewIdValidationException(cmd, e);
					continue;
				}
				if (oldObj is RevCommit && newObj is RevCommit) {
					try {
						if (walk.IsMergedInto((RevCommit)oldObj, (RevCommit)newObj)) {
							cmd.SetTypeFastForwardUpdate();
						}
						else {
							cmd.SetType(ReceiveCommand.Type.UPDATE_NONFASTFORWARD);
						}
					}
					catch (System.IO.IOException e) {
						receiveCommandErrorHandler.HandleFastForwardCheckException(cmd, e);
					}
				}
				else {
					cmd.SetType(ReceiveCommand.Type.UPDATE_NONFASTFORWARD);
				}
				if (cmd.GetType() == ReceiveCommand.Type.UPDATE_NONFASTFORWARD && !IsAllowNonFastForwards()) {
					cmd.SetResult(ReceiveCommand.Result.REJECTED_NONFASTFORWARD);
					continue;
				}
			}
			if (!cmd.GetRefName().StartsWithOrdinal(Constants.R_REFS)) {
				cmd.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, JGitText.Get().funnyRefname);
			}
			if (!Repository.IsValidRefName(cmd.GetRefName()) && !(cmd.GetType() == ReceiveCommand.Type.DELETE && Repository.IsValidRefName(cmd.GetRefName().Substring(Constants.R_REFS.Length)))) {
				cmd.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, JGitText.Get().funnyRefname);
			}
		}
	}

	/*
	 * Whether any commands have been rejected so far.
	 *
	 * @return if any commands have been rejected so far.
	 */
	private bool AnyRejects() {
		foreach (ReceiveCommand cmd in commands) {
			if (cmd.GetResult() != ReceiveCommand.Result.NOT_ATTEMPTED && cmd.GetResult() != ReceiveCommand.Result.OK) {
				return true;
			}
		}
		return false;
	}

	/*
	 * Set the result to fail for any command that was not processed yet.
	 *
	 */
	private void FailPendingCommands() {
		ReceiveCommand.Abort(commands);
	}

	/*
	 * Filter the list of commands according to result.
	 *
	 * @param want
	 *            desired status to filter by.
	 * @return a copy of the command list containing only those commands with
	 *         the desired status.
	 * @since 5.7
	 */
	protected internal virtual List<ReceiveCommand> FilterCommands(ReceiveCommand.Result want) {
		return ReceiveCommand.Filter(commands, want);
	}

	/*
	 * Execute commands to update references.
	 * @since 5.7
	 */
	protected internal virtual void ExecuteCommands() {
		List<ReceiveCommand> toApply = FilterCommands(ReceiveCommand.Result.NOT_ATTEMPTED);
		if (toApply.IsEmpty()) {
			return;
		}
		ProgressMonitor updating = NullProgressMonitor.INSTANCE;
		if (sideBand) {
			SideBandProgressMonitor pm = new SideBandProgressMonitor(msgOut);
			pm.SetDelayStart(250, TimeUnit.MILLISECONDS);
			updating = pm;
		}
		BatchRefUpdate batch = db.GetRefDatabase().NewBatchUpdate();
		batch.SetAllowNonFastForwards(IsAllowNonFastForwards());
		batch.SetAtomic(IsAtomic());
		batch.SetRefLogIdent(GetRefLogIdent());
		batch.SetRefLogMessage("push", true);
		//$NON-NLS-1$
		batch.AddCommand(toApply);
		try {
			batch.SetPushCertificate(GetPushCertificate());
			batch.Execute(walk, updating);
		}
		catch (System.IO.IOException e) {
			receiveCommandErrorHandler.HandleBatchRefUpdateException(toApply, e);
		}
	}

	internal sealed class Reporter_3 : ReceivePack.Reporter {
		internal Reporter_3(ReceivePack outer_) {
			this.outer_ = outer_;
		}

		internal override void SendString(string s) {
			if (outer_.reportStatus) {
				outer_.pckOut.WriteString(s + '\n');
			}
			else if (outer_.msgOut != null) {
				outer_.msgOut.Write(Constants.Encode(s + '\n'));
			}
		}

		internal readonly ReceivePack outer_;
	}

	/*
	 * Send a status report.
	 *
	 * @param unpackError
	 *            an error that occurred during unpacking, or {@code null}
	 * @throws java.io.IOException
	 *             an error occurred writing the status report.
	 * @since 5.6
	 */
	private void SendStatusReport(System.Exception unpackError) {
		ReceivePack.Reporter @out = new Reporter_3(this);
		try {
			if (unpackError != null) {
				@out.SendString("unpack error " + unpackError.Message);
				//$NON-NLS-1$
				if (reportStatus) {
					foreach (ReceiveCommand cmd in commands) {
						@out.SendString("ng " + cmd.GetRefName() + " n/a (unpacker error)");
						//$NON-NLS-1$
					}
				}
				return;
			}
			if (reportStatus) {
				@out.SendString("unpack ok");
				//$NON-NLS-1$
			}
			foreach (ReceiveCommand cmd in commands) {
				if (cmd.GetResult() == ReceiveCommand.Result.OK) {
					if (reportStatus) {
						@out.SendString("ok " + cmd.GetRefName());
						//$NON-NLS-1$
					}
					continue;
				}
				StringBuilder r = new StringBuilder();
				if (reportStatus) {
					r.Append("ng ").Append(cmd.GetRefName()).Append(" ");
					//$NON-NLS-1$ //$NON-NLS-2$
				}
				else {
					r.Append(" ! [rejected] ").Append(cmd.GetRefName()).Append(" (");
					//$NON-NLS-1$
				}
				if (cmd.GetResult() == ReceiveCommand.Result.REJECTED_MISSING_OBJECT) {
					if (cmd.GetMessage() == null) {
						r.Append("missing object(s)");
					}
					else if (cmd.GetMessage().Length == Constants.OBJECT_ID_STRING_LENGTH) {
						// TODO: Using get/setMessage to store an OID is a
						// misuse. The caller should set a full error message.
						r.Append("object ");
						//$NON-NLS-1$
						r.Append(cmd.GetMessage());
						r.Append(" missing");
						//$NON-NLS-1$
					}
					else {
						r.Append(cmd.GetMessage());
					}
				}
				else if (cmd.GetMessage() != null) {
					r.Append(cmd.GetMessage());
				}
				else {
					switch (cmd.GetResult().Ordinal()) {
					case 0 /* NOT_ATTEMPTED */:
						r.Append("server bug; ref not processed");
						//$NON-NLS-1$
						break;
					case 1 /* REJECTED_NOCREATE */:
						r.Append("creation prohibited");
						//$NON-NLS-1$
						break;
					case 2 /* REJECTED_NODELETE */:
						r.Append("deletion prohibited");
						//$NON-NLS-1$
						break;
					case 3 /* REJECTED_NONFASTFORWARD */:
						r.Append("non-fast forward");
						//$NON-NLS-1$
						break;
					case 4 /* REJECTED_CURRENT_BRANCH */:
						r.Append("branch is currently checked out");
						//$NON-NLS-1$
						break;
					case 6 /* REJECTED_OTHER_REASON */:
						r.Append("unspecified reason");
						//$NON-NLS-1$
						break;
					case 7 /* LOCK_FAILURE */:
						r.Append("failed to lock");
						//$NON-NLS-1$
						break;
					case 5 /* REJECTED_MISSING_OBJECT */:
					case 8 /* OK */:
						// We shouldn't have reached this case (see 'ok' case
						// above and if-statement above).
						throw new AssertionError();
					}
				}
				if (!reportStatus) {
					r.Append(")");
					//$NON-NLS-1$
				}
				@out.SendString(r.ToString());
			}
		}
		finally {
			if (reportStatus) {
				pckOut.End();
			}
		}
	}

	/*
	 * Close and flush (if necessary) the underlying streams.
	 *
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private void Close() {
		if (sideBand) {
			// If we are using side band, we need to send a final
			// flush-pkt to tell the remote peer the side band is
			// complete and it should stop decoding. We need to
			// use the original output stream as rawOut is now the
			// side band data channel.
			//
			((SideBandOutputStream)msgOut).FlushBuffer();
			((SideBandOutputStream)rawOut).FlushBuffer();
			PacketLineOut plo = new PacketLineOut(origOut);
			plo.SetFlushOnEnd(false);
			plo.End();
		}
		if (biDirectionalPipe) {
			// If this was a native git connection, flush the pipe for
			// the caller. For smart HTTP we don't do this flush and
			// instead let the higher level HTTP servlet code do it.
			//
			if (!sideBand && msgOut != null) {
				msgOut.Flush();
			}
			rawOut.Flush();
		}
	}

	/*
	 * Release any resources used by this object.
	 *
	 * @throws java.io.IOException
	 *             the pack could not be unlocked.
	 */
	private void Release() {
		walk.Close();
		UnlockPack();
		timeoutIn = null;
		rawIn = null;
		rawOut = null;
		msgOut = null;
		pckIn = null;
		pckOut = null;
		refs = null;
		// Keep the capabilities. If responses are sent after this release
		// we need to remember at least whether sideband communication has to be
		// used
		commands = null;
		if (timer != null) {
			try {
				timer.Terminate();
			}
			finally {
				timer = null;
			}
		}
	}

	/* Interface for reporting status messages. */
	internal abstract class Reporter {
		internal abstract void SendString(string s);
	}

	/*
	 * Get the push certificate used to verify the pusher's identity.
	 * <p>
	 * Only valid after commands are read from the wire.
	 *
	 * @return the parsed certificate, or null if push certificates are disabled
	 *         or no cert was presented by the client.
	 * @since 4.1
	 */
	public virtual PushCertificate GetPushCertificate() {
		return pushCert;
	}

	/*
	 * Set the push certificate used to verify the pusher's identity.
	 * <p>
	 * Should only be called if reconstructing an instance without going through
	 * the normal {@link #recvCommands()} flow.
	 *
	 * @param cert
	 *            the push certificate to set.
	 * @since 4.1
	 */
	public virtual void SetPushCertificate(PushCertificate cert) {
		pushCert = cert;
	}

	/*
	 * Gets an unmodifiable view of the option strings associated with the push.
	 *
	 * @return an unmodifiable view of pushOptions, or null (if pushOptions is).
	 * @since 4.5
	 */
	public virtual List<string> GetPushOptions() {
		if (IsAllowPushOptions() && usePushOptions) {
			return Collections.UnmodifiableList<string>(pushOptions);
		}
		// The client doesn't support push options. Return null to
		// distinguish this from the case where the client declared support
		// for push options and sent an empty list of them.
		return null;
	}

	/*
	 * Set the push options supplied by the client.
	 * <p>
	 * Should only be called if reconstructing an instance without going through
	 * the normal {@link #recvCommands()} flow.
	 *
	 * @param options
	 *            the list of options supplied by the client. The
	 *            {@code ReceivePack} instance takes ownership of this list.
	 *            Callers are encouraged to first create a copy if the list may
	 *            be modified later.
	 * @since 4.5
	 */
	public virtual void SetPushOptions(List<string> options) {
		usePushOptions = options != null;
		pushOptions = options;
	}

	/*
	 * Get the hook invoked before updates occur.
	 *
	 * @return the hook invoked before updates occur.
	 */
	public virtual PreReceiveHook GetPreReceiveHook() {
		return preReceive;
	}

	/*
	 * Set the hook which is invoked prior to commands being executed.
	 * <p>
	 * Only valid commands (those which have no obvious errors according to the
	 * received input and this instance's configuration) are passed into the
	 * hook. The hook may mark a command with a result of any value other than
	 * {@link org.eclipse.jgit.transport.ReceiveCommand.Result#NOT_ATTEMPTED} to
	 * block its execution.
	 * <p>
	 * The hook may be called with an empty command collection if the current
	 * set is completely invalid.
	 *
	 * @param h
	 *            the hook instance; may be null to disable the hook.
	 */
	public virtual void SetPreReceiveHook(PreReceiveHook h) {
		preReceive = h != null ? h : PreReceiveHook.NULL;
	}

	/*
	 * Get the hook invoked after updates occur.
	 *
	 * @return the hook invoked after updates occur.
	 */
	public virtual PostReceiveHook GetPostReceiveHook() {
		return postReceive;
	}

	/*
	 * Set the hook which is invoked after commands are executed.
	 * <p>
	 * Only successful commands (type is
	 * {@link org.eclipse.jgit.transport.ReceiveCommand.Result#OK}) are passed
	 * into the hook. The hook may be called with an empty command collection if
	 * the current set all resulted in an error.
	 *
	 * @param h
	 *            the hook instance; may be null to disable the hook.
	 */
	public virtual void SetPostReceiveHook(PostReceiveHook h) {
		postReceive = h != null ? h : PostReceiveHook.NULL;
	}

	/*
	 * Get the current unpack error handler.
	 *
	 * @return the current unpack error handler.
	 * @since 5.8
	 */
	public virtual UnpackErrorHandler GetUnpackErrorHandler() {
		return unpackErrorHandler;
	}

	/*
	 * Set the unpackErrorHandler
	 *
	 * @param unpackErrorHandler
	 *            the unpackErrorHandler
	 * @since 5.7
	 */
	public virtual void SetUnpackErrorHandler(UnpackErrorHandler unpackErrorHandler) {
		this.unpackErrorHandler = unpackErrorHandler;
	}

	/*
	 * Get the client session-id
	 *
	 * @return The client session-id.
	 * @since 6.4
	 */
	public virtual string GetClientSID() {
		return clientSID;
	}

	/*
	 * Execute the receive task on the socket.
	 *
	 * @param input
	 *            raw input to read client commands and pack data from. Caller
	 *            must ensure the input is buffered, otherwise read performance
	 *            may suffer.
	 * @param output
	 *            response back to the Git network client. Caller must ensure
	 *            the output is buffered, otherwise write performance may
	 *            suffer.
	 * @param messages
	 *            secondary "notice" channel to send additional messages out
	 *            through. When run over SSH this should be tied back to the
	 *            standard error channel of the command execution. For most
	 *            other network connections this should be null.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void Receive(InputStream input, OutputStream output, OutputStream messages) {
		Init(input, output, messages);
		try {
			Service();
		}
		catch (PackProtocolException e) {
			FatalError(e.Message);
			throw e;
		}
		catch (PacketLineIn.InputOverLimitIOException e) {
			string msg = JGitText.Get().tooManyCommands;
			FatalError(msg);
			throw new PackProtocolException(msg, e);
		}
		finally {
			try {
				Close();
			}
			finally {
				Release();
			}
		}
	}

	/*
	 * Execute the receive task on the socket.
	 *
	 * <p>
	 * Same as {@link #receive}, but the exceptions are not reported to the
	 * client yet.
	 *
	 * @param input
	 *            raw input to read client commands and pack data from. Caller
	 *            must ensure the input is buffered, otherwise read performance
	 *            may suffer.
	 * @param output
	 *            response back to the Git network client. Caller must ensure
	 *            the output is buffered, otherwise write performance may
	 *            suffer.
	 * @param messages
	 *            secondary "notice" channel to send additional messages out
	 *            through. When run over SSH this should be tied back to the
	 *            standard error channel of the command execution. For most
	 *            other network connections this should be null.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 5.7
	 */
	public virtual void ReceiveWithExceptionPropagation(InputStream input, OutputStream output, OutputStream messages) {
		Init(input, output, messages);
		try {
			Service();
		}
		finally {
			try {
				Close();
			}
			finally {
				Release();
			}
		}
	}

	private void Service() {
		Instant startNegotiating = Instant.Now();
		if (IsBiDirectionalPipe()) {
			SendAdvertisedRefs(new RefAdvertiser.PacketLineOutRefAdvertiser(pckOut));
			pckOut.Flush();
		}
		else {
			GetAdvertisedOrDefaultRefs();
		}
		if (HasError()) {
			return;
		}
		RecvCommands();
		long timeNegotiating = Duration.Between(startNegotiating, Instant.Now()).ToMillis();
		if (HasCommands()) {
			using (ReceivePack.PostReceiveExecutor _ = new ReceivePack.PostReceiveExecutor(this))
			{
				if (NeedPack()) {
					try {
						ReceivePackAndCheckConnectivity();
					}
					catch (System.IO.IOException err) {
						UnlockPack();
						unpackErrorHandler.HandleUnpackException(err);
						throw new UnpackException(err);
					}
					catch (System.Exception err) when (Sharpen.Throwables.IsRuntime(err)) {
						UnlockPack();
						unpackErrorHandler.HandleUnpackException(err);
						throw new UnpackException(err);
					}
					catch (SubmoduleValidator.SubmoduleValidationException err) {
						UnlockPack();
						unpackErrorHandler.HandleUnpackException(err);
						throw new UnpackException(err);
					}
					catch (System.Exception err) when (Sharpen.Throwables.IsError(err)) {
						UnlockPack();
						unpackErrorHandler.HandleUnpackException(err);
						throw new UnpackException(err);
					}
				}
				Instant startProcessing = Instant.Now();
				long timePreReceiveHooks = 0;
				try {
					SetAtomic(IsCapabilityEnabled(GitProtocolConstants.CAPABILITY_ATOMIC));
					ValidateCommands();
					if (atomic && AnyRejects()) {
						FailPendingCommands();
					}
					Instant startPreReceive = Instant.Now();
					preReceive.OnPreReceive(this, FilterCommands(ReceiveCommand.Result.NOT_ATTEMPTED));
					timePreReceiveHooks = Duration.Between(startPreReceive, Instant.Now()).ToMillis();
					if (atomic && AnyRejects()) {
						FailPendingCommands();
					}
					ExecuteCommands();
				}
				finally {
					UnlockPack();
				}
				long timeProcessingCommands = Duration.Between(startProcessing, Instant.Now()).ToMillis() - timePreReceiveHooks;
				ReceivedPackStatistics.Builder statsBuilder = stats != null ? ReceivedPackStatistics.Builder.ToBuilder(stats) : new ReceivedPackStatistics.Builder();
				stats = statsBuilder.SetTimeNegotiating(timeNegotiating).SetTimeReceiving(timeReceiving).SetTimeCheckingConnectivity(timeCheckingConnectivity).SetTimePreReceiveHooks(timePreReceiveHooks).SetTimeProcessingCommands(timeProcessingCommands).Build();
				SendStatusReport(null);
			}
			AutoGc();
		}
	}

	private void AutoGc() {
		Repository repo = GetRepository();
		if (!repo.GetConfig().GetBoolean(ConfigConstants.CONFIG_RECEIVE_SECTION, ConfigConstants.CONFIG_KEY_AUTOGC, true)) {
			return;
		}
		repo.AutoGC(NullProgressMonitor.INSTANCE);
	}

	internal static ReceiveCommand ParseCommand(string line) {
		if (line == null || line.Length < 83) {
			throw new PackProtocolException(JGitText.Get().errorInvalidProtocolWantedOldNewRef);
		}
		string oldStr = line.SubstringTo(0, 40);
		string newStr = line.SubstringTo(41, 81);
		ObjectId oldId;
		ObjectId newId;
		try {
			oldId = ObjectId.FromString(oldStr);
			newId = ObjectId.FromString(newStr);
		}
		catch (InvalidObjectIdException e) {
			throw new PackProtocolException(JGitText.Get().errorInvalidProtocolWantedOldNewRef, e);
		}
		string name = line.Substring(82);
		if (!Repository.IsValidRefName(name)) {
			throw new PackProtocolException(JGitText.Get().errorInvalidProtocolWantedOldNewRef);
		}
		return new ReceiveCommand(oldId, newId, name);
	}

	internal class PostReceiveExecutor : AutoCloseable {
		public virtual void Close() {
			outer_.postReceive.OnPostReceive(this.outer_, outer_.FilterCommands(ReceiveCommand.Result.OK));
		}

		public PostReceiveExecutor(ReceivePack outer_) {
			this.outer_ = outer_;
		}

		internal readonly ReceivePack outer_;
	}

	internal class DefaultUnpackErrorHandler : UnpackErrorHandler {
		public virtual void HandleUnpackException(System.Exception t) {
			outer_.SendStatusReport(t);
		}

		public DefaultUnpackErrorHandler(ReceivePack outer_) {
			this.outer_ = outer_;
		}

		internal readonly ReceivePack outer_;
	}

	private void Init_() {
		msgOutWrapper = new ReceivePack.MessageOutputWrapper(this);
		receiveCommandErrorHandler = new ReceiveCommandErrorHandler_1(this);
		unpackErrorHandler = new ReceivePack.DefaultUnpackErrorHandler(this);
	}
}
