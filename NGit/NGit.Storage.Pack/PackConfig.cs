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
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using Repository = NGit.Repository;

/*
 * Configuration used by a pack writer when constructing the stream.
 *
 * A configuration may be modified once created, but should not be modified
 * while it is being used by a PackWriter. If a configuration is not modified it
 * is safe to share the same configuration instance between multiple concurrent
 * threads executing different PackWriters.
 */
public class PackConfig {
	/*
	 * Default value of deltas reuse option: {@value}
	 *
	 * @see #setReuseDeltas(boolean)
	 */
	public const bool DEFAULT_REUSE_DELTAS = true;

	/*
	 * Default value of objects reuse option: {@value}
	 *
	 * @see #setReuseObjects(boolean)
	 */
	public const bool DEFAULT_REUSE_OBJECTS = true;

	/*
	 * Default value of keep old packs option: {@value}
	 * @see #setPreserveOldPacks(boolean)
	 * @since 4.7
	 */
	public const bool DEFAULT_PRESERVE_OLD_PACKS = false;

	/*
	 * Default value of prune old packs option: {@value}
	 * @see #setPrunePreserved(boolean)
	 * @since 4.7
	 */
	public const bool DEFAULT_PRUNE_PRESERVED = false;

	/*
	 * Default value of delta compress option: {@value}
	 *
	 * @see #setDeltaCompress(boolean)
	 */
	public const bool DEFAULT_DELTA_COMPRESS = true;

	/*
	 * Default value of delta base as offset option: {@value}
	 *
	 * @see #setDeltaBaseAsOffset(boolean)
	 */
	public const bool DEFAULT_DELTA_BASE_AS_OFFSET = false;

	/*
	 * Default value of maximum delta chain depth: {@value}
	 *
	 * @see #setMaxDeltaDepth(int)
	 */
	public const int DEFAULT_MAX_DELTA_DEPTH = 50;

	/*
	 * Default window size during packing: {@value}
	 *
	 * @see #setDeltaSearchWindowSize(int)
	 */
	public const int DEFAULT_DELTA_SEARCH_WINDOW_SIZE = 10;

	private const int MB = 1 << 20;

	/*
	 * Default big file threshold: {@value}
	 *
	 * @see #setBigFileThreshold(int)
	 */
	public const int DEFAULT_BIG_FILE_THRESHOLD = 50 * MB;

	/*
	 * Default if we wait before opening a newly written pack to prevent its
	 * lastModified timestamp could be racy
	 *
	 * @since 5.1.8
	 */
	public const bool DEFAULT_WAIT_PREVENT_RACY_PACK = false;

	/*
	 * Default if we wait before opening a newly written pack to prevent its
	 * lastModified timestamp could be racy
	 *
	 * @since 5.1.8
	 */
	public const long DEFAULT_MINSIZE_PREVENT_RACY_PACK = 100 * MB;

	/*
	 * Default delta cache size: {@value}
	 *
	 * @see #setDeltaCacheSize(long)
	 */
	public const long DEFAULT_DELTA_CACHE_SIZE = 50 * 1024 * 1024;

	/*
	 * Default delta cache limit: {@value}
	 *
	 * @see #setDeltaCacheLimit(int)
	 */
	public const int DEFAULT_DELTA_CACHE_LIMIT = 100;

	/*
	 * Default index version: {@value}
	 *
	 * @see #setIndexVersion(int)
	 */
	public const int DEFAULT_INDEX_VERSION = 2;

	/*
	 * Default value of the write reverse index option: {@value}
	 *
	 * @see #setWriteReverseIndex(boolean)
	 * @since 6.6
	 */
	public const bool DEFAULT_WRITE_REVERSE_INDEX = false;

	/*
	 * Default value of the build bitmaps option: {@value}
	 *
	 * @see #setBuildBitmaps(boolean)
	 * @since 3.0
	 */
	public const bool DEFAULT_BUILD_BITMAPS = true;

	/*
	 * Default value for including objects in packs locked by .keep file when
	 * repacking: {@value}
	 *
	 * @see #setPackKeptObjects(boolean)
	 * @since 5.13.3
	 */
	public const bool DEFAULT_PACK_KEPT_OBJECTS = false;

	/*
	 * Default count of most recent commits to select for bitmaps. Only applies
	 * when bitmaps are enabled: {@value}
	 *
	 * @see #setBitmapContiguousCommitCount(int)
	 * @since 4.2
	 */
	public const int DEFAULT_BITMAP_CONTIGUOUS_COMMIT_COUNT = 100;

	/*
	 * Count at which the span between selected commits changes from
	 * "bitmapRecentCommitSpan" to "bitmapDistantCommitSpan". Only applies when
	 * bitmaps are enabled: {@value}
	 *
	 * @see #setBitmapRecentCommitCount(int)
	 * @since 4.2
	 */
	public const int DEFAULT_BITMAP_RECENT_COMMIT_COUNT = 20000;

	/*
	 * Default spacing between commits in recent history when selecting commits
	 * for bitmaps. Only applies when bitmaps are enabled: {@value}
	 *
	 * @see #setBitmapRecentCommitSpan(int)
	 * @since 4.2
	 */
	public const int DEFAULT_BITMAP_RECENT_COMMIT_SPAN = 100;

	/*
	 * Default spacing between commits in distant history when selecting commits
	 * for bitmaps. Only applies when bitmaps are enabled: {@value}
	 *
	 * @see #setBitmapDistantCommitSpan(int)
	 * @since 4.2
	 */
	public const int DEFAULT_BITMAP_DISTANT_COMMIT_SPAN = 5000;

	/*
	 * Default count of branches required to activate inactive branch commit
	 * selection. If the number of branches is less than this then bitmaps for
	 * the entire commit history of all branches will be created, otherwise
	 * branches marked as "inactive" will have coverage for only partial
	 * history: {@value}
	 *
	 * @see #setBitmapExcessiveBranchCount(int)
	 * @since 4.2
	 */
	public const int DEFAULT_BITMAP_EXCESSIVE_BRANCH_COUNT = 100;

	/*
	 * Default maxium count of branches to create tip bitmaps for. If the number
	 * of branches exceeds this, then tip bitmaps will only be created for the
	 * most recently active branches. Branches exceeding this count will receive
	 * 0 bitmaps: {@value #DEFAULT_BITMAP_EXCESSIVE_BRANCH_TIP_COUNT}
	 *
	 * @see #setBitmapExcessiveBranchTipCount(int)
	 * @since 6.9
	 */
	public const int DEFAULT_BITMAP_EXCESSIVE_BRANCH_TIP_COUNT = Integer.MAX_VALUE;

	/*
	 * Default age at which a branch is considered inactive. Age is taken as the
	 * number of days ago that the most recent commit was made to a branch. Only
	 * affects bitmap processing if bitmaps are enabled and the
	 * "excessive branch count" has been exceeded: {@value}
	 *
	 * @see #setBitmapInactiveBranchAgeInDays(int)
	 * @since 4.2
	 */
	public const int DEFAULT_BITMAP_INACTIVE_BRANCH_AGE_IN_DAYS = 90;

	/*
	 * Default refs prefixes excluded from the calculation of pack bitmaps.
	 *
	 * @see #setBitmapExcludedRefsPrefixes(String[])
	 * @since 5.13.2
	 */
	public static readonly string[] DEFAULT_BITMAP_EXCLUDED_REFS_PREFIXES = new string[0];

	/*
	 * Default minimum size for an object to be included in the size index:
	 * {@value}
	 *
	 * @see #setMinBytesForObjSizeIndex(int)
	 * @since 6.5
	 */
	public const int DEFAULT_MIN_BYTES_FOR_OBJ_SIZE_INDEX = -1;

	/*
	 * Default max time to spend during the search for reuse phase.
	 *
	 * This optimization is disabled by default: {@link Integer#MAX_VALUE} seconds.
	 *
	 * @see #setSearchForReuseTimeout(Duration)
	 * @since 5.13
	 */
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

	/*
	 * Create a default configuration.
	 */
	public PackConfig() {
		// Fields are initialized to defaults.
	}

	/*
	 * Create a configuration honoring the repository's settings.
	 *
	 * @param db
	 *            the repository to read settings from. The repository is not
	 *            retained by the new configuration, instead its settings are
	 *            copied during the constructor.
	 */
	public PackConfig(Repository db) {
		FromConfig(db.GetConfig());
	}

	/*
	 * Create a configuration honoring settings in a
	 * {@link org.eclipse.jgit.lib.Config}.
	 *
	 * @param cfg
	 *            the source to read settings from. The source is not retained
	 *            by the new configuration, instead its settings are copied
	 *            during the constructor.
	 */
	public PackConfig(Config cfg) {
		FromConfig(cfg);
	}

	/*
	 * Copy an existing configuration to a new instance.
	 *
	 * @param cfg
	 *            the source configuration to copy from.
	 */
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

	/*
	 * Check whether to reuse deltas existing in repository.
	 *
	 * Default setting: {@value #DEFAULT_REUSE_DELTAS}
	 *
	 * @return true if object is configured to reuse deltas; false otherwise.
	 */
	public virtual bool IsReuseDeltas {
		get {
			return reuseDeltas;
		}
		/*
		 * Set reuse deltas configuration option for the writer.
		 *
		 * When enabled, writer will search for delta representation of object in
		 * repository and use it if possible. Normally, only deltas with base to
		 * another object existing in set of objects to pack will be used. The
		 * exception however is thin-packs where the base object may exist on the
		 * other side.
		 *
		 * When raw delta data is directly copied from a pack file, its checksum is
		 * computed to verify the data is not corrupt.
		 *
		 * Default setting: {@value #DEFAULT_REUSE_DELTAS}
		 *
		 * @param reuseDeltas
		 *            boolean indicating whether or not try to reuse deltas.
		 */
		set {
			this.reuseDeltas = value;
		}
	}

	/*
	 * Checks whether to reuse existing objects representation in repository.
	 *
	 * Default setting: {@value #DEFAULT_REUSE_OBJECTS}
	 *
	 * @return true if writer is configured to reuse objects representation from
	 *         pack; false otherwise.
	 */
	public virtual bool IsReuseObjects {
		get {
			return reuseObjects;
		}
		/*
		 * Set reuse objects configuration option for the writer.
		 *
		 * If enabled, writer searches for compressed representation in a pack file.
		 * If possible, compressed data is directly copied from such a pack file.
		 * Data checksum is verified.
		 *
		 * Default setting: {@value #DEFAULT_REUSE_OBJECTS}
		 *
		 * @param reuseObjects
		 *            boolean indicating whether or not writer should reuse existing
		 *            objects representation.
		 */
		set {
			this.reuseObjects = value;
		}
	}

	/*
	 * Checks whether to preserve old packs in a preserved directory
	 *
	 * Default setting: {@value #DEFAULT_PRESERVE_OLD_PACKS}
	 *
	 * @return true if repacking will preserve old pack files.
	 * @since 4.7
	 */
	public virtual bool IsPreserveOldPacks {
		get {
			return preserveOldPacks;
		}
		/*
		 * Set preserve old packs configuration option for repacking.
		 *
		 * If enabled, old pack files are moved into a preserved subdirectory instead
		 * of being deleted
		 *
		 * Default setting: {@value #DEFAULT_PRESERVE_OLD_PACKS}
		 *
		 * @param preserveOldPacks
		 *            boolean indicating whether or not preserve old pack files
		 * @since 4.7
		 */
		set {
			this.preserveOldPacks = value;
		}
	}

	/*
	 * Checks whether to remove preserved pack files in a preserved directory
	 *
	 * Default setting: {@value #DEFAULT_PRUNE_PRESERVED}
	 *
	 * @return true if repacking will remove preserved pack files.
	 * @since 4.7
	 */
	public virtual bool PrunePreserved {
		get {
			return prunePreserved;
		}
		/*
		 * Set prune preserved configuration option for repacking.
		 *
		 * If enabled, preserved pack files are removed from a preserved subdirectory
		 *
		 * Default setting: {@value #DEFAULT_PRESERVE_OLD_PACKS}
		 *
		 * @param prunePreserved
		 *            boolean indicating whether or not preserve old pack files
		 * @since 4.7
		 */
		set {
			this.prunePreserved = value;
		}
	}

	/*
	 * True if writer can use offsets to point to a delta base.
	 *
	 * If true the writer may choose to use an offset to point to a delta base
	 * in the same pack, this is a newer style of reference that saves space.
	 * False if the writer has to use the older (and more compatible style) of
	 * storing the full ObjectId of the delta base.
	 *
	 * Default setting: {@value #DEFAULT_DELTA_BASE_AS_OFFSET}
	 *
	 * @return true if delta base is stored as an offset; false if it is stored
	 *         as an ObjectId.
	 */
	public virtual bool IsDeltaBaseAsOffset {
		get {
			return deltaBaseAsOffset;
		}
		/*
		 * Set writer delta base format.
		 *
		 * Delta base can be written as an offset in a pack file (new approach
		 * reducing file size) or as an object id (legacy approach, compatible with
		 * old readers).
		 *
		 * Default setting: {@value #DEFAULT_DELTA_BASE_AS_OFFSET}
		 *
		 * @param deltaBaseAsOffset
		 *            boolean indicating whether delta base can be stored as an
		 *            offset.
		 */
		set {
			this.deltaBaseAsOffset = value;
		}
	}

	/*
	 * Check whether the writer will create new deltas on the fly.
	 *
	 * Default setting: {@value #DEFAULT_DELTA_COMPRESS}
	 *
	 * @return true if the writer will create a new delta when either
	 *         {@link #isReuseDeltas()} is false, or no suitable delta is
	 *         available for reuse.
	 */
	public virtual bool IsDeltaCompress {
		get {
			return deltaCompress;
		}
		/*
		 * Set whether or not the writer will create new deltas on the fly.
		 *
		 * Default setting: {@value #DEFAULT_DELTA_COMPRESS}
		 *
		 * @param deltaCompress
		 *            true to create deltas when {@link #isReuseDeltas()} is false,
		 *            or when a suitable delta isn't available for reuse. Set to
		 *            false to write whole objects instead.
		 */
		set {
			this.deltaCompress = value;
		}
	}

	/*
	 * Get maximum depth of delta chain set up for the writer.
	 *
	 * Generated chains are not longer than this value.
	 *
	 * Default setting: {@value #DEFAULT_MAX_DELTA_DEPTH}
	 *
	 * @return maximum delta chain depth.
	 */
	public virtual int MaxDeltaDepth {
		get {
			return maxDeltaDepth;
		}
		/*
		 * Set up maximum depth of delta chain for the writer.
		 *
		 * Generated chains are not longer than this value. Too low value causes low
		 * compression level, while too big makes unpacking (reading) longer.
		 *
		 * Default setting: {@value #DEFAULT_MAX_DELTA_DEPTH}
		 *
		 * @param maxDeltaDepth
		 *            maximum delta chain depth.
		 */
		set {
			this.maxDeltaDepth = value;
		}
	}

	/*
	 * Whether existing delta chains should be cut at
	 * {@link #getMaxDeltaDepth()}.
	 *
	 * @return true if existing delta chains should be cut at
	 *         {@link #getMaxDeltaDepth()}. Default is false, allowing existing
	 *         chains to be of any length.
	 * @since 3.0
	 */
	public virtual bool CutDeltaChains {
		get {
			return cutDeltaChains;
		}
		/*
		 * Enable cutting existing delta chains at {@link #getMaxDeltaDepth()}.
		 *
		 * By default this is disabled and existing chains are kept at whatever
		 * length a prior packer was configured to create. This allows objects to be
		 * packed one with a large depth (for example 250), and later to quickly
		 * repack the repository with a shorter depth (such as 50), but reusing the
		 * complete delta chains created by the earlier 250 depth.
		 *
		 * @param cut
		 *            true to cut existing chains.
		 * @since 3.0
		 */
		set {
			cutDeltaChains = value;
		}
	}

	/*
	 * Whether all of refs/* should be packed in a single pack.
	 *
	 * @return true if all of refs/* should be packed in a single pack. Default
	 *         is false, packing a separate GC_REST pack for references outside
	 *         of refs/heads/* and refs/tags/*.
	 * @since 4.9
	 */
	public virtual bool SinglePack {
		get {
			return singlePack;
		}
		/*
		 * If {@code true}, packs a single GC pack for all objects reachable from
		 * refs/*. Otherwise packs the GC pack with objects reachable from
		 * refs/heads/* and refs/tags/*, and a GC_REST pack with the remaining
		 * reachable objects. Disabled by default, packing GC and GC_REST.
		 *
		 * @param single
		 *            true to pack a single GC pack rather than GC and GC_REST packs
		 * @since 4.9
		 */
		set {
			singlePack = value;
		}
	}

	/*
	 * Get the number of objects to try when looking for a delta base.
	 *
	 * This limit is per thread, if 4 threads are used the actual memory used
	 * will be 4 times this value.
	 *
	 * Default setting: {@value #DEFAULT_DELTA_SEARCH_WINDOW_SIZE}
	 *
	 * @return the object count to be searched.
	 */
	public virtual int DeltaSearchWindowSize {
		get {
			return deltaSearchWindowSize;
		}
		/*
		 * Set the number of objects considered when searching for a delta base.
		 *
		 * Default setting: {@value #DEFAULT_DELTA_SEARCH_WINDOW_SIZE}
		 *
		 * @param objectCount
		 *            number of objects to search at once. Must be at least 2.
		 */
		set {
			if (value <= 2) {
				IsDeltaCompress = false;
			}
			else {
				deltaSearchWindowSize = value;
			}
		}
	}

	/*
	 * Get maximum number of bytes to put into the delta search window.
	 *
	 * Default setting is 0, for an unlimited amount of memory usage. Actual
	 * memory used is the lower limit of either this setting, or the sum of
	 * space used by at most {@link #getDeltaSearchWindowSize()} objects.
	 *
	 * This limit is per thread, if 4 threads are used the actual memory limit
	 * will be 4 times this value.
	 *
	 * @return the memory limit.
	 */
	public virtual long DeltaSearchMemoryLimit {
		get {
			return deltaSearchMemoryLimit;
		}
		/*
		 * Set the maximum number of bytes to put into the delta search window.
		 *
		 * Default setting is 0, for an unlimited amount of memory usage. If the
		 * memory limit is reached before {@link #getDeltaSearchWindowSize()} the
		 * window size is temporarily lowered.
		 *
		 * @param memoryLimit
		 *            Maximum number of bytes to load at once, 0 for unlimited.
		 */
		set {
			deltaSearchMemoryLimit = value;
		}
	}

	/*
	 * Get the size of the in-memory delta cache.
	 *
	 * This limit is for the entire writer, even if multiple threads are used.
	 *
	 * Default setting: {@value #DEFAULT_DELTA_CACHE_SIZE}
	 *
	 * @return maximum number of bytes worth of delta data to cache in memory.
	 *         If 0 the cache is infinite in size (up to the JVM heap limit
	 *         anyway). A very tiny size such as 1 indicates the cache is
	 *         effectively disabled.
	 */
	public virtual long DeltaCacheSize {
		get {
			return deltaCacheSize;
		}
		/*
		 * Set the maximum number of bytes of delta data to cache.
		 *
		 * During delta search, up to this many bytes worth of small or hard to
		 * compute deltas will be stored in memory. This cache speeds up writing by
		 * allowing the cached entry to simply be dumped to the output stream.
		 *
		 * Default setting: {@value #DEFAULT_DELTA_CACHE_SIZE}
		 *
		 * @param size
		 *            number of bytes to cache. Set to 0 to enable an infinite
		 *            cache, set to 1 (an impossible size for any delta) to disable
		 *            the cache.
		 */
		set {
			deltaCacheSize = value;
		}
	}

	/*
	 * Maximum size in bytes of a delta to cache.
	 *
	 * Default setting: {@value #DEFAULT_DELTA_CACHE_LIMIT}
	 *
	 * @return maximum size (in bytes) of a delta that should be cached.
	 */
	public virtual int DeltaCacheLimit {
		get {
			return deltaCacheLimit;
		}
		/*
		 * Set the maximum size of a delta that should be cached.
		 *
		 * During delta search, any delta smaller than this size will be cached, up
		 * to the {@link #getDeltaCacheSize()} maximum limit. This speeds up writing
		 * by allowing these cached deltas to be output as-is.
		 *
		 * Default setting: {@value #DEFAULT_DELTA_CACHE_LIMIT}
		 *
		 * @param size
		 *            maximum size (in bytes) of a delta to be cached.
		 */
		set {
			deltaCacheLimit = value;
		}
	}

	/*
	 * Get the maximum file size that will be delta compressed.
	 *
	 * Files bigger than this setting will not be delta compressed, as they are
	 * more than likely already highly compressed binary data files that do not
	 * delta compress well, such as MPEG videos.
	 *
	 * Default setting: {@value #DEFAULT_BIG_FILE_THRESHOLD}
	 *
	 * @return the configured big file threshold.
	 */
	public virtual int BigFileThreshold {
		get {
			return bigFileThreshold;
		}
		/*
		 * Set the maximum file size that should be considered for deltas.
		 *
		 * Default setting: {@value #DEFAULT_BIG_FILE_THRESHOLD}
		 *
		 * @param bigFileThreshold
		 *            the limit, in bytes.
		 */
		set {
			this.bigFileThreshold = value;
		}
	}

	/*
	 * Get whether we wait before opening a newly written pack to prevent its
	 * lastModified timestamp could be racy
	 *
	 * @return whether we wait before opening a newly written pack to prevent
	 *         its lastModified timestamp could be racy
	 * @since 5.1.8
	 */
	public virtual bool IsWaitPreventRacyPack {
		get {
			return waitPreventRacyPack;
		}
		/*
		 * Set whether we wait before opening a newly written pack to prevent its
		 * lastModified timestamp could be racy
		 *
		 * @param waitPreventRacyPack
		 *            whether we wait before opening a newly written pack to prevent
		 *            its lastModified timestamp could be racy
		 * @since 5.1.8
		 */
		set {
			this.waitPreventRacyPack = value;
		}
	}

	/*
	 * Get whether we wait before opening a newly written pack to prevent its
	 * lastModified timestamp could be racy. Returns {@code true} if
	 * {@code waitToPreventRacyPack = true} and
	 * {@code packSize > minSizePreventRacyPack}, {@code false} otherwise.
	 *
	 * @param packSize
	 *            size of the pack file
	 *
	 * @return whether we wait before opening a newly written pack to prevent
	 *         its lastModified timestamp could be racy
	 * @since 5.1.8
	 */
	public virtual bool DoWaitPreventRacyPack(long packSize) {
		return IsWaitPreventRacyPack && packSize > MinSizePreventRacyPack;
	}

	/*
	 * Get minimum packfile size for which we wait before opening a newly
	 * written pack to prevent its lastModified timestamp could be racy if
	 * {@code isWaitToPreventRacyPack} is {@code true}.
	 *
	 * @return minimum packfile size, default is 100 MiB
	 *
	 * @since 5.1.8
	 */
	public virtual long MinSizePreventRacyPack {
		get {
			return minSizePreventRacyPack;
		}
		/*
		 * Set minimum packfile size for which we wait before opening a newly
		 * written pack to prevent its lastModified timestamp could be racy if
		 * {@code isWaitToPreventRacyPack} is {@code true}.
		 *
		 * @param minSizePreventRacyPack
		 *            minimum packfile size, default is 100 MiB
		 *
		 * @since 5.1.8
		 */
		set {
			this.minSizePreventRacyPack = value;
		}
	}

	/*
	 * Get the compression level applied to objects in the pack.
	 *
	 * Default setting: {@value java.util.zip.Deflater#DEFAULT_COMPRESSION}
	 *
	 * @return current compression level, see {@link java.util.zip.Deflater}.
	 */
	public virtual int CompressionLevel {
		get {
			return compressionLevel;
		}
		/*
		 * Set the compression level applied to objects in the pack.
		 *
		 * Default setting: {@value java.util.zip.Deflater#DEFAULT_COMPRESSION}
		 *
		 * @param level
		 *            compression level, must be a valid level recognized by the
		 *            {@link java.util.zip.Deflater} class.
		 */
		set {
			compressionLevel = value;
		}
	}

	/*
	 * Get the number of threads used during delta compression.
	 *
	 * Default setting: 0 (auto-detect processors)
	 *
	 * @return number of threads used for delta compression. 0 will auto-detect
	 *         the threads to the number of available processors.
	 */
	public virtual int Threads {
		get {
			return threads;
		}
		/*
		 * Set the number of threads to use for delta compression.
		 *
		 * During delta compression, if there are enough objects to be considered
		 * the writer will start up concurrent threads and allow them to compress
		 * different sections of the repository concurrently.
		 *
		 * An application thread pool can be set by {@link #setExecutor(Executor)}.
		 * If not set a temporary pool will be created by the writer, and torn down
		 * automatically when compression is over.
		 *
		 * Default setting: 0 (auto-detect processors)
		 *
		 * @param threads
		 *            number of threads to use. If &lt;= 0 the number of available
		 *            processors for this JVM is used.
		 */
		set {
			this.threads = value;
		}
	}

	/*
	 * Get the preferred thread pool to execute delta search on.
	 *
	 * @return the preferred thread pool to execute delta search on.
	 */
	public virtual global::Sharpen.Executor Executor {
		get {
			return executor;
		}
		/*
		 * Set the executor to use when using threads.
		 *
		 * During delta compression if the executor is non-null jobs will be queued
		 * up on it to perform delta compression in parallel. Aside from setting the
		 * executor, the caller must set {@link #setThreads(int)} to enable threaded
		 * delta search.
		 *
		 * @param executor
		 *            executor to use for threads. Set to null to create a temporary
		 *            executor just for the writer.
		 */
		set {
			this.executor = value;
		}
	}

	/*
	 * Get the pack index file format version this instance creates.
	 *
	 * Default setting: {@value #DEFAULT_INDEX_VERSION}
	 *
	 * @return the index version, the special version 0 designates the oldest
	 *         (most compatible) format available for the objects.
	 * @see BasePackIndexWriter
	 */
	public virtual int IndexVersion {
		get {
			return indexVersion;
		}
		/*
		 * Set the pack index file format version this instance will create.
		 *
		 * Default setting: {@value #DEFAULT_INDEX_VERSION}
		 *
		 * @param version
		 *            the version to write. The special version 0 designates the
		 *            oldest (most compatible) format available for the objects.
		 * @see BasePackIndexWriter
		 */
		set {
			indexVersion = value;
		}
	}

	/*
	 * True if the writer should write reverse index files.
	 *
	 * Default setting: {@value #DEFAULT_WRITE_REVERSE_INDEX}
	 *
	 * @return whether the writer should write reverse index files
	 * @since 6.6
	 */
	public virtual bool WriteReverseIndex {
		get {
			return writeReverseIndex;
		}
		/*
		 * Set whether the writer will write reverse index files.
		 *
		 * Default setting: {@value #DEFAULT_WRITE_REVERSE_INDEX}
		 *
		 * @param writeReverseIndex
		 *            whether the writer should write reverse index files
		 * @since 6.6
		 */
		set {
			this.writeReverseIndex = value;
		}
	}

	/*
	 * True if writer is allowed to build bitmaps for indexes.
	 *
	 * Default setting: {@value #DEFAULT_BUILD_BITMAPS}
	 *
	 * @return true if delta base is the writer can choose to output an index
	 *         with bitmaps.
	 * @since 3.0
	 */
	public virtual bool BuildBitmaps {
		get {
			return buildBitmaps;
		}
		/*
		 * Set writer to allow building bitmaps for supported pack files.
		 *
		 * Index files can include bitmaps to speed up future ObjectWalks.
		 *
		 * Default setting: {@value #DEFAULT_BUILD_BITMAPS}
		 *
		 * @param buildBitmaps
		 *            boolean indicating whether bitmaps may be included in the
		 *            index.
		 * @since 3.0
		 */
		set {
			this.buildBitmaps = value;
		}
	}

	/*
	 * True if objects in `.keep` files should be included when repacking.
	 *
	 * Default setting: {@value #DEFAULT_PACK_KEPT_OBJECTS}
	 *
	 * @return True if objects in `.keep` files should be included when
	 *         repacking.
	 * @since 5.13.3
	 */
	public virtual bool IsPackKeptObjects {
		get {
			return packKeptObjects;
		}
		/*
		 * Set whether to include objects in `.keep` files when repacking.
		 *
		 * <p>
		 * Default setting: {@value #DEFAULT_PACK_KEPT_OBJECTS}
		 *
		 * @param packKeptObjects
		 *            boolean indicating whether to include objects in `.keep` files
		 *            when repacking.
		 * @since 5.13.3
		 */
		set {
			this.packKeptObjects = value;
		}
	}

	/*
	 * Get the count of most recent commits for which to build bitmaps.
	 *
	 * Default setting: {@value #DEFAULT_BITMAP_CONTIGUOUS_COMMIT_COUNT}
	 *
	 * @return the count of most recent commits for which to build bitmaps
	 * @since 4.2
	 */
	public virtual int BitmapContiguousCommitCount {
		get {
			return bitmapContiguousCommitCount;
		}
		/*
		 * Set the count of most recent commits for which to build bitmaps.
		 *
		 * Default setting: {@value #DEFAULT_BITMAP_CONTIGUOUS_COMMIT_COUNT}
		 *
		 * @param count
		 *            the count of most recent commits for which to build bitmaps
		 * @since 4.2
		 */
		set {
			bitmapContiguousCommitCount = value;
		}
	}

	/*
	 * Get the count at which to switch from "bitmapRecentCommitSpan" to
	 * "bitmapDistantCommitSpan".
	 *
	 * Default setting: {@value #DEFAULT_BITMAP_RECENT_COMMIT_COUNT}
	 *
	 * @return the count for switching between recent and distant spans
	 * @since 4.2
	 */
	public virtual int BitmapRecentCommitCount {
		get {
			return bitmapRecentCommitCount;
		}
		/*
		 * Set the count at which to switch from "bitmapRecentCommitSpan" to
		 * "bitmapDistantCommitSpan".
		 *
		 * Default setting: {@value #DEFAULT_BITMAP_RECENT_COMMIT_COUNT}
		 *
		 * @param count
		 *            the count for switching between recent and distant spans
		 * @since 4.2
		 */
		set {
			bitmapRecentCommitCount = value;
		}
	}

	/*
	 * Get the span of commits when building bitmaps for recent history.
	 *
	 * Default setting: {@value #DEFAULT_BITMAP_RECENT_COMMIT_SPAN}
	 *
	 * @return the span of commits when building bitmaps for recent history
	 * @since 4.2
	 */
	public virtual int BitmapRecentCommitSpan {
		get {
			return bitmapRecentCommitSpan;
		}
		/*
		 * Set the span of commits when building bitmaps for recent history.
		 *
		 * Default setting: {@value #DEFAULT_BITMAP_RECENT_COMMIT_SPAN}
		 *
		 * @param span
		 *            the span of commits when building bitmaps for recent history
		 * @since 4.2
		 */
		set {
			bitmapRecentCommitSpan = value;
		}
	}

	/*
	 * Get the span of commits when building bitmaps for distant history.
	 *
	 * Default setting: {@value #DEFAULT_BITMAP_DISTANT_COMMIT_SPAN}
	 *
	 * @return the span of commits when building bitmaps for distant history
	 * @since 4.2
	 */
	public virtual int BitmapDistantCommitSpan {
		get {
			return bitmapDistantCommitSpan;
		}
		/*
		 * Set the span of commits when building bitmaps for distant history.
		 *
		 * Default setting: {@value #DEFAULT_BITMAP_DISTANT_COMMIT_SPAN}
		 *
		 * @param span
		 *            the span of commits when building bitmaps for distant history
		 * @since 4.2
		 */
		set {
			bitmapDistantCommitSpan = value;
		}
	}

	/*
	 * Get the count of branches deemed "excessive". If the count of branches in
	 * a repository exceeds this number and bitmaps are enabled, "inactive"
	 * branches will have fewer bitmaps than "active" branches.
	 *
	 * Default setting: {@value #DEFAULT_BITMAP_EXCESSIVE_BRANCH_COUNT}. See
	 * also {@link #getBitmapExcessiveBranchTipCount}.
	 *
	 * @return the count of branches deemed "excessive"
	 * @since 4.2
	 */
	public virtual int BitmapExcessiveBranchCount {
		get {
			return bitmapExcessiveBranchCount;
		}
		/*
		 * Set the count of branches deemed "excessive". If the count of branches in
		 * a repository exceeds this number and bitmaps are enabled, "inactive"
		 * branches will have fewer bitmaps than "active" branches.
		 *
		 * Default setting: {@value #DEFAULT_BITMAP_EXCESSIVE_BRANCH_COUNT}. See
		 * also {@link #setBitmapExcessiveBranchTipCount(int)}.
		 *
		 * @param count
		 *            the count of branches deemed "excessive"
		 * @since 4.2
		 */
		set {
			bitmapExcessiveBranchCount = value;
		}
	}

	/*
	 * Get the count of branches deemed "excessive". If the count of branches in
	 * a repository exceeds this number and bitmaps are enabled, branches
	 * exceeding this count will have no bitmaps selected. Branches are indexed
	 * most recent first.
	 *
	 * <li>The first {@code DEFAULT_BITMAP_EXCESSIVE_BRANCH_COUNT} most active
	 * branches have full bitmap coverage.
	 * <li>The {@code DEFAULT_BITMAP_EXCESSIVE_BRANCH_COUNT} to {@code
	 * 	  DEFAULT_BITMAP_EXCESSIVE_BRANCH_TIP_COUNT} most active branches have
	 * only the tip commit covered.
	 * <li>The remaining branches have no bitmap coverage.
	 *
	 * If {@link #getBitmapExcessiveBranchCount()} is greater, then that value
	 * will override this value.
	 *
	 * Default setting: {@value #DEFAULT_BITMAP_EXCESSIVE_BRANCH_TIP_COUNT}
	 *
	 * @return the count of branch tips deemed "excessive"
	 * @since 6.9
	 */
	public virtual int BitmapExcessiveBranchTipCount {
		get {
			return bitmapExcessiveBranchTipCount;
		}
		/*
		 * Get the count of branches deemed "excessive". If the count of branches in
		 * a repository exceeds this number and bitmaps are enabled, branches
		 * exceeding this count will have no bitmaps selected. Branches are indexed
		 * most recent first.
		 *
		 * <li>The first {@code DEFAULT_BITMAP_EXCESSIVE_BRANCH_COUNT} most active
		 * branches have full bitmap coverage.
		 * <li>The {@code DEFAULT_BITMAP_EXCESSIVE_BRANCH_COUNT} to {@code
		 * 	  DEFAULT_BITMAP_EXCESSIVE_BRANCH_TIP_COUNT} most active branches have
		 * only the tip commit covered.
		 * <li>The remaining branches have no bitmap coverage.
		 *
		 * If {@link #getBitmapExcessiveBranchCount()} is greater, then that value
		 * will override this value.
		 *
		 * Default setting: {@value #DEFAULT_BITMAP_EXCESSIVE_BRANCH_TIP_COUNT}
		 *
		 * @param count
		 *            the count of branch tips deemed "excessive"
		 * @since 6.9
		 */
		set {
			bitmapExcessiveBranchTipCount = value;
		}
	}

	/*
	 * Get the age in days that marks a branch as "inactive".
	 *
	 * Default setting: {@value #DEFAULT_BITMAP_INACTIVE_BRANCH_AGE_IN_DAYS}
	 *
	 * @return the age in days that marks a branch as "inactive"
	 * @since 4.2
	 */
	public virtual int BitmapInactiveBranchAgeInDays {
		get {
			return bitmapInactiveBranchAgeInDays;
		}
		/*
		 * Set the age in days that marks a branch as "inactive".
		 *
		 * Default setting: {@link #DEFAULT_BITMAP_INACTIVE_BRANCH_AGE_IN_DAYS}
		 *
		 * @param ageInDays
		 *            the age in days that marks a branch as "inactive"
		 * @since 4.2
		 */
		set {
			bitmapInactiveBranchAgeInDays = value;
		}
	}

	/*
	 * Get the max time to spend during the search for reuse phase.
	 *
	 * Default setting: {@link #DEFAULT_SEARCH_FOR_REUSE_TIMEOUT}
	 *
	 * @return the maximum time to spend during the search for reuse phase.
	 * @since 5.13
	 */
	public virtual Duration SearchForReuseTimeout {
		get {
			return searchForReuseTimeout;
		}
		/*
		 * Set the max time to spend during the search for reuse phase.
		 *
		 * @param timeout
		 *            max time allowed during the search for reuse phase
		 *
		 *            Default setting: {@link #DEFAULT_SEARCH_FOR_REUSE_TIMEOUT}
		 * @since 5.13
		 */
		set {
			searchForReuseTimeout = value;
		}
	}

	/*
	 * Get the refs prefixes excluded from the Bitmap.
	 *
	 * @return the refs prefixes excluded from the Bitmap.
	 * @since 5.13.2
	 */
	public virtual string[] BitmapExcludedRefsPrefixes {
		get {
			return bitmapExcludedRefsPrefixes;
		}
		/*
		 * Set the refs prefixes excluded from the Bitmap.
		 *
		 * @param excludedRefsPrefixes
		 *            the refs prefixes excluded from the Bitmap.
		 * @since 5.13.2
		 */
		set {
			bitmapExcludedRefsPrefixes = value;
		}
	}

	/*
	 * Minimum size of an object (inclusive) to be added in the object size
	 * index.
	 *
	 * A negative value disables the writing of the object size index.
	 *
	 * @return minimum size an object must have to be included in the object
	 *         index.
	 * @since 6.5
	 */
	public virtual int MinBytesForObjSizeIndex {
		get {
			return minBytesForObjSizeIndex;
		}
		/*
		 * Set minimum size an object must have to be included in the object size
		 * index.
		 *
		 * A negative value disables the object index.
		 *
		 * @param minBytesForObjSizeIndex
		 *            minimum size (inclusive) of an object to be included in the
		 *            object size index. -1 disables the index.
		 * @since 6.5
		 */
		set {
			this.minBytesForObjSizeIndex = value;
		}
	}

	/*
	 * Should writers add an object size index when writing a pack.
	 *
	 * @return true to write an object-size index with the pack
	 * @since 6.5
	 */
	public virtual bool IsWriteObjSizeIndex => this.minBytesForObjSizeIndex >= 0;

	/*
	 * Update properties by setting fields from the configuration.
	 *
	 * If a property's corresponding variable is not defined in the supplied
	 * configuration, then it is left unmodified.
	 *
	 * @param rc
	 *            configuration to read properties from.
	 */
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
