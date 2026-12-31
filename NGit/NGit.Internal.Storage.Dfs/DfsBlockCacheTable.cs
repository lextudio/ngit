/*
 * Copyright (c) 2024, Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * http://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;

/// <summary>Block cache table.</summary>
[Sharpen.JavaName("DfsBlockCacheTable")]
public interface IDfsBlockCacheTable {
	/// <summary>Quickly check if the cache contains block 0 of the given stream.</summary>
	/// <param name="key">the file to check.</param>
	/// <returns>true if block 0 (the first block) is in the cache.</returns>
	/// <remarks>
	/// This can be useful for sophisticated pre-read algorithms to quickly
	/// determine if a file is likely already in cache, especially small
	/// reftables which may be smaller than a typical DFS block size.
	/// </remarks>
	bool HasBlock0(DfsStreamKey key);

	/// <summary>Look up a cached object, creating and loading it if it doesn't exist.</summary>
	/// <param name="file">the pack that "contains" the cached object.</param>
	/// <param name="position">offset within <c>pack</c> of the object.</param>
	/// <param name="dfsReader">current thread's reader.</param>
	/// <param name="fileChannel">supplier for channel to read <c>pack</c>.</param>
	/// <returns>the object reference.</returns>
	/// <exception cref="System.IO.IOException">the reference was not in the cache and could not be loaded.</exception>
	DfsBlock GetOrLoad(BlockBasedFile file, long position, DfsReader dfsReader, DfsBlockCache.IReadableChannelSupplier fileChannel);

	/// <summary>Look up a cached object, creating and loading it if it doesn't exist.</summary>
	/// <param name="key">the stream key of the pack.</param>
	/// <param name="position">the position in the key. The default should be 0.</param>
	/// <param name="loader">the function to load the reference.</param>
	/// <returns>the object reference.</returns>
	/// <exception cref="System.IO.IOException">the reference was not in the cache and could not be loaded.</exception>
	DfsBlockCache.Ref<T> GetOrLoadRef<T>(DfsStreamKey key, long position, DfsBlockCache.IRefLoader<T> loader);

	/// <summary>Put a block in the block cache.</summary>
	/// <param name="v">the block to put in the cache.</param>
	void Put(DfsBlock v);

	/// <summary>Put a block in the block cache.</summary>
	/// <param name="key">the stream key of the pack.</param>
	/// <param name="pos">the position in the key.</param>
	/// <param name="size">the size of the object.</param>
	/// <param name="v">the object to put in the block cache.</param>
	/// <returns>the object reference.</returns>
	DfsBlockCache.Ref<T> Put<T>(DfsStreamKey key, long pos, long size, T v);

	/// <summary>Put an object in the block cache.</summary>
	/// <param name="key">the stream key of the pack.</param>
	/// <param name="size">the size of the object.</param>
	/// <param name="v">the object to put in the block cache.</param>
	/// <returns>the object reference.</returns>
	DfsBlockCache.Ref<T> PutRef<T>(DfsStreamKey key, long size, T v);

	/// <summary>
	/// Check if the block cache contains an object identified by (key,
	/// position).
	/// </summary>
	/// <param name="key">the stream key of the pack.</param>
	/// <param name="position">the position in the key.</param>
	/// <returns>
	/// if the block cache contains the object identified by (key,
	///         position).
	/// </returns>
	bool Contains(DfsStreamKey key, long position);

	/// <summary>Get the object identified by (key, position) from the block cache.</summary>
	/// <param name="key">the stream key of the pack.</param>
	/// <param name="position">the position in the key.</param>
	/// <returns>the object identified by (key, position).</returns>
	T Get<T>(DfsStreamKey key, long position);

	/// <summary>Get the list of <see cref="IDfsBlockCacheTable.IBlockCacheStats"/> held by this cache.</summary>
	/// <returns>the list of <see cref="IDfsBlockCacheTable.IBlockCacheStats"/> held by this cache.</returns>
	/// <remarks>
	/// The returned list has a <see cref="IDfsBlockCacheTable.IBlockCacheStats"/> per configured cache
	/// table, with a minimum of 1 <see cref="IDfsBlockCacheTable.IBlockCacheStats"/> object returned.
	///
	/// Use <see cref="AggregatedBlockCacheStats"/> to combine the results of the stats
	/// in the list for an aggregated view of the cache's stats.
	/// </remarks>
	List<IDfsBlockCacheTable.IBlockCacheStats> GetBlockCacheStats();

	/// <summary>Get the name of the table.</summary>
	/// <value>this table's name.</value>
	string Name { get; }

	/// <summary>Provides methods used with Block Cache statistics.</summary>
	[Sharpen.JavaName("BlockCacheStats")]
	public interface IBlockCacheStats {
		/// <summary>Get the name of the block cache generating this instance.</summary>
		/// <value>this cache's name.</value>
		string Name { get; }

		/// <summary>Get total number of bytes in the cache, per pack file extension.</summary>
		/// <value>total number of bytes in the cache, per pack file extension.</value>
		long[] CurrentSize { get; }

		/// <summary>
		/// Get number of requests for items in the cache, per pack file
		/// extension.
		/// </summary>
		/// <value>
		/// the number of requests for items in the cache, per pack file
		///         extension.
		/// </value>
		long[] HitCount { get; }

		/// <summary>
		/// Get number of requests for items not in the cache, per pack file
		/// extension.
		/// </summary>
		/// <value>
		/// the number of requests for items not in the cache, per pack
		///         file extension.
		/// </value>
		long[] MissCount { get; }

		/// <summary>Get total number of requests (hit + miss), per pack file extension.</summary>
		/// <value>
		/// total number of requests (hit + miss), per pack file
		///         extension.
		/// </value>
		long[] TotalRequestCount { get; }

		/// <summary>Get hit ratios.</summary>
		/// <value>hit ratios.</value>
		long[] HitRatio { get; }

		/// <summary>
		/// Get number of evictions performed due to cache being full, per pack
		/// file extension.
		/// </summary>
		/// <value>
		/// the number of evictions performed due to cache being full,
		///         per pack file extension.
		/// </value>
		long[] Evictions { get; }
	}
}
