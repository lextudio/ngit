/*
 * Copyright (C) 2008, 2010 Google Inc.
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
using AnyObjectId = NGit.AnyObjectId;
using CommitTimeRevFilter = NGit.Revwalk.Filter.CommitTimeRevFilter;
using Config = NGit.Config;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;
using MutableObjectId = NGit.MutableObjectId;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectDatabase = NGit.ObjectDatabase;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using PackProtocolException = NGit.Errors.PackProtocolException;
using RemoteRepositoryException = NGit.Errors.RemoteRepositoryException;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFilter = NGit.Revwalk.Filter.RevFilter;
using RevFlag = NGit.Revwalk.RevFlag;
using RevObject = NGit.Revwalk.RevObject;
using RevSort = NGit.Revwalk.RevSort;
using RevWalk = NGit.Revwalk.RevWalk;
using StringUtils = NGit.Util.StringUtils;
using TemporaryBuffer = NGit.Util.TemporaryBuffer;
using TransportException = NGit.Errors.TransportException;

/// <summary>Fetch implementation using the native Git pack transfer service.</summary>
/// <remarks>
/// <para>
/// This is the canonical implementation for transferring objects from the remote
/// repository to the local repository by talking to the 'git-upload-pack'
/// service. Objects are packed on the remote side into a pack file and then sent
/// down the pipe to us.
/// </para><para>
/// This connection requires only a bi-directional pipe or socket, and thus is
/// easily wrapped up into a local process pipe, anonymous TCP socket, or a
/// command executed through an SSH tunnel.
/// </para><para>
/// If <see cref="BasePackConnection.statelessRPC"/> is
/// <c>true</c>, this connection can be tunneled over a request-response style
/// RPC system like HTTP. The RPC call boundary is determined by this class
/// switching from writing to the OutputStream to reading from the InputStream.
/// </para><para>
/// Concrete implementations should just call
/// <see cref="BasePackConnection.Init"/> and
/// <see cref="BasePackConnection.ReadAdvertisedRefs"/> methods in constructor or before any use. They
/// should also handle resources releasing in <c>close()</c> method if needed.</para>
/// </remarks>
public abstract class BasePackFetchConnection : BasePackConnection, IFetchConnection {
	/// <summary>Maximum number of 'have' lines to send before giving up.</summary>
	/// <remarks>
	/// During <c>negotiate(ProgressMonitor, boolean, Set)</c> we send at most this many
	/// commits to the remote peer as 'have' lines without an ACK response before
	/// we give up.
	/// </remarks>
	[Sharpen.JavaName("MAX_HAVES")] private const int MaxHaves = 256;

	/// <summary>Amount of data the client sends before starting to read.</summary>
	/// <remarks>
	/// Any output stream given to the client must be able to buffer this many
	/// bytes before the client will stop writing and start reading from the
	/// input stream. If the output stream blocks before this many bytes are in
	/// the send queue, the system will deadlock.
	/// </remarks>
	[Sharpen.JavaName("MIN_CLIENT_BUFFER")] protected internal const int MinClientBuffer = 2 * 32 * 46 + 8;

	/// <summary>Include tags if we are also including the referenced objects.</summary>
	[Sharpen.JavaName("OPTION_INCLUDE_TAG")] public const string OptionIncludeTag = "include-tag";

	/// <summary>Multi-ACK support for improved negotiation.</summary>
	[Sharpen.JavaName("OPTION_MULTI_ACK")] public const string OptionMultiAck = "multi_ack";

	/// <summary>Multi-ACK detailed support for improved negotiation.</summary>
	[Sharpen.JavaName("OPTION_MULTI_ACK_DETAILED")] public const string OptionMultiAckDetailed = "multi_ack_detailed";

	/// <summary>The client supports packs with deltas but not their bases.</summary>
	[Sharpen.JavaName("OPTION_THIN_PACK")] public const string OptionThinPack = "thin-pack";

	/// <summary>The client supports using the side-band for progress messages.</summary>
	[Sharpen.JavaName("OPTION_SIDE_BAND")] public const string OptionSideBand = "side-band";

	/// <summary>The client supports using the 64K side-band for progress messages.</summary>
	[Sharpen.JavaName("OPTION_SIDE_BAND_64K")] public const string OptionSideBand64k = "side-band-64k";

	/// <summary>The client supports packs with OFS deltas.</summary>
	[Sharpen.JavaName("OPTION_OFS_DELTA")] public const string OptionOfsDelta = "ofs-delta";

	/// <summary>The client supports shallow fetches.</summary>
	[Sharpen.JavaName("OPTION_SHALLOW")] public const string OptionShallow = "shallow";

	/// <summary>The client does not want progress messages and will ignore them.</summary>
	[Sharpen.JavaName("OPTION_NO_PROGRESS")] public const string OptionNoProgress = "no-progress";

	/// <summary>The client supports receiving a pack before it has sent "done".</summary>
	[Sharpen.JavaName("OPTION_NO_DONE")] public const string OptionNoDone = "no-done";

	/// <summary>
	/// The client supports fetching objects at the tip of any ref, even if not
	/// advertised.
	/// </summary>
	[Sharpen.JavaName("OPTION_ALLOW_TIP_SHA1_IN_WANT")] public const string OptionAllowTipSha1InWant = "allow-tip-sha1-in-want";

	/// <summary>
	/// The client supports fetching objects that are reachable from a tip of a
	/// ref that is allowed to fetch.
	/// </summary>
	[Sharpen.JavaName("OPTION_ALLOW_REACHABLE_SHA1_IN_WANT")] public const string OptionAllowReachableSha1InWant = "allow-reachable-sha1-in-want";

	/// <summary>The client specified a filter expression.</summary>
	[Sharpen.JavaName("OPTION_FILTER")] public const string OptionFilter = "filter";

	private readonly RevWalk walk;

	/// <summary>All commits that are immediately reachable by a local ref.</summary>
	private global::NGit.Revwalk.RevCommitList<RevCommit> reachableCommits;

	/// <summary>Marks an object as having all its dependencies.</summary>
	internal readonly RevFlag REACHABLE;

	/// <summary>Marks a commit known to both sides of the connection.</summary>
	internal readonly RevFlag COMMON;

	/// <summary>Like <c>COMMON</c> but means its also in <c>pckState</c>.</summary>
	private readonly RevFlag STATE;

	/// <summary>Marks a commit listed in the advertised refs.</summary>
	internal readonly RevFlag ADVERTISED;

	private GitProtocolConstants.MultiAck multiAck = GitProtocolConstants.MultiAck.Off;

	private bool thinPack;

	private bool sideband;

	private bool includeTags;

	private bool allowOfsDelta;

	private bool useNegotiationTip;

	private bool noDone;

	private bool noProgress;

	private string lockMessage;

	private IPackLock packLock;

	private int maxHaves;

	private int? depth;

	private Instant deepenSince;

	private List<string> deepenNots;

	/// <summary>
	/// RPC state, if <see cref="BasePackConnection.statelessRPC"/> is true or protocol
	/// V2 is used.
	/// </summary>
	private TemporaryBuffer.Heap state;

	private PacketLineOut pckState;

	/// <summary>
	/// Either FilterSpec.NO_FILTER for a filter that doesn't filter
	/// anything, or a filter that indicates what and what not to send to the
	/// server.
	/// </summary>
	private readonly FilterSpec filterSpec;

	/// <summary>Create a new connection to fetch using the native git transport.</summary>
	/// <param name="packTransport">the transport.</param>
	public BasePackFetchConnection(IPackTransport packTransport) : base(packTransport) {
		if (local != null) {
			BasePackFetchConnection.FetchConfig cfg = GetFetchConfig();
			allowOfsDelta = cfg.allowOfsDelta;
			maxHaves = cfg.maxHaves;
			useNegotiationTip = cfg.useNegotiationTip;
		}
		else {
			allowOfsDelta = true;
			maxHaves = Integer.MAX_VALUE;
			useNegotiationTip = false;
		}
		includeTags = transport.TagOpt != TagOpt.NoTags;
		thinPack = transport.FetchThin;
		filterSpec = transport.FilterSpec;
		depth = transport.Depth;
		deepenSince = transport.DeepenSince;
		deepenNots = transport.DeepenNots;
		if (local != null) {
			walk = new RevWalk(local);
			walk.RetainBody = false;
			reachableCommits = new global::NGit.Revwalk.RevCommitList<RevCommit>();
			REACHABLE = walk.NewFlag("REACHABLE");
			//$NON-NLS-1$
			COMMON = walk.NewFlag("COMMON");
			//$NON-NLS-1$
			STATE = walk.NewFlag("STATE");
			//$NON-NLS-1$
			ADVERTISED = walk.NewFlag("ADVERTISED");
			//$NON-NLS-1$
			walk.Carry(COMMON);
			walk.Carry(REACHABLE);
			walk.Carry(ADVERTISED);
		}
		else {
			walk = null;
			REACHABLE = null;
			COMMON = null;
			STATE = null;
			ADVERTISED = null;
		}
	}

	internal class FetchConfig {
		internal readonly bool allowOfsDelta;

		internal readonly int maxHaves;

		internal readonly bool useNegotiationTip;

		internal FetchConfig(Config c) {
			allowOfsDelta = c.GetBoolean("repack", "usedeltabaseoffset", true);
			//$NON-NLS-1$ //$NON-NLS-2$
			maxHaves = c.GetInt("fetch", "maxhaves", Integer.MAX_VALUE);
			//$NON-NLS-1$ //$NON-NLS-2$
			useNegotiationTip = c.GetBoolean("fetch", "usenegotiationtip", false);
		}

		internal FetchConfig(bool allowOfsDelta, int maxHaves) : this(allowOfsDelta, maxHaves, false) {
		}

		/// <param name="allowOfsDelta">
		/// when true optimizes the pack size by deltafying base
		///            object
		/// </param>
		/// <param name="maxHaves">max haves to be sent per negotiation</param>
		/// <param name="useNegotiationTip">
		/// if true uses the wanted refs instead of all refs as source
		///            of the "have" list to send.
		/// </param>
		internal FetchConfig(bool allowOfsDelta, int maxHaves, bool useNegotiationTip) {
			this.allowOfsDelta = allowOfsDelta;
			this.maxHaves = maxHaves;
			this.useNegotiationTip = useNegotiationTip;
		}
	}

	public void Fetch(IProgressMonitor monitor, Collection<IRef> want, Set<ObjectId> have) {
		Fetch(monitor, want, have, null);
	}

	public void Fetch(IProgressMonitor monitor, Collection<IRef> want, Set<ObjectId> have, OutputStream outputStream) {
		MarkStartedOperation();
		DoFetch(monitor, want, have, outputStream);
	}

	public virtual bool DidFetchIncludeTags() {
		return false;
	}

	public virtual bool DidFetchTestConnectivity() {
		return false;
	}

	public virtual void SetPackLockMessage(string message) {
		lockMessage = message;
	}

	public virtual Collection<IPackLock> PackLocks {
		get {
			if (packLock != null) {
				return Collections.Singleton<IPackLock>(packLock);
			}
			return Collections.EmptyList<IPackLock>();
		}
	}

	private void ClearState() {
		walk.DoDispose();
		reachableCommits = null;
		state = null;
		pckState = null;
	}

	/// <summary>Execute common ancestor negotiation and fetch the objects.</summary>
	/// <param name="monitor">
	/// progress monitor to receive status updates. If the monitor is
	///            the <see cref="NullProgressMonitor.Instance"/>, then the no-progress
	///            option enabled.
	/// </param>
	/// <param name="want">the advertised remote references the caller wants to fetch.</param>
	/// <param name="have">
	/// additional objects to assume that already exist locally. This
	///            will be added to the set of objects reachable from the
	///            destination repository's references.
	/// </param>
	/// <param name="outputStream">ouputStream to write sideband messages to</param>
	/// <exception cref="TransportException">if any exception occurs.</exception>
	protected internal virtual void DoFetch(IProgressMonitor monitor, Collection<IRef> want, Set<ObjectId> have, OutputStream outputStream) {
		bool hasObjects = !have.IsEmpty();
		try {
			noProgress = (object)monitor == (object)NullProgressMonitor.Instance;
			if (hasObjects) {
				MarkRefsAdvertised();
			}
			MarkReachable(want, have, MaxTimeWanted(want, hasObjects));
			if (TransferConfig.ProtocolVersion.V2.Equals(ProtocolVersion)) {
				// Protocol V2 always is a "stateless" protocol, even over a
				// bidirectional pipe: the server serves one "fetch" request and
				// then forgets anything it has learned, so the next fetch
				// request has to re-send all wants and previously determined
				// common objects as "have"s again.
				state = new TemporaryBuffer.Heap(Integer.MAX_VALUE);
				pckState = new PacketLineOut(state);
				try {
					DoFetchV2(monitor, want, outputStream, hasObjects);
				}
				finally {
					ClearState();
				}
				return;
			}
			// Protocol V0/1
			if (statelessRPC) {
				state = new TemporaryBuffer.Heap(Integer.MAX_VALUE);
				pckState = new PacketLineOut(state);
			}
			PacketLineOut output = statelessRPC ? pckState : pckOut;
			if (SendWants(want, output, hasObjects)) {
				bool mayHaveShallow = depth != null || deepenSince != null || !deepenNots.IsEmpty();
				Set<ObjectId> shallowCommits = local.ObjectDatabase.ShallowCommits;
				if (IsCapableOf(GitProtocolConstants.CapabilityShallow)) {
					SendShallow(shallowCommits, output);
				}
				else if (mayHaveShallow) {
					throw new PackProtocolException(JGitText.Get().shallowNotSupported);
				}
				output.End();
				outNeedsEnd = false;
				Negotiate(monitor, mayHaveShallow, shallowCommits);
				ClearState();
				ReceivePack(monitor, outputStream);
			}
			else {
				// We already have everything we wanted; no request was sent,
				// so there is nothing for close() to flush-end later.
				outNeedsEnd = false;
			}
		}
		catch (BasePackFetchConnection.CancelledException ce) {
			Close();
			return;
			// Caller should test (or just know) this themselves.
		}
		catch (System.IO.IOException err) {
			Close();
			throw new TransportException(err.Message, err);
		}
		catch (System.Exception err) when (Sharpen.Throwables.IsRuntime(err)) {
			Close();
			throw new TransportException(err.Message, err);
		}
	}

	private void DoFetchV2(IProgressMonitor monitor, Collection<IRef> want, OutputStream outputStream, bool hasObjects) {
		sideband = true;
		NegotiateBegin();
		pckState.WriteString("command=" + GitProtocolConstants.CommandFetch);
		//$NON-NLS-1$
		// Capabilities are sent as command arguments in protocol V2
		string agent = UserAgent.Get();
		if (agent != null && IsCapableOf(GitProtocolConstants.OptionAgent)) {
			pckState.WriteString(GitProtocolConstants.OptionAgent + '=' + agent);
		}
		Set<string> capabilities = new HashSet<string>();
		string advertised = GetCapability(GitProtocolConstants.CommandFetch);
		if (!StringUtils.IsEmptyOrNull(advertised)) {
			capabilities.AddAll(Arrays.AsList<string>(advertised.SplitRegex("\\s+")));
			//$NON-NLS-1$
		}
		// Arguments
		pckState.WriteDelim();
		foreach (string capability in GetCapabilitiesV2(capabilities)) {
			pckState.WriteString(capability);
		}
		if (!SendWants(want, pckState, hasObjects)) {
			// We already have everything we wanted; no request was sent,
			// so there is nothing for close() to flush-end later.
			outNeedsEnd = false;
			return;
		}
		Set<ObjectId> shallowCommits = local.ObjectDatabase.ShallowCommits;
		if (capabilities.Contains(GitProtocolConstants.CapabilityShallow)) {
			SendShallow(shallowCommits, pckState);
		}
		else if (depth != null || deepenSince != null || !deepenNots.IsEmpty()) {
			throw new PackProtocolException(JGitText.Get().shallowNotSupported);
		}
		// If we send something, we always close it properly ourselves.
		outNeedsEnd = false;
		BasePackFetchConnection.FetchStateV2 fetchState = new BasePackFetchConnection.FetchStateV2();
		bool sentDone = false;
		for (; ; ) {
			// The "state" buffer contains the full fetch request with all
			// common objects found so far.
			state.WriteTo(@out, monitor);
			sentDone = SendNextHaveBatch(fetchState, pckOut, monitor);
			if (sentDone) {
				break;
			}
			if (ReadAcknowledgments(fetchState, pckIn, monitor)) {
				// We got a "ready": next should be a patch file.
				break;
			}
			// Note: C git reads and requires here (and after a packfile) a
			// "0002" packet in stateless RPC transports (https). This "response
			// end" packet is even mentioned in the protocol V2 technical
			// documentation. However, it is not actually part of the public
			// protocol; it occurs only in an internal protocol wrapper in the C
			// git implementation.
		}
		ClearState();
		string line = pckIn.ReadString();
		// If we sent a done, we may have an error reply here.
		if (sentDone && line.StartsWithOrdinal(GitProtocolConstants.PacketErr)) {
			throw new RemoteRepositoryException(uri, line.Substring(4));
		}
		if (GitProtocolConstants.SectionShallowInfo.Equals(line)) {
			line = HandleShallowUnshallow(shallowCommits, pckIn);
			if (!PacketLineIn.IsDelimiter(line)) {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().expectedGot, GitProtocolConstants.PacketDelim, line));
			}
			line = pckIn.ReadString();
		}
		// "wanted-refs" and "packfile-uris" would have to be
		// handled here in that order.
		if (!GitProtocolConstants.SectionPackfile.Equals(line)) {
			throw new PackProtocolException(MessageFormat.Format(JGitText.Get().expectedGot, GitProtocolConstants.SectionPackfile, line));
		}
		ReceivePack(monitor, outputStream);
	}

	/// <summary>Sends the next batch of "have"s and terminates the <c>output</c>.</summary>
	/// <param name="fetchState">
	/// is updated with information about the number of items written,
	///            and whether to expect a packfile next
	/// </param>
	/// <param name="output">to write to</param>
	/// <param name="monitor">for progress reporting and cancellation</param>
	/// <returns>
	/// <c>true</c> if a "done" was written and we should thus expect a
	///         packfile next
	/// </returns>
	/// <exception cref="System.IO.IOException">on errors</exception>
	/// <remarks>Throws <c>CancelledException</c> on cancellation</remarks>
	private bool SendNextHaveBatch(BasePackFetchConnection.FetchStateV2 fetchState, PacketLineOut output, IProgressMonitor monitor) {
		long n = 0;
		while (n < fetchState.havesToSend) {
			RevCommit c = walk.Next();
			if (c == null) {
				break;
			}
			output.WriteString(GitProtocolConstants.PacketHave + c.Id.Name() + '\n');
			n++;
			if (n % 10 == 0 && monitor.IsCancelled) {
				throw new BasePackFetchConnection.CancelledException();
			}
		}
		fetchState.havesTotal += n;
		if (n == 0 || (fetchState.hadAcks && fetchState.havesWithoutAck > MaxHaves) || fetchState.havesTotal > maxHaves) {
			output.WriteString(GitProtocolConstants.PacketDone + '\n');
			output.End();
			return true;
		}
		// Increment only after the test above. Of course we have no ACKs yet
		// for the newly added "have"s, so it makes no sense to count them
		// against the MAX_HAVES limit.
		fetchState.havesWithoutAck += n;
		output.End();
		fetchState.IncHavesToSend(statelessRPC);
		return false;
	}

	/// <summary>
	/// Reads and processes acknowledgments, adding ACKed objects as "have"s to
	/// the global state <see cref="TemporaryBuffer"/>.
	/// </summary>
	/// <param name="fetchState">to update</param>
	/// <param name="input">to read from</param>
	/// <param name="monitor">for progress reporting and cancellation</param>
	/// <returns>
	/// <c>true</c> if a "ready" was received and a packfile is expected
	///         next
	/// </returns>
	/// <exception cref="System.IO.IOException">on errors</exception>
	/// <remarks>Throws <c>CancelledException</c> on cancellation</remarks>
	private bool ReadAcknowledgments(BasePackFetchConnection.FetchStateV2 fetchState, PacketLineIn input, IProgressMonitor monitor) {
		string line = input.ReadString();
		if (!GitProtocolConstants.SectionAcknowledgments.Equals(line)) {
			throw new PackProtocolException(MessageFormat.Format(JGitText.Get().expectedGot, GitProtocolConstants.SectionAcknowledgments, line));
		}
		MutableObjectId returnedId = new MutableObjectId();
		line = input.ReadString();
		bool gotReady = false;
		long n = 0;
		while (!PacketLineIn.IsEnd(line) && !PacketLineIn.IsDelimiter(line)) {
			PacketLineIn.AckNackResult ack = PacketLineIn.ParseACKv2(line, returnedId);
			// If we got a "ready", we just skip the remaining lines after
			// having checked them for being valid. (Normally, the "ready"
			// should be the last line anyway.)
			if (!gotReady) {
				if (ack == PacketLineIn.AckNackResult.AckCommon) {
					// markCommon appends the object to the "state"
					MarkCommon(walk.ParseAny(returnedId), ack, true);
					fetchState.havesWithoutAck = 0;
					fetchState.hadAcks = true;
				}
				else if (ack == PacketLineIn.AckNackResult.AckReady) {
					gotReady = true;
				}
			}
			n++;
			if (n % 10 == 0 && monitor.IsCancelled) {
				throw new BasePackFetchConnection.CancelledException();
			}
			line = input.ReadString();
		}
		if (gotReady) {
			if (!PacketLineIn.IsDelimiter(line)) {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().expectedGot, GitProtocolConstants.PacketDelim, line));
			}
		}
		else if (!PacketLineIn.IsEnd(line)) {
			throw new PackProtocolException(MessageFormat.Format(JGitText.Get().expectedGot, GitProtocolConstants.PacketEnd, line));
		}
		return gotReady;
	}

	public override void Close() {
		if (walk != null) {
			walk.Close();
		}
		base.Close();
	}

	internal virtual BasePackFetchConnection.FetchConfig GetFetchConfig() {
		return local.GetConfig().Get<BasePackFetchConnection.FetchConfig>(new Config.SectionParserLambda<BasePackFetchConnection.FetchConfig>((a0_) => new BasePackFetchConnection.FetchConfig(a0_)));
	}

	private int MaxTimeWanted(Collection<IRef> wants, bool hasObjects) {
		int maxTime = 0;
		if (!hasObjects) {
			// we don't have any objects locally, we can immediately bail out
			return maxTime;
		}
		foreach (IRef r in wants) {
			try {
				RevObject obj = walk.ParseAny(r.ObjectId);
				if (obj is RevCommit) {
					int cTime = ((RevCommit)obj).CommitTime;
					if (maxTime < cTime) {
						maxTime = cTime;
					}
				}
			}
			catch (System.IO.IOException error) {
				// We don't have it, but we want to fetch (thus fixing error).
			}
		}
		return maxTime;
	}

	private void MarkReachable(Collection<IRef> want, Set<ObjectId> have, int maxTime) {
		Collection<IRef> refsToMark;
		if (useNegotiationTip) {
			refsToMark = TranslateToLocalTips(want);
			if (refsToMark.Size() < want.Size()) {
				refsToMark.AddAll(local.RefDatabase.GetRefs());
			}
		}
		else {
			refsToMark = local.RefDatabase.GetRefs();
		}
		MarkReachableRefTips(refsToMark);
		foreach (ObjectId id in local.GetAdditionalHaves()) {
			MarkReachable(id);
		}
		foreach (ObjectId id in have) {
			MarkReachable(id);
		}
		if (maxTime > 0) {
			// Mark reachable commits until we reach maxTime. These may
			// wind up later matching up against things we want and we
			// can avoid asking for something we already happen to have.
			//
			Instant maxWhen = Instant.OfEpochSecond(maxTime);
			walk.Sort(RevSort.CommitTimeDesc);
			walk.MarkStart(reachableCommits);
			walk.RevFilter = CommitTimeRevFilter.DoAfter(maxWhen);
			for (; ; ) {
				RevCommit c = walk.Next();
				if (c == null) {
					break;
				}
				if (c.Has(ADVERTISED) && !c.Has(COMMON)) {
					// This is actually going to be a common commit, but
					// our peer doesn't know that fact yet.
					//
					c.Add(COMMON);
					c.Carry(COMMON);
					reachableCommits.Add(c);
				}
			}
		}
	}

	private Collection<IRef> TranslateToLocalTips(Collection<IRef> want) {
		string[] refs = want.Stream().Map<string>(new FunctionLambda<IRef, string>((a0_) => a0_.Name)).Collect<Set<string>, object>(Collectors.ToSet<string>()).ToArray<string>(new IntFunctionLambda<string[]>((a0_) => new string[a0_]));
		Map<string, IRef> wantRefMap = local.RefDatabase.ExactRef(refs);
		return wantRefMap.Values().Stream().Filter(new PredicateLambda<IRef>((r) => GetRefObjectId(r) != null)).Collect<List<IRef>, object>(Collectors.ToList<IRef>());
	}

	/// <summary>Marks commits reachable.</summary>
	/// <param name="refsToMark">references that client is requesting to be marked.</param>
	private void MarkReachableRefTips(Collection<IRef> refsToMark) {
		refsToMark.Stream().Map<ObjectId>(new FunctionLambda<IRef, ObjectId>((a0_) => GetRefObjectId(a0_))).Filter(new PredicateLambda<ObjectId>((a0_) => Objects.NonNull(a0_))).ForEach(new ConsumerLambda<ObjectId>((oid) => MarkReachable(oid)));
	}

	private static ObjectId GetRefObjectId(IRef @ref) {
		ObjectId id = @ref.PeeledObjectId;
		if (id == null) {
			id = @ref.ObjectId;
		}
		return id;
	}

	private void MarkReachable(ObjectId id) {
		try {
			RevCommit o = walk.ParseCommit(id);
			if (!o.Has(REACHABLE)) {
				o.Add(REACHABLE);
				reachableCommits.Add(o);
			}
		}
		catch (System.IO.IOException readError) {
			// If we cannot read the value of the ref skip it.
		}
	}

	private bool SendWants(Collection<IRef> want, PacketLineOut p, bool hasObjects) {
		bool first = true;
		foreach (IRef r in want) {
			ObjectId objectId = r.ObjectId;
			if (objectId == null) {
				continue;
			}
			// if depth is set we need to fetch the objects even if they are already available
			if (transport.Depth == null && hasObjects) {
				try {
					if (walk.ParseAny(objectId).Has(REACHABLE)) {
						// We already have this object. Asking for it is
						// not a very good idea.
						//
						continue;
					}
				}
				catch (System.IO.IOException err) {
					// Its OK, we don't have it, but we want to fix that
					// by fetching the object from the other side.
				}
			}
			StringBuilder line = new StringBuilder(46);
			line.Append(GitProtocolConstants.PacketWant).Append(objectId.Name());
			if (first && TransferConfig.ProtocolVersion.V0.Equals(ProtocolVersion)) {
				line.Append(EnableCapabilities());
			}
			first = false;
			line.Append('\n');
			p.WriteString(line.ToString());
		}
		if (first) {
			return false;
		}
		if (!filterSpec.IsNoOp()) {
			p.WriteString(filterSpec.FilterLine());
		}
		return true;
	}

	private Set<string> GetCapabilitiesV2(Set<string> advertisedCapabilities) {
		Set<string> capabilities = new LinkedHashSet<string>();
		// Protocol V2 is implicitly capable of all these.
		if (noProgress) {
			capabilities.Add(OptionNoProgress);
		}
		if (includeTags) {
			capabilities.Add(OptionIncludeTag);
		}
		if (allowOfsDelta) {
			capabilities.Add(OptionOfsDelta);
		}
		if (thinPack) {
			capabilities.Add(OptionThinPack);
		}
		if (!filterSpec.IsNoOp() && !advertisedCapabilities.Contains(OptionFilter)) {
			throw new PackProtocolException(uri, JGitText.Get().filterRequiresCapability);
		}
		// The FilterSpec will be added later in sendWants().
		return capabilities;
	}

	private string EnableCapabilities() {
		StringBuilder line = new StringBuilder();
		if (noProgress) {
			WantCapability(line, OptionNoProgress);
		}
		if (includeTags) {
			includeTags = WantCapability(line, OptionIncludeTag);
		}
		if (allowOfsDelta) {
			WantCapability(line, OptionOfsDelta);
		}
		if (WantCapability(line, OptionMultiAckDetailed)) {
			multiAck = GitProtocolConstants.MultiAck.Detailed;
			if (statelessRPC) {
				noDone = WantCapability(line, OptionNoDone);
			}
		}
		else if (WantCapability(line, OptionMultiAck)) {
			multiAck = GitProtocolConstants.MultiAck.Continue;
		}
		else {
			multiAck = GitProtocolConstants.MultiAck.Off;
		}
		if (thinPack) {
			thinPack = WantCapability(line, OptionThinPack);
		}
		if (WantCapability(line, OptionSideBand64k)) {
			sideband = true;
		}
		else if (WantCapability(line, OptionSideBand)) {
			sideband = true;
		}
		if (statelessRPC && multiAck != GitProtocolConstants.MultiAck.Detailed) {
			// Our stateless RPC implementation relies upon the detailed
			// ACK status to tell us common objects for reuse in future
			// requests. If its not enabled, we can't talk to the peer.
			//
			throw new PackProtocolException(uri, MessageFormat.Format(JGitText.Get().statelessRPCRequiresOptionToBeEnabled, OptionMultiAckDetailed));
		}
		if (!filterSpec.IsNoOp() && !WantCapability(line, OptionFilter)) {
			throw new PackProtocolException(uri, JGitText.Get().filterRequiresCapability);
		}
		AddUserAgentCapability(line);
		return line.ToString();
	}

	private void Negotiate(IProgressMonitor monitor, bool mayHaveShallow, Set<ObjectId> shallowCommits) {
		MutableObjectId ackId = new MutableObjectId();
		int resultsPending = 0;
		int havesSent = 0;
		int havesSinceLastContinue = 0;
		bool receivedContinue = false;
		bool receivedAck = false;
		bool receivedReady = false;
		if (statelessRPC) {
			state.WriteTo(@out, null);
		}
		NegotiateBegin();
		for (; ; ) {
			RevCommit c = walk.Next();
			if (c == null) {
				goto SEND_HAVES_break;
			}
			ObjectId o = c.Id;
			pckOut.WriteString(GitProtocolConstants.PacketHave + o.Name() + '\n');
			havesSent++;
			havesSinceLastContinue++;
			if ((31 & havesSent) != 0) {
				// We group the have lines into blocks of 32, each marked
				// with a flush (aka end). This one is within a block so
				// continue with another have line.
				//
				continue;
			}
			if (monitor.IsCancelled) {
				throw new BasePackFetchConnection.CancelledException();
			}
			pckOut.End();
			resultsPending++;
			// Each end will cause a result to come back.
			if (havesSent == 32 && !statelessRPC) {
				// On the first block we race ahead and try to send
				// more of the second block while waiting for the
				// remote to respond to our first block request.
				// This keeps us one block ahead of the peer.
				//
				continue;
			}
			for (; ; ) {
				PacketLineIn.AckNackResult anr = pckIn.ReadACK(ackId);
				switch (anr.Ordinal()) {
				case 0 /* NAK */:
					// More have lines are necessary to compute the
					// pack on the remote side. Keep doing that.
					//
					resultsPending--;
					goto READ_RESULT_break;
				case 1 /* ACK */:
					// The remote side is happy and knows exactly what
					// to send us. There is no further negotiation and
					// we can break out immediately.
					//
					multiAck = GitProtocolConstants.MultiAck.Off;
					resultsPending = 0;
					receivedAck = true;
					if (statelessRPC) {
						state.WriteTo(@out, null);
					}
					goto SEND_HAVES_break;
				case 2 /* ACK_CONTINUE */:
				case 3 /* ACK_COMMON */:
				case 4 /* ACK_READY */:
					// The server knows this commit (ackId). We don't
					// need to send any further along its ancestry, but
					// we need to continue to talk about other parts of
					// our local history.
					//
					MarkCommon(walk.ParseAny(ackId), anr, statelessRPC);
					receivedAck = true;
					receivedContinue = true;
					havesSinceLastContinue = 0;
					if (anr == PacketLineIn.AckNackResult.AckReady) {
						receivedReady = true;
					}
					break;
				}
				if (monitor.IsCancelled) {
					throw new BasePackFetchConnection.CancelledException();
				}
			}
			READ_RESULT_break: ;
			if (noDone && receivedReady) {
				goto SEND_HAVES_break;
			}
			if (statelessRPC) {
				state.WriteTo(@out, null);
			}
			if ((receivedContinue && havesSinceLastContinue > MaxHaves) || havesSent >= maxHaves) {
				// Our history must be really different from the remote's.
				// We just sent a whole slew of have lines, and it did not
				// recognize any of them. Avoid sending our entire history
				// to them by giving up early.
				//
				goto SEND_HAVES_break;
			}
		}
		SEND_HAVES_break: ;
		// Tell the remote side we have run out of things to talk about.
		//
		if (monitor.IsCancelled) {
			throw new BasePackFetchConnection.CancelledException();
		}
		if (!receivedReady || !noDone) {
			// When statelessRPC is true we should always leave SEND_HAVES
			// loop above while in the middle of a request. This allows us
			// to just write done immediately.
			//
			pckOut.WriteString(GitProtocolConstants.PacketDone + '\n');
			pckOut.Flush();
		}
		if (!receivedAck) {
			// Apparently if we have never received an ACK earlier
			// there is one more result expected from the done we
			// just sent to the remote.
			//
			multiAck = GitProtocolConstants.MultiAck.Off;
			resultsPending++;
		}
		if (mayHaveShallow) {
			string line = HandleShallowUnshallow(shallowCommits, pckIn);
			if (!PacketLineIn.IsEnd(line)) {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().expectedGot, GitProtocolConstants.PacketEnd, line));
			}
		}
		while (resultsPending > 0 || multiAck != GitProtocolConstants.MultiAck.Off) {
			PacketLineIn.AckNackResult anr = pckIn.ReadACK(ackId);
			resultsPending--;
			switch (anr.Ordinal()) {
			case 0 /* NAK */:
				// A NAK is a response to an end we queued earlier
				// we eat it and look for another ACK/NAK message.
				//
				break;
			case 1 /* ACK */:
				// A solitary ACK at this point means the remote won't
				// speak anymore, but is going to send us a pack now.
				//
				goto READ_RESULT_1_break;
			case 2 /* ACK_CONTINUE */:
			case 3 /* ACK_COMMON */:
			case 4 /* ACK_READY */:
				// We will expect a normal ACK to break out of the loop.
				//
				multiAck = GitProtocolConstants.MultiAck.Continue;
				break;
			}
			if (monitor.IsCancelled) {
				throw new BasePackFetchConnection.CancelledException();
			}
		}
		READ_RESULT_1_break: ;
	}

	internal sealed class RevFilter_1 : RevFilter {
		internal RevFilter_1(BasePackFetchConnection outer_) {
			this.outer_ = outer_;
		}

		public override RevFilter Clone() {
			return this;
		}

		public override bool Include(RevWalk walker, RevCommit c) {
			bool remoteKnowsIsCommon = c.Has(outer_.COMMON);
			if (c.Has(outer_.ADVERTISED)) {
				// Remote advertised this, and we have it, hence common.
				// Whether or not the remote knows that fact is tested
				// before we added the flag. If the remote doesn't know
				// we have to still send them this object.
				//
				c.Add(outer_.COMMON);
			}
			return !remoteKnowsIsCommon;
		}

		public override bool RequiresCommitBody() {
			return false;
		}

		internal readonly BasePackFetchConnection outer_;
	}

	private void NegotiateBegin() {
		walk.ResetRetain(REACHABLE, ADVERTISED);
		walk.MarkStart(reachableCommits);
		walk.Sort(RevSort.CommitTimeDesc);
		walk.RevFilter = new RevFilter_1(this);
	}

	private void MarkRefsAdvertised() {
		foreach (IRef r in Refs) {
			MarkAdvertised(r.ObjectId);
			if (r.PeeledObjectId != null) {
				MarkAdvertised(r.PeeledObjectId);
			}
		}
	}

	private void MarkAdvertised(AnyObjectId id) {
		try {
			walk.ParseAny(id).Add(ADVERTISED);
		}
		catch (System.IO.IOException readError) {
			// We probably just do not have this object locally.
		}
	}

	private void MarkCommon(RevObject obj, PacketLineIn.AckNackResult anr, bool useState) {
		if (useState && anr == PacketLineIn.AckNackResult.AckCommon && !obj.Has(STATE)) {
			pckState.WriteString(GitProtocolConstants.PacketHave + obj.Name() + '\n');
			obj.Add(STATE);
		}
		obj.Add(COMMON);
		if (obj is RevCommit) {
			((RevCommit)obj).Carry(COMMON);
		}
	}

	private void ReceivePack(IProgressMonitor monitor, OutputStream outputStream) {
		OnReceivePack();
		InputStream input = @in;
		SideBandInputStream sidebandIn = null;
		if (sideband) {
			sidebandIn = new SideBandInputStream(input, monitor, MessageWriter, outputStream);
			input = sidebandIn;
		}
		try {
			using (ObjectInserter ins = local.NewObjectInserter())
			{
				PackParser parser = ins.NewPackParser(input);
				parser.AllowThin = thinPack;
				parser.SetObjectChecker(transport.ObjectChecker);
				parser.LockMessage = lockMessage;
				packLock = parser.Parse(monitor);
				ins.Flush();
			}
		}
		finally {
			if (sidebandIn != null) {
				sidebandIn.DrainMessages();
			}
		}
	}

	private void SendShallow(Set<ObjectId> shallowCommits, PacketLineOut output) {
		foreach (ObjectId shallowCommit in shallowCommits) {
			output.WriteString(GitProtocolConstants.PacketShallow + shallowCommit.Name());
		}
		if (depth != null) {
			output.WriteString(GitProtocolConstants.PacketDeepen + Strings.Of(depth));
		}
		if (deepenSince != null) {
			output.WriteString(GitProtocolConstants.PacketDeepenSince + deepenSince.GetEpochSecond());
		}
		if (deepenNots != null) {
			foreach (string deepenNotRef in deepenNots) {
				output.WriteString(GitProtocolConstants.PacketDeepenNot + deepenNotRef);
			}
		}
	}

	private string HandleShallowUnshallow(Set<ObjectId> advertisedShallowCommits, PacketLineIn input) {
		string line = input.ReadString();
		ObjectDatabase objectDatabase = local.ObjectDatabase;
		HashSet<ObjectId> newShallowCommits = new HashSet<ObjectId>(advertisedShallowCommits);
		while (!PacketLineIn.IsDelimiter(line) && !PacketLineIn.IsEnd(line)) {
			if (line.StartsWithOrdinal(GitProtocolConstants.PacketShallow)) {
				newShallowCommits.Add(ObjectId.FromString(line.Substring(GitProtocolConstants.PacketShallow.Length)));
			}
			else if (line.StartsWithOrdinal(GitProtocolConstants.PacketUnshallow)) {
				ObjectId unshallow = ObjectId.FromString(line.Substring(GitProtocolConstants.PacketUnshallow.Length));
				if (!advertisedShallowCommits.Contains(unshallow)) {
					throw new PackProtocolException(MessageFormat.Format(JGitText.Get().notShallowedUnshallow, unshallow.Name()));
				}
				newShallowCommits.Remove(unshallow);
			}
			line = input.ReadString();
		}
		objectDatabase.ShallowCommits = newShallowCommits;
		return line;
	}

	/// <summary>
	/// Notification event delivered just before the pack is received from the
	/// network. This event can be used by RPC such as <see cref="TransportHttp"/> to
	/// disable its request magic and ensure the pack stream is read correctly.
	/// </summary>
	protected internal virtual void OnReceivePack() {
		// By default do nothing for TCP based protocols.
	}

	internal class CancelledException : System.Exception {
	}

	internal class FetchStateV2 {
		internal long havesToSend = 32;

		internal long havesTotal;

		// Set to true if we got at least one ACK in protocol V2.
		internal bool hadAcks;

		// Counts haves without ACK. Use as cutoff for negotiation only once
		// hadAcks == true.
		internal long havesWithoutAck;

		internal virtual void IncHavesToSend(bool statelessRPC) {
			if (statelessRPC) {
				// Increase this quicker since connection setup costs accumulate
				if (havesToSend < 16384) {
					havesToSend *= 2;
				}
				else {
					havesToSend = havesToSend * 11 / 10;
				}
			}
			else {
				havesToSend += 32;
			}
		}
	}
}
