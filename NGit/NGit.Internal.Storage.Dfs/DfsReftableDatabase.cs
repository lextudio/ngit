/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using BatchRefUpdate = NGit.BatchRefUpdate;
using MergedReftable = NGit.Internal.Storage.Reftable.MergedReftable;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ReceiveCommand = NGit.Transport.ReceiveCommand;
using Ref = NGit.Ref;
using RefMap = NGit.Util.RefMap;
using ReflogReader = NGit.ReflogReader;
using ReftableConfig = NGit.Internal.Storage.Reftable.ReftableConfig;
using ReftableDatabase = NGit.Internal.Storage.Reftable.ReftableDatabase;
using ReftableReader = NGit.Internal.Storage.Reftable.ReftableReader;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * A {@link org.eclipse.jgit.internal.storage.dfs.DfsRefDatabase} that uses
 * reftable for storage.
 * <p>
 * A {@code DfsRefDatabase} instance is thread-safe.
 * <p>
 * Implementors may wish to use
 * {@link org.eclipse.jgit.internal.storage.dfs.DfsPackDescription#getMaxUpdateIndex()}
 * as the primary key identifier for a
 * {@link org.eclipse.jgit.internal.storage.pack.PackExt#REFTABLE} only pack
 * description, ensuring that when there are competing transactions one wins,
 * and one will fail.
 */
public class DfsReftableDatabase : DfsRefDatabase {
	internal readonly ReftableDatabase reftableDatabase;

	private DfsReader ctx;

	private DfsReftableStack stack;

	/*
	 * Initialize the reference database for a repository.
	 *
	 * @param repo
	 *            the repository this database instance manages references for.
	 */
	protected internal DfsReftableDatabase(DfsRepository repo) : base(repo) {
		reftableDatabase = new ReftableDatabase_1(this);
		stack = null;
	}

	public override bool HasVersioning() {
		return true;
	}

	public override bool PerformsAtomicTransactions() {
		return true;
	}

	public override BatchRefUpdate NewBatchUpdate() {
		DfsObjDatabase odb = GetRepository().GetObjectDatabase();
		return new DfsReftableBatchRefUpdate(this, odb);
	}

	/*
	 * Get configuration to write new reftables with.
	 *
	 * @return configuration to write new reftables with.
	 */
	public virtual ReftableConfig GetReftableConfig() {
		return new ReftableConfig(GetRepository());
	}

	/*
	 * Get the lock protecting this instance's state.
	 *
	 * @return the lock protecting this instance's state.
	 */
	protected internal virtual ReentrantLock GetLock() {
		return reftableDatabase.GetLock();
	}

	/*
	 * Whether to compact reftable instead of extending the stack depth.
	 *
	 * @return {@code true} if commit of a new small reftable should try to
	 *         replace a prior small reftable by performing a compaction,
	 *         instead of extending the stack depth.
	 */
	protected internal virtual bool CompactDuringCommit() {
		return true;
	}

	/*
	 * Obtain a handle to the stack of reftables. Must hold lock.
	 *
	 * @return (possibly cached) handle to the stack.
	 * @throws java.io.IOException
	 *             if tables cannot be opened.
	 */
	protected internal virtual DfsReftableStack Stack() {
		if (!GetLock().IsLocked()) {
			throw new System.InvalidOperationException("most hold lock to access stack");
			//$NON-NLS-1$
		}
		DfsObjDatabase odb = GetRepository().GetObjectDatabase();
		if (ctx == null) {
			ctx = odb.NewReader();
		}
		if (stack == null) {
			stack = DfsReftableStack.Open(ctx, Arrays.AsList<DfsReftable>(odb.GetReftables()));
		}
		return stack;
	}

	public override bool IsNameConflicting(string refName) {
		return reftableDatabase.IsNameConflicting(refName, new TreeSet<string>(), new HashSet<string>());
	}

	public override Ref ExactRef(string name) {
		return reftableDatabase.ExactRef(name);
	}

	public override Map<string, Ref> GetRefs(string prefix) {
		List<Ref> refs = reftableDatabase.GetRefsByPrefix(prefix);
		global::NGit.Util.RefList.Builder<Ref> builder = new global::NGit.Util.RefList.Builder<Ref>(refs.Size());
		foreach (Ref r in refs) {
			builder.Add(r);
		}
		return new RefMap(prefix, builder.ToRefList(), global::NGit.Util.RefList.EmptyList<Ref>(), global::NGit.Util.RefList.EmptyList<Ref>());
	}

	public override List<Ref> GetRefsByPrefix(string prefix) {
		return reftableDatabase.GetRefsByPrefix(prefix);
	}

	public override List<Ref> GetRefsByPrefixWithExclusions(string include, Set<string> excludes) {
		return reftableDatabase.GetRefsByPrefixWithExclusions(include, excludes);
	}

	public override ReflogReader GetReflogReader(Ref @ref) {
		return reftableDatabase.GetReflogReader(@ref.GetName());
	}

	public override Set<Ref> GetTipsWithSha1(ObjectId id) {
		if (!GetReftableConfig().IsIndexObjects()) {
			return base.GetTipsWithSha1(id);
		}
		return reftableDatabase.GetTipsWithSha1(id);
	}

	public override bool HasFastTipsWithSha1() {
		return reftableDatabase.HasFastTipsWithSha1();
	}

	public override Ref Peel(Ref @ref) {
		Ref oldLeaf = @ref.GetLeaf();
		if (oldLeaf.IsPeeled() || oldLeaf.GetObjectId() == null) {
			return @ref;
		}
		return DfsRefDatabase.Recreate(@ref, DoPeel(oldLeaf), HasVersioning());
	}

	internal override bool Exists() {
		DfsObjDatabase odb = GetRepository().GetObjectDatabase();
		return odb.GetReftables().Length > 0;
	}

	internal override void ClearCache() {
		ReentrantLock l = GetLock();
		l.Lock();
		try {
			if (ctx != null) {
				ctx.Close();
				ctx = null;
			}
			reftableDatabase.ClearCache();
			if (stack != null) {
				stack.Close();
				stack = null;
			}
		}
		finally {
			l.Unlock();
		}
	}

	protected internal override bool CompareAndPut(Ref oldRef, Ref newRef) {
		ReceiveCommand cmd = ReftableDatabase.ToCommand(oldRef, newRef);
		using (RevWalk rw = new RevWalk(GetRepository()))
		{
			rw.SetRetainBody(false);
			NewBatchUpdate().SetAllowNonFastForwards(true).AddCommand(cmd).Execute(rw, NullProgressMonitor.INSTANCE);
		}
		switch (cmd.GetResult().Ordinal()) {
		case 8 /* OK */:
			return true;
		case 6 /* REJECTED_OTHER_REASON */:
			throw new System.IO.IOException(cmd.GetMessage());
		case 7 /* LOCK_FAILURE */:
		default:
			return false;
		}
	}

	protected internal override bool CompareAndRemove(Ref oldRef) {
		return CompareAndPut(oldRef, null);
	}

	protected internal override DfsRefDatabase.RefCache ScanAllRefs() {
		throw new System.NotSupportedException();
	}

	internal override void Stored(Ref @ref) {
		// Unnecessary; DfsReftableBatchRefUpdate calls clearCache().
	}

	internal override void Removed(string refName) {
		// Unnecessary; DfsReftableBatchRefUpdate calls clearCache().
	}

	protected internal override void CachePeeledState(Ref oldLeaf, Ref newLeaf) {
		// Do not cache peeled state in reftable.
	}

	internal sealed class ReftableDatabase_1 : ReftableDatabase {
		internal ReftableDatabase_1(DfsReftableDatabase outer_) {
			this.outer_ = outer_;
		}

		public override MergedReftable OpenMergedReftable() {
			Lock l = this.outer_.GetLock();
			l.Lock();
			try {
				return new MergedReftable(outer_.Stack().Readers());
			}
			finally {
				l.Unlock();
			}
		}

		internal readonly DfsReftableDatabase outer_;
	}
}
