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

/// <summary>Keeps track of stats for a Block Cache table.</summary>
internal class DfsBlockCacheStats : IDfsBlockCacheTable.IBlockCacheStats {
	private readonly string name;

	/// <summary>Number of times a block was found in the cache, per pack file extension.</summary>
	private readonly AtomicReference<AtomicLong[]> statHit;

	/// <summary>
	/// Number of times a block was not found, and had to be loaded, per pack
	/// file extension.
	/// </summary>
	private readonly AtomicReference<AtomicLong[]> statMiss;

	/// <summary>
	/// Number of blocks evicted due to cache being full, per pack file
	/// extension.
	/// </summary>
	private readonly AtomicReference<AtomicLong[]> statEvict;

	/// <summary>Number of bytes currently loaded in the cache, per pack file extension.</summary>
	private readonly AtomicReference<AtomicLong[]> liveBytes;

	internal DfsBlockCacheStats() : this("") {
		//$NON-NLS-1$
	}

	internal DfsBlockCacheStats(string name) {
		this.name = name;
		statHit = new AtomicReference<AtomicLong[]>(NewCounters());
		statMiss = new AtomicReference<AtomicLong[]>(NewCounters());
		statEvict = new AtomicReference<AtomicLong[]>(NewCounters());
		liveBytes = new AtomicReference<AtomicLong[]>(NewCounters());
	}

	public virtual string Name => name;

	/// <summary>Increment the <c>statHit</c> count.</summary>
	/// <param name="key">key identifying which liveBytes entry to update.</param>
	internal virtual void IncrementHit(DfsStreamKey key) {
		GetStat(statHit, key).IncrementAndGet();
	}

	/// <summary>Increment the <c>statMiss</c> count.</summary>
	/// <param name="key">key identifying which liveBytes entry to update.</param>
	internal virtual void IncrementMiss(DfsStreamKey key) {
		GetStat(statMiss, key).IncrementAndGet();
	}

	/// <summary>Increment the <c>statEvict</c> count.</summary>
	/// <param name="key">key identifying which liveBytes entry to update.</param>
	internal virtual void IncrementEvict(DfsStreamKey key) {
		GetStat(statEvict, key).IncrementAndGet();
	}

	/// <summary>Add <c>size</c> to the <c>liveBytes</c> count.</summary>
	/// <param name="key">key identifying which liveBytes entry to update.</param>
	/// <param name="size">amount to increment the count by.</param>
	internal virtual void AddToLiveBytes(DfsStreamKey key, long size) {
		GetStat(liveBytes, key).AddAndGet(size);
	}

	public virtual long[] CurrentSize => GetStatVals(liveBytes);

	public virtual long[] HitCount => GetStatVals(statHit);

	public virtual long[] MissCount => GetStatVals(statMiss);

	public virtual long[] TotalRequestCount {
		get {
			AtomicLong[] hit = statHit.Get();
			AtomicLong[] miss = statMiss.Get();
			long[] cnt = new long[JavaMath.Max(hit.Length, miss.Length)];
			for (int i = 0; i < hit.Length; i++) {
				cnt[i] += hit[i].Get();
			}
			for (int i = 0; i < miss.Length; i++) {
				cnt[i] += miss[i].Get();
			}
			return cnt;
		}
	}

	public virtual long[] HitRatio {
		get {
			AtomicLong[] hit = statHit.Get();
			AtomicLong[] miss = statMiss.Get();
			long[] ratio = new long[JavaMath.Max(hit.Length, miss.Length)];
			for (int i = 0; i < ratio.Length; i++) {
				if (i >= hit.Length) {
					ratio[i] = 0;
				}
				else if (i >= miss.Length) {
					ratio[i] = 100;
				}
				else {
					long hitVal = hit[i].Get();
					long missVal = miss[i].Get();
					long total = hitVal + missVal;
					ratio[i] = total == 0 ? 0 : hitVal * 100 / total;
				}
			}
			return ratio;
		}
	}

	public virtual long[] Evictions => GetStatVals(statEvict);

	private static AtomicLong[] NewCounters() {
		AtomicLong[] ret = new AtomicLong[PackExt.Values().Length];
		for (int i = 0; i < ret.Length; i++) {
			ret[i] = new AtomicLong();
		}
		return ret;
	}

	private static long[] GetStatVals(AtomicReference<AtomicLong[]> stat) {
		AtomicLong[] stats = stat.Get();
		long[] cnt = new long[stats.Length];
		for (int i = 0; i < stats.Length; i++) {
			cnt[i] = stats[i].Get();
		}
		return cnt;
	}

	private static AtomicLong GetStat(AtomicReference<AtomicLong[]> stats, DfsStreamKey key) {
		int pos = key.packExtPos;
		while (true) {
			AtomicLong[] vals = stats.Get();
			if (pos < vals.Length) {
				return vals[pos];
			}
			AtomicLong[] expect = vals;
			vals = new AtomicLong[JavaMath.Max(pos + 1, PackExt.Values().Length)];
			JavaSystem.Arraycopy(expect, 0, vals, 0, expect.Length);
			for (int i = expect.Length; i < vals.Length; i++) {
				vals[i] = new AtomicLong();
			}
			if (stats.CompareAndSet(expect, vals)) {
				return vals[pos];
			}
		}
	}
}
