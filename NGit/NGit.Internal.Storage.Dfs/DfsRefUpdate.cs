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
using Ref = NGit.Ref;
using RefUpdate = NGit.RefUpdate;
using RevObject = NGit.Revwalk.RevObject;
using RevTag = NGit.Revwalk.RevTag;
using RevWalk = NGit.Revwalk.RevWalk;
using SymbolicRef = NGit.SymbolicRef;

internal sealed class DfsRefUpdate : RefUpdate {
	private readonly DfsRefDatabase refdb;

	private Ref dstRef;

	private RevWalk rw;

	internal DfsRefUpdate(DfsRefDatabase refdb, Ref @ref) : base(@ref) {
		this.refdb = refdb;
	}

	public override DfsRefDatabase GetRefDatabase() {
		return refdb;
	}

	protected internal override DfsRepository GetRepository() {
		return refdb.GetRepository();
	}

	protected internal override bool TryLock(bool deref) {
		dstRef = GetRef();
		if (deref) {
			dstRef = dstRef.GetLeaf();
		}
		if (dstRef.IsSymbolic()) {
			SetOldObjectId(null);
		}
		else {
			SetOldObjectId(dstRef.GetObjectId());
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
		RevObject obj = rw.ParseAny(GetNewObjectId());
		if (obj is RevTag) {
			newRef = new ObjectIdRef.PeeledTag(Ref.Storage.PACKED, dstRef.GetName(), GetNewObjectId(), rw.Peel(obj).Copy());
		}
		else {
			newRef = new ObjectIdRef.PeeledNonTag(Ref.Storage.PACKED, dstRef.GetName(), GetNewObjectId());
		}
		if (GetRefDatabase().CompareAndPut(dstRef, newRef)) {
			GetRefDatabase().Stored(newRef);
			return desiredResult;
		}
		return RefUpdate.Result.LOCK_FAILURE;
	}

	protected internal override RefUpdate.Result DoDelete(RefUpdate.Result desiredResult) {
		if (GetRefDatabase().CompareAndRemove(dstRef)) {
			GetRefDatabase().Removed(dstRef.GetName());
			return desiredResult;
		}
		return RefUpdate.Result.LOCK_FAILURE;
	}

	protected internal override RefUpdate.Result DoLink(string target) {
		SymbolicRef newRef = new SymbolicRef(dstRef.GetName(), new ObjectIdRef.Unpeeled(Ref.Storage.NEW, target, null));
		if (GetRefDatabase().CompareAndPut(dstRef, newRef)) {
			GetRefDatabase().Stored(newRef);
			if (dstRef.GetStorage() == Ref.Storage.NEW) {
				return RefUpdate.Result.NEW;
			}
			return RefUpdate.Result.FORCED;
		}
		return RefUpdate.Result.LOCK_FAILURE;
	}
}
