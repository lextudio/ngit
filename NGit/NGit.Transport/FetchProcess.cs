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
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;
using LockFile = NGit.Internal.Storage.File.LockFile;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NotSupportedException = NGit.Errors.NotSupportedException;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using ObjectWalk = NGit.Revwalk.ObjectWalk;
using RefDatabase = NGit.RefDatabase;
using Repository = NGit.Repository;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;
using StringUtils = NGit.Util.StringUtils;
using TransportException = NGit.Errors.TransportException;

internal class FetchProcess {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(FetchProcess));

	/// <summary>Transport we will fetch over.</summary>
	private readonly Transport transport;

	/// <summary>List of things we want to fetch from the remote repository.</summary>
	private readonly Collection<RefSpec> toFetch;

	/// <summary>
	/// List of things we don't want to fetch from the remote repository or to
	/// the local repository.
	/// </summary>
	private readonly Collection<RefSpec> negativeRefSpecs;

	/// <summary>Set of refs we will actually wind up asking to obtain.</summary>
	private readonly HashMap<ObjectId, IRef> askFor = new HashMap<ObjectId, IRef>();

	/// <summary>Objects we know we have locally.</summary>
	private readonly HashSet<ObjectId> have = new HashSet<ObjectId>();

	/// <summary>Updates to local tracking branches (if any).</summary>
	private readonly ArrayList<TrackingRefUpdate> localUpdates = new ArrayList<TrackingRefUpdate>();

	/// <summary>Records to be recorded into FETCH_HEAD.</summary>
	private readonly ArrayList<FetchHeadRecord> fetchHeadUpdates = new ArrayList<FetchHeadRecord>();

	private readonly ArrayList<IPackLock> packLocks = new ArrayList<IPackLock>();

	private IFetchConnection conn;

	private Map<string, IRef> localRefs;

	internal FetchProcess(Transport t, Collection<RefSpec> refSpecs) {
		transport = t;
		toFetch = refSpecs.Stream().Filter(new PredicateLambda<RefSpec>((refSpec) => !refSpec.IsNegative)).Collect<List<RefSpec>, object>(Collectors.ToList<RefSpec>());
		negativeRefSpecs = refSpecs.Stream().Filter(new PredicateLambda<RefSpec>((a0_) => a0_.IsNegative)).Collect<List<RefSpec>, object>(Collectors.ToList<RefSpec>());
	}

	internal virtual void Execute(IProgressMonitor monitor, FetchResult result, string initialBranch) {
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
				foreach (IPackLock @lock in packLocks) {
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

	private bool IsInitialBranchMissing(Map<string, IRef> refsMap, string initialBranch) {
		if (StringUtils.IsEmptyOrNull(initialBranch) || refsMap.IsEmpty()) {
			return false;
		}
		if (refsMap.ContainsKey(initialBranch) || refsMap.ContainsKey(Constants.RHeads + initialBranch) || refsMap.ContainsKey(Constants.RTags + initialBranch)) {
			return false;
		}
		return true;
	}

	private void ExecuteImp(IProgressMonitor monitor, FetchResult result, string initialBranch) {
		TagOpt tagopt = transport.TagOpt;
		string getTags = (tagopt == TagOpt.NoTags) ? null : Constants.RTags;
		string getHead = null;
		// Snapshot local refs before opening the fetch connection when the
		// fetch has positive refspecs or may run AUTO_FOLLOW. Those are the
		// paths that can later create TrackingRefUpdates from this fetch and
		// need a stable expected-old-id baseline to turn concurrent local ref
		// changes into LOCK_FAILURE.
		//
		// Skip the snapshot for the remaining cases to avoid an unnecessary
		// local ref scan when this fetch cannot reach those update paths.
		if (!toFetch.IsEmpty() || tagopt == TagOpt.AutoFollow) {
			LocalRefs();
		}
		try {
			// If we don't have a HEAD yet, we're cloning and need to get the
			// upstream HEAD, too.
			IRef head = transport.local.ExactRef(Constants.Head);
			ObjectId id = head != null ? head.ObjectId : null;
			if (id == null || id.Equals(ObjectId.ZeroId())) {
				getHead = Constants.Head;
			}
		}
		catch (System.IO.IOException e) {
			// Ignore
		}
		conn = transport.OpenFetch(toFetch, getTags, getHead);
		try {
			Map<string, IRef> refsMap = conn.RefsMap;
			if (IsInitialBranchMissing(refsMap, initialBranch)) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().remoteBranchNotFound, initialBranch));
			}
			result.SetAdvertisedRefs(transport.URI, refsMap);
			result.peerUserAgent = conn.PeerUserAgent;
			Set<IRef> matched = new HashSet<IRef>();
			foreach (RefSpec spec in toFetch) {
				if (spec.Source == null) {
					throw new TransportException(MessageFormat.Format(JGitText.Get().sourceRefNotSpecifiedForRefspec, spec));
				}
				if (spec.IsWildcard()) {
					ExpandWildcard(spec, matched);
				}
				else {
					ExpandSingle(spec, matched);
				}
			}
			Collection<IRef> additionalTags = Collections.EmptyList<IRef>();
			if (tagopt == TagOpt.AutoFollow) {
				additionalTags = ExpandAutoFollowTags();
			}
			else if (tagopt == TagOpt.FetchTags) {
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
			if (tagopt == TagOpt.AutoFollow && !additionalTags.IsEmpty()) {
				// There are more tags that we want to follow, but
				// not all were asked for on the initial request.
				//
				have.AddAll(askFor.KeySet());
				askFor.Clear();
				foreach (IRef r in additionalTags) {
					ObjectId id = r.PeeledObjectId;
					if (id == null) {
						id = r.ObjectId;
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
		BatchRefUpdate batch = transport.local.RefDatabase.NewBatchUpdate().SetAllowNonFastForwards(true);
		// Generate reflog only when fetching updates and not at the first clone
		if (initialBranch == null) {
			batch.SetRefLogMessage("fetch", true);
			//$NON-NLS-1$
		}
		try {
			using (RevWalk walk = new RevWalk(transport.local))
			{
				walk.RetainBody = false;
				if (monitor is BatchingProgressMonitor) {
					((BatchingProgressMonitor)monitor).SetDelayStart(250, TimeUnit.MILLISECONDS);
				}
				if (transport.RemoveDeletedRefs) {
					DeleteStaleTrackingRefs(result, batch);
				}
				AddUpdateBatchCommands(result, batch);
				foreach (ReceiveCommand cmd in batch.Commands) {
					cmd.UpdateType(walk);
					if (!(cmd is TrackingRefUpdate.Command) || ((TrackingRefUpdate.Command)cmd).CanForceUpdate()) {
						continue;
					}
					ObjectId currentId = CurrentObjectId(cmd.RefName);
					// The initial type check used the ref value snapshotted when
					// the fetch started. If the local ref moved since then,
					// re-check the non-fast-forward against the current ref before
					// executing the batch so non-forced rejects remain REJECTED
					// instead of surfacing as LOCK_FAILURE.
					ReceiveCommand refreshedCmd = new ReceiveCommand(currentId, cmd.NewId, cmd.RefName);
					refreshedCmd.UpdateType(walk);
					if (refreshedCmd.GetType() == ReceiveCommand.Type.UpdateNonfastforward) {
						cmd.SetResult(ReceiveCommand.Result.RejectedNonfastforward);
					}
				}
				if (transport.IsDryRun) {
					foreach (ReceiveCommand cmd in batch.Commands) {
						if (cmd.GetResult() == ReceiveCommand.Result.NotAttempted) {
							cmd.SetResult(ReceiveCommand.Result.Ok);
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
			ObjectId existing = refs.Get(u.LocalName);
			if (existing == null) {
				refs.Put(u.LocalName, u.NewObjectId);
				result.Add(u);
				batch.AddCommand(u.AsReceiveCommand());
			}
			else if (!existing.Equals(u.NewObjectId)) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().duplicateRef, u.LocalName));
			}
		}
	}

	private void FetchObjects(IProgressMonitor monitor) {
		try {
			conn.SetPackLockMessage("jgit fetch " + transport.uri);
			//$NON-NLS-1$
			conn.Fetch(monitor, askFor.Values(), have);
		}
		finally {
			packLocks.AddAll(conn.PackLocks);
		}
		if (transport.CheckFetchedObjects && !conn.DidFetchTestConnectivity() && !AskForIsComplete()) {
			throw new TransportException(transport.URI, JGitText.Get().peerDidNotSupplyACompleteObjectGraph);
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
		foreach (IRef toGet in askFor.Values()) {
			string src = toGet.Name;
			prefixes.Add(src);
			prefixes.Add(Constants.RRefs + src);
			prefixes.Add(Constants.RHeads + src);
			prefixes.Add(Constants.RTags + src);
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
		HashMap<ObjectId, IRef> avail = new HashMap<ObjectId, IRef>();
		foreach (IRef r in conn.Refs) {
			avail.Put(r.ObjectId, r);
		}
		Collection<IRef> wants = new ArrayList<IRef>(askFor.Values());
		askFor.Clear();
		foreach (IRef want in wants) {
			IRef newRef = avail.Get(want.ObjectId);
			if (newRef != null) {
				askFor.Put(newRef.ObjectId, newRef);
			}
			else {
				RemoveFetchHeadRecord(want.ObjectId);
				RemoveTrackingRefUpdate(want.ObjectId);
			}
		}
	}

	private void RemoveTrackingRefUpdate(ObjectId want) {
		Iterator<TrackingRefUpdate> i = localUpdates.Iterator();
		while (i.HasNext()) {
			TrackingRefUpdate u = i.Next();
			if (u.NewObjectId.Equals(want)) {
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
		File meta = transport.local.Directory;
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
							Log.Warn(MessageFormat.Format(JGitText.Get().ignoringFunnyRefLocally, EscapeControlChars(h.sourceName)));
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
					hasCommitObject |= obj.Type == Constants.ObjCommit;
				}
				// Checking connectivity makes sense on commits only
				if (hasCommitObject) {
					foreach (IRef @ref in LocalRefs().Values()) {
						ow.MarkUninteresting(ow.ParseAny(@ref.ObjectId));
					}
					ow.CheckConnectivity();
				}
			}
			return transport.Depth == null;
			// if depth is set we need to request objects that are already available
		}
		catch (MissingObjectException e) {
			return false;
		}
		catch (System.IO.IOException e) {
			throw new TransportException(JGitText.Get().unableToCheckConnectivity, e);
		}
	}

	private void ExpandWildcard(RefSpec spec, Set<IRef> matched) {
		foreach (IRef src in conn.Refs) {
			if (spec.MatchSource(src)) {
				RefSpec expandedRefSpec = spec.ExpandFromSource(src);
				string dst = expandedRefSpec.Destination;
				if (dst != null && !IsValidFetchDestination(dst)) {
					// A wildcard copies part of the remote-advertised name
					// into the destination. Drop an invalid one and warn,
					// like native git's "Ignoring funny ref".
					Log.Warn(MessageFormat.Format(JGitText.Get().ignoringFunnyRefLocally, dst));
					continue;
				}
				if (!MatchNegativeRefSpec(expandedRefSpec) && matched.Add(src)) {
					Want(src, expandedRefSpec);
				}
			}
		}
	}

	private void ExpandSingle(RefSpec spec, Set<IRef> matched) {
		string want = spec.Source;
		if (ObjectId.IsId(want)) {
			Want(ObjectId.FromString(want));
			return;
		}
		IRef src = conn.GetRef(want);
		if (src == null) {
			throw new TransportException(MessageFormat.Format(JGitText.Get().remoteDoesNotHaveSpec, want));
		}
		if (!MatchNegativeRefSpec(spec) && matched.Add(src)) {
			Want(src, spec);
		}
	}

	private bool MatchNegativeRefSpec(RefSpec spec) {
		foreach (RefSpec negativeRefSpec in negativeRefSpecs) {
			if (negativeRefSpec.Source != null && spec.Source != null && negativeRefSpec.MatchSource(spec.Source)) {
				return true;
			}
			if (negativeRefSpec.Destination != null && spec.Destination != null && negativeRefSpec.MatchDestination(spec.Destination)) {
				return true;
			}
		}
		return false;
	}

	private bool LocalHasObject(ObjectId id) {
		try {
			return transport.local.ObjectDatabase.Has(id);
		}
		catch (System.IO.IOException err) {
			throw new TransportException(MessageFormat.Format(JGitText.Get().readingObjectsFromLocalRepositoryFailed, err.Message), err);
		}
	}

	private Collection<IRef> ExpandAutoFollowTags() {
		Collection<IRef> additionalTags = new ArrayList<IRef>();
		Map<string, IRef> haveRefs = LocalRefs();
		foreach (IRef r in conn.Refs) {
			if (!IsTag(r)) {
				continue;
			}
			IRef local = haveRefs.Get(r.Name);
			if (local != null) {
				continue;
			}
			ObjectId obj = r.PeeledObjectId;
			if (obj == null) {
				obj = r.ObjectId;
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
		Map<string, IRef> haveRefs = LocalRefs();
		foreach (IRef r in conn.Refs) {
			if (!IsTag(r)) {
				continue;
			}
			ObjectId id = r.ObjectId;
			if (id == null) {
				continue;
			}
			IRef local = haveRefs.Get(r.Name);
			if (local == null || !id.Equals(local.ObjectId)) {
				WantTag(r);
			}
		}
	}

	private void WantTag(IRef r) {
		string name = r.Name;
		if (!IsValidFetchDestination(name)) {
			// A --tags or auto-followed destination is the advertised tag
			// name used verbatim. Drop a funny/traversal one and warn, like
			// native git's "Ignoring funny ref".
			Log.Warn(MessageFormat.Format(JGitText.Get().ignoringFunnyRefLocally, name));
			return;
		}
		Want(r, (new RefSpec()).SetSource(name).SetDestination(name).SetForceUpdate(true));
	}

	private void Want(IRef src, RefSpec spec) {
		ObjectId newId = src.ObjectId;
		if (newId == null) {
			throw new System.NullReferenceException(MessageFormat.Format(JGitText.Get().transportProvidedRefWithNoObjectId, src.Name));
		}
		if (spec.Destination != null) {
			TrackingRefUpdate tru = CreateUpdate(spec, newId);
			// if depth is set we need to update the ref
			if (newId.Equals(tru.OldObjectId) && transport.Depth == null) {
				return;
			}
			localUpdates.Add(tru);
		}
		askFor.Put(newId, src);
		FetchHeadRecord fhr = new FetchHeadRecord();
		fhr.newValue = newId;
		fhr.notForMerge = spec.Destination != null;
		fhr.sourceName = src.Name;
		fhr.sourceURI = transport.URI;
		fetchHeadUpdates.Add(fhr);
	}

	private void Want(ObjectId id) {
		askFor.Put(id, new ObjectIdRef.Unpeeled(IRef.Storage.Network, id.Name(), id));
	}

	/// <summary>
	/// Whether a remote-derived fetch destination is safe to store: under
	/// <c>refs/</c> and a valid ref name, matching native git's
	/// <c>get_fetch_map()</c> funny-ref check. Applied to wildcard and tag
	/// destinations, not to explicit caller-chosen ones like
	/// <c>refs/pull/1/head:FETCH_HEAD</c>.
	/// </summary>
	/// <param name="name">remote-derived local destination from a fetch refspec or tag.</param>
	/// <returns><c>true</c> if it is safe to turn into a local ref update.</returns>
	private static bool IsValidFetchDestination(string name) {
		return name.StartsWithOrdinal(Constants.RRefs) && Repository.IsValidRefName(name);
	}

	private TrackingRefUpdate CreateUpdate(RefSpec spec, ObjectId newId) {
		IRef @ref = LocalRefs().Get(spec.Destination);
		ObjectId oldId = @ref != null && @ref.ObjectId != null ? @ref.ObjectId : ObjectId.ZeroId();
		return new TrackingRefUpdate(spec.IsForceUpdate, spec.Source, spec.Destination, oldId, newId);
	}

	private Map<string, IRef> LocalRefs() {
		if (localRefs == null) {
			try {
				localRefs = transport.local.RefDatabase.GetRefs(RefDatabase.All);
			}
			catch (System.IO.IOException err) {
				throw new TransportException(JGitText.Get().cannotListRefs, err);
			}
		}
		return localRefs;
	}

	private ObjectId CurrentObjectId(string refName) {
		IRef current = transport.local.ExactRef(refName);
		if (current == null) {
			return ObjectId.ZeroId();
		}
		return current.ObjectId;
	}

	private void DeleteStaleTrackingRefs(FetchResult result, BatchRefUpdate batch) {
		Set<IRef> processed = new HashSet<IRef>();
		foreach (IRef @ref in LocalRefs().Values()) {
			if (@ref.IsSymbolic) {
				continue;
			}
			string refname = @ref.Name;
			foreach (RefSpec spec in toFetch) {
				if (spec.MatchDestination(refname)) {
					RefSpec s = spec.ExpandFromDestination(refname);
					if (result.GetAdvertisedRef(s.Source) == null && processed.Add(@ref)) {
						DeleteTrackingRef(result, batch, s, @ref);
					}
				}
			}
		}
	}

	private void DeleteTrackingRef(FetchResult result, BatchRefUpdate batch, RefSpec spec, IRef localRef) {
		if (localRef.ObjectId == null) {
			return;
		}
		TrackingRefUpdate update = new TrackingRefUpdate(true, spec.Source, localRef.Name, localRef.ObjectId, ObjectId.ZeroId());
		result.Add(update);
		batch.AddCommand(update.AsReceiveCommand());
	}

	private static bool IsTag(IRef r) {
		return IsTag(r.Name);
	}

	private static bool IsTag(string name) {
		return name.StartsWithOrdinal(Constants.RTags);
	}

	private static string GetFirstFailedRefName(BatchRefUpdate batch) {
		foreach (ReceiveCommand cmd in batch.Commands) {
			if (cmd.GetResult() != ReceiveCommand.Result.Ok) {
				return cmd.RefName;
			}
		}
		return "";
		//$NON-NLS-1$
	}
}
