/*
 * Copyright (C) 2008, 2022 Marek Zawirski <marek.zawirski@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using AbortedByHookException = NGit.Api.Errors.AbortedByHookException;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using PrePushHook = NGit.Hooks.PrePushHook;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;
using TransportException = NGit.Errors.TransportException;

/*
 * Class performing push operation on remote repository.
 *
 * @see Transport#push(ProgressMonitor, Collection, OutputStream)
 */
internal class PushProcess {
	/* Task name for {@link ProgressMonitor} used during opening connection. */
	internal static readonly string PROGRESS_OPENING_CONNECTION = JGitText.Get().openingConnection;

	/* Transport used to perform this operation. */
	private readonly Transport transport;

	/* Push operation connection created to perform this operation */
	private PushConnection connection;

	/* Refs to update on remote side. */
	private readonly Map<string, RemoteRefUpdate> toPush;

	/* Revision walker for checking some updates properties. */
	private readonly RevWalk walker;

	/* an outputstream to write messages to */
	private readonly OutputStream @out;

	/* A list of option strings associated with this push */
	private List<string> pushOptions;

	private readonly PrePushHook prePush;

	/*
	 * Create process for specified transport and refs updates specification.
	 *
	 * @param transport
	 *            transport between remote and local repository, used to create
	 *            connection.
	 * @param toPush
	 *            specification of refs updates (and local tracking branches).
	 * @param prePush
	 *            {@link PrePushHook} to run after the remote advertisement has
	 *            been gotten
	 * @throws TransportException
	 *             if a protocol error occurred during push/fetch
	 */
	internal PushProcess(Transport transport, Collection<RemoteRefUpdate> toPush, PrePushHook prePush) : this(transport, toPush, prePush, null) {
	}

	/*
	 * Create process for specified transport and refs updates specification.
	 *
	 * @param transport
	 *            transport between remote and local repository, used to create
	 *            connection.
	 * @param toPush
	 *            specification of refs updates (and local tracking branches).
	 * @param prePush
	 *            {@link PrePushHook} to run after the remote advertisement has
	 *            been gotten
	 * @param out
	 *            OutputStream to write messages to
	 * @throws TransportException
	 *             if a protocol error occurred during push/fetch
	 */
	internal PushProcess(Transport transport, Collection<RemoteRefUpdate> toPush, PrePushHook prePush, OutputStream @out) {
		this.walker = new RevWalk(transport.local);
		this.transport = transport;
		this.toPush = new LinkedHashMap<string, RemoteRefUpdate>();
		this.prePush = prePush;
		this.@out = @out;
		this.pushOptions = transport.GetPushOptions();
		foreach (RemoteRefUpdate rru in toPush) {
			if (this.toPush.Put(rru.GetRemoteName(), rru) != null) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().duplicateRemoteRefUpdateIsIllegal, rru.GetRemoteName()));
			}
		}
	}

	/*
	 * Perform push operation between local and remote repository - set remote
	 * refs appropriately, send needed objects and update local tracking refs.
	 * <p>
	 * When {@link Transport#isDryRun()} is true, result of this operation is
	 * just estimation of real operation result, no real action is performed.
	 *
	 * @param monitor
	 *            progress monitor used for feedback about operation.
	 * @return result of push operation with complete status description.
	 * @throws NotSupportedException
	 *             when push operation is not supported by provided transport.
	 * @throws TransportException
	 *             when some error occurred during operation, like I/O, protocol
	 *             error, or local database consistency error.
	 */
	internal virtual PushResult Execute(ProgressMonitor monitor) {
		try {
			monitor.BeginTask(PROGRESS_OPENING_CONNECTION, ProgressMonitor.UNKNOWN);
			PushResult res = new PushResult();
			connection = transport.OpenPush();
			try {
				res.SetAdvertisedRefs(transport.GetURI(), connection.GetRefsMap());
				res.peerUserAgent = connection.GetPeerUserAgent();
				monitor.EndTask();
				Map<string, RemoteRefUpdate> expanded = ExpandMatching();
				toPush.Clear();
				toPush.PutAll(expanded);
				res.SetRemoteUpdates(toPush);
				Map<string, RemoteRefUpdate> preprocessed = PrepareRemoteUpdates();
				List<RemoteRefUpdate> willBeAttempted = preprocessed.Values().Stream().Filter(new PredicateLambda<RemoteRefUpdate>((u) => {
					switch (u.GetStatus().Ordinal()) {
					case 6 /* NON_EXISTING */:
					case 3 /* REJECTED_NODELETE */:
					case 2 /* REJECTED_NONFASTFORWARD */:
					case 5 /* REJECTED_OTHER_REASON */:
					case 4 /* REJECTED_REMOTE_CHANGED */:
					case 1 /* UP_TO_DATE */:
						return false;
					default:
						return true;
					}
				})).Collect<List<RemoteRefUpdate>, object>(Collectors.ToList<RemoteRefUpdate>());
				if (!willBeAttempted.IsEmpty()) {
					if (prePush != null) {
						try {
							prePush.SetRefs(willBeAttempted);
							prePush.SetDryRun(transport.IsDryRun());
							prePush.Call();
						}
						catch (AbortedByHookException e) {
							throw new TransportException(e.Message, e);
						}
						catch (System.IO.IOException e) {
							throw new TransportException(e.Message, e);
						}
					}
				}
				if (transport.IsDryRun()) {
					ModifyUpdatesForDryRun();
				}
				else if (!preprocessed.IsEmpty()) {
					connection.Push(monitor, preprocessed, @out);
				}
			}
			finally {
				connection.Close();
				res.AddMessages(connection.GetMessages());
			}
			if (!transport.IsDryRun()) {
				UpdateTrackingRefs();
			}
			foreach (RemoteRefUpdate rru in toPush.Values()) {
				TrackingRefUpdate tru = rru.GetTrackingRefUpdate();
				if (tru != null) {
					res.Add(tru);
				}
			}
			return res;
		}
		finally {
			walker.Close();
		}
	}

	private Map<string, RemoteRefUpdate> PrepareRemoteUpdates() {
		bool atomic = transport.IsPushAtomic();
		Map<string, RemoteRefUpdate> result = new LinkedHashMap<string, RemoteRefUpdate>();
		foreach (RemoteRefUpdate rru in toPush.Values()) {
			Ref advertisedRef = connection.GetRef(rru.GetRemoteName());
			ObjectId advertisedOld = null;
			if (advertisedRef != null) {
				advertisedOld = advertisedRef.GetObjectId();
			}
			if (advertisedOld == null) {
				advertisedOld = ObjectId.ZeroId();
			}
			if (rru.GetNewObjectId().Equals(advertisedOld)) {
				if (rru.IsDelete()) {
					// ref does exist neither locally nor remotely
					rru.SetStatus(RemoteRefUpdate.Status.NON_EXISTING);
				}
				else {
					// same object - nothing to do
					rru.SetStatus(RemoteRefUpdate.Status.UP_TO_DATE);
				}
				continue;
			}
			// caller has explicitly specified expected old object id, while it
			// has been changed in the mean time - reject
			if (rru.IsExpectingOldObjectId() && !rru.GetExpectedOldObjectId().Equals(advertisedOld)) {
				rru.SetStatus(RemoteRefUpdate.Status.REJECTED_REMOTE_CHANGED);
				if (atomic) {
					return RejectAll();
				}
				continue;
			}
			if (!rru.IsExpectingOldObjectId()) {
				rru.SetExpectedOldObjectId(advertisedOld);
			}
			// create ref (hasn't existed on remote side) and delete ref
			// are always fast-forward commands, feasible at this level
			if (advertisedOld.Equals(ObjectId.ZeroId()) || rru.IsDelete()) {
				rru.SetFastForward(true);
				result.Put(rru.GetRemoteName(), rru);
				continue;
			}
			bool fastForward = IsFastForward(advertisedOld, rru.GetNewObjectId());
			rru.SetFastForward(fastForward);
			if (!fastForward && !rru.IsForceUpdate()) {
				rru.SetStatus(RemoteRefUpdate.Status.REJECTED_NONFASTFORWARD);
				if (atomic) {
					return RejectAll();
				}
			}
			else {
				result.Put(rru.GetRemoteName(), rru);
			}
		}
		return result;
	}

	/*
	 * Determines whether an update from {@code oldOid} to {@code newOid} is a
	 * fast-forward update:
	 * <ul>
	 * <li>both old and new must be commits, AND</li>
	 * <li>both of them must be known to us and exist in the repository,
	 * AND</li>
	 * <li>the old commit must be an ancestor of the new commit.</li>
	 * </ul>
	 *
	 * @param oldOid
	 *            {@link ObjectId} of the old commit
	 * @param newOid
	 *            {@link ObjectId} of the new commit
	 * @return {@code true} if the update fast-forwards, {@code false} otherwise
	 * @throws TransportException
	 *             if a protocol error occurred during push/fetch
	 */
	private bool IsFastForward(ObjectId oldOid, ObjectId newOid) {
		try {
			RevObject oldRev = walker.ParseAny(oldOid);
			RevObject newRev = walker.ParseAny(newOid);
			if (!(oldRev is RevCommit) || !(newRev is RevCommit) || !walker.IsMergedInto((RevCommit)oldRev, (RevCommit)newRev)) {
				return false;
			}
		}
		catch (MissingObjectException x) {
			return false;
		}
		catch (System.Exception x) when (!Sharpen.Throwables.IsError(x)) {
			throw new TransportException(transport.GetURI(), MessageFormat.Format(JGitText.Get().readingObjectsFromLocalRepositoryFailed, x.Message), x);
		}
		return true;
	}

	/*
	 * Expands all placeholder {@link RemoteRefUpdate}s for "matching"
	 * {@link RefSpec}s ":" in {@link #toPush} and returns the resulting map in
	 * which the placeholders have been replaced by their expansion.
	 *
	 * @return a new map of {@link RemoteRefUpdate}s keyed by remote name
	 * @throws TransportException
	 *             if the expansion results in duplicate updates
	 */
	private Map<string, RemoteRefUpdate> ExpandMatching() {
		Map<string, RemoteRefUpdate> result = new LinkedHashMap<string, RemoteRefUpdate>();
		bool hadMatch = false;
		foreach (RemoteRefUpdate update in toPush.Values()) {
			if (update.IsMatching()) {
				if (hadMatch) {
					throw new TransportException(MessageFormat.Format(JGitText.Get().duplicateRemoteRefUpdateIsIllegal, ":"));
					//$NON-NLS-1$
				}
				ExpandMatching(result, update);
				hadMatch = true;
			}
			else if (result.Put(update.GetRemoteName(), update) != null) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().duplicateRemoteRefUpdateIsIllegal, update.GetRemoteName()));
			}
		}
		return result;
	}

	/*
	 * Expands the placeholder {@link RemoteRefUpdate} {@code match} for a
	 * "matching" {@link RefSpec} ":" or "+:" and puts the expansion into the
	 * given map {@code updates}.
	 *
	 * @param updates
	 *            map to put the expansion in
	 * @param match
	 *            the placeholder {@link RemoteRefUpdate} to expand
	 *
	 * @throws TransportException
	 *             if the expansion results in duplicate updates, or the local
	 *             branches cannot be determined
	 */
	private void ExpandMatching(Map<string, RemoteRefUpdate> updates, RemoteRefUpdate match) {
		try {
			Map<string, Ref> advertisement = connection.GetRefsMap();
			Collection<RefSpec> fetchSpecs = match.GetFetchSpecs();
			bool forceUpdate = match.IsForceUpdate();
			foreach (Ref local in transport.local.GetRefDatabase().GetRefsByPrefix(Constants.R_HEADS)) {
				if (local.IsSymbolic()) {
					continue;
				}
				string name = local.GetName();
				Ref advertised = advertisement.Get(name);
				if (advertised == null || advertised.IsSymbolic()) {
					continue;
				}
				ObjectId oldOid = advertised.GetObjectId();
				if (oldOid == null || ObjectId.ZeroId().Equals(oldOid)) {
					continue;
				}
				ObjectId newOid = local.GetObjectId();
				if (newOid == null || ObjectId.ZeroId().Equals(newOid)) {
					continue;
				}
				RemoteRefUpdate rru = new RemoteRefUpdate(transport.local, name, newOid, name, forceUpdate, Transport.FindTrackingRefName(name, fetchSpecs), oldOid);
				if (updates.Put(rru.GetRemoteName(), rru) != null) {
					throw new TransportException(MessageFormat.Format(JGitText.Get().duplicateRemoteRefUpdateIsIllegal, rru.GetRemoteName()));
				}
			}
		}
		catch (System.IO.IOException x) {
			throw new TransportException(transport.GetURI(), MessageFormat.Format(JGitText.Get().readingObjectsFromLocalRepositoryFailed, x.Message), x);
		}
	}

	private Map<string, RemoteRefUpdate> RejectAll() {
		foreach (RemoteRefUpdate rru in toPush.Values()) {
			if (rru.GetStatus() == RemoteRefUpdate.Status.NOT_ATTEMPTED) {
				rru.SetStatus(RemoteRefUpdate.Status.REJECTED_OTHER_REASON);
				rru.SetMessage(JGitText.Get().transactionAborted);
			}
		}
		return Collections.EmptyMap<string, RemoteRefUpdate>();
	}

	private void ModifyUpdatesForDryRun() {
		foreach (RemoteRefUpdate rru in toPush.Values()) {
			if (rru.GetStatus() == RemoteRefUpdate.Status.NOT_ATTEMPTED) {
				rru.SetStatus(RemoteRefUpdate.Status.OK);
			}
		}
	}

	private void UpdateTrackingRefs() {
		foreach (RemoteRefUpdate rru in toPush.Values()) {
			RemoteRefUpdate.Status status = rru.GetStatus();
			if (rru.HasTrackingRefUpdate() && (status == RemoteRefUpdate.Status.UP_TO_DATE || status == RemoteRefUpdate.Status.OK)) {
				// update local tracking branch only when there is a chance that
				// it has changed; this is possible for:
				// -updated (OK) status,
				// -up to date (UP_TO_DATE) status
				try {
					rru.UpdateTrackingRef(walker);
				}
				catch (System.IO.IOException e) {
					// ignore as RefUpdate has stored I/O error status
				}
			}
		}
	}

	/*
	 * Gets the list of option strings associated with this push.
	 *
	 * @return pushOptions
	 * @since 4.5
	 */
	public virtual List<string> GetPushOptions() {
		return pushOptions;
	}
}
