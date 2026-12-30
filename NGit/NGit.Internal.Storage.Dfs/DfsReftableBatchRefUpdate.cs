/*
 * Copyright (C) 2019, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using BlockSource = NGit.Internal.Storage.Io.BlockSource;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using ReceiveCommand = NGit.Transport.ReceiveCommand;
using Ref = NGit.Ref;
using ReftableBatchRefUpdate = NGit.Internal.Storage.Reftable.ReftableBatchRefUpdate;
using ReftableCompactor = NGit.Internal.Storage.Reftable.ReftableCompactor;
using ReftableConfig = NGit.Internal.Storage.Reftable.ReftableConfig;
using ReftableReader = NGit.Internal.Storage.Reftable.ReftableReader;
using ReftableWriter = NGit.Internal.Storage.Reftable.ReftableWriter;

/*
 * {@link org.eclipse.jgit.lib.BatchRefUpdate} for
 * {@link org.eclipse.jgit.internal.storage.dfs.DfsReftableDatabase}.
 */
public class DfsReftableBatchRefUpdate : ReftableBatchRefUpdate {
	private const int AVG_BYTES = 36;

	private readonly DfsReftableDatabase refdb;

	private readonly DfsObjDatabase odb;

	/*
	 * Initialize batch update.
	 *
	 * @param refdb
	 *            database the update will modify.
	 * @param odb
	 *            object database to store the reftable.
	 */
	protected internal DfsReftableBatchRefUpdate(DfsReftableDatabase refdb, DfsObjDatabase odb) : base(refdb, refdb.reftableDatabase, refdb.GetLock(), refdb.GetRepository()) {
		this.refdb = refdb;
		this.odb = odb;
	}

	protected internal override void ApplyUpdates(List<Ref> newRefs, List<ReceiveCommand> pending) {
		Set<DfsPackDescription> prune = Collections.EmptySet<DfsPackDescription>();
		DfsPackDescription pack = odb.NewPack(DfsObjDatabase.PackSource.INSERT);
		using (DfsOutputStream @out = odb.WriteFile(pack, PackExt.REFTABLE))
		{
			ReftableConfig cfg = DfsPackCompactor.ConfigureReftable(refdb.GetReftableConfig(), @out);
			ReftableWriter.Stats stats;
			if (refdb.CompactDuringCommit() && newRefs.Size() * AVG_BYTES <= cfg.GetRefBlockSize() && CanCompactTopOfStack(cfg)) {
				ByteArrayOutputStream tmp = new ByteArrayOutputStream();
				ReftableWriter rw = new ReftableWriter(cfg, tmp);
				Write(rw, newRefs, pending);
				rw.Finish();
				stats = CompactTopOfStack(@out, cfg, tmp.ToByteArray());
				prune = ToPruneTopOfStack();
			}
			else {
				ReftableWriter rw = new ReftableWriter(cfg, @out);
				Write(rw, newRefs, pending);
				rw.Finish();
				stats = rw.GetStats();
			}
			pack.AddFileExt(PackExt.REFTABLE);
			pack.SetReftableStats(stats);
		}
		odb.CommitPack(Collections.Singleton<DfsPackDescription>(pack), prune);
		odb.AddReftable(pack, prune);
		refdb.ClearCache();
	}

	private bool CanCompactTopOfStack(ReftableConfig cfg) {
		refdb.GetLock().Lock();
		try {
			DfsReftableStack stack = refdb.Stack();
			List<ReftableReader> readers = stack.Readers();
			if (readers.IsEmpty()) {
				return false;
			}
			int lastIdx = readers.Size() - 1;
			DfsReftable last = stack.Files().Get(lastIdx);
			DfsPackDescription desc = last.GetPackDescription();
			if (desc.GetPackSource() != DfsObjDatabase.PackSource.INSERT || !PackOnlyContainsReftable(desc)) {
				return false;
			}
			ReftableReader table = readers.Get(lastIdx);
			int bs = cfg.GetRefBlockSize();
			return table.Size() <= 3 * bs;
		}
		finally {
			refdb.GetLock().Unlock();
		}
	}

	private ReftableWriter.Stats CompactTopOfStack(OutputStream @out, ReftableConfig cfg, byte[] newTable) {
		refdb.GetLock().Lock();
		try {
			List<ReftableReader> stack = refdb.Stack().Readers();
			ReftableReader last = stack.Get(stack.Size() - 1);
			List<ReftableReader> tables = new ArrayList<ReftableReader>(2);
			tables.Add(last);
			tables.Add(new ReftableReader(BlockSource.From(newTable)));
			ReftableCompactor compactor = new ReftableCompactor(@out);
			compactor.SetConfig(cfg);
			compactor.SetIncludeDeletes(true);
			compactor.AddAll(tables);
			compactor.Compact();
			return compactor.GetStats();
		}
		finally {
			refdb.GetLock().Unlock();
		}
	}

	private Set<DfsPackDescription> ToPruneTopOfStack() {
		refdb.GetLock().Lock();
		try {
			List<DfsReftable> stack = refdb.Stack().Files();
			DfsReftable last = stack.Get(stack.Size() - 1);
			return Collections.Singleton<DfsPackDescription>(last.GetPackDescription());
		}
		finally {
			refdb.GetLock().Unlock();
		}
	}

	private bool PackOnlyContainsReftable(DfsPackDescription desc) {
		foreach (PackExt ext in PackExt.Values()) {
			if (ext != PackExt.REFTABLE && desc.HasFileExt(ext)) {
				return false;
			}
		}
		return true;
	}
}
