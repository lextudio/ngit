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
		return WindowCache.GetInstance().GetStats();
	}

	/*
	 * Number of cache hits
	 *
	 * @return number of cache hits
	 */
	long GetHitCount();

	/*
	 * Ratio of cache requests which were hits defined as
	 * {@code hitCount / requestCount}, or {@code 1.0} when
	 * {@code requestCount == 0}. Note that {@code hitRate + missRate =~ 1.0}.
	 *
	 * @return the ratio of cache requests which were hits
	 */
	double GetHitRatio() {
		long requestCount = GetRequestCount();
		return (requestCount == 0) ? 1.0 : (double)GetHitCount() / requestCount;
	}

	/*
	 * Number of cache misses.
	 *
	 * @return number of cash misses
	 */
	long GetMissCount();

	/*
	 * Ratio of cache requests which were misses defined as
	 * {@code missCount / requestCount}, or {@code 0.0} when
	 * {@code requestCount == 0}. Note that {@code hitRate + missRate =~ 1.0}.
	 * Cache misses include all requests which weren't cache hits, including
	 * requests which resulted in either successful or failed loading attempts.
	 *
	 * @return the ratio of cache requests which were misses
	 */
	double GetMissRatio() {
		long requestCount = GetRequestCount();
		return (requestCount == 0) ? 0.0 : (double)GetMissCount() / requestCount;
	}

	/*
	 * Number of successful loads
	 *
	 * @return number of successful loads
	 */
	long GetLoadSuccessCount();

	/*
	 * Number of failed loads
	 *
	 * @return number of failed loads
	 */
	long GetLoadFailureCount();

	/*
	 * Ratio of cache load attempts which threw exceptions. This is defined as
	 * {@code loadFailureCount / (loadSuccessCount + loadFailureCount)}, or
	 * {@code 0.0} when {@code loadSuccessCount + loadFailureCount == 0}.
	 *
	 * @return the ratio of cache loading attempts which threw exceptions
	 */
	double GetLoadFailureRatio() {
		long loadFailureCount = GetLoadFailureCount();
		long totalLoadCount = GetLoadSuccessCount() + loadFailureCount;
		return (totalLoadCount == 0) ? 0.0 : (double)loadFailureCount / totalLoadCount;
	}

	/*
	 * Total number of times that the cache attempted to load new values. This
	 * includes both successful load operations, as well as failed loads. This
	 * is defined as {@code loadSuccessCount + loadFailureCount}.
	 *
	 * @return the {@code loadSuccessCount + loadFailureCount}
	 */
	long GetLoadCount() {
		return GetLoadSuccessCount() + GetLoadFailureCount();
	}

	/*
	 * Number of cache evictions
	 *
	 * @return number of evictions
	 */
	long GetEvictionCount();

	/*
	 * Ratio of cache evictions. This is defined as
	 * {@code evictionCount / requestCount}, or {@code 0.0} when
	 * {@code requestCount == 0}.
	 *
	 * @return the ratio of cache loading attempts which threw exceptions
	 */
	double GetEvictionRatio() {
		long evictionCount = GetEvictionCount();
		long requestCount = GetRequestCount();
		return (requestCount == 0) ? 0.0 : (double)evictionCount / requestCount;
	}

	/*
	 * Number of times the cache returned either a cached or uncached value.
	 * This is defined as {@code hitCount + missCount}.
	 *
	 * @return the {@code hitCount + missCount}
	 */
	long GetRequestCount() {
		return GetHitCount() + GetMissCount();
	}

	/*
	 * Average time in nanoseconds for loading new values. This is
	 * {@code totalLoadTime / (loadSuccessCount + loadFailureCount)}.
	 *
	 * @return the average time spent loading new values
	 */
	double GetAverageLoadTime() {
		long totalLoadCount = GetLoadSuccessCount() + GetLoadFailureCount();
		return (totalLoadCount == 0) ? 0.0 : (double)GetTotalLoadTime() / totalLoadCount;
	}

	/*
	 * Total time in nanoseconds the cache spent loading new values.
	 *
	 * @return the total number of nanoseconds the cache has spent loading new
	 *         values
	 */
	long GetTotalLoadTime();

	/*
	 * Number of pack files kept open by the cache
	 *
	 * @return number of files kept open by cache
	 */
	long GetOpenFileCount();

	/*
	 * Number of bytes cached
	 *
	 * @return number of bytes cached
	 */
	long GetOpenByteCount();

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
