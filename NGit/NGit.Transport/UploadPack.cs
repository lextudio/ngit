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
using RevCommit = NGit.Revwalk.RevCommit;
using RevFlag = NGit.Revwalk.RevFlag;
using RevFlagSet = NGit.Revwalk.RevFlagSet;
using RevObject = NGit.Revwalk.RevObject;
using RevTag = NGit.Revwalk.RevTag;
using TimeoutInputStream = NGit.Util.Io.TimeoutInputStream;
using TimeoutOutputStream = NGit.Util.Io.TimeoutOutputStream;

/// <summary>Implements the server side of a fetch connection, transmitting objects.</summary>
public class UploadPack : Closeable {
	/// <summary>Policy the server uses to validate client requests</summary>
	public class RequestPolicy : Sharpen.Enum {
		/// <summary>Client may only ask for objects the server advertised a reference for.</summary>
		[Sharpen.JavaName("ADVERTISED")] public static readonly RequestPolicy Advertised = (RequestPolicy)new RequestPolicy(0x08).Init("ADVERTISED", 0);

		/// <summary>
		/// Client may ask for any commit reachable from a reference advertised by
		/// the server.
		/// </summary>
		[Sharpen.JavaName("REACHABLE_COMMIT")] public static readonly RequestPolicy ReachableCommit = (RequestPolicy)new RequestPolicy(0x02).Init("REACHABLE_COMMIT", 1);

		/// <summary>
		/// Client may ask for objects that are the tip of any reference, even if not
		/// advertised.
		/// </summary>
		/// <remarks>
		/// This may happen, for example, when a custom <see cref="global::NGit.Transport.RefFilter"/> is set.
		/// </remarks>
		[Sharpen.JavaName("TIP")] public static readonly RequestPolicy Tip = (RequestPolicy)new RequestPolicy(0x01).Init("TIP", 2);

		/// <summary>
		/// Client may ask for any commit reachable from any reference, even if that
		/// reference wasn't advertised, implies REACHABLE_COMMIT and TIP.
		/// </summary>
		[Sharpen.JavaName("REACHABLE_COMMIT_TIP")] public static readonly RequestPolicy ReachableCommitTip = (RequestPolicy)new RequestPolicy(0x03).Init("REACHABLE_COMMIT_TIP", 3);

		/// <summary>Client may ask for any SHA-1 in the repository, implies REACHABLE_COMMIT_TIP.</summary>
		[Sharpen.JavaName("ANY")] public static readonly RequestPolicy Any = (RequestPolicy)new RequestPolicy(0x07).Init("ANY", 4);

		private static readonly RequestPolicy[] values_ = { Advertised, ReachableCommit, Tip, ReachableCommitTip, Any };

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

		/// <summary>Check if the current policy implies another, based on its bitmask.</summary>
		/// <param name="implied">the implied policy based on its bitmask.</param>
		/// <returns>true if the policy is implied.</returns>
		public virtual bool Implies(UploadPack.RequestPolicy implied) {
			return (bitmask & implied.bitmask) != 0;
		}
	}

	/// <summary>Validator for client requests.</summary>
	public interface RequestValidator {
		/// <summary>Check a list of client wants against the request policy.</summary>
		/// <param name="up"><see cref="UploadPack"/> instance.</param>
		/// <param name="wants">objects the client requested that were not advertised.</param>
		/// <exception cref="PackProtocolException">if one or more wants is not valid.</exception>
		/// <exception cref="System.IO.IOException">if a low-level exception occurred.</exception>
		void CheckWants(UploadPack up, List<ObjectId> wants);

		/// <summary>
		/// Returns whether this validator requires <see cref="UploadPack"/> to compute
		/// the set of advertised references before validating wants.
		/// </summary>
		/// <returns>
		/// <c>true</c> if advertised references must be computed for
		///         validation (default); <c>false</c> if this validator does
		///         not depend on advertised references.
		/// </returns>
		/// <remarks>
		/// Validators that only permit objects reachable from advertised
		/// references (such as <see cref="UploadPack.AdvertisedRequestValidator"/> and
		/// <see cref="UploadPack.ReachableCommitRequestValidator"/>) return <c>true</c>.
		/// Validators that may permit unadvertised objects (such as
		/// <see cref="UploadPack.TipRequestValidator"/>,
		/// <see cref="UploadPack.ReachableCommitTipRequestValidator"/>, and
		/// <see cref="UploadPack.AnyRequestValidator"/>) return <c>false</c>, allowing
		/// <see cref="UploadPack"/> to avoid loading the full reference advertisement
		/// when it is not needed.
		/// </remarks>
		bool RequiresAdvertisedRefs() {
			return true;
		}
	}

	public sealed class RequestValidatorLambda(System.Action<UploadPack, List<ObjectId>> body) : RequestValidator {
		public void CheckWants(UploadPack a0, List<ObjectId> a1) {
			body(a0, a1);
		}
	}

	/// <summary>
	/// <c>java.util.function.Consumer</c> doesn't allow throwing checked
	/// exceptions. Define our own to propagate IOExceptions.
	/// </summary>
	/// <typeparam name="R">input argument</typeparam>
	internal interface IOConsumer<R> {
		void Accept(R t);
	}

	internal sealed class IOConsumerLambda<R>(System.Action<R> body) : IOConsumer<R> {
		public void Accept(R a0) {
			body(a0);
		}
	}

	/// <summary>Database we read the objects from.</summary>
	private readonly global::NGit.Repository db;

	/// <summary>Revision traversal support over <c>db</c>.</summary>
	private readonly global::NGit.Revwalk.RevWalk walk;

	/// <summary>Configuration to pass into the PackWriter.</summary>
	private PackConfig packConfig;

	/// <summary>Configuration for various transfer options.</summary>
	private TransferConfig transferConfig;

	/// <summary>Timeout in seconds to wait for client interaction.</summary>
	private int timeout;

	/// <summary>Is the client connection a bi-directional socket or pipe?</summary>
	/// <remarks>
	/// <para>
	/// If true, this class assumes it can perform multiple read and write cycles
	/// with the client over the input and output streams. This matches the
	/// functionality available with a standard TCP/IP connection, or a local
	/// operating system or in-memory pipe.
	/// </para><para>
	/// If false, this class runs in a read everything then output results mode,
	/// making it suitable for single round-trip systems RPCs such as HTTP.</para>
	/// </remarks>
	private bool biDirectionalPipe = true;

	/// <summary>Timer to manage <c>timeout</c>.</summary>
	private InterruptTimer timer;

	/// <summary>
	/// Whether the client requested to use protocol V2 through a side
	/// channel (such as the Git-Protocol HTTP header).
	/// </summary>
	private bool clientRequestedV2;

	private InputStream rawIn;

	private UploadPack.ResponseBufferedOutputStream rawOut;

	private PacketLineIn pckIn;

	private OutputStream msgOut = NullOutputStream.Instance;

	private UploadPack.ErrorWriter errOut;

	/// <summary>
	/// Refs eligible for advertising to the client, set using
	/// <see cref="UploadPack.SetAdvertisedRefs"/>.
	/// </summary>
	private Map<string, Ref> refs;

	/// <summary>Hook used while processing Git protocol v2 requests.</summary>
	private global::NGit.Transport.ProtocolV2Hook protocolV2Hook = global::NGit.Transport.ProtocolV2Hook.Default;

	/// <summary>Hook used while advertising the refs to the client.</summary>
	private global::NGit.Transport.AdvertiseRefsHook advertiseRefsHook = global::NGit.Transport.AdvertiseRefsHook.Default;

	/// <summary>Whether the <c>advertiseRefsHook</c> has been invoked.</summary>
	private bool advertiseRefsHookCalled;

	/// <summary>Filter used while advertising the refs to the client.</summary>
	private global::NGit.Transport.RefFilter refFilter = global::NGit.Transport.RefFilter.Default;

	/// <summary>Hook handling the various upload phases.</summary>
	private global::NGit.Transport.PreUploadHook preUploadHook = global::NGit.Transport.PreUploadHook.Null;

	/// <summary>Hook for taking post upload actions.</summary>
	private global::NGit.Transport.PostUploadHook postUploadHook = global::NGit.Transport.PostUploadHook.Null;

	/// <summary>Caller user agent</summary>
	internal string userAgent;

	/// <summary>Raw ObjectIds the client has asked for, before validating them.</summary>
	private Set<ObjectId> wantIds = new HashSet<ObjectId>();

	/// <summary>Objects the client wants to obtain.</summary>
	private readonly Set<RevObject> wantAll = new HashSet<RevObject>();

	/// <summary>Objects on both sides, these don't have to be sent.</summary>
	private readonly Set<RevObject> commonBase = new HashSet<RevObject>();

	/// <summary>Commit time of the oldest common commit, in seconds.</summary>
	private int oldestTime;

	/// <summary>null if <c>commonBase</c> should be examined again.</summary>
	private bool? okToGiveUp;

	private bool sentReady;

	/// <summary>Objects we sent in our advertisement list.</summary>
	private Set<ObjectId> advertised;

	/// <summary>Marked on objects the client has asked us to give them.</summary>
	private readonly RevFlag WANT;

	/// <summary>Marked on objects both we and the client have.</summary>
	private readonly RevFlag PEER_HAS;

	/// <summary>Marked on objects in <c>commonBase</c>.</summary>
	private readonly RevFlag COMMON;

	/// <summary>Objects where we found a path from the want list to a common base.</summary>
	private readonly RevFlag SATISFIED;

	private readonly RevFlagSet SAVE;

	private UploadPack.RequestValidator requestValidator = new UploadPack.AdvertisedRequestValidator();

	private GitProtocolConstants.MultiAck multiAck = GitProtocolConstants.MultiAck.Off;

	private bool noDone;

	private PackStatistics statistics;

	/// <summary>
	/// Request this instance is handling.
	///
	/// We need to keep a reference to it for <see cref="global::NGit.Transport.PreUploadHook">pre upload hooks</see>. They receive a reference this instance and invoke methods like
	/// getDepth() to get information about the request.
	/// </summary>
	private FetchRequest currentRequest;

	private CachedPackUriProvider cachedPackUriProvider;

	/// <summary>Create a new pack upload for an open repository.</summary>
	/// <param name="copyFrom">the source repository.</param>
	public UploadPack(global::NGit.Repository copyFrom) {
		Init_();
		db = copyFrom;
		walk = new global::NGit.Revwalk.RevWalk(db);
		walk.RetainBody = false;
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

	/// <summary>Get the repository this upload is reading from.</summary>
	/// <value>the repository this upload is reading from.</value>
	public global::NGit.Repository Repository => db;

	/// <summary>Get the RevWalk instance used by this connection.</summary>
	/// <value>the RevWalk instance used by this connection.</value>
	public global::NGit.Revwalk.RevWalk RevWalk => walk;

	/// <summary>Get refs which were advertised to the client.</summary>
	/// <value>
	/// all refs which were advertised to the client. Only valid during
	///         the negotiation phase. Will return <c>null</c> if
	///         <see cref="UploadPack.SetAdvertisedRefs"/> has not been called yet or if
	///         <c>#sendPack()</c> has been called.
	/// </value>
	public Map<string, Ref> AdvertisedRefs => refs;

	/// <summary>Set the refs advertised by this UploadPack.</summary>
	/// <param name="allRefs">
	/// explicit set of references to claim as advertised by this
	///            UploadPack instance. This overrides any references that may
	///            exist in the source repository. The map is passed to the
	///            configured <see cref="UploadPack.RefFilter"/>. If null, assumes all refs
	///            were advertised.
	/// </param>
	/// <remarks>
	/// Intended to be called from a
	/// <see cref="global::NGit.Transport.PreUploadHook"/>.
	/// </remarks>
	public virtual void SetAdvertisedRefs(Map<string, Ref> allRefs) {
		if (allRefs != null) {
			refs = allRefs;
		}
		else {
			refs = AllRefs;
		}
		if (refFilter == global::NGit.Transport.RefFilter.Default) {
			refs = transferConfig.RefFilter.Filter(refs);
		}
		else {
			refs = refFilter.Filter(refs);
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
	/// Whether this class expects a bi-directional pipe opened between the
	/// client and itself.
	/// </summary>
	/// <value>
	/// true if this class expects a bi-directional pipe opened between
	///         the client and itself. The default is true.
	/// </value>
	public virtual bool IsBiDirectionalPipe {
		get {
			return biDirectionalPipe;
		}
		set {
			biDirectionalPipe = value;
		}
	}

	/// <summary>Get policy used by the service to validate client requests</summary>
	/// <returns>
	/// policy used by the service to validate client requests, or null
	///         for a custom request validator.
	/// </returns>
	public virtual UploadPack.RequestPolicy GetRequestPolicy() {
		if (requestValidator is UploadPack.AdvertisedRequestValidator) {
			return UploadPack.RequestPolicy.Advertised;
		}
		if (requestValidator is UploadPack.ReachableCommitRequestValidator) {
			return UploadPack.RequestPolicy.ReachableCommit;
		}
		if (requestValidator is UploadPack.TipRequestValidator) {
			return UploadPack.RequestPolicy.Tip;
		}
		if (requestValidator is UploadPack.ReachableCommitTipRequestValidator) {
			return UploadPack.RequestPolicy.ReachableCommitTip;
		}
		if (requestValidator is UploadPack.AnyRequestValidator) {
			return UploadPack.RequestPolicy.Any;
		}
		return null;
	}

	/// <summary>Set the policy used to enforce validation of a client's want list.</summary>
	/// <param name="policy">
	/// the policy used to enforce validation of a client's want list.
	///            By default the policy is
	///            <see cref="UploadPack.RequestPolicy.Advertised"/>,
	///            which is the Git default requiring clients to only ask for an
	///            object that a reference directly points to. This may be
	///            relaxed to
	///            <see cref="UploadPack.RequestPolicy.ReachableCommit"/>
	///            or
	///            <see cref="UploadPack.RequestPolicy.ReachableCommitTip"/>
	///            when callers have <see cref="UploadPack.IsBiDirectionalPipe"/> set
	///            to false. Overrides any policy specified in a
	///            <see cref="TransferConfig"/>.
	/// </param>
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

	/// <summary>Set custom validator for client want list.</summary>
	/// <param name="validator">custom validator for client want list.</param>
	public virtual void SetRequestValidator(UploadPack.RequestValidator validator) {
		requestValidator = validator != null ? validator : new UploadPack.AdvertisedRequestValidator();
	}

	/// <summary>Get the hook used while advertising the refs to the client.</summary>
	/// <value>the hook used while advertising the refs to the client.</value>
	public virtual global::NGit.Transport.AdvertiseRefsHook AdvertiseRefsHook {
		get {
			return advertiseRefsHook;
		}
		set {
			this.advertiseRefsHook = value != null ? value : global::NGit.Transport.AdvertiseRefsHook.Default;
		}
	}

	/// <summary>Get the filter used while advertising the refs to the client.</summary>
	/// <value>the filter used while advertising the refs to the client.</value>
	public virtual global::NGit.Transport.RefFilter RefFilter {
		get {
			return refFilter;
		}
		set {
			this.refFilter = value != null ? value : global::NGit.Transport.RefFilter.Default;
		}
	}

	/// <summary>Get the currently installed protocol v2 hook.</summary>
	/// <value>the hook or a default implementation if none installed.</value>
	public virtual global::NGit.Transport.ProtocolV2Hook ProtocolV2Hook {
		get {
			return this.protocolV2Hook != null ? this.protocolV2Hook : global::NGit.Transport.ProtocolV2Hook.Default;
		}
		set {
			this.protocolV2Hook = value != null ? value : global::NGit.Transport.ProtocolV2Hook.Default;
		}
	}

	/// <summary>Get the configured pre upload hook.</summary>
	/// <value>the configured pre upload hook.</value>
	public virtual global::NGit.Transport.PreUploadHook PreUploadHook {
		get {
			return preUploadHook;
		}
		set {
			preUploadHook = value != null ? value : global::NGit.Transport.PreUploadHook.Null;
		}
	}

	/// <summary>Get the configured post upload hook.</summary>
	/// <value>the configured post upload hook.</value>
	public virtual global::NGit.Transport.PostUploadHook PostUploadHook {
		get {
			return postUploadHook;
		}
		set {
			postUploadHook = value != null ? value : global::NGit.Transport.PostUploadHook.Null;
		}
	}

	/// <summary>Set the configuration used by the pack generator.</summary>
	/// <param name="pc">
	/// configuration controlling packing parameters. If null the
	///            source repository's settings will be used.
	/// </param>
	public virtual void SetPackConfig(PackConfig pc) {
		this.packConfig = pc;
	}

	/// <summary>Set configuration controlling transfer options.</summary>
	/// <param name="tc">
	/// configuration controlling transfer options. If null the source
	///            repository's settings will be used.
	/// </param>
	public virtual void SetTransferConfig(TransferConfig tc) {
		this.transferConfig = tc != null ? tc : new TransferConfig(db);
		if (transferConfig.IsAllowAnySha1InWant) {
			SetRequestPolicy(UploadPack.RequestPolicy.Any);
			return;
		}
		if (transferConfig.IsAllowTipSha1InWant) {
			SetRequestPolicy(transferConfig.IsAllowReachableSha1InWant ? UploadPack.RequestPolicy.ReachableCommitTip : UploadPack.RequestPolicy.Tip);
		}
		else {
			SetRequestPolicy(transferConfig.IsAllowReachableSha1InWant ? UploadPack.RequestPolicy.ReachableCommit : UploadPack.RequestPolicy.Advertised);
		}
	}

	/// <summary>Check whether the client expects a side-band stream.</summary>
	/// <value>
	/// true if the client has advertised a side-band capability, false
	///     otherwise.
	/// </value>
	/// <exception cref="RequestNotYetReadException">
	/// if the client's request has not yet been read from the wire, so
	///             we do not know if they expect side-band. Note that the client
	///             may have already written the request, it just has not been
	///             read.
	/// </exception>
	public virtual bool IsSideBand {
		get {
			if (currentRequest == null) {
				throw new RequestNotYetReadException();
			}
			Set<string> caps = currentRequest.ClientCapabilities;
			return caps.Contains(GitProtocolConstants.OptionSideBand) || caps.Contains(GitProtocolConstants.OptionSideBand64k);
		}
	}

	/// <summary>Set the Extra Parameters provided by the client.</summary>
	/// <param name="params">
	/// parameters supplied by the client, split at colons or NUL
	///            bytes.
	/// </param>
	/// <remarks>
	/// These are parameters passed by the client through a side channel
	/// such as the Git-Protocol HTTP header, to allow a client to request
	/// a newer response format while remaining compatible with older servers
	/// that do not understand different request formats.
	/// </remarks>
	public virtual void SetExtraParameters(Collection<string> @params) {
		this.clientRequestedV2 = @params.Contains(GitProtocolConstants.Version2Request);
	}

	/// <summary>Set provider of cached pack URIs</summary>
	/// <param name="p">
	/// provider of URIs corresponding to cached packs (to support the
	///            packfile URIs feature)
	/// </param>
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

	/// <summary>Execute the upload task on the socket.</summary>
	/// <param name="input">input stream</param>
	/// <param name="output">output stream</param>
	/// <param name="messages">stream for messages</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// <para>
	/// Same as <see cref="UploadPack.UploadWithExceptionPropagation"/> except that the thrown
	/// exceptions are handled in the method, and the error messages are sent to
	/// the clients.
	///
	/// </para><para>
	/// Call this method if the caller does not have an error handling mechanism.
	/// Call <see cref="UploadPack.UploadWithExceptionPropagation"/> if the caller wants to have
	/// its own error handling mechanism.</para>
	/// </remarks>
	public virtual void Upload(InputStream input, OutputStream output, OutputStream messages) {
		try {
			UploadWithExceptionPropagation(input, output, messages);
		}
		catch (ServiceMayNotContinueException err) {
			if (!err.IsOutput && err.Message != null) {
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

	/// <summary>Execute the upload task on the socket.</summary>
	/// <param name="input">
	/// raw input to read client commands from. Caller must ensure the
	///            input is buffered, otherwise read performance may suffer.
	/// </param>
	/// <param name="output">
	/// response back to the Git network client, to write the pack
	///            data onto. Caller must ensure the output is buffered,
	///            otherwise write performance may suffer.
	/// </param>
	/// <param name="messages">
	/// secondary "notice" channel to send additional messages out
	///            through. When run over SSH this should be tied back to the
	///            standard error channel of the command execution. For most
	///            other network connections this should be null.
	/// </param>
	/// <exception cref="ServiceMayNotContinueException">thrown if one of the hooks throws this.</exception>
	/// <exception cref="System.IO.IOException">
	/// thrown if the server or the client I/O fails, or there's an
	///             internal server error.
	/// </exception>
	/// <remarks>
	/// If the client passed extra parameters (e.g., "version=2") through a side
	/// channel, the caller must call setExtraParameters first to supply them.
	/// Callers of this method should call <c>close()</c> to terminate the
	/// internal interrupt timer thread. If the caller fails to terminate the
	/// thread, it will (eventually) terminate itself when the InterruptTimer
	/// instance is garbage collected.
	/// </remarks>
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
				i.Timeout = timeout * 1000;
				o.Timeout = timeout * 1000;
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
			msgOut = NullOutputStream.Instance;
			walk.Close();
		}
	}

	/// <summary>Get the PackWriter's statistics if a pack was sent to the client.</summary>
	/// <value>
	/// statistics about pack output, if a pack was sent. Null if no pack
	///         was sent, such as during the negotiation phase of a smart HTTP
	///         connection, or if the client was already up-to-date.
	/// </value>
	public virtual PackStatistics Statistics => statistics;

	/// <summary>Extract the full list of refs from the ref-db.</summary>
	/// <value>Map of all refname/ref</value>
	private Map<string, Ref> AllRefs {
		get {
			try {
				return db.RefDatabase.GetRefs().Stream().Collect<Map<string, Ref>, object>(Collectors.ToMap<Ref, string, Ref>(new FunctionLambda<Ref, string>((a0_) => a0_.Name), Function.Identity<Ref>()));
			}
			catch (System.IO.IOException e) {
				throw new UncheckedIOException(e);
			}
		}
	}

	private Map<string, Ref> AdvertisedOrDefaultRefs {
		get {
			if (refs != null) {
				return refs;
			}
			if (!advertiseRefsHookCalled) {
				advertiseRefsHook.AdvertiseRefs(this);
				advertiseRefsHookCalled = true;
			}
			if (refs == null) {
				// Fall back to all refs.
				SetAdvertisedRefs(db.RefDatabase.GetRefs().Stream().Collect<RefMap, object>(RefMap.ToRefMap(new BinaryOperatorLambda<Ref>((a, b) => b))));
			}
			return refs;
		}
	}

	private Map<string, Ref> GetFilteredRefs(Collection<string> refPrefixes) {
		if (refPrefixes.IsEmpty()) {
			return AdvertisedOrDefaultRefs;
		}
		if (refs == null && !advertiseRefsHookCalled) {
			advertiseRefsHook.AdvertiseRefs(this);
			advertiseRefsHookCalled = true;
		}
		if (refs == null) {
			// Fast path: the advertised refs hook did not set advertised refs.
			string[] prefixes = refPrefixes.ToArray<string>(new string[0]);
			Map<string, Ref> rs = db.RefDatabase.GetRefsByPrefix(prefixes).Stream().Collect<RefMap, object>(RefMap.ToRefMap(new BinaryOperatorLambda<Ref>((a, b) => b)));
			if (refFilter != global::NGit.Transport.RefFilter.Default) {
				return refFilter.Filter(rs);
			}
			return transferConfig.RefFilter.Filter(rs);
		}
		// Slow path: filter the refs provided by the advertised refs hook.
		// refFilter has already been applied to refs.
		return refs.Values().Stream().Filter(new PredicateLambda<Ref>((@ref) => refPrefixes.Stream().AnyMatch(new PredicateLambda<string>((arg0) => @ref.Name.StartsWithOrdinal(arg0))))).Collect<RefMap, object>(RefMap.ToRefMap(new BinaryOperatorLambda<Ref>((a, b) => b)));
	}

	/// <summary>Returns the specified references.</summary>
	/// <param name="refs">Map to search for refs to return.</param>
	/// <param name="names">which refs to search for in <c>refs</c>.</param>
	/// <returns>the requested Refs, omitting any that are null or missing.</returns>
	/// <remarks>
	/// This produces an immutable map containing whatever subset of the
	/// refs named by the caller are present in the supplied <c>refs</c>
	/// map.
	/// </remarks>
	private static Map<string, Ref> MapRefs(Map<string, Ref> refs, List<string> names) {
		return Collections.UnmodifiableMap<string, Ref>(names.Stream().Map<Ref>(new FunctionLambda<string, Ref>((arg0) => refs.Get(arg0))).Filter(new PredicateLambda<Ref>((a0_) => Objects.NonNull(a0_))).Collect<RefMap, object>(RefMap.ToRefMap(new BinaryOperatorLambda<Ref>((a, b) => b))));
	}

	/// <summary>Read refs on behalf of the client.</summary>
	/// <param name="names">unabbreviated names of references.</param>
	/// <returns>
	/// the requested Refs, omitting any that are not visible or
	///         do not exist.
	/// </returns>
	/// <exception cref="System.IO.IOException">on failure to read a ref or check it for visibility.</exception>
	/// <remarks>
	/// This checks whether the refs are present in the ref advertisement
	/// since otherwise the client might not be supposed to be able to
	/// read them.
	/// </remarks>
	private Map<string, Ref> ExactRefs(List<string> names) {
		if (refs != null) {
			return MapRefs(refs, names);
		}
		if (!advertiseRefsHookCalled) {
			advertiseRefsHook.AdvertiseRefs(this);
			advertiseRefsHookCalled = true;
		}
		if (refs == null && refFilter == global::NGit.Transport.RefFilter.Default && transferConfig.HasDefaultRefFilter()) {
			// Fast path: no ref filtering is needed.
			string[] ns = names.ToArray<string>(new string[0]);
			return Collections.UnmodifiableMap<string, Ref>(db.RefDatabase.ExactRef(ns));
		}
		return MapRefs(AdvertisedOrDefaultRefs, names);
	}

	/// <summary>Find a ref in the usual search path on behalf of the client.</summary>
	/// <param name="name">
	/// short name of the ref to find, e.g. "master" to find
	///            "refs/heads/master".
	/// </param>
	/// <returns>
	/// the requested Ref, or <c>null</c> if it is not visible or
	///         does not exist.
	/// </returns>
	/// <exception cref="System.IO.IOException">on failure to read the ref or check it for visibility.</exception>
	/// <remarks>
	/// This checks that the ref is present in the ref advertisement since
	/// otherwise the client might not be supposed to be able to read it.
	/// </remarks>
	private Ref FindRef(string name) {
		if (refs != null) {
			return RefDatabase.FindRef(refs, name);
		}
		if (!advertiseRefsHookCalled) {
			advertiseRefsHook.AdvertiseRefs(this);
			advertiseRefsHookCalled = true;
		}
		if (refs == null && refFilter == global::NGit.Transport.RefFilter.Default && transferConfig.HasDefaultRefFilter()) {
			// Fast path: no ref filtering is needed.
			return db.RefDatabase.FindRef(name);
		}
		return RefDatabase.FindRef(AdvertisedOrDefaultRefs, name);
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
				advertised = RefIdSet(AdvertisedOrDefaultRefs.Values());
			}
			Instant negotiateStart = Instant.Now();
			accumulator.advertised = advertised.Size();
			ProtocolV0Parser parser = new ProtocolV0Parser(transferConfig);
			req = parser.RecvWants(pckIn);
			currentRequest = req;
			wantIds = req.WantIds;
			if (req.WantIds.IsEmpty()) {
				preUploadHook.OnBeginNegotiateRound(this, req.WantIds, 0);
				preUploadHook.OnEndNegotiateRound(this, req.WantIds, 0, 0, false);
				return;
			}
			accumulator.wants = req.WantIds.Size();
			if (req.ClientCapabilities.Contains(GitProtocolConstants.OptionMultiAckDetailed)) {
				multiAck = GitProtocolConstants.MultiAck.Detailed;
				noDone = req.ClientCapabilities.Contains(GitProtocolConstants.OptionNoDone);
			}
			else if (req.ClientCapabilities.Contains(GitProtocolConstants.OptionMultiAck)) {
				multiAck = GitProtocolConstants.MultiAck.Continue;
			}
			else {
				multiAck = GitProtocolConstants.MultiAck.Off;
			}
			if (!req.ClientShallowCommits.IsEmpty()) {
				VerifyClientShallow(req.ClientShallowCommits);
			}
			deepenNots = ParseDeepenNots(req.DeepenNots);
			if (req.Depth != 0 || req.DeepenSince != 0 || !req.DeepenNots.IsEmpty()) {
				ComputeShallowsAndUnshallows(req, new UploadPack.IOConsumerLambda<ObjectId>((shallow) => {
					pckOut.WriteString(GitProtocolConstants.PacketShallow + shallow.Name() + '\n');
				}), new UploadPack.IOConsumerLambda<ObjectId>((unshallow) => {
					pckOut.WriteString(GitProtocolConstants.PacketUnshallow + unshallow.Name() + '\n');
					unshallowCommits.Add(unshallow);
				}), deepenNots);
				pckOut.End();
			}
			if (!req.ClientShallowCommits.IsEmpty()) {
				walk.AssumeShallow(req.ClientShallowCommits);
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
		if (req.Peel) {
			adv.SetDerefTags(true);
		}
		Map<string, Ref> refsToSend = GetFilteredRefs(req.RefPrefixes);
		if (req.Symrefs) {
			FindSymrefs(adv, refsToSend);
		}
		adv.Send(refsToSend.Values());
		adv.End();
	}

	// Resolves ref names from the request's want-ref lines to
	// object ids, throwing PackProtocolException if any are missing.
	private Map<string, ObjectId> WantedRefs(FetchV2Request req) {
		Map<string, ObjectId> result = new TreeMap<string, ObjectId>();
		List<string> wanted = req.WantedRefs;
		Map<string, Ref> resolved = ExactRefs(wanted);
		foreach (string refName in wanted) {
			Ref @ref = resolved.Get(refName);
			if (@ref == null) {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().invalidRefName, refName));
			}
			ObjectId oid = @ref.ObjectId;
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
				advertised = RefIdSet(AdvertisedOrDefaultRefs.Values());
			}
		}
		PackStatistics.Accumulator accumulator = new PackStatistics.Accumulator();
		Instant negotiateStart = Instant.Now();
		accumulator.advertised = advertised.Size();
		rawOut.StopBuffering();
		protocolV2Hook.OnFetch(req);
		if (req.SidebandAll) {
			pckOut.IsUsingSideband = true;
		}
		// TODO(ifrade): Refactor to pass around the Request object, instead of
		// copying data back to class fields
		List<ObjectId> deepenNots = ParseDeepenNots(req.DeepenNots);
		// TODO(ifrade): Avoid mutating the parsed request.
		req.WantIds.AddAll(wantedRefs.Values());
		wantIds = req.WantIds;
		accumulator.wants = wantIds.Size();
		bool sectionSent = false;
		bool mayHaveShallow = req.Depth != 0 || req.DeepenSince != 0 || !req.DeepenNots.IsEmpty();
		List<ObjectId> shallowCommits = new ArrayList<ObjectId>();
		List<ObjectId> unshallowCommits = new ArrayList<ObjectId>();
		if (!req.ClientShallowCommits.IsEmpty()) {
			VerifyClientShallow(req.ClientShallowCommits);
		}
		if (mayHaveShallow) {
			ComputeShallowsAndUnshallows(req, new UploadPack.IOConsumerLambda<ObjectId>((shallowCommit) => shallowCommits.Add(shallowCommit)), new UploadPack.IOConsumerLambda<ObjectId>((unshallowCommit) => unshallowCommits.Add(unshallowCommit)), deepenNots);
		}
		if (!req.ClientShallowCommits.IsEmpty()) {
			walk.AssumeShallow(req.ClientShallowCommits);
		}
		if (req.WasDoneReceived()) {
			ProcessHaveLines(req.PeerHas, ObjectId.ZeroId(), new PacketLineOut(NullOutputStream.Instance, false), accumulator, req.WasWaitForDoneReceived() ? UploadPack.Option.WaitForDone : UploadPack.Option.None);
		}
		else {
			pckOut.WriteString(GitProtocolConstants.SectionAcknowledgments + '\n');
			foreach (ObjectId id in req.PeerHas) {
				if (walk.ObjectReader.Has(id)) {
					pckOut.WriteString(GitProtocolConstants.PacketAck + id.GetName() + '\n');
				}
			}
			ProcessHaveLines(req.PeerHas, ObjectId.ZeroId(), new PacketLineOut(NullOutputStream.Instance, false), accumulator, UploadPack.Option.None);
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
				pckOut.WriteString(GitProtocolConstants.SectionShallowInfo + '\n');
				foreach (ObjectId o in shallowCommits) {
					pckOut.WriteString(GitProtocolConstants.PacketShallow + o.GetName() + '\n');
				}
				foreach (ObjectId o in unshallowCommits) {
					pckOut.WriteString(GitProtocolConstants.PacketUnshallow + o.GetName() + '\n');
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
			if (!pckOut.IsUsingSideband) {
				// sendPack will write "packfile\n" for us if sideband-all is used.
				// But sideband-all is not used, so we have to write it ourselves.
				pckOut.WriteString(GitProtocolConstants.SectionPackfile + '\n');
			}
			accumulator.timeNegotiating = Duration.Between(negotiateStart, Instant.Now()).ToMillis();
			SendPack(accumulator, req, req.ClientCapabilities.Contains(GitProtocolConstants.OptionIncludeTag) ? db.RefDatabase.GetRefsByPrefix(Constants.RTags) : null, unshallowCommits, deepenNots, pckOut);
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
		ObjectReader or = Repository.NewObjectReader();
		// Size is the only attribute currently supported.
		pckOut.WriteString("size");
		//$NON-NLS-1$
		foreach (ObjectId oid in req.ObjectIDs) {
			long size;
			try {
				size = or.GetObjectSize(oid, ObjectReader.ObjAny);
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
		if (command.Equals("command=" + GitProtocolConstants.CommandLsRefs)) {
			//$NON-NLS-1$
			LsRefsV2(pckOut);
			return false;
		}
		if (command.Equals("command=" + GitProtocolConstants.CommandFetch)) {
			//$NON-NLS-1$
			FetchV2(pckOut);
			return false;
		}
		if (command.Equals("command=" + GitProtocolConstants.CommandObjectInfo)) {
			//$NON-NLS-1$
			ObjectInfo(pckOut);
			return false;
		}
		throw new PackProtocolException(MessageFormat.Format(JGitText.Get().unknownTransportCommand, command));
	}

	private List<string> GetV2CapabilityAdvertisement() {
		ArrayList<string> caps = new ArrayList<string>();
		caps.Add("version 2");
		caps.Add(GitProtocolConstants.CommandLsRefs);
		bool advertiseRefInWant = transferConfig.IsAllowRefInWant && db.GetConfig().GetBoolean("uploadpack", null, "advertiserefinwant", true);
		caps.Add(GitProtocolConstants.CommandFetch + '=' + (transferConfig.IsAllowFilter ? GitProtocolConstants.OptionFilter + ' ' : "") + (advertiseRefInWant ? GitProtocolConstants.CapabilityRefInWant + ' ' : "") + (transferConfig.IsAdvertiseSidebandAll ? GitProtocolConstants.OptionSidebandAll + ' ' : "") + (cachedPackUriProvider != null ? "packfile-uris " : "") + (transferConfig.IsAdvertiseWaitForDone ? GitProtocolConstants.OptionWaitForDone + ' ' : "") + GitProtocolConstants.OptionShallow);
		caps.Add(GitProtocolConstants.CapabilityServerOption);
		if (transferConfig.IsAllowReceiveClientSID) {
			caps.Add(GitProtocolConstants.OptionSessionId);
		}
		if (transferConfig.IsAdvertiseObjectInfo) {
			caps.Add(GitProtocolConstants.CommandObjectInfo);
		}
		caps.Add(GitProtocolConstants.OptionAgent + "=" + UserAgent.Get());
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
			ObjectId id = @ref.ObjectId;
			if (id != null) {
				ids.Add(id);
			}
			id = @ref.PeeledObjectId;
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
		if (req.ClientCapabilities.Contains(GitProtocolConstants.OptionDeepenRelative)) {
			// TODO(jonathantanmy): Implement deepen-relative
			throw new System.NotSupportedException();
		}
		int walkDepth = req.Depth == 0 ? Integer.MAX_VALUE : req.Depth - 1;
		using (DepthWalk.RevWalk depthWalk = new DepthWalk.RevWalk(walk.ObjectReader, walkDepth))
		{
			depthWalk.SetDeepenSince(req.DeepenSince);
			// Find all the commits which will be shallow
			foreach (ObjectId o in req.WantIds) {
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
				bool isBoundary = (c.Depth == walkDepth) || c.IsBoundary;
				// Commits at the boundary which aren't already shallow in
				// the client need to be marked as such
				if (isBoundary && !req.ClientShallowCommits.Contains(c)) {
					shallowFunc.Accept(c.Copy());
				}
				// Commits not on the boundary which are shallow in the client
				// need to become unshallowed
				if (!isBoundary && req.ClientShallowCommits.Remove(c)) {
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
					shallowCommits.Remove(notCommit.ObjectId);
					continue;
				}
			}
		}
		finally {
			q.Release();
		}
	}

	/// <summary>Generate an advertisement of available refs and capabilities.</summary>
	/// <param name="adv">the advertisement formatter.</param>
	/// <exception cref="System.IO.IOException">the formatter failed to write an advertisement.</exception>
	/// <exception cref="ServiceMayNotContinueException">the hook denied advertisement.</exception>
	public virtual void SendAdvertisedRefs(RefAdvertiser adv) {
		SendAdvertisedRefs(adv, null);
	}

	/// <summary>Generate an advertisement of available refs and capabilities.</summary>
	/// <param name="adv">the advertisement formatter.</param>
	/// <param name="serviceName">
	/// if not null, also output "# service=serviceName" followed by a
	///            flush packet before the advertisement. This is required
	///            in v0 of the HTTP protocol, described in Git's
	///            Documentation/technical/http-protocol.txt.
	/// </param>
	/// <exception cref="System.IO.IOException">the formatter failed to write an advertisement.</exception>
	/// <exception cref="ServiceMayNotContinueException">the hook denied advertisement.</exception>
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
		Map<string, Ref> advertisedOrDefaultRefs = AdvertisedOrDefaultRefs;
		if (serviceName != null) {
			adv.WriteOne(Strings.Chars("# service=" + serviceName + '\n'));
			//$NON-NLS-1$
			adv.End();
		}
		adv.Init(db);
		adv.AdvertiseCapability(GitProtocolConstants.OptionIncludeTag);
		adv.AdvertiseCapability(GitProtocolConstants.OptionMultiAckDetailed);
		adv.AdvertiseCapability(GitProtocolConstants.OptionMultiAck);
		adv.AdvertiseCapability(GitProtocolConstants.OptionOfsDelta);
		adv.AdvertiseCapability(GitProtocolConstants.OptionSideBand);
		adv.AdvertiseCapability(GitProtocolConstants.OptionSideBand64k);
		adv.AdvertiseCapability(GitProtocolConstants.OptionThinPack);
		adv.AdvertiseCapability(GitProtocolConstants.OptionNoProgress);
		adv.AdvertiseCapability(GitProtocolConstants.OptionShallow);
		if (!biDirectionalPipe) {
			adv.AdvertiseCapability(GitProtocolConstants.OptionNoDone);
		}
		UploadPack.RequestPolicy policy = GetRequestPolicy();
		if (policy == null || policy.Implies(UploadPack.RequestPolicy.Tip)) {
			adv.AdvertiseCapability(GitProtocolConstants.OptionAllowTipSha1InWant);
		}
		if (policy == null || policy.Implies(UploadPack.RequestPolicy.ReachableCommit)) {
			adv.AdvertiseCapability(GitProtocolConstants.OptionAllowReachableSha1InWant);
		}
		adv.AdvertiseCapability(GitProtocolConstants.OptionAgent, UserAgent.Get());
		if (transferConfig.IsAllowFilter) {
			adv.AdvertiseCapability(GitProtocolConstants.OptionFilter);
		}
		adv.SetDerefTags(true);
		FindSymrefs(adv, advertisedOrDefaultRefs);
		advertised = adv.Send(advertisedOrDefaultRefs.Values());
		if (adv.IsEmpty) {
			adv.AdvertiseId(ObjectId.ZeroId(), "capabilities^{}");
		}
		//$NON-NLS-1$
		adv.End();
	}

	/// <summary>Send a message to the client, if it supports receiving them.</summary>
	/// <param name="what">
	/// string describing the problem identified by the hook. The
	///            string must not end with an LF, and must not contain an LF.
	/// </param>
	/// <remarks>
	/// If the client doesn't support receiving messages, the message will be
	/// discarded, with no other indication to the caller or to the client.
	/// </remarks>
	public virtual void SendMessage(string what) {
		try {
			msgOut.Write(Constants.Encode(what + '\n'));
		}
		catch (System.IO.IOException e) {
			// Ignore write failures.
		}
	}

	/// <summary>Get an underlying stream for sending messages to the client</summary>
	/// <value>an underlying stream for sending messages to the client, or null.</value>
	public virtual OutputStream MessageOutputStream => msgOut;

	/// <summary>
	/// Returns the clone/fetch depth. Valid only after calling recvWants(). A
	/// depth of 1 means return only the wants.
	/// </summary>
	/// <value>the depth requested by the client, or 0 if unbounded.</value>
	public virtual int Depth {
		get {
			if (currentRequest == null) {
				throw new RequestNotYetReadException();
			}
			return currentRequest.Depth;
		}
	}

	/// <summary>
	/// Returns the filter spec for the current request. Valid only after
	/// calling recvWants(). This may be a no-op filter spec, but it won't be
	/// null.
	/// </summary>
	/// <value>filter requested by the client</value>
	public global::NGit.Transport.FilterSpec FilterSpec {
		get {
			if (currentRequest == null) {
				throw new RequestNotYetReadException();
			}
			return currentRequest.FilterSpec;
		}
	}

	/// <summary>Get the user agent of the client.</summary>
	/// <value>
	/// user agent supplied by the client. Available only if the client
	///         is new enough to advertise its user agent.
	/// </value>
	/// <remarks>
	/// <para>
	/// If the client is new enough to use <c>agent=</c> capability that value
	/// will be returned. Older HTTP clients may also supply their version using
	/// the HTTP <c>User-Agent</c> header. The capability overrides the HTTP
	/// header if both are available.
	/// </para><para>
	/// When an HTTP request has been received this method returns the HTTP
	/// <c>User-Agent</c> header value until capabilities have been parsed.</para>
	/// </remarks>
	public virtual string PeerUserAgent {
		get {
			if (currentRequest != null && currentRequest.Agent != null) {
				return currentRequest.Agent;
			}
			return userAgent;
		}
	}

	/// <summary>Get the session ID if received from the client.</summary>
	/// <value>The session ID if it has been received from the client.</value>
	public virtual string ClientSID {
		get {
			if (currentRequest == null) {
				return null;
			}
			return currentRequest.ClientSID;
		}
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
				if (!biDirectionalPipe && req.Depth > 0) {
					return false;
				}
				throw eof;
			}
			if (PacketLineIn.IsEnd(line)) {
				last = ProcessHaveLines(peerHas, last, pckOut, accumulator, UploadPack.Option.None);
				if (commonBase.IsEmpty() || multiAck != GitProtocolConstants.MultiAck.Off) {
					pckOut.WriteString("NAK\n");
				}
				//$NON-NLS-1$
				if (noDone && sentReady) {
					pckOut.WriteString(GitProtocolConstants.PacketAck + last.Name() + '\n');
					return true;
				}
				if (!biDirectionalPipe) {
					return false;
				}
				pckOut.Flush();
			}
			else if (line.StartsWithOrdinal(GitProtocolConstants.PacketHave) && line.Length == GitProtocolConstants.PacketHave.Length + 40) {
				peerHas.Add(ObjectId.FromString(line.Substring(GitProtocolConstants.PacketHave.Length)));
			}
			else if (line.Equals(GitProtocolConstants.PacketDone)) {
				last = ProcessHaveLines(peerHas, last, pckOut, accumulator, UploadPack.Option.None);
				if (commonBase.IsEmpty()) {
					pckOut.WriteString("NAK\n");
				}
				else if (multiAck != GitProtocolConstants.MultiAck.Off) {
					pckOut.WriteString(GitProtocolConstants.PacketAck + last.Name() + '\n');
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
		[Sharpen.JavaName("WAIT_FOR_DONE")] public static readonly Option WaitForDone = (Option)new Option().Init("WAIT_FOR_DONE", 0);

		[Sharpen.JavaName("NONE")] public static readonly Option None = (Option)new Option().Init("NONE", 1);

		private static readonly Option[] values_ = { WaitForDone, None };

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
		walk.ObjectReader.SetAvoidUnreachableObjects(true);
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
					if (oldestTime == 0 || c.CommitTime < oldestTime) {
						oldestTime = c.CommitTime;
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
						@out.WriteString(GitProtocolConstants.PacketAck + obj.Name() + '\n');
					}
					break;
				case 1 /* CONTINUE */:
					@out.WriteString(GitProtocolConstants.PacketAck + obj.Name() + " continue\n");
					//$NON-NLS-1$
					break;
				case 2 /* DETAILED */:
					@out.WriteString(GitProtocolConstants.PacketAck + obj.Name() + " common\n");
					//$NON-NLS-1$
					break;
				}
			}
		}
		finally {
			q.Release();
			walk.ObjectReader.SetAvoidUnreachableObjects(false);
		}
		int missCnt = peerHas.Size() - haveCnt;
		// If we don't have one of the objects but we're also willing to
		// create a pack at this point, let the client know so it stops
		// telling us about its history.
		//
		if (option != UploadPack.Option.WaitForDone) {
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
							@out.WriteString(GitProtocolConstants.PacketAck + id.Name() + " continue\n");
							//$NON-NLS-1$
							break;
						case 2 /* DETAILED */:
							@out.WriteString(GitProtocolConstants.PacketAck + id.Name() + " ready\n");
							//$NON-NLS-1$
							readySent = true;
							break;
						}
					}
					break;
				}
			}
		}
		if (multiAck == GitProtocolConstants.MultiAck.Detailed && !didOkToGiveUp && OkToGiveUp()) {
			ObjectId id = peerHas.Get(peerHas.Size() - 1);
			@out.WriteString(GitProtocolConstants.PacketAck + id.Name() + " ready\n");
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
			throw new WantNotValidException(notFound.ObjectId, notFound);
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

	/// <summary>Validator corresponding to <see cref="UploadPack.RequestPolicy.Advertised"/>.</summary>
	public sealed class AdvertisedRequestValidator : UploadPack.RequestValidator {
		public void CheckWants(UploadPack up, List<ObjectId> wants) {
			if (!up.IsBiDirectionalPipe || !wants.IsEmpty()) {
				(new UploadPack.ReachableCommitRequestValidator()).CheckWants(up, wants);
			}
		}
	}

	/// <summary>Validator corresponding to <see cref="UploadPack.RequestPolicy.ReachableCommit"/>.</summary>
	public sealed class ReachableCommitRequestValidator : UploadPack.RequestValidator {
		public void CheckWants(UploadPack up, List<ObjectId> wants) {
			UploadPack.CheckNotAdvertisedWants(up, wants, up.AdvertisedRefs.Values());
		}
	}

	/// <summary>Validator corresponding to <see cref="UploadPack.RequestPolicy.Tip"/>.</summary>
	public sealed class TipRequestValidator : UploadPack.RequestValidator {
		public void CheckWants(UploadPack up, List<ObjectId> wants) {
			if (!up.IsBiDirectionalPipe) {
				(new UploadPack.ReachableCommitTipRequestValidator()).CheckWants(up, wants);
			}
			else if (!wants.IsEmpty()) {
				Set<ObjectId> refIds = UploadPack.RefIdSet(up.Repository.RefDatabase.GetRefs());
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

	/// <summary>Validator corresponding to <see cref="UploadPack.RequestPolicy.ReachableCommitTip"/>.</summary>
	public sealed class ReachableCommitTipRequestValidator : UploadPack.RequestValidator {
		public void CheckWants(UploadPack up, List<ObjectId> wants) {
			UploadPack.CheckNotAdvertisedWants(up, wants, up.Repository.RefDatabase.GetRefs());
		}

		public bool RequiresAdvertisedRefs() {
			return false;
		}
	}

	/// <summary>Validator corresponding to <see cref="UploadPack.RequestPolicy.Any"/>.</summary>
	public sealed class AnyRequestValidator : UploadPack.RequestValidator {
		public void CheckWants(UploadPack up, List<ObjectId> wants) {
			// All requests are valid.
		}

		public bool RequiresAdvertisedRefs() {
			return false;
		}
	}

	private static void CheckNotAdvertisedWants(UploadPack up, List<ObjectId> notAdvertisedWants, Collection<Ref> visibleRefs) {
		ObjectReader reader = up.RevWalk.ObjectReader;
		Set<ObjectId> directlyVisibleObjects = RefIdSet(visibleRefs);
		List<ObjectId> nonTipWants = notAdvertisedWants.Stream().Filter(Not<ObjectId>(new PredicateLambda<ObjectId>((arg0) => directlyVisibleObjects.Contains(arg0)))).Collect<List<ObjectId>, object>(Collectors.ToList<ObjectId>());
		try {
			using (global::NGit.Revwalk.RevWalk walk = new global::NGit.Revwalk.RevWalk(reader))
			{
				walk.RetainBody = false;
				// Missing "wants" throw exception here
				List<RevObject> wantsAsObjs = ObjectIdsToRevObjects(walk, nonTipWants);
				List<RevCommit> wantsAsCommits = wantsAsObjs.Stream().Filter(new PredicateLambda<RevObject>((obj) => obj is RevCommit)).Map<RevCommit>(new FunctionLambda<RevObject, RevCommit>((obj) => (RevCommit)obj)).Collect<List<RevCommit>, object>(Collectors.ToList<RevCommit>());
				bool allWantsAreCommits = wantsAsObjs.Size() == wantsAsCommits.Size();
				bool repoHasBitmaps = reader.BitmapIndex != null;
				if (!allWantsAreCommits) {
					if (!repoHasBitmaps && !up.transferConfig.IsAllowFilter) {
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
			throw new WantNotValidException(notFound.ObjectId, notFound);
		}
	}

	private static Predicate<T> Not<T>(Predicate<T> t) {
		return t.Negate();
	}

	internal static Stream<Ref> ImportantRefsFirst(Collection<Ref> visibleRefs) {
		Predicate<Ref> startsWithRefsHeads = new PredicateLambda<Ref>((@ref) => @ref.Name.StartsWithOrdinal(Constants.RHeads));
		Predicate<Ref> startsWithRefsTags = new PredicateLambda<Ref>((@ref) => @ref.Name.StartsWithOrdinal(Constants.RTags));
		Predicate<Ref> allOther = new PredicateLambda<Ref>((@ref) => !startsWithRefsHeads.Test(@ref) && !startsWithRefsTags.Test(@ref));
		return Stream.Concat<Ref>(visibleRefs.Stream().Filter(startsWithRefsHeads), Stream.Concat<Ref>(visibleRefs.Stream().Filter(startsWithRefsTags), visibleRefs.Stream().Filter(allOther)));
	}

	private static ObjectId RefToObjectId(Ref @ref) {
		return @ref.ObjectId != null ? @ref.ObjectId : @ref.PeeledObjectId;
	}

	/// <summary>Translate an object id to a RevCommit.</summary>
	/// <param name="walk">walk on the relevant object storae</param>
	/// <param name="objectId">Object Id</param>
	/// <returns>RevCommit instance or null if the object is missing</returns>
	private static RevCommit ObjectIdToRevCommit(global::NGit.Revwalk.RevWalk walk, ObjectId objectId) {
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

	/// <summary>Translate an object id to a RevObject.</summary>
	/// <param name="walk">walk on the relevant object storage</param>
	/// <param name="objectId">Object Id</param>
	/// <returns>RevObject instance or null if the object is missing</returns>
	private static RevObject ObjectIdToRevObject(global::NGit.Revwalk.RevWalk walk, ObjectId objectId) {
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
	private static List<RevObject> ObjectIdsToRevObjects(global::NGit.Revwalk.RevWalk walk, Iterable<ObjectId> objectIds) {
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
		if (((RevCommit)want).ParentCount == 0) {
			want.Add(SATISFIED);
			return true;
		}
		walk.ResetRetain(SAVE);
		walk.MarkStart((RevCommit)want);
		if (oldestTime != 0) {
			walk.RevFilter = CommitTimeRevFilter.DoAfter(Instant.OfEpochSecond(oldestTime));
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

	/// <summary>Send the requested objects to the client.</summary>
	/// <param name="accumulator">where to write statistics about the content of the pack.</param>
	/// <param name="req">request in process</param>
	/// <param name="allTags">
	/// refs to search for annotated tags to include in the pack if
	///            the <see cref="GitProtocolConstants.OptionIncludeTag"/> capability
	///            was requested.
	/// </param>
	/// <param name="unshallowCommits">shallow commits on the client that are now becoming unshallow</param>
	/// <param name="deepenNots">objects that the client specified using --shallow-exclude</param>
	/// <param name="pckOut">output writer</param>
	/// <exception cref="System.IO.IOException">if an error occurred while generating or writing the pack.</exception>
	private void SendPack(PackStatistics.Accumulator accumulator, FetchRequest req, Collection<Ref> allTags, List<ObjectId> unshallowCommits, List<ObjectId> deepenNots, PacketLineOut pckOut) {
		Set<string> caps = req.ClientCapabilities;
		bool sideband = caps.Contains(GitProtocolConstants.OptionSideBand) || caps.Contains(GitProtocolConstants.OptionSideBand64k);
		if (sideband) {
			errOut = new UploadPack.SideBandErrorWriter(this);
			int bufsz = SideBandOutputStream.SmallBuf;
			if (req.ClientCapabilities.Contains(GitProtocolConstants.OptionSideBand64k)) {
				bufsz = SideBandOutputStream.MaxBuf;
			}
			OutputStream packOut = new SideBandOutputStream(SideBandOutputStream.ChData, bufsz, rawOut);
			ProgressMonitor pm = NullProgressMonitor.Instance;
			if (!req.ClientCapabilities.Contains(GitProtocolConstants.OptionNoProgress)) {
				msgOut = new SideBandOutputStream(SideBandOutputStream.ChProgress, bufsz, rawOut);
				pm = new SideBandProgressMonitor(msgOut);
			}
			SendPack(pm, pckOut, packOut, req, accumulator, allTags, unshallowCommits, deepenNots);
			pckOut.End();
		}
		else {
			SendPack(NullProgressMonitor.Instance, pckOut, rawOut, req, accumulator, allTags, unshallowCommits, deepenNots);
		}
	}

	/// <summary>Send the requested objects to the client.</summary>
	/// <param name="pm">progress monitor</param>
	/// <param name="pckOut">PacketLineOut that shares the output with packOut</param>
	/// <param name="packOut">packfile output</param>
	/// <param name="req">request being processed</param>
	/// <param name="accumulator">where to write statistics about the content of the pack.</param>
	/// <param name="allTags">
	/// refs to search for annotated tags to include in the pack if
	///            the <see cref="GitProtocolConstants.OptionIncludeTag"/> capability
	///            was requested.
	/// </param>
	/// <param name="unshallowCommits">shallow commits on the client that are now becoming unshallow</param>
	/// <param name="deepenNots">objects that the client specified using --shallow-exclude</param>
	/// <exception cref="System.IO.IOException">if an error occurred while generating or writing the pack.</exception>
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
		PackWriter pw = new PackWriter(cfg, walk.ObjectReader, accumulator);
		try {
			pw.SetIndexDisabled(true);
			if (req.FilterSpec.IsNoOp()) {
				pw.UseCachedPacks = true;
			}
			else {
				pw.SetFilterSpec(req.FilterSpec);
				pw.UseCachedPacks = false;
			}
			pw.UseBitmaps = req.Depth == 0 && req.ClientShallowCommits.IsEmpty() && req.FilterSpec.TreeDepthLimit == -1;
			pw.SetClientShallowCommits(req.ClientShallowCommits);
			pw.IsReuseDeltaCommits = true;
			pw.IsDeltaBaseAsOffset = req.ClientCapabilities.Contains(GitProtocolConstants.OptionOfsDelta);
			pw.IsThin = req.ClientCapabilities.Contains(GitProtocolConstants.OptionThinPack);
			pw.IsReuseValidatingObjects = false;
			// Objects named directly by references go at the beginning
			// of the pack.
			if (commonBase.IsEmpty() && refs != null) {
				Set<ObjectId> tagTargets = new HashSet<ObjectId>();
				foreach (Ref @ref in refs.Values()) {
					if (@ref.PeeledObjectId != null) {
						tagTargets.Add(@ref.PeeledObjectId);
					}
					else if (@ref.ObjectId == null) {
						continue;
					}
					else if (@ref.Name.StartsWithOrdinal(Constants.RHeads)) {
						tagTargets.Add(@ref.ObjectId);
					}
				}
				pw.SetTagTargets(tagTargets);
			}
			// Advertised objects and refs are not used from here on and can be
			// cleared.
			advertised = null;
			refs = null;
			global::NGit.Revwalk.RevWalk rw = walk;
			if (req.Depth > 0 || req.DeepenSince != 0 || !deepenNots.IsEmpty()) {
				int walkDepth = req.Depth == 0 ? Integer.MAX_VALUE : req.Depth - 1;
				pw.SetShallowPack(req.Depth, unshallowCommits);
				// dw borrows the reader from walk which is closed by #close
				DepthWalk.RevWalk dw = new DepthWalk.RevWalk(walk.ObjectReader, walkDepth);
				dw.SetDeepenSince(req.DeepenSince);
				dw.SetDeepenNots(deepenNots);
				dw.AssumeShallow(req.ClientShallowCommits);
				rw = dw;
			}
			if (wantAll.IsEmpty()) {
				pw.PreparePack(pm, wantIds, commonBase, req.ClientShallowCommits);
			}
			else {
				walk.Reset();
				ObjectWalk ow = rw.ToObjectWalkWithSameObjects();
				pw.PreparePack(pm, ow, wantAll, commonBase, PackWriter.None);
				rw = ow;
			}
			if (req.ClientCapabilities.Contains(GitProtocolConstants.OptionIncludeTag) && allTags != null) {
				foreach (Ref @ref_each in allTags) {
					Ref @ref = @ref_each;
					ObjectId objectId = @ref.ObjectId;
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
					if (!@ref.IsPeeled) {
						@ref = db.RefDatabase.Peel(@ref);
					}
					ObjectId peeledId = @ref.PeeledObjectId;
					objectId = @ref.ObjectId;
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
			if (pckOut.IsUsingSideband) {
				if (req is FetchV2Request && cachedPackUriProvider != null && !((FetchV2Request)req).PackfileUriProtocols.IsEmpty()) {
					FetchV2Request reqV2 = (FetchV2Request)req;
					pw.SetPackfileUriConfig(new PackWriter.PackfileUriConfig(pckOut, reqV2.PackfileUriProtocols, cachedPackUriProvider));
				}
				else {
					// PackWriter will write "packfile-uris\n" and "packfile\n"
					// for us if provided a PackfileUriConfig. In this case, we
					// are not providing a PackfileUriConfig, so we have to
					// write this line ourselves.
					pckOut.WriteString(GitProtocolConstants.SectionPackfile + '\n');
				}
			}
			pw.EnableSearchForReuseTimeout();
			pw.WritePack(pm, NullProgressMonitor.Instance, packOut);
			if ((object)msgOut != (object)NullOutputStream.Instance) {
				string msg = pw.Statistics.Message + '\n';
				msgOut.Write(Constants.Encode(msg));
				msgOut.Flush();
			}
		}
		finally {
			statistics = pw.Statistics;
			if (statistics != null) {
				postUploadHook.OnPostUpload(statistics);
			}
			pw.Close();
		}
	}

	private static void FindSymrefs(RefAdvertiser adv, Map<string, Ref> refs) {
		Ref head = refs.Get(Constants.Head);
		if (head != null && head.IsSymbolic) {
			adv.AddSymref(Constants.Head, head.Leaf.Name);
		}
	}

	private void AddTagChain(RevTag tag, PackWriter pw) {
		RevObject o = tag;
		do {
			tag = (RevTag)o;
			walk.ParseBody(tag);
			if (!pw.WillInclude(tag.Id)) {
				pw.AddObject(tag);
			}
			o = tag.Object;
		} while (Constants.ObjTag == o.Type);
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
				result.Add(@ref.ObjectId);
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
			SideBandOutputStream err = new SideBandOutputStream(SideBandOutputStream.ChError, SideBandOutputStream.SmallBuf, Objects.RequireNonNull<UploadPack.ResponseBufferedOutputStream>(outer_.rawOut));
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
			(new PacketLineOut(Objects.RequireNonNull<UploadPack.ResponseBufferedOutputStream>(outer_.rawOut))).WriteString(GitProtocolConstants.PacketErr + message + '\n');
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
