/*
 * Copyright (C) 2008-2011, Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using PackExt = NGit.Internal.Storage.Pack.PackExt;

/*
 * Caches slices of a
 * {@link org.eclipse.jgit.internal.storage.dfs.BlockBasedFile} in memory for
 * faster read access.
 * <p>
 * The DfsBlockCache serves as a Java based "buffer cache", loading segments of
 * a BlockBasedFile into the JVM heap prior to use. As JGit often wants to do
 * reads of only tiny slices of a file, the DfsBlockCache tries to smooth out
 * these tiny reads into larger block-sized IO operations.
 * <p>
 * Its too expensive during object access to be accurate with a least recently
 * used (LRU) algorithm. Strictly ordering every read is a lot of overhead that
 * typically doesn't yield a corresponding benefit to the application.
 * <p>
 * The key tuple is passed through to methods as a pair of parameters rather
 * than as a single Object, thus reducing the transient memory allocations of
 * callers. It is more efficient to avoid the allocation, as we can't be 100%
 * sure that a JIT would be able to stack-allocate a key tuple.
 */
public sealed class DfsBlockCache {
	private static volatile DfsBlockCache cache;

	/*
	 * Modify the configuration of the window cache.
	 * <p>
	 * The new configuration is applied immediately, and the existing cache is
	 * cleared.
	 *
	 * @param cfg
	 *            the new window cache configuration.
	 * @throws java.lang.IllegalArgumentException
	 *             the cache configuration contains one or more invalid
	 *             settings, usually too low of a limit.
	 */
	public static void Reconfigure(DfsBlockCacheConfig cfg) {
		cache = new DfsBlockCache(cfg);
	}

	/*
	 * Get the currently active DfsBlockCache.
	 *
	 * @return the currently active DfsBlockCache.
	 */
	public static DfsBlockCache GetInstance() {
		return cache;
	}

	private readonly DfsBlockCacheTable dfsBlockCacheTable;

	/* Maximum number of bytes the cache should hold. */
	private readonly long maxBytes;

	/* Pack files smaller than this size can be copied through the cache. */
	private readonly long maxStreamThroughCache;

	/*
	 * Suggested block size to read from pack files in.
	 * <p>
	 * If a pack file does not have a native block size, this size will be used.
	 * <p>
	 * If a pack file has a native size, a whole multiple of the native size
	 * will be used until it matches this size.
	 * <p>
	 * The value for blockSize must be a power of 2.
	 */
	private readonly int blockSize;

	/* Limits of cache hot count per pack file extension. */
	private readonly int[] cacheHotLimits = new int[PackExt.Values().Length];

	private DfsBlockCache(DfsBlockCacheConfig cfg) {
		maxBytes = cfg.GetBlockLimit();
		blockSize = cfg.GetBlockSize();
		double streamRatio = cfg.GetStreamRatio();
		maxStreamThroughCache = (long)(maxBytes * streamRatio);
		if (!cfg.GetPackExtCacheConfigurations().IsEmpty()) {
			dfsBlockCacheTable = PackExtBlockCacheTable.FromBlockCacheConfigs(cfg);
		}
		else {
			dfsBlockCacheTable = new ClockBlockCacheTable(cfg);
		}
		for (int i = 0; i < PackExt.Values().Length; ++i) {
			int? limit = cfg.GetCacheHotMap().Get(PackExt.Values()[i]);
			if (limit != null && limit.IntValue() > 0) {
				cacheHotLimits[i] = limit.IntValue();
			}
			else {
				cacheHotLimits[i] = DfsBlockCacheConfig.DEFAULT_CACHE_HOT_MAX;
			}
		}
	}

	internal bool ShouldCopyThroughCache(long length) {
		return length <= maxStreamThroughCache;
	}

	/*
	 * Get total number of bytes in the cache, per pack file extension.
	 *
	 * @return total number of bytes in the cache, per pack file extension.
	 */
	public long[] GetCurrentSize() {
		return GetAggregatedBlockCacheStats().GetCurrentSize();
	}

	/*
	 * Get 0..100, defining how full the cache is.
	 *
	 * @return 0..100, defining how full the cache is.
	 */
	public long GetFillPercentage() {
		return LongStream.Of(GetCurrentSize()).Sum() * 100 / maxBytes;
	}

	/*
	 * Get number of requests for items in the cache, per pack file extension.
	 *
	 * @return number of requests for items in the cache, per pack file
	 *         extension.
	 */
	public long[] GetHitCount() {
		return GetAggregatedBlockCacheStats().GetHitCount();
	}

	/*
	 * Get number of requests for items not in the cache, per pack file
	 * extension.
	 *
	 * @return number of requests for items not in the cache, per pack file
	 *         extension.
	 */
	public long[] GetMissCount() {
		return GetAggregatedBlockCacheStats().GetMissCount();
	}

	/*
	 * Get total number of requests (hit + miss), per pack file extension.
	 *
	 * @return total number of requests (hit + miss), per pack file extension.
	 */
	public long[] GetTotalRequestCount() {
		return GetAggregatedBlockCacheStats().GetTotalRequestCount();
	}

	/*
	 * Get hit ratios
	 *
	 * @return hit ratios
	 */
	public long[] GetHitRatio() {
		return GetAggregatedBlockCacheStats().GetHitRatio();
	}

	/*
	 * Get number of evictions performed due to cache being full, per pack file
	 * extension.
	 *
	 * @return number of evictions performed due to cache being full, per pack
	 *         file extension.
	 */
	public long[] GetEvictions() {
		return GetAggregatedBlockCacheStats().GetEvictions();
	}

	/*
	 * Get the list of {@link BlockCacheStats} for all underlying caches.
	 * <p>
	 * Useful in monitoring caches with breakdown.
	 *
	 * @return the list of {@link BlockCacheStats} for all underlying caches.
	 */
	public List<DfsBlockCacheTable.BlockCacheStats> GetAllBlockCacheStats() {
		return dfsBlockCacheTable.GetBlockCacheStats();
	}

	/*
	 * Quickly check if the cache contains block 0 of the given stream.
	 * <p>
	 * This can be useful for sophisticated pre-read algorithms to quickly
	 * determine if a file is likely already in cache, especially small
	 * reftables which may be smaller than a typical DFS block size.
	 *
	 * @param key
	 *            the file to check.
	 * @return true if block 0 (the first block) is in the cache.
	 */
	public bool HasBlock0(DfsStreamKey key) {
		return dfsBlockCacheTable.HasBlock0(key);
	}

	internal int GetBlockSize() {
		return blockSize;
	}

	/*
	 * Look up a cached object, creating and loading it if it doesn't exist.
	 *
	 * @param file
	 *            the pack that "contains" the cached object.
	 * @param position
	 *            offset within <code>pack</code> of the object.
	 * @param ctx
	 *            current thread's reader.
	 * @param fileChannel
	 *            supplier for channel to read {@code pack}.
	 * @return the object reference.
	 * @throws IOException
	 *             the reference was not in the cache and could not be loaded.
	 */
	internal DfsBlock GetOrLoad(BlockBasedFile file, long position, DfsReader ctx, DfsBlockCache.ReadableChannelSupplier fileChannel) {
		return dfsBlockCacheTable.GetOrLoad(file, position, ctx, fileChannel);
	}

	internal void Put(DfsBlock v) {
		dfsBlockCacheTable.Put(v);
	}

	/*
	 * Look up a cached object, creating and loading it if it doesn't exist.
	 *
	 * @param key
	 *            the stream key of the pack.
	 * @param position
	 *            the position in the key. The default should be 0.
	 * @param loader
	 *            the function to load the reference.
	 * @return the object reference.
	 * @throws IOException
	 *             the reference was not in the cache and could not be loaded.
	 */
	internal DfsBlockCache.Ref<T> GetOrLoadRef<T>(DfsStreamKey key, long position, DfsBlockCache.RefLoader<T> loader) {
		return dfsBlockCacheTable.GetOrLoadRef<T>(key, position, loader);
	}

	internal DfsBlockCache.Ref<T> PutRef<T>(DfsStreamKey key, long size, T v) {
		return dfsBlockCacheTable.PutRef<T>(key, size, v);
	}

	internal DfsBlockCache.Ref<T> Put<T>(DfsStreamKey key, long pos, long size, T v) {
		return dfsBlockCacheTable.Put<T>(key, pos, size, v);
	}

	internal bool Contains(DfsStreamKey key, long position) {
		return dfsBlockCacheTable.Contains(key, position);
	}

	internal T Get<T>(DfsStreamKey key, long position) {
		return dfsBlockCacheTable.Get<T>(key, position);
	}

	private DfsBlockCacheTable.BlockCacheStats GetAggregatedBlockCacheStats() {
		return AggregatedBlockCacheStats.FromStatsList(dfsBlockCacheTable.GetBlockCacheStats());
	}

	public class AnyRef {
		internal readonly DfsStreamKey key;

		internal readonly long position;

		internal readonly long size;

		internal volatile object value;

		internal DfsBlockCache.AnyRef next;

		internal volatile int hotCount;

		internal readonly AtomicInteger totalHitCount = new AtomicInteger();

		internal AnyRef(DfsStreamKey key, long position, long size, object v) {
			this.key = key;
			this.position = position;
			this.size = size;
			this.value = v;
		}

		internal virtual object GetValue() {
			object v = value;
			if (v != null) {
				MarkHotter();
			}
			return v;
		}

		internal virtual bool Has() {
			return value != null;
		}

		internal virtual void MarkHotter() {
			int cap = DfsBlockCache.GetInstance().cacheHotLimits[key.packExtPos];
			hotCount = JavaMath.Min(cap, hotCount + 1);
			totalHitCount.IncrementAndGet();
		}

		internal virtual void MarkColder() {
			hotCount = JavaMath.Max(0, hotCount - 1);
		}

		internal virtual bool IsHot() {
			return hotCount > 0;
		}

		internal virtual int GetTotalHitCount() {
			return totalHitCount.Get();
		}
	}

	public sealed class Ref<T> : DfsBlockCache.AnyRef {
		internal Ref(DfsStreamKey key, long position, long size, T v) : base(key, position, size, v) {
		}

		internal T Get() {
			return (T)(object)GetValue();
		}
	}

	public interface RefLoader<T> {
		DfsBlockCache.Ref<T> Load();
	}

	public sealed class RefLoaderLambda<T>(System.Func<DfsBlockCache.Ref<T>> body) : RefLoader<T> {
		public DfsBlockCache.Ref<T> Load() {
			return body();
		}
	}

	/*
	 * Supplier for readable channel
	 */
	public interface ReadableChannelSupplier {
		/*
		 * Get ReadableChannel
		 *
		 * @return ReadableChannel
		 * @throws IOException
		 *             if an IO error occurred
		 */
		ReadableChannel Get();
	}

	public sealed class ReadableChannelSupplierLambda(System.Func<ReadableChannel> body) : ReadableChannelSupplier {
		public ReadableChannel Get() {
			return body();
		}
	}

	static DfsBlockCache() {
		{
			Reconfigure(new DfsBlockCacheConfig());
		}
	}
}
