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
using JGitText = NGit.Internal.JGitText;
using PackExt = NGit.Internal.Storage.Pack.PackExt;

/// <summary>Default implementation of the <see cref="IDfsBlockCacheTable"/>.</summary>
/// <remarks>
/// <para>
/// This cache implements a clock replacement algorithm, giving each block at
/// least one chance to have been accessed during a sweep of the cache to save
/// itself from eviction. The number of swipe chances is configurable per pack
/// extension.
/// </para><para>
/// Entities created by the cache are held under hard references, preventing the
/// Java VM from clearing anything. Blocks are discarded by the replacement
/// algorithm when adding a new block would cause the cache to exceed its
/// configured maximum size.
/// </para><para>
/// Whenever a cache miss occurs, loading is invoked by exactly one thread for
/// the given <c>(DfsStreamKey,position)</c> key tuple. This is ensured by
/// an array of locks, with the tuple hashed to a lock instance.
/// </para><para>
/// The internal hash table does not expand at runtime, instead it is fixed in
/// size at cache creation time. The internal lock table used to gate load
/// invocations is also fixed in size.</para>
/// </remarks>
internal sealed class ClockBlockCacheTable : IDfsBlockCacheTable {
	/// <summary>Table name.</summary>
	private readonly string name;

	/// <summary>Number of entries in <c>table</c>.</summary>
	private readonly int tableSize;

	/// <summary>Maximum number of bytes the cache should hold.</summary>
	private readonly long maxBytes;

	/// <summary>Used to reserve space for blocks.</summary>
	/// <remarks>The value for blockSize must be a power of 2.</remarks>
	private readonly int blockSize;

	private readonly ClockBlockCacheTable.Hash hash;

	/// <summary>Hash bucket directory; entries are chained below.</summary>
	private readonly AtomicReferenceArray<ClockBlockCacheTable.HashEntry> table;

	/// <summary>
	/// Locks to prevent concurrent loads for same (PackFile,position) block. The
	/// number of locks is <see cref="DfsBlockCacheConfig.ConcurrencyLevel"/> to
	/// cap the overall concurrent block loads.
	/// </summary>
	private readonly ReentrantLock[] loadLocks;

	/// <summary>
	/// A separate pool of locks per pack extension to prevent concurrent loads
	/// for same index or bitmap from PackFile.
	/// </summary>
	private readonly ReentrantLock[][] refLocks;

	/// <summary>Protects the clock and its related data.</summary>
	private readonly ReentrantLock clockLock;

	/// <summary>Current position of the clock.</summary>
	private DfsBlockCache.AnyRef clockHand;

	private readonly DfsBlockCacheStats dfsBlockCacheStats;

	/// <summary>
	/// A consumer of object reference lock wait time milliseconds. May be used
	/// to build a metric.
	/// </summary>
	private readonly Consumer<long?> refLockWaitTime;

	/// <summary>Consumer of loading and eviction events of indexes.</summary>
	private readonly DfsBlockCacheConfig.IIndexEventConsumer indexEventConsumer;

	/// <summary>Stores timestamps of the last eviction of indexes.</summary>
	private readonly Map<ClockBlockCacheTable.EvictKey, long?> indexEvictionMap = new ConcurrentHashMap<ClockBlockCacheTable.EvictKey, long?>();

	internal ClockBlockCacheTable(DfsBlockCacheConfig cfg) {
		this.tableSize = TableSize(cfg);
		if (tableSize < 1) {
			throw new System.ArgumentException(JGitText.Get().tSizeMustBeGreaterOrEqual1);
		}
		int concurrencyLevel = cfg.ConcurrencyLevel;
		this.maxBytes = cfg.BlockLimit;
		this.blockSize = cfg.BlockSize;
		int blockSizeShift = Integer.NumberOfTrailingZeros(blockSize);
		this.hash = new ClockBlockCacheTable.Hash(blockSizeShift);
		table = new AtomicReferenceArray<ClockBlockCacheTable.HashEntry>(tableSize);
		loadLocks = new ReentrantLock[concurrencyLevel];
		for (int i = 0; i < loadLocks.Length; i++) {
			loadLocks[i] = new ReentrantLock(true);
		}
		refLocks = Arrays.New<ReentrantLock>(PackExt.Values().Length, concurrencyLevel);
		for (int i = 0; i < PackExt.Values().Length; i++) {
			for (int j = 0; j < concurrencyLevel; ++j) {
				refLocks[i][j] = new ReentrantLock(true);
			}
		}
		clockLock = new ReentrantLock(true);
		string none = "";
		//$NON-NLS-1$
		clockHand = new DfsBlockCache.AnyRef(DfsStreamKey.Of(new DfsRepositoryDescription(none), none, null), -1, 0, null);
		clockHand.next = clockHand;
		this.name = cfg.Name;
		this.dfsBlockCacheStats = new DfsBlockCacheStats(this.name);
		this.refLockWaitTime = cfg.RefLockWaitTimeConsumer;
		this.indexEventConsumer = cfg.GetIndexEventConsumer();
	}

	public List<IDfsBlockCacheTable.IBlockCacheStats> GetBlockCacheStats() {
		return List.Of<IDfsBlockCacheTable.IBlockCacheStats>(dfsBlockCacheStats);
	}

	public string Name => name;

	public bool HasBlock0(DfsStreamKey key) {
		ClockBlockCacheTable.HashEntry e1 = table.Get(Slot(key, 0));
		DfsBlock v = Scan<DfsBlock>(e1, key, 0);
		return v != null && v.Contains(key, 0);
	}

	public DfsBlock GetOrLoad(BlockBasedFile file, long position, DfsReader ctx, DfsBlockCache.IReadableChannelSupplier fileChannel) {
		long requestedPosition = position;
		position = file.AlignToBlock(position);
		DfsStreamKey key = file.key;
		int slot = Slot(key, position);
		ClockBlockCacheTable.HashEntry e1 = table.Get(slot);
		DfsBlock v = Scan<DfsBlock>(e1, key, position);
		if (v != null && v.Contains(key, requestedPosition)) {
			ctx.stats.blockCacheHit++;
			dfsBlockCacheStats.IncrementHit(key);
			return v;
		}
		ReserveSpace(blockSize, key);
		ReentrantLock regionLock = LockFor(key, position);
		regionLock.Lock();
		try {
			ClockBlockCacheTable.HashEntry e2 = table.Get(slot);
			if (e2 != e1) {
				v = Scan<DfsBlock>(e2, key, position);
				if (v != null) {
					ctx.stats.blockCacheHit++;
					dfsBlockCacheStats.IncrementHit(key);
					CreditSpace(blockSize, key);
					return v;
				}
			}
			dfsBlockCacheStats.IncrementMiss(key);
			bool credit = true;
			try {
				v = file.ReadOneBlock(position, ctx, fileChannel.Get());
				credit = false;
			}
			finally {
				if (credit) {
					CreditSpace(blockSize, key);
				}
			}
			if (position != v.start) {
				// The file discovered its blockSize and adjusted.
				position = v.start;
				slot = Slot(key, position);
				e2 = table.Get(slot);
			}
			DfsBlockCache.Ref<DfsBlock> @ref = new DfsBlockCache.Ref<DfsBlock>(key, position, v.Size(), v);
			@ref.MarkHotter();
			for (; ; ) {
				ClockBlockCacheTable.HashEntry n = new ClockBlockCacheTable.HashEntry(ClockBlockCacheTable.HashEntry.Clean(e2), @ref);
				if (table.CompareAndSet(slot, e2, n)) {
					break;
				}
				e2 = table.Get(slot);
			}
			AddToClock(@ref, blockSize - v.Size());
		}
		finally {
			regionLock.Unlock();
		}
		// If the block size changed from the default, it is possible the
		// block
		// that was loaded is the wrong block for the requested position.
		if (v.Contains(file.key, requestedPosition)) {
			return v;
		}
		return GetOrLoad(file, requestedPosition, ctx, fileChannel);
	}

	public DfsBlockCache.Ref<T> GetOrLoadRef<T>(DfsStreamKey key, long position, DfsBlockCache.IRefLoader<T> loader) {
		long start = JavaSystem.NanoTime();
		int slot = Slot(key, position);
		ClockBlockCacheTable.HashEntry e1 = table.Get(slot);
		DfsBlockCache.Ref<T> @ref = ScanRef<T>(e1, key, position);
		if (@ref != null) {
			dfsBlockCacheStats.IncrementHit(key);
			ReportIndexRequested(@ref, true, start);
			return @ref;
		}
		ReentrantLock regionLock = LockForRef(key);
		long lockStart = JavaSystem.CurrentTimeMillis();
		regionLock.Lock();
		try {
			ClockBlockCacheTable.HashEntry e2 = table.Get(slot);
			if (e2 != e1) {
				@ref = ScanRef<T>(e2, key, position);
				if (@ref != null) {
					dfsBlockCacheStats.IncrementHit(key);
					ReportIndexRequested(@ref, true, start);
					return @ref;
				}
			}
			if (refLockWaitTime != null) {
				refLockWaitTime.Accept(Long.ValueOf(JavaSystem.CurrentTimeMillis() - lockStart));
			}
			dfsBlockCacheStats.IncrementMiss(key);
			@ref = loader.Load();
			@ref.MarkHotter();
			// Reserve after loading to get the size of the object
			ReserveSpace(@ref.size, key);
			for (; ; ) {
				ClockBlockCacheTable.HashEntry n = new ClockBlockCacheTable.HashEntry(ClockBlockCacheTable.HashEntry.Clean(e2), @ref);
				if (table.CompareAndSet(slot, e2, n)) {
					break;
				}
				e2 = table.Get(slot);
			}
			AddToClock(@ref, 0);
		}
		finally {
			regionLock.Unlock();
		}
		ReportIndexRequested(@ref, false, start);
		return @ref;
	}

	public void Put(DfsBlock v) {
		Put<DfsBlock>(v.stream, v.start, v.Size(), v);
	}

	public DfsBlockCache.Ref<T> Put<T>(DfsStreamKey key, long pos, long size, T v) {
		int slot = Slot(key, pos);
		ClockBlockCacheTable.HashEntry e1 = table.Get(slot);
		DfsBlockCache.Ref<T> @ref = ScanRef<T>(e1, key, pos);
		if (@ref != null) {
			return @ref;
		}
		ReserveSpace(size, key);
		ReentrantLock regionLock = LockFor(key, pos);
		regionLock.Lock();
		try {
			ClockBlockCacheTable.HashEntry e2 = table.Get(slot);
			if (e2 != e1) {
				@ref = ScanRef<T>(e2, key, pos);
				if (@ref != null) {
					CreditSpace(size, key);
					return @ref;
				}
			}
			@ref = new DfsBlockCache.Ref<T>(key, pos, size, v);
			@ref.MarkHotter();
			for (; ; ) {
				ClockBlockCacheTable.HashEntry n = new ClockBlockCacheTable.HashEntry(ClockBlockCacheTable.HashEntry.Clean(e2), @ref);
				if (table.CompareAndSet(slot, e2, n)) {
					break;
				}
				e2 = table.Get(slot);
			}
			AddToClock(@ref, 0);
		}
		finally {
			regionLock.Unlock();
		}
		return @ref;
	}

	public DfsBlockCache.Ref<T> PutRef<T>(DfsStreamKey key, long size, T v) {
		return Put<T>(key, 0, size, v);
	}

	public bool Contains(DfsStreamKey key, long position) {
		return Scan<object>(table.Get(Slot(key, position)), key, position) != null;
	}

	public T Get<T>(DfsStreamKey key, long position) {
		T val = (T)(object)Scan<object>(table.Get(Slot(key, position)), key, position);
		if (val == null) {
			dfsBlockCacheStats.IncrementMiss(key);
		}
		else {
			dfsBlockCacheStats.IncrementHit(key);
		}
		return val;
	}

	private int Slot(DfsStreamKey key, long position) {
		return (hash.DoHash(key.hash, position) >>> 1) % tableSize;
	}

	private void ReserveSpace(long reserve, DfsStreamKey key) {
		clockLock.Lock();
		try {
			long live = LongStream.Of(dfsBlockCacheStats.CurrentSize).Sum() + reserve;
			if (maxBytes < live) {
				DfsBlockCache.AnyRef prev = clockHand;
				DfsBlockCache.AnyRef hand = clockHand.next;
				do {
					if (hand.IsHot) {
						// Value was recently touched. Cache is still hot so
						// give it another chance, but cool it down a bit.
						hand.MarkColder();
						prev = hand;
						hand = hand.next;
						continue;
					}
					else if (prev == hand) {
						break;
					}
					// No recent access since last scan, kill
					// value and remove from clock.
					DfsBlockCache.AnyRef dead = hand;
					hand = hand.next;
					prev.next = hand;
					dead.next = null;
					dead.value = null;
					live -= dead.size;
					dfsBlockCacheStats.AddToLiveBytes(dead.key, -dead.size);
					dfsBlockCacheStats.IncrementEvict(dead.key);
					ReportIndexEvicted(dead);
				} while (maxBytes < live);
				clockHand = prev;
			}
			dfsBlockCacheStats.AddToLiveBytes(key, reserve);
		}
		finally {
			clockLock.Unlock();
		}
	}

	private void CreditSpace(long credit, DfsStreamKey key) {
		clockLock.Lock();
		try {
			dfsBlockCacheStats.AddToLiveBytes(key, -credit);
		}
		finally {
			clockLock.Unlock();
		}
	}

	private void AddToClock(DfsBlockCache.AnyRef @ref, long credit) {
		clockLock.Lock();
		try {
			if (credit != 0) {
				dfsBlockCacheStats.AddToLiveBytes(@ref.key, -credit);
			}
			DfsBlockCache.AnyRef ptr = clockHand;
			@ref.next = ptr.next;
			ptr.next = @ref;
			clockHand = @ref;
		}
		finally {
			clockLock.Unlock();
		}
	}

	private T Scan<T>(ClockBlockCacheTable.HashEntry n, DfsStreamKey key, long position) {
		DfsBlockCache.AnyRef r = ScanAnyRef(n, key, position);
		return r != null ? (T)(object)r.GetValue() : default;
	}

	private DfsBlockCache.Ref<T> ScanRef<T>(ClockBlockCacheTable.HashEntry n, DfsStreamKey key, long position) {
		return (DfsBlockCache.Ref<T>)(object)ScanAnyRef(n, key, position);
	}

	private DfsBlockCache.AnyRef ScanAnyRef(ClockBlockCacheTable.HashEntry n, DfsStreamKey key, long position) {
		for (; n != null; n = n.next) {
			DfsBlockCache.AnyRef r = n.@ref;
			if (r.position == position && r.key.Equals(key)) {
				return r.GetValue() != null ? r : null;
			}
		}
		return null;
	}

	private ReentrantLock LockFor(DfsStreamKey key, long position) {
		return loadLocks[(hash.DoHash(key.hash, position) >>> 1) % loadLocks.Length];
	}

	private ReentrantLock LockForRef(DfsStreamKey key) {
		int slot = (key.hash >>> 1) % refLocks[key.packExtPos].Length;
		return refLocks[key.packExtPos][slot];
	}

	private void ReportIndexRequested(DfsBlockCache.AnyRef @ref, bool cacheHit, long start) {
		if (indexEventConsumer == null || !IsIndexExtPos(@ref.key.packExtPos)) {
			return;
		}
		ClockBlockCacheTable.EvictKey evictKey = CreateEvictKey(@ref);
		long? prevEvictedTime = indexEvictionMap.Get(evictKey);
		long now = JavaSystem.NanoTime();
		long sinceLastEvictionNanos = prevEvictedTime == null ? 0L : now - prevEvictedTime.LongValue();
		indexEventConsumer.AcceptRequestedEvent(@ref.key.packExtPos, cacheHit, (now - start) / 1000L, @ref.size, Duration.OfNanos(sinceLastEvictionNanos));
	}

	private void ReportIndexEvicted(DfsBlockCache.AnyRef dead) {
		if (indexEventConsumer == null || !indexEventConsumer.ShouldReportEvictedEvent() || !IsIndexExtPos(dead.key.packExtPos)) {
			return;
		}
		ClockBlockCacheTable.EvictKey evictKey = CreateEvictKey(dead);
		long? prevEvictedTime = indexEvictionMap.Get(evictKey);
		long now = JavaSystem.NanoTime();
		long sinceLastEvictionNanos = prevEvictedTime == null ? 0L : now - prevEvictedTime.LongValue();
		indexEvictionMap.Put(evictKey, Long.ValueOf(now));
		indexEventConsumer.AcceptEvictedEvent(dead.key.packExtPos, dead.size, dead.TotalHitCount, Duration.OfNanos(sinceLastEvictionNanos));
	}

	internal sealed class HashEntry {
		/// <summary>Next entry in the hash table's chain list.</summary>
		internal readonly ClockBlockCacheTable.HashEntry next;

		/// <summary>The referenced object.</summary>
		internal readonly DfsBlockCache.AnyRef @ref;

		internal HashEntry(ClockBlockCacheTable.HashEntry n, DfsBlockCache.AnyRef r) {
			next = n;
			@ref = r;
		}

		internal static ClockBlockCacheTable.HashEntry Clean(ClockBlockCacheTable.HashEntry top) {
			while (top != null && top.@ref.next == null) {
				top = top.next;
			}
			if (top == null) {
				return null;
			}
			ClockBlockCacheTable.HashEntry n = Clean(top.next);
			return n == top.next ? top : new ClockBlockCacheTable.HashEntry(n, top.@ref);
		}
	}

	private ClockBlockCacheTable.EvictKey CreateEvictKey(DfsBlockCache.AnyRef @ref) {
		return new ClockBlockCacheTable.EvictKey(hash, @ref);
	}

	private static bool IsIndexExtPos(int packExtPos) {
		return packExtPos == PackExt.Index.Position || packExtPos == PackExt.ReverseIndex.Position || packExtPos == PackExt.BitmapIndex.Position;
	}

	private static int TableSize(DfsBlockCacheConfig cfg) {
		int wsz = cfg.BlockSize;
		long limit = cfg.BlockLimit;
		if (wsz <= 0) {
			throw new System.ArgumentException(JGitText.Get().invalidWindowSize);
		}
		if (limit < wsz) {
			throw new System.ArgumentException(JGitText.Get().windowSizeMustBeLesserThanLimit);
		}
		return (int)JavaMath.Min(5 * (limit / wsz) / 2, Integer.MAX_VALUE);
	}

	internal sealed class Hash {
		/// <summary>
		/// As <c>blockSize</c> is a power of 2, bits to shift for a /
		/// blockSize.
		/// </summary>
		internal readonly int blockSizeShift;

		internal Hash(int blockSizeShift) {
			this.blockSizeShift = blockSizeShift;
		}

		internal int DoHash(int packHash, long off) {
			return packHash + (int)(off >>> blockSizeShift);
		}
	}

	internal sealed class EvictKey {
		/// <summary>Provides the hash function to be used for this key's hashCode method.</summary>
		internal readonly ClockBlockCacheTable.Hash hash;

		internal readonly int keyHash;

		internal readonly int packExtPos;

		internal readonly long position;

		internal EvictKey(ClockBlockCacheTable.Hash hash, DfsBlockCache.AnyRef @ref) {
			this.hash = hash;
			keyHash = @ref.key.hash;
			packExtPos = @ref.key.packExtPos;
			position = @ref.position;
		}

		public override bool Equals(object @object) {
			if (@object is ClockBlockCacheTable.EvictKey) {
				ClockBlockCacheTable.EvictKey other = (ClockBlockCacheTable.EvictKey)@object;
				return keyHash == other.keyHash && packExtPos == other.packExtPos && position == other.position;
			}
			return false;
		}

		public override int GetHashCode() {
			return hash.DoHash(keyHash, position);
		}
	}
}
