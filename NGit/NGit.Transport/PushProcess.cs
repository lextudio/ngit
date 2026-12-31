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
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NotSupportedException = NGit.Errors.NotSupportedException;
using ObjectId = NGit.ObjectId;
using PrePushHook = NGit.Hooks.PrePushHook;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;
using TransportException = NGit.Errors.TransportException;

/// <summary>Class performing push operation on remote repository.</summary>
/// <seealso cref="Transport.Push"/>
internal class PushProcess {
	/// <summary>Task name for <see cref="IProgressMonitor"/> used during opening connection.</summary>
	[Sharpen.JavaName("PROGRESS_OPENING_CONNECTION")] internal static readonly string ProgressOpeningConnection = JGitText.Get().openingConnection;

	/// <summary>Transport used to perform this operation.</summary>
	private readonly Transport transport;

	/// <summary>Push operation connection created to perform this operation</summary>
	private IPushConnection connection;

	/// <summary>Refs to update on remote side.</summary>
	private readonly Map<string, RemoteRefUpdate> toPush;

	/// <summary>Revision walker for checking some updates properties.</summary>
	private readonly RevWalk walker;

	/// <summary>an outputstream to write messages to</summary>
	private readonly OutputStream @out;

	/// <summary>A list of option strings associated with this push</summary>
	private List<string> pushOptions;

	private readonly PrePushHook prePush;

	/// <summary>Create process for specified transport and refs updates specification.</summary>
	/// <param name="transport">
	/// transport between remote and local repository, used to create
	///            connection.
	/// </param>
	/// <param name="toPush">specification of refs updates (and local tracking branches).</param>
	/// <param name="prePush">
	/// <see cref="PrePushHook"/> to run after the remote advertisement has
	///            been gotten
	/// </param>
	/// <exception cref="TransportException">if a protocol error occurred during push/fetch</exception>
	internal PushProcess(Transport transport, Collection<RemoteRefUpdate> toPush, PrePushHook prePush) : this(transport, toPush, prePush, null) {
	}

	/// <summary>Create process for specified transport and refs updates specification.</summary>
	/// <param name="transport">
	/// transport between remote and local repository, used to create
	///            connection.
	/// </param>
	/// <param name="toPush">specification of refs updates (and local tracking branches).</param>
	/// <param name="prePush">
	/// <see cref="PrePushHook"/> to run after the remote advertisement has
	///            been gotten
	/// </param>
	/// <param name="out">OutputStream to write messages to</param>
	/// <exception cref="TransportException">if a protocol error occurred during push/fetch</exception>
	internal PushProcess(Transport transport, Collection<RemoteRefUpdate> toPush, PrePushHook prePush, OutputStream @out) {
		this.walker = new RevWalk(transport.local);
		this.transport = transport;
		this.toPush = new LinkedHashMap<string, RemoteRefUpdate>();
		this.prePush = prePush;
		this.@out = @out;
		this.pushOptions = transport.PushOptions;
		foreach (RemoteRefUpdate rru in toPush) {
			if (this.toPush.Put(rru.RemoteName, rru) != null) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().duplicateRemoteRefUpdateIsIllegal, rru.RemoteName));
			}
		}
	}

	/// <summary>
	/// Perform push operation between local and remote repository - set remote
	/// refs appropriately, send needed objects and update local tracking refs.
	/// </summary>
	/// <param name="monitor">progress monitor used for feedback about operation.</param>
	/// <returns>result of push operation with complete status description.</returns>
	/// <exception cref="NotSupportedException">when push operation is not supported by provided transport.</exception>
	/// <exception cref="TransportException">
	/// when some error occurred during operation, like I/O, protocol
	///             error, or local database consistency error.
	/// </exception>
	/// <remarks>
	/// When <see cref="Transport.IsDryRun"/> is true, result of this operation is
	/// just estimation of real operation result, no real action is performed.
	/// </remarks>
	internal virtual PushResult Execute(IProgressMonitor monitor) {
		try {
			monitor.BeginTask(ProgressOpeningConnection, IProgressMonitor.Unknown);
			PushResult res = new PushResult();
			connection = transport.OpenPush();
			try {
				res.SetAdvertisedRefs(transport.URI, connection.RefsMap);
				res.peerUserAgent = connection.PeerUserAgent;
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
							prePush.SetDryRun(transport.IsDryRun);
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
				if (transport.IsDryRun) {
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
			if (!transport.IsDryRun) {
				UpdateTrackingRefs();
			}
			foreach (RemoteRefUpdate rru in toPush.Values()) {
				TrackingRefUpdate tru = rru.TrackingRefUpdate;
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
		bool atomic = transport.IsPushAtomic;
		Map<string, RemoteRefUpdate> result = new LinkedHashMap<string, RemoteRefUpdate>();
		foreach (RemoteRefUpdate rru in toPush.Values()) {
			IRef advertisedRef = connection.GetRef(rru.RemoteName);
			ObjectId advertisedOld = null;
			if (advertisedRef != null) {
				advertisedOld = advertisedRef.ObjectId;
			}
			if (advertisedOld == null) {
				advertisedOld = ObjectId.ZeroId();
			}
			if (rru.NewObjectId.Equals(advertisedOld)) {
				if (rru.IsDelete) {
					// ref does exist neither locally nor remotely
					rru.SetStatus(RemoteRefUpdate.Status.NonExisting);
				}
				else {
					// same object - nothing to do
					rru.SetStatus(RemoteRefUpdate.Status.UpToDate);
				}
				continue;
			}
			// caller has explicitly specified expected old object id, while it
			// has been changed in the mean time - reject
			if (rru.IsExpectingOldObjectId && !rru.ExpectedOldObjectId.Equals(advertisedOld)) {
				rru.SetStatus(RemoteRefUpdate.Status.RejectedRemoteChanged);
				if (atomic) {
					return RejectAll();
				}
				continue;
			}
			if (!rru.IsExpectingOldObjectId) {
				rru.SetExpectedOldObjectId(advertisedOld);
			}
			// create ref (hasn't existed on remote side) and delete ref
			// are always fast-forward commands, feasible at this level
			if (advertisedOld.Equals(ObjectId.ZeroId()) || rru.IsDelete) {
				rru.SetFastForward(true);
				result.Put(rru.RemoteName, rru);
				continue;
			}
			bool fastForward = IsFastForward(advertisedOld, rru.NewObjectId);
			rru.SetFastForward(fastForward);
			if (!fastForward && !rru.IsForceUpdate) {
				rru.SetStatus(RemoteRefUpdate.Status.RejectedNonfastforward);
				if (atomic) {
					return RejectAll();
				}
			}
			else {
				result.Put(rru.RemoteName, rru);
			}
		}
		return result;
	}

	/// <summary>
	/// Determines whether an update from <c>oldOid</c> to <c>newOid</c> is a
	/// fast-forward update:
	/// </summary>
	/// <param name="oldOid"><see cref="ObjectId"/> of the old commit</param>
	/// <param name="newOid"><see cref="ObjectId"/> of the new commit</param>
	/// <returns><c>true</c> if the update fast-forwards, <c>false</c> otherwise</returns>
	/// <exception cref="TransportException">if a protocol error occurred during push/fetch</exception>
	/// <remarks>
	/// <list type="bullet">
	/// <item><description>both old and new must be commits, AND</description></item>
	/// <item><description>both of them must be known to us and exist in the repository,
	/// AND</description></item>
	/// <item><description>the old commit must be an ancestor of the new commit.</description></item>
	/// </list>
	/// </remarks>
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
			throw new TransportException(transport.URI, MessageFormat.Format(JGitText.Get().readingObjectsFromLocalRepositoryFailed, x.Message), x);
		}
		return true;
	}

	/// <summary>
	/// Expands all placeholder <see cref="RemoteRefUpdate"/>s for "matching"
	/// <see cref="RefSpec"/>s ":" in <c>toPush</c> and returns the resulting map in
	/// which the placeholders have been replaced by their expansion.
	/// </summary>
	/// <returns>a new map of <see cref="RemoteRefUpdate"/>s keyed by remote name</returns>
	/// <exception cref="TransportException">if the expansion results in duplicate updates</exception>
	private Map<string, RemoteRefUpdate> ExpandMatching() {
		Map<string, RemoteRefUpdate> result = new LinkedHashMap<string, RemoteRefUpdate>();
		bool hadMatch = false;
		foreach (RemoteRefUpdate update in toPush.Values()) {
			if (update.IsMatching) {
				if (hadMatch) {
					throw new TransportException(MessageFormat.Format(JGitText.Get().duplicateRemoteRefUpdateIsIllegal, ":"));
					//$NON-NLS-1$
				}
				ExpandMatching(result, update);
				hadMatch = true;
			}
			else if (result.Put(update.RemoteName, update) != null) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().duplicateRemoteRefUpdateIsIllegal, update.RemoteName));
			}
		}
		return result;
	}

	/// <summary>
	/// Expands the placeholder <see cref="RemoteRefUpdate"/> <c>match</c> for a
	/// "matching" <see cref="RefSpec"/> ":" or "+:" and puts the expansion into the
	/// given map <c>updates</c>.
	/// </summary>
	/// <param name="updates">map to put the expansion in</param>
	/// <param name="match">the placeholder <see cref="RemoteRefUpdate"/> to expand</param>
	/// <exception cref="TransportException">
	/// if the expansion results in duplicate updates, or the local
	///             branches cannot be determined
	/// </exception>
	private void ExpandMatching(Map<string, RemoteRefUpdate> updates, RemoteRefUpdate match) {
		try {
			Map<string, IRef> advertisement = connection.RefsMap;
			Collection<RefSpec> fetchSpecs = match.FetchSpecs;
			bool forceUpdate = match.IsForceUpdate;
			foreach (IRef local in transport.local.RefDatabase.GetRefsByPrefix(Constants.RHeads)) {
				if (local.IsSymbolic) {
					continue;
				}
				string name = local.Name;
				IRef advertised = advertisement.Get(name);
				if (advertised == null || advertised.IsSymbolic) {
					continue;
				}
				ObjectId oldOid = advertised.ObjectId;
				if (oldOid == null || ObjectId.ZeroId().Equals(oldOid)) {
					continue;
				}
				ObjectId newOid = local.ObjectId;
				if (newOid == null || ObjectId.ZeroId().Equals(newOid)) {
					continue;
				}
				RemoteRefUpdate rru = new RemoteRefUpdate(transport.local, name, newOid, name, forceUpdate, Transport.FindTrackingRefName(name, fetchSpecs), oldOid);
				if (updates.Put(rru.RemoteName, rru) != null) {
					throw new TransportException(MessageFormat.Format(JGitText.Get().duplicateRemoteRefUpdateIsIllegal, rru.RemoteName));
				}
			}
		}
		catch (System.IO.IOException x) {
			throw new TransportException(transport.URI, MessageFormat.Format(JGitText.Get().readingObjectsFromLocalRepositoryFailed, x.Message), x);
		}
	}

	private Map<string, RemoteRefUpdate> RejectAll() {
		foreach (RemoteRefUpdate rru in toPush.Values()) {
			if (rru.GetStatus() == RemoteRefUpdate.Status.NotAttempted) {
				rru.SetStatus(RemoteRefUpdate.Status.RejectedOtherReason);
				rru.SetMessage(JGitText.Get().transactionAborted);
			}
		}
		return Collections.EmptyMap<string, RemoteRefUpdate>();
	}

	private void ModifyUpdatesForDryRun() {
		foreach (RemoteRefUpdate rru in toPush.Values()) {
			if (rru.GetStatus() == RemoteRefUpdate.Status.NotAttempted) {
				rru.SetStatus(RemoteRefUpdate.Status.Ok);
			}
		}
	}

	private void UpdateTrackingRefs() {
		foreach (RemoteRefUpdate rru in toPush.Values()) {
			RemoteRefUpdate.Status status = rru.GetStatus();
			if (rru.HasTrackingRefUpdate() && (status == RemoteRefUpdate.Status.UpToDate || status == RemoteRefUpdate.Status.Ok)) {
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

	/// <summary>Gets the list of option strings associated with this push.</summary>
	/// <value>pushOptions</value>
	public virtual List<string> PushOptions => pushOptions;
}
