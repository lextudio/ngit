/*
 * Copyright (C) 2018, David Pursehouse <david.pursehouse@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Storage.File;

using Sharpen;
using WindowCache = NGit.Internal.Storage.File.WindowCache;

/// <summary>Cache statistics for <see cref="WindowCache"/>.</summary>
[Sharpen.JavaName("WindowCacheStats")]
public interface IWindowCacheStats {
	/// <summary>Get cache statistics</summary>
	/// <returns>cache statistics for the WindowCache</returns>
	public static IWindowCacheStats GetStats() {
		return WindowCache.GetInstance().Stats;
	}

	/// <summary>Number of cache hits</summary>
	/// <value>number of cache hits</value>
	long HitCount { get; }

	/// <summary>
	/// Ratio of cache requests which were hits defined as
	/// <c>hitCount / requestCount</c>, or <c>1.0</c> when
	/// <c>requestCount == 0</c>. Note that <c>hitRate + missRate =~ 1.0</c>.
	/// </summary>
	/// <value>the ratio of cache requests which were hits</value>
	double HitRatio {
		get {
			long requestCount = RequestCount;
			return (requestCount == 0) ? 1.0 : (double)HitCount / requestCount;
		}
	}

	/// <summary>Number of cache misses.</summary>
	/// <value>number of cash misses</value>
	long MissCount { get; }

	/// <summary>
	/// Ratio of cache requests which were misses defined as
	/// <c>missCount / requestCount</c>, or <c>0.0</c> when
	/// <c>requestCount == 0</c>. Note that <c>hitRate + missRate =~ 1.0</c>.
	/// Cache misses include all requests which weren't cache hits, including
	/// requests which resulted in either successful or failed loading attempts.
	/// </summary>
	/// <value>the ratio of cache requests which were misses</value>
	double MissRatio {
		get {
			long requestCount = RequestCount;
			return (requestCount == 0) ? 0.0 : (double)MissCount / requestCount;
		}
	}

	/// <summary>Number of successful loads</summary>
	/// <value>number of successful loads</value>
	long LoadSuccessCount { get; }

	/// <summary>Number of failed loads</summary>
	/// <value>number of failed loads</value>
	long LoadFailureCount { get; }

	/// <summary>
	/// Ratio of cache load attempts which threw exceptions. This is defined as
	/// <c>loadFailureCount / (loadSuccessCount + loadFailureCount)</c>, or
	/// <c>0.0</c> when <c>loadSuccessCount + loadFailureCount == 0</c>.
	/// </summary>
	/// <value>the ratio of cache loading attempts which threw exceptions</value>
	double LoadFailureRatio {
		get {
			long loadFailureCount = LoadFailureCount;
			long totalLoadCount = LoadSuccessCount + loadFailureCount;
			return (totalLoadCount == 0) ? 0.0 : (double)loadFailureCount / totalLoadCount;
		}
	}

	/// <summary>
	/// Total number of times that the cache attempted to load new values. This
	/// includes both successful load operations, as well as failed loads. This
	/// is defined as <c>loadSuccessCount + loadFailureCount</c>.
	/// </summary>
	/// <value>the <c>loadSuccessCount + loadFailureCount</c></value>
	long LoadCount => LoadSuccessCount + LoadFailureCount;

	/// <summary>Number of cache evictions</summary>
	/// <value>number of evictions</value>
	long EvictionCount { get; }

	/// <summary>
	/// Ratio of cache evictions. This is defined as
	/// <c>evictionCount / requestCount</c>, or <c>0.0</c> when
	/// <c>requestCount == 0</c>.
	/// </summary>
	/// <value>the ratio of cache loading attempts which threw exceptions</value>
	double EvictionRatio {
		get {
			long evictionCount = EvictionCount;
			long requestCount = RequestCount;
			return (requestCount == 0) ? 0.0 : (double)evictionCount / requestCount;
		}
	}

	/// <summary>
	/// Number of times the cache returned either a cached or uncached value.
	/// This is defined as <c>hitCount + missCount</c>.
	/// </summary>
	/// <value>the <c>hitCount + missCount</c></value>
	long RequestCount => HitCount + MissCount;

	/// <summary>
	/// Average time in nanoseconds for loading new values. This is
	/// <c>totalLoadTime / (loadSuccessCount + loadFailureCount)</c>.
	/// </summary>
	/// <value>the average time spent loading new values</value>
	double AverageLoadTime {
		get {
			long totalLoadCount = LoadSuccessCount + LoadFailureCount;
			return (totalLoadCount == 0) ? 0.0 : (double)TotalLoadTime / totalLoadCount;
		}
	}

	/// <summary>Total time in nanoseconds the cache spent loading new values.</summary>
	/// <value>
	/// the total number of nanoseconds the cache has spent loading new
	///         values
	/// </value>
	long TotalLoadTime { get; }

	/// <summary>Number of pack files kept open by the cache</summary>
	/// <value>number of files kept open by cache</value>
	long OpenFileCount { get; }

	/// <summary>Number of bytes cached</summary>
	/// <value>number of bytes cached</value>
	long OpenByteCount { get; }

	/// <summary>Number of bytes cached per repository</summary>
	/// <returns>number of bytes cached per repository</returns>
	Map<string, long?> GetOpenByteCountPerRepository();

	/// <summary>Reset counters. Does not reset open bytes and open files counters.</summary>
	void ResetCounters();
}
