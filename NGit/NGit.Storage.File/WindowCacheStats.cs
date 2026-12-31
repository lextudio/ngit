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

/*
 * Cache statistics for {@link WindowCache}.
 *
 * @since 4.11
 */
public interface WindowCacheStats {
	/*
	 * Get cache statistics
	 *
	 * @return cache statistics for the WindowCache
	 * @since 5.1.13
	 */
	public static WindowCacheStats GetStats() {
		return WindowCache.GetInstance().Stats;
	}

	/*
	 * Number of cache hits
	 *
	 * @return number of cache hits
	 */
	long HitCount { get; }

	/*
	 * Ratio of cache requests which were hits defined as
	 * {@code hitCount / requestCount}, or {@code 1.0} when
	 * {@code requestCount == 0}. Note that {@code hitRate + missRate =~ 1.0}.
	 *
	 * @return the ratio of cache requests which were hits
	 */
	double HitRatio {
		get {
			long requestCount = RequestCount;
			return (requestCount == 0) ? 1.0 : (double)HitCount / requestCount;
		}
	}

	/*
	 * Number of cache misses.
	 *
	 * @return number of cash misses
	 */
	long MissCount { get; }

	/*
	 * Ratio of cache requests which were misses defined as
	 * {@code missCount / requestCount}, or {@code 0.0} when
	 * {@code requestCount == 0}. Note that {@code hitRate + missRate =~ 1.0}.
	 * Cache misses include all requests which weren't cache hits, including
	 * requests which resulted in either successful or failed loading attempts.
	 *
	 * @return the ratio of cache requests which were misses
	 */
	double MissRatio {
		get {
			long requestCount = RequestCount;
			return (requestCount == 0) ? 0.0 : (double)MissCount / requestCount;
		}
	}

	/*
	 * Number of successful loads
	 *
	 * @return number of successful loads
	 */
	long LoadSuccessCount { get; }

	/*
	 * Number of failed loads
	 *
	 * @return number of failed loads
	 */
	long LoadFailureCount { get; }

	/*
	 * Ratio of cache load attempts which threw exceptions. This is defined as
	 * {@code loadFailureCount / (loadSuccessCount + loadFailureCount)}, or
	 * {@code 0.0} when {@code loadSuccessCount + loadFailureCount == 0}.
	 *
	 * @return the ratio of cache loading attempts which threw exceptions
	 */
	double LoadFailureRatio {
		get {
			long loadFailureCount = LoadFailureCount;
			long totalLoadCount = LoadSuccessCount + loadFailureCount;
			return (totalLoadCount == 0) ? 0.0 : (double)loadFailureCount / totalLoadCount;
		}
	}

	/*
	 * Total number of times that the cache attempted to load new values. This
	 * includes both successful load operations, as well as failed loads. This
	 * is defined as {@code loadSuccessCount + loadFailureCount}.
	 *
	 * @return the {@code loadSuccessCount + loadFailureCount}
	 */
	long LoadCount => LoadSuccessCount + LoadFailureCount;

	/*
	 * Number of cache evictions
	 *
	 * @return number of evictions
	 */
	long EvictionCount { get; }

	/*
	 * Ratio of cache evictions. This is defined as
	 * {@code evictionCount / requestCount}, or {@code 0.0} when
	 * {@code requestCount == 0}.
	 *
	 * @return the ratio of cache loading attempts which threw exceptions
	 */
	double EvictionRatio {
		get {
			long evictionCount = EvictionCount;
			long requestCount = RequestCount;
			return (requestCount == 0) ? 0.0 : (double)evictionCount / requestCount;
		}
	}

	/*
	 * Number of times the cache returned either a cached or uncached value.
	 * This is defined as {@code hitCount + missCount}.
	 *
	 * @return the {@code hitCount + missCount}
	 */
	long RequestCount => HitCount + MissCount;

	/*
	 * Average time in nanoseconds for loading new values. This is
	 * {@code totalLoadTime / (loadSuccessCount + loadFailureCount)}.
	 *
	 * @return the average time spent loading new values
	 */
	double AverageLoadTime {
		get {
			long totalLoadCount = LoadSuccessCount + LoadFailureCount;
			return (totalLoadCount == 0) ? 0.0 : (double)TotalLoadTime / totalLoadCount;
		}
	}

	/*
	 * Total time in nanoseconds the cache spent loading new values.
	 *
	 * @return the total number of nanoseconds the cache has spent loading new
	 *         values
	 */
	long TotalLoadTime { get; }

	/*
	 * Number of pack files kept open by the cache
	 *
	 * @return number of files kept open by cache
	 */
	long OpenFileCount { get; }

	/*
	 * Number of bytes cached
	 *
	 * @return number of bytes cached
	 */
	long OpenByteCount { get; }

	/*
	 * Number of bytes cached per repository
	 *
	 * @return number of bytes cached per repository
	 */
	Map<string, long?> GetOpenByteCountPerRepository();

	/*
	 * Reset counters. Does not reset open bytes and open files counters.
	 */
	void ResetCounters();
}
