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
using Constants = NGit.Constants;
using IAsyncRevObjectQueue = NGit.Revwalk.IAsyncRevObjectQueue;
using IConnectivityChecker = NGit.Transport.IConnectivityChecker;
using IProgressMonitor = NGit.IProgressMonitor;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using ObjectWalk = NGit.Revwalk.ObjectWalk;
using ReceiveCommand = NGit.Transport.ReceiveCommand;
using RevBlob = NGit.Revwalk.RevBlob;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFlag = NGit.Revwalk.RevFlag;
using RevObject = NGit.Revwalk.RevObject;
using RevSort = NGit.Revwalk.RevSort;
using RevTree = NGit.Revwalk.RevTree;

/// <summary>
/// A connectivity checker that uses the entire reference database to perform
/// reachability checks when checking the connectivity of objects. If
/// info.isCheckObjects() is set it will also check that objects referenced by
/// deltas are either provided or reachable as well.
/// </summary>
public sealed class FullConnectivityChecker : IConnectivityChecker {
	public void CheckConnectivity(IConnectivityChecker.ConnectivityCheckInfo connectivityCheckInfo, Set<ObjectId> haves, IProgressMonitor pm) {
		pm.BeginTask(JGitText.Get().countingObjects, IProgressMonitor.Unknown);
		try {
			using (ObjectWalk ow = new ObjectWalk(connectivityCheckInfo.Repository))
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

	/// <param name="connectivityCheckInfo">Source for connectivity check.</param>
	/// <param name="ow">Walk which can also check blobs.</param>
	/// <param name="haves">Set of references known for client.</param>
	/// <param name="pm">Monitor to publish progress to.</param>
	/// <returns>true if at least one new node was marked.</returns>
	/// <exception cref="System.IO.IOException">an error occurred during connectivity checking.</exception>
	private bool MarkStartAndKnownNodes(IConnectivityChecker.ConnectivityCheckInfo connectivityCheckInfo, ObjectWalk ow, Set<ObjectId> haves, IProgressMonitor pm) {
		bool markTrees = connectivityCheckInfo.CheckObjects && !connectivityCheckInfo.Parser.BaseObjectIds.IsEmpty;
		if (connectivityCheckInfo.CheckObjects) {
			ow.Sort(RevSort.Topo);
			if (!connectivityCheckInfo.Parser.BaseObjectIds.IsEmpty) {
				ow.Sort(RevSort.Boundary, true);
			}
		}
		bool hasInteresting = false;
		foreach (ReceiveCommand cmd in connectivityCheckInfo.Commands) {
			if (cmd.GetResult() != ReceiveCommand.Result.NotAttempted) {
				continue;
			}
			if (cmd.GetType() == ReceiveCommand.Type.Delete) {
				continue;
			}
			if (haves.Contains(cmd.NewId)) {
				continue;
			}
			ow.MarkStart(ow.ParseAny(cmd.NewId));
			pm.Update(1);
			hasInteresting = true;
		}
		if (!hasInteresting) {
			return false;
		}
		IAsyncRevObjectQueue q = ow.ParseAny<ObjectId>(haves, true);
		try {
			RevObject o;
			while ((o = q.Next()) != null) {
				ow.MarkUninteresting(o);
				pm.Update(1);
				if (markTrees) {
					o = ow.Peel(o);
					if (o is RevCommit) {
						o = ((RevCommit)o).Tree;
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

	/// <param name="connectivityCheckInfo">Source for connectivity check.</param>
	/// <param name="ow">Walk which can also check blobs.</param>
	/// <param name="pm">Monitor to publish progress to.</param>
	/// <exception cref="System.IO.IOException">an error occurred during connectivity checking.</exception>
	private void CheckCommitTree(IConnectivityChecker.ConnectivityCheckInfo connectivityCheckInfo, ObjectWalk ow, IProgressMonitor pm) {
		RevCommit c;
		global::NGit.ObjectIdSubclassMap<ObjectId> newObjectIds = connectivityCheckInfo.Parser.NewObjectIds;
		while ((c = ow.Next()) != null) {
			pm.Update(1);
			if (connectivityCheckInfo.CheckObjects && !c.Has(RevFlag.Uninteresting) && !newObjectIds.Contains(c)) {
				throw new MissingObjectException(c, Constants.TypeCommit);
			}
		}
	}

	/// <param name="connectivityCheckInfo">Source for connectivity check.</param>
	/// <param name="ow">Walk which can also check blobs.</param>
	/// <param name="pm">Monitor to publish progress to.</param>
	/// <exception cref="System.IO.IOException">an error occurred during connectivity checking.</exception>
	private void CheckObjects(IConnectivityChecker.ConnectivityCheckInfo connectivityCheckInfo, ObjectWalk ow, IProgressMonitor pm) {
		RevObject o;
		global::NGit.ObjectIdSubclassMap<ObjectId> newObjectIds = connectivityCheckInfo.Parser.NewObjectIds;
		while ((o = ow.NextObject()) != null) {
			pm.Update(1);
			if (o.Has(RevFlag.Uninteresting)) {
				continue;
			}
			if (connectivityCheckInfo.CheckObjects) {
				if (newObjectIds.Contains(o)) {
					continue;
				}
				throw new MissingObjectException(o, o.Type);
			}
			if (o is RevBlob && !connectivityCheckInfo.Repository.ObjectDatabase.Has(o)) {
				throw new MissingObjectException(o, Constants.TypeBlob);
			}
		}
		if (connectivityCheckInfo.CheckObjects) {
			foreach (ObjectId id in connectivityCheckInfo.Parser.BaseObjectIds) {
				o = ow.ParseAny(id);
				if (!o.Has(RevFlag.Uninteresting)) {
					throw new MissingObjectException(o, o.Type);
				}
			}
		}
	}
}
