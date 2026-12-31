/*
 * Copyright (C) 2009-2010, Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using Constants = NGit.Constants;
using RefUpdate = NGit.RefUpdate;
using ReflogEntry = NGit.ReflogEntry;

/// <summary>Updates any reference stored by <see cref="RefDirectory"/>.</summary>
public class RefDirectoryUpdate : RefUpdate {
	private readonly RefDirectory database;

	private bool shouldDeref;

	private LockFile @lock;

	private string lockedName;

	private bool lockedRefIsLoose;

	internal RefDirectoryUpdate(RefDirectory r, global::NGit.Ref @ref) : base(@ref) {
		database = r;
	}

	public override RefDirectory RefDatabase => database;

	protected internal override global::NGit.Repository Repository => database.Repository;

	protected internal override bool TryLock(bool deref) {
		shouldDeref = deref;
		global::NGit.Ref dst = Ref;
		if (deref) {
			dst = dst.Leaf;
		}
		string name = dst.Name;
		@lock = new LockFile(database.FileFor(name));
		lockedName = name;
		if (@lock.Lock()) {
			DoAfterLocking(name);
			dst = database.FindRef(name);
			lockedRefIsLoose = dst != null && dst.GetStorage().IsLoose;
			SetOldObjectId(dst != null ? dst.ObjectId : null);
			return true;
		}
		return false;
	}

	protected internal override void Unlock() {
		if (@lock != null) {
			bool abandoned = @lock.IsLocked && !lockedRefIsLoose;
			@lock.Unlock();
			@lock = null;
			if (abandoned) {
				// Nothing was committed, e.g. when deleting a ref that does
				// not exist or when the update was rejected. Remove the
				// parent directories created to hold the lock file.
				RefDirectory.DeleteEmptyParentDirs(database.FileFor(lockedName), RefDirectory.LevelsIn(lockedName) - 2);
			}
		}
	}

	protected internal override RefUpdate.Result DoUpdate(RefUpdate.Result status) {
		WriteConfig wc = database.Repository.GetConfig().Get<WriteConfig>(WriteConfig.KEY);
		@lock.SetFSync(wc.FSyncRefFiles);
		@lock.SetNeedStatInformation(true);
		@lock.Write(NewObjectId);
		string msg = RefLogMessage;
		if (msg != null) {
			if (IsRefLogIncludingResult) {
				string strResult = ToResultString(status);
				if (strResult != null) {
					if (msg.Length > 0) {
						msg = msg + ": " + strResult;
					}
					else {
						msg = strResult;
					}
				}
			}
			database.Log(IsForceRefLog, this, msg, shouldDeref);
		}
		if (!@lock.Commit()) {
			return RefUpdate.Result.LOCK_FAILURE;
		}
		database.Stored(this, @lock.CommitSnapshot);
		return status;
	}

	private string ToResultString(RefUpdate.Result status) {
		switch (status.Ordinal()) {
		case 4 /* FORCED */:
			return ReflogEntry.PREFIX_FORCED_UPDATE;
		case 5 /* FAST_FORWARD */:
			return ReflogEntry.PREFIX_FAST_FORWARD;
		case 3 /* NEW */:
			return ReflogEntry.PREFIX_CREATED;
		default:
			return null;
		}
	}

	protected internal override RefUpdate.Result DoDelete(RefUpdate.Result status) {
		if (Ref.GetStorage() != global::NGit.Ref.Storage.NEW) {
			database.Delete(this);
		}
		return status;
	}

	protected internal override RefUpdate.Result DoLink(string target) {
		WriteConfig wc = database.Repository.GetConfig().Get<WriteConfig>(WriteConfig.KEY);
		@lock.SetFSync(wc.FSyncRefFiles);
		@lock.SetNeedStatInformation(true);
		@lock.Write(Constants.Encode(RefDirectory.SYMREF + target + '\n'));
		string msg = RefLogMessage;
		if (msg != null) {
			database.Log(IsForceRefLog, this, msg, false);
		}
		if (!@lock.Commit()) {
			return RefUpdate.Result.LOCK_FAILURE;
		}
		database.StoredSymbolicRef(this, @lock.CommitSnapshot, target);
		if (Ref.GetStorage() == global::NGit.Ref.Storage.NEW) {
			return RefUpdate.Result.NEW;
		}
		return RefUpdate.Result.FORCED;
	}

	/// <summary>Do any actions needed immediately after a lock on the ref is acquired</summary>
	/// <param name="name">the name of the reference.</param>
	protected internal virtual void DoAfterLocking(string name) {
		// No actions by default
	}
}
