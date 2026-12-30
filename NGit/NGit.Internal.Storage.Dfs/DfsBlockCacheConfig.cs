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
using JGitText = NGit.Internal.JGitText;
using PackExt = NGit.Internal.Storage.Pack.PackExt;

/*
 * Configuration parameters for
 * {@link org.eclipse.jgit.internal.storage.dfs.DfsBlockCache}.
 */
public class DfsBlockCacheConfig {
	/* 1024 (number of bytes in one kibibyte/kilobyte) */
	public const int KB = 1024;

	/* 1024 {@link #KB} (number of bytes in one mebibyte/megabyte) */
	public const int MB = 1024 * KB;

	/* Default number of max cache hits. */
	public const int DEFAULT_CACHE_HOT_MAX = 1;

	internal const string DEFAULT_NAME = "<default>";

	//$NON-NLS-1$
	private string name;

	private long blockLimit;

	private int blockSize;

	private double streamRatio;

	private int concurrencyLevel;

	private Consumer<long?> refLock;

	private Map<PackExt, int?> cacheHotMap;

	private DfsBlockCacheConfig.IndexEventConsumer indexEventConsumer;

	private List<DfsBlockCacheConfig.DfsBlockCachePackExtConfig> packExtCacheConfigurations;

	/*
	 * Create a default configuration.
	 */
	public DfsBlockCacheConfig() {
		name = DEFAULT_NAME;
		SetBlockLimit(32 * MB);
		SetBlockSize(64 * KB);
		SetStreamRatio(0.30);
		SetConcurrencyLevel(32);
		cacheHotMap = Collections.EmptyMap<PackExt, int?>();
		packExtCacheConfigurations = Collections.EmptyList<DfsBlockCacheConfig.DfsBlockCachePackExtConfig>();
	}

	/*
	 * Print the current cache configuration to the given {@link PrintWriter}.
	 *
	 * @param writer
	 *            {@link PrintWriter} to write the cache's configuration to.
	 */
	public virtual void Print(PrintWriter writer) {
		Print("", "  ", writer);
		//$NON-NLS-1$//$NON-NLS-2$
	}

	/*
	 * Print the current cache configuration to the given {@link PrintWriter}.
	 *
	 * @param linePrefix
	 *            prefix to prepend all writen lines with. Ex a string of 0 or
	 *            more " " entries.
	 * @param pad
	 *            filler used to extend linePrefix. Ex a multiple of " ".
	 * @param writer
	 *            {@link PrintWriter} to write the cache's configuration to.
	 */
	private void Print(string linePrefix, string pad, PrintWriter writer) {
		string currentPrefixLevel = linePrefix;
		if (!name.IsEmpty() || !packExtCacheConfigurations.IsEmpty()) {
			writer.Println(linePrefix + "Name: " + (name.IsEmpty() ? DEFAULT_NAME : this.name));
			currentPrefixLevel += pad;
		}
		writer.Println(currentPrefixLevel + "BlockLimit: " + blockLimit);
		writer.Println(currentPrefixLevel + "BlockSize: " + blockSize);
		writer.Println(currentPrefixLevel + "StreamRatio: " + Strings.Of(streamRatio));
		writer.Println(currentPrefixLevel + "ConcurrencyLevel: " + concurrencyLevel);
		foreach (Map.Entry<PackExt, int?> entry in cacheHotMap.EntrySet()) {
			writer.Println(currentPrefixLevel + "CacheHotMapEntry: " + entry.GetKey() + " : " + Strings.Of(entry.GetValue()));
		}
		foreach (DfsBlockCacheConfig.DfsBlockCachePackExtConfig extConfig in packExtCacheConfigurations) {
			extConfig.Print(currentPrefixLevel, pad, writer);
		}
	}

	/*
	 * Get the name for the block cache configured by this cache config.
	 *
	 * @return the name for the block cache configured by this cache config.
	 */
	public virtual string GetName() {
		return name;
	}

	/*
	 * Set the name for the block cache configured by this cache config.
	 * <p>
	 * Made visible for testing.
	 *
	 * @param name
	 *            the name for the block cache configured by this cache config.
	 * @return {@code this}
	 */
	internal virtual DfsBlockCacheConfig SetName(string name) {
		this.name = name;
		return this;
	}

	/*
	 * Get maximum number bytes of heap memory to dedicate to caching pack file
	 * data.
	 *
	 * @return maximum number bytes of heap memory to dedicate to caching pack
	 *         file data. <b>Default is 32 MB.</b>
	 */
	public virtual long GetBlockLimit() {
		return blockLimit;
	}

	/*
	 * Set maximum number bytes of heap memory to dedicate to caching pack file
	 * data.
	 * <p>
	 * It is strongly recommended to set the block limit to be an integer
	 * multiple of the block size. This constraint is not enforced by this
	 * method (since it may be called before {@link #setBlockSize(int)}), but it
	 * is enforced by {@link #fromConfig(Config)}.
	 *
	 * @param newLimit
	 *            maximum number bytes of heap memory to dedicate to caching
	 *            pack file data; must be positive.
	 * @return {@code this}
	 */
	public virtual DfsBlockCacheConfig SetBlockLimit(long newLimit) {
		if (newLimit <= 0) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().blockLimitNotPositive, Long.ValueOf(newLimit)));
		}
		blockLimit = newLimit;
		return this;
	}

	/*
	 * Get size in bytes of a single window mapped or read in from the pack
	 * file.
	 *
	 * @return size in bytes of a single window mapped or read in from the pack
	 *         file. <b>Default is 64 KB.</b>
	 */
	public virtual int GetBlockSize() {
		return blockSize;
	}

	/*
	 * Set size in bytes of a single window read in from the pack file.
	 *
	 * @param newSize
	 *            size in bytes of a single window read in from the pack file.
	 *            The value must be a power of 2.
	 * @return {@code this}
	 */
	public virtual DfsBlockCacheConfig SetBlockSize(int newSize) {
		int size = JavaMath.Max(512, newSize);
		if ((size & (size - 1)) != 0) {
			throw new System.ArgumentException(JGitText.Get().blockSizeNotPowerOf2);
		}
		blockSize = size;
		return this;
	}

	/*
	 * Get the estimated number of threads concurrently accessing the cache.
	 *
	 * @return the estimated number of threads concurrently accessing the cache.
	 *         <b>Default is 32.</b>
	 */
	public virtual int GetConcurrencyLevel() {
		return concurrencyLevel;
	}

	/*
	 * Set the estimated number of threads concurrently accessing the cache.
	 *
	 * @param newConcurrencyLevel
	 *            the estimated number of threads concurrently accessing the
	 *            cache.
	 * @return {@code this}
	 */
	public virtual DfsBlockCacheConfig SetConcurrencyLevel(int newConcurrencyLevel) {
		concurrencyLevel = newConcurrencyLevel;
		return this;
	}

	/*
	 * Get highest percentage of {@link #getBlockLimit()} a single pack can
	 * occupy while being copied by the pack reuse strategy.
	 *
	 * @return highest percentage of {@link #getBlockLimit()} a single pack can
	 *         occupy while being copied by the pack reuse strategy. <b>Default
	 *         is 0.30, or 30%</b>.
	 */
	public virtual double GetStreamRatio() {
		return streamRatio;
	}

	/*
	 * Set percentage of cache to occupy with a copied pack.
	 *
	 * @param ratio
	 *            percentage of cache to occupy with a copied pack.
	 * @return {@code this}
	 */
	public virtual DfsBlockCacheConfig SetStreamRatio(double ratio) {
		streamRatio = JavaMath.Max(0, JavaMath.Min(ratio, 1.0));
		return this;
	}

	/*
	 * Get the consumer of the object reference lock wait time in milliseconds.
	 *
	 * @return consumer of wait time in milliseconds.
	 */
	public virtual Consumer<long?> GetRefLockWaitTimeConsumer() {
		return refLock;
	}

	/*
	 * Set the consumer for lock wait time.
	 *
	 * @param c
	 *            consumer of wait time in milliseconds.
	 * @return {@code this}
	 */
	public virtual DfsBlockCacheConfig SetRefLockWaitTimeConsumer(Consumer<long?> c) {
		refLock = c;
		return this;
	}

	/*
	 * Get the map of hot count per pack extension for {@code DfsBlockCache}.
	 *
	 * @return map of hot count per pack extension for {@code DfsBlockCache}.
	 */
	public virtual Map<PackExt, int?> GetCacheHotMap() {
		return cacheHotMap;
	}

	/*
	 * Set the map of hot count per pack extension for {@code DfsBlockCache}.
	 *
	 * @param cacheHotMap
	 *            map of hot count per pack extension for {@code DfsBlockCache}.
	 * @return {@code this}
	 */
	/*
	 * TODO The cache HotMap configuration should be set as a config option and
	 * not passed in through a setter.
	 */
	public virtual DfsBlockCacheConfig SetCacheHotMap(Map<PackExt, int?> cacheHotMap) {
		this.cacheHotMap = Collections.UnmodifiableMap<PackExt, int?>(cacheHotMap);
		SetCacheHotMapToPackExtConfigs(this.cacheHotMap);
		return this;
	}

	private void SetCacheHotMapToPackExtConfigs(Map<PackExt, int?> cacheHotMap) {
		foreach (DfsBlockCacheConfig.DfsBlockCachePackExtConfig packExtConfig in packExtCacheConfigurations) {
			packExtConfig.SetCacheHotMap(cacheHotMap);
		}
	}

	/*
	 * Get the consumer of cache index events.
	 *
	 * @return consumer of cache index events.
	 */
	public virtual DfsBlockCacheConfig.IndexEventConsumer GetIndexEventConsumer() {
		return indexEventConsumer;
	}

	/*
	 * Set the consumer of cache index events.
	 *
	 * @param indexEventConsumer
	 *            consumer of cache index events.
	 * @return {@code this}
	 */
	public virtual DfsBlockCacheConfig SetIndexEventConsumer(DfsBlockCacheConfig.IndexEventConsumer indexEventConsumer) {
		this.indexEventConsumer = indexEventConsumer;
		return this;
	}

	/*
	 * Get the list of pack ext cache configs.
	 *
	 * @return the list of pack ext cache configs.
	 */
	internal virtual List<DfsBlockCacheConfig.DfsBlockCachePackExtConfig> GetPackExtCacheConfigurations() {
		return packExtCacheConfigurations;
	}

	/*
	 * Set the list of pack ext cache configs.
	 *
	 * Made visible for testing.
	 *
	 * @param packExtCacheConfigurations
	 *            the list of pack ext cache configs to set.
	 * @return {@code this}
	 */
	internal virtual DfsBlockCacheConfig SetPackExtCacheConfigurations(List<DfsBlockCacheConfig.DfsBlockCachePackExtConfig> packExtCacheConfigurations) {
		this.packExtCacheConfigurations = packExtCacheConfigurations;
		return this;
	}

	/*
	 * Update properties by setting fields from the configuration.
	 * <p>
	 * If a property is not defined in the configuration, then it is left
	 * unmodified.
	 * <p>
	 * Enforces certain constraints on the combination of settings in the
	 * config, for example that the block limit is a multiple of the block size.
	 *
	 * @param rc
	 *            configuration to read properties from.
	 * @return {@code this}
	 */
	public virtual DfsBlockCacheConfig FromConfig(Config rc) {
		FromConfig(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_DFS_SECTION, rc);
		LoadPackExtConfigs(rc);
		return this;
	}

	private void FromConfig(string section, string subSection, Config rc) {
		long cfgBlockLimit = rc.GetLong(section, subSection, ConfigConstants.CONFIG_KEY_BLOCK_LIMIT, GetBlockLimit());
		int cfgBlockSize = rc.GetInt(section, subSection, ConfigConstants.CONFIG_KEY_BLOCK_SIZE, GetBlockSize());
		if (cfgBlockLimit % cfgBlockSize != 0) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().blockLimitNotMultipleOfBlockSize, Long.ValueOf(cfgBlockLimit), Long.ValueOf(cfgBlockSize)));
		}
		// Set name only if `core dfs` is configured, otherwise fall back to the
		// default.
		if (rc.GetSubsections(section).Contains(subSection)) {
			this.name = subSection;
		}
		SetBlockLimit(cfgBlockLimit);
		SetBlockSize(cfgBlockSize);
		SetConcurrencyLevel(rc.GetInt(section, subSection, ConfigConstants.CONFIG_KEY_CONCURRENCY_LEVEL, GetConcurrencyLevel()));
		string v = rc.GetString(section, subSection, ConfigConstants.CONFIG_KEY_STREAM_RATIO);
		if (v != null) {
			try {
				SetStreamRatio(Double.ParseDouble(v));
			}
			catch (NumberFormatException e) {
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().enumValueNotSupported3, section, subSection, ConfigConstants.CONFIG_KEY_STREAM_RATIO, v), e);
			}
		}
	}

	private void LoadPackExtConfigs(Config config) {
		List<string> subSections = config.GetSubsections(ConfigConstants.CONFIG_CORE_SECTION).Stream().Filter(new PredicateLambda<string>((section) => section.StartsWithOrdinal(ConfigConstants.CONFIG_DFS_CACHE_PREFIX))).Collect<List<string>, object>(Collectors.ToList<string>());
		if (subSections.Size() == 0) {
			return;
		}
		ArrayList<DfsBlockCacheConfig.DfsBlockCachePackExtConfig> cacheConfigs = new ArrayList<DfsBlockCacheConfig.DfsBlockCachePackExtConfig>();
		Set<PackExt> extensionsSeen = new HashSet<PackExt>();
		foreach (string subSection in subSections) {
			DfsBlockCacheConfig.DfsBlockCachePackExtConfig cacheConfig = DfsBlockCacheConfig.DfsBlockCachePackExtConfig.FromConfig(config, ConfigConstants.CONFIG_CORE_SECTION, subSection);
			Set<PackExt> packExtsDuplicates = Intersection<PackExt>(extensionsSeen, cacheConfig.packExts);
			if (packExtsDuplicates.Size() > 0) {
				string duplicatePackExts = packExtsDuplicates.Stream().Map<string>(new FunctionLambda<PackExt, string>((a0_) => a0_.ToString())).Collect<string, object>(Collectors.Joining(Strings.Chars(",")));
				//$NON-NLS-1$
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().duplicatePackExtensionsSet, ConfigConstants.CONFIG_CORE_SECTION, subSection, ConfigConstants.CONFIG_KEY_PACK_EXTENSIONS, duplicatePackExts));
			}
			extensionsSeen.AddAll(cacheConfig.packExts);
			cacheConfigs.Add(cacheConfig);
		}
		packExtCacheConfigurations = cacheConfigs;
		SetCacheHotMapToPackExtConfigs(this.cacheHotMap);
	}

	private static Set<T> Intersection<T>(Set<T> first, Set<T> second) {
		Set<T> ret = new HashSet<T>();
		foreach (T entry in second) {
			if (first.Contains(entry)) {
				ret.Add(entry);
			}
		}
		return ret;
	}

	/* Consumer of DfsBlockCache loading and eviction events for indexes. */
	public interface IndexEventConsumer {
		/*
		 * Accept an event of an index requested. It could be loaded from either
		 * cache or storage.
		 *
		 * @param packExtPos
		 *            position in {@code PackExt} enum
		 * @param cacheHit
		 *            true if an index was already in cache. Otherwise, the
		 *            index was loaded from storage into the cache in the
		 *            current request,
		 * @param loadMicros
		 *            time to load an index from cache or storage in
		 *            microseconds
		 * @param bytes
		 *            number of bytes loaded
		 * @param lastEvictionDuration
		 *            time since last eviction, 0 if was not evicted yet
		 */
		void AcceptRequestedEvent(int packExtPos, bool cacheHit, long loadMicros, long bytes, Duration lastEvictionDuration);

		/*
		 * Accept an event of an index evicted from cache.
		 *
		 * @param packExtPos
		 *            position in {@code PackExt} enum
		 * @param bytes
		 *            number of bytes evicted
		 * @param totalCacheHitCount
		 *            number of times an index was accessed while in cache
		 * @param lastEvictionDuration
		 *            time since last eviction, 0 if was not evicted yet
		 */
		void AcceptEvictedEvent(int packExtPos, long bytes, int totalCacheHitCount, Duration lastEvictionDuration) {
			// Off by default.
		}

		/*
		 * Whether evicted events should be reported
		 *
		 * @return true if reporting evicted events is enabled.
		 */
		bool ShouldReportEvictedEvent() {
			return false;
		}
	}

	public sealed class IndexEventConsumerLambda(System.Action<int, bool, long, long, Duration> body) : IndexEventConsumer {
		public void AcceptRequestedEvent(int a0, bool a1, long a2, long a3, Duration a4) {
			body(a0, a1, a2, a3, a4);
		}
	}

	/*
	 * A configuration for a single cache table storing 1 or more Pack
	 * extensions.
	 * <p>
	 * The current pack ext cache tables implementation supports the same
	 * parameters the ClockBlockCacheTable (current default implementation).
	 * <p>
	 * Configuration falls back to the defaults coded values defined in the
	 * {@link DfsBlockCacheConfig} when not set on each cache table
	 * configuration and NOT the values of the basic dfs section.
	 * <p>
	 * <code>
	 *
	 * Format:
	 * [core "dfs.packCache"]
	 *   packExtensions = "PACK"
	 *   blockSize = 512
	 *   blockLimit = 100
	 *   concurrencyLevel = 5
	 *
	 * [core "dfs.multipleExtensionCache"]
	 *   packExtensions = "INDEX REFTABLE BITMAP_INDEX"
	 *   blockSize = 512
	 *   blockLimit = 100
	 *   concurrencyLevel = 5
	 * </code>
	 */
	internal class DfsBlockCachePackExtConfig {
		// Set of pack extensions that will map to the cache instance.
		internal readonly EnumSet<PackExt> packExts;

		// Configuration for the cache instance.
		internal readonly DfsBlockCacheConfig packExtCacheConfiguration;

		/*
		 * Made visible for testing.
		 *
		 * @param packExts
		 *            Set of {@link PackExt}s associated to this cache config.
		 * @param packExtCacheConfiguration
		 *            {@link DfsBlockCacheConfig} for this cache config.
		 */
		internal DfsBlockCachePackExtConfig(EnumSet<PackExt> packExts, DfsBlockCacheConfig packExtCacheConfiguration) {
			this.packExts = packExts;
			this.packExtCacheConfiguration = packExtCacheConfiguration;
		}

		internal virtual Set<PackExt> GetPackExts() {
			return packExts;
		}

		internal virtual DfsBlockCacheConfig GetPackExtCacheConfiguration() {
			return packExtCacheConfiguration;
		}

		internal virtual void SetCacheHotMap(Map<PackExt, int?> cacheHotMap) {
			Map<PackExt, int?> packExtHotMap = ((Collection<PackExt>)packExts).Stream().Filter(new PredicateLambda<PackExt>((arg0) => cacheHotMap.ContainsKey(arg0))).Collect<Map<PackExt, int?>, object>(Collectors.ToUnmodifiableMap<PackExt, PackExt, int?>(Function.Identity<PackExt>(), new FunctionLambda<PackExt, int?>((arg0) => cacheHotMap.Get(arg0))));
			packExtCacheConfiguration.SetCacheHotMap(packExtHotMap);
		}

		internal static DfsBlockCacheConfig.DfsBlockCachePackExtConfig FromConfig(Config config, string section, string subSection) {
			string packExtensions = config.GetString(section, subSection, ConfigConstants.CONFIG_KEY_PACK_EXTENSIONS);
			if (packExtensions == null) {
				throw new System.ArgumentException(JGitText.Get().noPackExtGivenForConfiguration);
			}
			string[] extensions = packExtensions.SplitRegex(" ", -1);
			//$NON-NLS-1$
			Set<PackExt> packExts = new HashSet<PackExt>(extensions.Length);
			foreach (string extension in extensions) {
				try {
					packExts.Add(PackExt.ValueOf(extension));
				}
				catch (System.ArgumentException e) {
					throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().unknownPackExtension, section, subSection, ConfigConstants.CONFIG_KEY_PACK_EXTENSIONS, extension), e);
				}
			}
			DfsBlockCacheConfig dfsBlockCacheConfig = new DfsBlockCacheConfig();
			dfsBlockCacheConfig.FromConfig(section, subSection, config);
			return new DfsBlockCacheConfig.DfsBlockCachePackExtConfig(EnumSet.CopyOf<PackExt>(packExts), dfsBlockCacheConfig);
		}

		internal virtual void Print(string linePrefix, string pad, PrintWriter writer) {
			packExtCacheConfiguration.Print(linePrefix, pad, writer);
			writer.Println(linePrefix + pad + "PackExts: " + ((Collection<PackExt>)packExts).Stream().Sorted().Collect<List<PackExt>, object>(Collectors.ToList<PackExt>()));
		}
	}
}
