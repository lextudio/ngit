/*
 * Copyright (C) 2009, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Storage.File;

using Sharpen;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using PackConfig = NGit.Storage.Pack.PackConfig;
using WindowCache = NGit.Internal.Storage.File.WindowCache;

/// <summary>Configuration parameters for JVM-wide buffer cache used by JGit.</summary>
public class WindowCacheConfig {
	/// <summary>1024 (number of bytes in one kibibyte/kilobyte)</summary>
	public const int KB = 1024;

	/// <summary>1024 <see cref="WindowCacheConfig.KB"/> (number of bytes in one mebibyte/megabyte)</summary>
	public const int MB = 1024 * KB;

	private int packedGitOpenFiles;

	private long packedGitLimit;

	private bool useStrongRefs;

	private bool useStrongIndexRefs;

	private int packedGitWindowSize;

	private bool packedGitMMAP;

	private int deltaBaseCacheLimit;

	private int streamFileThreshold;

	private bool exposeStats;

	/// <summary>Create a default configuration.</summary>
	public WindowCacheConfig() {
		packedGitOpenFiles = 128;
		packedGitLimit = 10 * MB;
		useStrongRefs = false;
		useStrongIndexRefs = true;
		packedGitWindowSize = 8 * KB;
		packedGitMMAP = false;
		deltaBaseCacheLimit = 10 * MB;
		streamFileThreshold = PackConfig.DEFAULT_BIG_FILE_THRESHOLD;
		exposeStats = true;
	}

	/// <summary>Get maximum number of streams to open at a time.</summary>
	/// <value>
	/// maximum number of streams to open at a time. Open packs count
	///         against the process limits. Default is 128.
	/// </value>
	public virtual int PackedGitOpenFiles {
		get {
			return packedGitOpenFiles;
		}
		set {
			packedGitOpenFiles = value;
		}
	}

	/// <summary>
	/// Get maximum number bytes of heap memory to dedicate to caching pack file
	/// data.
	/// </summary>
	/// <value>
	/// maximum number bytes of heap memory to dedicate to caching pack
	///         file data. Default is 10 MB.
	/// </value>
	public virtual long PackedGitLimit {
		get {
			return packedGitLimit;
		}
		set {
			packedGitLimit = value;
		}
	}

	/// <summary>
	/// Get whether the window cache should use strong references or
	/// SoftReferences
	/// </summary>
	/// <value>
	/// <c>true</c> if the window cache should use strong references,
	///         otherwise it will use <c>java.lang.ref.SoftReference</c>s
	/// </value>
	public virtual bool IsPackedGitUseStrongRefs {
		get {
			return useStrongRefs;
		}
		set {
			this.useStrongRefs = value;
		}
	}

	/// <summary>
	/// Get whether the Pack indices cache should use strong references or
	/// SoftReferences
	/// </summary>
	/// <value>
	/// <c>true</c> if the cached Pack indices should use strong references,
	///         otherwise it will use <c>java.lang.ref.SoftReference</c>s
	/// </value>
	public virtual bool IsPackedIndexGitUseStrongRefs {
		get {
			return useStrongIndexRefs;
		}
		set {
			this.useStrongIndexRefs = value;
		}
	}

	/// <summary>
	/// Get size in bytes of a single window mapped or read in from the pack
	/// file.
	/// </summary>
	/// <value>
	/// size in bytes of a single window mapped or read in from the pack
	///         file. Default is 8 KB.
	/// </value>
	public virtual int PackedGitWindowSize {
		get {
			return packedGitWindowSize;
		}
		set {
			packedGitWindowSize = value;
		}
	}

	/// <summary>Whether to use Java NIO virtual memory mapping for windows</summary>
	/// <value>
	/// <c>true</c> enables use of Java NIO virtual memory mapping for
	///         windows; false reads entire window into a byte[] with standard
	///         read calls. Default false.
	/// </value>
	public virtual bool IsPackedGitMMAP {
		get {
			return packedGitMMAP;
		}
		set {
			packedGitMMAP = value;
		}
	}

	/// <summary>
	/// Get maximum number of bytes to cache in delta base cache for inflated,
	/// recently accessed objects, without delta chains.
	/// </summary>
	/// <value>
	/// maximum number of bytes to cache in delta base cache for
	///         inflated, recently accessed objects, without delta chains.
	///         Default 10 MB.
	/// </value>
	public virtual int DeltaBaseCacheLimit {
		get {
			return deltaBaseCacheLimit;
		}
		set {
			deltaBaseCacheLimit = value;
		}
	}

	/// <summary>Get the size threshold beyond which objects must be streamed.</summary>
	/// <value>the size threshold beyond which objects must be streamed.</value>
	public virtual int StreamFileThreshold {
		get {
			return streamFileThreshold;
		}
		set {
			streamFileThreshold = value;
		}
	}

	/// <summary>Tell whether the statistics JMX bean should be automatically registered.</summary>
	/// <value>
	/// whether to expose WindowCacheStats statistics via JMX upon
	///         <see cref="WindowCacheConfig.Install"/>
	/// </value>
	/// <remarks>
	/// <para>
	/// Registration of that bean via JMX is additionally subject to a boolean
	/// JGit-specific user config "jmx.WindowCacheStats". The bean will be
	/// registered only if this user config is <c>true</c> and
	/// <c>getExposeStatsViaJmx() == true</c>.
	/// </para>
	/// <para>
	/// By default, this returns <c>true</c> unless changed via
	/// <see cref="WindowCacheConfig.ExposeStatsViaJmx"/>.</para>
	/// </remarks>
	public virtual bool ExposeStatsViaJmx {
		get {
			return exposeStats;
		}
		set {
			exposeStats = value;
		}
	}

	/// <summary>Update properties by setting fields from the configuration.</summary>
	/// <param name="rc">configuration to read properties from.</param>
	/// <returns><c>this</c>.</returns>
	/// <remarks>
	/// If a property is not defined in the configuration, then it is left
	/// unmodified.
	/// </remarks>
	public virtual WindowCacheConfig FromConfig(Config rc) {
		IsPackedGitUseStrongRefs = rc.GetBoolean(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_KEY_PACKED_GIT_USE_STRONGREFS, IsPackedGitUseStrongRefs);
		IsPackedIndexGitUseStrongRefs = rc.GetBoolean(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_KEY_PACKED_INDEX_GIT_USE_STRONGREFS, IsPackedIndexGitUseStrongRefs);
		PackedGitOpenFiles = rc.GetInt(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_PACKED_GIT_OPENFILES, PackedGitOpenFiles);
		PackedGitLimit = rc.GetLong(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_PACKED_GIT_LIMIT, PackedGitLimit);
		PackedGitWindowSize = rc.GetInt(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_PACKED_GIT_WINDOWSIZE, PackedGitWindowSize);
		IsPackedGitMMAP = rc.GetBoolean(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_PACKED_GIT_MMAP, IsPackedGitMMAP);
		DeltaBaseCacheLimit = rc.GetInt(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_DELTA_BASE_CACHE_LIMIT, DeltaBaseCacheLimit);
		long maxMem = Runtime.GetRuntime().MaxMemory();
		long sft = rc.GetLong(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_STREAM_FILE_THRESHOLD, StreamFileThreshold);
		sft = JavaMath.Min(sft, maxMem / 4);
		// don't use more than 1/4 of the heap
		sft = JavaMath.Min(sft, Integer.MAX_VALUE);
		// cannot exceed array length
		StreamFileThreshold = (int)sft;
		return this;
	}

	/// <summary>Install this configuration as the live settings.</summary>
	/// <remarks>
	/// The new configuration is applied immediately. If the new limits are
	/// smaller than what is currently cached, older entries will be purged
	/// as soon as possible to allow the cache to meet the new limit.
	/// </remarks>
	public virtual void Install() {
		WindowCache.Reconfigure(this);
	}
}
