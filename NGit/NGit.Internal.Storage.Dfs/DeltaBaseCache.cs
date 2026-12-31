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

/// <summary>Caches recently used objects for <see cref="DfsReader"/>.</summary>
/// <remarks>This cache is not thread-safe. Each reader should have its own cache.</remarks>
internal sealed class DeltaBaseCache {
	[Sharpen.JavaName("TABLE_BITS")] private const int TableBits = 10;

	[Sharpen.JavaName("MASK_BITS")] private const int MaskBits = 32 - TableBits;

	private static int Hash(long position) {
		return (((int)position) << MaskBits) >>> MaskBits;
	}

	private int maxByteCount;

	private int curByteCount;

	private readonly DeltaBaseCache.Entry[] table;

	private DeltaBaseCache.Entry lruHead;

	private DeltaBaseCache.Entry lruTail;

	internal DeltaBaseCache(DfsReader reader) : this(reader.Options.DeltaBaseCacheLimit) {
	}

	internal DeltaBaseCache(int maxBytes) {
		maxByteCount = maxBytes;
		table = new DeltaBaseCache.Entry[1 << TableBits];
	}

	internal DeltaBaseCache.Entry Get(DfsStreamKey key, long position) {
		DeltaBaseCache.Entry e = table[Hash(position)];
		for (; e != null; e = e.tableNext) {
			if (e.offset == position && key.Equals(e.pack)) {
				MoveToHead(e);
				return e;
			}
		}
		return null;
	}

	internal void Put(DfsStreamKey key, long offset, int objectType, byte[] data) {
		if (data.Length > maxByteCount) {
			return;
		}
		// Too large to cache.
		curByteCount += data.Length;
		ReleaseMemory();
		int tableIdx = Hash(offset);
		DeltaBaseCache.Entry e = new DeltaBaseCache.Entry(key, offset, objectType, data);
		e.tableNext = table[tableIdx];
		table[tableIdx] = e;
		LruPushHead(e);
	}

	private void ReleaseMemory() {
		while (curByteCount > maxByteCount && lruTail != null) {
			DeltaBaseCache.Entry e = lruTail;
			curByteCount -= e.data.Length;
			LruRemove(e);
			RemoveFromTable(e);
		}
	}

	private void RemoveFromTable(DeltaBaseCache.Entry e) {
		int tableIdx = Hash(e.offset);
		DeltaBaseCache.Entry p = table[tableIdx];
		if (p == e) {
			table[tableIdx] = e.tableNext;
			return;
		}
		for (; p != null; p = p.tableNext) {
			if (p.tableNext == e) {
				p.tableNext = e.tableNext;
				return;
			}
		}
		throw new System.InvalidOperationException(Strings.Format("entry for %s:%d not in table", e.pack, Long.ValueOf(e.offset)));
	}

	private void MoveToHead(DeltaBaseCache.Entry e) {
		if (e != lruHead) {
			LruRemove(e);
			LruPushHead(e);
		}
	}

	private void LruRemove(DeltaBaseCache.Entry e) {
		DeltaBaseCache.Entry p = e.lruPrev;
		DeltaBaseCache.Entry n = e.lruNext;
		if (p != null) {
			p.lruNext = n;
		}
		else {
			lruHead = n;
		}
		if (n != null) {
			n.lruPrev = p;
		}
		else {
			lruTail = p;
		}
	}

	private void LruPushHead(DeltaBaseCache.Entry e) {
		DeltaBaseCache.Entry n = lruHead;
		e.lruNext = n;
		if (n != null) {
			n.lruPrev = e;
		}
		else {
			lruTail = e;
		}
		e.lruPrev = null;
		lruHead = e;
	}

	internal int MemoryUsed => curByteCount;

	internal int MemoryUsedByLruChainForTest {
		get {
			int r = 0;
			for (DeltaBaseCache.Entry e = lruHead; e != null; e = e.lruNext) {
				r += e.data.Length;
			}
			return r;
		}
	}

	internal int MemoryUsedByTableForTest {
		get {
			int r = 0;
			foreach (DeltaBaseCache.Entry t in table) {
				for (DeltaBaseCache.Entry e = t; e != null; e = e.tableNext) {
					r += e.data.Length;
				}
			}
			return r;
		}
	}

	internal class Entry {
		internal readonly DfsStreamKey pack;

		internal readonly long offset;

		internal readonly int type;

		internal readonly byte[] data;

		internal DeltaBaseCache.Entry tableNext;

		internal DeltaBaseCache.Entry lruPrev;

		internal DeltaBaseCache.Entry lruNext;

		internal Entry(DfsStreamKey key, long offset, int type, byte[] data) {
			this.pack = key;
			this.offset = offset;
			this.type = type;
			this.data = data;
		}
	}
}
