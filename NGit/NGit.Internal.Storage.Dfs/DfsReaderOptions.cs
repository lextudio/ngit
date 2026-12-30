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
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using PackConfig = NGit.Storage.Pack.PackConfig;

/*
 * Options controlling how objects are read from a DFS stored repository.
 */
public class DfsReaderOptions {
	/* 1024 (number of bytes in one kibibyte/kilobyte) */
	public const int KiB = 1024;

	/* 1024 {@link #KiB} (number of bytes in one mebibyte/megabyte) */
	public const int MiB = 1024 * KiB;

	private int deltaBaseCacheLimit;

	private int streamFileThreshold;

	private int streamPackBufferSize;

	private bool loadRevIndexInParallel;

	private bool useObjectSizeIndex;

	private bool useMidxBitmaps;

	/*
	 * Create a default reader configuration.
	 */
	public DfsReaderOptions() {
		SetDeltaBaseCacheLimit(10 * MiB);
		SetStreamFileThreshold(PackConfig.DEFAULT_BIG_FILE_THRESHOLD);
	}

	/*
	 * Get maximum number of bytes to hold in per-reader DeltaBaseCache.
	 *
	 * @return maximum number of bytes to hold in per-reader DeltaBaseCache.
	 */
	public virtual int GetDeltaBaseCacheLimit() {
		return deltaBaseCacheLimit;
	}

	/*
	 * Set the maximum number of bytes in the DeltaBaseCache.
	 *
	 * @param maxBytes
	 *            the new limit.
	 * @return {@code this}
	 */
	public virtual DfsReaderOptions SetDeltaBaseCacheLimit(int maxBytes) {
		deltaBaseCacheLimit = JavaMath.Max(0, maxBytes);
		return this;
	}

	/*
	 * Get the size threshold beyond which objects must be streamed.
	 *
	 * @return the size threshold beyond which objects must be streamed.
	 */
	public virtual int GetStreamFileThreshold() {
		return streamFileThreshold;
	}

	/*
	 * Set new byte limit for objects that must be streamed.
	 *
	 * @param newLimit
	 *            new byte limit for objects that must be streamed. Objects
	 *            smaller than this size can be obtained as a contiguous byte
	 *            array, while objects bigger than this size require using an
	 *            {@link org.eclipse.jgit.lib.ObjectStream}.
	 * @return {@code this}
	 */
	public virtual DfsReaderOptions SetStreamFileThreshold(int newLimit) {
		streamFileThreshold = JavaMath.Max(0, newLimit);
		return this;
	}

	/*
	 * Get number of bytes to use for buffering when streaming a pack file
	 * during copying.
	 *
	 * @return number of bytes to use for buffering when streaming a pack file
	 *         during copying. If 0 the block size of the pack is used.
	 */
	public virtual int GetStreamPackBufferSize() {
		return streamPackBufferSize;
	}

	/*
	 * Set new buffer size in bytes for buffers used when streaming pack files
	 * during copying.
	 *
	 * @param bufsz
	 *            new buffer size in bytes for buffers used when streaming pack
	 *            files during copying.
	 * @return {@code this}
	 */
	public virtual DfsReaderOptions SetStreamPackBufferSize(int bufsz) {
		streamPackBufferSize = JavaMath.Max(0, bufsz);
		return this;
	}

	/*
	 * Check if reverse index should be loaded in parallel.
	 *
	 * @return true if reverse index is loaded in parallel for bitmap index.
	 */
	public virtual bool ShouldLoadRevIndexInParallel() {
		return loadRevIndexInParallel;
	}

	/*
	 * Enable (or disable) parallel loading of reverse index.
	 *
	 * @param loadRevIndexInParallel
	 *            whether to load reverse index in parallel.
	 * @return {@code this}
	 */
	public virtual DfsReaderOptions SetLoadRevIndexInParallel(bool loadRevIndexInParallel) {
		this.loadRevIndexInParallel = loadRevIndexInParallel;
		return this;
	}

	/*
	 * Use the object size index if available.
	 *
	 * @return true if the reader should try to use the object size index. if
	 *         false, the reader ignores that index.
	 */
	public virtual bool ShouldUseObjectSizeIndex() {
		return useObjectSizeIndex;
	}

	/*
	 * Set if the reader should try to use the object size index
	 *
	 * @param useObjectSizeIndex true to use it, false to ignore the object size index
	 *
	 * @return {@code this}
	 */
	public virtual DfsReaderOptions SetUseObjectSizeIndex(bool useObjectSizeIndex) {
		this.useObjectSizeIndex = useObjectSizeIndex;
		return this;
	}

	/*
	 * Use bitmaps in the midx if available.
	 *
	 * @return true if a midx pack should use its own bitmaps. false to fallback
	 *         to GC bitmaps.
	 */
	public virtual bool ShouldUseMidxBitmaps() {
		return useMidxBitmaps;
	}

	/*
	 * Set if the midx packs should use their bitmaps or fallback to bitmaps in
	 * GC pack.
	 *
	 * @param useMidxBitmaps
	 *            useMidxBitmaps to set
	 * @return {@code this}
	 */
	public virtual DfsReaderOptions SetUseMidxBitmaps(bool useMidxBitmaps) {
		this.useMidxBitmaps = useMidxBitmaps;
		return this;
	}

	/*
	 * Update properties by setting fields from the configuration.
	 * <p>
	 * If a property is not defined in the configuration, then it is left
	 * unmodified.
	 *
	 * @param rc
	 *            configuration to read properties from.
	 * @return {@code this}
	 */
	public virtual DfsReaderOptions FromConfig(Config rc) {
		SetDeltaBaseCacheLimit(rc.GetInt(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_DFS_SECTION, ConfigConstants.CONFIG_KEY_DELTA_BASE_CACHE_LIMIT, GetDeltaBaseCacheLimit()));
		long maxMem = Runtime.GetRuntime().MaxMemory();
		long sft = rc.GetLong(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_DFS_SECTION, ConfigConstants.CONFIG_KEY_STREAM_FILE_THRESHOLD, GetStreamFileThreshold());
		sft = JavaMath.Min(sft, maxMem / 4);
		// don't use more than 1/4 of the heap
		sft = JavaMath.Min(sft, Integer.MAX_VALUE);
		// cannot exceed array length
		SetStreamFileThreshold((int)sft);
		SetStreamPackBufferSize(rc.GetInt(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_DFS_SECTION, ConfigConstants.CONFIG_KEY_STREAM_BUFFER, GetStreamPackBufferSize()));
		SetUseObjectSizeIndex(rc.GetBoolean(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_DFS_SECTION, ConfigConstants.CONFIG_KEY_USE_OBJECT_SIZE_INDEX, false));
		SetLoadRevIndexInParallel(rc.GetBoolean(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_DFS_SECTION, ConfigConstants.CONFIG_KEY_LOAD_REV_INDEX_IN_PARALLEL, false));
		return this;
	}
}
