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
using JGitText = NGit.Internal.JGitText;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ObjectIdSet = NGit.ObjectIdSet;
using PackConfig = NGit.Storage.Pack.PackConfig;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackIndex = NGit.Internal.Storage.File.PackIndex;
using PackReverseIndex = NGit.Internal.Storage.File.PackReverseIndex;
using PackStatistics = NGit.Storage.Pack.PackStatistics;
using PackWriter = NGit.Internal.Storage.Pack.PackWriter;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using RefDatabase = NGit.RefDatabase;
using ReftableCompactor = NGit.Internal.Storage.Reftable.ReftableCompactor;
using ReftableConfig = NGit.Internal.Storage.Reftable.ReftableConfig;
using ReftableReader = NGit.Internal.Storage.Reftable.ReftableReader;
using ReftableWriter = NGit.Internal.Storage.Reftable.ReftableWriter;
using RevWalk = NGit.Revwalk.RevWalk;
using SystemReader = NGit.Util.SystemReader;

/*
 * Repack and garbage collect a repository.
 */
public class DfsGarbageCollector {
	private readonly DfsRepository repo;

	private readonly RefDatabase refdb;

	private readonly DfsObjDatabase objdb;

	private readonly List<DfsPackDescription> newPackDesc;

	private readonly List<PackStatistics> newPackStats;

	private readonly List<ObjectIdSet> newPackObj;

	private DfsReader ctx;

	private PackConfig packConfig;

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

	private Collection<Ref> refsBefore;

	private Set<ObjectId> allHeadsAndTags;

	private Set<ObjectId> allTags;

	private Set<ObjectId> nonHeads;

	private Set<ObjectId> tagTargets;

	private Instant refLogExpire;

	/*
	 * Initialize a garbage collector.
	 *
	 * @param repository
	 *            repository objects to be packed will be read from.
	 */
	public DfsGarbageCollector(DfsRepository repository) {
		repo = repository;
		refdb = repo.GetRefDatabase();
		objdb = repo.GetObjectDatabase();
		newPackDesc = new ArrayList<DfsPackDescription>(4);
		newPackStats = new ArrayList<PackStatistics>(4);
		newPackObj = new ArrayList<ObjectIdSet>(4);
		packConfig = new PackConfig(repo);
		packConfig.SetIndexVersion(2);
	}

	/*
	 * Get configuration used to generate the new pack file.
	 *
	 * @return configuration used to generate the new pack file.
	 */
	public virtual PackConfig GetPackConfig() {
		return packConfig;
	}

	/*
	 * Set the new configuration to use when creating the pack file.
	 *
	 * @param newConfig
	 *            the new configuration to use when creating the pack file.
	 * @return {@code this}
	 */
	public virtual DfsGarbageCollector SetPackConfig(PackConfig newConfig) {
		packConfig = newConfig;
		return this;
	}

	/*
	 * Set configuration to write a reftable.
	 *
	 * @param cfg
	 *            configuration to write a reftable. Reftable writing is
	 *            disabled (default) when {@code cfg} is {@code null}.
	 * @return {@code this}
	 */
	public virtual DfsGarbageCollector SetReftableConfig(ReftableConfig cfg) {
		reftableConfig = cfg;
		return this;
	}

	/*
	 * Whether the garbage collector should convert references to reftable.
	 *
	 * @param convert
	 *            if {@code true}, {@link #setReftableConfig(ReftableConfig)}
	 *            has been set non-null, and a GC reftable doesn't yet exist,
	 *            the garbage collector will make one by scanning the existing
	 *            references, and writing a new reftable. Default is
	 *            {@code true}.
	 * @return {@code this}
	 */
	public virtual DfsGarbageCollector SetConvertToReftable(bool convert) {
		convertToReftable = convert;
		return this;
	}

	/*
	 * Whether the garbage collector will include tombstones for deleted
	 * references in the reftable.
	 *
	 * @param include
	 *            if {@code true}, the garbage collector will include tombstones
	 *            for deleted references in the reftable. Default is
	 *            {@code false}.
	 * @return {@code this}
	 */
	public virtual DfsGarbageCollector SetIncludeDeletes(bool include) {
		includeDeletes = include;
		return this;
	}

	/*
	 * Set minUpdateIndex for the initial reftable created during conversion.
	 *
	 * @param u
	 *            minUpdateIndex for the initial reftable created by scanning
	 *            {@link org.eclipse.jgit.internal.storage.dfs.DfsRefDatabase#getRefs(String)}.
	 *            Ignored unless caller has also set
	 *            {@link #setReftableConfig(ReftableConfig)}. Defaults to
	 *            {@code 1}. Must be {@code u >= 0}.
	 * @return {@code this}
	 */
	public virtual DfsGarbageCollector SetReftableInitialMinUpdateIndex(long u) {
		reftableInitialMinUpdateIndex = JavaMath.Max(u, 0);
		return this;
	}

	/*
	 *  Set time limit to the reflog history.
	 *  <p>
	 *  Garbage Collector prunes entries from reflog history older than {@code refLogExpire}
	 *  <p>
	 *
	 * @param refLogExpire
	 *            instant in time which defines refLog expiration
	 * @return {@code this}
	 */
	public virtual DfsGarbageCollector SetRefLogExpire(Instant refLogExpire) {
		this.refLogExpire = refLogExpire;
		return this;
	}

	/*
	 * Set maxUpdateIndex for the initial reftable created during conversion.
	 *
	 * @param u
	 *            maxUpdateIndex for the initial reftable created by scanning
	 *            {@link org.eclipse.jgit.internal.storage.dfs.DfsRefDatabase#getRefs(String)}.
	 *            Ignored unless caller has also set
	 *            {@link #setReftableConfig(ReftableConfig)}. Defaults to
	 *            {@code 1}. Must be {@code u >= 0}.
	 * @return {@code this}
	 */
	public virtual DfsGarbageCollector SetReftableInitialMaxUpdateIndex(long u) {
		reftableInitialMaxUpdateIndex = JavaMath.Max(0, u);
		return this;
	}

	/*
	 * Get coalesce garbage limit
	 *
	 * @return coalesce garbage limit, packs smaller than this size will be
	 *         repacked.
	 */
	public virtual long GetCoalesceGarbageLimit() {
		return coalesceGarbageLimit;
	}

	/*
	 * Set the byte size limit for garbage packs to be repacked.
	 * <p>
	 * Any UNREACHABLE_GARBAGE pack smaller than this limit will be repacked at
	 * the end of the run. This allows the garbage collector to coalesce
	 * unreachable objects into a single file.
	 * <p>
	 * If an UNREACHABLE_GARBAGE pack is already larger than this limit it will
	 * be left alone by the garbage collector. This avoids unnecessary disk IO
	 * reading and copying the objects.
	 * <p>
	 * If limit is set to 0 the UNREACHABLE_GARBAGE coalesce is disabled.<br>
	 * If limit is set to {@link java.lang.Long#MAX_VALUE}, everything is
	 * coalesced.
	 * <p>
	 * Keeping unreachable garbage prevents race conditions with repository
	 * changes that may suddenly need an object whose only copy was stored in
	 * the UNREACHABLE_GARBAGE pack.
	 *
	 * @param limit
	 *            size in bytes.
	 * @return {@code this}
	 */
	public virtual DfsGarbageCollector SetCoalesceGarbageLimit(long limit) {
		coalesceGarbageLimit = limit;
		return this;
	}

	/*
	 * Get time to live for garbage packs.
	 *
	 * @return garbage packs older than this limit (in milliseconds) will be
	 *         pruned as part of the garbage collection process if the value is
	 *         &gt; 0, otherwise garbage packs are retained.
	 */
	public virtual long GetGarbageTtlMillis() {
		return garbageTtlMillis;
	}

	/*
	 * Set the time to live for garbage objects.
	 * <p>
	 * Any UNREACHABLE_GARBAGE older than this limit will be pruned at the end
	 * of the run.
	 * <p>
	 * If timeToLiveMillis is set to 0, UNREACHABLE_GARBAGE purging is disabled.
	 *
	 * @param ttl
	 *            Time to live whatever unit is specified.
	 * @param unit
	 *            The specified time unit.
	 * @return {@code this}
	 */
	public virtual DfsGarbageCollector SetGarbageTtl(long ttl, TimeUnit unit) {
		garbageTtlMillis = unit.ToMillis(ttl);
		return this;
	}

	/*
	 * Toggle commit graph generation.
	 * <p>
	 * False by default.
	 *
	 * @param enable
	 *            Allow/Disallow commit graph generation.
	 * @return {@code this}
	 */
	public virtual DfsGarbageCollector SetWriteCommitGraph(bool enable) {
		writeCommitGraph = enable;
		return this;
	}

	/*
	 * Toggle bloom filter generation.
	 * <p>
	 * False by default.
	 *
	 * @param enable
	 *            Whether bloom filter generation is enabled
	 * @return {@code this}
	 */
	public virtual DfsGarbageCollector SetWriteBloomFilter(bool enable) {
		writeBloomFilter = enable;
		return this;
	}

	/*
	 * Create a single new pack file containing all of the live objects.
	 * <p>
	 * This method safely decides which packs can be expired after the new pack
	 * is created by validating the references have not been modified in an
	 * incompatible way.
	 *
	 * @param pm
	 *            progress monitor to receive updates on as packing may take a
	 *            while, depending on the size of the repository.
	 * @return true if the repack was successful without race conditions. False
	 *         if a race condition was detected and the repack should be run
	 *         again later.
	 * @throws java.io.IOException
	 *             a new pack cannot be created.
	 */
	public virtual bool Pack(ProgressMonitor pm) {
		if (pm == null) {
			pm = NullProgressMonitor.INSTANCE;
		}
		if (packConfig.GetIndexVersion() != 2) {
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
			foreach (Ref @ref in refsBefore) {
				if (@ref.IsSymbolic() || @ref.GetObjectId() == null) {
					continue;
				}
				if (IsHead(@ref)) {
					allHeads.Add(@ref.GetObjectId());
				}
				else if (IsTag(@ref)) {
					allTags.Add(@ref.GetObjectId());
				}
				else {
					nonHeads.Add(@ref.GetObjectId());
				}
				if (@ref.GetPeeledObjectId() != null) {
					tagTargets.Add(@ref.GetPeeledObjectId());
				}
			}
			// Don't exclude tags that are also branch tips.
			allTags.RemoveAll(allHeads);
			allHeadsAndTags.AddAll(allHeads);
			allHeadsAndTags.AddAll(allTags);
			// Hoist all branch tips and tags earlier in the pack file
			tagTargets.AddAll(allHeadsAndTags);
			// Combine the GC_REST objects into the GC pack if requested
			if (packConfig.GetSinglePack()) {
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

	private Collection<Ref> GetAllRefs() {
		Collection<Ref> refs = refdb.GetRefs();
		List<Ref> addl = refdb.GetAdditionalRefs();
		if (!addl.IsEmpty()) {
			List<Ref> all = new ArrayList<Ref>(refs.Size() + addl.Size());
			all.AddAll(refs);
			// add additional refs which start with refs/
			foreach (Ref r in addl) {
				if (r.GetName().StartsWithOrdinal(Constants.R_REFS)) {
					all.Add(r);
				}
			}
			return all;
		}
		return refs;
	}

	private void ReadPacksBefore() {
		DfsPackFile[] rawPacks = objdb.GetPacks();
		List<DfsPackFile> packs = GetPlainPacks(rawPacks);
		packsBefore = new ArrayList<DfsPackFile>(packs.Size());
		expiredGarbagePacks = new ArrayList<DfsPackFile>(packs.Size());
		long now = SystemReader.GetInstance().Now().ToEpochMilli();
		foreach (DfsPackFile p in packs) {
			DfsPackDescription d = p.GetPackDescription();
			if (d.GetPackSource() != DfsObjDatabase.PackSource.UNREACHABLE_GARBAGE) {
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
				plainPacks.AddAll(midxPack.GetCoveredPacks());
				if (midxPack.GetMultipackIndexBase() != null) {
					pending.Add(midxPack.GetMultipackIndexBase());
				}
			}
			else {
				plainPacks.Add(pack);
			}
		}
		return plainPacks;
	}

	private void ReadReftablesBefore() {
		DfsReftable[] tables = objdb.GetReftables();
		reftablesBefore = new ArrayList<DfsReftable>(Arrays.AsList<DfsReftable>(tables));
	}

	private bool PackIsExpiredGarbage(DfsPackDescription d, long now) {
		// Consider the garbage pack as expired when it's older than
		// garbagePackTtl. This check gives concurrent inserter threads
		// sufficient time to identify an object is not in the graph and should
		// have a new copy written, rather than relying on something from an
		// UNREACHABLE_GARBAGE pack.
		return d.GetPackSource() == DfsObjDatabase.PackSource.UNREACHABLE_GARBAGE && garbageTtlMillis > 0 && now - d.GetLastModified() >= garbageTtlMillis;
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
		if (d.GetPackSource() != DfsObjDatabase.PackSource.UNREACHABLE_GARBAGE || d.GetFileSize(PackExt.PACK) >= coalesceGarbageLimit) {
			return false;
		}
		if (garbageTtlMillis == 0) {
			return true;
		}
		long lastModified = d.GetLastModified();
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
		Calendar cal = new GregorianCalendar(SystemReader.GetInstance().GetTimeZone());
		cal.SetTimeInMillis(timeInMillis);
		cal.Set(Calendar.HOUR_OF_DAY, 0);
		cal.Set(Calendar.MINUTE, 0);
		cal.Set(Calendar.SECOND, 0);
		cal.Set(Calendar.MILLISECOND, 0);
		return cal.GetTimeInMillis();
	}

	/*
	 * Get all of the source packs that fed into this compaction.
	 *
	 * @return all of the source packs that fed into this compaction.
	 */
	public virtual Set<DfsPackDescription> GetSourcePacks() {
		return ToPrune();
	}

	/*
	 * Get new packs created by this compaction.
	 *
	 * @return new packs created by this compaction.
	 */
	public virtual List<DfsPackDescription> GetNewPacks() {
		return newPackDesc;
	}

	/*
	 * Get statistics corresponding to the {@link #getNewPacks()}.
	 * <p>
	 * The elements can be null if the stat is not available for the pack file.
	 *
	 * @return statistics corresponding to the {@link #getNewPacks()}.
	 */
	public virtual List<PackStatistics> GetNewPackStatistics() {
		return newPackStats;
	}

	private Set<DfsPackDescription> ToPrune() {
		Set<DfsPackDescription> toPrune = new HashSet<DfsPackDescription>();
		foreach (DfsPackFile pack in packsBefore) {
			toPrune.Add(pack.GetPackDescription());
		}
		if (reftableConfig != null) {
			foreach (DfsReftable table in reftablesBefore) {
				toPrune.Add(table.GetPackDescription());
			}
		}
		foreach (DfsPackFile pack in expiredGarbagePacks) {
			toPrune.Add(pack.GetPackDescription());
		}
		return toPrune;
	}

	private void PackHeads(ProgressMonitor pm) {
		if (allHeadsAndTags.IsEmpty()) {
			WriteReftable();
			return;
		}
		using (PackWriter pw = NewPackWriter())
		{
			pw.SetTagTargets(tagTargets);
			pw.PreparePack(pm, allHeadsAndTags, PackWriter.NONE, PackWriter.NONE, allTags);
			if (0 < pw.GetObjectCount()) {
				long estSize = EstimateGcPackSize(DfsObjDatabase.PackSource.INSERT, DfsObjDatabase.PackSource.RECEIVE, DfsObjDatabase.PackSource.COMPACT, DfsObjDatabase.PackSource.GC);
				WritePack(DfsObjDatabase.PackSource.GC, pw, pm, estSize);
			}
			else {
				WriteReftable();
			}
		}
	}

	private void PackRest(ProgressMonitor pm) {
		if (nonHeads.IsEmpty()) {
			return;
		}
		using (PackWriter pw = NewPackWriter())
		{
			foreach (ObjectIdSet packedObjs in newPackObj) {
				pw.ExcludeObjects(packedObjs);
			}
			pw.PreparePack(pm, nonHeads, allHeadsAndTags);
			if (0 < pw.GetObjectCount()) {
				WritePack(DfsObjDatabase.PackSource.GC_REST, pw, pm, EstimateGcPackSize(DfsObjDatabase.PackSource.INSERT, DfsObjDatabase.PackSource.RECEIVE, DfsObjDatabase.PackSource.COMPACT, DfsObjDatabase.PackSource.GC_REST));
			}
		}
	}

	private void PackGarbage(ProgressMonitor pm) {
		PackConfig cfg = new PackConfig(packConfig);
		cfg.SetReuseDeltas(true);
		cfg.SetReuseObjects(true);
		cfg.SetDeltaCompress(false);
		cfg.SetBuildBitmaps(false);
		cfg.SetWriteReverseIndex(false);
		using (PackWriter pw = new PackWriter(cfg, ctx))
		using (RevWalk pool = new RevWalk(ctx))
		{
			pw.SetDeltaBaseAsOffset(true);
			pw.SetReuseDeltaCommits(true);
			pm.BeginTask(JGitText.Get().findingGarbage, ObjectsBefore());
			long estimatedPackSize = 12 + 20;
			// header and trailer sizes.
			foreach (DfsPackFile oldPack in packsBefore) {
				PackIndex oldIdx = oldPack.GetPackIndex(ctx);
				PackReverseIndex oldRevIdx = oldPack.GetReverseIdx(ctx);
				long maxOffset = oldPack.GetPackDescription().GetFileSize(PackExt.PACK) - 20;
				// pack size - trailer size.
				foreach (PackIndex.MutableEntry ent in oldIdx) {
					pm.Update(1);
					ObjectId id = ent.ToObjectId();
					if (pool.LookupOrNull(id) != null || AnyPackHas(id)) {
						continue;
					}
					long offset = ent.GetOffset();
					int type = oldPack.GetObjectType(ctx, offset);
					pw.AddObject(pool.LookupAny(id, type));
					long objSize = oldRevIdx.FindNextOffset(offset, maxOffset) - offset;
					estimatedPackSize += objSize;
				}
			}
			pm.EndTask();
			if (0 < pw.GetObjectCount()) {
				WritePack(DfsObjDatabase.PackSource.UNREACHABLE_GARBAGE, pw, pm, estimatedPackSize);
			}
		}
	}

	private bool AnyPackHas(AnyObjectId id) {
		foreach (ObjectIdSet packedObjs in newPackObj) {
			if (packedObjs.Contains(id)) {
				return true;
			}
		}
		return false;
	}

	private static bool IsHead(Ref @ref) {
		return @ref.GetName().StartsWithOrdinal(Constants.R_HEADS);
	}

	private static bool IsTag(Ref @ref) {
		return @ref.GetName().StartsWithOrdinal(Constants.R_TAGS);
	}

	private int ObjectsBefore() {
		int cnt = 0;
		foreach (DfsPackFile p in packsBefore) {
			cnt += (int)p.GetPackDescription().GetObjectCount();
		}
		return cnt;
	}

	private PackWriter NewPackWriter() {
		PackWriter pw = new PackWriter(packConfig, ctx);
		pw.SetDeltaBaseAsOffset(true);
		pw.SetReuseDeltaCommits(false);
		return pw;
	}

	private long EstimateGcPackSize(DfsObjDatabase.PackSource first, params DfsObjDatabase.PackSource[] rest) {
		EnumSet<DfsObjDatabase.PackSource> sourceSet = EnumSet.Of<DfsObjDatabase.PackSource>(first, rest);
		// Every pack file contains 12 bytes of header and 20 bytes of trailer.
		// Include the final pack file header and trailer size here and ignore
		// the same from individual pack files.
		long size = 32;
		foreach (DfsPackDescription pack in GetSourcePacks()) {
			if (sourceSet.Contains(pack.GetPackSource())) {
				size += pack.GetFileSize(PackExt.PACK) - 32;
			}
		}
		return size;
	}

	private DfsPackDescription WritePack(DfsObjDatabase.PackSource source, PackWriter pw, ProgressMonitor pm, long estimatedPackSize) {
		DfsPackDescription pack = repo.GetObjectDatabase().NewPack(source, estimatedPackSize);
		if (source == DfsObjDatabase.PackSource.GC && reftableConfig != null) {
			WriteReftable(pack);
		}
		if (source == DfsObjDatabase.PackSource.GC) {
			WriteCommitGraph(pack, pm);
		}
		using (DfsOutputStream @out = objdb.WriteFile(pack, PackExt.PACK))
		{
			pw.WritePack(pm, pm, @out);
			pack.AddFileExt(PackExt.PACK);
			pack.SetBlockSize(PackExt.PACK, @out.BlockSize());
		}
		pw.WriteIndex(objdb.GetPackIndexWriter(pack, pw.GetIndexVersion()));
		if (source != DfsObjDatabase.PackSource.UNREACHABLE_GARBAGE && packConfig.GetMinBytesForObjSizeIndex() >= 0) {
			using (DfsOutputStream @out = objdb.WriteFile(pack, PackExt.OBJECT_SIZE_INDEX))
			{
				CountingOutputStream cnt = new CountingOutputStream(@out);
				pw.WriteObjectSizeIndex(cnt);
				pack.AddFileExt(PackExt.OBJECT_SIZE_INDEX);
				pack.SetFileSize(PackExt.OBJECT_SIZE_INDEX, cnt.GetCount());
				pack.SetBlockSize(PackExt.OBJECT_SIZE_INDEX, @out.BlockSize());
			}
		}
		if (pw.PrepareBitmapIndex(pm)) {
			pw.WriteBitmapIndex(objdb.GetPackBitmapIndexWriter(pack));
		}
		PackStatistics stats = pw.GetStatistics();
		pack.SetPackStats(stats);
		pack.SetLastModified(startTime.ToEpochMilli());
		newPackDesc.Add(pack);
		newPackStats.Add(stats);
		newPackObj.Add(pw.GetObjectSet());
		return pack;
	}

	private void WriteReftable() {
		if (reftableConfig != null) {
			DfsPackDescription pack = objdb.NewPack(DfsObjDatabase.PackSource.GC);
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
		using (DfsOutputStream @out = objdb.WriteFile(pack, PackExt.REFTABLE))
		{
			ReftableCompactor compact = new ReftableCompactor(@out);
			compact.AddAll(stack.Readers());
			compact.SetIncludeDeletes(includeDeletes);
			compact.SetConfig(DfsPackCompactor.ConfigureReftable(reftableConfig, @out));
			if (refLogExpire != null) {
				compact.SetReflogExpireOldestReflogTimeMillis(refLogExpire.ToEpochMilli());
			}
			compact.Compact();
			pack.AddFileExt(PackExt.REFTABLE);
			pack.SetReftableStats(compact.GetStats());
		}
	}

	private bool HasGcReftable() {
		foreach (DfsReftable table in reftablesBefore) {
			if (table.GetPackDescription().GetPackSource() == DfsObjDatabase.PackSource.GC) {
				return true;
			}
		}
		return false;
	}

	private void WriteReftable(DfsPackDescription pack, Collection<Ref> refs) {
		using (DfsOutputStream @out = objdb.WriteFile(pack, PackExt.REFTABLE))
		{
			ReftableConfig cfg = DfsPackCompactor.ConfigureReftable(reftableConfig, @out);
			ReftableWriter writer = (new ReftableWriter(cfg, @out)).SetMinUpdateIndex(reftableInitialMinUpdateIndex).SetMaxUpdateIndex(reftableInitialMaxUpdateIndex).Begin().SortAndWriteRefs(refs).Finish();
			pack.AddFileExt(PackExt.REFTABLE);
			pack.SetReftableStats(writer.GetStats());
		}
	}

	private void WriteCommitGraph(DfsPackDescription pack, ProgressMonitor pm) {
		if (!writeCommitGraph || !objdb.GetShallowCommits().IsEmpty()) {
			return;
		}
		using (DfsOutputStream @out = objdb.WriteFile(pack, PackExt.COMMIT_GRAPH))
		using (RevWalk pool = new RevWalk(ctx))
		{
			GraphCommits gcs = GraphCommits.FromWalk(pm, allHeadsAndTags, pool);
			CountingOutputStream cnt = new CountingOutputStream(@out);
			CommitGraphWriter writer = new CommitGraphWriter(gcs, writeBloomFilter);
			CommitGraphWriter.Stats stats = writer.Write(pm, cnt);
			pack.AddFileExt(PackExt.COMMIT_GRAPH);
			pack.SetFileSize(PackExt.COMMIT_GRAPH, cnt.GetCount());
			pack.SetBlockSize(PackExt.COMMIT_GRAPH, @out.BlockSize());
			pack.SetCommitGraphStats(stats);
		}
	}
}
