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
using CommitGraphWriter = NGit.Internal.Storage.Commitgraph.CommitGraphWriter;
using Constants = NGit.Constants;
using CountingOutputStream = NGit.Util.Io.CountingOutputStream;
using GraphCommits = NGit.Internal.Storage.Commitgraph.GraphCommits;
using IObjectIdSet = NGit.IObjectIdSet;
using IPackIndex = NGit.Internal.Storage.File.IPackIndex;
using IPackReverseIndex = NGit.Internal.Storage.File.IPackReverseIndex;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackStatistics = NGit.Storage.Pack.PackStatistics;
using PackWriter = NGit.Internal.Storage.Pack.PackWriter;
using RefDatabase = NGit.RefDatabase;
using ReftableCompactor = NGit.Internal.Storage.Reftable.ReftableCompactor;
using ReftableConfig = NGit.Internal.Storage.Reftable.ReftableConfig;
using ReftableReader = NGit.Internal.Storage.Reftable.ReftableReader;
using ReftableWriter = NGit.Internal.Storage.Reftable.ReftableWriter;
using RevWalk = NGit.Revwalk.RevWalk;
using SystemReader = NGit.Util.SystemReader;

/// <summary>Repack and garbage collect a repository.</summary>
public class DfsGarbageCollector {
	private readonly DfsRepository repo;

	private readonly RefDatabase refdb;

	private readonly DfsObjDatabase objdb;

	private readonly List<DfsPackDescription> newPackDesc;

	private readonly List<PackStatistics> newPackStats;

	private readonly List<IObjectIdSet> newPackObj;

	private DfsReader ctx;

	private global::NGit.Storage.Pack.PackConfig packConfig;

	private ReftableConfig reftableConfig;

	private bool convertToReftable = true;

	private bool writeCommitGraph;

	private bool writeBloomFilter;

	private bool includeDeletes;

	private long reftableInitialMinUpdateIndex = 1;

	private long reftableInitialMaxUpdateIndex = 1;

	// See packIsCoalesceableGarbage(), below, for how these two variables
	// interact.
	private long coalesceGarbageLimit = 50 << 20;

	private long garbageTtlMillis = TimeUnit.DAYS.ToMillis(1);

	private Instant startTime;

	private List<DfsPackFile> packsBefore;

	private List<DfsReftable> reftablesBefore;

	private List<DfsPackFile> expiredGarbagePacks;

	private Collection<IRef> refsBefore;

	private Set<ObjectId> allHeadsAndTags;

	private Set<ObjectId> allTags;

	private Set<ObjectId> nonHeads;

	private Set<ObjectId> tagTargets;

	private Instant refLogExpire;

	/// <summary>Initialize a garbage collector.</summary>
	/// <param name="repository">repository objects to be packed will be read from.</param>
	public DfsGarbageCollector(DfsRepository repository) {
		repo = repository;
		refdb = repo.RefDatabase;
		objdb = repo.ObjectDatabase;
		newPackDesc = new ArrayList<DfsPackDescription>(4);
		newPackStats = new ArrayList<PackStatistics>(4);
		newPackObj = new ArrayList<IObjectIdSet>(4);
		packConfig = new global::NGit.Storage.Pack.PackConfig(repo);
		packConfig.IndexVersion = 2;
	}

	/// <summary>Get configuration used to generate the new pack file.</summary>
	/// <value>configuration used to generate the new pack file.</value>
	public virtual global::NGit.Storage.Pack.PackConfig PackConfig => packConfig;

	/// <summary>Set the new configuration to use when creating the pack file.</summary>
	/// <param name="newConfig">the new configuration to use when creating the pack file.</param>
	/// <returns><c>this</c></returns>
	public virtual DfsGarbageCollector SetPackConfig(global::NGit.Storage.Pack.PackConfig newConfig) {
		packConfig = newConfig;
		return this;
	}

	/// <summary>Set configuration to write a reftable.</summary>
	/// <param name="cfg">
	/// configuration to write a reftable. Reftable writing is
	///            disabled (default) when <c>cfg</c> is <c>null</c>.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual DfsGarbageCollector SetReftableConfig(ReftableConfig cfg) {
		reftableConfig = cfg;
		return this;
	}

	/// <summary>Whether the garbage collector should convert references to reftable.</summary>
	/// <param name="convert">
	/// if <c>true</c>, <see cref="DfsGarbageCollector.SetReftableConfig"/>
	///            has been set non-null, and a GC reftable doesn't yet exist,
	///            the garbage collector will make one by scanning the existing
	///            references, and writing a new reftable. Default is
	///            <c>true</c>.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual DfsGarbageCollector SetConvertToReftable(bool convert) {
		convertToReftable = convert;
		return this;
	}

	/// <summary>
	/// Whether the garbage collector will include tombstones for deleted
	/// references in the reftable.
	/// </summary>
	/// <param name="include">
	/// if <c>true</c>, the garbage collector will include tombstones
	///            for deleted references in the reftable. Default is
	///            <c>false</c>.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual DfsGarbageCollector SetIncludeDeletes(bool include) {
		includeDeletes = include;
		return this;
	}

	/// <summary>Set minUpdateIndex for the initial reftable created during conversion.</summary>
	/// <param name="u">
	/// minUpdateIndex for the initial reftable created by scanning
	///            <see cref="DfsRefDatabase.GetRefs"/>.
	///            Ignored unless caller has also set
	///            <see cref="DfsGarbageCollector.SetReftableConfig"/>. Defaults to
	///            <c>1</c>. Must be <c>u &gt;= 0</c>.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual DfsGarbageCollector SetReftableInitialMinUpdateIndex(long u) {
		reftableInitialMinUpdateIndex = JavaMath.Max(u, 0);
		return this;
	}

	/// <summary>Set time limit to the reflog history.</summary>
	/// <param name="refLogExpire">instant in time which defines refLog expiration</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// <para>
	///  Garbage Collector prunes entries from reflog history older than <c>refLogExpire</c>
	///  </para><para></para>
	/// </remarks>
	public virtual DfsGarbageCollector SetRefLogExpire(Instant refLogExpire) {
		this.refLogExpire = refLogExpire;
		return this;
	}

	/// <summary>Set maxUpdateIndex for the initial reftable created during conversion.</summary>
	/// <param name="u">
	/// maxUpdateIndex for the initial reftable created by scanning
	///            <see cref="DfsRefDatabase.GetRefs"/>.
	///            Ignored unless caller has also set
	///            <see cref="DfsGarbageCollector.SetReftableConfig"/>. Defaults to
	///            <c>1</c>. Must be <c>u &gt;= 0</c>.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual DfsGarbageCollector SetReftableInitialMaxUpdateIndex(long u) {
		reftableInitialMaxUpdateIndex = JavaMath.Max(0, u);
		return this;
	}

	/// <summary>Get coalesce garbage limit</summary>
	/// <value>
	/// coalesce garbage limit, packs smaller than this size will be
	///         repacked.
	/// </value>
	public virtual long CoalesceGarbageLimit => coalesceGarbageLimit;

	/// <summary>Set the byte size limit for garbage packs to be repacked.</summary>
	/// <param name="limit">size in bytes.</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// <para>
	/// Any UNREACHABLE_GARBAGE pack smaller than this limit will be repacked at
	/// the end of the run. This allows the garbage collector to coalesce
	/// unreachable objects into a single file.
	/// </para><para>
	/// If an UNREACHABLE_GARBAGE pack is already larger than this limit it will
	/// be left alone by the garbage collector. This avoids unnecessary disk IO
	/// reading and copying the objects.
	/// </para><para>
	/// If limit is set to 0 the UNREACHABLE_GARBAGE coalesce is disabled.
	/// If limit is set to <c>java.lang.Long.MAX_VALUE</c>, everything is
	/// coalesced.
	/// </para><para>
	/// Keeping unreachable garbage prevents race conditions with repository
	/// changes that may suddenly need an object whose only copy was stored in
	/// the UNREACHABLE_GARBAGE pack.</para>
	/// </remarks>
	public virtual DfsGarbageCollector SetCoalesceGarbageLimit(long limit) {
		coalesceGarbageLimit = limit;
		return this;
	}

	/// <summary>Get time to live for garbage packs.</summary>
	/// <value>
	/// garbage packs older than this limit (in milliseconds) will be
	///         pruned as part of the garbage collection process if the value is
	///         &gt; 0, otherwise garbage packs are retained.
	/// </value>
	public virtual long GarbageTtlMillis => garbageTtlMillis;

	/// <summary>Set the time to live for garbage objects.</summary>
	/// <param name="ttl">Time to live whatever unit is specified.</param>
	/// <param name="unit">The specified time unit.</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// <para>
	/// Any UNREACHABLE_GARBAGE older than this limit will be pruned at the end
	/// of the run.
	/// </para><para>
	/// If timeToLiveMillis is set to 0, UNREACHABLE_GARBAGE purging is disabled.</para>
	/// </remarks>
	public virtual DfsGarbageCollector SetGarbageTtl(long ttl, TimeUnit unit) {
		garbageTtlMillis = unit.ToMillis(ttl);
		return this;
	}

	/// <summary>Toggle commit graph generation.</summary>
	/// <param name="enable">Allow/Disallow commit graph generation.</param>
	/// <returns><c>this</c></returns>
	/// <remarks>False by default.</remarks>
	public virtual DfsGarbageCollector SetWriteCommitGraph(bool enable) {
		writeCommitGraph = enable;
		return this;
	}

	/// <summary>Toggle bloom filter generation.</summary>
	/// <param name="enable">Whether bloom filter generation is enabled</param>
	/// <returns><c>this</c></returns>
	/// <remarks>False by default.</remarks>
	public virtual DfsGarbageCollector SetWriteBloomFilter(bool enable) {
		writeBloomFilter = enable;
		return this;
	}

	/// <summary>Create a single new pack file containing all of the live objects.</summary>
	/// <param name="pm">
	/// progress monitor to receive updates on as packing may take a
	///            while, depending on the size of the repository.
	/// </param>
	/// <returns>
	/// true if the repack was successful without race conditions. False
	///         if a race condition was detected and the repack should be run
	///         again later.
	/// </returns>
	/// <exception cref="System.IO.IOException">a new pack cannot be created.</exception>
	/// <remarks>
	/// This method safely decides which packs can be expired after the new pack
	/// is created by validating the references have not been modified in an
	/// incompatible way.
	/// </remarks>
	public virtual bool Pack(IProgressMonitor pm) {
		if (pm == null) {
			pm = NullProgressMonitor.Instance;
		}
		if (packConfig.IndexVersion != 2) {
			throw new System.InvalidOperationException(JGitText.Get().supportOnlyPackIndexVersion2);
		}
		startTime = SystemReader.GetInstance().Now();
		ctx = objdb.NewReader();
		try {
			refdb.Refresh();
			objdb.ClearCache();
			refsBefore = GetAllRefs();
			ReadPacksBefore();
			ReadReftablesBefore();
			Set<ObjectId> allHeads = new HashSet<ObjectId>();
			allHeadsAndTags = new HashSet<ObjectId>();
			allTags = new HashSet<ObjectId>();
			nonHeads = new HashSet<ObjectId>();
			tagTargets = new HashSet<ObjectId>();
			foreach (IRef @ref in refsBefore) {
				if (@ref.IsSymbolic || @ref.ObjectId == null) {
					continue;
				}
				if (IsHead(@ref)) {
					allHeads.Add(@ref.ObjectId);
				}
				else if (IsTag(@ref)) {
					allTags.Add(@ref.ObjectId);
				}
				else {
					nonHeads.Add(@ref.ObjectId);
				}
				if (@ref.PeeledObjectId != null) {
					tagTargets.Add(@ref.PeeledObjectId);
				}
			}
			// Don't exclude tags that are also branch tips.
			allTags.RemoveAll(allHeads);
			allHeadsAndTags.AddAll(allHeads);
			allHeadsAndTags.AddAll(allTags);
			// Hoist all branch tips and tags earlier in the pack file
			tagTargets.AddAll(allHeadsAndTags);
			// Combine the GC_REST objects into the GC pack if requested
			if (packConfig.SinglePack) {
				allHeadsAndTags.AddAll(nonHeads);
				nonHeads.Clear();
			}
			bool rollback = true;
			try {
				PackHeads(pm);
				PackRest(pm);
				PackGarbage(pm);
				objdb.CommitPack(newPackDesc, ToPrune());
				rollback = false;
				return true;
			}
			finally {
				if (rollback) {
					objdb.RollbackPack(newPackDesc);
				}
			}
		}
		finally {
			ctx.Close();
		}
	}

	private Collection<IRef> GetAllRefs() {
		Collection<IRef> refs = refdb.GetRefs();
		List<IRef> addl = refdb.GetAdditionalRefs();
		if (!addl.IsEmpty()) {
			List<IRef> all = new ArrayList<IRef>(refs.Size() + addl.Size());
			all.AddAll(refs);
			// add additional refs which start with refs/
			foreach (IRef r in addl) {
				if (r.Name.StartsWithOrdinal(Constants.RRefs)) {
					all.Add(r);
				}
			}
			return all;
		}
		return refs;
	}

	private void ReadPacksBefore() {
		DfsPackFile[] rawPacks = objdb.Packs;
		List<DfsPackFile> packs = GetPlainPacks(rawPacks);
		packsBefore = new ArrayList<DfsPackFile>(packs.Size());
		expiredGarbagePacks = new ArrayList<DfsPackFile>(packs.Size());
		long now = SystemReader.GetInstance().Now().ToEpochMilli();
		foreach (DfsPackFile p in packs) {
			DfsPackDescription d = p.PackDescription;
			if (d.PackSource != DfsObjDatabase.PackSource.UnreachableGarbage) {
				packsBefore.Add(p);
			}
			else if (PackIsExpiredGarbage(d, now)) {
				expiredGarbagePacks.Add(p);
			}
			else if (PackIsCoalesceableGarbage(d, now)) {
				packsBefore.Add(p);
			}
		}
	}

	private static List<DfsPackFile> GetPlainPacks(DfsPackFile[] packs) {
		List<DfsPackFile> plainPacks = new ArrayList<DfsPackFile>();
		Queue<DfsPackFile> pending = new ArrayDeque<DfsPackFile>(Arrays.Stream<DfsPackFile>(packs).ToList());
		while (!pending.IsEmpty()) {
			DfsPackFile pack = pending.Poll();
			if (pack is DfsPackFileMidx midxPack) {
				plainPacks.AddAll(midxPack.CoveredPacks);
				if (midxPack.MultipackIndexBase != null) {
					pending.Add(midxPack.MultipackIndexBase);
				}
			}
			else {
				plainPacks.Add(pack);
			}
		}
		return plainPacks;
	}

	private void ReadReftablesBefore() {
		DfsReftable[] tables = objdb.Reftables;
		reftablesBefore = new ArrayList<DfsReftable>(Arrays.AsList<DfsReftable>(tables));
	}

	private bool PackIsExpiredGarbage(DfsPackDescription d, long now) {
		// Consider the garbage pack as expired when it's older than
		// garbagePackTtl. This check gives concurrent inserter threads
		// sufficient time to identify an object is not in the graph and should
		// have a new copy written, rather than relying on something from an
		// UNREACHABLE_GARBAGE pack.
		return d.PackSource == DfsObjDatabase.PackSource.UnreachableGarbage && garbageTtlMillis > 0 && now - d.LastModified >= garbageTtlMillis;
	}

	private bool PackIsCoalesceableGarbage(DfsPackDescription d, long now) {
		// An UNREACHABLE_GARBAGE pack can be coalesced if its size is less than
		// the coalesceGarbageLimit and either garbageTtl is zero or if the pack
		// is created in a close time interval (on a single calendar day when
		// the garbageTtl is more than one day or one third of the garbageTtl).
		//
		// When the garbageTtl is more than 24 hours, garbage packs that are
		// created within a single calendar day are coalesced together. This
		// would make the effective ttl of the garbage pack as garbageTtl+23:59
		// and limit the number of garbage to a maximum number of
		// garbageTtl_in_days + 1 (assuming all of them are less than the size
		// of coalesceGarbageLimit).
		//
		// When the garbageTtl is less than or equal to 24 hours, garbage packs
		// that are created within a one third of garbageTtl are coalesced
		// together. This would make the effective ttl of the garbage packs as
		// garbageTtl + (garbageTtl / 3) and would limit the number of garbage
		// packs to a maximum number of 4 (assuming all of them are less than
		// the size of coalesceGarbageLimit).
		if (d.PackSource != DfsObjDatabase.PackSource.UnreachableGarbage || d.GetFileSize(PackExt.Pack) >= coalesceGarbageLimit) {
			return false;
		}
		if (garbageTtlMillis == 0) {
			return true;
		}
		long lastModified = d.LastModified;
		long dayStartLastModified = DayStartInMillis(lastModified);
		long dayStartToday = DayStartInMillis(now);
		if (dayStartLastModified != dayStartToday) {
			return false;
			// this pack is not created today.
		}
		if (garbageTtlMillis > TimeUnit.DAYS.ToMillis(1)) {
			return true;
			// ttl is more than one day and pack is created today.
		}
		long timeInterval = garbageTtlMillis / 3;
		if (timeInterval == 0) {
			return false;
			// ttl is too small, don't try to coalesce.
		}
		long modifiedTimeSlot = (lastModified - dayStartLastModified) / timeInterval;
		long presentTimeSlot = (now - dayStartToday) / timeInterval;
		return modifiedTimeSlot == presentTimeSlot;
	}

	private static long DayStartInMillis(long timeInMillis) {
		Calendar cal = new GregorianCalendar(SystemReader.GetInstance().TimeZone);
		cal.SetTimeInMillis(timeInMillis);
		cal.Set(Calendar.HOUR_OF_DAY, 0);
		cal.Set(Calendar.MINUTE, 0);
		cal.Set(Calendar.SECOND, 0);
		cal.Set(Calendar.MILLISECOND, 0);
		return cal.GetTimeInMillis();
	}

	/// <summary>Get all of the source packs that fed into this compaction.</summary>
	/// <value>all of the source packs that fed into this compaction.</value>
	public virtual Set<DfsPackDescription> SourcePacks => ToPrune();

	/// <summary>Get new packs created by this compaction.</summary>
	/// <value>new packs created by this compaction.</value>
	public virtual List<DfsPackDescription> NewPacks => newPackDesc;

	/// <summary>Get statistics corresponding to the <see cref="DfsGarbageCollector.NewPacks"/>.</summary>
	/// <value>statistics corresponding to the <see cref="DfsGarbageCollector.NewPacks"/>.</value>
	/// <remarks>The elements can be null if the stat is not available for the pack file.</remarks>
	public virtual List<PackStatistics> NewPackStatistics => newPackStats;

	private Set<DfsPackDescription> ToPrune() {
		Set<DfsPackDescription> toPrune = new HashSet<DfsPackDescription>();
		foreach (DfsPackFile pack in packsBefore) {
			toPrune.Add(pack.PackDescription);
		}
		if (reftableConfig != null) {
			foreach (DfsReftable table in reftablesBefore) {
				toPrune.Add(table.PackDescription);
			}
		}
		foreach (DfsPackFile pack in expiredGarbagePacks) {
			toPrune.Add(pack.PackDescription);
		}
		return toPrune;
	}

	private void PackHeads(IProgressMonitor pm) {
		if (allHeadsAndTags.IsEmpty()) {
			WriteReftable();
			return;
		}
		using (PackWriter pw = NewPackWriter())
		{
			pw.SetTagTargets(tagTargets);
			pw.PreparePack(pm, allHeadsAndTags, PackWriter.None, PackWriter.None, allTags);
			if (0 < pw.ObjectCount) {
				long estSize = EstimateGcPackSize(DfsObjDatabase.PackSource.Insert, DfsObjDatabase.PackSource.Receive, DfsObjDatabase.PackSource.Compact, DfsObjDatabase.PackSource.Gc);
				WritePack(DfsObjDatabase.PackSource.Gc, pw, pm, estSize);
			}
			else {
				WriteReftable();
			}
		}
	}

	private void PackRest(IProgressMonitor pm) {
		if (nonHeads.IsEmpty()) {
			return;
		}
		using (PackWriter pw = NewPackWriter())
		{
			foreach (IObjectIdSet packedObjs in newPackObj) {
				pw.ExcludeObjects(packedObjs);
			}
			pw.PreparePack(pm, nonHeads, allHeadsAndTags);
			if (0 < pw.ObjectCount) {
				WritePack(DfsObjDatabase.PackSource.GcRest, pw, pm, EstimateGcPackSize(DfsObjDatabase.PackSource.Insert, DfsObjDatabase.PackSource.Receive, DfsObjDatabase.PackSource.Compact, DfsObjDatabase.PackSource.GcRest));
			}
		}
	}

	private void PackGarbage(IProgressMonitor pm) {
		global::NGit.Storage.Pack.PackConfig cfg = new global::NGit.Storage.Pack.PackConfig(packConfig);
		cfg.IsReuseDeltas = true;
		cfg.IsReuseObjects = true;
		cfg.IsDeltaCompress = false;
		cfg.BuildBitmaps = false;
		cfg.WriteReverseIndex = false;
		using (PackWriter pw = new PackWriter(cfg, ctx))
		using (RevWalk pool = new RevWalk(ctx))
		{
			pw.IsDeltaBaseAsOffset = true;
			pw.IsReuseDeltaCommits = true;
			pm.BeginTask(JGitText.Get().findingGarbage, ObjectsBefore());
			long estimatedPackSize = 12 + 20;
			// header and trailer sizes.
			foreach (DfsPackFile oldPack in packsBefore) {
				IPackIndex oldIdx = oldPack.GetPackIndex(ctx);
				IPackReverseIndex oldRevIdx = oldPack.GetReverseIdx(ctx);
				long maxOffset = oldPack.PackDescription.GetFileSize(PackExt.Pack) - 20;
				// pack size - trailer size.
				foreach (IPackIndex.MutableEntry ent in oldIdx) {
					pm.Update(1);
					ObjectId id = ent.ToObjectId();
					if (pool.LookupOrNull(id) != null || AnyPackHas(id)) {
						continue;
					}
					long offset = ent.Offset;
					int type = oldPack.GetObjectType(ctx, offset);
					pw.AddObject(pool.LookupAny(id, type));
					long objSize = oldRevIdx.FindNextOffset(offset, maxOffset) - offset;
					estimatedPackSize += objSize;
				}
			}
			pm.EndTask();
			if (0 < pw.ObjectCount) {
				WritePack(DfsObjDatabase.PackSource.UnreachableGarbage, pw, pm, estimatedPackSize);
			}
		}
	}

	private bool AnyPackHas(AnyObjectId id) {
		foreach (IObjectIdSet packedObjs in newPackObj) {
			if (packedObjs.Contains(id)) {
				return true;
			}
		}
		return false;
	}

	private static bool IsHead(IRef @ref) {
		return @ref.Name.StartsWithOrdinal(Constants.RHeads);
	}

	private static bool IsTag(IRef @ref) {
		return @ref.Name.StartsWithOrdinal(Constants.RTags);
	}

	private int ObjectsBefore() {
		int cnt = 0;
		foreach (DfsPackFile p in packsBefore) {
			cnt += (int)p.PackDescription.ObjectCount;
		}
		return cnt;
	}

	private PackWriter NewPackWriter() {
		PackWriter pw = new PackWriter(packConfig, ctx);
		pw.IsDeltaBaseAsOffset = true;
		pw.IsReuseDeltaCommits = false;
		return pw;
	}

	private long EstimateGcPackSize(DfsObjDatabase.PackSource first, params DfsObjDatabase.PackSource[] rest) {
		EnumSet<DfsObjDatabase.PackSource> sourceSet = EnumSet.Of<DfsObjDatabase.PackSource>(first, rest);
		// Every pack file contains 12 bytes of header and 20 bytes of trailer.
		// Include the final pack file header and trailer size here and ignore
		// the same from individual pack files.
		long size = 32;
		foreach (DfsPackDescription pack in SourcePacks) {
			if (sourceSet.Contains(pack.PackSource)) {
				size += pack.GetFileSize(PackExt.Pack) - 32;
			}
		}
		return size;
	}

	private DfsPackDescription WritePack(DfsObjDatabase.PackSource source, PackWriter pw, IProgressMonitor pm, long estimatedPackSize) {
		DfsPackDescription pack = repo.ObjectDatabase.NewPack(source, estimatedPackSize);
		if (source == DfsObjDatabase.PackSource.Gc && reftableConfig != null) {
			WriteReftable(pack);
		}
		if (source == DfsObjDatabase.PackSource.Gc) {
			WriteCommitGraph(pack, pm);
		}
		using (DfsOutputStream @out = objdb.WriteFile(pack, PackExt.Pack))
		{
			pw.WritePack(pm, pm, @out);
			pack.AddFileExt(PackExt.Pack);
			pack.SetBlockSize(PackExt.Pack, @out.BlockSize());
		}
		pw.WriteIndex(objdb.GetPackIndexWriter(pack, pw.IndexVersion));
		if (source != DfsObjDatabase.PackSource.UnreachableGarbage && packConfig.MinBytesForObjSizeIndex >= 0) {
			using (DfsOutputStream @out = objdb.WriteFile(pack, PackExt.ObjectSizeIndex))
			{
				CountingOutputStream cnt = new CountingOutputStream(@out);
				pw.WriteObjectSizeIndex(cnt);
				pack.AddFileExt(PackExt.ObjectSizeIndex);
				pack.SetFileSize(PackExt.ObjectSizeIndex, cnt.Count);
				pack.SetBlockSize(PackExt.ObjectSizeIndex, @out.BlockSize());
			}
		}
		if (pw.PrepareBitmapIndex(pm)) {
			pw.WriteBitmapIndex(objdb.GetPackBitmapIndexWriter(pack));
		}
		PackStatistics stats = pw.Statistics;
		pack.SetPackStats(stats);
		pack.SetLastModified(startTime.ToEpochMilli());
		newPackDesc.Add(pack);
		newPackStats.Add(stats);
		newPackObj.Add(pw.GetObjectSet());
		return pack;
	}

	private void WriteReftable() {
		if (reftableConfig != null) {
			DfsPackDescription pack = objdb.NewPack(DfsObjDatabase.PackSource.Gc);
			newPackDesc.Add(pack);
			newPackStats.Add(null);
			WriteReftable(pack);
		}
	}

	private void WriteReftable(DfsPackDescription pack) {
		if (convertToReftable && !HasGcReftable()) {
			WriteReftable(pack, refsBefore);
			return;
		}
		using (DfsReftableStack stack = DfsReftableStack.Open(ctx, reftablesBefore))
		using (DfsOutputStream @out = objdb.WriteFile(pack, PackExt.Reftable))
		{
			ReftableCompactor compact = new ReftableCompactor(@out);
			compact.AddAll(stack.Readers());
			compact.SetIncludeDeletes(includeDeletes);
			compact.SetConfig(DfsPackCompactor.ConfigureReftable(reftableConfig, @out));
			if (refLogExpire != null) {
				compact.SetReflogExpireOldestReflogTimeMillis(refLogExpire.ToEpochMilli());
			}
			compact.Compact();
			pack.AddFileExt(PackExt.Reftable);
			pack.SetReftableStats(compact.Stats);
		}
	}

	private bool HasGcReftable() {
		foreach (DfsReftable table in reftablesBefore) {
			if (table.PackDescription.PackSource == DfsObjDatabase.PackSource.Gc) {
				return true;
			}
		}
		return false;
	}

	private void WriteReftable(DfsPackDescription pack, Collection<IRef> refs) {
		using (DfsOutputStream @out = objdb.WriteFile(pack, PackExt.Reftable))
		{
			ReftableConfig cfg = DfsPackCompactor.ConfigureReftable(reftableConfig, @out);
			ReftableWriter writer = (new ReftableWriter(cfg, @out)).SetMinUpdateIndex(reftableInitialMinUpdateIndex).SetMaxUpdateIndex(reftableInitialMaxUpdateIndex).Begin().SortAndWriteRefs(refs).Finish();
			pack.AddFileExt(PackExt.Reftable);
			pack.SetReftableStats(writer.GetStats());
		}
	}

	private void WriteCommitGraph(DfsPackDescription pack, IProgressMonitor pm) {
		if (!writeCommitGraph || !objdb.ShallowCommits.IsEmpty()) {
			return;
		}
		using (DfsOutputStream @out = objdb.WriteFile(pack, PackExt.CommitGraph))
		using (RevWalk pool = new RevWalk(ctx))
		{
			GraphCommits gcs = GraphCommits.FromWalk(pm, allHeadsAndTags, pool);
			CountingOutputStream cnt = new CountingOutputStream(@out);
			CommitGraphWriter writer = new CommitGraphWriter(gcs, writeBloomFilter);
			CommitGraphWriter.Stats stats = writer.Write(pm, cnt);
			pack.AddFileExt(PackExt.CommitGraph);
			pack.SetFileSize(PackExt.CommitGraph, cnt.Count);
			pack.SetBlockSize(PackExt.CommitGraph, @out.BlockSize());
			pack.SetCommitGraphStats(stats);
		}
	}
}
