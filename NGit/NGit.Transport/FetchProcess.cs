/*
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
using BatchRefUpdate = NGit.BatchRefUpdate;
using BatchingProgressMonitor = NGit.BatchingProgressMonitor;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using LockFile = NGit.Internal.Storage.File.LockFile;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NotSupportedException = NGit.Errors.NotSupportedException;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using ObjectWalk = NGit.Revwalk.ObjectWalk;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using RefDatabase = NGit.RefDatabase;
using Repository = NGit.Repository;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;
using StringUtils = NGit.Util.StringUtils;
using TransportException = NGit.Errors.TransportException;

internal class FetchProcess {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(FetchProcess));

	/* Transport we will fetch over. */
	private readonly Transport transport;

	/* List of things we want to fetch from the remote repository. */
	private readonly Collection<RefSpec> toFetch;

	/*
	 * List of things we don't want to fetch from the remote repository or to
	 * the local repository.
	 */
	private readonly Collection<RefSpec> negativeRefSpecs;

	/* Set of refs we will actually wind up asking to obtain. */
	private readonly HashMap<ObjectId, Ref> askFor = new HashMap<ObjectId, Ref>();

	/* Objects we know we have locally. */
	private readonly HashSet<ObjectId> have = new HashSet<ObjectId>();

	/* Updates to local tracking branches (if any). */
	private readonly ArrayList<TrackingRefUpdate> localUpdates = new ArrayList<TrackingRefUpdate>();

	/* Records to be recorded into FETCH_HEAD. */
	private readonly ArrayList<FetchHeadRecord> fetchHeadUpdates = new ArrayList<FetchHeadRecord>();

	private readonly ArrayList<PackLock> packLocks = new ArrayList<PackLock>();

	private FetchConnection conn;

	private Map<string, Ref> localRefs;

	internal FetchProcess(Transport t, Collection<RefSpec> refSpecs) {
		transport = t;
		toFetch = refSpecs.Stream().Filter(new PredicateLambda<RefSpec>((refSpec) => !refSpec.IsNegative())).Collect<List<RefSpec>, object>(Collectors.ToList<RefSpec>());
		negativeRefSpecs = refSpecs.Stream().Filter(new PredicateLambda<RefSpec>((a0_) => a0_.IsNegative())).Collect<List<RefSpec>, object>(Collectors.ToList<RefSpec>());
	}

	internal virtual void Execute(ProgressMonitor monitor, FetchResult result, string initialBranch) {
		askFor.Clear();
		localUpdates.Clear();
		fetchHeadUpdates.Clear();
		packLocks.Clear();
		localRefs = null;
		System.Exception e1 = null;
		try {
			ExecuteImp(monitor, result, initialBranch);
		}
		catch (NotSupportedException err) {
			e1 = err;
			throw err;
		}
		catch (TransportException err) {
			e1 = err;
			throw err;
		}
		finally {
			try {
				foreach (PackLock @lock in packLocks) {
					@lock.Unlock();
				}
			}
			catch (System.Exception e) {
				if (e1 != null) {
					e.AddSuppressed(e1);
				}
				throw new TransportException(e.Message, e);
			}
		}
	}

	private bool IsInitialBranchMissing(Map<string, Ref> refsMap, string initialBranch) {
		if (StringUtils.IsEmptyOrNull(initialBranch) || refsMap.IsEmpty()) {
			return false;
		}
		if (refsMap.ContainsKey(initialBranch) || refsMap.ContainsKey(Constants.R_HEADS + initialBranch) || refsMap.ContainsKey(Constants.R_TAGS + initialBranch)) {
			return false;
		}
		return true;
	}

	private void ExecuteImp(ProgressMonitor monitor, FetchResult result, string initialBranch) {
		TagOpt tagopt = transport.GetTagOpt();
		string getTags = (tagopt == TagOpt.NO_TAGS) ? null : Constants.R_TAGS;
		string getHead = null;
		// Snapshot local refs before opening the fetch connection when the
		// fetch has positive refspecs or may run AUTO_FOLLOW. Those are the
		// paths that can later create TrackingRefUpdates from this fetch and
		// need a stable expected-old-id baseline to turn concurrent local ref
		// changes into LOCK_FAILURE.
		//
		// Skip the snapshot for the remaining cases to avoid an unnecessary
		// local ref scan when this fetch cannot reach those update paths.
		if (!toFetch.IsEmpty() || tagopt == TagOpt.AUTO_FOLLOW) {
			LocalRefs();
		}
		try {
			// If we don't have a HEAD yet, we're cloning and need to get the
			// upstream HEAD, too.
			Ref head = transport.local.ExactRef(Constants.HEAD);
			ObjectId id = head != null ? head.GetObjectId() : null;
			if (id == null || id.Equals(ObjectId.ZeroId())) {
				getHead = Constants.HEAD;
			}
		}
		catch (System.IO.IOException e) {
			// Ignore
		}
		conn = transport.OpenFetch(toFetch, getTags, getHead);
		try {
			Map<string, Ref> refsMap = conn.GetRefsMap();
			if (IsInitialBranchMissing(refsMap, initialBranch)) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().remoteBranchNotFound, initialBranch));
			}
			result.SetAdvertisedRefs(transport.GetURI(), refsMap);
			result.peerUserAgent = conn.GetPeerUserAgent();
			Set<Ref> matched = new HashSet<Ref>();
			foreach (RefSpec spec in toFetch) {
				if (spec.GetSource() == null) {
					throw new TransportException(MessageFormat.Format(JGitText.Get().sourceRefNotSpecifiedForRefspec, spec));
				}
				if (spec.IsWildcard()) {
					ExpandWildcard(spec, matched);
				}
				else {
					ExpandSingle(spec, matched);
				}
			}
			Collection<Ref> additionalTags = Collections.EmptyList<Ref>();
			if (tagopt == TagOpt.AUTO_FOLLOW) {
				additionalTags = ExpandAutoFollowTags();
			}
			else if (tagopt == TagOpt.FETCH_TAGS) {
				ExpandFetchTags();
			}
			bool includedTags;
			if (!askFor.IsEmpty() && !AskForIsComplete()) {
				FetchObjects(monitor);
				includedTags = conn.DidFetchIncludeTags();
				// Connection was used for object transfer. If we
				// do another fetch we must open a new connection.
				//
				CloseConnection(result);
			}
			else {
				includedTags = false;
			}
			if (tagopt == TagOpt.AUTO_FOLLOW && !additionalTags.IsEmpty()) {
				// There are more tags that we want to follow, but
				// not all were asked for on the initial request.
				//
				have.AddAll(askFor.KeySet());
				askFor.Clear();
				foreach (Ref r in additionalTags) {
					ObjectId id = r.GetPeeledObjectId();
					if (id == null) {
						id = r.GetObjectId();
					}
					if (LocalHasObject(id)) {
						WantTag(r);
					}
				}
				if (!askFor.IsEmpty() && (!includedTags || !AskForIsComplete())) {
					ReopenConnection();
					if (!askFor.IsEmpty()) {
						FetchObjects(monitor);
					}
				}
			}
		}
		finally {
			CloseConnection(result);
		}
		BatchRefUpdate batch = transport.local.GetRefDatabase().NewBatchUpdate().SetAllowNonFastForwards(true);
		// Generate reflog only when fetching updates and not at the first clone
		if (initialBranch == null) {
			batch.SetRefLogMessage("fetch", true);
			//$NON-NLS-1$
		}
		try {
			using (RevWalk walk = new RevWalk(transport.local))
			{
				walk.SetRetainBody(false);
				if (monitor is BatchingProgressMonitor) {
					((BatchingProgressMonitor)monitor).SetDelayStart(250, TimeUnit.MILLISECONDS);
				}
				if (transport.IsRemoveDeletedRefs()) {
					DeleteStaleTrackingRefs(result, batch);
				}
				AddUpdateBatchCommands(result, batch);
				foreach (ReceiveCommand cmd in batch.GetCommands()) {
					cmd.UpdateType(walk);
					if (!(cmd is TrackingRefUpdate.Command) || ((TrackingRefUpdate.Command)cmd).CanForceUpdate()) {
						continue;
					}
					ObjectId currentId = CurrentObjectId(cmd.GetRefName());
					// The initial type check used the ref value snapshotted when
					// the fetch started. If the local ref moved since then,
					// re-check the non-fast-forward against the current ref before
					// executing the batch so non-forced rejects remain REJECTED
					// instead of surfacing as LOCK_FAILURE.
					ReceiveCommand refreshedCmd = new ReceiveCommand(currentId, cmd.GetNewId(), cmd.GetRefName());
					refreshedCmd.UpdateType(walk);
					if (refreshedCmd.GetType() == ReceiveCommand.Type.UPDATE_NONFASTFORWARD) {
						cmd.SetResult(ReceiveCommand.Result.REJECTED_NONFASTFORWARD);
					}
				}
				if (transport.IsDryRun()) {
					foreach (ReceiveCommand cmd in batch.GetCommands()) {
						if (cmd.GetResult() == ReceiveCommand.Result.NOT_ATTEMPTED) {
							cmd.SetResult(ReceiveCommand.Result.OK);
						}
					}
				}
				else {
					batch.Execute(walk, monitor);
				}
			}
		}
		catch (TransportException e) {
			throw e;
		}
		catch (System.IO.IOException err) {
			throw new TransportException(MessageFormat.Format(JGitText.Get().failureUpdatingTrackingRef, GetFirstFailedRefName(batch), err.Message), err);
		}
		if (!fetchHeadUpdates.IsEmpty()) {
			try {
				UpdateFETCH_HEAD(result);
			}
			catch (System.IO.IOException err) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().failureUpdatingFETCH_HEAD, err.Message), err);
			}
		}
	}

	private void AddUpdateBatchCommands(FetchResult result, BatchRefUpdate batch) {
		Map<string, ObjectId> refs = new HashMap<string, ObjectId>();
		foreach (TrackingRefUpdate u in localUpdates) {
			// Try to skip duplicates if they'd update to the same object ID
			ObjectId existing = refs.Get(u.GetLocalName());
			if (existing == null) {
				refs.Put(u.GetLocalName(), u.GetNewObjectId());
				result.Add(u);
				batch.AddCommand(u.AsReceiveCommand());
			}
			else if (!existing.Equals(u.GetNewObjectId())) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().duplicateRef, u.GetLocalName()));
			}
		}
	}

	private void FetchObjects(ProgressMonitor monitor) {
		try {
			conn.SetPackLockMessage("jgit fetch " + transport.uri);
			//$NON-NLS-1$
			conn.Fetch(monitor, askFor.Values(), have);
		}
		finally {
			packLocks.AddAll(conn.GetPackLocks());
		}
		if (transport.IsCheckFetchedObjects() && !conn.DidFetchTestConnectivity() && !AskForIsComplete()) {
			throw new TransportException(transport.GetURI(), JGitText.Get().peerDidNotSupplyACompleteObjectGraph);
		}
	}

	private void CloseConnection(FetchResult result) {
		if (conn != null) {
			conn.Close();
			result.AddMessages(conn.GetMessages());
			conn = null;
		}
	}

	private void ReopenConnection() {
		if (conn != null) {
			return;
		}
		// Build prefixes
		Set<string> prefixes = new HashSet<string>();
		foreach (Ref toGet in askFor.Values()) {
			string src = toGet.GetName();
			prefixes.Add(src);
			prefixes.Add(Constants.R_REFS + src);
			prefixes.Add(Constants.R_HEADS + src);
			prefixes.Add(Constants.R_TAGS + src);
		}
		conn = transport.OpenFetch(Collections.EmptyList<RefSpec>(), prefixes.ToArray<string>(new string[0]));
		// Since we opened a new connection we cannot be certain
		// that the system we connected to has the same exact set
		// of objects available (think round-robin DNS and mirrors
		// that aren't updated at the same time).
		//
		// We rebuild our askFor list using only the refs that the
		// new connection has offered to us.
		//
		HashMap<ObjectId, Ref> avail = new HashMap<ObjectId, Ref>();
		foreach (Ref r in conn.GetRefs()) {
			avail.Put(r.GetObjectId(), r);
		}
		Collection<Ref> wants = new ArrayList<Ref>(askFor.Values());
		askFor.Clear();
		foreach (Ref want in wants) {
			Ref newRef = avail.Get(want.GetObjectId());
			if (newRef != null) {
				askFor.Put(newRef.GetObjectId(), newRef);
			}
			else {
				RemoveFetchHeadRecord(want.GetObjectId());
				RemoveTrackingRefUpdate(want.GetObjectId());
			}
		}
	}

	private void RemoveTrackingRefUpdate(ObjectId want) {
		Iterator<TrackingRefUpdate> i = localUpdates.Iterator();
		while (i.HasNext()) {
			TrackingRefUpdate u = i.Next();
			if (u.GetNewObjectId().Equals(want)) {
				i.Remove();
			}
		}
	}

	private void RemoveFetchHeadRecord(ObjectId want) {
		Iterator<FetchHeadRecord> i = fetchHeadUpdates.Iterator();
		while (i.HasNext()) {
			FetchHeadRecord fh = i.Next();
			if (fh.newValue.Equals(want)) {
				i.Remove();
			}
		}
	}

	private void UpdateFETCH_HEAD(FetchResult result) {
		File meta = transport.local.GetDirectory();
		if (meta == null) {
			return;
		}
		LockFile @lock = new LockFile(new File(meta, "FETCH_HEAD"));
		//$NON-NLS-1$
		try {
			if (@lock.Lock()) {
				using (Writer w = new OutputStreamWriter(@lock.GetOutputStream(), StandardCharsets.UTF_8))
				{
					foreach (FetchHeadRecord h in fetchHeadUpdates) {
						if (h.Write(w)) {
							result.Add(h);
						}
						else {
							// Warn like native git's "Ignoring funny ref",
							// with control chars escaped so the name cannot
							// forge a log line.
							LOG.Warn(MessageFormat.Format(JGitText.Get().ignoringFunnyRefLocally, EscapeControlChars(h.sourceName)));
						}
					}
				}
				@lock.Commit();
			}
		}
		finally {
			@lock.Unlock();
		}
	}

	private static string EscapeControlChars(string name) {
		StringBuilder b = new StringBuilder(name.Length);
		for (int i = 0; i < name.Length; i++) {
			char c = name[i];
			if (c < ' ' || c == 0x7f) {
				b.Append(Strings.Format("\\x%02x", (int)c));
				//$NON-NLS-1$
			}
			else {
				b.Append(c);
			}
		}
		return b.ToString();
	}

	private bool AskForIsComplete() {
		try {
			using (ObjectWalk ow = new ObjectWalk(transport.local))
			{
				bool hasCommitObject = false;
				foreach (ObjectId want in askFor.KeySet()) {
					RevObject obj = ow.ParseAny(want);
					ow.MarkStart(obj);
					hasCommitObject |= obj.GetType() == Constants.OBJ_COMMIT;
				}
				// Checking connectivity makes sense on commits only
				if (hasCommitObject) {
					foreach (Ref @ref in LocalRefs().Values()) {
						ow.MarkUninteresting(ow.ParseAny(@ref.GetObjectId()));
					}
					ow.CheckConnectivity();
				}
			}
			return transport.GetDepth() == null;
			// if depth is set we need to request objects that are already available
		}
		catch (MissingObjectException e) {
			return false;
		}
		catch (System.IO.IOException e) {
			throw new TransportException(JGitText.Get().unableToCheckConnectivity, e);
		}
	}

	private void ExpandWildcard(RefSpec spec, Set<Ref> matched) {
		foreach (Ref src in conn.GetRefs()) {
			if (spec.MatchSource(src)) {
				RefSpec expandedRefSpec = spec.ExpandFromSource(src);
				string dst = expandedRefSpec.GetDestination();
				if (dst != null && !IsValidFetchDestination(dst)) {
					// A wildcard copies part of the remote-advertised name
					// into the destination. Drop an invalid one and warn,
					// like native git's "Ignoring funny ref".
					LOG.Warn(MessageFormat.Format(JGitText.Get().ignoringFunnyRefLocally, dst));
					continue;
				}
				if (!MatchNegativeRefSpec(expandedRefSpec) && matched.Add(src)) {
					Want(src, expandedRefSpec);
				}
			}
		}
	}

	private void ExpandSingle(RefSpec spec, Set<Ref> matched) {
		string want = spec.GetSource();
		if (ObjectId.IsId(want)) {
			Want(ObjectId.FromString(want));
			return;
		}
		Ref src = conn.GetRef(want);
		if (src == null) {
			throw new TransportException(MessageFormat.Format(JGitText.Get().remoteDoesNotHaveSpec, want));
		}
		if (!MatchNegativeRefSpec(spec) && matched.Add(src)) {
			Want(src, spec);
		}
	}

	private bool MatchNegativeRefSpec(RefSpec spec) {
		foreach (RefSpec negativeRefSpec in negativeRefSpecs) {
			if (negativeRefSpec.GetSource() != null && spec.GetSource() != null && negativeRefSpec.MatchSource(spec.GetSource())) {
				return true;
			}
			if (negativeRefSpec.GetDestination() != null && spec.GetDestination() != null && negativeRefSpec.MatchDestination(spec.GetDestination())) {
				return true;
			}
		}
		return false;
	}

	private bool LocalHasObject(ObjectId id) {
		try {
			return transport.local.GetObjectDatabase().Has(id);
		}
		catch (System.IO.IOException err) {
			throw new TransportException(MessageFormat.Format(JGitText.Get().readingObjectsFromLocalRepositoryFailed, err.Message), err);
		}
	}

	private Collection<Ref> ExpandAutoFollowTags() {
		Collection<Ref> additionalTags = new ArrayList<Ref>();
		Map<string, Ref> haveRefs = LocalRefs();
		foreach (Ref r in conn.GetRefs()) {
			if (!IsTag(r)) {
				continue;
			}
			Ref local = haveRefs.Get(r.GetName());
			if (local != null) {
				continue;
			}
			ObjectId obj = r.GetPeeledObjectId();
			if (obj == null) {
				obj = r.GetObjectId();
			}
			if (askFor.ContainsKey(obj) || LocalHasObject(obj)) {
				WantTag(r);
			}
			else {
				additionalTags.Add(r);
			}
		}
		return additionalTags;
	}

	private void ExpandFetchTags() {
		Map<string, Ref> haveRefs = LocalRefs();
		foreach (Ref r in conn.GetRefs()) {
			if (!IsTag(r)) {
				continue;
			}
			ObjectId id = r.GetObjectId();
			if (id == null) {
				continue;
			}
			Ref local = haveRefs.Get(r.GetName());
			if (local == null || !id.Equals(local.GetObjectId())) {
				WantTag(r);
			}
		}
	}

	private void WantTag(Ref r) {
		string name = r.GetName();
		if (!IsValidFetchDestination(name)) {
			// A --tags or auto-followed destination is the advertised tag
			// name used verbatim. Drop a funny/traversal one and warn, like
			// native git's "Ignoring funny ref".
			LOG.Warn(MessageFormat.Format(JGitText.Get().ignoringFunnyRefLocally, name));
			return;
		}
		Want(r, (new RefSpec()).SetSource(name).SetDestination(name).SetForceUpdate(true));
	}

	private void Want(Ref src, RefSpec spec) {
		ObjectId newId = src.GetObjectId();
		if (newId == null) {
			throw new System.NullReferenceException(MessageFormat.Format(JGitText.Get().transportProvidedRefWithNoObjectId, src.GetName()));
		}
		if (spec.GetDestination() != null) {
			TrackingRefUpdate tru = CreateUpdate(spec, newId);
			// if depth is set we need to update the ref
			if (newId.Equals(tru.GetOldObjectId()) && transport.GetDepth() == null) {
				return;
			}
			localUpdates.Add(tru);
		}
		askFor.Put(newId, src);
		FetchHeadRecord fhr = new FetchHeadRecord();
		fhr.newValue = newId;
		fhr.notForMerge = spec.GetDestination() != null;
		fhr.sourceName = src.GetName();
		fhr.sourceURI = transport.GetURI();
		fetchHeadUpdates.Add(fhr);
	}

	private void Want(ObjectId id) {
		askFor.Put(id, new ObjectIdRef.Unpeeled(Ref.Storage.NETWORK, id.Name(), id));
	}

	/*
	 * Whether a remote-derived fetch destination is safe to store: under
	 * {@code refs/} and a valid ref name, matching native git's
	 * {@code get_fetch_map()} funny-ref check. Applied to wildcard and tag
	 * destinations, not to explicit caller-chosen ones like
	 * {@code refs/pull/1/head:FETCH_HEAD}.
	 *
	 * @param name
	 *            remote-derived local destination from a fetch refspec or tag.
	 * @return {@code true} if it is safe to turn into a local ref update.
	 */
	private static bool IsValidFetchDestination(string name) {
		return name.StartsWithOrdinal(Constants.R_REFS) && Repository.IsValidRefName(name);
	}

	private TrackingRefUpdate CreateUpdate(RefSpec spec, ObjectId newId) {
		Ref @ref = LocalRefs().Get(spec.GetDestination());
		ObjectId oldId = @ref != null && @ref.GetObjectId() != null ? @ref.GetObjectId() : ObjectId.ZeroId();
		return new TrackingRefUpdate(spec.IsForceUpdate(), spec.GetSource(), spec.GetDestination(), oldId, newId);
	}

	private Map<string, Ref> LocalRefs() {
		if (localRefs == null) {
			try {
				localRefs = transport.local.GetRefDatabase().GetRefs(RefDatabase.ALL);
			}
			catch (System.IO.IOException err) {
				throw new TransportException(JGitText.Get().cannotListRefs, err);
			}
		}
		return localRefs;
	}

	private ObjectId CurrentObjectId(string refName) {
		Ref current = transport.local.ExactRef(refName);
		if (current == null) {
			return ObjectId.ZeroId();
		}
		return current.GetObjectId();
	}

	private void DeleteStaleTrackingRefs(FetchResult result, BatchRefUpdate batch) {
		Set<Ref> processed = new HashSet<Ref>();
		foreach (Ref @ref in LocalRefs().Values()) {
			if (@ref.IsSymbolic()) {
				continue;
			}
			string refname = @ref.GetName();
			foreach (RefSpec spec in toFetch) {
				if (spec.MatchDestination(refname)) {
					RefSpec s = spec.ExpandFromDestination(refname);
					if (result.GetAdvertisedRef(s.GetSource()) == null && processed.Add(@ref)) {
						DeleteTrackingRef(result, batch, s, @ref);
					}
				}
			}
		}
	}

	private void DeleteTrackingRef(FetchResult result, BatchRefUpdate batch, RefSpec spec, Ref localRef) {
		if (localRef.GetObjectId() == null) {
			return;
		}
		TrackingRefUpdate update = new TrackingRefUpdate(true, spec.GetSource(), localRef.GetName(), localRef.GetObjectId(), ObjectId.ZeroId());
		result.Add(update);
		batch.AddCommand(update.AsReceiveCommand());
	}

	private static bool IsTag(Ref r) {
		return IsTag(r.GetName());
	}

	private static bool IsTag(string name) {
		return name.StartsWithOrdinal(Constants.R_TAGS);
	}

	private static string GetFirstFailedRefName(BatchRefUpdate batch) {
		foreach (ReceiveCommand cmd in batch.GetCommands()) {
			if (cmd.GetResult() != ReceiveCommand.Result.OK) {
				return cmd.GetRefName();
			}
		}
		return "";
		//$NON-NLS-1$
	}
}
