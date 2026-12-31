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
using LargeObjectException = NGit.Errors.LargeObjectException;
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
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using SubmoduleValidator = NGit.Internal.Submodule.SubmoduleValidator;
using TimeoutInputStream = NGit.Util.Io.TimeoutInputStream;
using TimeoutOutputStream = NGit.Util.Io.TimeoutOutputStream;
using TooLargePackException = NGit.Errors.TooLargePackException;
using UnpackException = NGit.Errors.UnpackException;

/// <summary>Implements the server side of a push connection, receiving objects.</summary>
public class ReceivePack {
	/// <summary>Database we write the stored objects into.</summary>
	private readonly global::NGit.Repository db;

	/// <summary>Revision traversal support over <c>db</c>.</summary>
	private readonly global::NGit.Revwalk.RevWalk walk;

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

	/// <summary>Expecting data after the pack footer</summary>
	private bool expectDataAfterPackFooter;

	/// <summary>Should an incoming transfer validate objects?</summary>
	private ObjectChecker objectChecker;

	/// <summary>Should an incoming transfer permit create requests?</summary>
	private bool allowCreates;

	/// <summary>Should an incoming transfer permit delete requests?</summary>
	private bool allowAnyDeletes;

	private bool allowBranchDeletes;

	/// <summary>Should an incoming transfer permit non-fast-forward requests?</summary>
	private bool allowNonFastForwards;

	/// <summary>Should an incoming transfer permit push options? *</summary>
	private bool allowPushOptions;

	/// <summary>
	/// Should the requested ref updates be performed as a single atomic
	/// transaction?
	/// </summary>
	private bool atomic;

	private bool allowOfsDelta;

	private bool allowQuiet = true;

	/// <summary>Should the server advertise and accept the session-id capability.</summary>
	private bool allowReceiveClientSID;

	/// <summary>Identity to record action as within the reflog.</summary>
	private PersonIdent refLogIdent;

	/// <summary>Hook used while advertising the refs to the client.</summary>
	private global::NGit.Transport.AdvertiseRefsHook advertiseRefsHook;

	/// <summary>Filter used while advertising the refs to the client.</summary>
	private global::NGit.Transport.RefFilter refFilter;

	/// <summary>Timeout in seconds to wait for client interaction.</summary>
	private int timeout;

	/// <summary>Timer to manage <c>timeout</c>.</summary>
	private InterruptTimer timer;

	private TimeoutInputStream timeoutIn;

	// Original stream passed to init(), since rawOut may be wrapped in a
	// sideband.
	private OutputStream origOut;

	/// <summary>Raw input stream.</summary>
	private InputStream rawIn;

	/// <summary>Raw output stream.</summary>
	private OutputStream rawOut;

	/// <summary>Optional message output stream.</summary>
	private OutputStream msgOut;

	private SideBandOutputStream errOut;

	/// <summary>Packet line input stream around <c>rawIn</c>.</summary>
	private PacketLineIn pckIn;

	/// <summary>Packet line output stream around <c>rawOut</c>.</summary>
	private PacketLineOut pckOut;

	private ReceivePack.MessageOutputWrapper msgOutWrapper;

	private PackParser parser;

	/// <summary>The refs we advertised as existing at the start of the connection.</summary>
	private Map<string, Ref> refs;

	/// <summary>All SHA-1s shown to the client, which can be possible edges.</summary>
	private Set<ObjectId> advertisedHaves;

	/// <summary>Capabilities requested by the client.</summary>
	private Map<string, string> enabledCapabilities;

	/// <summary>Session ID sent from the client. Null if none was received.</summary>
	private string clientSID;

	internal string userAgent;

	private Set<ObjectId> clientShallowCommits;

	private List<ReceiveCommand> commands;

	private long maxCommandBytes;

	private long maxDiscardBytes;

	private StringBuilder advertiseError;

	/// <summary>If <see cref="BasePackPushConnection.CAPABILITY_SIDE_BAND_64K"/> is enabled.</summary>
	private bool sideBand;

	private bool quiet;

	/// <summary>Lock around the received pack file, while updating refs.</summary>
	private PackLock packLock;

	private bool checkReferencedAreReachable;

	private bool retainParsedObjectIDs;

	/// <summary>Git object size limit</summary>
	private long maxObjectSizeLimit;

	/// <summary>Total pack size limit</summary>
	private long maxPackSizeLimit = -1;

	/// <summary>The size of the received pack, including index size</summary>
	private long? packSize;

	private global::NGit.Transport.PushCertificateParser pushCertificateParser;

	private SignedPushConfig signedPushConfig;

	private global::NGit.Transport.PushCertificate pushCert;

	private global::NGit.Transport.ReceivedPackStatistics stats;

	private long timeReceiving;

	private long timeCheckingConnectivity;

	/// <summary>Connectivity checker to use.</summary>
	protected internal ConnectivityChecker connectivityChecker = new FullConnectivityChecker();

	/// <summary>Hook to validate the update commands before execution.</summary>
	private global::NGit.Transport.PreReceiveHook preReceive;

	internal sealed class ReceiveCommandErrorHandler_1 : ReceiveCommandErrorHandler {
		internal ReceiveCommandErrorHandler_1(ReceivePack outer_) {
			this.outer_ = outer_;
		}

		internal readonly ReceivePack outer_;
	}

	private ReceiveCommandErrorHandler receiveCommandErrorHandler;

	private global::NGit.Transport.UnpackErrorHandler unpackErrorHandler;

	/// <summary>Hook to report on the commands after execution.</summary>
	private global::NGit.Transport.PostReceiveHook postReceive;

	/// <summary>If <see cref="BasePackPushConnection.CAPABILITY_REPORT_STATUS"/> is enabled.</summary>
	private bool reportStatus;

	/// <summary>Whether the client intends to use push options.</summary>
	private bool usePushOptions;

	private List<string> pushOptions;

	/// <summary>Create a new pack receive for an open repository.</summary>
	/// <param name="into">the destination repository.</param>
	public ReceivePack(global::NGit.Repository into) {
		Init_();
		db = into;
		walk = new global::NGit.Revwalk.RevWalk(db);
		walk.RetainBody = false;
		TransferConfig tc = db.GetConfig().Get<TransferConfig>(TransferConfig.KEY);
		objectChecker = tc.NewReceiveObjectChecker();
		allowReceiveClientSID = tc.IsAllowReceiveClientSID;
		ReceivePack.ReceiveConfig rc = db.GetConfig().Get<ReceivePack.ReceiveConfig>(new Config.SectionParserLambda<ReceivePack.ReceiveConfig>((a0_) => new ReceivePack.ReceiveConfig(a0_)));
		allowCreates = rc.allowCreates;
		allowAnyDeletes = true;
		allowBranchDeletes = rc.allowDeletes;
		allowNonFastForwards = rc.allowNonFastForwards;
		allowOfsDelta = rc.allowOfsDelta;
		allowPushOptions = rc.allowPushOptions;
		maxCommandBytes = rc.maxCommandBytes;
		maxDiscardBytes = rc.maxDiscardBytes;
		advertiseRefsHook = global::NGit.Transport.AdvertiseRefsHook.DEFAULT;
		refFilter = global::NGit.Transport.RefFilter.DEFAULT;
		advertisedHaves = new HashSet<ObjectId>();
		clientShallowCommits = new HashSet<ObjectId>();
		signedPushConfig = rc.signedPush;
		preReceive = global::NGit.Transport.PreReceiveHook.NULL;
		postReceive = global::NGit.Transport.PostReceiveHook.NULL;
	}

	/// <summary>Configuration for receive operations.</summary>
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

	/// <summary>Output stream that wraps the current <c>msgOut</c>.</summary>
	/// <remarks>
	/// We don't want to expose <c>msgOut</c> directly because it can change
	/// several times over the course of a session.
	/// </remarks>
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

	/// <summary>Get the repository this receive completes into.</summary>
	/// <value>the repository this receive completes into.</value>
	public virtual global::NGit.Repository Repository => db;

	/// <summary>Get the RevWalk instance used by this connection.</summary>
	/// <value>the RevWalk instance used by this connection.</value>
	public virtual global::NGit.Revwalk.RevWalk RevWalk => walk;

	/// <summary>Get refs which were advertised to the client.</summary>
	/// <value>
	/// all refs which were advertised to the client, or null if
	///         <see cref="ReceivePack.SetAdvertisedRefs"/> has not been called yet.
	/// </value>
	public virtual Map<string, Ref> AdvertisedRefs => refs;

	/// <summary>Set the refs advertised by this ReceivePack.</summary>
	/// <param name="allRefs">
	/// explicit set of references to claim as advertised by this
	///            ReceivePack instance. This overrides any references that may
	///            exist in the source repository. The map is passed to the
	///            configured <see cref="ReceivePack.RefFilter"/>. If null, assumes all refs
	///            were advertised.
	/// </param>
	/// <param name="additionalHaves">
	/// explicit set of additional haves to claim as advertised. If
	///            null, assumes the default set of additional haves from the
	///            repository.
	/// </param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// Intended to be called from a
	/// <see cref="global::NGit.Transport.PreReceiveHook"/>.
	/// </remarks>
	public virtual void SetAdvertisedRefs(Map<string, Ref> allRefs, Set<ObjectId> additionalHaves) {
		refs = allRefs != null ? allRefs : AllRefs;
		refs = refFilter.Filter(refs);
		advertisedHaves.Clear();
		Ref head = refs.Get(Constants.HEAD);
		if (head != null && head.IsSymbolic) {
			refs.Remove(Constants.HEAD);
		}
		foreach (Ref @ref in refs.Values()) {
			if (@ref.ObjectId != null) {
				advertisedHaves.Add(@ref.ObjectId);
			}
		}
		if (additionalHaves != null) {
			advertisedHaves.AddAll(additionalHaves);
		}
		else {
			advertisedHaves.AddAll(db.GetAdditionalHaves());
		}
	}

	/// <summary>Get objects advertised to the client.</summary>
	/// <value>
	/// the set of objects advertised to the as present in this
	///         repository, or null if <see cref="ReceivePack.SetAdvertisedRefs"/> has
	///         not been called yet.
	/// </value>
	public Set<ObjectId> AdvertisedObjects => advertisedHaves;

	/// <summary>
	/// Whether this instance will validate all referenced, but not supplied by
	/// the client, objects are reachable from another reference.
	/// </summary>
	/// <value>
	/// true if this instance will validate all referenced, but not
	///         supplied by the client, objects are reachable from another
	///         reference.
	/// </value>
	public virtual bool CheckReferencedObjectsAreReachable {
		get {
			return checkReferencedAreReachable;
		}
		set {
			this.checkReferencedAreReachable = value;
		}
	}

	/// <summary>Whether the <c>PackParser</c> should retain object IDs.</summary>
	/// <value><c>true</c> if the parsed object IDs should be retained.</value>
	public virtual bool RetainParsedObjectIDs {
		get {
			return retainParsedObjectIDs;
		}
		set {
			this.retainParsedObjectIDs = value;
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

	/// <summary>Whether there is data expected after the pack footer.</summary>
	/// <value><c>true</c> if there is data expected after the pack footer.</value>
	public virtual bool ExpectDataAfterPackFooter {
		get {
			return expectDataAfterPackFooter;
		}
		set {
			expectDataAfterPackFooter = value;
		}
	}

	/// <summary>
	/// Whether this instance will verify received objects are formatted
	/// correctly.
	/// </summary>
	/// <value>
	/// <c>true</c> if this instance will verify received objects are
	///         formatted correctly. Validating objects requires more CPU time on
	///         this side of the connection.
	/// </value>
	public virtual bool CheckReceivedObjects {
		get {
			return objectChecker != null;
		}
		set {
			if (value && objectChecker == null) {
				SetObjectChecker(new ObjectChecker());
			}
			else if (!value && objectChecker != null) {
				SetObjectChecker(null);
			}
		}
	}

	/// <summary>Set the object checking instance to verify each received object with</summary>
	/// <param name="impl">
	/// if non-null the object checking instance to verify each
	///            received object with; null to disable object checking.
	/// </param>
	public virtual void SetObjectChecker(ObjectChecker impl) {
		objectChecker = impl;
	}

	/// <summary>Whether the client can request refs to be created.</summary>
	/// <value><c>true</c> if the client can request refs to be created.</value>
	public virtual bool AllowCreates {
		get {
			return allowCreates;
		}
		set {
			allowCreates = value;
		}
	}

	/// <summary>Whether the client can request refs to be deleted.</summary>
	/// <value><c>true</c> if the client can request refs to be deleted.</value>
	public virtual bool AllowDeletes {
		get {
			return allowAnyDeletes;
		}
		set {
			allowAnyDeletes = value;
		}
	}

	/// <summary>Whether the client can delete from <c>refs/heads/</c>.</summary>
	/// <value><c>true</c> if the client can delete from <c>refs/heads/</c>.</value>
	public virtual bool AllowBranchDeletes {
		get {
			return allowBranchDeletes;
		}
		set {
			allowBranchDeletes = value;
		}
	}

	/// <summary>
	/// Whether the client can request non-fast-forward updates of a ref,
	/// possibly making objects unreachable.
	/// </summary>
	/// <value>
	/// <c>true</c> if the client can request non-fast-forward updates
	///         of a ref, possibly making objects unreachable.
	/// </value>
	public virtual bool AllowNonFastForwards {
		get {
			return allowNonFastForwards;
		}
		set {
			allowNonFastForwards = value;
		}
	}

	/// <summary>
	/// Whether the client's commands should be performed as a single atomic
	/// transaction.
	/// </summary>
	/// <value>
	/// <c>true</c> if the client's commands should be performed as a
	///         single atomic transaction.
	/// </value>
	public virtual bool IsAtomic {
		get {
			return atomic;
		}
		set {
			this.atomic = value;
		}
	}

	/// <summary>Get identity of the user making the changes in the reflog.</summary>
	/// <value>identity of the user making the changes in the reflog.</value>
	public virtual PersonIdent RefLogIdent {
		get {
			return refLogIdent;
		}
		set {
			refLogIdent = value;
		}
	}

	/// <summary>Get the hook used while advertising the refs to the client</summary>
	/// <value>the hook used while advertising the refs to the client</value>
	public virtual global::NGit.Transport.AdvertiseRefsHook AdvertiseRefsHook {
		get {
			return advertiseRefsHook;
		}
		set {
			if (value != null) {
				this.advertiseRefsHook = value;
			}
			else {
				this.advertiseRefsHook = global::NGit.Transport.AdvertiseRefsHook.DEFAULT;
			}
		}
	}

	/// <summary>Get the filter used while advertising the refs to the client</summary>
	/// <value>the filter used while advertising the refs to the client</value>
	public virtual global::NGit.Transport.RefFilter RefFilter {
		get {
			return refFilter;
		}
		set {
			this.refFilter = value != null ? value : global::NGit.Transport.RefFilter.DEFAULT;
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

	/// <summary>Set the maximum number of command bytes to read from the client.</summary>
	/// <param name="limit">command limit in bytes; if 0 there is no limit.</param>
	public virtual void SetMaxCommandBytes(long limit) {
		maxCommandBytes = limit;
	}

	/// <summary>Set the maximum number of command bytes to discard from the client.</summary>
	/// <param name="limit">
	/// discard limit in bytes; if 0 there is no limit; if -1 the
	///            implementation tries to set a reasonable default.
	/// </param>
	/// <remarks>
	/// <para>
	/// Discarding remaining bytes allows this instance to consume the rest of
	/// the command block and send a human readable over-limit error via the
	/// side-band channel. If the client sends an excessive number of bytes this
	/// limit kicks in and the instance disconnects, resulting in a non-specific
	/// 'pipe closed', 'end of stream', or similar generic error at the client.
	/// </para><para>
	/// When the limit is set to <c>-1</c> the implementation will default to
	/// the larger of <c>3 * maxCommandBytes</c> or <c>3 MiB</c>.</para>
	/// </remarks>
	public virtual void SetMaxCommandDiscardBytes(long limit) {
		maxDiscardBytes = limit;
	}

	/// <summary>Set the maximum allowed Git object size.</summary>
	/// <param name="limit">the Git object size limit. If zero then there is not limit.</param>
	/// <remarks>
	/// If an object is larger than the given size the pack-parsing will throw an
	/// exception aborting the receive-pack operation.
	/// </remarks>
	public virtual void SetMaxObjectSizeLimit(long limit) {
		maxObjectSizeLimit = limit;
	}

	/// <summary>Set the maximum allowed pack size.</summary>
	/// <param name="limit">the pack size limit, in bytes</param>
	/// <remarks>A pack exceeding this size will be rejected.</remarks>
	public virtual void SetMaxPackSizeLimit(long limit) {
		if (limit < 0) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().receivePackInvalidLimit, Long.ValueOf(limit)));
		}
		maxPackSizeLimit = limit;
	}

	/// <summary>Check whether the client expects a side-band stream.</summary>
	/// <value>
	/// true if the client has advertised a side-band capability, false
	///         otherwise.
	/// </value>
	/// <exception cref="RequestNotYetReadException">
	/// if the client's request has not yet been read from the wire,
	///             so we do not know if they expect side-band. Note that the
	///             client may have already written the request, it just has not
	///             been read.
	/// </exception>
	public virtual bool IsSideBand {
		get {
			CheckRequestWasRead();
			return enabledCapabilities.ContainsKey(GitProtocolConstants.CAPABILITY_SIDE_BAND_64K);
		}
	}

	/// <summary>Whether clients may request avoiding noisy progress messages.</summary>
	/// <value>true if clients may request avoiding noisy progress messages.</value>
	public virtual bool AllowQuiet {
		get {
			return allowQuiet;
		}
		set {
			allowQuiet = value;
		}
	}

	/// <summary>Whether the server supports receiving push options.</summary>
	/// <value>true if the server supports receiving push options.</value>
	public virtual bool AllowPushOptions {
		get {
			return allowPushOptions;
		}
		set {
			allowPushOptions = value;
		}
	}

	/// <summary>True if the client wants less verbose output.</summary>
	/// <value>true if the client has requested the server to be less verbose.</value>
	/// <exception cref="RequestNotYetReadException">
	/// if the client's request has not yet been read from the wire,
	///             so we do not know if they expect side-band. Note that the
	///             client may have already written the request, it just has not
	///             been read.
	/// </exception>
	public virtual bool IsQuiet {
		get {
			CheckRequestWasRead();
			return quiet;
		}
	}

	/// <summary>Set the configuration for push certificate verification.</summary>
	/// <param name="cfg">
	/// new configuration; if this object is null or its
	///            <see cref="SignedPushConfig.CertNonceSeed"/> is null, push
	///            certificate verification will be disabled.
	/// </param>
	public virtual void SetSignedPushConfig(SignedPushConfig cfg) {
		signedPushConfig = cfg;
	}

	private global::NGit.Transport.PushCertificateParser PushCertificateParser {
		get {
			if (pushCertificateParser == null) {
				pushCertificateParser = new global::NGit.Transport.PushCertificateParser(db, signedPushConfig);
			}
			return pushCertificateParser;
		}
	}

	/// <summary>Get the user agent of the client.</summary>
	/// <returns>
	/// user agent supplied by the client. Available only if the client
	///         is new enough to advertise its user agent.
	/// </returns>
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
	public virtual string GetPeerUserAgent() {
		if (enabledCapabilities == null || enabledCapabilities.IsEmpty()) {
			return userAgent;
		}
		return enabledCapabilities.GetOrDefault(GitProtocolConstants.OPTION_AGENT, userAgent);
	}

	/// <summary>Get all of the command received by the current request.</summary>
	/// <value>all of the command received by the current request.</value>
	public virtual List<ReceiveCommand> AllCommands => Collections.UnmodifiableList<ReceiveCommand>(commands);

	/// <summary>Set an error handler for <see cref="ReceiveCommand"/>.</summary>
	/// <param name="receiveCommandErrorHandler">the error handler</param>
	public virtual void SetReceiveCommandErrorHandler(ReceiveCommandErrorHandler receiveCommandErrorHandler) {
		this.receiveCommandErrorHandler = receiveCommandErrorHandler;
	}

	/// <summary>Send an error message to the client.</summary>
	/// <param name="what">
	/// string describing the problem identified by the hook. The
	///            string must not end with an LF, and must not contain an LF.
	/// </param>
	/// <remarks>
	/// <para>
	/// If any error messages are sent before the references are advertised to
	/// the client, the errors will be sent instead of the advertisement and the
	/// receive operation will be aborted. All clients should receive and display
	/// such early stage errors.
	/// </para><para>
	/// If the reference advertisements have already been sent, messages are sent
	/// in a side channel. If the client doesn't support receiving messages, the
	/// message will be discarded, with no other indication to the caller or to
	/// the client.
	/// </para><para>
	/// <see cref="global::NGit.Transport.PreReceiveHook"/>s should always try to
	/// use
	/// <see cref="ReceiveCommand.SetResult"/>
	/// with a result status of
	/// <see cref="ReceiveCommand.Result.REJECTED_OTHER_REASON"/>
	/// to indicate any reasons for rejecting an update. Messages attached to a
	/// command are much more likely to be returned to the client.</para>
	/// </remarks>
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
		msgOutWrapper.Write(Constants.Encode(what + "\n"));
		//$NON-NLS-1$
	}

	/// <summary>Get an underlying stream for sending messages to the client.</summary>
	/// <value>an underlying stream for sending messages to the client.</value>
	public virtual OutputStream MessageOutputStream => msgOutWrapper;

	/// <summary>
	/// Get whether or not a pack has been received.
	///
	/// This can be called before calling <see cref="ReceivePack.PackSize"/> to avoid causing
	/// <c>IllegalStateException</c> when the pack size was not set because no
	/// pack was received.
	/// </summary>
	/// <returns>true if a pack has been received.</returns>
	public virtual bool HasReceivedPack() {
		return packSize != null;
	}

	/// <summary>
	/// Get the size of the received pack file including the index size.
	///
	/// This can only be called if the pack is already received.
	/// </summary>
	/// <value>the size of the received pack including index size</value>
	/// <exception cref="System.InvalidOperationException">if called before the pack has been received</exception>
	public virtual long PackSize {
		get {
			if (packSize != null) {
				return packSize.LongValue();
			}
			throw new System.InvalidOperationException(JGitText.Get().packSizeNotSetYet);
		}
	}

	/// <summary>Get the commits from the client's shallow file.</summary>
	/// <value>
	/// if the client is a shallow repository, the list of edge commits
	///         that define the client's shallow boundary. Empty set if the
	///         client is earlier than Git 1.9, or is a full clone.
	/// </value>
	protected internal virtual Set<ObjectId> ClientShallowCommits => clientShallowCommits;

	/// <summary>Whether any commands to be executed have been read.</summary>
	/// <returns><c>true</c> if any commands to be executed have been read.</returns>
	private bool HasCommands() {
		return !commands.IsEmpty();
	}

	/// <summary>Whether an error occurred that should be advertised.</summary>
	/// <returns>true if an error occurred that should be advertised.</returns>
	private bool HasError() {
		return advertiseError != null;
	}

	/// <summary>
	/// Initialize the instance with the given streams.
	///
	/// Visible for out-of-tree subclasses (e.g. tests that need to set the
	/// streams without going through the <c>service()</c> method).
	/// </summary>
	/// <param name="input">
	/// raw input to read client commands and pack data from. Caller
	///            must ensure the input is buffered, otherwise read performance
	///            may suffer.
	/// </param>
	/// <param name="output">
	/// response back to the Git network client. Caller must ensure
	///            the output is buffered, otherwise write performance may
	///            suffer.
	/// </param>
	/// <param name="messages">
	/// secondary "notice" channel to send additional messages out
	///            through. When run over SSH this should be tied back to the
	///            standard error channel of the command execution. For most
	///            other network connections this should be null.
	/// </param>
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
			timeoutIn.Timeout = timeout * 1000;
			o.Timeout = timeout * 1000;
			rawIn = timeoutIn;
			rawOut = o;
		}
		pckIn = new PacketLineIn(rawIn);
		pckOut = new PacketLineOut(rawOut);
		pckOut.SetFlushOnEnd(false);
		enabledCapabilities = new HashMap<string, string>();
		commands = new ArrayList<ReceiveCommand>();
	}

	/// <summary>Get advertised refs, or the default if not explicitly advertised.</summary>
	/// <returns>advertised refs, or the default if not explicitly advertised.</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private Map<string, Ref> GetAdvertisedOrDefaultRefs() {
		if (refs == null) {
			SetAdvertisedRefs(null, null);
		}
		return refs;
	}

	/// <summary>
	/// Receive a pack from the stream and check connectivity if necessary.
	///
	/// Visible for out-of-tree subclasses. Subclasses overriding this method
	/// should invoke this implementation, as it alters the instance state (e.g.
	/// it reads the pack from the input and parses it before running the
	/// connectivity checks).
	/// </summary>
	/// <exception cref="System.IO.IOException">an error occurred during unpacking or connectivity checking.</exception>
	/// <exception cref="LargeObjectException">an large object needs to be opened for the check.</exception>
	/// <exception cref="SubmoduleValidator.SubmoduleValidationException">fails to validate the submodule.</exception>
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

	/// <summary>Unlock the pack written by this object.</summary>
	/// <exception cref="System.IO.IOException">the pack could not be unlocked.</exception>
	private void UnlockPack() {
		if (packLock != null) {
			packLock.Unlock();
			packLock = null;
		}
	}

	/// <summary>Generate an advertisement of available refs and capabilities.</summary>
	/// <param name="adv">the advertisement formatter.</param>
	/// <exception cref="System.IO.IOException">the formatter failed to write an advertisement.</exception>
	/// <exception cref="ServiceMayNotContinueException">the hook denied advertisement.</exception>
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
		string nonce = PushCertificateParser.AdvertiseNonce;
		if (nonce != null) {
			adv.AdvertiseCapability(nonce);
		}
		if (db.RefDatabase.PerformsAtomicTransactions()) {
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
		if (adv.IsEmpty) {
			adv.AdvertiseId(ObjectId.ZeroId(), "capabilities^{}");
			//$NON-NLS-1$
		}
		adv.End();
	}

	/// <summary>
	/// Returns the statistics on the received pack if available. This should be
	/// called after <c>receivePack</c> is called.
	/// </summary>
	/// <value>ReceivedPackStatistics</value>
	public virtual global::NGit.Transport.ReceivedPackStatistics ReceivedPackStatistics => stats;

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

	/// <summary>Receive a list of commands from the input.</summary>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private void RecvCommands() {
		PacketLineIn pck = maxCommandBytes > 0 ? new PacketLineIn(rawIn, maxCommandBytes) : pckIn;
		global::NGit.Transport.PushCertificateParser certParser = PushCertificateParser;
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
					enabledCapabilities = firstLine.Capabilities;
					line = firstLine.Line;
					EnableCapabilities();
					if (line.Equals(GitProtocolConstants.OPTION_PUSH_CERT)) {
						certParser.ReceiveHeader(pck, !IsBiDirectionalPipe);
						continue;
					}
				}
				if (line.Equals(global::NGit.Transport.PushCertificateParser.BEGIN_SIGNATURE)) {
					certParser.ReceiveSignature(pck);
					continue;
				}
				ReceiveCommand cmd = ParseCommand(line);
				if (cmd.RefName.Equals(Constants.HEAD)) {
					cmd.SetResult(ReceiveCommand.Result.REJECTED_CURRENT_BRANCH);
				}
				else {
					cmd.SetRef(refs.Get(cmd.RefName));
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
				ValidateCertificatePushOptions(pushCert.PushOptions, pushOptions, commands);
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

	/// <summary>
	/// Validates that push options in the certificate match the post-command
	/// push options. If they don't match, marks all commands as rejected.
	/// </summary>
	/// <param name="certPushOptions">the push options from the certificate</param>
	/// <param name="postCommandPushOptions">the push options sent after commands (may be null)</param>
	/// <param name="commands">the list of commands to reject if validation fails</param>
	/// <remarks>
	/// This prevents tampering with signed push certificates by ensuring the
	/// options that were signed match exactly the options sent after the
	/// commands.
	/// </remarks>
	internal static void ValidateCertificatePushOptions(List<string> certPushOptions, List<string> postCommandPushOptions, List<ReceiveCommand> commands) {
		List<string> postOptions = postCommandPushOptions == null ? Collections.EmptyList<string>() : postCommandPushOptions;
		if (!Objects.Equals(certPushOptions, postOptions)) {
			// Mark all commands as rejected like in C Git.
			foreach (ReceiveCommand cmd in commands) {
				cmd.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, JGitText.Get().pushCertificateInconsistentPushOptions);
			}
		}
	}

	/// <param name="in">request stream.</param>
	/// <exception cref="System.IO.IOException">request line cannot be read.</exception>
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

	/// <summary>Enable capabilities based on a previously read capabilities line.</summary>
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

	/// <summary>Check if the peer requested a capability.</summary>
	/// <param name="name">protocol name identifying the capability.</param>
	/// <returns>true if the peer requested the capability to be enabled.</returns>
	private bool IsCapabilityEnabled(string name) {
		return enabledCapabilities.ContainsKey(name);
	}

	private void CheckRequestWasRead() {
		if (enabledCapabilities == null) {
			throw new RequestNotYetReadException();
		}
	}

	/// <summary>Whether a pack is expected based on the list of commands.</summary>
	/// <returns><c>true</c> if a pack is expected based on the list of commands.</returns>
	private bool NeedPack() {
		foreach (ReceiveCommand cmd in commands) {
			if (cmd.GetType() != ReceiveCommand.Type.DELETE) {
				return true;
			}
		}
		return false;
	}

	/// <summary>Receive a pack from the input and store it in the repository.</summary>
	/// <exception cref="System.IO.IOException">an error occurred reading or indexing the pack.</exception>
	private void DoReceivePack() {
		// It might take the client a while to pack the objects it needs
		// to send to us. We should increase our timeout so we don't
		// abort while the client is computing.
		//
		if (timeoutIn != null) {
			timeoutIn.Timeout = 10 * timeout * 1000;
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
			if (RefLogIdent != null) {
				lockMsg += " from " + RefLogIdent.ToExternalString();
			}
			//$NON-NLS-1$
			parser = ins.NewPackParser(PackInputStream());
			parser.AllowThin = true;
			parser.SetNeedNewObjectIds(checkReferencedAreReachable || retainParsedObjectIDs);
			parser.SetNeedBaseObjectIds(checkReferencedAreReachable);
			parser.CheckEofAfterPackFooter = !biDirectionalPipe && !ExpectDataAfterPackFooter;
			parser.ExpectDataAfterPackFooter = ExpectDataAfterPackFooter;
			parser.SetObjectChecker(objectChecker);
			parser.LockMessage = lockMsg;
			parser.SetMaxObjectSizeLimit(maxObjectSizeLimit);
			packLock = parser.Parse(receiving, resolving);
			packSize = Long.ValueOf(parser.PackSize);
			stats = parser.ReceivedPackStatistics;
			ins.Flush();
		}
		if (timeoutIn != null) {
			timeoutIn.Timeout = timeout * 1000;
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
		return CheckReceivedObjects || CheckReferencedObjectsAreReachable || !ClientShallowCommits.IsEmpty();
	}

	private void CheckSubmodules() {
		ObjectDatabase odb = db.ObjectDatabase;
		if (objectChecker == null) {
			return;
		}
		foreach (GitmoduleEntry entry in objectChecker.Gitsubmodules) {
			AnyObjectId blobId = entry.BlobId;
			ObjectLoader blob = odb.Open(blobId, Constants.OBJ_BLOB);
			SubmoduleValidator.AssertValidGitModulesFile(Strings.New(blob.Bytes, StandardCharsets.UTF_8));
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
		info.CheckObjects = checkReferencedAreReachable;
		info.Commands = AllCommands;
		info.Repository = db;
		info.Parser = parser;
		info.Walk = walk;
		return info;
	}

	/// <summary>Validate the command list.</summary>
	private void ValidateCommands() {
		foreach (ReceiveCommand cmd in commands) {
			Ref @ref = cmd.Ref;
			if (cmd.GetResult() != ReceiveCommand.Result.NOT_ATTEMPTED) {
				continue;
			}
			if (cmd.GetType() == ReceiveCommand.Type.DELETE) {
				if (!AllowDeletes) {
					// Deletes are not supported on this repository.
					cmd.SetResult(ReceiveCommand.Result.REJECTED_NODELETE);
					continue;
				}
				if (!AllowBranchDeletes && @ref.Name.StartsWithOrdinal(Constants.R_HEADS)) {
					// Branches cannot be deleted, but other refs can.
					cmd.SetResult(ReceiveCommand.Result.REJECTED_NODELETE);
					continue;
				}
			}
			if (cmd.GetType() == ReceiveCommand.Type.CREATE) {
				if (!AllowCreates) {
					cmd.SetResult(ReceiveCommand.Result.REJECTED_NOCREATE);
					continue;
				}
				if (@ref != null && !AllowNonFastForwards) {
					// Creation over an existing ref is certainly not going
					// to be a fast-forward update. We can reject it early.
					//
					cmd.SetResult(ReceiveCommand.Result.REJECTED_NONFASTFORWARD);
					continue;
				}
				if (cmd.RefName.StartsWithOrdinal(Constants.R_REFS) && !global::NGit.Repository.IsValidRefName(cmd.RefName.Substring(Constants.R_REFS.Length))) {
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
				ObjectId id = @ref.ObjectId;
				if (id == null) {
					id = ObjectId.ZeroId();
				}
				if (!ObjectId.ZeroId().Equals(cmd.OldId) && !id.Equals(cmd.OldId)) {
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
				ObjectId id = @ref.ObjectId;
				if (id == null) {
					// We cannot update unborn branch
					cmd.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, JGitText.Get().cannotUpdateUnbornBranch);
					continue;
				}
				if (!id.Equals(cmd.OldId)) {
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
					oldObj = walk.ParseAny(cmd.OldId);
				}
				catch (System.IO.IOException e) {
					receiveCommandErrorHandler.HandleOldIdValidationException(cmd, e);
					continue;
				}
				try {
					newObj = walk.ParseAny(cmd.NewId);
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
				if (cmd.GetType() == ReceiveCommand.Type.UPDATE_NONFASTFORWARD && !AllowNonFastForwards) {
					cmd.SetResult(ReceiveCommand.Result.REJECTED_NONFASTFORWARD);
					continue;
				}
			}
			if (!cmd.RefName.StartsWithOrdinal(Constants.R_REFS)) {
				cmd.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, JGitText.Get().funnyRefname);
			}
			if (!global::NGit.Repository.IsValidRefName(cmd.RefName) && !(cmd.GetType() == ReceiveCommand.Type.DELETE && global::NGit.Repository.IsValidRefName(cmd.RefName.Substring(Constants.R_REFS.Length)))) {
				cmd.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, JGitText.Get().funnyRefname);
			}
		}
	}

	/// <summary>Whether any commands have been rejected so far.</summary>
	/// <returns>if any commands have been rejected so far.</returns>
	private bool AnyRejects() {
		foreach (ReceiveCommand cmd in commands) {
			if (cmd.GetResult() != ReceiveCommand.Result.NOT_ATTEMPTED && cmd.GetResult() != ReceiveCommand.Result.OK) {
				return true;
			}
		}
		return false;
	}

	/// <summary>Set the result to fail for any command that was not processed yet.</summary>
	private void FailPendingCommands() {
		ReceiveCommand.Abort(commands);
	}

	/// <summary>Filter the list of commands according to result.</summary>
	/// <param name="want">desired status to filter by.</param>
	/// <returns>
	/// a copy of the command list containing only those commands with
	///         the desired status.
	/// </returns>
	protected internal virtual List<ReceiveCommand> FilterCommands(ReceiveCommand.Result want) {
		return ReceiveCommand.Filter(commands, want);
	}

	/// <summary>Execute commands to update references.</summary>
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
		BatchRefUpdate batch = db.RefDatabase.NewBatchUpdate();
		batch.SetAllowNonFastForwards(AllowNonFastForwards);
		batch.SetAtomic(IsAtomic);
		batch.SetRefLogIdent(RefLogIdent);
		batch.SetRefLogMessage("push", true);
		//$NON-NLS-1$
		batch.AddCommand(toApply);
		try {
			batch.SetPushCertificate(PushCertificate);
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

	/// <summary>Send a status report.</summary>
	/// <param name="unpackError">an error that occurred during unpacking, or <c>null</c></param>
	/// <exception cref="System.IO.IOException">an error occurred writing the status report.</exception>
	private void SendStatusReport(System.Exception unpackError) {
		ReceivePack.Reporter @out = new Reporter_3(this);
		try {
			if (unpackError != null) {
				@out.SendString("unpack error " + unpackError.Message);
				//$NON-NLS-1$
				if (reportStatus) {
					foreach (ReceiveCommand cmd in commands) {
						@out.SendString("ng " + cmd.RefName + " n/a (unpacker error)");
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
						@out.SendString("ok " + cmd.RefName);
						//$NON-NLS-1$
					}
					continue;
				}
				StringBuilder r = new StringBuilder();
				if (reportStatus) {
					r.Append("ng ").Append(cmd.RefName).Append(" ");
					//$NON-NLS-1$ //$NON-NLS-2$
				}
				else {
					r.Append(" ! [rejected] ").Append(cmd.RefName).Append(" (");
					//$NON-NLS-1$
				}
				if (cmd.GetResult() == ReceiveCommand.Result.REJECTED_MISSING_OBJECT) {
					if (cmd.Message == null) {
						r.Append("missing object(s)");
					}
					else if (cmd.Message.Length == Constants.OBJECT_ID_STRING_LENGTH) {
						// TODO: Using get/setMessage to store an OID is a
						// misuse. The caller should set a full error message.
						r.Append("object ");
						//$NON-NLS-1$
						r.Append(cmd.Message);
						r.Append(" missing");
						//$NON-NLS-1$
					}
					else {
						r.Append(cmd.Message);
					}
				}
				else if (cmd.Message != null) {
					r.Append(cmd.Message);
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

	/// <summary>Close and flush (if necessary) the underlying streams.</summary>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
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

	/// <summary>Release any resources used by this object.</summary>
	/// <exception cref="System.IO.IOException">the pack could not be unlocked.</exception>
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

	/// <summary>Interface for reporting status messages.</summary>
	internal abstract class Reporter {
		internal abstract void SendString(string s);
	}

	/// <summary>Get the push certificate used to verify the pusher's identity.</summary>
	/// <value>
	/// the parsed certificate, or null if push certificates are disabled
	///         or no cert was presented by the client.
	/// </value>
	/// <remarks>Only valid after commands are read from the wire.</remarks>
	public virtual global::NGit.Transport.PushCertificate PushCertificate {
		get {
			return pushCert;
		}
		set {
			pushCert = value;
		}
	}

	/// <summary>Gets an unmodifiable view of the option strings associated with the push.</summary>
	/// <value>an unmodifiable view of pushOptions, or null (if pushOptions is).</value>
	public virtual List<string> PushOptions {
		get {
			if (AllowPushOptions && usePushOptions) {
				return Collections.UnmodifiableList<string>(pushOptions);
			}
			// The client doesn't support push options. Return null to
			// distinguish this from the case where the client declared support
			// for push options and sent an empty list of them.
			return null;
		}
		set {
			usePushOptions = value != null;
			pushOptions = value;
		}
	}

	/// <summary>Get the hook invoked before updates occur.</summary>
	/// <value>the hook invoked before updates occur.</value>
	public virtual global::NGit.Transport.PreReceiveHook PreReceiveHook {
		get {
			return preReceive;
		}
		set {
			preReceive = value != null ? value : global::NGit.Transport.PreReceiveHook.NULL;
		}
	}

	/// <summary>Get the hook invoked after updates occur.</summary>
	/// <value>the hook invoked after updates occur.</value>
	public virtual global::NGit.Transport.PostReceiveHook PostReceiveHook {
		get {
			return postReceive;
		}
		set {
			postReceive = value != null ? value : global::NGit.Transport.PostReceiveHook.NULL;
		}
	}

	/// <summary>Get the current unpack error handler.</summary>
	/// <value>the current unpack error handler.</value>
	public virtual global::NGit.Transport.UnpackErrorHandler UnpackErrorHandler {
		get {
			return unpackErrorHandler;
		}
		set {
			this.unpackErrorHandler = value;
		}
	}

	/// <summary>Get the client session-id</summary>
	/// <value>The client session-id.</value>
	public virtual string ClientSID => clientSID;

	/// <summary>Execute the receive task on the socket.</summary>
	/// <param name="input">
	/// raw input to read client commands and pack data from. Caller
	///            must ensure the input is buffered, otherwise read performance
	///            may suffer.
	/// </param>
	/// <param name="output">
	/// response back to the Git network client. Caller must ensure
	///            the output is buffered, otherwise write performance may
	///            suffer.
	/// </param>
	/// <param name="messages">
	/// secondary "notice" channel to send additional messages out
	///            through. When run over SSH this should be tied back to the
	///            standard error channel of the command execution. For most
	///            other network connections this should be null.
	/// </param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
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

	/// <summary>Execute the receive task on the socket.</summary>
	/// <param name="input">
	/// raw input to read client commands and pack data from. Caller
	///            must ensure the input is buffered, otherwise read performance
	///            may suffer.
	/// </param>
	/// <param name="output">
	/// response back to the Git network client. Caller must ensure
	///            the output is buffered, otherwise write performance may
	///            suffer.
	/// </param>
	/// <param name="messages">
	/// secondary "notice" channel to send additional messages out
	///            through. When run over SSH this should be tied back to the
	///            standard error channel of the command execution. For most
	///            other network connections this should be null.
	/// </param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// Same as <see cref="ReceivePack.Receive"/>, but the exceptions are not reported to the
	/// client yet.
	/// </remarks>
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
		if (IsBiDirectionalPipe) {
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
					IsAtomic = IsCapabilityEnabled(GitProtocolConstants.CAPABILITY_ATOMIC);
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
				global::NGit.Transport.ReceivedPackStatistics.Builder statsBuilder = stats != null ? global::NGit.Transport.ReceivedPackStatistics.Builder.ToBuilder(stats) : new global::NGit.Transport.ReceivedPackStatistics.Builder();
				stats = statsBuilder.SetTimeNegotiating(timeNegotiating).SetTimeReceiving(timeReceiving).SetTimeCheckingConnectivity(timeCheckingConnectivity).SetTimePreReceiveHooks(timePreReceiveHooks).SetTimeProcessingCommands(timeProcessingCommands).Build();
				SendStatusReport(null);
			}
			AutoGc();
		}
	}

	private void AutoGc() {
		global::NGit.Repository repo = Repository;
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
		if (!global::NGit.Repository.IsValidRefName(name)) {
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

	internal class DefaultUnpackErrorHandler : global::NGit.Transport.UnpackErrorHandler {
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
