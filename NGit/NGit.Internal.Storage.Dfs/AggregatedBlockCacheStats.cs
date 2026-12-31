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

/// <summary>Aggregates values for all given <see cref="IDfsBlockCacheTable.IBlockCacheStats"/>.</summary>
internal class AggregatedBlockCacheStats : IDfsBlockCacheTable.IBlockCacheStats {
	private readonly List<IDfsBlockCacheTable.IBlockCacheStats> blockCacheStats;

	internal static IDfsBlockCacheTable.IBlockCacheStats FromStatsList(List<IDfsBlockCacheTable.IBlockCacheStats> blockCacheStats) {
		if (blockCacheStats.Size() == 1) {
			return blockCacheStats.Get(0);
		}
		return new AggregatedBlockCacheStats(blockCacheStats);
	}

	private AggregatedBlockCacheStats(List<IDfsBlockCacheTable.IBlockCacheStats> blockCacheStats) {
		this.blockCacheStats = blockCacheStats;
	}

	public virtual string Name => (typeof(AggregatedBlockCacheStats)).GetName();

	public virtual long[] CurrentSize {
		get {
			long[] sums = EmptyPackStats();
			foreach (IDfsBlockCacheTable.IBlockCacheStats blockCacheStatsEntry in blockCacheStats) {
				sums = Add(sums, blockCacheStatsEntry.CurrentSize);
			}
			return sums;
		}
	}

	public virtual long[] HitCount {
		get {
			long[] sums = EmptyPackStats();
			foreach (IDfsBlockCacheTable.IBlockCacheStats blockCacheStatsEntry in blockCacheStats) {
				sums = Add(sums, blockCacheStatsEntry.HitCount);
			}
			return sums;
		}
	}

	public virtual long[] MissCount {
		get {
			long[] sums = EmptyPackStats();
			foreach (IDfsBlockCacheTable.IBlockCacheStats blockCacheStatsEntry in blockCacheStats) {
				sums = Add(sums, blockCacheStatsEntry.MissCount);
			}
			return sums;
		}
	}

	public virtual long[] TotalRequestCount {
		get {
			long[] sums = EmptyPackStats();
			foreach (IDfsBlockCacheTable.IBlockCacheStats blockCacheStatsEntry in blockCacheStats) {
				sums = Add(sums, blockCacheStatsEntry.TotalRequestCount);
			}
			return sums;
		}
	}

	public virtual long[] HitRatio {
		get {
			long[] hit = HitCount;
			long[] miss = MissCount;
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
	}

	public virtual long[] Evictions {
		get {
			long[] sums = EmptyPackStats();
			foreach (IDfsBlockCacheTable.IBlockCacheStats blockCacheStatsEntry in blockCacheStats) {
				sums = Add(sums, blockCacheStatsEntry.Evictions);
			}
			return sums;
		}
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
