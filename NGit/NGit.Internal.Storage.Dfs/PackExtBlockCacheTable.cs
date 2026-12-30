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

/*
 * A table that holds multiple cache tables accessed by {@link PackExt} types.
 *
 * <p>
 * Allows the separation of entries from different {@link PackExt} types to
 * limit churn in cache caused by entries of differing sizes.
 * <p>
 * Separating these tables enables the fine-tuning of cache tables per extension
 * type.
 */
internal class PackExtBlockCacheTable : DfsBlockCacheTable {
	/*
	 * Table name.
	 */
	private readonly string name;

	private readonly DfsBlockCacheTable defaultBlockCacheTable;

	// Holds the unique tables backing the extBlockCacheTables values.
	private readonly List<DfsBlockCacheTable> blockCacheTableList;

	// Holds the mapping of PackExt to DfsBlockCacheTables.
	// The relation between the size of extBlockCacheTables entries and
	// blockCacheTableList entries is:
	// blockCacheTableList.size() <= extBlockCacheTables.size()
	private readonly Map<PackExt, DfsBlockCacheTable> extBlockCacheTables;

	/*
	 * Builds the PackExtBlockCacheTable from a list of
	 * {@link DfsBlockCachePackExtConfig}s.
	 *
	 * @param cacheConfig
	 *            {@link DfsBlockCacheConfig} containing
	 *            {@link DfsBlockCachePackExtConfig}s used to configure
	 *            PackExtBlockCacheTable. The {@link DfsBlockCacheConfig} holds
	 *            the configuration for the default cache table.
	 * @return the cache table built from the given configs.
	 * @throws IllegalArgumentException
	 *             when no {@link DfsBlockCachePackExtConfig} exists in the
	 *             {@link DfsBlockCacheConfig}.
	 */
	internal static PackExtBlockCacheTable FromBlockCacheConfigs(DfsBlockCacheConfig cacheConfig) {
		DfsBlockCacheTable defaultTable = new ClockBlockCacheTable(cacheConfig);
		Map<PackExt, DfsBlockCacheTable> packExtBlockCacheTables = new HashMap<PackExt, DfsBlockCacheTable>();
		List<DfsBlockCacheConfig.DfsBlockCachePackExtConfig> packExtConfigs = cacheConfig.GetPackExtCacheConfigurations();
		if (packExtConfigs == null || packExtConfigs.Size() == 0) {
			throw new System.ArgumentException(JGitText.Get().noPackExtConfigurationGiven);
		}
		foreach (DfsBlockCacheConfig.DfsBlockCachePackExtConfig packExtCacheConfig in packExtConfigs) {
			DfsBlockCacheTable table = new ClockBlockCacheTable(packExtCacheConfig.GetPackExtCacheConfiguration());
			foreach (PackExt packExt in packExtCacheConfig.GetPackExts()) {
				if (packExtBlockCacheTables.ContainsKey(packExt)) {
					throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().duplicatePackExtensionsForCacheTables, packExt));
				}
				packExtBlockCacheTables.Put(packExt, table);
			}
		}
		return FromCacheTables(defaultTable, packExtBlockCacheTables);
	}

	/*
	 * Creates a new PackExtBlockCacheTable from the combination of a default
	 * {@link DfsBlockCacheTable} and a map of {@link PackExt}s to
	 * {@link DfsBlockCacheTable}s.
	 * <p>
	 * This method allows for the PackExtBlockCacheTable to handle a mapping of
	 * {@link PackExt}s to arbitrarily defined {@link DfsBlockCacheTable}
	 * implementations. This is especially useful for users wishing to implement
	 * custom cache tables.
	 * <p>
	 * This is currently made visible for testing.
	 *
	 * @param defaultBlockCacheTable
	 *            the default table used when a handling a {@link PackExt} type
	 *            that does not map to a {@link DfsBlockCacheTable} mapped by
	 *            packExtsCacheTablePairs.
	 * @param packExtBlockCacheTables
	 *            the mapping of {@link PackExt}s to
	 *            {@link DfsBlockCacheTable}s. A single
	 *            {@link DfsBlockCacheTable} can be defined for multiple
	 *            {@link PackExt}s in a many-to-one relationship.
	 * @return the PackExtBlockCacheTable created from the
	 *         defaultBlockCacheTable and packExtsCacheTablePairs mapping.
	 * @throws IllegalArgumentException
	 *             when a {@link PackExt} is defined for multiple
	 *             {@link DfsBlockCacheTable}s.
	 */
	internal static PackExtBlockCacheTable FromCacheTables(DfsBlockCacheTable defaultBlockCacheTable, Map<PackExt, DfsBlockCacheTable> packExtBlockCacheTables) {
		Set<DfsBlockCacheTable> blockCacheTables = new HashSet<DfsBlockCacheTable>();
		blockCacheTables.Add(defaultBlockCacheTable);
		blockCacheTables.AddAll(packExtBlockCacheTables.Values());
		string name = defaultBlockCacheTable.GetName() + "," + packExtBlockCacheTables.Values().Stream().Map<string>(new FunctionLambda<DfsBlockCacheTable, string>((a0_) => a0_.GetName())).Sorted().Collect<string, object>(Collectors.Joining(Strings.Chars(",")));
		//$NON-NLS-1$
		return new PackExtBlockCacheTable(name, defaultBlockCacheTable, List.CopyOf<DfsBlockCacheTable>(blockCacheTables), packExtBlockCacheTables);
	}

	private PackExtBlockCacheTable(string name, DfsBlockCacheTable defaultBlockCacheTable, List<DfsBlockCacheTable> blockCacheTableList, Map<PackExt, DfsBlockCacheTable> extBlockCacheTables) {
		this.name = name;
		this.defaultBlockCacheTable = defaultBlockCacheTable;
		this.blockCacheTableList = blockCacheTableList;
		this.extBlockCacheTables = extBlockCacheTables;
	}

	public virtual bool HasBlock0(DfsStreamKey key) {
		return GetTable(key).HasBlock0(key);
	}

	public virtual DfsBlock GetOrLoad(BlockBasedFile file, long position, DfsReader dfsReader, DfsBlockCache.ReadableChannelSupplier fileChannel) {
		return GetTable(file.ext).GetOrLoad(file, position, dfsReader, fileChannel);
	}

	public virtual DfsBlockCache.Ref<T> GetOrLoadRef<T>(DfsStreamKey key, long position, DfsBlockCache.RefLoader<T> loader) {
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

	public virtual List<DfsBlockCacheTable.BlockCacheStats> GetBlockCacheStats() {
		return blockCacheTableList.Stream().FlatMap<DfsBlockCacheTable.BlockCacheStats>(new FunctionLambda<DfsBlockCacheTable, Stream<DfsBlockCacheTable.BlockCacheStats>>((cacheTable) => cacheTable.GetBlockCacheStats().Stream())).Collect<List<DfsBlockCacheTable.BlockCacheStats>, object>(Collectors.ToList<DfsBlockCacheTable.BlockCacheStats>());
	}

	public virtual string GetName() {
		return name;
	}

	private DfsBlockCacheTable GetTable(PackExt packExt) {
		return extBlockCacheTables.GetOrDefault(packExt, defaultBlockCacheTable);
	}

	private DfsBlockCacheTable GetTable(DfsStreamKey key) {
		return extBlockCacheTables.GetOrDefault(GetPackExt(key), defaultBlockCacheTable);
	}

	private static PackExt GetPackExt(DfsStreamKey key) {
		return PackExt.Values()[key.packExtPos];
	}
}
