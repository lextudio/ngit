/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using ObjectIdRef = NGit.ObjectIdRef;
using RefUpdate = NGit.RefUpdate;
using RevObject = NGit.Revwalk.RevObject;
using RevTag = NGit.Revwalk.RevTag;
using RevWalk = NGit.Revwalk.RevWalk;
using SymbolicRef = NGit.SymbolicRef;

internal sealed class DfsRefUpdate : RefUpdate {
	private readonly DfsRefDatabase refdb;

	private global::NGit.Ref dstRef;

	private RevWalk rw;

	internal DfsRefUpdate(DfsRefDatabase refdb, global::NGit.Ref @ref) : base(@ref) {
		this.refdb = refdb;
	}

	public override DfsRefDatabase RefDatabase => refdb;

	protected internal override DfsRepository Repository => refdb.Repository;

	protected internal override bool TryLock(bool deref) {
		dstRef = Ref;
		if (deref) {
			dstRef = dstRef.Leaf;
		}
		if (dstRef.IsSymbolic) {
			SetOldObjectId(null);
		}
		else {
			SetOldObjectId(dstRef.ObjectId);
		}
		return true;
	}

	protected internal override void Unlock() {
		// No state is held while "locked".
	}

	public override RefUpdate.Result Update(RevWalk walk) {
		try {
			rw = walk;
			return base.Update(walk);
		}
		finally {
			rw = null;
		}
	}

	protected internal override RefUpdate.Result DoUpdate(RefUpdate.Result desiredResult) {
		ObjectIdRef newRef;
		RevObject obj = rw.ParseAny(NewObjectId);
		if (obj is RevTag) {
			newRef = new ObjectIdRef.PeeledTag(global::NGit.Ref.Storage.PACKED, dstRef.Name, NewObjectId, rw.Peel(obj).Copy());
		}
		else {
			newRef = new ObjectIdRef.PeeledNonTag(global::NGit.Ref.Storage.PACKED, dstRef.Name, NewObjectId);
		}
		if (RefDatabase.CompareAndPut(dstRef, newRef)) {
			RefDatabase.Stored(newRef);
			return desiredResult;
		}
		return RefUpdate.Result.LOCK_FAILURE;
	}

	protected internal override RefUpdate.Result DoDelete(RefUpdate.Result desiredResult) {
		if (RefDatabase.CompareAndRemove(dstRef)) {
			RefDatabase.Removed(dstRef.Name);
			return desiredResult;
		}
		return RefUpdate.Result.LOCK_FAILURE;
	}

	protected internal override RefUpdate.Result DoLink(string target) {
		SymbolicRef newRef = new SymbolicRef(dstRef.Name, new ObjectIdRef.Unpeeled(global::NGit.Ref.Storage.NEW, target, null));
		if (RefDatabase.CompareAndPut(dstRef, newRef)) {
			RefDatabase.Stored(newRef);
			if (dstRef.GetStorage() == global::NGit.Ref.Storage.NEW) {
				return RefUpdate.Result.NEW;
			}
			return RefUpdate.Result.FORCED;
		}
		return RefUpdate.Result.LOCK_FAILURE;
	}
}
