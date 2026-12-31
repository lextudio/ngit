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
using ObjectStream = NGit.ObjectStream;
using PackConfig = NGit.Storage.Pack.PackConfig;

/// <summary>Options controlling how objects are read from a DFS stored repository.</summary>
public class DfsReaderOptions {
	/// <summary>1024 (number of bytes in one kibibyte/kilobyte)</summary>
	public const int KiB = 1024;

	/// <summary>1024 <see cref="DfsReaderOptions.KiB"/> (number of bytes in one mebibyte/megabyte)</summary>
	public const int MiB = 1024 * KiB;

	private int deltaBaseCacheLimit;

	private int streamFileThreshold;

	private int streamPackBufferSize;

	private bool loadRevIndexInParallel;

	private bool useObjectSizeIndex;

	private bool useMidxBitmaps;

	/// <summary>Create a default reader configuration.</summary>
	public DfsReaderOptions() {
		SetDeltaBaseCacheLimit(10 * MiB);
		SetStreamFileThreshold(PackConfig.DEFAULT_BIG_FILE_THRESHOLD);
	}

	/// <summary>Get maximum number of bytes to hold in per-reader DeltaBaseCache.</summary>
	/// <value>maximum number of bytes to hold in per-reader DeltaBaseCache.</value>
	public virtual int DeltaBaseCacheLimit => deltaBaseCacheLimit;

	/// <summary>Set the maximum number of bytes in the DeltaBaseCache.</summary>
	/// <param name="maxBytes">the new limit.</param>
	/// <returns><c>this</c></returns>
	public virtual DfsReaderOptions SetDeltaBaseCacheLimit(int maxBytes) {
		deltaBaseCacheLimit = JavaMath.Max(0, maxBytes);
		return this;
	}

	/// <summary>Get the size threshold beyond which objects must be streamed.</summary>
	/// <value>the size threshold beyond which objects must be streamed.</value>
	public virtual int StreamFileThreshold => streamFileThreshold;

	/// <summary>Set new byte limit for objects that must be streamed.</summary>
	/// <param name="newLimit">
	/// new byte limit for objects that must be streamed. Objects
	///            smaller than this size can be obtained as a contiguous byte
	///            array, while objects bigger than this size require using an
	///            <see cref="ObjectStream"/>.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual DfsReaderOptions SetStreamFileThreshold(int newLimit) {
		streamFileThreshold = JavaMath.Max(0, newLimit);
		return this;
	}

	/// <summary>
	/// Get number of bytes to use for buffering when streaming a pack file
	/// during copying.
	/// </summary>
	/// <value>
	/// number of bytes to use for buffering when streaming a pack file
	///         during copying. If 0 the block size of the pack is used.
	/// </value>
	public virtual int StreamPackBufferSize => streamPackBufferSize;

	/// <summary>
	/// Set new buffer size in bytes for buffers used when streaming pack files
	/// during copying.
	/// </summary>
	/// <param name="bufsz">
	/// new buffer size in bytes for buffers used when streaming pack
	///            files during copying.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual DfsReaderOptions SetStreamPackBufferSize(int bufsz) {
		streamPackBufferSize = JavaMath.Max(0, bufsz);
		return this;
	}

	/// <summary>Check if reverse index should be loaded in parallel.</summary>
	/// <returns>true if reverse index is loaded in parallel for bitmap index.</returns>
	public virtual bool ShouldLoadRevIndexInParallel() {
		return loadRevIndexInParallel;
	}

	/// <summary>Enable (or disable) parallel loading of reverse index.</summary>
	/// <param name="loadRevIndexInParallel">whether to load reverse index in parallel.</param>
	/// <returns><c>this</c></returns>
	public virtual DfsReaderOptions SetLoadRevIndexInParallel(bool loadRevIndexInParallel) {
		this.loadRevIndexInParallel = loadRevIndexInParallel;
		return this;
	}

	/// <summary>Use the object size index if available.</summary>
	/// <returns>
	/// true if the reader should try to use the object size index. if
	///         false, the reader ignores that index.
	/// </returns>
	public virtual bool ShouldUseObjectSizeIndex() {
		return useObjectSizeIndex;
	}

	/// <summary>Set if the reader should try to use the object size index</summary>
	/// <param name="useObjectSizeIndex">true to use it, false to ignore the object size index</param>
	/// <returns><c>this</c></returns>
	public virtual DfsReaderOptions SetUseObjectSizeIndex(bool useObjectSizeIndex) {
		this.useObjectSizeIndex = useObjectSizeIndex;
		return this;
	}

	/// <summary>Use bitmaps in the midx if available.</summary>
	/// <returns>
	/// true if a midx pack should use its own bitmaps. false to fallback
	///         to GC bitmaps.
	/// </returns>
	public virtual bool ShouldUseMidxBitmaps() {
		return useMidxBitmaps;
	}

	/// <summary>
	/// Set if the midx packs should use their bitmaps or fallback to bitmaps in
	/// GC pack.
	/// </summary>
	/// <param name="useMidxBitmaps">useMidxBitmaps to set</param>
	/// <returns><c>this</c></returns>
	public virtual DfsReaderOptions SetUseMidxBitmaps(bool useMidxBitmaps) {
		this.useMidxBitmaps = useMidxBitmaps;
		return this;
	}

	/// <summary>Update properties by setting fields from the configuration.</summary>
	/// <param name="rc">configuration to read properties from.</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// If a property is not defined in the configuration, then it is left
	/// unmodified.
	/// </remarks>
	public virtual DfsReaderOptions FromConfig(Config rc) {
		SetDeltaBaseCacheLimit(rc.GetInt(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_DFS_SECTION, ConfigConstants.CONFIG_KEY_DELTA_BASE_CACHE_LIMIT, DeltaBaseCacheLimit));
		long maxMem = Runtime.GetRuntime().MaxMemory();
		long sft = rc.GetLong(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_DFS_SECTION, ConfigConstants.CONFIG_KEY_STREAM_FILE_THRESHOLD, StreamFileThreshold);
		sft = JavaMath.Min(sft, maxMem / 4);
		// don't use more than 1/4 of the heap
		sft = JavaMath.Min(sft, Integer.MAX_VALUE);
		// cannot exceed array length
		SetStreamFileThreshold((int)sft);
		SetStreamPackBufferSize(rc.GetInt(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_DFS_SECTION, ConfigConstants.CONFIG_KEY_STREAM_BUFFER, StreamPackBufferSize));
		SetUseObjectSizeIndex(rc.GetBoolean(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_DFS_SECTION, ConfigConstants.CONFIG_KEY_USE_OBJECT_SIZE_INDEX, false));
		SetLoadRevIndexInParallel(rc.GetBoolean(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_DFS_SECTION, ConfigConstants.CONFIG_KEY_LOAD_REV_INDEX_IN_PARALLEL, false));
		return this;
	}
}
