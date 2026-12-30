/*
 * Copyright (C) 2008, 2022 Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using AsyncRevObjectQueue = NGit.Revwalk.AsyncRevObjectQueue;
using CachedPackUriProvider = NGit.Internal.Storage.Pack.CachedPackUriProvider;
using CommitTimeRevFilter = NGit.Revwalk.Filter.CommitTimeRevFilter;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using DepthWalk = NGit.Revwalk.DepthWalk;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using InterruptTimer = NGit.Util.Io.InterruptTimer;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NullOutputStream = NGit.Util.Io.NullOutputStream;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ObjectReachabilityChecker = NGit.Revwalk.ObjectReachabilityChecker;
using ObjectReader = NGit.ObjectReader;
using ObjectWalk = NGit.Revwalk.ObjectWalk;
using PackConfig = NGit.Storage.Pack.PackConfig;
using PackProtocolException = NGit.Errors.PackProtocolException;
using PackStatistics = NGit.Storage.Pack.PackStatistics;
using PackWriter = NGit.Internal.Storage.Pack.PackWriter;
using ProgressMonitor = NGit.ProgressMonitor;
using ReachabilityChecker = NGit.Revwalk.ReachabilityChecker;
using Ref = NGit.Ref;
using RefDatabase = NGit.RefDatabase;
using RefMap = NGit.Util.RefMap;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFlag = NGit.Revwalk.RevFlag;
using RevFlagSet = NGit.Revwalk.RevFlagSet;
using RevObject = NGit.Revwalk.RevObject;
using RevTag = NGit.Revwalk.RevTag;
using RevWalk = NGit.Revwalk.RevWalk;
using TimeoutInputStream = NGit.Util.Io.TimeoutInputStream;
using TimeoutOutputStream = NGit.Util.Io.TimeoutOutputStream;

/*
 * Implements the server side of a fetch connection, transmitting objects.
 */
public class UploadPack : Closeable {
	/* Policy the server uses to validate client requests */
	public class RequestPolicy : Sharpen.Enum {
		/* Client may only ask for objects the server advertised a reference for. */
		public static readonly RequestPolicy ADVERTISED = (RequestPolicy)new RequestPolicy(0x08).Init("ADVERTISED", 0);

		/*
		 * Client may ask for any commit reachable from a reference advertised by
		 * the server.
		 */
		public static readonly RequestPolicy REACHABLE_COMMIT = (RequestPolicy)new RequestPolicy(0x02).Init("REACHABLE_COMMIT", 1);

		/*
		 * Client may ask for objects that are the tip of any reference, even if not
		 * advertised.
		 * <p>
		 * This may happen, for example, when a custom {@link RefFilter} is set.
		 *
		 * @since 3.1
		 */
		public static readonly RequestPolicy TIP = (RequestPolicy)new RequestPolicy(0x01).Init("TIP", 2);

		/*
		 * Client may ask for any commit reachable from any reference, even if that
		 * reference wasn't advertised, implies REACHABLE_COMMIT and TIP.
		 *
		 * @since 3.1
		 */
		public static readonly RequestPolicy REACHABLE_COMMIT_TIP = (RequestPolicy)new RequestPolicy(0x03).Init("REACHABLE_COMMIT_TIP", 3);

		/* Client may ask for any SHA-1 in the repository, implies REACHABLE_COMMIT_TIP. */
		public static readonly RequestPolicy ANY = (RequestPolicy)new RequestPolicy(0x07).Init("ANY", 4);

		private static readonly RequestPolicy[] values_ = { ADVERTISED, REACHABLE_COMMIT, TIP, REACHABLE_COMMIT_TIP, ANY };

		public static RequestPolicy[] Values() {
			return (RequestPolicy[])values_.Clone();
		}

		public static RequestPolicy ValueOf(string name) {
			return (RequestPolicy)Sharpen.Enum.ValueOf(typeof(RequestPolicy), name);
		}

		internal readonly int bitmask;

		internal RequestPolicy(int bitmask) {
			this.bitmask = bitmask;
		}

		/*
		 * Check if the current policy implies another, based on its bitmask.
		 *
		 * @param implied
		 *            the implied policy based on its bitmask.
		 * @return true if the policy is implied.
		 * @since 6.10.1
		 */
		public virtual bool Implies(UploadPack.RequestPolicy implied) {
			return (bitmask & implied.bitmask) != 0;
		}
	}

	/*
	 * Validator for client requests.
	 *
	 * @since 3.1
	 */
	public interface RequestValidator {
		/*
		 * Check a list of client wants against the request policy.
		 *
		 * @param up
		 *            {@link UploadPack} instance.
		 * @param wants
		 *            objects the client requested that were not advertised.
		 *
		 * @throws PackProtocolException
		 *            if one or more wants is not valid.
		 * @throws IOException
		 *            if a low-level exception occurred.
		 * @since 3.1
		 */
		void CheckWants(UploadPack up, List<ObjectId> wants);

		/*
		 * Returns whether this validator requires {@link UploadPack} to compute
		 * the set of advertised references before validating wants.
		 *
		 * <p>
		 * Validators that only permit objects reachable from advertised
		 * references (such as {@link AdvertisedRequestValidator} and
		 * {@link ReachableCommitRequestValidator}) return {@code true}.
		 * Validators that may permit unadvertised objects (such as
		 * {@link TipRequestValidator},
		 * {@link ReachableCommitTipRequestValidator}, and
		 * {@link AnyRequestValidator}) return {@code false}, allowing
		 * {@link UploadPack} to avoid loading the full reference advertisement
		 * when it is not needed.
		 *
		 * @return {@code true} if advertised references must be computed for
		 *         validation (default); {@code false} if this validator does
		 *         not depend on advertised references.
		 * @since 8.0
		 */
		bool RequiresAdvertisedRefs() {
			return true;
		}
	}

	public sealed class RequestValidatorLambda(System.Action<UploadPack, List<ObjectId>> body) : RequestValidator {
		public void CheckWants(UploadPack a0, List<ObjectId> a1) {
			body(a0, a1);
		}
	}

	/*
	 * {@link java.util.function.Consumer} doesn't allow throwing checked
	 * exceptions. Define our own to propagate IOExceptions.
	 *
	 * @param <R>
	 *            input argument
	 */
	internal interface IOConsumer<R> {
		void Accept(R t);
	}

	internal sealed class IOConsumerLambda<R>(System.Action<R> body) : IOConsumer<R> {
		public void Accept(R a0) {
			body(a0);
		}
	}

	/* Database we read the objects from. */
	private readonly Repository db;

	/* Revision traversal support over {@link #db}. */
	private readonly RevWalk walk;

	/* Configuration to pass into the PackWriter. */
	private PackConfig packConfig;

	/* Configuration for various transfer options. */
	private TransferConfig transferConfig;

	/* Timeout in seconds to wait for client interaction. */
	private int timeout;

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

	/* Timer to manage {@link #timeout}. */
	private InterruptTimer timer;

	/*
	 * Whether the client requested to use protocol V2 through a side
	 * channel (such as the Git-Protocol HTTP header).
	 */
	private bool clientRequestedV2;

	private InputStream rawIn;

	private UploadPack.ResponseBufferedOutputStream rawOut;

	private PacketLineIn pckIn;

	private OutputStream msgOut = NullOutputStream.INSTANCE;

	private UploadPack.ErrorWriter errOut;

	/*
	 * Refs eligible for advertising to the client, set using
	 * {@link #setAdvertisedRefs}.
	 */
	private Map<string, Ref> refs;

	/* Hook used while processing Git protocol v2 requests. */
	private ProtocolV2Hook protocolV2Hook = ProtocolV2Hook.DEFAULT;

	/* Hook used while advertising the refs to the client. */
	private AdvertiseRefsHook advertiseRefsHook = AdvertiseRefsHook.DEFAULT;

	/* Whether the {@link #advertiseRefsHook} has been invoked. */
	private bool advertiseRefsHookCalled;

	/* Filter used while advertising the refs to the client. */
	private RefFilter refFilter = RefFilter.DEFAULT;

	/* Hook handling the various upload phases. */
	private PreUploadHook preUploadHook = PreUploadHook.NULL;

	/* Hook for taking post upload actions. */
	private PostUploadHook postUploadHook = PostUploadHook.NULL;

	/* Caller user agent */
	internal string userAgent;

	/* Raw ObjectIds the client has asked for, before validating them. */
	private Set<ObjectId> wantIds = new HashSet<ObjectId>();

	/* Objects the client wants to obtain. */
	private readonly Set<RevObject> wantAll = new HashSet<RevObject>();

	/* Objects on both sides, these don't have to be sent. */
	private readonly Set<RevObject> commonBase = new HashSet<RevObject>();

	/* Commit time of the oldest common commit, in seconds. */
	private int oldestTime;

	/* null if {@link #commonBase} should be examined again. */
	private bool? okToGiveUp;

	private bool sentReady;

	/* Objects we sent in our advertisement list. */
	private Set<ObjectId> advertised;

	/* Marked on objects the client has asked us to give them. */
	private readonly RevFlag WANT;

	/* Marked on objects both we and the client have. */
	private readonly RevFlag PEER_HAS;

	/* Marked on objects in {@link #commonBase}. */
	private readonly RevFlag COMMON;

	/* Objects where we found a path from the want list to a common base. */
	private readonly RevFlag SATISFIED;

	private readonly RevFlagSet SAVE;

	private UploadPack.RequestValidator requestValidator = new UploadPack.AdvertisedRequestValidator();

	private GitProtocolConstants.MultiAck multiAck = GitProtocolConstants.MultiAck.OFF;

	private bool noDone;

	private PackStatistics statistics;

	/*
	 * Request this instance is handling.
	 *
	 * We need to keep a reference to it for {@link PreUploadHook pre upload
	 * hooks}. They receive a reference this instance and invoke methods like
	 * getDepth() to get information about the request.
	 */
	private FetchRequest currentRequest;

	private CachedPackUriProvider cachedPackUriProvider;

	/*
	 * Create a new pack upload for an open repository.
	 *
	 * @param copyFrom
	 *            the source repository.
	 */
	public UploadPack(Repository copyFrom) {
		Init_();
		db = copyFrom;
		walk = new RevWalk(db);
		walk.SetRetainBody(false);
		WANT = walk.NewFlag("WANT");
		//$NON-NLS-1$
		PEER_HAS = walk.NewFlag("PEER_HAS");
		//$NON-NLS-1$
		COMMON = walk.NewFlag("COMMON");
		//$NON-NLS-1$
		SATISFIED = walk.NewFlag("SATISFIED");
		//$NON-NLS-1$
		walk.Carry(PEER_HAS);
		SAVE = new RevFlagSet();
		SAVE.Add(WANT);
		SAVE.Add(PEER_HAS);
		SAVE.Add(COMMON);
		SAVE.Add(SATISFIED);
		SetTransferConfig(null);
	}

	/*
	 * Get the repository this upload is reading from.
	 *
	 * @return the repository this upload is reading from.
	 */
	public Repository GetRepository() {
		return db;
	}

	/*
	 * Get the RevWalk instance used by this connection.
	 *
	 * @return the RevWalk instance used by this connection.
	 */
	public RevWalk GetRevWalk() {
		return walk;
	}

	/*
	 * Get refs which were advertised to the client.
	 *
	 * @return all refs which were advertised to the client. Only valid during
	 *         the negotiation phase. Will return {@code null} if
	 *         {@link #setAdvertisedRefs(Map)} has not been called yet or if
	 *         {@code #sendPack()} has been called.
	 */
	public Map<string, Ref> GetAdvertisedRefs() {
		return refs;
	}

	/*
	 * Set the refs advertised by this UploadPack.
	 * <p>
	 * Intended to be called from a
	 * {@link org.eclipse.jgit.transport.PreUploadHook}.
	 *
	 * @param allRefs
	 *            explicit set of references to claim as advertised by this
	 *            UploadPack instance. This overrides any references that may
	 *            exist in the source repository. The map is passed to the
	 *            configured {@link #getRefFilter()}. If null, assumes all refs
	 *            were advertised.
	 */
	public virtual void SetAdvertisedRefs(Map<string, Ref> allRefs) {
		if (allRefs != null) {
			refs = allRefs;
		}
		else {
			refs = GetAllRefs();
		}
		if (refFilter == RefFilter.DEFAULT) {
			refs = transferConfig.GetRefFilter().Filter(refs);
		}
		else {
			refs = refFilter.Filter(refs);
		}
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
	 * Set whether this class will assume the socket is a fully bidirectional
	 * pipe between the two peers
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
	 * Get policy used by the service to validate client requests
	 *
	 * @return policy used by the service to validate client requests, or null
	 *         for a custom request validator.
	 */
	public virtual UploadPack.RequestPolicy GetRequestPolicy() {
		if (requestValidator is UploadPack.AdvertisedRequestValidator) {
			return UploadPack.RequestPolicy.ADVERTISED;
		}
		if (requestValidator is UploadPack.ReachableCommitRequestValidator) {
			return UploadPack.RequestPolicy.REACHABLE_COMMIT;
		}
		if (requestValidator is UploadPack.TipRequestValidator) {
			return UploadPack.RequestPolicy.TIP;
		}
		if (requestValidator is UploadPack.ReachableCommitTipRequestValidator) {
			return UploadPack.RequestPolicy.REACHABLE_COMMIT_TIP;
		}
		if (requestValidator is UploadPack.AnyRequestValidator) {
			return UploadPack.RequestPolicy.ANY;
		}
		return null;
	}

	/*
	 * Set the policy used to enforce validation of a client's want list.
	 *
	 * @param policy
	 *            the policy used to enforce validation of a client's want list.
	 *            By default the policy is
	 *            {@link org.eclipse.jgit.transport.UploadPack.RequestPolicy#ADVERTISED},
	 *            which is the Git default requiring clients to only ask for an
	 *            object that a reference directly points to. This may be
	 *            relaxed to
	 *            {@link org.eclipse.jgit.transport.UploadPack.RequestPolicy#REACHABLE_COMMIT}
	 *            or
	 *            {@link org.eclipse.jgit.transport.UploadPack.RequestPolicy#REACHABLE_COMMIT_TIP}
	 *            when callers have {@link #setBiDirectionalPipe(boolean)} set
	 *            to false. Overrides any policy specified in a
	 *            {@link org.eclipse.jgit.transport.TransferConfig}.
	 */
	public virtual void SetRequestPolicy(UploadPack.RequestPolicy policy) {
		switch (policy.Ordinal()) {
		case 0 /* ADVERTISED */:
		default:
			requestValidator = new UploadPack.AdvertisedRequestValidator();
			break;
		case 1 /* REACHABLE_COMMIT */:
			requestValidator = new UploadPack.ReachableCommitRequestValidator();
			break;
		case 2 /* TIP */:
			requestValidator = new UploadPack.TipRequestValidator();
			break;
		case 3 /* REACHABLE_COMMIT_TIP */:
			requestValidator = new UploadPack.ReachableCommitTipRequestValidator();
			break;
		case 4 /* ANY */:
			requestValidator = new UploadPack.AnyRequestValidator();
			break;
		}
	}

	/*
	 * Set custom validator for client want list.
	 *
	 * @param validator
	 *            custom validator for client want list.
	 * @since 3.1
	 */
	public virtual void SetRequestValidator(UploadPack.RequestValidator validator) {
		requestValidator = validator != null ? validator : new UploadPack.AdvertisedRequestValidator();
	}

	/*
	 * Get the hook used while advertising the refs to the client.
	 *
	 * @return the hook used while advertising the refs to the client.
	 */
	public virtual AdvertiseRefsHook GetAdvertiseRefsHook() {
		return advertiseRefsHook;
	}

	/*
	 * Get the filter used while advertising the refs to the client.
	 *
	 * @return the filter used while advertising the refs to the client.
	 */
	public virtual RefFilter GetRefFilter() {
		return refFilter;
	}

	/*
	 * Set the hook used while advertising the refs to the client.
	 * <p>
	 * If the {@link org.eclipse.jgit.transport.AdvertiseRefsHook} chooses to
	 * call {@link #setAdvertisedRefs(Map)}, only refs set by this hook
	 * <em>and</em> selected by the {@link org.eclipse.jgit.transport.RefFilter}
	 * will be shown to the client.
	 *
	 * @param advertiseRefsHook
	 *            the hook; may be null to show all refs.
	 */
	public virtual void SetAdvertiseRefsHook(AdvertiseRefsHook advertiseRefsHook) {
		this.advertiseRefsHook = advertiseRefsHook != null ? advertiseRefsHook : AdvertiseRefsHook.DEFAULT;
	}

	/*
	 * Set the protocol V2 hook.
	 *
	 * @param hook
	 *            the hook; if null no special actions are taken.
	 * @since 5.1
	 */
	public virtual void SetProtocolV2Hook(ProtocolV2Hook hook) {
		this.protocolV2Hook = hook != null ? hook : ProtocolV2Hook.DEFAULT;
	}

	/*
	 * Get the currently installed protocol v2 hook.
	 *
	 * @return the hook or a default implementation if none installed.
	 *
	 * @since 5.5
	 */
	public virtual ProtocolV2Hook GetProtocolV2Hook() {
		return this.protocolV2Hook != null ? this.protocolV2Hook : ProtocolV2Hook.DEFAULT;
	}

	/*
	 * Set the filter used while advertising the refs to the client.
	 * <p>
	 * Only refs allowed by this filter will be sent to the client. The filter
	 * is run against the refs specified by the
	 * {@link org.eclipse.jgit.transport.AdvertiseRefsHook} (if applicable). If
	 * null or not set, uses the filter implied by the
	 * {@link org.eclipse.jgit.transport.TransferConfig}.
	 *
	 * @param refFilter
	 *            the filter; may be null to show all refs.
	 */
	public virtual void SetRefFilter(RefFilter refFilter) {
		this.refFilter = refFilter != null ? refFilter : RefFilter.DEFAULT;
	}

	/*
	 * Get the configured pre upload hook.
	 *
	 * @return the configured pre upload hook.
	 */
	public virtual PreUploadHook GetPreUploadHook() {
		return preUploadHook;
	}

	/*
	 * Set the hook that controls how this instance will behave.
	 *
	 * @param hook
	 *            the hook; if null no special actions are taken.
	 */
	public virtual void SetPreUploadHook(PreUploadHook hook) {
		preUploadHook = hook != null ? hook : PreUploadHook.NULL;
	}

	/*
	 * Get the configured post upload hook.
	 *
	 * @return the configured post upload hook.
	 * @since 4.1
	 */
	public virtual PostUploadHook GetPostUploadHook() {
		return postUploadHook;
	}

	/*
	 * Set the hook for post upload actions (logging, repacking).
	 *
	 * @param hook
	 *            the hook; if null no special actions are taken.
	 * @since 4.1
	 */
	public virtual void SetPostUploadHook(PostUploadHook hook) {
		postUploadHook = hook != null ? hook : PostUploadHook.NULL;
	}

	/*
	 * Set the configuration used by the pack generator.
	 *
	 * @param pc
	 *            configuration controlling packing parameters. If null the
	 *            source repository's settings will be used.
	 */
	public virtual void SetPackConfig(PackConfig pc) {
		this.packConfig = pc;
	}

	/*
	 * Set configuration controlling transfer options.
	 *
	 * @param tc
	 *            configuration controlling transfer options. If null the source
	 *            repository's settings will be used.
	 * @since 3.1
	 */
	public virtual void SetTransferConfig(TransferConfig tc) {
		this.transferConfig = tc != null ? tc : new TransferConfig(db);
		if (transferConfig.IsAllowAnySha1InWant()) {
			SetRequestPolicy(UploadPack.RequestPolicy.ANY);
			return;
		}
		if (transferConfig.IsAllowTipSha1InWant()) {
			SetRequestPolicy(transferConfig.IsAllowReachableSha1InWant() ? UploadPack.RequestPolicy.REACHABLE_COMMIT_TIP : UploadPack.RequestPolicy.TIP);
		}
		else {
			SetRequestPolicy(transferConfig.IsAllowReachableSha1InWant() ? UploadPack.RequestPolicy.REACHABLE_COMMIT : UploadPack.RequestPolicy.ADVERTISED);
		}
	}

	/*
	 * Check whether the client expects a side-band stream.
	 *
	 * @return true if the client has advertised a side-band capability, false
	 *     otherwise.
	 * @throws org.eclipse.jgit.transport.RequestNotYetReadException
	 *             if the client's request has not yet been read from the wire, so
	 *             we do not know if they expect side-band. Note that the client
	 *             may have already written the request, it just has not been
	 *             read.
	 */
	public virtual bool IsSideBand() {
		if (currentRequest == null) {
			throw new RequestNotYetReadException();
		}
		Set<string> caps = currentRequest.GetClientCapabilities();
		return caps.Contains(GitProtocolConstants.OPTION_SIDE_BAND) || caps.Contains(GitProtocolConstants.OPTION_SIDE_BAND_64K);
	}

	/*
	 * Set the Extra Parameters provided by the client.
	 *
	 * <p>These are parameters passed by the client through a side channel
	 * such as the Git-Protocol HTTP header, to allow a client to request
	 * a newer response format while remaining compatible with older servers
	 * that do not understand different request formats.
	 *
	 * @param params
	 *            parameters supplied by the client, split at colons or NUL
	 *            bytes.
	 * @since 5.0
	 */
	public virtual void SetExtraParameters(Collection<string> @params) {
		this.clientRequestedV2 = @params.Contains(GitProtocolConstants.VERSION_2_REQUEST);
	}

	/*
	 * Set provider of cached pack URIs
	 *
	 * @param p
	 *            provider of URIs corresponding to cached packs (to support the
	 *            packfile URIs feature)
	 * @since 5.5
	 */
	public virtual void SetCachedPackUriProvider(CachedPackUriProvider p) {
		cachedPackUriProvider = p;
	}

	private bool UseProtocolV2() {
		return (transferConfig.protocolVersion == null || TransferConfig.ProtocolVersion.V2.Equals(transferConfig.protocolVersion)) && clientRequestedV2;
	}

	public virtual void Close() {
		if (timer != null) {
			try {
				timer.Terminate();
			}
			finally {
				timer = null;
			}
		}
	}

	/*
	 * Execute the upload task on the socket.
	 *
	 * <p>
	 * Same as {@link #uploadWithExceptionPropagation} except that the thrown
	 * exceptions are handled in the method, and the error messages are sent to
	 * the clients.
	 *
	 * <p>
	 * Call this method if the caller does not have an error handling mechanism.
	 * Call {@link #uploadWithExceptionPropagation} if the caller wants to have
	 * its own error handling mechanism.
	 *
	 * @param input
	 *            input stream
	 * @param output
	 *            output stream
	 * @param messages
	 *            stream for messages
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void Upload(InputStream input, OutputStream output, OutputStream messages) {
		try {
			UploadWithExceptionPropagation(input, output, messages);
		}
		catch (ServiceMayNotContinueException err) {
			if (!err.IsOutput() && err.Message != null) {
				try {
					errOut.WriteError(err.Message);
				}
				catch (System.IO.IOException e) {
					err.AddSuppressed(e);
					throw err;
				}
				err.SetOutput();
			}
			throw err;
		}
		catch (System.IO.IOException err) {
			if (rawOut != null) {
				string msg = ((System.Exception)err) is PackProtocolException ? err.Message : JGitText.Get().internalServerError;
				try {
					errOut.WriteError(msg);
				}
				catch (System.IO.IOException e) {
					err.AddSuppressed(e);
					throw err;
				}
				throw new UploadPackInternalServerErrorException(err);
			}
			throw err;
		}
		catch (System.Exception err) when (Sharpen.Throwables.IsRuntime(err)) {
			if (rawOut != null) {
				string msg = ((System.Exception)err) is PackProtocolException ? err.Message : JGitText.Get().internalServerError;
				try {
					errOut.WriteError(msg);
				}
				catch (System.IO.IOException e) {
					err.AddSuppressed(e);
					throw err;
				}
				throw new UploadPackInternalServerErrorException(err);
			}
			throw err;
		}
		catch (System.Exception err) when (Sharpen.Throwables.IsError(err)) {
			if (rawOut != null) {
				string msg = ((System.Exception)err) is PackProtocolException ? err.Message : JGitText.Get().internalServerError;
				try {
					errOut.WriteError(msg);
				}
				catch (System.IO.IOException e) {
					err.AddSuppressed(e);
					throw err;
				}
				throw new UploadPackInternalServerErrorException(err);
			}
			throw err;
		}
		finally {
			Close();
		}
	}

	/*
	 * Execute the upload task on the socket.
	 *
	 * <p>
	 * If the client passed extra parameters (e.g., "version=2") through a side
	 * channel, the caller must call setExtraParameters first to supply them.
	 * Callers of this method should call {@link #close()} to terminate the
	 * internal interrupt timer thread. If the caller fails to terminate the
	 * thread, it will (eventually) terminate itself when the InterruptTimer
	 * instance is garbage collected.
	 *
	 * @param input
	 *            raw input to read client commands from. Caller must ensure the
	 *            input is buffered, otherwise read performance may suffer.
	 * @param output
	 *            response back to the Git network client, to write the pack
	 *            data onto. Caller must ensure the output is buffered,
	 *            otherwise write performance may suffer.
	 * @param messages
	 *            secondary "notice" channel to send additional messages out
	 *            through. When run over SSH this should be tied back to the
	 *            standard error channel of the command execution. For most
	 *            other network connections this should be null.
	 * @throws ServiceMayNotContinueException
	 *             thrown if one of the hooks throws this.
	 * @throws IOException
	 *             thrown if the server or the client I/O fails, or there's an
	 *             internal server error.
	 * @since 5.6
	 */
	public virtual void UploadWithExceptionPropagation(InputStream input, OutputStream output, OutputStream messages) {
		try {
			rawIn = input;
			if (messages != null) {
				msgOut = messages;
			}
			if (timeout > 0) {
				Thread caller = Thread.CurrentThread();
				timer = new InterruptTimer(caller.GetName() + "-Timer");
				//$NON-NLS-1$
				TimeoutInputStream i = new TimeoutInputStream(rawIn, timer);
				TimeoutOutputStream o = new TimeoutOutputStream(output, timer);
				i.SetTimeout(timeout * 1000);
				o.SetTimeout(timeout * 1000);
				rawIn = i;
				output = o;
			}
			rawOut = new UploadPack.ResponseBufferedOutputStream(output);
			if (biDirectionalPipe) {
				rawOut.StopBuffering();
			}
			pckIn = new PacketLineIn(rawIn);
			PacketLineOut pckOut = new PacketLineOut(rawOut);
			if (UseProtocolV2()) {
				ServiceV2(pckOut);
			}
			else {
				Service(pckOut);
			}
		}
		finally {
			msgOut = NullOutputStream.INSTANCE;
			walk.Close();
		}
	}

	/*
	 * Get the PackWriter's statistics if a pack was sent to the client.
	 *
	 * @return statistics about pack output, if a pack was sent. Null if no pack
	 *         was sent, such as during the negotiation phase of a smart HTTP
	 *         connection, or if the client was already up-to-date.
	 * @since 4.1
	 */
	public virtual PackStatistics GetStatistics() {
		return statistics;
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

	private Map<string, Ref> GetAdvertisedOrDefaultRefs() {
		if (refs != null) {
			return refs;
		}
		if (!advertiseRefsHookCalled) {
			advertiseRefsHook.AdvertiseRefs(this);
			advertiseRefsHookCalled = true;
		}
		if (refs == null) {
			// Fall back to all refs.
			SetAdvertisedRefs(db.GetRefDatabase().GetRefs().Stream().Collect<RefMap, object>(RefMap.ToRefMap(new BinaryOperatorLambda<Ref>((a, b) => b))));
		}
		return refs;
	}

	private Map<string, Ref> GetFilteredRefs(Collection<string> refPrefixes) {
		if (refPrefixes.IsEmpty()) {
			return GetAdvertisedOrDefaultRefs();
		}
		if (refs == null && !advertiseRefsHookCalled) {
			advertiseRefsHook.AdvertiseRefs(this);
			advertiseRefsHookCalled = true;
		}
		if (refs == null) {
			// Fast path: the advertised refs hook did not set advertised refs.
			string[] prefixes = refPrefixes.ToArray<string>(new string[0]);
			Map<string, Ref> rs = db.GetRefDatabase().GetRefsByPrefix(prefixes).Stream().Collect<RefMap, object>(RefMap.ToRefMap(new BinaryOperatorLambda<Ref>((a, b) => b)));
			if (refFilter != RefFilter.DEFAULT) {
				return refFilter.Filter(rs);
			}
			return transferConfig.GetRefFilter().Filter(rs);
		}
		// Slow path: filter the refs provided by the advertised refs hook.
		// refFilter has already been applied to refs.
		return refs.Values().Stream().Filter(new PredicateLambda<Ref>((@ref) => refPrefixes.Stream().AnyMatch(new PredicateLambda<string>((arg0) => @ref.GetName().StartsWithOrdinal(arg0))))).Collect<RefMap, object>(RefMap.ToRefMap(new BinaryOperatorLambda<Ref>((a, b) => b)));
	}

	/*
	 * Returns the specified references.
	 * <p>
	 * This produces an immutable map containing whatever subset of the
	 * refs named by the caller are present in the supplied {@code refs}
	 * map.
	 *
	 * @param refs
	 *            Map to search for refs to return.
	 * @param names
	 *            which refs to search for in {@code refs}.
	 * @return the requested Refs, omitting any that are null or missing.
	 */
	private static Map<string, Ref> MapRefs(Map<string, Ref> refs, List<string> names) {
		return Collections.UnmodifiableMap<string, Ref>(names.Stream().Map<Ref>(new FunctionLambda<string, Ref>((arg0) => refs.Get(arg0))).Filter(new PredicateLambda<Ref>((a0_) => Objects.NonNull(a0_))).Collect<RefMap, object>(RefMap.ToRefMap(new BinaryOperatorLambda<Ref>((a, b) => b))));
	}

	/*
	 * Read refs on behalf of the client.
	 * <p>
	 * This checks whether the refs are present in the ref advertisement
	 * since otherwise the client might not be supposed to be able to
	 * read them.
	 *
	 * @param names
	 *            unabbreviated names of references.
	 * @return the requested Refs, omitting any that are not visible or
	 *         do not exist.
	 * @throws java.io.IOException
	 *            on failure to read a ref or check it for visibility.
	 */
	private Map<string, Ref> ExactRefs(List<string> names) {
		if (refs != null) {
			return MapRefs(refs, names);
		}
		if (!advertiseRefsHookCalled) {
			advertiseRefsHook.AdvertiseRefs(this);
			advertiseRefsHookCalled = true;
		}
		if (refs == null && refFilter == RefFilter.DEFAULT && transferConfig.HasDefaultRefFilter()) {
			// Fast path: no ref filtering is needed.
			string[] ns = names.ToArray<string>(new string[0]);
			return Collections.UnmodifiableMap<string, Ref>(db.GetRefDatabase().ExactRef(ns));
		}
		return MapRefs(GetAdvertisedOrDefaultRefs(), names);
	}

	/*
	 * Find a ref in the usual search path on behalf of the client.
	 * <p>
	 * This checks that the ref is present in the ref advertisement since
	 * otherwise the client might not be supposed to be able to read it.
	 *
	 * @param name
	 *            short name of the ref to find, e.g. "master" to find
	 *            "refs/heads/master".
	 * @return the requested Ref, or {@code null} if it is not visible or
	 *         does not exist.
	 * @throws java.io.IOException
	 *            on failure to read the ref or check it for visibility.
	 */
	private Ref FindRef(string name) {
		if (refs != null) {
			return RefDatabase.FindRef(refs, name);
		}
		if (!advertiseRefsHookCalled) {
			advertiseRefsHook.AdvertiseRefs(this);
			advertiseRefsHookCalled = true;
		}
		if (refs == null && refFilter == RefFilter.DEFAULT && transferConfig.HasDefaultRefFilter()) {
			// Fast path: no ref filtering is needed.
			return db.GetRefDatabase().FindRef(name);
		}
		return RefDatabase.FindRef(GetAdvertisedOrDefaultRefs(), name);
	}

	private void Service(PacketLineOut pckOut) {
		bool sendPack = false;
		// If it's a non-bidi request, we need to read the entire request before
		// writing a response. Buffer the response until then.
		PackStatistics.Accumulator accumulator = new PackStatistics.Accumulator();
		List<ObjectId> unshallowCommits = new ArrayList<ObjectId>();
		List<ObjectId> deepenNots = Collections.EmptyList<ObjectId>();
		FetchRequest req;
		try {
			if (biDirectionalPipe) {
				SendAdvertisedRefs(new RefAdvertiser.PacketLineOutRefAdvertiser(pckOut));
			}
			else if (requestValidator is UploadPack.AnyRequestValidator) {
				advertised = Collections.EmptySet<ObjectId>();
			}
			else {
				advertised = RefIdSet(GetAdvertisedOrDefaultRefs().Values());
			}
			Instant negotiateStart = Instant.Now();
			accumulator.advertised = advertised.Size();
			ProtocolV0Parser parser = new ProtocolV0Parser(transferConfig);
			req = parser.RecvWants(pckIn);
			currentRequest = req;
			wantIds = req.GetWantIds();
			if (req.GetWantIds().IsEmpty()) {
				preUploadHook.OnBeginNegotiateRound(this, req.GetWantIds(), 0);
				preUploadHook.OnEndNegotiateRound(this, req.GetWantIds(), 0, 0, false);
				return;
			}
			accumulator.wants = req.GetWantIds().Size();
			if (req.GetClientCapabilities().Contains(GitProtocolConstants.OPTION_MULTI_ACK_DETAILED)) {
				multiAck = GitProtocolConstants.MultiAck.DETAILED;
				noDone = req.GetClientCapabilities().Contains(GitProtocolConstants.OPTION_NO_DONE);
			}
			else if (req.GetClientCapabilities().Contains(GitProtocolConstants.OPTION_MULTI_ACK)) {
				multiAck = GitProtocolConstants.MultiAck.CONTINUE;
			}
			else {
				multiAck = GitProtocolConstants.MultiAck.OFF;
			}
			if (!req.GetClientShallowCommits().IsEmpty()) {
				VerifyClientShallow(req.GetClientShallowCommits());
			}
			deepenNots = ParseDeepenNots(req.GetDeepenNots());
			if (req.GetDepth() != 0 || req.GetDeepenSince() != 0 || !req.GetDeepenNots().IsEmpty()) {
				ComputeShallowsAndUnshallows(req, new UploadPack.IOConsumerLambda<ObjectId>((shallow) => {
					pckOut.WriteString(GitProtocolConstants.PACKET_SHALLOW + shallow.Name() + '\n');
				}), new UploadPack.IOConsumerLambda<ObjectId>((unshallow) => {
					pckOut.WriteString(GitProtocolConstants.PACKET_UNSHALLOW + unshallow.Name() + '\n');
					unshallowCommits.Add(unshallow);
				}), deepenNots);
				pckOut.End();
			}
			if (!req.GetClientShallowCommits().IsEmpty()) {
				walk.AssumeShallow(req.GetClientShallowCommits());
			}
			sendPack = Negotiate(req, accumulator, pckOut);
			accumulator.timeNegotiating = Duration.Between(negotiateStart, Instant.Now()).ToMillis();
			if (sendPack && !biDirectionalPipe) {
				// Ensure the request was fully consumed. Any remaining input must
				// be a protocol error. If we aren't at EOF the implementation is broken.
				int eof = rawIn.Read();
				if (0 <= eof) {
					sendPack = false;
					throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().expectedEOFReceived, "\\x" + Integer.ToHexString(eof)));
					//$NON-NLS-1$
				}
			}
		}
		finally {
			if (!sendPack && !biDirectionalPipe) {
				while (0 < rawIn.Skip(2048) || 0 <= rawIn.Read()) {
					// Discard until EOF.
				}
			}
			rawOut.StopBuffering();
		}
		if (sendPack) {
			SendPack(accumulator, req, refs == null ? null : refs.Values(), unshallowCommits, deepenNots, pckOut);
		}
	}

	private void LsRefsV2(PacketLineOut pckOut) {
		ProtocolV2Parser parser = new ProtocolV2Parser(transferConfig);
		LsRefsV2Request req = parser.ParseLsRefsRequest(pckIn);
		protocolV2Hook.OnLsRefs(req);
		rawOut.StopBuffering();
		RefAdvertiser.PacketLineOutRefAdvertiser adv = new RefAdvertiser.PacketLineOutRefAdvertiser(pckOut);
		adv.Init(db);
		adv.SetUseProtocolV2(true);
		if (req.GetPeel()) {
			adv.SetDerefTags(true);
		}
		Map<string, Ref> refsToSend = GetFilteredRefs(req.GetRefPrefixes());
		if (req.GetSymrefs()) {
			FindSymrefs(adv, refsToSend);
		}
		adv.Send(refsToSend.Values());
		adv.End();
	}

	// Resolves ref names from the request's want-ref lines to
	// object ids, throwing PackProtocolException if any are missing.
	private Map<string, ObjectId> WantedRefs(FetchV2Request req) {
		Map<string, ObjectId> result = new TreeMap<string, ObjectId>();
		List<string> wanted = req.GetWantedRefs();
		Map<string, Ref> resolved = ExactRefs(wanted);
		foreach (string refName in wanted) {
			Ref @ref = resolved.Get(refName);
			if (@ref == null) {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().invalidRefName, refName));
			}
			ObjectId oid = @ref.GetObjectId();
			if (oid == null) {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().invalidRefName, refName));
			}
			result.Put(refName, oid);
		}
		return result;
	}

	private void FetchV2(PacketLineOut pckOut) {
		ProtocolV2Parser parser = new ProtocolV2Parser(transferConfig);
		FetchV2Request req = parser.ParseFetchRequest(pckIn);
		currentRequest = req;
		Map<string, ObjectId> wantedRefs = WantedRefs(req);
		// Depending on the requestValidator, #processHaveLines may
		// require that advertised be set. Set it only in the required
		// circumstances (to avoid a full ref lookup in the case that
		// we don't need it).
		if (!requestValidator.RequiresAdvertisedRefs()) {
			advertised = Collections.EmptySet<ObjectId>();
		}
		else {
			if (req.wantIds.IsEmpty()) {
				// Only refs-in-wants in request. These ref-in-wants where used as
				// filters already in the ls-refs, there is no need to use a full
				// advertisement now in fetch. This improves performance and also
				// accuracy: when the ref db prioritize and truncates the returned
				// refs (e.g. Gerrit hides too old refs), applying a filter can
				// return different results than a plain listing.
				advertised = RefIdSet(GetFilteredRefs(wantedRefs.KeySet()).Values());
			}
			else {
				// At least one SHA1 in wants, so we need to take the full
				// advertisement as base for a reachability check.
				advertised = RefIdSet(GetAdvertisedOrDefaultRefs().Values());
			}
		}
		PackStatistics.Accumulator accumulator = new PackStatistics.Accumulator();
		Instant negotiateStart = Instant.Now();
		accumulator.advertised = advertised.Size();
		rawOut.StopBuffering();
		protocolV2Hook.OnFetch(req);
		if (req.GetSidebandAll()) {
			pckOut.SetUsingSideband(true);
		}
		// TODO(ifrade): Refactor to pass around the Request object, instead of
		// copying data back to class fields
		List<ObjectId> deepenNots = ParseDeepenNots(req.GetDeepenNots());
		// TODO(ifrade): Avoid mutating the parsed request.
		req.GetWantIds().AddAll(wantedRefs.Values());
		wantIds = req.GetWantIds();
		accumulator.wants = wantIds.Size();
		bool sectionSent = false;
		bool mayHaveShallow = req.GetDepth() != 0 || req.GetDeepenSince() != 0 || !req.GetDeepenNots().IsEmpty();
		List<ObjectId> shallowCommits = new ArrayList<ObjectId>();
		List<ObjectId> unshallowCommits = new ArrayList<ObjectId>();
		if (!req.GetClientShallowCommits().IsEmpty()) {
			VerifyClientShallow(req.GetClientShallowCommits());
		}
		if (mayHaveShallow) {
			ComputeShallowsAndUnshallows(req, new UploadPack.IOConsumerLambda<ObjectId>((shallowCommit) => shallowCommits.Add(shallowCommit)), new UploadPack.IOConsumerLambda<ObjectId>((unshallowCommit) => unshallowCommits.Add(unshallowCommit)), deepenNots);
		}
		if (!req.GetClientShallowCommits().IsEmpty()) {
			walk.AssumeShallow(req.GetClientShallowCommits());
		}
		if (req.WasDoneReceived()) {
			ProcessHaveLines(req.GetPeerHas(), ObjectId.ZeroId(), new PacketLineOut(NullOutputStream.INSTANCE, false), accumulator, req.WasWaitForDoneReceived() ? UploadPack.Option.WAIT_FOR_DONE : UploadPack.Option.NONE);
		}
		else {
			pckOut.WriteString(GitProtocolConstants.SECTION_ACKNOWLEDGMENTS + '\n');
			foreach (ObjectId id in req.GetPeerHas()) {
				if (walk.GetObjectReader().Has(id)) {
					pckOut.WriteString(GitProtocolConstants.PACKET_ACK + id.GetName() + '\n');
				}
			}
			ProcessHaveLines(req.GetPeerHas(), ObjectId.ZeroId(), new PacketLineOut(NullOutputStream.INSTANCE, false), accumulator, UploadPack.Option.NONE);
			if (!req.WasWaitForDoneReceived() && OkToGiveUp()) {
				pckOut.WriteString("ready\n");
				//$NON-NLS-1$
			}
			else if (commonBase.IsEmpty()) {
				pckOut.WriteString("NAK\n");
				//$NON-NLS-1$
			}
			sectionSent = true;
		}
		if (req.WasDoneReceived() || (!req.WasWaitForDoneReceived() && OkToGiveUp())) {
			if (mayHaveShallow) {
				if (sectionSent) {
					pckOut.WriteDelim();
				}
				pckOut.WriteString(GitProtocolConstants.SECTION_SHALLOW_INFO + '\n');
				foreach (ObjectId o in shallowCommits) {
					pckOut.WriteString(GitProtocolConstants.PACKET_SHALLOW + o.GetName() + '\n');
				}
				foreach (ObjectId o in unshallowCommits) {
					pckOut.WriteString(GitProtocolConstants.PACKET_UNSHALLOW + o.GetName() + '\n');
				}
				sectionSent = true;
			}
			if (!wantedRefs.IsEmpty()) {
				if (sectionSent) {
					pckOut.WriteDelim();
				}
				pckOut.WriteString("wanted-refs\n");
				//$NON-NLS-1$
				foreach (Map.Entry<string, ObjectId> entry in wantedRefs.EntrySet()) {
					pckOut.WriteString(entry.GetValue().GetName() + ' ' + entry.GetKey() + '\n');
				}
				sectionSent = true;
			}
			if (sectionSent) {
				pckOut.WriteDelim();
			}
			if (!pckOut.IsUsingSideband()) {
				// sendPack will write "packfile\n" for us if sideband-all is used.
				// But sideband-all is not used, so we have to write it ourselves.
				pckOut.WriteString(GitProtocolConstants.SECTION_PACKFILE + '\n');
			}
			accumulator.timeNegotiating = Duration.Between(negotiateStart, Instant.Now()).ToMillis();
			SendPack(accumulator, req, req.GetClientCapabilities().Contains(GitProtocolConstants.OPTION_INCLUDE_TAG) ? db.GetRefDatabase().GetRefsByPrefix(Constants.R_TAGS) : null, unshallowCommits, deepenNots, pckOut);
			// sendPack invokes pckOut.end() for us, so we do not
			// need to invoke it here.
		}
		else {
			// Invoke pckOut.end() by ourselves.
			pckOut.End();
		}
	}

	private void ObjectInfo(PacketLineOut pckOut) {
		ProtocolV2Parser parser = new ProtocolV2Parser(transferConfig);
		ObjectInfoRequest req = parser.ParseObjectInfoRequest(pckIn);
		protocolV2Hook.OnObjectInfo(req);
		ObjectReader or = GetRepository().NewObjectReader();
		// Size is the only attribute currently supported.
		pckOut.WriteString("size");
		//$NON-NLS-1$
		foreach (ObjectId oid in req.GetObjectIDs()) {
			long size;
			try {
				size = or.GetObjectSize(oid, ObjectReader.OBJ_ANY);
			}
			catch (MissingObjectException e) {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().missingObject, oid.Name()), e);
			}
			pckOut.WriteString(oid.GetName() + ' ' + size);
		}
		pckOut.End();
	}

	/*
	 * Returns true if this is the last command and we should tear down the
	 * connection.
	 */
	private bool ServeOneCommandV2(PacketLineOut pckOut) {
		string command;
		try {
			command = pckIn.ReadString();
		}
		catch (System.IO.EndOfStreamException eof) {
			/* EOF when awaiting command is fine */
			return true;
		}
		if (PacketLineIn.IsEnd(command)) {
			// A blank request is valid according
			// to the protocol; do nothing in this
			// case.
			return true;
		}
		if (command.Equals("command=" + GitProtocolConstants.COMMAND_LS_REFS)) {
			//$NON-NLS-1$
			LsRefsV2(pckOut);
			return false;
		}
		if (command.Equals("command=" + GitProtocolConstants.COMMAND_FETCH)) {
			//$NON-NLS-1$
			FetchV2(pckOut);
			return false;
		}
		if (command.Equals("command=" + GitProtocolConstants.COMMAND_OBJECT_INFO)) {
			//$NON-NLS-1$
			ObjectInfo(pckOut);
			return false;
		}
		throw new PackProtocolException(MessageFormat.Format(JGitText.Get().unknownTransportCommand, command));
	}

	private List<string> GetV2CapabilityAdvertisement() {
		ArrayList<string> caps = new ArrayList<string>();
		caps.Add("version 2");
		caps.Add(GitProtocolConstants.COMMAND_LS_REFS);
		bool advertiseRefInWant = transferConfig.IsAllowRefInWant() && db.GetConfig().GetBoolean("uploadpack", null, "advertiserefinwant", true);
		caps.Add(GitProtocolConstants.COMMAND_FETCH + '=' + (transferConfig.IsAllowFilter() ? GitProtocolConstants.OPTION_FILTER + ' ' : "") + (advertiseRefInWant ? GitProtocolConstants.CAPABILITY_REF_IN_WANT + ' ' : "") + (transferConfig.IsAdvertiseSidebandAll() ? GitProtocolConstants.OPTION_SIDEBAND_ALL + ' ' : "") + (cachedPackUriProvider != null ? "packfile-uris " : "") + (transferConfig.IsAdvertiseWaitForDone() ? GitProtocolConstants.OPTION_WAIT_FOR_DONE + ' ' : "") + GitProtocolConstants.OPTION_SHALLOW);
		caps.Add(GitProtocolConstants.CAPABILITY_SERVER_OPTION);
		if (transferConfig.IsAllowReceiveClientSID()) {
			caps.Add(GitProtocolConstants.OPTION_SESSION_ID);
		}
		if (transferConfig.IsAdvertiseObjectInfo()) {
			caps.Add(GitProtocolConstants.COMMAND_OBJECT_INFO);
		}
		caps.Add(GitProtocolConstants.OPTION_AGENT + "=" + UserAgent.Get());
		return caps;
	}

	private void ServiceV2(PacketLineOut pckOut) {
		if (biDirectionalPipe) {
			// Just like in service(), the capability advertisement
			// is sent only if this is a bidirectional pipe. (If
			// not, the client is expected to call
			// sendAdvertisedRefs() on its own.)
			protocolV2Hook.OnCapabilities(CapabilitiesV2Request.DoBuilder().Build());
			foreach (string s in GetV2CapabilityAdvertisement()) {
				pckOut.WriteString(s + '\n');
			}
			pckOut.End();
			while (!ServeOneCommandV2(pckOut)) {
				// Repeat until an empty command or EOF.
			}
			return;
		}
		try {
			ServeOneCommandV2(pckOut);
		}
		finally {
			while (0 < rawIn.Skip(2048) || 0 <= rawIn.Read()) {
				// Discard until EOF.
			}
			rawOut.StopBuffering();
		}
	}

	private static Set<ObjectId> RefIdSet(Collection<Ref> refs) {
		Set<ObjectId> ids = new HashSet<ObjectId>(refs.Size());
		foreach (Ref @ref in refs) {
			ObjectId id = @ref.GetObjectId();
			if (id != null) {
				ids.Add(id);
			}
			id = @ref.GetPeeledObjectId();
			if (id != null) {
				ids.Add(id);
			}
		}
		return ids;
	}

	/*
	 * Determines what object ids must be marked as shallow or unshallow for the
	 * client.
	 */
	private void ComputeShallowsAndUnshallows(FetchRequest req, UploadPack.IOConsumer<ObjectId> shallowFunc, UploadPack.IOConsumer<ObjectId> unshallowFunc, List<ObjectId> deepenNots) {
		if (req.GetClientCapabilities().Contains(GitProtocolConstants.OPTION_DEEPEN_RELATIVE)) {
			// TODO(jonathantanmy): Implement deepen-relative
			throw new System.NotSupportedException();
		}
		int walkDepth = req.GetDepth() == 0 ? Integer.MAX_VALUE : req.GetDepth() - 1;
		using (DepthWalk.RevWalk depthWalk = new DepthWalk.RevWalk(walk.GetObjectReader(), walkDepth))
		{
			depthWalk.SetDeepenSince(req.GetDeepenSince());
			// Find all the commits which will be shallow
			foreach (ObjectId o in req.GetWantIds()) {
				try {
					depthWalk.MarkRoot(depthWalk.ParseCommit(o));
				}
				catch (IncorrectObjectTypeException notCommit) {
					// Ignore non-commits in this loop.
				}
			}
			depthWalk.SetDeepenNots(deepenNots);
			RevCommit o_1;
			bool atLeastOne = false;
			while ((o_1 = depthWalk.Next()) != null) {
				DepthWalk.Commit c = (DepthWalk.Commit)o_1;
				atLeastOne = true;
				bool isBoundary = (c.GetDepth() == walkDepth) || c.IsBoundary();
				// Commits at the boundary which aren't already shallow in
				// the client need to be marked as such
				if (isBoundary && !req.GetClientShallowCommits().Contains(c)) {
					shallowFunc.Accept(c.Copy());
				}
				// Commits not on the boundary which are shallow in the client
				// need to become unshallowed
				if (!isBoundary && req.GetClientShallowCommits().Remove(c)) {
					unshallowFunc.Accept(c.Copy());
				}
			}
			if (!atLeastOne) {
				throw new PackProtocolException(JGitText.Get().noCommitsSelectedForShallow);
			}
		}
	}

	/*
	 * Verify all shallow lines refer to commits
	 *
	 * It can mutate the input set (removing missing object ids from it)
	 */
	private void VerifyClientShallow(Set<ObjectId> shallowCommits) {
		AsyncRevObjectQueue q = walk.ParseAny<ObjectId>(shallowCommits, true);
		try {
			for (; ; ) {
				try {
					// Shallow objects named by the client must be commits.
					RevObject o = q.Next();
					if (o == null) {
						break;
					}
					if (!(o is RevCommit)) {
						throw new PackProtocolException(MessageFormat.Format(JGitText.Get().invalidShallowObject, o.Name()));
					}
				}
				catch (MissingObjectException notCommit) {
					// shallow objects not known at the server are ignored
					// by git-core upload-pack, match that behavior.
					shallowCommits.Remove(notCommit.GetObjectId());
					continue;
				}
			}
		}
		finally {
			q.Release();
		}
	}

	/*
	 * Generate an advertisement of available refs and capabilities.
	 *
	 * @param adv
	 *            the advertisement formatter.
	 * @throws java.io.IOException
	 *            the formatter failed to write an advertisement.
	 * @throws org.eclipse.jgit.transport.ServiceMayNotContinueException
	 *            the hook denied advertisement.
	 */
	public virtual void SendAdvertisedRefs(RefAdvertiser adv) {
		SendAdvertisedRefs(adv, null);
	}

	/*
	 * Generate an advertisement of available refs and capabilities.
	 *
	 * @param adv
	 *            the advertisement formatter.
	 * @param serviceName
	 *            if not null, also output "# service=serviceName" followed by a
	 *            flush packet before the advertisement. This is required
	 *            in v0 of the HTTP protocol, described in Git's
	 *            Documentation/technical/http-protocol.txt.
	 * @throws java.io.IOException
	 *            the formatter failed to write an advertisement.
	 * @throws org.eclipse.jgit.transport.ServiceMayNotContinueException
	 *            the hook denied advertisement.
	 * @since 5.0
	 */
	public virtual void SendAdvertisedRefs(RefAdvertiser adv, string serviceName) {
		if (UseProtocolV2()) {
			// The equivalent in v2 is only the capabilities
			// advertisement.
			protocolV2Hook.OnCapabilities(CapabilitiesV2Request.DoBuilder().Build());
			foreach (string s in GetV2CapabilityAdvertisement()) {
				adv.WriteOne(Strings.Chars(s));
			}
			adv.End();
			return;
		}
		Map<string, Ref> advertisedOrDefaultRefs = GetAdvertisedOrDefaultRefs();
		if (serviceName != null) {
			adv.WriteOne(Strings.Chars("# service=" + serviceName + '\n'));
			//$NON-NLS-1$
			adv.End();
		}
		adv.Init(db);
		adv.AdvertiseCapability(GitProtocolConstants.OPTION_INCLUDE_TAG);
		adv.AdvertiseCapability(GitProtocolConstants.OPTION_MULTI_ACK_DETAILED);
		adv.AdvertiseCapability(GitProtocolConstants.OPTION_MULTI_ACK);
		adv.AdvertiseCapability(GitProtocolConstants.OPTION_OFS_DELTA);
		adv.AdvertiseCapability(GitProtocolConstants.OPTION_SIDE_BAND);
		adv.AdvertiseCapability(GitProtocolConstants.OPTION_SIDE_BAND_64K);
		adv.AdvertiseCapability(GitProtocolConstants.OPTION_THIN_PACK);
		adv.AdvertiseCapability(GitProtocolConstants.OPTION_NO_PROGRESS);
		adv.AdvertiseCapability(GitProtocolConstants.OPTION_SHALLOW);
		if (!biDirectionalPipe) {
			adv.AdvertiseCapability(GitProtocolConstants.OPTION_NO_DONE);
		}
		UploadPack.RequestPolicy policy = GetRequestPolicy();
		if (policy == null || policy.Implies(UploadPack.RequestPolicy.TIP)) {
			adv.AdvertiseCapability(GitProtocolConstants.OPTION_ALLOW_TIP_SHA1_IN_WANT);
		}
		if (policy == null || policy.Implies(UploadPack.RequestPolicy.REACHABLE_COMMIT)) {
			adv.AdvertiseCapability(GitProtocolConstants.OPTION_ALLOW_REACHABLE_SHA1_IN_WANT);
		}
		adv.AdvertiseCapability(GitProtocolConstants.OPTION_AGENT, UserAgent.Get());
		if (transferConfig.IsAllowFilter()) {
			adv.AdvertiseCapability(GitProtocolConstants.OPTION_FILTER);
		}
		adv.SetDerefTags(true);
		FindSymrefs(adv, advertisedOrDefaultRefs);
		advertised = adv.Send(advertisedOrDefaultRefs.Values());
		if (adv.IsEmpty()) {
			adv.AdvertiseId(ObjectId.ZeroId(), "capabilities^{}");
		}
		//$NON-NLS-1$
		adv.End();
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
	 * @since 3.1
	 */
	public virtual void SendMessage(string what) {
		try {
			msgOut.Write(Constants.Encode(what + '\n'));
		}
		catch (System.IO.IOException e) {
			// Ignore write failures.
		}
	}

	/*
	 * Get an underlying stream for sending messages to the client
	 *
	 * @return an underlying stream for sending messages to the client, or null.
	 * @since 3.1
	 */
	public virtual OutputStream GetMessageOutputStream() {
		return msgOut;
	}

	/*
	 * Returns the clone/fetch depth. Valid only after calling recvWants(). A
	 * depth of 1 means return only the wants.
	 *
	 * @return the depth requested by the client, or 0 if unbounded.
	 * @since 4.0
	 */
	public virtual int GetDepth() {
		if (currentRequest == null) {
			throw new RequestNotYetReadException();
		}
		return currentRequest.GetDepth();
	}

	/*
	 * Returns the filter spec for the current request. Valid only after
	 * calling recvWants(). This may be a no-op filter spec, but it won't be
	 * null.
	 *
	 * @return filter requested by the client
	 * @since 5.4
	 */
	public FilterSpec GetFilterSpec() {
		if (currentRequest == null) {
			throw new RequestNotYetReadException();
		}
		return currentRequest.GetFilterSpec();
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
		if (currentRequest != null && currentRequest.GetAgent() != null) {
			return currentRequest.GetAgent();
		}
		return userAgent;
	}

	/*
	 * Get the session ID if received from the client.
	 *
	 * @return The session ID if it has been received from the client.
	 * @since 6.4
	 */
	public virtual string GetClientSID() {
		if (currentRequest == null) {
			return null;
		}
		return currentRequest.GetClientSID();
	}

	private bool Negotiate(FetchRequest req, PackStatistics.Accumulator accumulator, PacketLineOut pckOut) {
		okToGiveUp = Boolean.FALSE;
		ObjectId last = ObjectId.ZeroId();
		List<ObjectId> peerHas = new ArrayList<ObjectId>(64);
		for (; ; ) {
			string line;
			try {
				line = pckIn.ReadString();
			}
			catch (System.IO.EndOfStreamException eof) {
				// EOF on stateless RPC (aka smart HTTP) and non-shallow request
				// means the client asked for the updated shallow/unshallow data,
				// disconnected, and will try another request with actual want/have.
				// Don't report the EOF here, its a bug in the protocol that the client
				// just disconnects without sending an END.
				if (!biDirectionalPipe && req.GetDepth() > 0) {
					return false;
				}
				throw eof;
			}
			if (PacketLineIn.IsEnd(line)) {
				last = ProcessHaveLines(peerHas, last, pckOut, accumulator, UploadPack.Option.NONE);
				if (commonBase.IsEmpty() || multiAck != GitProtocolConstants.MultiAck.OFF) {
					pckOut.WriteString("NAK\n");
				}
				//$NON-NLS-1$
				if (noDone && sentReady) {
					pckOut.WriteString(GitProtocolConstants.PACKET_ACK + last.Name() + '\n');
					return true;
				}
				if (!biDirectionalPipe) {
					return false;
				}
				pckOut.Flush();
			}
			else if (line.StartsWithOrdinal(GitProtocolConstants.PACKET_HAVE) && line.Length == GitProtocolConstants.PACKET_HAVE.Length + 40) {
				peerHas.Add(ObjectId.FromString(line.Substring(GitProtocolConstants.PACKET_HAVE.Length)));
			}
			else if (line.Equals(GitProtocolConstants.PACKET_DONE)) {
				last = ProcessHaveLines(peerHas, last, pckOut, accumulator, UploadPack.Option.NONE);
				if (commonBase.IsEmpty()) {
					pckOut.WriteString("NAK\n");
				}
				else if (multiAck != GitProtocolConstants.MultiAck.OFF) {
					pckOut.WriteString(GitProtocolConstants.PACKET_ACK + last.Name() + '\n');
				}
				return true;
			}
			else {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().expectedGot, "have", line));
				//$NON-NLS-1$
			}
		}
	}

	internal class Option : Sharpen.Enum {
		public static readonly Option WAIT_FOR_DONE = (Option)new Option().Init("WAIT_FOR_DONE", 0);

		public static readonly Option NONE = (Option)new Option().Init("NONE", 1);

		private static readonly Option[] values_ = { WAIT_FOR_DONE, NONE };

		public static Option[] Values() {
			return (Option[])values_.Clone();
		}

		public static Option ValueOf(string name) {
			return (Option)Sharpen.Enum.ValueOf(typeof(Option), name);
		}
	}

	private ObjectId ProcessHaveLines(List<ObjectId> peerHas, ObjectId last, PacketLineOut @out, PackStatistics.Accumulator accumulator, UploadPack.Option option) {
		preUploadHook.OnBeginNegotiateRound(this, wantIds, peerHas.Size());
		if (wantAll.IsEmpty() && !wantIds.IsEmpty()) {
			ParseWants(accumulator);
		}
		if (peerHas.IsEmpty()) {
			return last;
		}
		accumulator.haves += peerHas.Size();
		sentReady = false;
		int haveCnt = 0;
		walk.GetObjectReader().SetAvoidUnreachableObjects(true);
		AsyncRevObjectQueue q = walk.ParseAny<ObjectId>(peerHas, false);
		try {
			for (; ; ) {
				RevObject obj;
				try {
					obj = q.Next();
				}
				catch (MissingObjectException notFound) {
					continue;
				}
				if (obj == null) {
					break;
				}
				last = obj;
				haveCnt++;
				if (obj is RevCommit) {
					RevCommit c = (RevCommit)obj;
					if (oldestTime == 0 || c.GetCommitTime() < oldestTime) {
						oldestTime = c.GetCommitTime();
					}
				}
				if (obj.Has(PEER_HAS)) {
					continue;
				}
				obj.Add(PEER_HAS);
				if (obj is RevCommit) {
					((RevCommit)obj).Carry(PEER_HAS);
				}
				AddCommonBase(obj);
				// If both sides have the same object; let the client know.
				//
				switch (multiAck.Ordinal()) {
				case 0 /* OFF */:
					if (commonBase.Size() == 1) {
						@out.WriteString(GitProtocolConstants.PACKET_ACK + obj.Name() + '\n');
					}
					break;
				case 1 /* CONTINUE */:
					@out.WriteString(GitProtocolConstants.PACKET_ACK + obj.Name() + " continue\n");
					//$NON-NLS-1$
					break;
				case 2 /* DETAILED */:
					@out.WriteString(GitProtocolConstants.PACKET_ACK + obj.Name() + " common\n");
					//$NON-NLS-1$
					break;
				}
			}
		}
		finally {
			q.Release();
			walk.GetObjectReader().SetAvoidUnreachableObjects(false);
		}
		int missCnt = peerHas.Size() - haveCnt;
		// If we don't have one of the objects but we're also willing to
		// create a pack at this point, let the client know so it stops
		// telling us about its history.
		//
		if (option != UploadPack.Option.WAIT_FOR_DONE) {
			sentReady = ShouldGiveUp(peerHas, @out, missCnt);
		}
		preUploadHook.OnEndNegotiateRound(this, wantAll, haveCnt, missCnt, sentReady);
		peerHas.Clear();
		return last;
	}

	private bool ShouldGiveUp(List<ObjectId> peerHas, PacketLineOut @out, int missCnt) {
		bool readySent = false;
		bool didOkToGiveUp = false;
		if (0 < missCnt) {
			for (int i = peerHas.Size() - 1; i >= 0; i--) {
				ObjectId id = peerHas.Get(i);
				if (walk.LookupOrNull(id) == null) {
					didOkToGiveUp = true;
					if (OkToGiveUp()) {
						switch (multiAck.Ordinal()) {
						case 0 /* OFF */:
							break;
						case 1 /* CONTINUE */:
							@out.WriteString(GitProtocolConstants.PACKET_ACK + id.Name() + " continue\n");
							//$NON-NLS-1$
							break;
						case 2 /* DETAILED */:
							@out.WriteString(GitProtocolConstants.PACKET_ACK + id.Name() + " ready\n");
							//$NON-NLS-1$
							readySent = true;
							break;
						}
					}
					break;
				}
			}
		}
		if (multiAck == GitProtocolConstants.MultiAck.DETAILED && !didOkToGiveUp && OkToGiveUp()) {
			ObjectId id = peerHas.Get(peerHas.Size() - 1);
			@out.WriteString(GitProtocolConstants.PACKET_ACK + id.Name() + " ready\n");
			//$NON-NLS-1$
			readySent = true;
		}
		return readySent;
	}

	private void ParseWants(PackStatistics.Accumulator accumulator) {
		List<ObjectId> notAdvertisedWants = null;
		foreach (ObjectId obj in wantIds) {
			if (!advertised.Contains(obj)) {
				if (notAdvertisedWants == null) {
					notAdvertisedWants = new ArrayList<ObjectId>();
				}
				notAdvertisedWants.Add(obj);
			}
		}
		if (notAdvertisedWants != null) {
			accumulator.notAdvertisedWants = notAdvertisedWants.Size();
			Instant startReachabilityChecking = Instant.Now();
			requestValidator.CheckWants(this, notAdvertisedWants);
			accumulator.reachabilityCheckDuration = Duration.Between(startReachabilityChecking, Instant.Now()).ToMillis();
		}
		AsyncRevObjectQueue q = walk.ParseAny<ObjectId>(wantIds, true);
		try {
			RevObject obj;
			while ((obj = q.Next()) != null) {
				Want(obj);
				if (!(obj is RevCommit)) {
					obj.Add(SATISFIED);
				}
				if (obj is RevTag) {
					obj = walk.Peel(obj);
					if (obj is RevCommit) {
						Want(obj);
					}
				}
			}
			wantIds.Clear();
		}
		catch (MissingObjectException notFound) {
			throw new WantNotValidException(notFound.GetObjectId(), notFound);
		}
		finally {
			q.Release();
		}
	}

	private void Want(RevObject obj) {
		if (!obj.Has(WANT)) {
			obj.Add(WANT);
			wantAll.Add(obj);
		}
	}

	/*
	 * Validator corresponding to {@link RequestPolicy#ADVERTISED}.
	 *
	 * @since 3.1
	 */
	public sealed class AdvertisedRequestValidator : UploadPack.RequestValidator {
		public void CheckWants(UploadPack up, List<ObjectId> wants) {
			if (!up.IsBiDirectionalPipe() || !wants.IsEmpty()) {
				(new UploadPack.ReachableCommitRequestValidator()).CheckWants(up, wants);
			}
		}
	}

	/*
	 * Validator corresponding to {@link RequestPolicy#REACHABLE_COMMIT}.
	 *
	 * @since 3.1
	 */
	public sealed class ReachableCommitRequestValidator : UploadPack.RequestValidator {
		public void CheckWants(UploadPack up, List<ObjectId> wants) {
			UploadPack.CheckNotAdvertisedWants(up, wants, up.GetAdvertisedRefs().Values());
		}
	}

	/*
	 * Validator corresponding to {@link RequestPolicy#TIP}.
	 *
	 * @since 3.1
	 */
	public sealed class TipRequestValidator : UploadPack.RequestValidator {
		public void CheckWants(UploadPack up, List<ObjectId> wants) {
			if (!up.IsBiDirectionalPipe()) {
				(new UploadPack.ReachableCommitTipRequestValidator()).CheckWants(up, wants);
			}
			else if (!wants.IsEmpty()) {
				Set<ObjectId> refIds = UploadPack.RefIdSet(up.GetRepository().GetRefDatabase().GetRefs());
				foreach (ObjectId obj in wants) {
					if (!refIds.Contains(obj)) {
						throw new WantNotValidException(obj);
					}
				}
			}
		}

		public bool RequiresAdvertisedRefs() {
			return false;
		}
	}

	/*
	 * Validator corresponding to {@link RequestPolicy#REACHABLE_COMMIT_TIP}.
	 *
	 * @since 3.1
	 */
	public sealed class ReachableCommitTipRequestValidator : UploadPack.RequestValidator {
		public void CheckWants(UploadPack up, List<ObjectId> wants) {
			UploadPack.CheckNotAdvertisedWants(up, wants, up.GetRepository().GetRefDatabase().GetRefs());
		}

		public bool RequiresAdvertisedRefs() {
			return false;
		}
	}

	/*
	 * Validator corresponding to {@link RequestPolicy#ANY}.
	 *
	 * @since 3.1
	 */
	public sealed class AnyRequestValidator : UploadPack.RequestValidator {
		public void CheckWants(UploadPack up, List<ObjectId> wants) {
			// All requests are valid.
		}

		public bool RequiresAdvertisedRefs() {
			return false;
		}
	}

	private static void CheckNotAdvertisedWants(UploadPack up, List<ObjectId> notAdvertisedWants, Collection<Ref> visibleRefs) {
		ObjectReader reader = up.GetRevWalk().GetObjectReader();
		Set<ObjectId> directlyVisibleObjects = RefIdSet(visibleRefs);
		List<ObjectId> nonTipWants = notAdvertisedWants.Stream().Filter(Not<ObjectId>(new PredicateLambda<ObjectId>((arg0) => directlyVisibleObjects.Contains(arg0)))).Collect<List<ObjectId>, object>(Collectors.ToList<ObjectId>());
		try {
			using (RevWalk walk = new RevWalk(reader))
			{
				walk.SetRetainBody(false);
				// Missing "wants" throw exception here
				List<RevObject> wantsAsObjs = ObjectIdsToRevObjects(walk, nonTipWants);
				List<RevCommit> wantsAsCommits = wantsAsObjs.Stream().Filter(new PredicateLambda<RevObject>((obj) => obj is RevCommit)).Map<RevCommit>(new FunctionLambda<RevObject, RevCommit>((obj) => (RevCommit)obj)).Collect<List<RevCommit>, object>(Collectors.ToList<RevCommit>());
				bool allWantsAreCommits = wantsAsObjs.Size() == wantsAsCommits.Size();
				bool repoHasBitmaps = reader.GetBitmapIndex() != null;
				if (!allWantsAreCommits) {
					if (!repoHasBitmaps && !up.transferConfig.IsAllowFilter()) {
						// Checking unadvertised non-commits without bitmaps
						// requires an expensive manual walk. Use allowFilter as an
						// indication that the server operator is willing to pay
						// this cost. Reject the request otherwise.
						RevObject nonCommit = wantsAsObjs.Stream().Filter(new PredicateLambda<RevObject>((obj) => !(obj is RevCommit))).Limit(1).Collect<List<RevObject>, object>(Collectors.ToList<RevObject>()).Get(0);
						throw new WantNotValidException(nonCommit, new System.Exception("Cannot walk without bitmaps"));
						//$NON-NLS-1$
					}
					using (ObjectWalk objWalk = walk.ToObjectWalkWithSameObjects())
					{
						Stream<RevObject> startersAsObjs = ImportantRefsFirst(visibleRefs).Map<ObjectId>(new FunctionLambda<Ref, ObjectId>((a0_) => RefToObjectId(a0_))).Map<RevObject>(new FunctionLambda<ObjectId, RevObject>((objId) => ObjectIdToRevObject(objWalk, objId))).Filter(new PredicateLambda<RevObject>((a0_) => Objects.NonNull(a0_)));
						// Ignore missing tips
						ObjectReachabilityChecker reachabilityChecker = reader.CreateObjectReachabilityChecker(objWalk);
						Optional<RevObject> unreachable = reachabilityChecker.AreAllReachable(wantsAsObjs, startersAsObjs);
						if (unreachable.IsPresent()) {
							if (!repoHasBitmaps) {
								throw new WantNotValidException(unreachable.Get(), new System.Exception("Retry with bitmaps enabled"));
								//$NON-NLS-1$
							}
							throw new WantNotValidException(unreachable.Get());
						}
					}
					return;
				}
				// All wants are commits, we can use ReachabilityChecker
				ReachabilityChecker reachabilityChecker_1 = reader.CreateReachabilityChecker(walk);
				Stream<RevCommit> reachableCommits = ImportantRefsFirst(visibleRefs).Map<ObjectId>(new FunctionLambda<Ref, ObjectId>((a0_) => RefToObjectId(a0_))).Map<RevCommit>(new FunctionLambda<ObjectId, RevCommit>((objId) => ObjectIdToRevCommit(walk, objId))).Filter(new PredicateLambda<RevCommit>((a0_) => Objects.NonNull(a0_)));
				// Ignore missing tips
				Optional<RevCommit> unreachable_1 = reachabilityChecker_1.AreAllReachable(wantsAsCommits, reachableCommits);
				if (unreachable_1.IsPresent()) {
					throw new WantNotValidException(unreachable_1.Get());
				}
			}
		}
		catch (MissingObjectException notFound) {
			throw new WantNotValidException(notFound.GetObjectId(), notFound);
		}
	}

	private static Predicate<T> Not<T>(Predicate<T> t) {
		return t.Negate();
	}

	internal static Stream<Ref> ImportantRefsFirst(Collection<Ref> visibleRefs) {
		Predicate<Ref> startsWithRefsHeads = new PredicateLambda<Ref>((@ref) => @ref.GetName().StartsWithOrdinal(Constants.R_HEADS));
		Predicate<Ref> startsWithRefsTags = new PredicateLambda<Ref>((@ref) => @ref.GetName().StartsWithOrdinal(Constants.R_TAGS));
		Predicate<Ref> allOther = new PredicateLambda<Ref>((@ref) => !startsWithRefsHeads.Test(@ref) && !startsWithRefsTags.Test(@ref));
		return Stream.Concat<Ref>(visibleRefs.Stream().Filter(startsWithRefsHeads), Stream.Concat<Ref>(visibleRefs.Stream().Filter(startsWithRefsTags), visibleRefs.Stream().Filter(allOther)));
	}

	private static ObjectId RefToObjectId(Ref @ref) {
		return @ref.GetObjectId() != null ? @ref.GetObjectId() : @ref.GetPeeledObjectId();
	}

	/*
	 * Translate an object id to a RevCommit.
	 *
	 * @param walk
	 *            walk on the relevant object storae
	 * @param objectId
	 *            Object Id
	 * @return RevCommit instance or null if the object is missing
	 */
	private static RevCommit ObjectIdToRevCommit(RevWalk walk, ObjectId objectId) {
		if (objectId == null) {
			return null;
		}
		try {
			return walk.ParseCommit(objectId);
		}
		catch (System.IO.IOException e) {
			return null;
		}
	}

	/*
	 * Translate an object id to a RevObject.
	 *
	 * @param walk
	 *            walk on the relevant object storage
	 * @param objectId
	 *            Object Id
	 * @return RevObject instance or null if the object is missing
	 */
	private static RevObject ObjectIdToRevObject(RevWalk walk, ObjectId objectId) {
		if (objectId == null) {
			return null;
		}
		try {
			return walk.ParseAny(objectId);
		}
		catch (System.IO.IOException e) {
			return null;
		}
	}

	// Resolve the ObjectIds into RevObjects. Any missing object raises an
	// exception
	private static List<RevObject> ObjectIdsToRevObjects(RevWalk walk, Iterable<ObjectId> objectIds) {
		List<RevObject> result = new ArrayList<RevObject>();
		foreach (ObjectId objectId in objectIds) {
			result.Add(walk.ParseAny(objectId));
		}
		return result;
	}

	private void AddCommonBase(RevObject o) {
		if (!o.Has(COMMON)) {
			o.Add(COMMON);
			commonBase.Add(o);
			okToGiveUp = null;
		}
	}

	private bool OkToGiveUp() {
		if (okToGiveUp == null) {
			okToGiveUp = Boolean.ValueOf(OkToGiveUpImp());
		}
		return okToGiveUp.BooleanValue();
	}

	private bool OkToGiveUpImp() {
		if (commonBase.IsEmpty()) {
			return false;
		}
		try {
			foreach (RevObject obj in wantAll) {
				if (!WantSatisfied(obj)) {
					return false;
				}
			}
			return true;
		}
		catch (System.IO.IOException e) {
			throw new PackProtocolException(JGitText.Get().internalRevisionError, e);
		}
	}

	private bool WantSatisfied(RevObject want) {
		if (want.Has(SATISFIED)) {
			return true;
		}
		if (((RevCommit)want).GetParentCount() == 0) {
			want.Add(SATISFIED);
			return true;
		}
		walk.ResetRetain(SAVE);
		walk.MarkStart((RevCommit)want);
		if (oldestTime != 0) {
			walk.SetRevFilter(CommitTimeRevFilter.DoAfter(Instant.OfEpochSecond(oldestTime)));
		}
		for (; ; ) {
			RevCommit c = walk.Next();
			if (c == null) {
				break;
			}
			if (c.Has(PEER_HAS)) {
				AddCommonBase(c);
				want.Add(SATISFIED);
				return true;
			}
		}
		return false;
	}

	/*
	 * Send the requested objects to the client.
	 *
	 * @param accumulator
	 *            where to write statistics about the content of the pack.
	 * @param req
	 *            request in process
	 * @param allTags
	 *            refs to search for annotated tags to include in the pack if
	 *            the {@link GitProtocolConstants#OPTION_INCLUDE_TAG} capability
	 *            was requested.
	 * @param unshallowCommits
	 *            shallow commits on the client that are now becoming unshallow
	 * @param deepenNots
	 *            objects that the client specified using --shallow-exclude
	 * @param pckOut
	 *            output writer
	 * @throws IOException
	 *             if an error occurred while generating or writing the pack.
	 */
	private void SendPack(PackStatistics.Accumulator accumulator, FetchRequest req, Collection<Ref> allTags, List<ObjectId> unshallowCommits, List<ObjectId> deepenNots, PacketLineOut pckOut) {
		Set<string> caps = req.GetClientCapabilities();
		bool sideband = caps.Contains(GitProtocolConstants.OPTION_SIDE_BAND) || caps.Contains(GitProtocolConstants.OPTION_SIDE_BAND_64K);
		if (sideband) {
			errOut = new UploadPack.SideBandErrorWriter(this);
			int bufsz = SideBandOutputStream.SMALL_BUF;
			if (req.GetClientCapabilities().Contains(GitProtocolConstants.OPTION_SIDE_BAND_64K)) {
				bufsz = SideBandOutputStream.MAX_BUF;
			}
			OutputStream packOut = new SideBandOutputStream(SideBandOutputStream.CH_DATA, bufsz, rawOut);
			ProgressMonitor pm = NullProgressMonitor.INSTANCE;
			if (!req.GetClientCapabilities().Contains(GitProtocolConstants.OPTION_NO_PROGRESS)) {
				msgOut = new SideBandOutputStream(SideBandOutputStream.CH_PROGRESS, bufsz, rawOut);
				pm = new SideBandProgressMonitor(msgOut);
			}
			SendPack(pm, pckOut, packOut, req, accumulator, allTags, unshallowCommits, deepenNots);
			pckOut.End();
		}
		else {
			SendPack(NullProgressMonitor.INSTANCE, pckOut, rawOut, req, accumulator, allTags, unshallowCommits, deepenNots);
		}
	}

	/*
	 * Send the requested objects to the client.
	 *
	 * @param pm
	 *            progress monitor
	 * @param pckOut
	 *            PacketLineOut that shares the output with packOut
	 * @param packOut
	 *            packfile output
	 * @param req
	 *            request being processed
	 * @param accumulator
	 *            where to write statistics about the content of the pack.
	 * @param allTags
	 *            refs to search for annotated tags to include in the pack if
	 *            the {@link GitProtocolConstants#OPTION_INCLUDE_TAG} capability
	 *            was requested.
	 * @param unshallowCommits
	 *            shallow commits on the client that are now becoming unshallow
	 * @param deepenNots
	 *            objects that the client specified using --shallow-exclude
	 * @throws IOException
	 *             if an error occurred while generating or writing the pack.
	 */
	private void SendPack(ProgressMonitor pm, PacketLineOut pckOut, OutputStream packOut, FetchRequest req, PackStatistics.Accumulator accumulator, Collection<Ref> allTags, List<ObjectId> unshallowCommits, List<ObjectId> deepenNots) {
		if (wantAll.IsEmpty()) {
			preUploadHook.OnSendPack(this, wantIds, commonBase);
		}
		else {
			preUploadHook.OnSendPack(this, wantAll, commonBase);
		}
		msgOut.Flush();
		PackConfig cfg = packConfig;
		if (cfg == null) {
			cfg = new PackConfig(db);
		}
		PackWriter pw = new PackWriter(cfg, walk.GetObjectReader(), accumulator);
		try {
			pw.SetIndexDisabled(true);
			if (req.GetFilterSpec().IsNoOp()) {
				pw.SetUseCachedPacks(true);
			}
			else {
				pw.SetFilterSpec(req.GetFilterSpec());
				pw.SetUseCachedPacks(false);
			}
			pw.SetUseBitmaps(req.GetDepth() == 0 && req.GetClientShallowCommits().IsEmpty() && req.GetFilterSpec().GetTreeDepthLimit() == -1);
			pw.SetClientShallowCommits(req.GetClientShallowCommits());
			pw.SetReuseDeltaCommits(true);
			pw.SetDeltaBaseAsOffset(req.GetClientCapabilities().Contains(GitProtocolConstants.OPTION_OFS_DELTA));
			pw.SetThin(req.GetClientCapabilities().Contains(GitProtocolConstants.OPTION_THIN_PACK));
			pw.SetReuseValidatingObjects(false);
			// Objects named directly by references go at the beginning
			// of the pack.
			if (commonBase.IsEmpty() && refs != null) {
				Set<ObjectId> tagTargets = new HashSet<ObjectId>();
				foreach (Ref @ref in refs.Values()) {
					if (@ref.GetPeeledObjectId() != null) {
						tagTargets.Add(@ref.GetPeeledObjectId());
					}
					else if (@ref.GetObjectId() == null) {
						continue;
					}
					else if (@ref.GetName().StartsWithOrdinal(Constants.R_HEADS)) {
						tagTargets.Add(@ref.GetObjectId());
					}
				}
				pw.SetTagTargets(tagTargets);
			}
			// Advertised objects and refs are not used from here on and can be
			// cleared.
			advertised = null;
			refs = null;
			RevWalk rw = walk;
			if (req.GetDepth() > 0 || req.GetDeepenSince() != 0 || !deepenNots.IsEmpty()) {
				int walkDepth = req.GetDepth() == 0 ? Integer.MAX_VALUE : req.GetDepth() - 1;
				pw.SetShallowPack(req.GetDepth(), unshallowCommits);
				// dw borrows the reader from walk which is closed by #close
				DepthWalk.RevWalk dw = new DepthWalk.RevWalk(walk.GetObjectReader(), walkDepth);
				dw.SetDeepenSince(req.GetDeepenSince());
				dw.SetDeepenNots(deepenNots);
				dw.AssumeShallow(req.GetClientShallowCommits());
				rw = dw;
			}
			if (wantAll.IsEmpty()) {
				pw.PreparePack(pm, wantIds, commonBase, req.GetClientShallowCommits());
			}
			else {
				walk.Reset();
				ObjectWalk ow = rw.ToObjectWalkWithSameObjects();
				pw.PreparePack(pm, ow, wantAll, commonBase, PackWriter.NONE);
				rw = ow;
			}
			if (req.GetClientCapabilities().Contains(GitProtocolConstants.OPTION_INCLUDE_TAG) && allTags != null) {
				foreach (Ref @ref_each in allTags) {
					Ref @ref = @ref_each;
					ObjectId objectId = @ref.GetObjectId();
					if (objectId == null) {
						// skip unborn branch
						continue;
					}
					// If the object was already requested, skip it.
					if (wantAll.IsEmpty()) {
						if (wantIds.Contains(objectId)) {
							continue;
						}
					}
					else {
						RevObject obj = rw.LookupOrNull(objectId);
						if (obj != null && obj.Has(WANT)) {
							continue;
						}
					}
					if (!@ref.IsPeeled()) {
						@ref = db.GetRefDatabase().Peel(@ref);
					}
					ObjectId peeledId = @ref.GetPeeledObjectId();
					objectId = @ref.GetObjectId();
					if (peeledId == null || objectId == null) {
						continue;
					}
					if (pw.WillInclude(peeledId)) {
						// We don't need to handle parseTag throwing an
						// IncorrectObjectTypeException as we only reach
						// here when ref is an annotated tag
						AddTagChain(rw.ParseTag(objectId), pw);
					}
				}
			}
			if (pckOut.IsUsingSideband()) {
				if (req is FetchV2Request && cachedPackUriProvider != null && !((FetchV2Request)req).GetPackfileUriProtocols().IsEmpty()) {
					FetchV2Request reqV2 = (FetchV2Request)req;
					pw.SetPackfileUriConfig(new PackWriter.PackfileUriConfig(pckOut, reqV2.GetPackfileUriProtocols(), cachedPackUriProvider));
				}
				else {
					// PackWriter will write "packfile-uris\n" and "packfile\n"
					// for us if provided a PackfileUriConfig. In this case, we
					// are not providing a PackfileUriConfig, so we have to
					// write this line ourselves.
					pckOut.WriteString(GitProtocolConstants.SECTION_PACKFILE + '\n');
				}
			}
			pw.EnableSearchForReuseTimeout();
			pw.WritePack(pm, NullProgressMonitor.INSTANCE, packOut);
			if ((object)msgOut != (object)NullOutputStream.INSTANCE) {
				string msg = pw.GetStatistics().GetMessage() + '\n';
				msgOut.Write(Constants.Encode(msg));
				msgOut.Flush();
			}
		}
		finally {
			statistics = pw.GetStatistics();
			if (statistics != null) {
				postUploadHook.OnPostUpload(statistics);
			}
			pw.Close();
		}
	}

	private static void FindSymrefs(RefAdvertiser adv, Map<string, Ref> refs) {
		Ref head = refs.Get(Constants.HEAD);
		if (head != null && head.IsSymbolic()) {
			adv.AddSymref(Constants.HEAD, head.GetLeaf().GetName());
		}
	}

	private void AddTagChain(RevTag tag, PackWriter pw) {
		RevObject o = tag;
		do {
			tag = (RevTag)o;
			walk.ParseBody(tag);
			if (!pw.WillInclude(tag.GetId())) {
				pw.AddObject(tag);
			}
			o = tag.GetObject();
		} while (Constants.OBJ_TAG == o.GetType());
	}

	private List<ObjectId> ParseDeepenNots(List<string> deepenNots) {
		List<ObjectId> result = new ArrayList<ObjectId>();
		foreach (string s in deepenNots) {
			if (ObjectId.IsId(s)) {
				result.Add(ObjectId.FromString(s));
			}
			else {
				Ref @ref = FindRef(s);
				if (@ref == null) {
					throw new PackProtocolException(MessageFormat.Format(JGitText.Get().invalidRefName, s));
				}
				result.Add(@ref.GetObjectId());
			}
		}
		return result;
	}

	internal class ResponseBufferedOutputStream : OutputStream {
		internal readonly OutputStream rawOut;

		internal OutputStream @out;

		internal ResponseBufferedOutputStream(OutputStream rawOut) {
			this.rawOut = rawOut;
			this.@out = new ByteArrayOutputStream();
		}

		public override void Write(int b) {
			@out.Write(b);
		}

		public override void Write(byte[] b) {
			@out.Write(b);
		}

		public override void Write(byte[] b, int off, int len) {
			@out.Write(b, off, len);
		}

		public override void Flush() {
			@out.Flush();
		}

		public override void Close() {
			@out.Close();
		}

		internal virtual void StopBuffering() {
			if (@out != rawOut) {
				((ByteArrayOutputStream)@out).WriteTo(rawOut);
				@out = rawOut;
			}
		}
	}

	internal interface ErrorWriter {
		void WriteError(string message);
	}

	internal sealed class ErrorWriterLambda(System.Action<string> body) : ErrorWriter {
		public void WriteError(string a0) {
			body(a0);
		}
	}

	internal class SideBandErrorWriter : UploadPack.ErrorWriter {
		public virtual void WriteError(string message) {
			SideBandOutputStream err = new SideBandOutputStream(SideBandOutputStream.CH_ERROR, SideBandOutputStream.SMALL_BUF, Objects.RequireNonNull<UploadPack.ResponseBufferedOutputStream>(outer_.rawOut));
			err.Write(Constants.Encode(message));
			err.Flush();
		}

		public SideBandErrorWriter(UploadPack outer_) {
			this.outer_ = outer_;
		}

		internal readonly UploadPack outer_;
	}

	internal class PackProtocolErrorWriter : UploadPack.ErrorWriter {
		public virtual void WriteError(string message) {
			(new PacketLineOut(Objects.RequireNonNull<UploadPack.ResponseBufferedOutputStream>(outer_.rawOut))).WriteString(GitProtocolConstants.PACKET_ERR + message + '\n');
		}

		public PackProtocolErrorWriter(UploadPack outer_) {
			this.outer_ = outer_;
		}

		internal readonly UploadPack outer_;
	}

	private void Init_() {
		errOut = new UploadPack.PackProtocolErrorWriter(this);
	}
}
