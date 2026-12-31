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
using JGitText = NGit.Internal.JGitText;
using PackExt = NGit.Internal.Storage.Pack.PackExt;

/// <summary>A table that holds multiple cache tables accessed by <see cref="PackExt"/> types.</summary>
/// <remarks>
/// <para>
/// Allows the separation of entries from different <see cref="PackExt"/> types to
/// limit churn in cache caused by entries of differing sizes.
/// </para><para>
/// Separating these tables enables the fine-tuning of cache tables per extension
/// type.</para>
/// </remarks>
internal class PackExtBlockCacheTable : IDfsBlockCacheTable {
	/// <summary>Table name.</summary>
	private readonly string name;

	private readonly IDfsBlockCacheTable defaultBlockCacheTable;

	// Holds the unique tables backing the extBlockCacheTables values.
	private readonly List<IDfsBlockCacheTable> blockCacheTableList;

	// Holds the mapping of PackExt to DfsBlockCacheTables.
	// The relation between the size of extBlockCacheTables entries and
	// blockCacheTableList entries is:
	// blockCacheTableList.size() <= extBlockCacheTables.size()
	private readonly Map<PackExt, IDfsBlockCacheTable> extBlockCacheTables;

	/// <summary>
	/// Builds the PackExtBlockCacheTable from a list of
	/// <see cref="DfsBlockCacheConfig.DfsBlockCachePackExtConfig"/>s.
	/// </summary>
	/// <param name="cacheConfig">
	/// <see cref="DfsBlockCacheConfig"/> containing
	///            <see cref="DfsBlockCacheConfig.DfsBlockCachePackExtConfig"/>s used to configure
	///            PackExtBlockCacheTable. The <see cref="DfsBlockCacheConfig"/> holds
	///            the configuration for the default cache table.
	/// </param>
	/// <returns>the cache table built from the given configs.</returns>
	/// <exception cref="System.ArgumentException">
	/// when no <see cref="DfsBlockCacheConfig.DfsBlockCachePackExtConfig"/> exists in the
	///             <see cref="DfsBlockCacheConfig"/>.
	/// </exception>
	internal static PackExtBlockCacheTable FromBlockCacheConfigs(DfsBlockCacheConfig cacheConfig) {
		IDfsBlockCacheTable defaultTable = new ClockBlockCacheTable(cacheConfig);
		Map<PackExt, IDfsBlockCacheTable> packExtBlockCacheTables = new HashMap<PackExt, IDfsBlockCacheTable>();
		List<DfsBlockCacheConfig.DfsBlockCachePackExtConfig> packExtConfigs = cacheConfig.PackExtCacheConfigurations;
		if (packExtConfigs == null || packExtConfigs.Size() == 0) {
			throw new System.ArgumentException(JGitText.Get().noPackExtConfigurationGiven);
		}
		foreach (DfsBlockCacheConfig.DfsBlockCachePackExtConfig packExtCacheConfig in packExtConfigs) {
			IDfsBlockCacheTable table = new ClockBlockCacheTable(packExtCacheConfig.PackExtCacheConfiguration);
			foreach (PackExt packExt in packExtCacheConfig.PackExts) {
				if (packExtBlockCacheTables.ContainsKey(packExt)) {
					throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().duplicatePackExtensionsForCacheTables, packExt));
				}
				packExtBlockCacheTables.Put(packExt, table);
			}
		}
		return FromCacheTables(defaultTable, packExtBlockCacheTables);
	}

	/// <summary>
	/// Creates a new PackExtBlockCacheTable from the combination of a default
	/// <see cref="IDfsBlockCacheTable"/> and a map of <see cref="PackExt"/>s to
	/// <see cref="IDfsBlockCacheTable"/>s.
	/// </summary>
	/// <param name="defaultBlockCacheTable">
	/// the default table used when a handling a <see cref="PackExt"/> type
	///            that does not map to a <see cref="IDfsBlockCacheTable"/> mapped by
	///            packExtsCacheTablePairs.
	/// </param>
	/// <param name="packExtBlockCacheTables">
	/// the mapping of <see cref="PackExt"/>s to
	///            <see cref="IDfsBlockCacheTable"/>s. A single
	///            <see cref="IDfsBlockCacheTable"/> can be defined for multiple
	///            <see cref="PackExt"/>s in a many-to-one relationship.
	/// </param>
	/// <returns>
	/// the PackExtBlockCacheTable created from the
	///         defaultBlockCacheTable and packExtsCacheTablePairs mapping.
	/// </returns>
	/// <exception cref="System.ArgumentException">
	/// when a <see cref="PackExt"/> is defined for multiple
	///             <see cref="IDfsBlockCacheTable"/>s.
	/// </exception>
	/// <remarks>
	/// <para>
	/// This method allows for the PackExtBlockCacheTable to handle a mapping of
	/// <see cref="PackExt"/>s to arbitrarily defined <see cref="IDfsBlockCacheTable"/>
	/// implementations. This is especially useful for users wishing to implement
	/// custom cache tables.
	/// </para><para>
	/// This is currently made visible for testing.</para>
	/// </remarks>
	internal static PackExtBlockCacheTable FromCacheTables(IDfsBlockCacheTable defaultBlockCacheTable, Map<PackExt, IDfsBlockCacheTable> packExtBlockCacheTables) {
		Set<IDfsBlockCacheTable> blockCacheTables = new HashSet<IDfsBlockCacheTable>();
		blockCacheTables.Add(defaultBlockCacheTable);
		blockCacheTables.AddAll(packExtBlockCacheTables.Values());
		string name = defaultBlockCacheTable.Name + "," + packExtBlockCacheTables.Values().Stream().Map<string>(new FunctionLambda<IDfsBlockCacheTable, string>((a0_) => a0_.Name)).Sorted().Collect<string, object>(Collectors.Joining(Strings.Chars(",")));
		//$NON-NLS-1$
		return new PackExtBlockCacheTable(name, defaultBlockCacheTable, List.CopyOf<IDfsBlockCacheTable>(blockCacheTables), packExtBlockCacheTables);
	}

	private PackExtBlockCacheTable(string name, IDfsBlockCacheTable defaultBlockCacheTable, List<IDfsBlockCacheTable> blockCacheTableList, Map<PackExt, IDfsBlockCacheTable> extBlockCacheTables) {
		this.name = name;
		this.defaultBlockCacheTable = defaultBlockCacheTable;
		this.blockCacheTableList = blockCacheTableList;
		this.extBlockCacheTables = extBlockCacheTables;
	}

	public virtual bool HasBlock0(DfsStreamKey key) {
		return GetTable(key).HasBlock0(key);
	}

	public virtual DfsBlock GetOrLoad(BlockBasedFile file, long position, DfsReader dfsReader, DfsBlockCache.IReadableChannelSupplier fileChannel) {
		return GetTable(file.ext).GetOrLoad(file, position, dfsReader, fileChannel);
	}

	public virtual DfsBlockCache.Ref<T> GetOrLoadRef<T>(DfsStreamKey key, long position, DfsBlockCache.IRefLoader<T> loader) {
		return GetTable(key).GetOrLoadRef<T>(key, position, loader);
	}

	public virtual void Put(DfsBlock v) {
		GetTable(v.stream).Put(v);
	}

	public virtual DfsBlockCache.Ref<T> Put<T>(DfsStreamKey key, long pos, long size, T v) {
		return GetTable(key).Put<T>(key, pos, size, v);
	}

	public virtual DfsBlockCache.Ref<T> PutRef<T>(DfsStreamKey key, long size, T v) {
		return GetTable(key).PutRef<T>(key, size, v);
	}

	public virtual bool Contains(DfsStreamKey key, long position) {
		return GetTable(key).Contains(key, position);
	}

	public virtual T Get<T>(DfsStreamKey key, long position) {
		return GetTable(key).Get<T>(key, position);
	}

	public virtual List<IDfsBlockCacheTable.IBlockCacheStats> GetBlockCacheStats() {
		return blockCacheTableList.Stream().FlatMap<IDfsBlockCacheTable.IBlockCacheStats>(new FunctionLambda<IDfsBlockCacheTable, Stream<IDfsBlockCacheTable.IBlockCacheStats>>((cacheTable) => cacheTable.GetBlockCacheStats().Stream())).Collect<List<IDfsBlockCacheTable.IBlockCacheStats>, object>(Collectors.ToList<IDfsBlockCacheTable.IBlockCacheStats>());
	}

	public virtual string Name => name;

	private IDfsBlockCacheTable GetTable(PackExt packExt) {
		return extBlockCacheTables.GetOrDefault(packExt, defaultBlockCacheTable);
	}

	private IDfsBlockCacheTable GetTable(DfsStreamKey key) {
		return extBlockCacheTables.GetOrDefault(GetPackExt(key), defaultBlockCacheTable);
	}

	private static PackExt GetPackExt(DfsStreamKey key) {
		return PackExt.Values()[key.packExtPos];
	}
}
