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

/// <summary>Description of a DFS stored pack/index file.</summary>
/// <remarks>
/// <para>
/// Implementors may extend this class and add additional data members.
/// </para><para>
/// Instances of this class are cached with the DfsPackFile, and should not be
/// modified once initialized and presented to the JGit DFS library.</para>
/// </remarks>
public class DfsPackDescription {
	/// <summary>Comparator for packs when looking up objects in indexes.</summary>
	/// <returns>comparator.</returns>
	/// <remarks>
	/// <para>
	/// This comparator tries to position packs in the order readers should examine
	/// them when looking for objects by SHA-1. The default tries to sort packs
	/// with more recent modification dates before older packs, and packs with
	/// fewer objects before packs with more objects.
	/// </para><para>
	/// Uses <see cref="DfsObjDatabase.PackSource.DEFAULT_COMPARATOR"/> for the portion of comparison
	/// where packs are sorted by source.</para>
	/// </remarks>
	public static Comparator<DfsPackDescription> ObjectLookupComparator() {
		return ObjectLookupComparator(DfsObjDatabase.PackSource.DEFAULT_COMPARATOR);
	}

	/// <summary>Comparator for packs when looking up objects in indexes.</summary>
	/// <param name="packSourceComparator">
	/// comparator for the <see cref="DfsObjDatabase.PackSource"/>, used as the first step in
	///            comparison.
	/// </param>
	/// <returns>comparator.</returns>
	/// <remarks>
	/// This comparator tries to position packs in the order readers should examine
	/// them when looking for objects by SHA-1. The default tries to sort packs
	/// with more recent modification dates before older packs, and packs with
	/// fewer objects before packs with more objects.
	/// </remarks>
	public static Comparator<DfsPackDescription> ObjectLookupComparator(Comparator<DfsObjDatabase.PackSource> packSourceComparator) {
		return Comparator.Comparing<DfsPackDescription, DfsObjDatabase.PackSource>(new FunctionLambda<DfsPackDescription, DfsObjDatabase.PackSource>((a0_) => a0_.PackSource), packSourceComparator).ThenComparing(new ComparatorLambda<DfsPackDescription>((a, b) => {
			DfsObjDatabase.PackSource @as = a.PackSource;
			DfsObjDatabase.PackSource bs = b.PackSource;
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
			int cmp_1 = Long.Signum(b.LastModified - a.LastModified);
			if (cmp_1 != 0) {
				return cmp_1;
			}
			// Break ties on smaller index. Readers may get lucky and find
			// the object they care about in the smaller index. This also pushes
			// big historical packs to the end of the list, due to more objects.
			return Long.Signum(a.ObjectCount - b.ObjectCount);
		}));
	}

	internal static Comparator<DfsPackDescription> ReftableComparator() {
		return new ComparatorLambda<DfsPackDescription>((a, b) => {
			// GC, COMPACT reftables first by reversing default order.
			int c = DfsObjDatabase.PackSource.DEFAULT_COMPARATOR.Reversed().Compare(a.PackSource, b.PackSource);
			if (c != 0) {
				return c;
			}
			// Lower maxUpdateIndex first.
			c = Long.Signum(a.MaxUpdateIndex - b.MaxUpdateIndex);
			if (c != 0) {
				return c;
			}
			// Older reftable first.
			return Long.Signum(a.LastModified - b.LastModified);
		});
	}

	internal static Comparator<DfsPackDescription> ReuseComparator() {
		return new ComparatorLambda<DfsPackDescription>((a, b) => {
			DfsObjDatabase.PackSource @as = a.PackSource;
			DfsObjDatabase.PackSource bs = b.PackSource;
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

	/// <summary>Initialize a description by pack name and repository.</summary>
	/// <param name="name">name of the pack file. Must end with ".pack".</param>
	/// <param name="repoDesc">description of the repo containing the pack file.</param>
	/// <param name="packSource">the source of the pack.</param>
	/// <remarks>
	/// <para>
	/// The corresponding index file is assumed to exist. If this is not true
	/// implementors must extend the class and override
	/// <see cref="DfsPackDescription.GetFileName"/>.
	/// </para><para>
	/// Callers should also try to fill in other fields if they are reasonably
	/// free to access at the time this instance is being initialized.</para>
	/// </remarks>
	public DfsPackDescription(DfsRepositoryDescription repoDesc, string name, DfsObjDatabase.PackSource packSource) {
		this.repoDesc = repoDesc;
		int dot = name.LastIndexOfOrdinal('.');
		this.packName = (dot < 0) ? name : name.SubstringTo(0, dot);
		this.packSource = packSource;
		int extCnt = PackExt.Values().Length;
		sizeMap = new long[extCnt];
		blockSizeMap = new int[extCnt];
	}

	/// <summary>Get description of the repository.</summary>
	/// <value>description of the repository.</value>
	public virtual DfsRepositoryDescription RepositoryDescription => repoDesc;

	/// <summary>Adds the pack file extension to the known list.</summary>
	/// <param name="ext">the file extension</param>
	public virtual void AddFileExt(PackExt ext) {
		extensions |= ext.Bit;
	}

	/// <summary>Whether the pack file extension is known to exist.</summary>
	/// <param name="ext">the file extension</param>
	/// <returns>whether the pack file extension is known to exist.</returns>
	public virtual bool HasFileExt(PackExt ext) {
		return (extensions & ext.Bit) != 0;
	}

	/// <summary>The basic pack name (no extension) for this pack</summary>
	/// <value>pack name</value>
	public virtual string PackName => packName;

	/// <summary>Get file name</summary>
	/// <param name="ext">the file extension</param>
	/// <returns>name of the file.</returns>
	public virtual string GetFileName(PackExt ext) {
		return packName + '.' + ext.Extension;
	}

	/// <summary>Get cache key for use by the block cache.</summary>
	/// <param name="ext">the file extension.</param>
	/// <returns>cache key for use by the block cache.</returns>
	public virtual DfsStreamKey GetStreamKey(PackExt ext) {
		return DfsStreamKey.Of(RepositoryDescription, GetFileName(ext), ext);
	}

	/// <summary>Get the source of the pack.</summary>
	/// <value>the source of the pack.</value>
	public virtual DfsObjDatabase.PackSource PackSource => packSource;

	/// <summary>Set the source of the pack.</summary>
	/// <param name="source">the source of the pack.</param>
	/// <returns><c>this</c></returns>
	public virtual DfsPackDescription SetPackSource(DfsObjDatabase.PackSource source) {
		packSource = source;
		return this;
	}

	/// <summary>Get time the pack was created, in milliseconds.</summary>
	/// <value>time the pack was created, in milliseconds.</value>
	public virtual long LastModified => lastModified;

	/// <summary>Set time the pack was created, in milliseconds.</summary>
	/// <param name="timeMillis">time the pack was created, in milliseconds. 0 if not known.</param>
	/// <returns><c>this</c></returns>
	public virtual DfsPackDescription SetLastModified(long timeMillis) {
		lastModified = timeMillis;
		return this;
	}

	/// <summary>Get minUpdateIndex for the reftable, if present.</summary>
	/// <value>minUpdateIndex for the reftable, if present.</value>
	public virtual long MinUpdateIndex => minUpdateIndex;

	/// <summary>Set minUpdateIndex for the reftable.</summary>
	/// <param name="min">minUpdateIndex for the reftable.</param>
	/// <returns><c>this</c></returns>
	public virtual DfsPackDescription SetMinUpdateIndex(long min) {
		minUpdateIndex = min;
		return this;
	}

	/// <summary>Get maxUpdateIndex for the reftable, if present.</summary>
	/// <value>maxUpdateIndex for the reftable, if present.</value>
	public virtual long MaxUpdateIndex => maxUpdateIndex;

	/// <summary>Set maxUpdateIndex for the reftable.</summary>
	/// <param name="max">maxUpdateIndex for the reftable.</param>
	/// <returns><c>this</c></returns>
	public virtual DfsPackDescription SetMaxUpdateIndex(long max) {
		maxUpdateIndex = max;
		return this;
	}

	/// <summary>Set size of the file in bytes.</summary>
	/// <param name="ext">the file extension.</param>
	/// <param name="bytes">
	/// size of the file in bytes. If 0 the file is not known and will
	///            be determined on first read.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual DfsPackDescription SetFileSize(PackExt ext, long bytes) {
		int i = ext.Position;
		if (i >= sizeMap.Length) {
			sizeMap = Arrays.CopyOf(sizeMap, i + 1);
		}
		sizeMap[i] = JavaMath.Max(0, bytes);
		return this;
	}

	/// <summary>Get size of the file, in bytes.</summary>
	/// <param name="ext">the file extension.</param>
	/// <returns>size of the file, in bytes. If 0 the file size is not yet known.</returns>
	public virtual long GetFileSize(PackExt ext) {
		int i = ext.Position;
		return i < sizeMap.Length ? sizeMap[i] : 0;
	}

	/// <summary>Get total size of the pack, including indexes</summary>
	/// <value>the size of the pack and all its extensions</value>
	public virtual long TotalFileSize {
		get {
			long result = 0;
			foreach (long sz in sizeMap) {
				result += sz;
			}
			return result;
		}
	}

	/// <summary>Get blockSize of the file, in bytes.</summary>
	/// <param name="ext">the file extension.</param>
	/// <returns>
	/// blockSize of the file, in bytes. If 0 the blockSize size is not
	///         yet known and may be discovered when opening the file.
	/// </returns>
	public virtual int GetBlockSize(PackExt ext) {
		int i = ext.Position;
		return i < blockSizeMap.Length ? blockSizeMap[i] : 0;
	}

	/// <summary>Set blockSize of the file, in bytes.</summary>
	/// <param name="ext">the file extension.</param>
	/// <param name="blockSize">
	/// blockSize of the file, in bytes. If 0 the blockSize is not
	///            known and will be determined on first read.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual DfsPackDescription SetBlockSize(PackExt ext, int blockSize) {
		int i = ext.Position;
		if (i >= blockSizeMap.Length) {
			blockSizeMap = Arrays.CopyOf(blockSizeMap, i + 1);
		}
		blockSizeMap[i] = JavaMath.Max(0, blockSize);
		return this;
	}

	/// <summary>Set estimated size of the .pack file in bytes.</summary>
	/// <param name="estimatedPackSize">
	/// estimated size of the .pack file in bytes. If 0 the pack file
	///            size is unknown.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual DfsPackDescription SetEstimatedPackSize(long estimatedPackSize) {
		this.estimatedPackSize = JavaMath.Max(0, estimatedPackSize);
		return this;
	}

	/// <summary>Get estimated size of the .pack file in bytes.</summary>
	/// <value>
	/// estimated size of the .pack file in bytes. If 0 the pack file
	///         size is unknown.
	/// </value>
	public virtual long EstimatedPackSize => estimatedPackSize;

	/// <summary>Get number of objects in the pack.</summary>
	/// <value>number of objects in the pack.</value>
	public virtual long ObjectCount => objectCount;

	/// <summary>Set number of objects in the pack.</summary>
	/// <param name="cnt">number of objects in the pack.</param>
	/// <returns><c>this</c></returns>
	public virtual DfsPackDescription SetObjectCount(long cnt) {
		objectCount = JavaMath.Max(0, cnt);
		return this;
	}

	/// <summary>Get number of delta compressed objects in the pack.</summary>
	/// <value>number of delta compressed objects in the pack.</value>
	public virtual long DeltaCount => deltaCount;

	/// <summary>Set number of delta compressed objects in the pack.</summary>
	/// <param name="cnt">number of delta compressed objects in the pack.</param>
	/// <returns><c>this</c></returns>
	public virtual DfsPackDescription SetDeltaCount(long cnt) {
		deltaCount = JavaMath.Max(0, cnt);
		return this;
	}

	/// <summary>Get statistics from PackWriter, if the pack was built with it.</summary>
	/// <value>
	/// statistics from PackWriter, if the pack was built with it.
	///         Generally this is only available for packs created by
	///         DfsGarbageCollector or DfsPackCompactor, and only when the pack
	///         is being committed to the repository.
	/// </value>
	public virtual PackStatistics PackStats => packStats;

	internal virtual DfsPackDescription SetPackStats(PackStatistics stats) {
		this.packStats = stats;
		SetFileSize(PackExt.PACK, stats.TotalBytes);
		SetObjectCount(stats.TotalObjects);
		SetDeltaCount(stats.TotalDeltas);
		return this;
	}

	/// <summary>Get stats from the sibling reftable, if created.</summary>
	/// <value>stats from the sibling reftable, if created.</value>
	public virtual ReftableWriter.Stats ReftableStats => refStats;

	internal virtual void SetReftableStats(ReftableWriter.Stats stats) {
		this.refStats = stats;
		SetMinUpdateIndex(stats.MinUpdateIndex());
		SetMaxUpdateIndex(stats.MaxUpdateIndex());
		SetFileSize(PackExt.REFTABLE, stats.TotalBytes());
		SetBlockSize(PackExt.REFTABLE, stats.RefBlockSize());
	}

	/// <summary>Get stats from the sibling commit graph, if created.</summary>
	/// <value>stats from the sibling commit graph, if created.</value>
	public virtual CommitGraphWriter.Stats CommitGraphStats => commitGraphStats;

	internal virtual void SetCommitGraphStats(CommitGraphWriter.Stats stats) {
		this.commitGraphStats = stats;
	}

	/// <summary>Get stats from writing the multipack index, if created.</summary>
	/// <value>stats from writing the multipack index, if created.</value>
	public virtual DfsMidxWriter.Stats MidxStats => midxStats;

	internal virtual void SetMidxStats(DfsMidxWriter.Stats stats) {
		this.midxStats = stats;
	}

	/// <summary>Discard the pack statistics, if it was populated.</summary>
	/// <returns><c>this</c></returns>
	public virtual DfsPackDescription ClearPackStats() {
		packStats = null;
		refStats = null;
		return this;
	}

	/// <summary>Get the version of the index file written.</summary>
	/// <value>the version of the index file written.</value>
	public virtual int IndexVersion => indexVersion;

	/// <summary>Set the version of the index file written.</summary>
	/// <param name="version">the version of the index file written.</param>
	/// <returns><c>this</c></returns>
	public virtual DfsPackDescription SetIndexVersion(int version) {
		indexVersion = version;
		return this;
	}

	/// <summary>Packs "included" in this pack (e.g because this is a multi-pack index)</summary>
	/// <value>
	/// descriptions of the packs which are included in this one. Empty
	///         list if none. Never null.
	/// </value>
	public virtual List<DfsPackDescription> CoveredPacks => new ArrayList<DfsPackDescription>(coveredPacks);

	/// <summary>Set the list of packs required by this one (usually for multi-pack index)</summary>
	/// <param name="coveredPacks">list of pack names without extension</param>
	public virtual void SetCoveredPacks<T0_>(List<T0_> coveredPacks) where T0_ : DfsPackDescription {
		if (coveredPacks == null) {
			throw new System.InvalidOperationException("Cannot set to null coveredPacks. Use empty list if needed.");
			//$NON-NLS-1$
		}
		this.coveredPacks = Collections.ListOf<DfsPackDescription>(coveredPacks);
	}

	/// <summary>The base if this multipack index</summary>
	/// <value>the base of this multipack index</value>
	public virtual DfsPackDescription MultiPackIndexBase {
		get {
			return multiPackIndexBase;
		}
		set {
			this.multiPackIndexBase = value;
		}
	}

	public override int GetHashCode() {
		return packName.GetHashCode();
	}

	public override bool Equals(object b) {
		if (b is DfsPackDescription) {
			DfsPackDescription desc = (DfsPackDescription)b;
			return packName.Equals(desc.packName) && RepositoryDescription.Equals(desc.RepositoryDescription);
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
