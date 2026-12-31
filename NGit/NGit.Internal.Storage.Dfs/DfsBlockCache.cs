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

/// <summary>
/// Caches slices of a
/// <see cref="BlockBasedFile"/> in memory for
/// faster read access.
/// </summary>
/// <remarks>
/// <para>
/// The DfsBlockCache serves as a Java based "buffer cache", loading segments of
/// a BlockBasedFile into the JVM heap prior to use. As JGit often wants to do
/// reads of only tiny slices of a file, the DfsBlockCache tries to smooth out
/// these tiny reads into larger block-sized IO operations.
/// </para><para>
/// Its too expensive during object access to be accurate with a least recently
/// used (LRU) algorithm. Strictly ordering every read is a lot of overhead that
/// typically doesn't yield a corresponding benefit to the application.
/// </para><para>
/// The key tuple is passed through to methods as a pair of parameters rather
/// than as a single Object, thus reducing the transient memory allocations of
/// callers. It is more efficient to avoid the allocation, as we can't be 100%
/// sure that a JIT would be able to stack-allocate a key tuple.</para>
/// </remarks>
public sealed class DfsBlockCache {
	private static volatile DfsBlockCache cache;

	/// <summary>Modify the configuration of the window cache.</summary>
	/// <param name="cfg">the new window cache configuration.</param>
	/// <exception cref="System.ArgumentException">
	/// the cache configuration contains one or more invalid
	///             settings, usually too low of a limit.
	/// </exception>
	/// <remarks>
	/// The new configuration is applied immediately, and the existing cache is
	/// cleared.
	/// </remarks>
	public static void Reconfigure(DfsBlockCacheConfig cfg) {
		cache = new DfsBlockCache(cfg);
	}

	/// <summary>Get the currently active DfsBlockCache.</summary>
	/// <returns>the currently active DfsBlockCache.</returns>
	public static DfsBlockCache GetInstance() {
		return cache;
	}

	private readonly IDfsBlockCacheTable dfsBlockCacheTable;

	/// <summary>Maximum number of bytes the cache should hold.</summary>
	private readonly long maxBytes;

	/// <summary>Pack files smaller than this size can be copied through the cache.</summary>
	private readonly long maxStreamThroughCache;

	/// <summary>Suggested block size to read from pack files in.</summary>
	/// <remarks>
	/// <para>
	/// If a pack file does not have a native block size, this size will be used.
	/// </para><para>
	/// If a pack file has a native size, a whole multiple of the native size
	/// will be used until it matches this size.
	/// </para><para>
	/// The value for blockSize must be a power of 2.</para>
	/// </remarks>
	private readonly int blockSize;

	/// <summary>Limits of cache hot count per pack file extension.</summary>
	private readonly int[] cacheHotLimits = new int[PackExt.Values().Length];

	private DfsBlockCache(DfsBlockCacheConfig cfg) {
		maxBytes = cfg.BlockLimit;
		blockSize = cfg.BlockSize;
		double streamRatio = cfg.StreamRatio;
		maxStreamThroughCache = (long)(maxBytes * streamRatio);
		if (!cfg.PackExtCacheConfigurations.IsEmpty()) {
			dfsBlockCacheTable = PackExtBlockCacheTable.FromBlockCacheConfigs(cfg);
		}
		else {
			dfsBlockCacheTable = new ClockBlockCacheTable(cfg);
		}
		for (int i = 0; i < PackExt.Values().Length; ++i) {
			int? limit = cfg.CacheHotMap.Get(PackExt.Values()[i]);
			if (limit != null && limit.IntValue() > 0) {
				cacheHotLimits[i] = limit.IntValue();
			}
			else {
				cacheHotLimits[i] = DfsBlockCacheConfig.DefaultCacheHotMax;
			}
		}
	}

	internal bool ShouldCopyThroughCache(long length) {
		return length <= maxStreamThroughCache;
	}

	/// <summary>Get total number of bytes in the cache, per pack file extension.</summary>
	/// <value>total number of bytes in the cache, per pack file extension.</value>
	public long[] CurrentSize => AggregatedBlockCacheStats.CurrentSize;

	/// <summary>Get 0..100, defining how full the cache is.</summary>
	/// <value>0..100, defining how full the cache is.</value>
	public long FillPercentage => LongStream.Of(CurrentSize).Sum() * 100 / maxBytes;

	/// <summary>Get number of requests for items in the cache, per pack file extension.</summary>
	/// <value>
	/// number of requests for items in the cache, per pack file
	///         extension.
	/// </value>
	public long[] HitCount => AggregatedBlockCacheStats.HitCount;

	/// <summary>
	/// Get number of requests for items not in the cache, per pack file
	/// extension.
	/// </summary>
	/// <value>
	/// number of requests for items not in the cache, per pack file
	///         extension.
	/// </value>
	public long[] MissCount => AggregatedBlockCacheStats.MissCount;

	/// <summary>Get total number of requests (hit + miss), per pack file extension.</summary>
	/// <value>total number of requests (hit + miss), per pack file extension.</value>
	public long[] TotalRequestCount => AggregatedBlockCacheStats.TotalRequestCount;

	/// <summary>Get hit ratios</summary>
	/// <value>hit ratios</value>
	public long[] HitRatio => AggregatedBlockCacheStats.HitRatio;

	/// <summary>
	/// Get number of evictions performed due to cache being full, per pack file
	/// extension.
	/// </summary>
	/// <value>
	/// number of evictions performed due to cache being full, per pack
	///         file extension.
	/// </value>
	public long[] Evictions => AggregatedBlockCacheStats.Evictions;

	/// <summary>
	/// Get the list of <see cref="IDfsBlockCacheTable.IBlockCacheStats"/> for all underlying caches.
	/// </summary>
	/// <value>the list of <see cref="IDfsBlockCacheTable.IBlockCacheStats"/> for all underlying caches.</value>
	/// <remarks>Useful in monitoring caches with breakdown.</remarks>
	public List<IDfsBlockCacheTable.IBlockCacheStats> AllBlockCacheStats => dfsBlockCacheTable.GetBlockCacheStats();

	/// <summary>Quickly check if the cache contains block 0 of the given stream.</summary>
	/// <param name="key">the file to check.</param>
	/// <returns>true if block 0 (the first block) is in the cache.</returns>
	/// <remarks>
	/// This can be useful for sophisticated pre-read algorithms to quickly
	/// determine if a file is likely already in cache, especially small
	/// reftables which may be smaller than a typical DFS block size.
	/// </remarks>
	public bool HasBlock0(DfsStreamKey key) {
		return dfsBlockCacheTable.HasBlock0(key);
	}

	internal int BlockSize => blockSize;

	/// <summary>Look up a cached object, creating and loading it if it doesn't exist.</summary>
	/// <param name="file">the pack that "contains" the cached object.</param>
	/// <param name="position">offset within <c>pack</c> of the object.</param>
	/// <param name="ctx">current thread's reader.</param>
	/// <param name="fileChannel">supplier for channel to read <c>pack</c>.</param>
	/// <returns>the object reference.</returns>
	/// <exception cref="System.IO.IOException">the reference was not in the cache and could not be loaded.</exception>
	internal DfsBlock GetOrLoad(BlockBasedFile file, long position, DfsReader ctx, DfsBlockCache.IReadableChannelSupplier fileChannel) {
		return dfsBlockCacheTable.GetOrLoad(file, position, ctx, fileChannel);
	}

	internal void Put(DfsBlock v) {
		dfsBlockCacheTable.Put(v);
	}

	/// <summary>Look up a cached object, creating and loading it if it doesn't exist.</summary>
	/// <param name="key">the stream key of the pack.</param>
	/// <param name="position">the position in the key. The default should be 0.</param>
	/// <param name="loader">the function to load the reference.</param>
	/// <returns>the object reference.</returns>
	/// <exception cref="System.IO.IOException">the reference was not in the cache and could not be loaded.</exception>
	internal DfsBlockCache.Ref<T> GetOrLoadRef<T>(DfsStreamKey key, long position, DfsBlockCache.IRefLoader<T> loader) {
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

	private IDfsBlockCacheTable.IBlockCacheStats AggregatedBlockCacheStats => global::NGit.Internal.Storage.Dfs.AggregatedBlockCacheStats.FromStatsList(dfsBlockCacheTable.GetBlockCacheStats());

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

		internal virtual bool IsHot => hotCount > 0;

		internal virtual int TotalHitCount => totalHitCount.Get();
	}

	public sealed class Ref<T> : DfsBlockCache.AnyRef {
		internal Ref(DfsStreamKey key, long position, long size, T v) : base(key, position, size, v) {
		}

		internal T Get() {
			return (T)(object)GetValue();
		}
	}

	[Sharpen.JavaName("RefLoader")]
	public interface IRefLoader<T> {
		DfsBlockCache.Ref<T> Load();
	}

	public sealed class RefLoaderLambda<T>(System.Func<DfsBlockCache.Ref<T>> body) : IRefLoader<T> {
		public DfsBlockCache.Ref<T> Load() {
			return body();
		}
	}

	/// <summary>Supplier for readable channel</summary>
	[Sharpen.JavaName("ReadableChannelSupplier")]
	public interface IReadableChannelSupplier {
		/// <summary>Get ReadableChannel</summary>
		/// <returns>ReadableChannel</returns>
		/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
		IReadableChannel Get();
	}

	public sealed class ReadableChannelSupplierLambda(System.Func<IReadableChannel> body) : IReadableChannelSupplier {
		public IReadableChannel Get() {
			return body();
		}
	}

	static DfsBlockCache() {
		{
			Reconfigure(new DfsBlockCacheConfig());
		}
	}
}
