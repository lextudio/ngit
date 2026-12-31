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
using IRef = NGit.IRef;
using IReflogReader = NGit.IReflogReader;
using MergedReftable = NGit.Internal.Storage.Reftable.MergedReftable;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using ReceiveCommand = NGit.Transport.ReceiveCommand;
using RefMap = NGit.Util.RefMap;
using ReftableDatabase = NGit.Internal.Storage.Reftable.ReftableDatabase;
using ReftableReader = NGit.Internal.Storage.Reftable.ReftableReader;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>
/// A <see cref="DfsRefDatabase"/> that uses
/// reftable for storage.
/// </summary>
/// <remarks>
/// <para>
/// A <c>DfsRefDatabase</c> instance is thread-safe.
/// </para><para>
/// Implementors may wish to use
/// <see cref="DfsPackDescription.MaxUpdateIndex"/>
/// as the primary key identifier for a
/// <see cref="PackExt.Reftable"/> only pack
/// description, ensuring that when there are competing transactions one wins,
/// and one will fail.</para>
/// </remarks>
public class DfsReftableDatabase : DfsRefDatabase {
	internal readonly ReftableDatabase reftableDatabase;

	private DfsReader ctx;

	private DfsReftableStack stack;

	/// <summary>Initialize the reference database for a repository.</summary>
	/// <param name="repo">the repository this database instance manages references for.</param>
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
		DfsObjDatabase odb = Repository.ObjectDatabase;
		return new DfsReftableBatchRefUpdate(this, odb);
	}

	/// <summary>Get configuration to write new reftables with.</summary>
	/// <value>configuration to write new reftables with.</value>
	public virtual global::NGit.Internal.Storage.Reftable.ReftableConfig ReftableConfig => new global::NGit.Internal.Storage.Reftable.ReftableConfig(Repository);

	/// <summary>Get the lock protecting this instance's state.</summary>
	/// <value>the lock protecting this instance's state.</value>
	protected internal virtual ReentrantLock Lock => reftableDatabase.Lock;

	/// <summary>Whether to compact reftable instead of extending the stack depth.</summary>
	/// <returns>
	/// <c>true</c> if commit of a new small reftable should try to
	///         replace a prior small reftable by performing a compaction,
	///         instead of extending the stack depth.
	/// </returns>
	protected internal virtual bool CompactDuringCommit() {
		return true;
	}

	/// <summary>Obtain a handle to the stack of reftables. Must hold lock.</summary>
	/// <returns>(possibly cached) handle to the stack.</returns>
	/// <exception cref="System.IO.IOException">if tables cannot be opened.</exception>
	protected internal virtual DfsReftableStack Stack() {
		if (!Lock.IsLocked()) {
			throw new System.InvalidOperationException("most hold lock to access stack");
			//$NON-NLS-1$
		}
		DfsObjDatabase odb = Repository.ObjectDatabase;
		if (ctx == null) {
			ctx = odb.NewReader();
		}
		if (stack == null) {
			stack = DfsReftableStack.Open(ctx, Arrays.AsList<DfsReftable>(odb.Reftables));
		}
		return stack;
	}

	public override bool IsNameConflicting(string refName) {
		return reftableDatabase.IsNameConflicting(refName, new TreeSet<string>(), new HashSet<string>());
	}

	public override IRef ExactRef(string name) {
		return reftableDatabase.ExactRef(name);
	}

	public override Map<string, IRef> GetRefs(string prefix) {
		List<IRef> refs = reftableDatabase.GetRefsByPrefix(prefix);
		global::NGit.Util.RefList.Builder<IRef> builder = new global::NGit.Util.RefList.Builder<IRef>(refs.Size());
		foreach (IRef r in refs) {
			builder.Add(r);
		}
		return new RefMap(prefix, builder.ToRefList(), global::NGit.Util.RefList.EmptyList<IRef>(), global::NGit.Util.RefList.EmptyList<IRef>());
	}

	public override List<IRef> GetRefsByPrefix(string prefix) {
		return reftableDatabase.GetRefsByPrefix(prefix);
	}

	public override List<IRef> GetRefsByPrefixWithExclusions(string include, Set<string> excludes) {
		return reftableDatabase.GetRefsByPrefixWithExclusions(include, excludes);
	}

	public override IReflogReader GetReflogReader(IRef @ref) {
		return reftableDatabase.GetReflogReader(@ref.Name);
	}

	public override Set<IRef> GetTipsWithSha1(ObjectId id) {
		if (!ReftableConfig.IsIndexObjects) {
			return base.GetTipsWithSha1(id);
		}
		return reftableDatabase.GetTipsWithSha1(id);
	}

	public override bool HasFastTipsWithSha1() {
		return reftableDatabase.HasFastTipsWithSha1();
	}

	public override IRef Peel(IRef @ref) {
		IRef oldLeaf = @ref.Leaf;
		if (oldLeaf.IsPeeled || oldLeaf.ObjectId == null) {
			return @ref;
		}
		return DfsRefDatabase.Recreate(@ref, DoPeel(oldLeaf), HasVersioning());
	}

	internal override bool Exists() {
		DfsObjDatabase odb = Repository.ObjectDatabase;
		return odb.Reftables.Length > 0;
	}

	internal override void ClearCache() {
		ReentrantLock l = Lock;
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

	protected internal override bool CompareAndPut(IRef oldRef, IRef newRef) {
		ReceiveCommand cmd = ReftableDatabase.ToCommand(oldRef, newRef);
		using (RevWalk rw = new RevWalk(Repository))
		{
			rw.RetainBody = false;
			NewBatchUpdate().SetAllowNonFastForwards(true).AddCommand(cmd).Execute(rw, NullProgressMonitor.Instance);
		}
		switch (cmd.GetResult().Ordinal()) {
		case 8 /* OK */:
			return true;
		case 6 /* REJECTED_OTHER_REASON */:
			throw new System.IO.IOException(cmd.Message);
		case 7 /* LOCK_FAILURE */:
		default:
			return false;
		}
	}

	protected internal override bool CompareAndRemove(IRef oldRef) {
		return CompareAndPut(oldRef, null);
	}

	protected internal override DfsRefDatabase.RefCache ScanAllRefs() {
		throw new System.NotSupportedException();
	}

	internal override void Stored(IRef @ref) {
		// Unnecessary; DfsReftableBatchRefUpdate calls clearCache().
	}

	internal override void Removed(string refName) {
		// Unnecessary; DfsReftableBatchRefUpdate calls clearCache().
	}

	protected internal override void CachePeeledState(IRef oldLeaf, IRef newLeaf) {
		// Do not cache peeled state in reftable.
	}

	internal sealed class ReftableDatabase_1 : ReftableDatabase {
		internal ReftableDatabase_1(DfsReftableDatabase outer_) {
			this.outer_ = outer_;
		}

		public override MergedReftable OpenMergedReftable() {
			global::Sharpen.Lock l = this.outer_.Lock;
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
