/*
 * Copyright (C) 2011, 2013 Google Inc., and others. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using CommitGraphWriter = NGit.Internal.Storage.Commitgraph.CommitGraphWriter;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackStatistics = NGit.Storage.Pack.PackStatistics;
using ReftableWriter = NGit.Internal.Storage.Reftable.ReftableWriter;

/*
 * Description of a DFS stored pack/index file.
 * <p>
 * Implementors may extend this class and add additional data members.
 * <p>
 * Instances of this class are cached with the DfsPackFile, and should not be
 * modified once initialized and presented to the JGit DFS library.
 */
public class DfsPackDescription {
	/*
	 * Comparator for packs when looking up objects in indexes.
	 * <p>
	 * This comparator tries to position packs in the order readers should examine
	 * them when looking for objects by SHA-1. The default tries to sort packs
	 * with more recent modification dates before older packs, and packs with
	 * fewer objects before packs with more objects.
	 * <p>
	 * Uses {@link PackSource#DEFAULT_COMPARATOR} for the portion of comparison
	 * where packs are sorted by source.
	 *
	 * @return comparator.
	 */
	public static Comparator<DfsPackDescription> ObjectLookupComparator() {
		return ObjectLookupComparator(DfsObjDatabase.PackSource.DEFAULT_COMPARATOR);
	}

	/*
	 * Comparator for packs when looking up objects in indexes.
	 * <p>
	 * This comparator tries to position packs in the order readers should examine
	 * them when looking for objects by SHA-1. The default tries to sort packs
	 * with more recent modification dates before older packs, and packs with
	 * fewer objects before packs with more objects.
	 *
	 * @param packSourceComparator
	 *            comparator for the {@link PackSource}, used as the first step in
	 *            comparison.
	 * @return comparator.
	 */
	public static Comparator<DfsPackDescription> ObjectLookupComparator(Comparator<DfsObjDatabase.PackSource> packSourceComparator) {
		return Comparator.Comparing<DfsPackDescription, DfsObjDatabase.PackSource>(new FunctionLambda<DfsPackDescription, DfsObjDatabase.PackSource>((a0_) => a0_.GetPackSource()), packSourceComparator).ThenComparing(new ComparatorLambda<DfsPackDescription>((a, b) => {
			DfsObjDatabase.PackSource @as = a.GetPackSource();
			DfsObjDatabase.PackSource bs = b.GetPackSource();
			// Tie break GC type packs by smallest first. There should be at most
			// one of each source, but when multiple exist concurrent GCs may have
			// run. Preferring the smaller file selects higher quality delta
			// compression, placing less demand on the DfsBlockCache.
			if (@as == bs && IsGC(@as)) {
				int cmp = Long.Signum(a.GetFileSize(PackExt.PACK) - b.GetFileSize(PackExt.PACK));
				if (cmp != 0) {
					return cmp;
				}
			}
			// Newer packs should sort first.
			int cmp_1 = Long.Signum(b.GetLastModified() - a.GetLastModified());
			if (cmp_1 != 0) {
				return cmp_1;
			}
			// Break ties on smaller index. Readers may get lucky and find
			// the object they care about in the smaller index. This also pushes
			// big historical packs to the end of the list, due to more objects.
			return Long.Signum(a.GetObjectCount() - b.GetObjectCount());
		}));
	}

	internal static Comparator<DfsPackDescription> ReftableComparator() {
		return new ComparatorLambda<DfsPackDescription>((a, b) => {
			// GC, COMPACT reftables first by reversing default order.
			int c = DfsObjDatabase.PackSource.DEFAULT_COMPARATOR.Reversed().Compare(a.GetPackSource(), b.GetPackSource());
			if (c != 0) {
				return c;
			}
			// Lower maxUpdateIndex first.
			c = Long.Signum(a.GetMaxUpdateIndex() - b.GetMaxUpdateIndex());
			if (c != 0) {
				return c;
			}
			// Older reftable first.
			return Long.Signum(a.GetLastModified() - b.GetLastModified());
		});
	}

	internal static Comparator<DfsPackDescription> ReuseComparator() {
		return new ComparatorLambda<DfsPackDescription>((a, b) => {
			DfsObjDatabase.PackSource @as = a.GetPackSource();
			DfsObjDatabase.PackSource bs = b.GetPackSource();
			if (@as == bs && IsGC(@as)) {
				// Push smaller GC files last; these likely have higher quality
				// delta compression and the contained representation should be
				// favored over other files.
				return Long.Signum(b.GetFileSize(PackExt.PACK) - a.GetFileSize(PackExt.PACK));
			}
			// DfsPackDescription.compareTo already did a reasonable sort.
			// Rely on Arrays.sort being stable, leaving equal elements.
			return 0;
		});
	}

	private readonly DfsRepositoryDescription repoDesc;

	private readonly string packName;

	private DfsObjDatabase.PackSource packSource;

	private long lastModified;

	private long[] sizeMap;

	private int[] blockSizeMap;

	private long objectCount;

	private long deltaCount;

	private long minUpdateIndex;

	private long maxUpdateIndex;

	private PackStatistics packStats;

	private ReftableWriter.Stats refStats;

	private CommitGraphWriter.Stats commitGraphStats;

	private DfsMidxWriter.Stats midxStats;

	private int extensions;

	private int indexVersion;

	private long estimatedPackSize;

	// Packs required by this pack (because it is e.g. a multipack index)
	private List<DfsPackDescription> coveredPacks = Collections.EmptyList<DfsPackDescription>();

	private DfsPackDescription multiPackIndexBase;

	/*
	 * Initialize a description by pack name and repository.
	 * <p>
	 * The corresponding index file is assumed to exist. If this is not true
	 * implementors must extend the class and override
	 * {@link #getFileName(PackExt)}.
	 * <p>
	 * Callers should also try to fill in other fields if they are reasonably
	 * free to access at the time this instance is being initialized.
	 *
	 * @param name
	 *            name of the pack file. Must end with ".pack".
	 * @param repoDesc
	 *            description of the repo containing the pack file.
	 * @param packSource
	 *            the source of the pack.
	 */
	public DfsPackDescription(DfsRepositoryDescription repoDesc, string name, DfsObjDatabase.PackSource packSource) {
		this.repoDesc = repoDesc;
		int dot = name.LastIndexOfOrdinal('.');
		this.packName = (dot < 0) ? name : name.SubstringTo(0, dot);
		this.packSource = packSource;
		int extCnt = PackExt.Values().Length;
		sizeMap = new long[extCnt];
		blockSizeMap = new int[extCnt];
	}

	/*
	 * Get description of the repository.
	 *
	 * @return description of the repository.
	 */
	public virtual DfsRepositoryDescription GetRepositoryDescription() {
		return repoDesc;
	}

	/*
	 * Adds the pack file extension to the known list.
	 *
	 * @param ext
	 *            the file extension
	 */
	public virtual void AddFileExt(PackExt ext) {
		extensions |= ext.GetBit();
	}

	/*
	 * Whether the pack file extension is known to exist.
	 *
	 * @param ext
	 *            the file extension
	 * @return whether the pack file extension is known to exist.
	 */
	public virtual bool HasFileExt(PackExt ext) {
		return (extensions & ext.GetBit()) != 0;
	}

	/*
	 * The basic pack name (no extension) for this pack
	 *
	 * @return pack name
	 */
	public virtual string GetPackName() {
		return packName;
	}

	/*
	 * Get file name
	 *
	 * @param ext
	 *            the file extension
	 * @return name of the file.
	 */
	public virtual string GetFileName(PackExt ext) {
		return packName + '.' + ext.GetExtension();
	}

	/*
	 * Get cache key for use by the block cache.
	 *
	 * @param ext
	 *            the file extension.
	 * @return cache key for use by the block cache.
	 */
	public virtual DfsStreamKey GetStreamKey(PackExt ext) {
		return DfsStreamKey.Of(GetRepositoryDescription(), GetFileName(ext), ext);
	}

	/*
	 * Get the source of the pack.
	 *
	 * @return the source of the pack.
	 */
	public virtual DfsObjDatabase.PackSource GetPackSource() {
		return packSource;
	}

	/*
	 * Set the source of the pack.
	 *
	 * @param source
	 *            the source of the pack.
	 * @return {@code this}
	 */
	public virtual DfsPackDescription SetPackSource(DfsObjDatabase.PackSource source) {
		packSource = source;
		return this;
	}

	/*
	 * Get time the pack was created, in milliseconds.
	 *
	 * @return time the pack was created, in milliseconds.
	 */
	public virtual long GetLastModified() {
		return lastModified;
	}

	/*
	 * Set time the pack was created, in milliseconds.
	 *
	 * @param timeMillis
	 *            time the pack was created, in milliseconds. 0 if not known.
	 * @return {@code this}
	 */
	public virtual DfsPackDescription SetLastModified(long timeMillis) {
		lastModified = timeMillis;
		return this;
	}

	/*
	 * Get minUpdateIndex for the reftable, if present.
	 *
	 * @return minUpdateIndex for the reftable, if present.
	 */
	public virtual long GetMinUpdateIndex() {
		return minUpdateIndex;
	}

	/*
	 * Set minUpdateIndex for the reftable.
	 *
	 * @param min
	 *            minUpdateIndex for the reftable.
	 * @return {@code this}
	 */
	public virtual DfsPackDescription SetMinUpdateIndex(long min) {
		minUpdateIndex = min;
		return this;
	}

	/*
	 * Get maxUpdateIndex for the reftable, if present.
	 *
	 * @return maxUpdateIndex for the reftable, if present.
	 */
	public virtual long GetMaxUpdateIndex() {
		return maxUpdateIndex;
	}

	/*
	 * Set maxUpdateIndex for the reftable.
	 *
	 * @param max
	 *            maxUpdateIndex for the reftable.
	 * @return {@code this}
	 */
	public virtual DfsPackDescription SetMaxUpdateIndex(long max) {
		maxUpdateIndex = max;
		return this;
	}

	/*
	 * Set size of the file in bytes.
	 *
	 * @param ext
	 *            the file extension.
	 * @param bytes
	 *            size of the file in bytes. If 0 the file is not known and will
	 *            be determined on first read.
	 * @return {@code this}
	 */
	public virtual DfsPackDescription SetFileSize(PackExt ext, long bytes) {
		int i = ext.GetPosition();
		if (i >= sizeMap.Length) {
			sizeMap = Arrays.CopyOf(sizeMap, i + 1);
		}
		sizeMap[i] = JavaMath.Max(0, bytes);
		return this;
	}

	/*
	 * Get size of the file, in bytes.
	 *
	 * @param ext
	 *            the file extension.
	 * @return size of the file, in bytes. If 0 the file size is not yet known.
	 */
	public virtual long GetFileSize(PackExt ext) {
		int i = ext.GetPosition();
		return i < sizeMap.Length ? sizeMap[i] : 0;
	}

	/*
	 * Get total size of the pack, including indexes
	 *
	 * @return the size of the pack and all its extensions
	 */
	public virtual long GetTotalFileSize() {
		long result = 0;
		foreach (long sz in sizeMap) {
			result += sz;
		}
		return result;
	}

	/*
	 * Get blockSize of the file, in bytes.
	 *
	 * @param ext
	 *            the file extension.
	 * @return blockSize of the file, in bytes. If 0 the blockSize size is not
	 *         yet known and may be discovered when opening the file.
	 */
	public virtual int GetBlockSize(PackExt ext) {
		int i = ext.GetPosition();
		return i < blockSizeMap.Length ? blockSizeMap[i] : 0;
	}

	/*
	 * Set blockSize of the file, in bytes.
	 *
	 * @param ext
	 *            the file extension.
	 * @param blockSize
	 *            blockSize of the file, in bytes. If 0 the blockSize is not
	 *            known and will be determined on first read.
	 * @return {@code this}
	 */
	public virtual DfsPackDescription SetBlockSize(PackExt ext, int blockSize) {
		int i = ext.GetPosition();
		if (i >= blockSizeMap.Length) {
			blockSizeMap = Arrays.CopyOf(blockSizeMap, i + 1);
		}
		blockSizeMap[i] = JavaMath.Max(0, blockSize);
		return this;
	}

	/*
	 * Set estimated size of the .pack file in bytes.
	 *
	 * @param estimatedPackSize
	 *            estimated size of the .pack file in bytes. If 0 the pack file
	 *            size is unknown.
	 * @return {@code this}
	 */
	public virtual DfsPackDescription SetEstimatedPackSize(long estimatedPackSize) {
		this.estimatedPackSize = JavaMath.Max(0, estimatedPackSize);
		return this;
	}

	/*
	 * Get estimated size of the .pack file in bytes.
	 *
	 * @return estimated size of the .pack file in bytes. If 0 the pack file
	 *         size is unknown.
	 */
	public virtual long GetEstimatedPackSize() {
		return estimatedPackSize;
	}

	/*
	 * Get number of objects in the pack.
	 *
	 * @return number of objects in the pack.
	 */
	public virtual long GetObjectCount() {
		return objectCount;
	}

	/*
	 * Set number of objects in the pack.
	 *
	 * @param cnt
	 *            number of objects in the pack.
	 * @return {@code this}
	 */
	public virtual DfsPackDescription SetObjectCount(long cnt) {
		objectCount = JavaMath.Max(0, cnt);
		return this;
	}

	/*
	 * Get number of delta compressed objects in the pack.
	 *
	 * @return number of delta compressed objects in the pack.
	 */
	public virtual long GetDeltaCount() {
		return deltaCount;
	}

	/*
	 * Set number of delta compressed objects in the pack.
	 *
	 * @param cnt
	 *            number of delta compressed objects in the pack.
	 * @return {@code this}
	 */
	public virtual DfsPackDescription SetDeltaCount(long cnt) {
		deltaCount = JavaMath.Max(0, cnt);
		return this;
	}

	/*
	 * Get statistics from PackWriter, if the pack was built with it.
	 *
	 * @return statistics from PackWriter, if the pack was built with it.
	 *         Generally this is only available for packs created by
	 *         DfsGarbageCollector or DfsPackCompactor, and only when the pack
	 *         is being committed to the repository.
	 */
	public virtual PackStatistics GetPackStats() {
		return packStats;
	}

	internal virtual DfsPackDescription SetPackStats(PackStatistics stats) {
		this.packStats = stats;
		SetFileSize(PackExt.PACK, stats.GetTotalBytes());
		SetObjectCount(stats.GetTotalObjects());
		SetDeltaCount(stats.GetTotalDeltas());
		return this;
	}

	/*
	 * Get stats from the sibling reftable, if created.
	 *
	 * @return stats from the sibling reftable, if created.
	 */
	public virtual ReftableWriter.Stats GetReftableStats() {
		return refStats;
	}

	internal virtual void SetReftableStats(ReftableWriter.Stats stats) {
		this.refStats = stats;
		SetMinUpdateIndex(stats.MinUpdateIndex());
		SetMaxUpdateIndex(stats.MaxUpdateIndex());
		SetFileSize(PackExt.REFTABLE, stats.TotalBytes());
		SetBlockSize(PackExt.REFTABLE, stats.RefBlockSize());
	}

	/*
	 * Get stats from the sibling commit graph, if created.
	 *
	 * @return stats from the sibling commit graph, if created.
	 */
	public virtual CommitGraphWriter.Stats GetCommitGraphStats() {
		return commitGraphStats;
	}

	internal virtual void SetCommitGraphStats(CommitGraphWriter.Stats stats) {
		this.commitGraphStats = stats;
	}

	/*
	 * Get stats from writing the multipack index, if created.
	 *
	 * @return stats from writing the multipack index, if created.
	 */
	public virtual DfsMidxWriter.Stats GetMidxStats() {
		return midxStats;
	}

	internal virtual void SetMidxStats(DfsMidxWriter.Stats stats) {
		this.midxStats = stats;
	}

	/*
	 * Discard the pack statistics, if it was populated.
	 *
	 * @return {@code this}
	 */
	public virtual DfsPackDescription ClearPackStats() {
		packStats = null;
		refStats = null;
		return this;
	}

	/*
	 * Get the version of the index file written.
	 *
	 * @return the version of the index file written.
	 */
	public virtual int GetIndexVersion() {
		return indexVersion;
	}

	/*
	 * Set the version of the index file written.
	 *
	 * @param version
	 *            the version of the index file written.
	 * @return {@code this}
	 */
	public virtual DfsPackDescription SetIndexVersion(int version) {
		indexVersion = version;
		return this;
	}

	/*
	 * Packs "included" in this pack (e.g because this is a multi-pack index)
	 *
	 * @return descriptions of the packs which are included in this one. Empty
	 *         list if none. Never null.
	 */
	public virtual List<DfsPackDescription> GetCoveredPacks() {
		return new ArrayList<DfsPackDescription>(coveredPacks);
	}

	/*
	 * Set the list of packs required by this one (usually for multi-pack index)
	 *
	 * @param coveredPacks
	 *            list of pack names without extension
	 */
	public virtual void SetCoveredPacks<T0_>(List<T0_> coveredPacks) where T0_ : DfsPackDescription {
		if (coveredPacks == null) {
			throw new System.InvalidOperationException("Cannot set to null coveredPacks. Use empty list if needed.");
			//$NON-NLS-1$
		}
		this.coveredPacks = Collections.ListOf<DfsPackDescription>(coveredPacks);
	}

	/*
	 * The base if this multipack index
	 *
	 * @return the base of this multipack index
	 */
	public virtual DfsPackDescription GetMultiPackIndexBase() {
		return multiPackIndexBase;
	}

	/*
	 * Set the base of this multipack index
	 *
	 * @param desc
	 *            pack with the multipack index preceding this one
	 */
	public virtual void SetMultiPackIndexBase(DfsPackDescription desc) {
		this.multiPackIndexBase = desc;
	}

	public override int GetHashCode() {
		return packName.GetHashCode();
	}

	public override bool Equals(object b) {
		if (b is DfsPackDescription) {
			DfsPackDescription desc = (DfsPackDescription)b;
			return packName.Equals(desc.packName) && GetRepositoryDescription().Equals(desc.GetRepositoryDescription());
		}
		return false;
	}

	internal static bool IsGC(DfsObjDatabase.PackSource s) {
		switch (s.Ordinal()) {
		case 4 /* GC */:
		case 3 /* GC_PART */:
		case 6 /* GC_REST */:
		case 5 /* GC_REST_PART */:
			return true;
		default:
			return false;
		}
	}

	public override string ToString() {
		return GetFileName(PackExt.PACK);
	}
}
