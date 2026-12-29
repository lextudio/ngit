/*
 * Copyright (c) 2019, Google LLC  and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * http://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Connectivity;

using Sharpen;
using AsyncRevObjectQueue = NGit.Revwalk.AsyncRevObjectQueue;
using ConnectivityChecker = NGit.Transport.ConnectivityChecker;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using ObjectWalk = NGit.Revwalk.ObjectWalk;
using ProgressMonitor = NGit.ProgressMonitor;
using ReceiveCommand = NGit.Transport.ReceiveCommand;
using RevBlob = NGit.Revwalk.RevBlob;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFlag = NGit.Revwalk.RevFlag;
using RevObject = NGit.Revwalk.RevObject;
using RevSort = NGit.Revwalk.RevSort;
using RevTree = NGit.Revwalk.RevTree;

/*
 * A connectivity checker that uses the entire reference database to perform
 * reachability checks when checking the connectivity of objects. If
 * info.isCheckObjects() is set it will also check that objects referenced by
 * deltas are either provided or reachable as well.
 */
public sealed class FullConnectivityChecker : ConnectivityChecker {
	public void CheckConnectivity(ConnectivityChecker.ConnectivityCheckInfo connectivityCheckInfo, Set<ObjectId> haves, ProgressMonitor pm) {
		pm.BeginTask(JGitText.Get().countingObjects, ProgressMonitor.UNKNOWN);
		try {
			using (ObjectWalk ow = new ObjectWalk(connectivityCheckInfo.GetRepository()))
			{
				if (!MarkStartAndKnownNodes(connectivityCheckInfo, ow, haves, pm)) {
					return;
				}
				CheckCommitTree(connectivityCheckInfo, ow, pm);
				CheckObjects(connectivityCheckInfo, ow, pm);
			}
		}
		finally {
			pm.EndTask();
		}
	}

	/*
	 * @param connectivityCheckInfo
	 *            Source for connectivity check.
	 * @param ow
	 *            Walk which can also check blobs.
	 * @param haves
	 *            Set of references known for client.
	 * @param pm
	 *            Monitor to publish progress to.
	 * @return true if at least one new node was marked.
	 * @throws IOException
	 *             an error occurred during connectivity checking.
	 */
	private bool MarkStartAndKnownNodes(ConnectivityChecker.ConnectivityCheckInfo connectivityCheckInfo, ObjectWalk ow, Set<ObjectId> haves, ProgressMonitor pm) {
		bool markTrees = connectivityCheckInfo.IsCheckObjects() && !connectivityCheckInfo.GetParser().GetBaseObjectIds().IsEmpty();
		if (connectivityCheckInfo.IsCheckObjects()) {
			ow.Sort(RevSort.TOPO);
			if (!connectivityCheckInfo.GetParser().GetBaseObjectIds().IsEmpty()) {
				ow.Sort(RevSort.BOUNDARY, true);
			}
		}
		bool hasInteresting = false;
		foreach (ReceiveCommand cmd in connectivityCheckInfo.GetCommands()) {
			if (cmd.GetResult() != ReceiveCommand.Result.NOT_ATTEMPTED) {
				continue;
			}
			if (cmd.GetType() == ReceiveCommand.Type.DELETE) {
				continue;
			}
			if (haves.Contains(cmd.GetNewId())) {
				continue;
			}
			ow.MarkStart(ow.ParseAny(cmd.GetNewId()));
			pm.Update(1);
			hasInteresting = true;
		}
		if (!hasInteresting) {
			return false;
		}
		AsyncRevObjectQueue q = ow.ParseAny<ObjectId>(haves, true);
		try {
			RevObject o;
			while ((o = q.Next()) != null) {
				ow.MarkUninteresting(o);
				pm.Update(1);
				if (markTrees) {
					o = ow.Peel(o);
					if (o is RevCommit) {
						o = ((RevCommit)o).GetTree();
					}
					if (o is RevTree) {
						ow.MarkUninteresting(o);
					}
				}
			}
		}
		finally {
			q.Release();
		}
		return true;
	}

	/*
	 * @param connectivityCheckInfo
	 *            Source for connectivity check.
	 * @param ow
	 *            Walk which can also check blobs.
	 * @param pm
	 *            Monitor to publish progress to.
	 * @throws IOException
	 *             an error occurred during connectivity checking.
	 */
	private void CheckCommitTree(ConnectivityChecker.ConnectivityCheckInfo connectivityCheckInfo, ObjectWalk ow, ProgressMonitor pm) {
		RevCommit c;
		global::NGit.ObjectIdSubclassMap<ObjectId> newObjectIds = connectivityCheckInfo.GetParser().GetNewObjectIds();
		while ((c = ow.Next()) != null) {
			pm.Update(1);
			if (connectivityCheckInfo.IsCheckObjects() && !c.Has(RevFlag.UNINTERESTING) && !newObjectIds.Contains(c)) {
				throw new MissingObjectException(c, Constants.TYPE_COMMIT);
			}
		}
	}

	/*
	 * @param connectivityCheckInfo
	 *            Source for connectivity check.
	 * @param ow
	 *            Walk which can also check blobs.
	 * @param pm
	 *            Monitor to publish progress to.
	 * @throws IOException
	 *             an error occurred during connectivity checking.
	 *
	 */
	private void CheckObjects(ConnectivityChecker.ConnectivityCheckInfo connectivityCheckInfo, ObjectWalk ow, ProgressMonitor pm) {
		RevObject o;
		global::NGit.ObjectIdSubclassMap<ObjectId> newObjectIds = connectivityCheckInfo.GetParser().GetNewObjectIds();
		while ((o = ow.NextObject()) != null) {
			pm.Update(1);
			if (o.Has(RevFlag.UNINTERESTING)) {
				continue;
			}
			if (connectivityCheckInfo.IsCheckObjects()) {
				if (newObjectIds.Contains(o)) {
					continue;
				}
				throw new MissingObjectException(o, o.GetType());
			}
			if (o is RevBlob && !connectivityCheckInfo.GetRepository().GetObjectDatabase().Has(o)) {
				throw new MissingObjectException(o, Constants.TYPE_BLOB);
			}
		}
		if (connectivityCheckInfo.IsCheckObjects()) {
			foreach (ObjectId id in connectivityCheckInfo.GetParser().GetBaseObjectIds()) {
				o = ow.ParseAny(id);
				if (!o.Has(RevFlag.UNINTERESTING)) {
					throw new MissingObjectException(o, o.GetType());
				}
			}
		}
	}
}
