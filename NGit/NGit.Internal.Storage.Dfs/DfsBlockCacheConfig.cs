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

/// <summary>
/// Configuration parameters for
/// <see cref="DfsBlockCache"/>.
/// </summary>
public class DfsBlockCacheConfig {
	/// <summary>1024 (number of bytes in one kibibyte/kilobyte)</summary>
	[Sharpen.JavaName("KB")] public const int Kb = 1024;

	/// <summary>1024 <see cref="DfsBlockCacheConfig.Kb"/> (number of bytes in one mebibyte/megabyte)</summary>
	[Sharpen.JavaName("MB")] public const int Mb = 1024 * Kb;

	/// <summary>Default number of max cache hits.</summary>
	[Sharpen.JavaName("DEFAULT_CACHE_HOT_MAX")] public const int DefaultCacheHotMax = 1;

	[Sharpen.JavaName("DEFAULT_NAME")] internal const string DefaultName = "<default>";

	//$NON-NLS-1$
	private string name;

	private long blockLimit;

	private int blockSize;

	private double streamRatio;

	private int concurrencyLevel;

	private Consumer<long?> refLock;

	private Map<PackExt, int?> cacheHotMap;

	private DfsBlockCacheConfig.IIndexEventConsumer indexEventConsumer;

	private List<DfsBlockCacheConfig.DfsBlockCachePackExtConfig> packExtCacheConfigurations;

	/// <summary>Create a default configuration.</summary>
	public DfsBlockCacheConfig() {
		name = DefaultName;
		SetBlockLimit(32 * Mb);
		SetBlockSize(64 * Kb);
		SetStreamRatio(0.30);
		SetConcurrencyLevel(32);
		cacheHotMap = Collections.EmptyMap<PackExt, int?>();
		packExtCacheConfigurations = Collections.EmptyList<DfsBlockCacheConfig.DfsBlockCachePackExtConfig>();
	}

	/// <summary>Print the current cache configuration to the given <c>PrintWriter</c>.</summary>
	/// <param name="writer"><c>PrintWriter</c> to write the cache's configuration to.</param>
	public virtual void Print(PrintWriter writer) {
		Print("", "  ", writer);
		//$NON-NLS-1$//$NON-NLS-2$
	}

	/// <summary>Print the current cache configuration to the given <c>PrintWriter</c>.</summary>
	/// <param name="linePrefix">
	/// prefix to prepend all writen lines with. Ex a string of 0 or
	///            more " " entries.
	/// </param>
	/// <param name="pad">filler used to extend linePrefix. Ex a multiple of " ".</param>
	/// <param name="writer"><c>PrintWriter</c> to write the cache's configuration to.</param>
	private void Print(string linePrefix, string pad, PrintWriter writer) {
		string currentPrefixLevel = linePrefix;
		if (!name.IsEmpty() || !packExtCacheConfigurations.IsEmpty()) {
			writer.Println(linePrefix + "Name: " + (name.IsEmpty() ? DefaultName : this.name));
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

	/// <summary>Get the name for the block cache configured by this cache config.</summary>
	/// <value>the name for the block cache configured by this cache config.</value>
	public virtual string Name => name;

	/// <summary>Set the name for the block cache configured by this cache config.</summary>
	/// <param name="name">the name for the block cache configured by this cache config.</param>
	/// <returns><c>this</c></returns>
	/// <remarks>Made visible for testing.</remarks>
	internal virtual DfsBlockCacheConfig SetName(string name) {
		this.name = name;
		return this;
	}

	/// <summary>
	/// Get maximum number bytes of heap memory to dedicate to caching pack file
	/// data.
	/// </summary>
	/// <value>
	/// maximum number bytes of heap memory to dedicate to caching pack
	///         file data. Default is 32 MB.
	/// </value>
	public virtual long BlockLimit => blockLimit;

	/// <summary>
	/// Set maximum number bytes of heap memory to dedicate to caching pack file
	/// data.
	/// </summary>
	/// <param name="newLimit">
	/// maximum number bytes of heap memory to dedicate to caching
	///            pack file data; must be positive.
	/// </param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// It is strongly recommended to set the block limit to be an integer
	/// multiple of the block size. This constraint is not enforced by this
	/// method (since it may be called before <see cref="DfsBlockCacheConfig.SetBlockSize"/>), but it
	/// is enforced by <see cref="DfsBlockCacheConfig.FromConfig"/>.
	/// </remarks>
	public virtual DfsBlockCacheConfig SetBlockLimit(long newLimit) {
		if (newLimit <= 0) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().blockLimitNotPositive, Long.ValueOf(newLimit)));
		}
		blockLimit = newLimit;
		return this;
	}

	/// <summary>
	/// Get size in bytes of a single window mapped or read in from the pack
	/// file.
	/// </summary>
	/// <value>
	/// size in bytes of a single window mapped or read in from the pack
	///         file. Default is 64 KB.
	/// </value>
	public virtual int BlockSize => blockSize;

	/// <summary>Set size in bytes of a single window read in from the pack file.</summary>
	/// <param name="newSize">
	/// size in bytes of a single window read in from the pack file.
	///            The value must be a power of 2.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual DfsBlockCacheConfig SetBlockSize(int newSize) {
		int size = JavaMath.Max(512, newSize);
		if ((size & (size - 1)) != 0) {
			throw new System.ArgumentException(JGitText.Get().blockSizeNotPowerOf2);
		}
		blockSize = size;
		return this;
	}

	/// <summary>Get the estimated number of threads concurrently accessing the cache.</summary>
	/// <value>
	/// the estimated number of threads concurrently accessing the cache.
	///         Default is 32.
	/// </value>
	public virtual int ConcurrencyLevel => concurrencyLevel;

	/// <summary>Set the estimated number of threads concurrently accessing the cache.</summary>
	/// <param name="newConcurrencyLevel">
	/// the estimated number of threads concurrently accessing the
	///            cache.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual DfsBlockCacheConfig SetConcurrencyLevel(int newConcurrencyLevel) {
		concurrencyLevel = newConcurrencyLevel;
		return this;
	}

	/// <summary>
	/// Get highest percentage of <see cref="DfsBlockCacheConfig.BlockLimit"/> a single pack can
	/// occupy while being copied by the pack reuse strategy.
	/// </summary>
	/// <value>
	/// highest percentage of <see cref="DfsBlockCacheConfig.BlockLimit"/> a single pack can
	///         occupy while being copied by the pack reuse strategy. Default
	///         is 0.30, or 30%.
	/// </value>
	public virtual double StreamRatio => streamRatio;

	/// <summary>Set percentage of cache to occupy with a copied pack.</summary>
	/// <param name="ratio">percentage of cache to occupy with a copied pack.</param>
	/// <returns><c>this</c></returns>
	public virtual DfsBlockCacheConfig SetStreamRatio(double ratio) {
		streamRatio = JavaMath.Max(0, JavaMath.Min(ratio, 1.0));
		return this;
	}

	/// <summary>Get the consumer of the object reference lock wait time in milliseconds.</summary>
	/// <value>consumer of wait time in milliseconds.</value>
	public virtual Consumer<long?> RefLockWaitTimeConsumer => refLock;

	/// <summary>Set the consumer for lock wait time.</summary>
	/// <param name="c">consumer of wait time in milliseconds.</param>
	/// <returns><c>this</c></returns>
	public virtual DfsBlockCacheConfig SetRefLockWaitTimeConsumer(Consumer<long?> c) {
		refLock = c;
		return this;
	}

	/// <summary>Get the map of hot count per pack extension for <c>DfsBlockCache</c>.</summary>
	/// <value>map of hot count per pack extension for <c>DfsBlockCache</c>.</value>
	public virtual Map<PackExt, int?> CacheHotMap => cacheHotMap;

	/// <summary>Set the map of hot count per pack extension for <c>DfsBlockCache</c>.</summary>
	/// <param name="cacheHotMap">map of hot count per pack extension for <c>DfsBlockCache</c>.</param>
	/// <returns><c>this</c></returns>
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

	/// <summary>Get the consumer of cache index events.</summary>
	/// <returns>consumer of cache index events.</returns>
	public virtual DfsBlockCacheConfig.IIndexEventConsumer GetIndexEventConsumer() {
		return indexEventConsumer;
	}

	/// <summary>Set the consumer of cache index events.</summary>
	/// <param name="indexEventConsumer">consumer of cache index events.</param>
	/// <returns><c>this</c></returns>
	public virtual DfsBlockCacheConfig SetIndexEventConsumer(DfsBlockCacheConfig.IIndexEventConsumer indexEventConsumer) {
		this.indexEventConsumer = indexEventConsumer;
		return this;
	}

	/// <summary>Get the list of pack ext cache configs.</summary>
	/// <value>the list of pack ext cache configs.</value>
	internal virtual List<DfsBlockCacheConfig.DfsBlockCachePackExtConfig> PackExtCacheConfigurations => packExtCacheConfigurations;

	/// <summary>
	/// Set the list of pack ext cache configs.
	///
	/// Made visible for testing.
	/// </summary>
	/// <param name="packExtCacheConfigurations">the list of pack ext cache configs to set.</param>
	/// <returns><c>this</c></returns>
	internal virtual DfsBlockCacheConfig SetPackExtCacheConfigurations(List<DfsBlockCacheConfig.DfsBlockCachePackExtConfig> packExtCacheConfigurations) {
		this.packExtCacheConfigurations = packExtCacheConfigurations;
		return this;
	}

	/// <summary>Update properties by setting fields from the configuration.</summary>
	/// <param name="rc">configuration to read properties from.</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// <para>
	/// If a property is not defined in the configuration, then it is left
	/// unmodified.
	/// </para><para>
	/// Enforces certain constraints on the combination of settings in the
	/// config, for example that the block limit is a multiple of the block size.</para>
	/// </remarks>
	public virtual DfsBlockCacheConfig FromConfig(Config rc) {
		FromConfig(ConfigConstants.ConfigCoreSection, ConfigConstants.ConfigDfsSection, rc);
		LoadPackExtConfigs(rc);
		return this;
	}

	private void FromConfig(string section, string subSection, Config rc) {
		long cfgBlockLimit = rc.GetLong(section, subSection, ConfigConstants.ConfigKeyBlockLimit, BlockLimit);
		int cfgBlockSize = rc.GetInt(section, subSection, ConfigConstants.ConfigKeyBlockSize, BlockSize);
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
		SetConcurrencyLevel(rc.GetInt(section, subSection, ConfigConstants.ConfigKeyConcurrencyLevel, ConcurrencyLevel));
		string v = rc.GetString(section, subSection, ConfigConstants.ConfigKeyStreamRatio);
		if (v != null) {
			try {
				SetStreamRatio(Double.ParseDouble(v));
			}
			catch (NumberFormatException e) {
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().enumValueNotSupported3, section, subSection, ConfigConstants.ConfigKeyStreamRatio, v), e);
			}
		}
	}

	private void LoadPackExtConfigs(Config config) {
		List<string> subSections = config.GetSubsections(ConfigConstants.ConfigCoreSection).Stream().Filter(new PredicateLambda<string>((section) => section.StartsWithOrdinal(ConfigConstants.ConfigDfsCachePrefix))).Collect<List<string>, object>(Collectors.ToList<string>());
		if (subSections.Size() == 0) {
			return;
		}
		ArrayList<DfsBlockCacheConfig.DfsBlockCachePackExtConfig> cacheConfigs = new ArrayList<DfsBlockCacheConfig.DfsBlockCachePackExtConfig>();
		Set<PackExt> extensionsSeen = new HashSet<PackExt>();
		foreach (string subSection in subSections) {
			DfsBlockCacheConfig.DfsBlockCachePackExtConfig cacheConfig = DfsBlockCacheConfig.DfsBlockCachePackExtConfig.FromConfig(config, ConfigConstants.ConfigCoreSection, subSection);
			Set<PackExt> packExtsDuplicates = Intersection<PackExt>(extensionsSeen, cacheConfig.packExts);
			if (packExtsDuplicates.Size() > 0) {
				string duplicatePackExts = packExtsDuplicates.Stream().Map<string>(new FunctionLambda<PackExt, string>((a0_) => a0_.ToString())).Collect<string, object>(Collectors.Joining(Strings.Chars(",")));
				//$NON-NLS-1$
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().duplicatePackExtensionsSet, ConfigConstants.ConfigCoreSection, subSection, ConfigConstants.ConfigKeyPackExtensions, duplicatePackExts));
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

	/// <summary>Consumer of DfsBlockCache loading and eviction events for indexes.</summary>
	[Sharpen.JavaName("IndexEventConsumer")]
	public interface IIndexEventConsumer {
		/// <summary>
		/// Accept an event of an index requested. It could be loaded from either
		/// cache or storage.
		/// </summary>
		/// <param name="packExtPos">position in <c>PackExt</c> enum</param>
		/// <param name="cacheHit">
		/// true if an index was already in cache. Otherwise, the
		///            index was loaded from storage into the cache in the
		///            current request,
		/// </param>
		/// <param name="loadMicros">
		/// time to load an index from cache or storage in
		///            microseconds
		/// </param>
		/// <param name="bytes">number of bytes loaded</param>
		/// <param name="lastEvictionDuration">time since last eviction, 0 if was not evicted yet</param>
		void AcceptRequestedEvent(int packExtPos, bool cacheHit, long loadMicros, long bytes, Duration lastEvictionDuration);

		/// <summary>Accept an event of an index evicted from cache.</summary>
		/// <param name="packExtPos">position in <c>PackExt</c> enum</param>
		/// <param name="bytes">number of bytes evicted</param>
		/// <param name="totalCacheHitCount">number of times an index was accessed while in cache</param>
		/// <param name="lastEvictionDuration">time since last eviction, 0 if was not evicted yet</param>
		void AcceptEvictedEvent(int packExtPos, long bytes, int totalCacheHitCount, Duration lastEvictionDuration) {
			// Off by default.
		}

		/// <summary>Whether evicted events should be reported</summary>
		/// <returns>true if reporting evicted events is enabled.</returns>
		bool ShouldReportEvictedEvent() {
			return false;
		}
	}

	public sealed class IndexEventConsumerLambda(System.Action<int, bool, long, long, Duration> body) : IIndexEventConsumer {
		public void AcceptRequestedEvent(int a0, bool a1, long a2, long a3, Duration a4) {
			body(a0, a1, a2, a3, a4);
		}
	}

	/// <summary>
	/// A configuration for a single cache table storing 1 or more Pack
	/// extensions.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The current pack ext cache tables implementation supports the same
	/// parameters the ClockBlockCacheTable (current default implementation).
	/// </para><para>
	/// Configuration falls back to the defaults coded values defined in the
	/// <see cref="DfsBlockCacheConfig"/> when not set on each cache table
	/// configuration and NOT the values of the basic dfs section.
	/// </para><para>
	/// <c>
	///
	/// Format:
	/// [core "dfs.packCache"]
	///   packExtensions = "PACK"
	///   blockSize = 512
	///   blockLimit = 100
	///   concurrencyLevel = 5
	///
	/// [core "dfs.multipleExtensionCache"]
	///   packExtensions = "INDEX REFTABLE BITMAP_INDEX"
	///   blockSize = 512
	///   blockLimit = 100
	///   concurrencyLevel = 5
	/// </c></para>
	/// </remarks>
	internal class DfsBlockCachePackExtConfig {
		// Set of pack extensions that will map to the cache instance.
		internal readonly EnumSet<PackExt> packExts;

		// Configuration for the cache instance.
		internal readonly DfsBlockCacheConfig packExtCacheConfiguration;

		/// <summary>Made visible for testing.</summary>
		/// <param name="packExts">Set of <see cref="PackExt"/>s associated to this cache config.</param>
		/// <param name="packExtCacheConfiguration"><see cref="DfsBlockCacheConfig"/> for this cache config.</param>
		internal DfsBlockCachePackExtConfig(EnumSet<PackExt> packExts, DfsBlockCacheConfig packExtCacheConfiguration) {
			this.packExts = packExts;
			this.packExtCacheConfiguration = packExtCacheConfiguration;
		}

		internal virtual Set<PackExt> PackExts => packExts;

		internal virtual DfsBlockCacheConfig PackExtCacheConfiguration => packExtCacheConfiguration;

		internal virtual void SetCacheHotMap(Map<PackExt, int?> cacheHotMap) {
			Map<PackExt, int?> packExtHotMap = ((Collection<PackExt>)packExts).Stream().Filter(new PredicateLambda<PackExt>((arg0) => cacheHotMap.ContainsKey(arg0))).Collect<Map<PackExt, int?>, object>(Collectors.ToUnmodifiableMap<PackExt, PackExt, int?>(Function.Identity<PackExt>(), new FunctionLambda<PackExt, int?>((arg0) => cacheHotMap.Get(arg0))));
			packExtCacheConfiguration.SetCacheHotMap(packExtHotMap);
		}

		internal static DfsBlockCacheConfig.DfsBlockCachePackExtConfig FromConfig(Config config, string section, string subSection) {
			string packExtensions = config.GetString(section, subSection, ConfigConstants.ConfigKeyPackExtensions);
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
					throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().unknownPackExtension, section, subSection, ConfigConstants.ConfigKeyPackExtensions, extension), e);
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
