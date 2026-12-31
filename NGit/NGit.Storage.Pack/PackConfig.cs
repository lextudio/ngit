/*
 * Copyright (C) 2008-2010, Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Storage.Pack;

using Sharpen;
using BasePackIndexWriter = NGit.Internal.Storage.File.BasePackIndexWriter;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using Repository = NGit.Repository;

/// <summary>
/// Configuration used by a pack writer when constructing the stream.
///
/// A configuration may be modified once created, but should not be modified
/// while it is being used by a PackWriter. If a configuration is not modified it
/// is safe to share the same configuration instance between multiple concurrent
/// threads executing different PackWriters.
/// </summary>
public class PackConfig {
	/// <summary>Default value of deltas reuse option:</summary>
	/// <seealso cref="PackConfig.IsReuseDeltas"/>
	public const bool DEFAULT_REUSE_DELTAS = true;

	/// <summary>Default value of objects reuse option:</summary>
	/// <seealso cref="PackConfig.IsReuseObjects"/>
	public const bool DEFAULT_REUSE_OBJECTS = true;

	/// <summary>Default value of keep old packs option:</summary>
	/// <seealso cref="PackConfig.IsPreserveOldPacks"/>
	public const bool DEFAULT_PRESERVE_OLD_PACKS = false;

	/// <summary>Default value of prune old packs option:</summary>
	/// <seealso cref="PackConfig.PrunePreserved"/>
	public const bool DEFAULT_PRUNE_PRESERVED = false;

	/// <summary>Default value of delta compress option:</summary>
	/// <seealso cref="PackConfig.IsDeltaCompress"/>
	public const bool DEFAULT_DELTA_COMPRESS = true;

	/// <summary>Default value of delta base as offset option:</summary>
	/// <seealso cref="PackConfig.IsDeltaBaseAsOffset"/>
	public const bool DEFAULT_DELTA_BASE_AS_OFFSET = false;

	/// <summary>Default value of maximum delta chain depth:</summary>
	/// <seealso cref="PackConfig.MaxDeltaDepth"/>
	public const int DEFAULT_MAX_DELTA_DEPTH = 50;

	/// <summary>Default window size during packing:</summary>
	/// <seealso cref="PackConfig.DeltaSearchWindowSize"/>
	public const int DEFAULT_DELTA_SEARCH_WINDOW_SIZE = 10;

	private const int MB = 1 << 20;

	/// <summary>Default big file threshold:</summary>
	/// <seealso cref="PackConfig.BigFileThreshold"/>
	public const int DEFAULT_BIG_FILE_THRESHOLD = 50 * MB;

	/// <summary>
	/// Default if we wait before opening a newly written pack to prevent its
	/// lastModified timestamp could be racy
	/// </summary>
	public const bool DEFAULT_WAIT_PREVENT_RACY_PACK = false;

	/// <summary>
	/// Default if we wait before opening a newly written pack to prevent its
	/// lastModified timestamp could be racy
	/// </summary>
	public const long DEFAULT_MINSIZE_PREVENT_RACY_PACK = 100 * MB;

	/// <summary>Default delta cache size:</summary>
	/// <seealso cref="PackConfig.DeltaCacheSize"/>
	public const long DEFAULT_DELTA_CACHE_SIZE = 50 * 1024 * 1024;

	/// <summary>Default delta cache limit:</summary>
	/// <seealso cref="PackConfig.DeltaCacheLimit"/>
	public const int DEFAULT_DELTA_CACHE_LIMIT = 100;

	/// <summary>Default index version:</summary>
	/// <seealso cref="PackConfig.IndexVersion"/>
	public const int DEFAULT_INDEX_VERSION = 2;

	/// <summary>Default value of the write reverse index option:</summary>
	/// <seealso cref="PackConfig.WriteReverseIndex"/>
	public const bool DEFAULT_WRITE_REVERSE_INDEX = false;

	/// <summary>Default value of the build bitmaps option:</summary>
	/// <seealso cref="PackConfig.BuildBitmaps"/>
	public const bool DEFAULT_BUILD_BITMAPS = true;

	/// <summary>
	/// Default value for including objects in packs locked by .keep file when
	/// repacking:
	/// </summary>
	/// <seealso cref="PackConfig.IsPackKeptObjects"/>
	public const bool DEFAULT_PACK_KEPT_OBJECTS = false;

	/// <summary>
	/// Default count of most recent commits to select for bitmaps. Only applies
	/// when bitmaps are enabled:
	/// </summary>
	/// <seealso cref="PackConfig.BitmapContiguousCommitCount"/>
	public const int DEFAULT_BITMAP_CONTIGUOUS_COMMIT_COUNT = 100;

	/// <summary>
	/// Count at which the span between selected commits changes from
	/// "bitmapRecentCommitSpan" to "bitmapDistantCommitSpan". Only applies when
	/// bitmaps are enabled:
	/// </summary>
	/// <seealso cref="PackConfig.BitmapRecentCommitCount"/>
	public const int DEFAULT_BITMAP_RECENT_COMMIT_COUNT = 20000;

	/// <summary>
	/// Default spacing between commits in recent history when selecting commits
	/// for bitmaps. Only applies when bitmaps are enabled:
	/// </summary>
	/// <seealso cref="PackConfig.BitmapRecentCommitSpan"/>
	public const int DEFAULT_BITMAP_RECENT_COMMIT_SPAN = 100;

	/// <summary>
	/// Default spacing between commits in distant history when selecting commits
	/// for bitmaps. Only applies when bitmaps are enabled:
	/// </summary>
	/// <seealso cref="PackConfig.BitmapDistantCommitSpan"/>
	public const int DEFAULT_BITMAP_DISTANT_COMMIT_SPAN = 5000;

	/// <summary>
	/// Default count of branches required to activate inactive branch commit
	/// selection. If the number of branches is less than this then bitmaps for
	/// the entire commit history of all branches will be created, otherwise
	/// branches marked as "inactive" will have coverage for only partial
	/// history:
	/// </summary>
	/// <seealso cref="PackConfig.BitmapExcessiveBranchCount"/>
	public const int DEFAULT_BITMAP_EXCESSIVE_BRANCH_COUNT = 100;

	/// <summary>
	/// Default maxium count of branches to create tip bitmaps for. If the number
	/// of branches exceeds this, then tip bitmaps will only be created for the
	/// most recently active branches. Branches exceeding this count will receive
	/// 0 bitmaps: <c>#DEFAULT_BITMAP_EXCESSIVE_BRANCH_TIP_COUNT</c>
	/// </summary>
	/// <seealso cref="PackConfig.BitmapExcessiveBranchTipCount"/>
	public const int DEFAULT_BITMAP_EXCESSIVE_BRANCH_TIP_COUNT = Integer.MAX_VALUE;

	/// <summary>
	/// Default age at which a branch is considered inactive. Age is taken as the
	/// number of days ago that the most recent commit was made to a branch. Only
	/// affects bitmap processing if bitmaps are enabled and the
	/// "excessive branch count" has been exceeded:
	/// </summary>
	/// <seealso cref="PackConfig.BitmapInactiveBranchAgeInDays"/>
	public const int DEFAULT_BITMAP_INACTIVE_BRANCH_AGE_IN_DAYS = 90;

	/// <summary>Default refs prefixes excluded from the calculation of pack bitmaps.</summary>
	/// <seealso cref="PackConfig.BitmapExcludedRefsPrefixes"/>
	public static readonly string[] DEFAULT_BITMAP_EXCLUDED_REFS_PREFIXES = new string[0];

	/// <summary>Default minimum size for an object to be included in the size index:</summary>
	/// <seealso cref="PackConfig.MinBytesForObjSizeIndex"/>
	public const int DEFAULT_MIN_BYTES_FOR_OBJ_SIZE_INDEX = -1;

	/// <summary>
	/// Default max time to spend during the search for reuse phase.
	///
	/// This optimization is disabled by default: <c>Integer.MAX_VALUE</c> seconds.
	/// </summary>
	/// <seealso cref="PackConfig.SearchForReuseTimeout"/>
	public static readonly Duration DEFAULT_SEARCH_FOR_REUSE_TIMEOUT = Duration.OfSeconds(Integer.MAX_VALUE);

	private int compressionLevel = Deflater.DEFAULT_COMPRESSION;

	private bool reuseDeltas = DEFAULT_REUSE_DELTAS;

	private bool reuseObjects = DEFAULT_REUSE_OBJECTS;

	private bool preserveOldPacks = DEFAULT_PRESERVE_OLD_PACKS;

	private bool prunePreserved = DEFAULT_PRUNE_PRESERVED;

	private bool deltaBaseAsOffset = DEFAULT_DELTA_BASE_AS_OFFSET;

	private bool deltaCompress = DEFAULT_DELTA_COMPRESS;

	private int maxDeltaDepth = DEFAULT_MAX_DELTA_DEPTH;

	private int deltaSearchWindowSize = DEFAULT_DELTA_SEARCH_WINDOW_SIZE;

	private long deltaSearchMemoryLimit;

	private long deltaCacheSize = DEFAULT_DELTA_CACHE_SIZE;

	private int deltaCacheLimit = DEFAULT_DELTA_CACHE_LIMIT;

	private int bigFileThreshold = DEFAULT_BIG_FILE_THRESHOLD;

	private bool waitPreventRacyPack = DEFAULT_WAIT_PREVENT_RACY_PACK;

	private long minSizePreventRacyPack = DEFAULT_MINSIZE_PREVENT_RACY_PACK;

	private int threads;

	private global::Sharpen.Executor executor;

	private int indexVersion = DEFAULT_INDEX_VERSION;

	private bool writeReverseIndex = DEFAULT_WRITE_REVERSE_INDEX;

	private bool buildBitmaps = DEFAULT_BUILD_BITMAPS;

	private bool packKeptObjects = DEFAULT_PACK_KEPT_OBJECTS;

	private int bitmapContiguousCommitCount = DEFAULT_BITMAP_CONTIGUOUS_COMMIT_COUNT;

	private int bitmapRecentCommitCount = DEFAULT_BITMAP_RECENT_COMMIT_COUNT;

	private int bitmapRecentCommitSpan = DEFAULT_BITMAP_RECENT_COMMIT_SPAN;

	private int bitmapDistantCommitSpan = DEFAULT_BITMAP_DISTANT_COMMIT_SPAN;

	private int bitmapExcessiveBranchCount = DEFAULT_BITMAP_EXCESSIVE_BRANCH_COUNT;

	private int bitmapExcessiveBranchTipCount = DEFAULT_BITMAP_EXCESSIVE_BRANCH_TIP_COUNT;

	private int bitmapInactiveBranchAgeInDays = DEFAULT_BITMAP_INACTIVE_BRANCH_AGE_IN_DAYS;

	private string[] bitmapExcludedRefsPrefixes = DEFAULT_BITMAP_EXCLUDED_REFS_PREFIXES;

	private Duration searchForReuseTimeout = DEFAULT_SEARCH_FOR_REUSE_TIMEOUT;

	private bool cutDeltaChains;

	private bool singlePack;

	private int minBytesForObjSizeIndex = DEFAULT_MIN_BYTES_FOR_OBJ_SIZE_INDEX;

	/// <summary>Create a default configuration.</summary>
	public PackConfig() {
		// Fields are initialized to defaults.
	}

	/// <summary>Create a configuration honoring the repository's settings.</summary>
	/// <param name="db">
	/// the repository to read settings from. The repository is not
	///            retained by the new configuration, instead its settings are
	///            copied during the constructor.
	/// </param>
	public PackConfig(Repository db) {
		FromConfig(db.GetConfig());
	}

	/// <summary>
	/// Create a configuration honoring settings in a
	/// <see cref="Config"/>.
	/// </summary>
	/// <param name="cfg">
	/// the source to read settings from. The source is not retained
	///            by the new configuration, instead its settings are copied
	///            during the constructor.
	/// </param>
	public PackConfig(Config cfg) {
		FromConfig(cfg);
	}

	/// <summary>Copy an existing configuration to a new instance.</summary>
	/// <param name="cfg">the source configuration to copy from.</param>
	public PackConfig(PackConfig cfg) {
		this.compressionLevel = cfg.compressionLevel;
		this.reuseDeltas = cfg.reuseDeltas;
		this.reuseObjects = cfg.reuseObjects;
		this.preserveOldPacks = cfg.preserveOldPacks;
		this.prunePreserved = cfg.prunePreserved;
		this.deltaBaseAsOffset = cfg.deltaBaseAsOffset;
		this.deltaCompress = cfg.deltaCompress;
		this.maxDeltaDepth = cfg.maxDeltaDepth;
		this.deltaSearchWindowSize = cfg.deltaSearchWindowSize;
		this.deltaSearchMemoryLimit = cfg.deltaSearchMemoryLimit;
		this.deltaCacheSize = cfg.deltaCacheSize;
		this.deltaCacheLimit = cfg.deltaCacheLimit;
		this.bigFileThreshold = cfg.bigFileThreshold;
		this.waitPreventRacyPack = cfg.waitPreventRacyPack;
		this.minSizePreventRacyPack = cfg.minSizePreventRacyPack;
		this.threads = cfg.threads;
		this.executor = cfg.executor;
		this.indexVersion = cfg.indexVersion;
		this.writeReverseIndex = cfg.writeReverseIndex;
		this.buildBitmaps = cfg.buildBitmaps;
		this.packKeptObjects = cfg.packKeptObjects;
		this.bitmapContiguousCommitCount = cfg.bitmapContiguousCommitCount;
		this.bitmapRecentCommitCount = cfg.bitmapRecentCommitCount;
		this.bitmapRecentCommitSpan = cfg.bitmapRecentCommitSpan;
		this.bitmapDistantCommitSpan = cfg.bitmapDistantCommitSpan;
		this.bitmapExcessiveBranchCount = cfg.bitmapExcessiveBranchCount;
		this.bitmapInactiveBranchAgeInDays = cfg.bitmapInactiveBranchAgeInDays;
		this.cutDeltaChains = cfg.cutDeltaChains;
		this.singlePack = cfg.singlePack;
		this.searchForReuseTimeout = cfg.searchForReuseTimeout;
		this.minBytesForObjSizeIndex = cfg.minBytesForObjSizeIndex;
	}

	/// <summary>
	/// Check whether to reuse deltas existing in repository.
	///
	/// Default setting: <c>#DEFAULT_REUSE_DELTAS</c>
	/// </summary>
	/// <value>true if object is configured to reuse deltas; false otherwise.</value>
	public virtual bool IsReuseDeltas {
		get {
			return reuseDeltas;
		}
		set {
			this.reuseDeltas = value;
		}
	}

	/// <summary>
	/// Checks whether to reuse existing objects representation in repository.
	///
	/// Default setting: <c>#DEFAULT_REUSE_OBJECTS</c>
	/// </summary>
	/// <value>
	/// true if writer is configured to reuse objects representation from
	///         pack; false otherwise.
	/// </value>
	public virtual bool IsReuseObjects {
		get {
			return reuseObjects;
		}
		set {
			this.reuseObjects = value;
		}
	}

	/// <summary>
	/// Checks whether to preserve old packs in a preserved directory
	///
	/// Default setting: <c>#DEFAULT_PRESERVE_OLD_PACKS</c>
	/// </summary>
	/// <value>true if repacking will preserve old pack files.</value>
	public virtual bool IsPreserveOldPacks {
		get {
			return preserveOldPacks;
		}
		set {
			this.preserveOldPacks = value;
		}
	}

	/// <summary>
	/// Checks whether to remove preserved pack files in a preserved directory
	///
	/// Default setting: <c>#DEFAULT_PRUNE_PRESERVED</c>
	/// </summary>
	/// <value>true if repacking will remove preserved pack files.</value>
	public virtual bool PrunePreserved {
		get {
			return prunePreserved;
		}
		set {
			this.prunePreserved = value;
		}
	}

	/// <summary>
	/// True if writer can use offsets to point to a delta base.
	///
	/// If true the writer may choose to use an offset to point to a delta base
	/// in the same pack, this is a newer style of reference that saves space.
	/// False if the writer has to use the older (and more compatible style) of
	/// storing the full ObjectId of the delta base.
	///
	/// Default setting: <c>#DEFAULT_DELTA_BASE_AS_OFFSET</c>
	/// </summary>
	/// <value>
	/// true if delta base is stored as an offset; false if it is stored
	///         as an ObjectId.
	/// </value>
	public virtual bool IsDeltaBaseAsOffset {
		get {
			return deltaBaseAsOffset;
		}
		set {
			this.deltaBaseAsOffset = value;
		}
	}

	/// <summary>
	/// Check whether the writer will create new deltas on the fly.
	///
	/// Default setting: <c>#DEFAULT_DELTA_COMPRESS</c>
	/// </summary>
	/// <value>
	/// true if the writer will create a new delta when either
	///         <see cref="PackConfig.IsReuseDeltas"/> is false, or no suitable delta is
	///         available for reuse.
	/// </value>
	public virtual bool IsDeltaCompress {
		get {
			return deltaCompress;
		}
		set {
			this.deltaCompress = value;
		}
	}

	/// <summary>
	/// Get maximum depth of delta chain set up for the writer.
	///
	/// Generated chains are not longer than this value.
	///
	/// Default setting: <c>#DEFAULT_MAX_DELTA_DEPTH</c>
	/// </summary>
	/// <value>maximum delta chain depth.</value>
	public virtual int MaxDeltaDepth {
		get {
			return maxDeltaDepth;
		}
		set {
			this.maxDeltaDepth = value;
		}
	}

	/// <summary>
	/// Whether existing delta chains should be cut at
	/// <see cref="PackConfig.MaxDeltaDepth"/>.
	/// </summary>
	/// <value>
	/// true if existing delta chains should be cut at
	///         <see cref="PackConfig.MaxDeltaDepth"/>. Default is false, allowing existing
	///         chains to be of any length.
	/// </value>
	public virtual bool CutDeltaChains {
		get {
			return cutDeltaChains;
		}
		set {
			cutDeltaChains = value;
		}
	}

	/// <summary>Whether all of refs/* should be packed in a single pack.</summary>
	/// <value>
	/// true if all of refs/* should be packed in a single pack. Default
	///         is false, packing a separate GC_REST pack for references outside
	///         of refs/heads/* and refs/tags/*.
	/// </value>
	public virtual bool SinglePack {
		get {
			return singlePack;
		}
		set {
			singlePack = value;
		}
	}

	/// <summary>
	/// Get the number of objects to try when looking for a delta base.
	///
	/// This limit is per thread, if 4 threads are used the actual memory used
	/// will be 4 times this value.
	///
	/// Default setting: <c>#DEFAULT_DELTA_SEARCH_WINDOW_SIZE</c>
	/// </summary>
	/// <value>the object count to be searched.</value>
	public virtual int DeltaSearchWindowSize {
		get {
			return deltaSearchWindowSize;
		}
		set {
			if (value <= 2) {
				IsDeltaCompress = false;
			}
			else {
				deltaSearchWindowSize = value;
			}
		}
	}

	/// <summary>
	/// Get maximum number of bytes to put into the delta search window.
	///
	/// Default setting is 0, for an unlimited amount of memory usage. Actual
	/// memory used is the lower limit of either this setting, or the sum of
	/// space used by at most <see cref="PackConfig.DeltaSearchWindowSize"/> objects.
	///
	/// This limit is per thread, if 4 threads are used the actual memory limit
	/// will be 4 times this value.
	/// </summary>
	/// <value>the memory limit.</value>
	public virtual long DeltaSearchMemoryLimit {
		get {
			return deltaSearchMemoryLimit;
		}
		set {
			deltaSearchMemoryLimit = value;
		}
	}

	/// <summary>
	/// Get the size of the in-memory delta cache.
	///
	/// This limit is for the entire writer, even if multiple threads are used.
	///
	/// Default setting: <c>#DEFAULT_DELTA_CACHE_SIZE</c>
	/// </summary>
	/// <value>
	/// maximum number of bytes worth of delta data to cache in memory.
	///         If 0 the cache is infinite in size (up to the JVM heap limit
	///         anyway). A very tiny size such as 1 indicates the cache is
	///         effectively disabled.
	/// </value>
	public virtual long DeltaCacheSize {
		get {
			return deltaCacheSize;
		}
		set {
			deltaCacheSize = value;
		}
	}

	/// <summary>
	/// Maximum size in bytes of a delta to cache.
	///
	/// Default setting: <c>#DEFAULT_DELTA_CACHE_LIMIT</c>
	/// </summary>
	/// <value>maximum size (in bytes) of a delta that should be cached.</value>
	public virtual int DeltaCacheLimit {
		get {
			return deltaCacheLimit;
		}
		set {
			deltaCacheLimit = value;
		}
	}

	/// <summary>
	/// Get the maximum file size that will be delta compressed.
	///
	/// Files bigger than this setting will not be delta compressed, as they are
	/// more than likely already highly compressed binary data files that do not
	/// delta compress well, such as MPEG videos.
	///
	/// Default setting: <c>#DEFAULT_BIG_FILE_THRESHOLD</c>
	/// </summary>
	/// <value>the configured big file threshold.</value>
	public virtual int BigFileThreshold {
		get {
			return bigFileThreshold;
		}
		set {
			this.bigFileThreshold = value;
		}
	}

	/// <summary>
	/// Get whether we wait before opening a newly written pack to prevent its
	/// lastModified timestamp could be racy
	/// </summary>
	/// <value>
	/// whether we wait before opening a newly written pack to prevent
	///         its lastModified timestamp could be racy
	/// </value>
	public virtual bool IsWaitPreventRacyPack {
		get {
			return waitPreventRacyPack;
		}
		set {
			this.waitPreventRacyPack = value;
		}
	}

	/// <summary>
	/// Get whether we wait before opening a newly written pack to prevent its
	/// lastModified timestamp could be racy. Returns <c>true</c> if
	/// <c>waitToPreventRacyPack = true</c> and
	/// <c>packSize &gt; minSizePreventRacyPack</c>, <c>false</c> otherwise.
	/// </summary>
	/// <param name="packSize">size of the pack file</param>
	/// <returns>
	/// whether we wait before opening a newly written pack to prevent
	///         its lastModified timestamp could be racy
	/// </returns>
	public virtual bool DoWaitPreventRacyPack(long packSize) {
		return IsWaitPreventRacyPack && packSize > MinSizePreventRacyPack;
	}

	/// <summary>
	/// Get minimum packfile size for which we wait before opening a newly
	/// written pack to prevent its lastModified timestamp could be racy if
	/// <c>isWaitToPreventRacyPack</c> is <c>true</c>.
	/// </summary>
	/// <value>minimum packfile size, default is 100 MiB</value>
	public virtual long MinSizePreventRacyPack {
		get {
			return minSizePreventRacyPack;
		}
		set {
			this.minSizePreventRacyPack = value;
		}
	}

	/// <summary>
	/// Get the compression level applied to objects in the pack.
	///
	/// Default setting: <c>java.util.zip.Deflater#DEFAULT_COMPRESSION</c>
	/// </summary>
	/// <value>current compression level, see <c>java.util.zip.Deflater</c>.</value>
	public virtual int CompressionLevel {
		get {
			return compressionLevel;
		}
		set {
			compressionLevel = value;
		}
	}

	/// <summary>
	/// Get the number of threads used during delta compression.
	///
	/// Default setting: 0 (auto-detect processors)
	/// </summary>
	/// <value>
	/// number of threads used for delta compression. 0 will auto-detect
	///         the threads to the number of available processors.
	/// </value>
	public virtual int Threads {
		get {
			return threads;
		}
		set {
			this.threads = value;
		}
	}

	/// <summary>Get the preferred thread pool to execute delta search on.</summary>
	/// <value>the preferred thread pool to execute delta search on.</value>
	public virtual global::Sharpen.Executor Executor {
		get {
			return executor;
		}
		set {
			this.executor = value;
		}
	}

	/// <summary>
	/// Get the pack index file format version this instance creates.
	///
	/// Default setting: <c>#DEFAULT_INDEX_VERSION</c>
	/// </summary>
	/// <value>
	/// the index version, the special version 0 designates the oldest
	///         (most compatible) format available for the objects.
	/// </value>
	/// <seealso cref="BasePackIndexWriter"/>
	public virtual int IndexVersion {
		get {
			return indexVersion;
		}
		set {
			indexVersion = value;
		}
	}

	/// <summary>
	/// True if the writer should write reverse index files.
	///
	/// Default setting: <c>#DEFAULT_WRITE_REVERSE_INDEX</c>
	/// </summary>
	/// <value>whether the writer should write reverse index files</value>
	public virtual bool WriteReverseIndex {
		get {
			return writeReverseIndex;
		}
		set {
			this.writeReverseIndex = value;
		}
	}

	/// <summary>
	/// True if writer is allowed to build bitmaps for indexes.
	///
	/// Default setting: <c>#DEFAULT_BUILD_BITMAPS</c>
	/// </summary>
	/// <value>
	/// true if delta base is the writer can choose to output an index
	///         with bitmaps.
	/// </value>
	public virtual bool BuildBitmaps {
		get {
			return buildBitmaps;
		}
		set {
			this.buildBitmaps = value;
		}
	}

	/// <summary>
	/// True if objects in `.keep` files should be included when repacking.
	///
	/// Default setting: <c>#DEFAULT_PACK_KEPT_OBJECTS</c>
	/// </summary>
	/// <value>
	/// True if objects in `.keep` files should be included when
	///         repacking.
	/// </value>
	public virtual bool IsPackKeptObjects {
		get {
			return packKeptObjects;
		}
		set {
			this.packKeptObjects = value;
		}
	}

	/// <summary>
	/// Get the count of most recent commits for which to build bitmaps.
	///
	/// Default setting: <c>#DEFAULT_BITMAP_CONTIGUOUS_COMMIT_COUNT</c>
	/// </summary>
	/// <value>the count of most recent commits for which to build bitmaps</value>
	public virtual int BitmapContiguousCommitCount {
		get {
			return bitmapContiguousCommitCount;
		}
		set {
			bitmapContiguousCommitCount = value;
		}
	}

	/// <summary>
	/// Get the count at which to switch from "bitmapRecentCommitSpan" to
	/// "bitmapDistantCommitSpan".
	///
	/// Default setting: <c>#DEFAULT_BITMAP_RECENT_COMMIT_COUNT</c>
	/// </summary>
	/// <value>the count for switching between recent and distant spans</value>
	public virtual int BitmapRecentCommitCount {
		get {
			return bitmapRecentCommitCount;
		}
		set {
			bitmapRecentCommitCount = value;
		}
	}

	/// <summary>
	/// Get the span of commits when building bitmaps for recent history.
	///
	/// Default setting: <c>#DEFAULT_BITMAP_RECENT_COMMIT_SPAN</c>
	/// </summary>
	/// <value>the span of commits when building bitmaps for recent history</value>
	public virtual int BitmapRecentCommitSpan {
		get {
			return bitmapRecentCommitSpan;
		}
		set {
			bitmapRecentCommitSpan = value;
		}
	}

	/// <summary>
	/// Get the span of commits when building bitmaps for distant history.
	///
	/// Default setting: <c>#DEFAULT_BITMAP_DISTANT_COMMIT_SPAN</c>
	/// </summary>
	/// <value>the span of commits when building bitmaps for distant history</value>
	public virtual int BitmapDistantCommitSpan {
		get {
			return bitmapDistantCommitSpan;
		}
		set {
			bitmapDistantCommitSpan = value;
		}
	}

	/// <summary>
	/// Get the count of branches deemed "excessive". If the count of branches in
	/// a repository exceeds this number and bitmaps are enabled, "inactive"
	/// branches will have fewer bitmaps than "active" branches.
	///
	/// Default setting: <c>#DEFAULT_BITMAP_EXCESSIVE_BRANCH_COUNT</c>. See
	/// also <see cref="PackConfig.BitmapExcessiveBranchTipCount"/>.
	/// </summary>
	/// <value>the count of branches deemed "excessive"</value>
	public virtual int BitmapExcessiveBranchCount {
		get {
			return bitmapExcessiveBranchCount;
		}
		set {
			bitmapExcessiveBranchCount = value;
		}
	}

	/// <summary>
	/// Get the count of branches deemed "excessive". If the count of branches in
	/// a repository exceeds this number and bitmaps are enabled, branches
	/// exceeding this count will have no bitmaps selected. Branches are indexed
	/// most recent first.
	///
	/// The first <c>DEFAULT_BITMAP_EXCESSIVE_BRANCH_COUNT</c> most active
	/// branches have full bitmap coverage.
	/// The <c>DEFAULT_BITMAP_EXCESSIVE_BRANCH_COUNT</c> to <c>DEFAULT_BITMAP_EXCESSIVE_BRANCH_TIP_COUNT</c> most active branches have
	/// only the tip commit covered.
	/// The remaining branches have no bitmap coverage.
	///
	/// If <see cref="PackConfig.BitmapExcessiveBranchCount"/> is greater, then that value
	/// will override this value.
	///
	/// Default setting: <c>#DEFAULT_BITMAP_EXCESSIVE_BRANCH_TIP_COUNT</c>
	/// </summary>
	/// <value>the count of branch tips deemed "excessive"</value>
	public virtual int BitmapExcessiveBranchTipCount {
		get {
			return bitmapExcessiveBranchTipCount;
		}
		set {
			bitmapExcessiveBranchTipCount = value;
		}
	}

	/// <summary>
	/// Get the age in days that marks a branch as "inactive".
	///
	/// Default setting: <c>#DEFAULT_BITMAP_INACTIVE_BRANCH_AGE_IN_DAYS</c>
	/// </summary>
	/// <value>the age in days that marks a branch as "inactive"</value>
	public virtual int BitmapInactiveBranchAgeInDays {
		get {
			return bitmapInactiveBranchAgeInDays;
		}
		set {
			bitmapInactiveBranchAgeInDays = value;
		}
	}

	/// <summary>
	/// Get the max time to spend during the search for reuse phase.
	///
	/// Default setting: <see cref="PackConfig.DEFAULT_SEARCH_FOR_REUSE_TIMEOUT"/>
	/// </summary>
	/// <value>the maximum time to spend during the search for reuse phase.</value>
	public virtual Duration SearchForReuseTimeout {
		get {
			return searchForReuseTimeout;
		}
		set {
			searchForReuseTimeout = value;
		}
	}

	/// <summary>Get the refs prefixes excluded from the Bitmap.</summary>
	/// <value>the refs prefixes excluded from the Bitmap.</value>
	public virtual string[] BitmapExcludedRefsPrefixes {
		get {
			return bitmapExcludedRefsPrefixes;
		}
		set {
			bitmapExcludedRefsPrefixes = value;
		}
	}

	/// <summary>
	/// Minimum size of an object (inclusive) to be added in the object size
	/// index.
	///
	/// A negative value disables the writing of the object size index.
	/// </summary>
	/// <value>
	/// minimum size an object must have to be included in the object
	///         index.
	/// </value>
	public virtual int MinBytesForObjSizeIndex {
		get {
			return minBytesForObjSizeIndex;
		}
		set {
			this.minBytesForObjSizeIndex = value;
		}
	}

	/// <summary>Should writers add an object size index when writing a pack.</summary>
	/// <value>true to write an object-size index with the pack</value>
	public virtual bool IsWriteObjSizeIndex => this.minBytesForObjSizeIndex >= 0;

	/// <summary>
	/// Update properties by setting fields from the configuration.
	///
	/// If a property's corresponding variable is not defined in the supplied
	/// configuration, then it is left unmodified.
	/// </summary>
	/// <param name="rc">configuration to read properties from.</param>
	public virtual void FromConfig(Config rc) {
		MaxDeltaDepth = rc.GetInt(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_DEPTH, MaxDeltaDepth);
		DeltaSearchWindowSize = rc.GetInt(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_WINDOW, DeltaSearchWindowSize);
		DeltaSearchMemoryLimit = rc.GetLong(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_WINDOW_MEMORY, DeltaSearchMemoryLimit);
		DeltaCacheSize = rc.GetLong(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_DELTA_CACHE_SIZE, DeltaCacheSize);
		DeltaCacheLimit = rc.GetInt(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_DELTA_CACHE_LIMIT, DeltaCacheLimit);
		CompressionLevel = rc.GetInt(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_COMPRESSION, rc.GetInt(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_KEY_COMPRESSION, CompressionLevel));
		IndexVersion = rc.GetInt(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_INDEXVERSION, IndexVersion);
		BigFileThreshold = rc.GetInt(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_KEY_BIGFILE_THRESHOLD, BigFileThreshold);
		Threads = rc.GetInt(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_THREADS, Threads);
		// These variables aren't standardized
		IsReuseDeltas = rc.GetBoolean(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_REUSE_DELTAS, IsReuseDeltas);
		IsReuseObjects = rc.GetBoolean(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_REUSE_OBJECTS, IsReuseObjects);
		IsDeltaCompress = rc.GetBoolean(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_DELTA_COMPRESSION, IsDeltaCompress);
		CutDeltaChains = rc.GetBoolean(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_CUT_DELTACHAINS, CutDeltaChains);
		SinglePack = rc.GetBoolean(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_SINGLE_PACK, SinglePack);
		WriteReverseIndex = rc.GetBoolean(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_WRITE_REVERSE_INDEX, WriteReverseIndex);
		bool buildBitmapsFromConfig = rc.GetBoolean(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_BUILD_BITMAPS, BuildBitmaps);
		BuildBitmaps = buildBitmapsFromConfig;
		IsPackKeptObjects = rc.GetBoolean(ConfigConstants.CONFIG_REPACK_SECTION, ConfigConstants.CONFIG_KEY_PACK_KEPT_OBJECTS, buildBitmapsFromConfig || IsPackKeptObjects);
		BitmapContiguousCommitCount = rc.GetInt(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_BITMAP_CONTIGUOUS_COMMIT_COUNT, BitmapContiguousCommitCount);
		BitmapRecentCommitCount = rc.GetInt(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_BITMAP_RECENT_COMMIT_COUNT, BitmapRecentCommitCount);
		BitmapRecentCommitSpan = rc.GetInt(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_BITMAP_RECENT_COMMIT_SPAN, BitmapRecentCommitSpan);
		BitmapDistantCommitSpan = rc.GetInt(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_BITMAP_DISTANT_COMMIT_SPAN, BitmapDistantCommitSpan);
		BitmapExcessiveBranchCount = rc.GetInt(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_BITMAP_EXCESSIVE_BRANCH_COUNT, BitmapExcessiveBranchCount);
		BitmapExcessiveBranchTipCount = rc.GetInt(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_BITMAP_EXCESSIVE_BRANCH_TIP_COUNT, BitmapExcessiveBranchTipCount);
		BitmapInactiveBranchAgeInDays = rc.GetInt(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_BITMAP_INACTIVE_BRANCH_AGE_INDAYS, BitmapInactiveBranchAgeInDays);
		string[] excludedRefsPrefixesArray = rc.GetStringList(ConfigConstants.CONFIG_PACK_SECTION, null, ConfigConstants.CONFIG_KEY_BITMAP_EXCLUDED_REFS_PREFIXES);
		if (excludedRefsPrefixesArray.Length > 0) {
			BitmapExcludedRefsPrefixes = excludedRefsPrefixesArray;
		}
		SearchForReuseTimeout = Duration.OfSeconds(rc.GetTimeUnit(ConfigConstants.CONFIG_PACK_SECTION, null, ConfigConstants.CONFIG_KEY_SEARCH_FOR_REUSE_TIMEOUT, SearchForReuseTimeout.GetSeconds(), TimeUnit.SECONDS));
		IsWaitPreventRacyPack = rc.GetBoolean(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_WAIT_PREVENT_RACYPACK, IsWaitPreventRacyPack);
		MinSizePreventRacyPack = rc.GetLong(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_MIN_SIZE_PREVENT_RACYPACK, MinSizePreventRacyPack);
		MinBytesForObjSizeIndex = rc.GetInt(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_MIN_BYTES_OBJ_SIZE_INDEX, DEFAULT_MIN_BYTES_FOR_OBJ_SIZE_INDEX);
		IsPreserveOldPacks = rc.GetBoolean(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_PRESERVE_OLD_PACKS, DEFAULT_PRESERVE_OLD_PACKS);
		PrunePreserved = rc.GetBoolean(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_PRUNE_PRESERVED, DEFAULT_PRUNE_PRESERVED);
	}

	public override string ToString() {
		StringBuilder b = new StringBuilder();
		b.Append("maxDeltaDepth=").Append(MaxDeltaDepth);
		//$NON-NLS-1$
		b.Append(", deltaSearchWindowSize=").Append(DeltaSearchWindowSize);
		//$NON-NLS-1$
		b.Append(", deltaSearchMemoryLimit=").Append(DeltaSearchMemoryLimit);
		b.Append(", deltaCacheSize=").Append(DeltaCacheSize);
		//$NON-NLS-1$
		b.Append(", deltaCacheLimit=").Append(DeltaCacheLimit);
		//$NON-NLS-1$
		b.Append(", compressionLevel=").Append(CompressionLevel);
		//$NON-NLS-1$
		b.Append(", indexVersion=").Append(IndexVersion);
		//$NON-NLS-1$
		b.Append(", bigFileThreshold=").Append(BigFileThreshold);
		//$NON-NLS-1$
		b.Append(", threads=").Append(Threads);
		//$NON-NLS-1$
		b.Append(", reuseDeltas=").Append(IsReuseDeltas);
		//$NON-NLS-1$
		b.Append(", reuseObjects=").Append(IsReuseObjects);
		//$NON-NLS-1$
		b.Append(", deltaCompress=").Append(IsDeltaCompress);
		//$NON-NLS-1$
		b.Append(", writeReverseIndex=").Append(WriteReverseIndex);
		//$NON-NLS-1$
		b.Append(", buildBitmaps=").Append(BuildBitmaps);
		//$NON-NLS-1$
		b.Append(", bitmapContiguousCommitCount=").Append(BitmapContiguousCommitCount);
		b.Append(", bitmapRecentCommitCount=").Append(BitmapRecentCommitCount);
		b.Append(", bitmapRecentCommitSpan=").Append(BitmapRecentCommitSpan);
		b.Append(", bitmapDistantCommitSpan=").Append(BitmapDistantCommitSpan);
		b.Append(", bitmapExcessiveBranchCount=").Append(BitmapExcessiveBranchCount);
		b.Append(", bitmapInactiveBranchAge=").Append(BitmapInactiveBranchAgeInDays);
		b.Append(", searchForReuseTimeout").Append(SearchForReuseTimeout);
		b.Append(", singlePack=").Append(SinglePack);
		//$NON-NLS-1$
		b.Append(", minBytesForObjSizeIndex=").Append(MinBytesForObjSizeIndex);
		return b.ToString();
	}
}
