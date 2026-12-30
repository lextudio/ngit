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
using PackExt = NGit.Internal.Storage.Pack.PackExt;

/*
 * Aggregates values for all given {@link BlockCacheStats}.
 */
internal class AggregatedBlockCacheStats : DfsBlockCacheTable.BlockCacheStats {
	private readonly List<DfsBlockCacheTable.BlockCacheStats> blockCacheStats;

	internal static DfsBlockCacheTable.BlockCacheStats FromStatsList(List<DfsBlockCacheTable.BlockCacheStats> blockCacheStats) {
		if (blockCacheStats.Size() == 1) {
			return blockCacheStats.Get(0);
		}
		return new AggregatedBlockCacheStats(blockCacheStats);
	}

	private AggregatedBlockCacheStats(List<DfsBlockCacheTable.BlockCacheStats> blockCacheStats) {
		this.blockCacheStats = blockCacheStats;
	}

	public virtual string GetName() {
		return (typeof(AggregatedBlockCacheStats)).GetName();
	}

	public virtual long[] GetCurrentSize() {
		long[] sums = EmptyPackStats();
		foreach (DfsBlockCacheTable.BlockCacheStats blockCacheStatsEntry in blockCacheStats) {
			sums = Add(sums, blockCacheStatsEntry.GetCurrentSize());
		}
		return sums;
	}

	public virtual long[] GetHitCount() {
		long[] sums = EmptyPackStats();
		foreach (DfsBlockCacheTable.BlockCacheStats blockCacheStatsEntry in blockCacheStats) {
			sums = Add(sums, blockCacheStatsEntry.GetHitCount());
		}
		return sums;
	}

	public virtual long[] GetMissCount() {
		long[] sums = EmptyPackStats();
		foreach (DfsBlockCacheTable.BlockCacheStats blockCacheStatsEntry in blockCacheStats) {
			sums = Add(sums, blockCacheStatsEntry.GetMissCount());
		}
		return sums;
	}

	public virtual long[] GetTotalRequestCount() {
		long[] sums = EmptyPackStats();
		foreach (DfsBlockCacheTable.BlockCacheStats blockCacheStatsEntry in blockCacheStats) {
			sums = Add(sums, blockCacheStatsEntry.GetTotalRequestCount());
		}
		return sums;
	}

	public virtual long[] GetHitRatio() {
		long[] hit = GetHitCount();
		long[] miss = GetMissCount();
		long[] ratio = new long[JavaMath.Max(hit.Length, miss.Length)];
		for (int i = 0; i < ratio.Length; i++) {
			if (i >= hit.Length) {
				ratio[i] = 0;
			}
			else if (i >= miss.Length) {
				ratio[i] = 100;
			}
			else {
				long total = hit[i] + miss[i];
				ratio[i] = total == 0 ? 0 : hit[i] * 100 / total;
			}
		}
		return ratio;
	}

	public virtual long[] GetEvictions() {
		long[] sums = EmptyPackStats();
		foreach (DfsBlockCacheTable.BlockCacheStats blockCacheStatsEntry in blockCacheStats) {
			sums = Add(sums, blockCacheStatsEntry.GetEvictions());
		}
		return sums;
	}

	private static long[] EmptyPackStats() {
		return new long[PackExt.Values().Length];
	}

	private static long[] Add(long[] first, long[] second) {
		long[] sums = new long[Integer.Max(first.Length, second.Length)];
		int i;
		for (i = 0; i < Integer.Min(first.Length, second.Length); i++) {
			sums[i] = first[i] + second[i];
		}
		for (int j = i; j < first.Length; j++) {
			sums[j] = first[i];
		}
		for (int j = i; j < second.Length; j++) {
			sums[j] = second[i];
		}
		return sums;
	}
}
