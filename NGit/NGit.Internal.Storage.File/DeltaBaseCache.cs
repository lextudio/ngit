/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using WindowCacheConfig = NGit.Storage.File.WindowCacheConfig;

internal class DeltaBaseCache {
	[Sharpen.JavaName("CACHE_SZ")] private const int CacheSz = 1024;

	[Sharpen.JavaName("DEAD")] internal static readonly SoftReference<DeltaBaseCache.Entry> Dead;

	private static int Hash(long position) {
		return (((int)position) << 22) >>> 22;
	}

	private static volatile int defaultMaxByteCount;

	private readonly int maxByteCount;

	private readonly DeltaBaseCache.Slot[] cache;

	private DeltaBaseCache.Slot lruHead;

	private DeltaBaseCache.Slot lruTail;

	private int openByteCount;

	internal static void Reconfigure(WindowCacheConfig cfg) {
		defaultMaxByteCount = cfg.DeltaBaseCacheLimit;
	}

	internal DeltaBaseCache() {
		maxByteCount = defaultMaxByteCount;
		cache = new DeltaBaseCache.Slot[CacheSz];
	}

	internal virtual DeltaBaseCache.Entry Get(Pack pack, long position) {
		DeltaBaseCache.Slot e = cache[Hash(position)];
		if (e == null) {
			return null;
		}
		if (e.provider == pack && e.position == position) {
			DeltaBaseCache.Entry buf = e.data.Get();
			if (buf != null) {
				MoveToHead(e);
				return buf;
			}
		}
		return null;
	}

	internal virtual void Store(Pack pack, long position, byte[] data, int objectType) {
		if (data.Length > maxByteCount) {
			return;
		}
		// Too large to cache.
		DeltaBaseCache.Slot e = cache[Hash(position)];
		if (e == null) {
			e = new DeltaBaseCache.Slot();
			cache[Hash(position)] = e;
		}
		else {
			ClearEntry(e);
		}
		openByteCount += data.Length;
		ReleaseMemory();
		e.provider = pack;
		e.position = position;
		e.sz = data.Length;
		e.data = new SoftReference<DeltaBaseCache.Entry>(new DeltaBaseCache.Entry(data, objectType));
		MoveToHead(e);
	}

	private void ReleaseMemory() {
		while (openByteCount > maxByteCount && lruTail != null) {
			DeltaBaseCache.Slot currOldest = lruTail;
			DeltaBaseCache.Slot nextOldest = currOldest.lruPrev;
			ClearEntry(currOldest);
			currOldest.lruPrev = null;
			currOldest.lruNext = null;
			if (nextOldest == null) {
				lruHead = null;
			}
			else {
				nextOldest.lruNext = null;
			}
			lruTail = nextOldest;
		}
	}

	private void MoveToHead(DeltaBaseCache.Slot e) {
		Unlink(e);
		e.lruPrev = null;
		e.lruNext = lruHead;
		if (lruHead != null) {
			lruHead.lruPrev = e;
		}
		else {
			lruTail = e;
		}
		lruHead = e;
	}

	private void Unlink(DeltaBaseCache.Slot e) {
		DeltaBaseCache.Slot prev = e.lruPrev;
		DeltaBaseCache.Slot next = e.lruNext;
		if (prev != null) {
			prev.lruNext = next;
		}
		if (next != null) {
			next.lruPrev = prev;
		}
	}

	private void ClearEntry(DeltaBaseCache.Slot e) {
		openByteCount -= e.sz;
		e.provider = null;
		e.data = Dead;
		e.sz = 0;
	}

	internal class Entry {
		internal readonly byte[] data;

		internal readonly int type;

		internal Entry(byte[] aData, int aType) {
			data = aData;
			type = aType;
		}
	}

	internal class Slot {
		internal DeltaBaseCache.Slot lruPrev;

		internal DeltaBaseCache.Slot lruNext;

		internal Pack provider;

		internal long position;

		internal int sz;

		internal SoftReference<DeltaBaseCache.Entry> data = Dead;
	}

	static DeltaBaseCache() {
		{
			Dead = new SoftReference<DeltaBaseCache.Entry>(null);
			Reconfigure(new WindowCacheConfig());
		}
	}
}
