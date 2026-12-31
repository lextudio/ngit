/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using BatchRefUpdate = NGit.BatchRefUpdate;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using IReflogEntry = NGit.IReflogEntry;
using JGitText = NGit.Internal.JGitText;
using LockFailedException = NGit.Errors.LockFailedException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using PersonIdent = NGit.PersonIdent;
using ReceiveCommand = NGit.Transport.ReceiveCommand;
using RevObject = NGit.Revwalk.RevObject;
using RevTag = NGit.Revwalk.RevTag;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>
/// Implementation of <see cref="BatchRefUpdate"/> that uses the <c>packed-refs</c>
/// file to support atomically updating multiple refs.
/// </summary>
/// <remarks>
/// <para>
/// The algorithm is designed to be compatible with traditional single ref
/// updates operating on single refs only. Regardless of success or failure, the
/// results are atomic: from the perspective of any reader, either all updates in
/// the batch will be visible, or none will. In the case of process failure
/// during any of the following steps, removal of stale lock files is always
/// safe, and will never result in an inconsistent state, although the update may
/// or may not have been applied.
/// </para><para>
/// The algorithm is:
/// </para><list type="number">
/// <item><description>If not cloning and a delete is involved or looseRefs will not be locked, pack
/// loose refs involved in the transaction using the normal pack-refs operation. This
/// ensures that creating lock files in the* following step succeeds even if a batch
/// contains  both a delete of <c>refs/x</c> (loose) and a create of <c>refs/x/y</c>.
/// In the case of not locking loose refs, it ensures that loose refs will be repacked
/// since the repack below will get skipped in those cases.</description></item>
/// <item><description>If not cloning and refs should be locked, create locks for all loose refs
/// involved in the transaction, even if they are not currently loose.</description></item>
/// <item><description>If not cloning and refs should be locked, pack loose refs again, this time
/// while holding all lock files (see <c>RefDirectory.pack(Map)</c>), without
/// deleting them afterwards. This covers a potential race where new loose refs were
/// created after the initial packing step. If no new loose refs were created during
/// this race, this step does not modify any files on disk. Keep the merged state in
/// memory.</description></item>
/// <item><description>Update the in-memory packed refs with the commands in the batch, possibly
/// failing the whole batch if any old ref values do not match.</description></item>
/// <item><description>If the update succeeds, lock <c>packed-refs</c> and commit by atomically
/// renaming the lock file.</description></item>
/// <item><description>Delete loose ref lock files.</description></item>
/// </list>
///
/// Because the packed-refs file format is a sorted list, this algorithm is
/// linear in the total number of refs, regardless of the batch size. This can be
/// a significant slowdown on repositories with large numbers of refs; callers
/// that prefer speed over atomicity should use <c>setAtomic(false)</c>. As an
/// optimization, an update containing a single ref update does not use the
/// packed-refs protocol.
/// </remarks>
public class PackedBatchRefUpdate : BatchRefUpdate {
	private RefDirectory refdb;

	private bool shouldLockLooseRefs;

	internal PackedBatchRefUpdate(RefDirectory refdb) : this(refdb, true) {
	}

	internal PackedBatchRefUpdate(RefDirectory refdb, bool shouldLockLooseRefs) : base(refdb) {
		this.refdb = refdb;
		this.shouldLockLooseRefs = shouldLockLooseRefs;
	}

	public override void Execute(RevWalk walk, IProgressMonitor monitor, List<string> options) {
		if (!IsAtomic) {
			// Use default one-by-one implementation.
			base.Execute(walk, monitor, options);
			return;
		}
		List<ReceiveCommand> pending = ReceiveCommand.Filter(Commands, ReceiveCommand.Result.NotAttempted);
		if (pending.IsEmpty()) {
			return;
		}
		if (pending.Size() == 1) {
			// Single-ref updates are always atomic, no need for packed-refs.
			base.Execute(walk, monitor, options);
			return;
		}
		if (ContainsSymrefs(pending)) {
			// packed-refs file cannot store symrefs
			Reject(pending.Get(0), ReceiveCommand.Result.RejectedOtherReason, JGitText.Get().atomicSymRefNotSupported, pending);
			return;
		}
		// Required implementation details copied from super.execute.
		if (!BlockUntilTimestamps(BatchRefUpdate.MaxWait)) {
			return;
		}
		if (options != null) {
			SetPushOptions(options);
		}
		// End required implementation details.
		// Check for conflicting names before attempting to acquire locks, since
		// lockfile creation may fail on file/directory conflicts.
		if (!CheckConflictingNames(pending)) {
			return;
		}
		if (!CheckObjectExistence(walk, pending)) {
			return;
		}
		if (!CheckNonFastForwards(walk, pending)) {
			return;
		}
		refdb.inProcessPackedRefsLock.Lock();
		try {
			Map<string, LockFile> locks = null;
			try {
				// During clone repacking isn't needed since no loose refs exist yet.
				// This also helps to avoid problems with refs only differing
				// in case on a case insensitive filesystem (bug 528497)
				if (!refdb.IsInClone()) {
					if (HasDelete(pending) || !shouldLockLooseRefs) {
						// Pack refs normally, so we can create lock files in the case where
						// refs/x might be deleted and refs/x/y created in this batch. This
						// check could be improved to be more precise, if it becomes desirable
						// to skip this also for deletes which don't meet the condition above.
						refdb.Pack(pending.Stream().Map<string>(new FunctionLambda<ReceiveCommand, string>((a0_) => a0_.RefName)).Collect<List<string>, object>(Collectors.ToList<string>()));
					}
					if (shouldLockLooseRefs) {
						locks = LockLooseRefs(pending);
						if (locks == null) {
							return;
						}
						refdb.Pack(locks);
					}
				}
				LockFile packedRefsLock = refdb.LockPackedRefsOrThrow();
				try {
					RefDirectory.PackedRefList oldPackedList = refdb.GetLockedPackedRefs(packedRefsLock);
					global::NGit.Util.RefList<IRef> newRefs = ApplyUpdates(walk, oldPackedList, pending);
					if (newRefs == null) {
						return;
					}
					refdb.CommitPackedRefs(packedRefsLock, newRefs, oldPackedList, true, oldPackedList.Traits());
				}
				finally {
					// This will be no-op if commitPackedRefs is successful
					// as it will remove the lock file (by renaming over
					// real file).
					packedRefsLock.Unlock();
				}
			}
			catch (LockFailedException e) {
				LockFailure(pending.Get(0), pending);
				return;
			}
			finally {
				UnlockAll(locks);
			}
		}
		finally {
			refdb.inProcessPackedRefsLock.Unlock();
		}
		refdb.FireRefsChanged();
		pending.ForEach(new ConsumerLambda<ReceiveCommand>((c) => c.SetResult(ReceiveCommand.Result.Ok)));
		WriteReflog(pending);
	}

	private static bool ContainsSymrefs(List<ReceiveCommand> commands) {
		foreach (ReceiveCommand cmd in commands) {
			if (cmd.OldSymref != null || cmd.NewSymref != null) {
				return true;
			}
		}
		return false;
	}

	private bool CheckConflictingNames(List<ReceiveCommand> commands) {
		Set<string> takenNames = new HashSet<string>();
		Set<string> takenPrefixes = new HashSet<string>();
		Set<string> deletes = new HashSet<string>();
		foreach (ReceiveCommand cmd in commands) {
			if (cmd.GetType() != ReceiveCommand.Type.Delete) {
				takenNames.Add(cmd.RefName);
				BatchRefUpdate.AddPrefixesTo(cmd.RefName, takenPrefixes);
			}
			else {
				deletes.Add(cmd.RefName);
			}
		}
		Set<string> initialRefs = refdb.GetRefs(global::NGit.RefDatabase.All).KeySet();
		foreach (string name in initialRefs) {
			if (!deletes.Contains(name)) {
				takenNames.Add(name);
				BatchRefUpdate.AddPrefixesTo(name, takenPrefixes);
			}
		}
		foreach (ReceiveCommand cmd in commands) {
			if (cmd.GetType() != ReceiveCommand.Type.Delete && takenPrefixes.Contains(cmd.RefName)) {
				// This ref is a prefix of some other ref. This check doesn't apply when
				// this command is a delete, because if the ref is deleted nobody will
				// ever be creating a loose ref with that name.
				LockFailure(cmd, commands);
				return false;
			}
			foreach (string prefix in BatchRefUpdate.GetPrefixes(cmd.RefName)) {
				if (takenNames.Contains(prefix)) {
					// A prefix of this ref is already a refname. This check does apply
					// when this command is a delete, because we would need to create the
					// refname as a directory in order to create a lockfile for the
					// to-be-deleted ref.
					LockFailure(cmd, commands);
					return false;
				}
			}
		}
		return true;
	}

	private bool CheckObjectExistence(RevWalk walk, List<ReceiveCommand> commands) {
		foreach (ReceiveCommand cmd in commands) {
			try {
				if (!cmd.NewId.Equals(ObjectId.ZeroId())) {
					walk.ParseAny(cmd.NewId);
				}
			}
			catch (MissingObjectException e) {
				// ReceiveCommand#setResult(Result) converts REJECTED to
				// REJECTED_NONFASTFORWARD, even though that result is also used for a
				// missing object. Eagerly handle this case so we can set the right
				// result.
				Reject(cmd, ReceiveCommand.Result.RejectedMissingObject, commands);
				return false;
			}
		}
		return true;
	}

	private bool CheckNonFastForwards(RevWalk walk, List<ReceiveCommand> commands) {
		if (IsAllowNonFastForwards) {
			return true;
		}
		foreach (ReceiveCommand cmd in commands) {
			cmd.UpdateType(walk);
			if (cmd.GetType() == ReceiveCommand.Type.UpdateNonfastforward) {
				Reject(cmd, ReceiveCommand.Result.RejectedNonfastforward, commands);
				return false;
			}
		}
		return true;
	}

	/// <summary>Lock loose refs corresponding to a list of commands.</summary>
	/// <param name="commands">commands that we intend to execute.</param>
	/// <returns>
	/// map of ref name in the input commands to lock file. Always contains
	///         one entry for each ref in the input list. All locks are acquired
	///         before returning. If any lock was not able to be acquired: the
	///         return value is null; no locks are held; and all commands that were
	///         pending are set to fail with <c>LOCK_FAILURE</c>.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// an error occurred other than a failure to acquire; no locks are
	///             held if this exception is thrown.
	/// </exception>
	private Map<string, LockFile> LockLooseRefs(List<ReceiveCommand> commands) {
		ReceiveCommand failed = null;
		Map<string, LockFile> locks = new HashMap<string, LockFile>();
		try {
			foreach (int ms in refdb.RetrySleepMs) {
				failed = null;
				// Release all locks before trying again, to prevent deadlock.
				UnlockAll(locks);
				locks.Clear();
				RefDirectory.Sleep(ms);
				foreach (ReceiveCommand c in commands) {
					string name = c.RefName;
					LockFile @lock = new LockFile(refdb.FileFor(name));
					if (locks.Put(name, @lock) != null) {
						throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().duplicateRef, name));
					}
					if (!@lock.Lock()) {
						failed = c;
						goto RETRY_continue;
					}
				}
				Map<string, LockFile> result = locks;
				locks = null;
				return result;
				RETRY_continue: ;
			}
		}
		finally {
			UnlockAll(locks);
		}
		LockFailure(failed != null ? failed : commands.Get(0), commands);
		return null;
	}

	private static global::NGit.Util.RefList<IRef> ApplyUpdates(RevWalk walk, global::NGit.Util.RefList<IRef> refs, List<ReceiveCommand> commands) {
		// Construct a new RefList by merging the old list with the updates.
		// This assumes that each ref occurs at most once as a ReceiveCommand.
		Collections.Sort<ReceiveCommand>(commands, Comparator.Comparing<ReceiveCommand, string>(new FunctionLambda<ReceiveCommand, string>((a0_) => a0_.RefName)));
		int delta = 0;
		foreach (ReceiveCommand c in commands) {
			switch (c.GetType().Ordinal()) {
			case 3 /* DELETE */:
				delta--;
				break;
			case 0 /* CREATE */:
				delta++;
				break;
			default:
				break;
			}
		}
		global::NGit.Util.RefList.Builder<IRef> b = new global::NGit.Util.RefList.Builder<IRef>(refs.Size() + delta);
		int refIdx = 0;
		int cmdIdx = 0;
		while (refIdx < refs.Size() || cmdIdx < commands.Size()) {
			IRef @ref = (refIdx < refs.Size()) ? refs.Get(refIdx) : null;
			ReceiveCommand cmd = (cmdIdx < commands.Size()) ? commands.Get(cmdIdx) : null;
			int cmp = 0;
			if (@ref != null && cmd != null) {
				cmp = @ref.Name.CompareToOrdinal(cmd.RefName);
			}
			else if (@ref == null) {
				cmp = 1;
			}
			else if (cmd == null) {
				cmp = -1;
			}
			if (cmp < 0) {
				b.Add(@ref);
				refIdx++;
			}
			else if (cmp > 0) {
				System.Diagnostics.Debug.Assert(cmd != null);
				if (cmd.GetType() != ReceiveCommand.Type.Create) {
					LockFailure(cmd, commands);
					return null;
				}
				b.Add(PeeledRef(walk, cmd));
				cmdIdx++;
			}
			else {
				System.Diagnostics.Debug.Assert(cmd != null);
				System.Diagnostics.Debug.Assert(@ref != null);
				if (!cmd.OldId.Equals(@ref.ObjectId)) {
					LockFailure(cmd, commands);
					return null;
				}
				if (cmd.GetType() != ReceiveCommand.Type.Delete) {
					b.Add(PeeledRef(walk, cmd));
				}
				cmdIdx++;
				refIdx++;
			}
		}
		return b.ToRefList();
	}

	private void WriteReflog(List<ReceiveCommand> commands) {
		PersonIdent ident = RefLogIdent;
		if (ident == null) {
			ident = new PersonIdent(refdb.Repository);
		}
		foreach (ReceiveCommand cmd in commands) {
			// Assume any pending commands have already been executed atomically.
			if (cmd.GetResult() != ReceiveCommand.Result.Ok) {
				continue;
			}
			string name = cmd.RefName;
			if (cmd.GetType() == ReceiveCommand.Type.Delete) {
				try {
					RefDirectory.Delete(refdb.LogFor(name), RefDirectory.LevelsIn(name));
				}
				catch (System.IO.IOException e) {
					// Ignore failures, see below.
				}
				continue;
			}
			if (IsRefLogDisabled(cmd)) {
				continue;
			}
			string msg = GetRefLogMessage(cmd);
			if (IsRefLogIncludingResult(cmd)) {
				string strResult = ToResultString(cmd);
				if (strResult != null) {
					msg = msg.IsEmpty() ? strResult : msg + ": " + strResult;
					//$NON-NLS-1$
				}
			}
			try {
				(new ReflogWriter(refdb, IsForceRefLog(cmd))).Log(name, cmd.OldId, cmd.NewId, ident, msg);
			}
			catch (System.IO.IOException e) {
				// Ignore failures, but continue attempting to write more reflogs.
				//
				// In this storage format, it is impossible to atomically write the
				// reflog with the ref updates, so we have to choose between:
				// a. Propagating this exception and claiming failure, even though the
				//    actual ref updates succeeded.
				// b. Ignoring failures writing the reflog, so we claim success if and
				//    only if the ref updates succeeded.
				// We choose (b) in order to surprise callers the least.
				//
				// Possible future improvements:
				// * Log a warning to a logger.
				// * Retry a fixed number of times in case the error was transient.
			}
		}
	}

	private string ToResultString(ReceiveCommand cmd) {
		switch (cmd.GetType().Ordinal()) {
		case 0 /* CREATE */:
			return IReflogEntry.PrefixCreated;
		case 1 /* UPDATE */:
			// Match the behavior of a single RefUpdate. In that case, setting the
			// force bit completely bypasses the potentially expensive isMergedInto
			// check, by design, so the reflog message may be inaccurate.
			//
			// Similarly, this class bypasses the isMergedInto checks when the force
			// bit is set, meaning we can't actually distinguish between UPDATE and
			// UPDATE_NONFASTFORWARD when isAllowNonFastForwards() returns true.
			return IsAllowNonFastForwards ? IReflogEntry.PrefixForcedUpdate : IReflogEntry.PrefixFastForward;
		case 2 /* UPDATE_NONFASTFORWARD */:
			return IReflogEntry.PrefixForcedUpdate;
		default:
			return null;
		}
	}

	private static IRef PeeledRef(RevWalk walk, ReceiveCommand cmd) {
		ObjectId newId = cmd.NewId.Copy();
		RevObject obj = walk.ParseAny(newId);
		if (obj is RevTag) {
			return new ObjectIdRef.PeeledTag(IRef.Storage.Packed, cmd.RefName, newId, walk.Peel(obj).Copy());
		}
		return new ObjectIdRef.PeeledNonTag(IRef.Storage.Packed, cmd.RefName, newId);
	}

	private void UnlockAll(Map<string, LockFile> locks) {
		if (locks != null) {
			locks.Values().ForEach(new ConsumerLambda<LockFile>((a0_) => a0_.Unlock()));
			// Locking may have created the refs' parent directories to hold
			// the lock files; remove them again if they are empty after
			// unlocking.
			refdb.DeleteEmptyParentDirs(locks.KeySet());
		}
	}

	private static void LockFailure(ReceiveCommand cmd, List<ReceiveCommand> commands) {
		Reject(cmd, ReceiveCommand.Result.LockFailure, commands);
	}

	private static void Reject(ReceiveCommand cmd, ReceiveCommand.Result result, List<ReceiveCommand> commands) {
		Reject(cmd, result, null, commands);
	}

	private static void Reject(ReceiveCommand cmd, ReceiveCommand.Result result, string why, List<ReceiveCommand> commands) {
		cmd.SetResult(result, why);
		foreach (ReceiveCommand c2 in commands) {
			if (c2.GetResult() == ReceiveCommand.Result.Ok) {
				// Undo OK status so ReceiveCommand#abort aborts it. Assumes this method
				// is always called before committing any updates to disk.
				c2.SetResult(ReceiveCommand.Result.NotAttempted);
			}
		}
		ReceiveCommand.Abort(commands);
	}

	private static bool HasDelete(List<ReceiveCommand> commands) {
		return commands.Stream().AnyMatch(new PredicateLambda<ReceiveCommand>((c) => c.GetType() == ReceiveCommand.Type.Delete));
	}
}
