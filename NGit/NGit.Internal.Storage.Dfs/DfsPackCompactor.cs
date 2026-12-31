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
using AnyObjectId = NGit.AnyObjectId;
using CountingOutputStream = NGit.Util.Io.CountingOutputStream;
using IObjectIdSet = NGit.IObjectIdSet;
using IPackIndex = NGit.Internal.Storage.File.IPackIndex;
using IPackReverseIndex = NGit.Internal.Storage.File.IPackReverseIndex;
using IProgressMonitor = NGit.IProgressMonitor;
using JGitText = NGit.Internal.JGitText;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using PackConfig = NGit.Storage.Pack.PackConfig;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackStatistics = NGit.Storage.Pack.PackStatistics;
using PackWriter = NGit.Internal.Storage.Pack.PackWriter;
using ReftableCompactor = NGit.Internal.Storage.Reftable.ReftableCompactor;
using ReftableConfig = NGit.Internal.Storage.Reftable.ReftableConfig;
using ReftableReader = NGit.Internal.Storage.Reftable.ReftableReader;
using RevFlag = NGit.Revwalk.RevFlag;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;
using StoredObjectRepresentation = NGit.Internal.Storage.Pack.StoredObjectRepresentation;

/// <summary>Combine several pack files into one pack.</summary>
/// <remarks>
/// <para>
/// The compactor combines several pack files together by including all objects
/// contained in each pack file into the same output pack. If an object appears
/// multiple times, it is only included once in the result. Because the new pack
/// is constructed by enumerating the indexes of the source packs, it is quicker
/// than doing a full repack of the repository, however the result is not nearly
/// as space efficient as new delta compression is disabled.
/// </para><para>
/// This method is suitable for quickly combining several packs together after
/// receiving a number of small fetch or push operations into a repository,
/// allowing the system to maintain reasonable read performance without expending
/// a lot of time repacking the entire repository.</para>
/// </remarks>
public class DfsPackCompactor {
	private readonly DfsRepository repo;

	private readonly List<DfsPackFile> srcPacks;

	private readonly List<DfsReftable> srcReftables;

	private readonly List<IObjectIdSet> exclude;

	private readonly List<DfsPackDescription> prune;

	private PackStatistics newStats;

	private DfsPackDescription outDesc;

	private ReftableConfig reftableConfig;

	private RevWalk rw;

	private RevFlag added;

	private RevFlag isBase;

	/// <summary>
	/// Hook invoked after the compact calculation is done, but before committing
	/// the resulting packs.
	/// </summary>
	/// <remarks>
	/// The hook implementations must not modify the incoming collections.
	/// Instead, they should return any extra packs to commit or remove in a
	/// <see cref="DfsPackCompactor.IPreCommitHook.Packs"/> record, which the caller will combine with the calculated
	/// results.
	/// </remarks>
	[Sharpen.JavaName("PreCommitHook")]
	public interface IPreCommitHook {
		/// <summary>Extra packs to commit and remove as result of the hook execution.</summary>
		public sealed class Packs {
			internal readonly List<DfsPackDescription> toCommit;

			internal readonly List<DfsPackDescription> toRemove;

			public Packs(List<DfsPackDescription> toCommit, List<DfsPackDescription> toRemove) {
				this.toCommit = toCommit;
				this.toRemove = toRemove;
			}

			/// <returns>toCommit</returns>
			public List<DfsPackDescription> ToCommit() {
				return toCommit;
			}

			/// <returns>toRemove</returns>
			public List<DfsPackDescription> ToRemove() {
				return toRemove;
			}

			public override bool Equals(object o) {
				if (!(o is DfsPackCompactor.IPreCommitHook.Packs)) {
					return false;
				}
				DfsPackCompactor.IPreCommitHook.Packs other = (DfsPackCompactor.IPreCommitHook.Packs)o;
				return true && Objects.Equals(toCommit, other.toCommit) && Objects.Equals(toRemove, other.toRemove);
			}

			public override int GetHashCode() {
				return Objects.Hash(toCommit, toRemove);
			}

			public override string ToString() {
				return "Packs[" + "toCommit=" + toCommit + ", toRemove=" + toRemove + "]";
			}
		}

		/// <summary>Apply the hook.</summary>
		/// <param name="newPacks">new packs created by this compaction. Read only.</param>
		/// <param name="removedPacks">
		/// packs that are being replaced by this compaction. Read
		///            only.
		/// </param>
		/// <returns>
		/// Packs containing extra packs to commit and remove, or null if
		///         none.
		/// </returns>
		/// <exception cref="System.IO.IOException">an error occurred in the hook.</exception>
		DfsPackCompactor.IPreCommitHook.Packs Apply(List<DfsPackDescription> newPacks, Set<DfsPackDescription> removedPacks);
	}

	public sealed class PreCommitHookLambda(System.Func<List<DfsPackDescription>, Set<DfsPackDescription>, DfsPackCompactor.IPreCommitHook.Packs> body) : IPreCommitHook {
		public DfsPackCompactor.IPreCommitHook.Packs Apply(List<DfsPackDescription> a0, Set<DfsPackDescription> a1) {
			return body(a0, a1);
		}
	}

	private DfsPackCompactor.IPreCommitHook preCommitHook;

	/// <summary>Set the pre-commit hook.</summary>
	/// <param name="hook">pre-commit hook.</param>
	/// <returns><c>this</c></returns>
	public virtual DfsPackCompactor SetPreCommitHook(DfsPackCompactor.IPreCommitHook hook) {
		this.preCommitHook = hook;
		return this;
	}

	/// <summary>Initialize a pack compactor.</summary>
	/// <param name="repository">repository objects to be packed will be read from.</param>
	public DfsPackCompactor(DfsRepository repository) {
		repo = repository;
		srcPacks = new ArrayList<DfsPackFile>();
		srcReftables = new ArrayList<DfsReftable>();
		exclude = new ArrayList<IObjectIdSet>(4);
		prune = new ArrayList<DfsPackDescription>();
	}

	/// <summary>Set configuration to write a reftable.</summary>
	/// <param name="cfg">
	/// configuration to write a reftable. Reftable compacting is
	///            disabled (default) when <c>cfg</c> is <c>null</c>.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual DfsPackCompactor SetReftableConfig(ReftableConfig cfg) {
		reftableConfig = cfg;
		return this;
	}

	/// <summary>Add a pack to be compacted.</summary>
	/// <param name="pack">a pack to combine into the resulting pack.</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// All of the objects in this pack will be copied into the resulting pack.
	/// The resulting pack will order objects according to the source pack's own
	/// description ordering (which is based on creation date), and then by the
	/// order the objects appear in the source pack.
	/// </remarks>
	public virtual DfsPackCompactor Add(DfsPackFile pack) {
		srcPacks.Add(pack);
		return this;
	}

	/// <summary>Add a reftable to be compacted.</summary>
	/// <param name="table">a reftable to combine.</param>
	/// <returns><c>this</c></returns>
	public virtual DfsPackCompactor Add(DfsReftable table) {
		srcReftables.Add(table);
		return this;
	}

	/// <summary>Exclude objects from the compacted pack.</summary>
	/// <param name="set">objects to not include.</param>
	/// <returns><c>this</c>.</returns>
	public virtual DfsPackCompactor Exclude(IObjectIdSet set) {
		exclude.Add(set);
		return this;
	}

	/// <summary>Exclude objects from the compacted pack.</summary>
	/// <param name="pack">objects to not include.</param>
	/// <returns><c>this</c>.</returns>
	/// <exception cref="System.IO.IOException">pack index cannot be loaded.</exception>
	public virtual DfsPackCompactor Exclude(DfsPackFile pack) {
		IObjectIdSet objectIdSet;
		using (DfsReader ctx = (DfsReader)repo.NewObjectReader())
		{
			objectIdSet = pack.AsObjectIdSet(ctx);
		}
		return Exclude(objectIdSet);
	}

	/// <summary>Delete also this pack when writing to the db the compacted packs</summary>
	/// <param name="pack">a pack to delete</param>
	/// <returns><c>this</c></returns>
	public virtual DfsPackCompactor Prune(DfsPackFile pack) {
		prune.Add(pack.PackDescription);
		return this;
	}

	/// <summary>Compact the pack files together.</summary>
	/// <param name="pm">
	/// progress monitor to receive updates on as packing may take a
	///            while, depending on the size of the repository.
	/// </param>
	/// <exception cref="System.IO.IOException">the packs cannot be compacted.</exception>
	public virtual void Compact(IProgressMonitor pm) {
		if (pm == null) {
			pm = NullProgressMonitor.Instance;
		}
		DfsObjDatabase objdb = repo.ObjectDatabase;
		try {
			using (DfsReader ctx = objdb.NewReader())
			{
				if (reftableConfig != null && !srcReftables.IsEmpty()) {
					CompactReftables(ctx);
				}
				CompactPacks(ctx, pm);
				List<DfsPackDescription> commit = new ArrayList<DfsPackDescription>(NewPacks);
				Set<DfsPackDescription> remove = ToPrune();
				if (preCommitHook != null) {
					DfsPackCompactor.IPreCommitHook.Packs extra = preCommitHook.Apply(commit, remove);
					if (extra != null) {
						commit.AddAll(extra.ToCommit());
						remove.AddAll(extra.ToRemove());
					}
				}
				if (!commit.IsEmpty() || !remove.IsEmpty()) {
					objdb.CommitPack(commit, remove);
				}
			}
		}
		finally {
			rw = null;
		}
	}

	private void CompactPacks(DfsReader ctx, IProgressMonitor pm) {
		DfsObjDatabase objdb = repo.ObjectDatabase;
		PackConfig pc = new PackConfig(repo);
		pc.IndexVersion = 2;
		pc.IsDeltaCompress = false;
		pc.IsReuseDeltas = true;
		pc.IsReuseObjects = true;
		using (PackWriter pw = new PackWriter(pc, ctx))
		{
			pw.IsDeltaBaseAsOffset = true;
			pw.IsReuseDeltaCommits = false;
			AddObjectsToPack(pw, ctx, pm);
			if (pw.ObjectCount == 0) {
				return;
			}
			bool rollback = true;
			InitOutDesc(objdb);
			try {
				WritePack(objdb, outDesc, pw, pm);
				WriteIndex(objdb, outDesc, pw);
				WriteObjectSizeIndex(objdb, outDesc, pw);
				PackStatistics stats = pw.Statistics;
				outDesc.SetPackStats(stats);
				newStats = stats;
				rollback = false;
			}
			finally {
				if (rollback) {
					objdb.RollbackPack(Collections.SingletonList<DfsPackDescription>(outDesc));
				}
			}
		}
	}

	private long EstimatePackSize() {
		// Every pack file contains 12 bytes of header and 20 bytes of trailer.
		// Include the final pack file header and trailer size here and ignore
		// the same from individual pack files.
		long size = 32;
		foreach (DfsPackFile pack in srcPacks) {
			size += pack.PackDescription.GetFileSize(PackExt.Pack) - 32;
		}
		return size;
	}

	private void CompactReftables(DfsReader ctx) {
		DfsObjDatabase objdb = repo.ObjectDatabase;
		Collections.Sort<DfsReftable>(srcReftables, objdb.ReftableComparator());
		InitOutDesc(objdb);
		using (DfsReftableStack stack = DfsReftableStack.Open(ctx, srcReftables))
		using (DfsOutputStream @out = objdb.WriteFile(outDesc, PackExt.Reftable))
		{
			ReftableCompactor compact = new ReftableCompactor(@out);
			compact.AddAll(stack.Readers());
			compact.SetIncludeDeletes(true);
			compact.SetConfig(ConfigureReftable(reftableConfig, @out));
			compact.Compact();
			outDesc.AddFileExt(PackExt.Reftable);
			outDesc.SetReftableStats(compact.Stats);
		}
	}

	private void InitOutDesc(DfsObjDatabase objdb) {
		if (outDesc == null) {
			outDesc = objdb.NewPack(DfsObjDatabase.PackSource.Compact, EstimatePackSize());
		}
	}

	/// <summary>Get all of the source packs that fed into this compaction.</summary>
	/// <value>all of the source packs that fed into this compaction.</value>
	public virtual Collection<DfsPackDescription> SourcePacks {
		get {
			Set<DfsPackDescription> src = new HashSet<DfsPackDescription>();
			foreach (DfsPackFile pack in srcPacks) {
				src.Add(pack.PackDescription);
			}
			foreach (DfsReftable table in srcReftables) {
				src.Add(table.PackDescription);
			}
			return src;
		}
	}

	/// <summary>Get new packs created by this compaction.</summary>
	/// <value>new packs created by this compaction.</value>
	public virtual List<DfsPackDescription> NewPacks => outDesc != null ? Collections.SingletonList<DfsPackDescription>(outDesc) : Collections.EmptyList<DfsPackDescription>();

	/// <summary>
	/// Get statistics corresponding to the <see cref="DfsPackCompactor.NewPacks"/>.
	/// May be null if statistics are not available.
	/// </summary>
	/// <value>statistics corresponding to the <see cref="DfsPackCompactor.NewPacks"/>.</value>
	public virtual List<PackStatistics> NewPackStatistics => outDesc != null ? Collections.SingletonList<PackStatistics>(newStats) : Collections.EmptyList<PackStatistics>();

	private Set<DfsPackDescription> ToPrune() {
		Set<DfsPackDescription> packs = new HashSet<DfsPackDescription>();
		foreach (DfsPackFile pack in srcPacks) {
			packs.Add(pack.PackDescription);
		}
		Set<DfsPackDescription> reftables = new HashSet<DfsPackDescription>();
		foreach (DfsReftable table in srcReftables) {
			reftables.Add(table.PackDescription);
		}
		for (Iterator<DfsPackDescription> i = packs.Iterator(); i.HasNext(); ) {
			DfsPackDescription d = i.Next();
			if (d.HasFileExt(PackExt.Reftable) && !reftables.Contains(d)) {
				i.Remove();
			}
		}
		for (Iterator<DfsPackDescription> i = reftables.Iterator(); i.HasNext(); ) {
			DfsPackDescription d = i.Next();
			if (d.HasFileExt(PackExt.Pack) && !packs.Contains(d)) {
				i.Remove();
			}
		}
		Set<DfsPackDescription> toPrune = new HashSet<DfsPackDescription>();
		toPrune.AddAll(packs);
		toPrune.AddAll(reftables);
		toPrune.AddAll(prune);
		return toPrune;
	}

	private void AddObjectsToPack(PackWriter pw, DfsReader ctx, IProgressMonitor pm) {
		// Sort packs by description ordering, this places newer packs before
		// older packs, allowing the PackWriter to be handed newer objects
		// first and older objects last.
		Collections.Sort<DfsPackFile>(srcPacks, Comparator.Comparing<DfsPackFile, DfsPackDescription>(new FunctionLambda<DfsPackFile, DfsPackDescription>((a0_) => a0_.PackDescription), DfsPackDescription.ObjectLookupComparator()));
		rw = new RevWalk(ctx);
		added = rw.NewFlag("ADDED");
		//$NON-NLS-1$
		isBase = rw.NewFlag("IS_BASE");
		//$NON-NLS-1$
		List<RevObject> baseObjects = new global::NGit.Util.BlockList<RevObject>();
		pm.BeginTask(JGitText.Get().countingObjects, IProgressMonitor.Unknown);
		foreach (DfsPackFile src in srcPacks) {
			List<DfsPackCompactor.ObjectIdWithOffset> want = ToInclude(src, ctx);
			if (want.IsEmpty()) {
				continue;
			}
			IPackReverseIndex rev = src.GetReverseIdx(ctx);
			DfsObjectRepresentation rep = new DfsObjectRepresentation(src);
			foreach (DfsPackCompactor.ObjectIdWithOffset id in want) {
				int type = src.GetObjectType(ctx, id.offset);
				RevObject obj = rw.LookupAny(id, type);
				if (obj.Has(added)) {
					continue;
				}
				pm.Update(1);
				pw.AddObject(obj);
				obj.Add(added);
				src.FillRepresentation(rep, id.offset, ctx, rev);
				if (rep.Format != StoredObjectRepresentation.PackDelta) {
					continue;
				}
				RevObject @base = rw.LookupAny(rep.DeltaBase, type);
				if (!@base.Has(added) && !@base.Has(isBase)) {
					baseObjects.Add(@base);
					@base.Add(isBase);
				}
			}
		}
		foreach (RevObject obj in baseObjects) {
			if (!obj.Has(added)) {
				pm.Update(1);
				pw.AddObject(obj);
				obj.Add(added);
			}
		}
		pm.EndTask();
	}

	private List<DfsPackCompactor.ObjectIdWithOffset> ToInclude(DfsPackFile src, DfsReader ctx) {
		IPackIndex srcIdx = src.GetPackIndex(ctx);
		List<DfsPackCompactor.ObjectIdWithOffset> want = new global::NGit.Util.BlockList<DfsPackCompactor.ObjectIdWithOffset>((int)srcIdx.GetObjectCount());
		foreach (IPackIndex.MutableEntry ent in srcIdx) {
			ObjectId id = ent.ToObjectId();
			RevObject obj = rw.LookupOrNull(id);
			if (obj != null && (obj.Has(added) || obj.Has(isBase))) {
				continue;
			}
			foreach (IObjectIdSet e in exclude) {
				if (e.Contains(id)) {
					goto SCAN_continue;
				}
			}
			want.Add(new DfsPackCompactor.ObjectIdWithOffset(id, ent.Offset));
			SCAN_continue: ;
		}
		Collections.Sort<DfsPackCompactor.ObjectIdWithOffset>(want, new ComparatorLambda<DfsPackCompactor.ObjectIdWithOffset>((a, b) => Long.Signum(a.offset - b.offset)));
		return want;
	}

	private static void WritePack(DfsObjDatabase objdb, DfsPackDescription pack, PackWriter pw, IProgressMonitor pm) {
		using (DfsOutputStream @out = objdb.WriteFile(pack, PackExt.Pack))
		{
			pw.WritePack(pm, pm, @out);
			pack.AddFileExt(PackExt.Pack);
			pack.SetBlockSize(PackExt.Pack, @out.BlockSize());
		}
	}

	private static void WriteIndex(DfsObjDatabase objdb, DfsPackDescription pack, PackWriter pw) {
		pw.WriteIndex(objdb.GetPackIndexWriter(pack, pw.IndexVersion));
	}

	private static void WriteObjectSizeIndex(DfsObjDatabase objdb, DfsPackDescription pack, PackWriter pw) {
		using (DfsOutputStream @out = objdb.WriteFile(pack, PackExt.ObjectSizeIndex))
		{
			CountingOutputStream cnt = new CountingOutputStream(@out);
			pw.WriteObjectSizeIndex(cnt);
			if (cnt.Count > 0) {
				pack.AddFileExt(PackExt.ObjectSizeIndex);
				pack.SetFileSize(PackExt.ObjectSizeIndex, cnt.Count);
				pack.SetBlockSize(PackExt.ObjectSizeIndex, @out.BlockSize());
			}
		}
	}

	internal static ReftableConfig ConfigureReftable(ReftableConfig cfg, DfsOutputStream @out) {
		int bs = @out.BlockSize();
		if (bs > 0) {
			cfg = new ReftableConfig(cfg);
			cfg.RefBlockSize = bs;
			cfg.IsAlignBlocks = true;
		}
		return cfg;
	}

	internal class ObjectIdWithOffset : ObjectId {
		internal readonly long offset;

		internal ObjectIdWithOffset(AnyObjectId id, long ofs) : base(id) {
			offset = ofs;
		}
	}
}
