/*
 * Copyright (C) 2019, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Reftable;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using BatchRefUpdate = NGit.BatchRefUpdate;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using PersonIdent = NGit.PersonIdent;
using ProgressMonitor = NGit.ProgressMonitor;
using ReceiveCommand = NGit.Transport.ReceiveCommand;
using Ref = NGit.Ref;
using ReflogEntry = NGit.ReflogEntry;
using Repository = NGit.Repository;
using RevObject = NGit.Revwalk.RevObject;
using RevTag = NGit.Revwalk.RevTag;
using RevWalk = NGit.Revwalk.RevWalk;
using SymbolicRef = NGit.SymbolicRef;

/// <summary><see cref="BatchRefUpdate"/> for Reftable based RefDatabase.</summary>
public abstract class ReftableBatchRefUpdate : BatchRefUpdate {
	private readonly Lock @lock;

	private readonly ReftableDatabase refDb;

	private readonly Repository repository;

	/// <summary>Initialize.</summary>
	/// <param name="refDb">The RefDatabase</param>
	/// <param name="reftableDb">The ReftableDatabase</param>
	/// <param name="lock">A lock protecting the refdatabase's state</param>
	/// <param name="repository">The repository on which this update will run</param>
	protected internal ReftableBatchRefUpdate(global::NGit.RefDatabase refDb, ReftableDatabase reftableDb, Lock @lock, Repository repository) : base(refDb) {
		this.refDb = reftableDb;
		this.@lock = @lock;
		this.repository = repository;
	}

	public override void Execute(RevWalk rw, ProgressMonitor pm, List<string> options) {
		List<ReceiveCommand> pending = Pending;
		if (pending.IsEmpty()) {
			return;
		}
		if (options != null) {
			SetPushOptions(options);
		}
		try {
			if (!CheckObjectExistence(rw, pending)) {
				return;
			}
			// if we are here, checkObjectExistence might have flagged some problems
			// but the transaction is not atomic, so we should proceed with the other
			// pending commands.
			pending = Pending;
			if (!CheckNonFastForwards(rw, pending)) {
				return;
			}
			pending = Pending;
			@lock.Lock();
			try {
				if (!CheckExpected(pending)) {
					return;
				}
				pending = Pending;
				if (!CheckConflicting(pending)) {
					return;
				}
				pending = Pending;
				if (!BlockUntilTimestamps(BatchRefUpdate.MAX_WAIT)) {
					return;
				}
				List<Ref> newRefs = ToNewRefs(rw, pending);
				ApplyUpdates(newRefs, pending);
				foreach (ReceiveCommand cmd in pending) {
					if (cmd.GetResult() == ReceiveCommand.Result.NOT_ATTEMPTED) {
						// XXX this is a bug in DFS ?
						cmd.SetResult(ReceiveCommand.Result.OK);
					}
				}
			}
			finally {
				@lock.Unlock();
			}
		}
		catch (System.IO.IOException e) {
			pending.Get(0).SetResult(ReceiveCommand.Result.LOCK_FAILURE, "io error");
			//$NON-NLS-1$
			ReceiveCommand.Abort(pending);
		}
	}

	/// <summary>Implements the storage-specific part of the update.</summary>
	/// <param name="newRefs">the new refs to create</param>
	/// <param name="pending">the pending receive commands to be executed</param>
	/// <exception cref="System.IO.IOException">if any of the writes fail.</exception>
	protected internal abstract void ApplyUpdates(List<Ref> newRefs, List<ReceiveCommand> pending);

	private List<ReceiveCommand> Pending => ReceiveCommand.Filter(Commands, ReceiveCommand.Result.NOT_ATTEMPTED);

	private bool CheckObjectExistence(RevWalk rw, List<ReceiveCommand> pending) {
		foreach (ReceiveCommand cmd in pending) {
			try {
				if (!cmd.NewId.Equals(ObjectId.ZeroId())) {
					rw.ParseAny(cmd.NewId);
				}
			}
			catch (MissingObjectException e) {
				// ReceiveCommand#setResult(Result) converts REJECTED to
				// REJECTED_NONFASTFORWARD, even though that result is also
				// used for a missing object. Eagerly handle this case so we
				// can set the right result.
				cmd.SetResult(ReceiveCommand.Result.REJECTED_MISSING_OBJECT);
				if (IsAtomic) {
					ReceiveCommand.Abort(pending);
					return false;
				}
			}
		}
		return true;
	}

	private bool CheckNonFastForwards(RevWalk rw, List<ReceiveCommand> pending) {
		if (IsAllowNonFastForwards) {
			return true;
		}
		foreach (ReceiveCommand cmd in pending) {
			cmd.UpdateType(rw);
			if (cmd.GetType() == ReceiveCommand.Type.UPDATE_NONFASTFORWARD) {
				cmd.SetResult(ReceiveCommand.Result.REJECTED_NONFASTFORWARD);
				if (IsAtomic) {
					ReceiveCommand.Abort(pending);
					return false;
				}
			}
		}
		return true;
	}

	private bool CheckConflicting(List<ReceiveCommand> pending) {
		TreeSet<string> added = new TreeSet<string>();
		Set<string> deleted = pending.Stream().Filter(new PredicateLambda<ReceiveCommand>((cmd) => cmd.GetType() == ReceiveCommand.Type.DELETE)).Map<string>(new FunctionLambda<ReceiveCommand, string>((c) => c.RefName)).Collect<Set<string>, object>(Collectors.ToSet<string>());
		bool ok = true;
		foreach (ReceiveCommand cmd in pending) {
			if (cmd.GetType() == ReceiveCommand.Type.DELETE) {
				continue;
			}
			string name = cmd.RefName;
			if (refDb.IsNameConflicting(name, added, deleted)) {
				if (IsAtomic) {
					cmd.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, JGitText.Get().transactionAborted);
				}
				else {
					cmd.SetResult(ReceiveCommand.Result.LOCK_FAILURE);
				}
				ok = false;
			}
			added.Add(name);
		}
		if (IsAtomic) {
			if (!ok) {
				pending.Stream().Filter(new PredicateLambda<ReceiveCommand>((cmd) => cmd.GetResult() == ReceiveCommand.Result.NOT_ATTEMPTED)).ForEach(new ConsumerLambda<ReceiveCommand>((cmd) => cmd.SetResult(ReceiveCommand.Result.LOCK_FAILURE)));
			}
			return ok;
		}
		foreach (ReceiveCommand cmd in pending) {
			if (cmd.GetResult() == ReceiveCommand.Result.NOT_ATTEMPTED) {
				return true;
			}
		}
		return false;
	}

	private bool CheckExpected(List<ReceiveCommand> pending) {
		foreach (ReceiveCommand cmd in pending) {
			if (!MatchOld(cmd, refDb.ExactRef(cmd.RefName))) {
				cmd.SetResult(ReceiveCommand.Result.LOCK_FAILURE);
				if (IsAtomic) {
					ReceiveCommand.Abort(pending);
					return false;
				}
			}
		}
		return true;
	}

	private static bool MatchOld(ReceiveCommand cmd, Ref @ref) {
		if (@ref == null) {
			return AnyObjectId.IsEqual(ObjectId.ZeroId(), cmd.OldId) && cmd.OldSymref == null;
		}
		else if (@ref.IsSymbolic) {
			return @ref.Target.Name.Equals(cmd.OldSymref);
		}
		ObjectId id = @ref.ObjectId;
		if (id == null) {
			id = ObjectId.ZeroId();
		}
		return cmd.OldId.Equals(id);
	}

	/// <summary>Writes the refs to the writer, and calls finish.</summary>
	/// <param name="writer">the writer on which we should write.</param>
	/// <param name="newRefs">the ref data to write..</param>
	/// <param name="pending">the log data to write.</param>
	/// <exception cref="System.IO.IOException">in case of problems.</exception>
	protected internal virtual void Write(ReftableWriter writer, List<Ref> newRefs, List<ReceiveCommand> pending) {
		long updateIndex = refDb.NextUpdateIndex();
		writer.SetMinUpdateIndex(updateIndex).SetMaxUpdateIndex(updateIndex).Begin().SortAndWriteRefs(newRefs);
		if (!IsRefLogDisabled()) {
			WriteLog(writer, updateIndex, pending);
		}
	}

	private void WriteLog(ReftableWriter writer, long updateIndex, List<ReceiveCommand> pending) {
		Map<string, ReceiveCommand> cmds = new HashMap<string, ReceiveCommand>();
		List<string> byName = new ArrayList<string>(pending.Size());
		foreach (ReceiveCommand cmd in pending) {
			cmds.Put(cmd.RefName, cmd);
			byName.Add(cmd.RefName);
		}
		Collections.Sort<string>(byName);
		PersonIdent ident = RefLogIdent;
		if (ident == null) {
			ident = new PersonIdent(repository);
		}
		foreach (string name in byName) {
			ReceiveCommand cmd = cmds.Get(name);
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
			writer.WriteLog(name, updateIndex, ident, cmd.OldId, cmd.NewId, msg);
		}
	}

	private string ToResultString(ReceiveCommand cmd) {
		switch (cmd.GetType().Ordinal()) {
		case 0 /* CREATE */:
			return ReflogEntry.PREFIX_CREATED;
		case 1 /* UPDATE */:
			// Match the behavior of a single RefUpdate. In that case, setting
			// the force bit completely bypasses the potentially expensive
			// isMergedInto check, by design, so the reflog message may be
			// inaccurate.
			//
			// Similarly, this class bypasses the isMergedInto checks when the
			// force bit is set, meaning we can't actually distinguish between
			// UPDATE and UPDATE_NONFASTFORWARD when isAllowNonFastForwards()
			// returns true.
			return IsAllowNonFastForwards ? ReflogEntry.PREFIX_FORCED_UPDATE : ReflogEntry.PREFIX_FAST_FORWARD;
		case 2 /* UPDATE_NONFASTFORWARD */:
			return ReflogEntry.PREFIX_FORCED_UPDATE;
		default:
			return null;
		}
	}

	// Extracts and peels the refs out of the ReceiveCommands
	private static List<Ref> ToNewRefs(RevWalk rw, List<ReceiveCommand> pending) {
		List<Ref> refs = new ArrayList<Ref>(pending.Size());
		foreach (ReceiveCommand cmd in pending) {
			if (cmd.GetResult() != ReceiveCommand.Result.NOT_ATTEMPTED) {
				continue;
			}
			string name = cmd.RefName;
			ObjectId newId = cmd.NewId;
			string newSymref = cmd.NewSymref;
			if (AnyObjectId.IsEqual(ObjectId.ZeroId(), newId) && newSymref == null) {
				refs.Add(new ObjectIdRef.Unpeeled(Ref.Storage.NEW, name, null));
				continue;
			}
			else if (newSymref != null) {
				refs.Add(new SymbolicRef(name, new ObjectIdRef.Unpeeled(Ref.Storage.NEW, newSymref, null)));
				continue;
			}
			RevObject obj = rw.ParseAny(newId);
			RevObject peel = null;
			if (obj is RevTag) {
				peel = rw.Peel(obj);
			}
			if (peel != null) {
				refs.Add(new ObjectIdRef.PeeledTag(Ref.Storage.PACKED, name, newId, peel.Copy()));
			}
			else {
				refs.Add(new ObjectIdRef.PeeledNonTag(Ref.Storage.PACKED, name, newId));
			}
		}
		return refs;
	}
}
