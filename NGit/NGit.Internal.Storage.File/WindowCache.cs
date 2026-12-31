/*
 * Copyright (C) 2008, 2009 Google Inc.
 * Copyright (C) 2008, 2020 Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using IWindowCacheStats = NGit.Storage.File.IWindowCacheStats;
using JGitText = NGit.Internal.JGitText;
using WindowCacheConfig = NGit.Storage.File.WindowCacheConfig;

/// <summary>
/// Caches slices of a <see cref="Pack"/> in
/// memory for faster read access.
/// </summary>
/// <remarks>
/// <para>
/// The WindowCache serves as a Java based "buffer cache", loading segments of a
/// PackFile into the JVM heap prior to use. As JGit often wants to do reads of
/// only tiny slices of a file, the WindowCache tries to smooth out these tiny
/// reads into larger block-sized IO operations.
/// </para><para>
/// Whenever a cache miss occurs, <c>load(Pack, long)</c> is invoked by
/// exactly one thread for the given <c>(PackFile,position)</c> key tuple.
/// This is ensured by an array of locks, with the tuple hashed to a lock
/// instance.
/// </para><para>
/// During a miss, older entries are evicted from the cache so long as
/// <c>isFull()</c> returns true.
/// </para><para>
/// Its too expensive during object access to be 100% accurate with a least
/// recently used (LRU) algorithm. Strictly ordering every read is a lot of
/// overhead that typically doesn't yield a corresponding benefit to the
/// application.
/// </para><para>
/// This cache implements a loose LRU policy by randomly picking a window
/// comprised of roughly 10% of the cache, and evicting the oldest accessed entry
/// within that window.
/// </para><para>
/// Entities created by the cache are held under SoftReferences if option
/// <c>core.packedGitUseStrongRefs</c> is set to <c>false</c> in the git config
/// (this is the default) or by calling
/// <see cref="WindowCacheConfig.IsPackedGitUseStrongRefs"/>, permitting the
/// Java runtime's garbage collector to evict entries when heap memory gets low.
/// Most JREs implement a loose least recently used algorithm for this eviction.
/// When this option is set to <c>true</c> strong references are used which
/// means that Java gc cannot evict the WindowCache to reclaim memory. On the
/// other hand this provides more predictable performance since the cache isn't
/// flushed when used heap comes close to the maximum heap size.
/// </para><para>
/// The internal hash table does not expand at runtime, instead it is fixed in
/// size at cache creation time. The internal lock table used to gate load
/// invocations is also fixed in size.
/// </para><para>
/// The key tuple is passed through to methods as a pair of parameters rather
/// than as a single Object, thus reducing the transient memory allocations of
/// callers. It is more efficient to avoid the allocation, as we can't be 100%
/// sure that a JIT would be able to stack-allocate a key tuple.
/// </para><para>
/// This cache has an implementation rule such that:
/// </para><list type="bullet">
/// <item><description><c>load(Pack, long)</c> is invoked by at most one thread at a time
/// for a given <c>(PackFile,position)</c> tuple.</description></item>
/// <item><description>For every <c>load()</c> invocation there is exactly one
/// <c>createRef(Pack, long, ByteWindow)</c> invocation to wrap a
/// SoftReference or a StrongReference around the cached entity.</description></item>
/// <item><description>For every Reference created by <c>createRef()</c> there will be
/// exactly one call to <c>clear(PageRef)</c> to cleanup any resources associated
/// with the (now expired) cached entity.</description></item>
/// </list>
/// <para>
/// Therefore, it is safe to perform resource accounting increments during the
/// <c>load(Pack, long)</c> or
/// <c>createRef(Pack, long, ByteWindow)</c> methods, and matching
/// decrements during <c>clear(PageRef)</c>. Implementors may need to override
/// <c>createRef(Pack, long, ByteWindow)</c> in order to embed additional
/// accounting information into an implementation specific
/// <c>org.eclipse.jgit.internal.storage.file.WindowCache.PageRef</c> subclass, as
/// the cached entity may have already been evicted by the JRE's garbage
/// collector.
/// </para><para>
/// To maintain higher concurrency workloads, during eviction only one thread
/// performs the eviction work, while other threads can continue to insert new
/// objects in parallel. This means that the cache can be temporarily over limit,
/// especially if the nominated eviction thread is being starved relative to the
/// other threads.</para>
/// </remarks>
public class WindowCache {
	/// <summary>Record statistics for a cache</summary>
	[Sharpen.JavaName("StatsRecorder")]
	internal interface IStatsRecorder {
		/// <summary>Record cache hits. Called when cache returns a cached entry.</summary>
		/// <param name="count">number of cache hits to record</param>
		void RecordHits(int count);

		/// <summary>
		/// Record cache misses. Called when the cache returns an entry which had
		/// to be loaded.
		/// </summary>
		/// <param name="count">number of cache misses to record</param>
		void RecordMisses(int count);

		/// <summary>Record a successful load of a cache entry</summary>
		/// <param name="loadTimeNanos">time to load a cache entry</param>
		void RecordLoadSuccess(long loadTimeNanos);

		/// <summary>Record a failed load of a cache entry</summary>
		/// <param name="loadTimeNanos">time used trying to load a cache entry</param>
		void RecordLoadFailure(long loadTimeNanos);

		/// <summary>Record cache evictions due to the cache evictions strategy</summary>
		/// <param name="count">number of evictions to record</param>
		void RecordEvictions(int count);

		/// <summary>Record files opened by cache</summary>
		/// <param name="delta">delta of number of files opened by cache</param>
		void RecordOpenFiles(int delta);

		/// <summary>Record cached bytes</summary>
		/// <param name="pack">pack file the bytes are read from</param>
		/// <param name="delta">delta of cached bytes</param>
		void RecordOpenBytes(Pack pack, int delta);

		/// <summary>
		/// Returns a snapshot of this recorder's stats. Note that this may be an
		/// inconsistent view, as it may be interleaved with update operations.
		/// </summary>
		/// <value>a snapshot of this recorder's stats</value>
		IWindowCacheStats Stats { get; }
	}

	internal class StatsRecorderImpl : WindowCache.IStatsRecorder, IWindowCacheStats {
		internal readonly LongAdder hitCount;

		internal readonly LongAdder missCount;

		internal readonly LongAdder loadSuccessCount;

		internal readonly LongAdder loadFailureCount;

		internal readonly LongAdder totalLoadTime;

		internal readonly LongAdder evictionCount;

		internal readonly LongAdder openFileCount;

		internal readonly LongAdder openByteCount;

		internal readonly Map<string, LongAdder> openByteCountPerRepository;

		/// <summary>Constructs an instance with all counts initialized to zero.</summary>
		public StatsRecorderImpl() {
			hitCount = new LongAdder();
			missCount = new LongAdder();
			loadSuccessCount = new LongAdder();
			loadFailureCount = new LongAdder();
			totalLoadTime = new LongAdder();
			evictionCount = new LongAdder();
			openFileCount = new LongAdder();
			openByteCount = new LongAdder();
			openByteCountPerRepository = new ConcurrentHashMap<string, LongAdder>();
		}

		public virtual void RecordHits(int count) {
			hitCount.Add(count);
		}

		public virtual void RecordMisses(int count) {
			missCount.Add(count);
		}

		public virtual void RecordLoadSuccess(long loadTimeNanos) {
			loadSuccessCount.Increment();
			totalLoadTime.Add(loadTimeNanos);
		}

		public virtual void RecordLoadFailure(long loadTimeNanos) {
			loadFailureCount.Increment();
			totalLoadTime.Add(loadTimeNanos);
		}

		public virtual void RecordEvictions(int count) {
			evictionCount.Add(count);
		}

		public virtual void RecordOpenFiles(int delta) {
			openFileCount.Add(delta);
		}

		public virtual void RecordOpenBytes(Pack pack, int delta) {
			openByteCount.Add(delta);
			string repositoryId = RepositoryId(pack);
			LongAdder la = openByteCountPerRepository.ComputeIfAbsent(repositoryId, new FunctionLambda<string, LongAdder>((k) => new LongAdder()));
			la.Add(delta);
			if (delta < 0) {
				openByteCountPerRepository.ComputeIfPresent(repositoryId, new BiFunctionLambda<string, LongAdder, LongAdder>((k, v) => v.LongValue() == 0 ? null : v));
			}
		}

		internal static string RepositoryId(Pack pack) {
			// use repository's gitdir since Pack doesn't know its repository
			return pack.PackFile.GetParentFile().GetParentFile().GetParent();
		}

		public virtual IWindowCacheStats Stats => this;

		public virtual long HitCount => hitCount.Sum();

		public virtual long MissCount => missCount.Sum();

		public virtual long LoadSuccessCount => loadSuccessCount.Sum();

		public virtual long LoadFailureCount => loadFailureCount.Sum();

		public virtual long EvictionCount => evictionCount.Sum();

		public virtual long TotalLoadTime => totalLoadTime.Sum();

		public virtual long OpenFileCount => openFileCount.Sum();

		public virtual long OpenByteCount => openByteCount.Sum();

		public virtual void ResetCounters() {
			hitCount.Reset();
			missCount.Reset();
			loadSuccessCount.Reset();
			loadFailureCount.Reset();
			totalLoadTime.Reset();
			evictionCount.Reset();
		}

		public virtual Map<string, long?> GetOpenByteCountPerRepository() {
			return Collections.UnmodifiableMap<string, long?>(openByteCountPerRepository.EntrySet().Stream().Collect<Map<string, long?>, object>(Collectors.ToMap<Map.Entry<string, LongAdder>, string, long?>(new FunctionLambda<Map.Entry<string, LongAdder>, string>((a0_) => a0_.GetKey()), new FunctionLambda<Map.Entry<string, LongAdder>, long?>((e) => Long.ValueOf(e.GetValue().Sum())), new BinaryOperatorLambda<long?>((u, v) => v))));
		}
	}

	private static int Bits(int newSize) {
		if (newSize < 4096) {
			throw new System.ArgumentException(JGitText.Get().invalidWindowSize);
		}
		if (Integer.BitCount(newSize) != 1) {
			throw new System.ArgumentException(JGitText.Get().windowSizeMustBePowerOf2);
		}
		return Integer.NumberOfTrailingZeros(newSize);
	}

	private static readonly Random rng;

	private static volatile WindowCache cache;

	private static volatile int streamFileThreshold;

	/// <summary>Modify the configuration of the window cache.</summary>
	/// <param name="cfg">the new window cache configuration.</param>
	/// <exception cref="System.ArgumentException">
	/// the cache configuration contains one or more invalid
	///             settings, usually too low of a limit.
	/// </exception>
	/// <remarks>
	/// <para>
	/// The new configuration is applied immediately. If the new limits are
	/// smaller than what is currently cached, older entries will be purged
	/// as soon as possible to allow the cache to meet the new limit.</para><para>Deprecated. use <c>cfg.install()</c> to avoid internal reference.</para>
	/// </remarks>
	public static void Reconfigure(WindowCacheConfig cfg) {
		WindowCache nc = new WindowCache(cfg);
		WindowCache oc = cache;
		if (oc != null) {
			oc.RemoveAll();
		}
		cache = nc;
		streamFileThreshold = cfg.StreamFileThreshold;
		DeltaBaseCache.Reconfigure(cfg);
	}

	internal static int GetStreamFileThreshold() {
		return streamFileThreshold;
	}

	/// <summary>Get singleton instance</summary>
	/// <returns>the cached instance.</returns>
	public static WindowCache GetInstance() {
		return cache.PublishMBeanIfNeeded();
	}

	internal static ByteWindow Get(Pack pack, long offset) {
		WindowCache c = cache;
		ByteWindow r = c.GetOrLoad(pack, c.ToStart(offset));
		if (c != cache.PublishMBeanIfNeeded()) {
			// The cache was reconfigured while we were using the old one
			// to load this window. The window is still valid, but our
			// cache may think its still live. Ensure the window is removed
			// from the old cache so resources can be released.
			//
			c.RemoveAll();
		}
		return r;
	}

	internal static void Purge(Pack pack) {
		Purge(Collections.Singleton<Pack>(pack));
	}

	internal static void Purge(Set<Pack> packs) {
		cache.QueueRemoveAll(packs);
	}

	/// <summary>cleanup released and/or garbage collected windows.</summary>
	private readonly WindowCache.ICleanupQueue queue;

	/// <summary>Number of entries in <c>table</c>.</summary>
	private readonly int tableSize;

	/// <summary>Access clock for loose LRU.</summary>
	private readonly AtomicLong clock;

	/// <summary>Hash bucket directory; entries are chained below.</summary>
	private readonly AtomicReferenceArray<WindowCache.Entry> table;

	/// <summary>Locks to prevent concurrent loads for same (PackFile,position).</summary>
	private readonly WindowCache.Lock[] locks;

	/// <summary>Lock to elect the eviction thread after a load occurs.</summary>
	private readonly ReentrantLock evictLock;

	/// <summary>Number of <c>table</c> buckets to scan for an eviction window.</summary>
	private readonly int evictBatch;

	private readonly int maxFiles;

	private readonly long maxBytes;

	private readonly bool mmap;

	private readonly int windowSizeShift;

	private readonly int windowSize;

	private readonly WindowCache.IStatsRecorder statsRecorder;

	private readonly WindowCache.StatsRecorderImpl mbean;

	private readonly AtomicBoolean publishMBean = new AtomicBoolean();

	private readonly bool useStrongRefs;

	private readonly bool useStrongIndexRefs;

	/// <summary>Removers are purely CPU/mem bound (no I/O), so likely should not go above # CPUs</summary>
	private readonly int idealNumRemovers;

	/// <summary>
	/// Number of blocks to split the Pack removal into.
	///
	/// Consolidation is better with more blocks since it increases
	/// the wait before moving to the next set by allowing more work
	/// to accumulate in the next set. On the flip side, the more
	/// blocks, the more synchronization overhead increasing each
	/// removers latency.
	/// </summary>
	private readonly int numRemovalBlocks;

	private readonly int removalBlockSize;

	private Set<Pack> packsToRemove = new HashSet<Pack>();

	private Set<Pack> packsBeingRemoved;

	private int numRemovers;

	private int blockBeingRemoved;

	private WindowCache(WindowCacheConfig cfg) {
		tableSize = TableSize(cfg);
		int lockCount = LockCount(cfg);
		if (tableSize < 1) {
			throw new System.ArgumentException(JGitText.Get().tSizeMustBeGreaterOrEqual1);
		}
		if (lockCount < 1) {
			throw new System.ArgumentException(JGitText.Get().lockCountMustBeGreaterOrEqual1);
		}
		clock = new AtomicLong(1);
		table = new AtomicReferenceArray<WindowCache.Entry>(tableSize);
		locks = new WindowCache.Lock[lockCount];
		for (int i = 0; i < locks.Length; i++) {
			locks[i] = new WindowCache.Lock();
		}
		evictLock = new ReentrantLock();
		int eb = (int)(tableSize * .1);
		if (64 < eb) {
			eb = 64;
		}
		else if (eb < 4) {
			eb = 4;
		}
		if (tableSize < eb) {
			eb = tableSize;
		}
		evictBatch = eb;
		maxFiles = cfg.PackedGitOpenFiles;
		maxBytes = cfg.PackedGitLimit;
		mmap = cfg.IsPackedGitMMAP;
		windowSizeShift = Bits(cfg.PackedGitWindowSize);
		windowSize = 1 << windowSizeShift;
		useStrongRefs = cfg.IsPackedGitUseStrongRefs;
		useStrongIndexRefs = cfg.IsPackedIndexGitUseStrongRefs;
		queue = useStrongRefs ? new WindowCache.StrongCleanupQueue(this) : new WindowCache.SoftCleanupQueue(this);
		mbean = new WindowCache.StatsRecorderImpl();
		statsRecorder = mbean;
		publishMBean.Set(cfg.ExposeStatsViaJmx);
		/* Since each worker will only process up to one full set of blocks, at least 2
		 * workers are needed anytime there are queued removals to ensure that all the
		 * blocks will get processed. However, if workers are maxed out at only 2, then
		 * enough newer workers will never start in order to make it safe for older
		 * workers to quit early. At least 3 workers are needed to make older worker
		 * relief transitions possible.
		 */
		idealNumRemovers = JavaMath.Max(3, Runtime.GetRuntime().AvailableProcessors());
		int bs = 1024;
		if (tableSize < 2 * bs) {
			bs = tableSize / 2;
		}
		removalBlockSize = bs;
		numRemovalBlocks = (int)JavaMath.Ceil((double)tableSize / removalBlockSize);
		blockBeingRemoved = numRemovalBlocks - 1;
		if (maxFiles < 1) {
			throw new System.ArgumentException(JGitText.Get().openFilesMustBeAtLeast1);
		}
		if (maxBytes < windowSize) {
			throw new System.ArgumentException(JGitText.Get().windowSizeMustBeLesserThanLimit);
		}
	}

	private WindowCache PublishMBeanIfNeeded() {
		return this;
	}

	/// <summary>Get cache statistics</summary>
	/// <value>cache statistics for the WindowCache</value>
	public virtual IWindowCacheStats Stats => statsRecorder.Stats;

	/// <summary>Reset stats. Does not reset open bytes and open files stats.</summary>
	public virtual void ResetStats() {
		mbean.ResetCounters();
	}

	private int Hash(int packHash, long off) {
		return packHash + (int)(off >>> windowSizeShift);
	}

	private ByteWindow Load(Pack pack, long offset) {
		long startTime = JavaSystem.NanoTime();
		if (pack.BeginWindowCache()) {
			statsRecorder.RecordOpenFiles(1);
		}
		try {
			if (mmap) {
				return pack.Mmap(offset, windowSize);
			}
			ByteArrayWindow w = pack.Read(offset, windowSize);
			statsRecorder.RecordLoadSuccess(JavaSystem.NanoTime() - startTime);
			return w;
		}
		catch (System.IO.IOException e) {
			Close(pack);
			statsRecorder.RecordLoadFailure(JavaSystem.NanoTime() - startTime);
			throw e;
		}
		catch (System.Exception e) when (Sharpen.Throwables.IsRuntime(e)) {
			Close(pack);
			statsRecorder.RecordLoadFailure(JavaSystem.NanoTime() - startTime);
			throw e;
		}
		catch (System.Exception e) when (Sharpen.Throwables.IsError(e)) {
			Close(pack);
			statsRecorder.RecordLoadFailure(JavaSystem.NanoTime() - startTime);
			throw e;
		}
		finally {
			statsRecorder.RecordMisses(1);
		}
	}

	private WindowCache.IPageRef<ByteWindow> CreateRef(Pack p, long o, ByteWindow v) {
		WindowCache.IPageRef<ByteWindow> @ref = useStrongRefs ? new WindowCache.StrongRef(p, o, v, queue) : new WindowCache.SoftRef(p, o, v, (WindowCache.SoftCleanupQueue)queue);
		statsRecorder.RecordOpenBytes(@ref.Pack, @ref.Size);
		return @ref;
	}

	private void Clear(WindowCache.IPageRef<ByteWindow> @ref) {
		statsRecorder.RecordOpenBytes(@ref.Pack, -@ref.Size);
		statsRecorder.RecordEvictions(1);
		Close(@ref.Pack);
	}

	private void Close(Pack pack) {
		if (pack.EndWindowCache()) {
			statsRecorder.RecordOpenFiles(-1);
		}
	}

	private bool IsFull => maxFiles < mbean.OpenFileCount || maxBytes < mbean.OpenByteCount;

	private long ToStart(long offset) {
		return (offset >>> windowSizeShift) << windowSizeShift;
	}

	private static int TableSize(WindowCacheConfig cfg) {
		int wsz = cfg.PackedGitWindowSize;
		long limit = cfg.PackedGitLimit;
		if (wsz <= 0) {
			throw new System.ArgumentException(JGitText.Get().invalidWindowSize);
		}
		if (limit < wsz) {
			throw new System.ArgumentException(JGitText.Get().windowSizeMustBeLesserThanLimit);
		}
		return (int)JavaMath.Min(5 * (limit / wsz) / 2, 2000000000);
	}

	private static int LockCount(WindowCacheConfig cfg) {
		return JavaMath.Max(cfg.PackedGitOpenFiles, 32);
	}

	/// <summary>Lookup a cached object, creating and loading it if it doesn't exist.</summary>
	/// <param name="pack">the pack that "contains" the cached object.</param>
	/// <param name="position">offset within <c>pack</c> of the object.</param>
	/// <returns>the object reference.</returns>
	/// <exception cref="System.IO.IOException">
	/// the object reference was not in the cache and could not be
	///             obtained by <c>load(Pack, long)</c>.
	/// </exception>
	private ByteWindow GetOrLoad(Pack pack, long position) {
		int slot = Slot(pack, position);
		WindowCache.Entry e1 = table.Get(slot);
		ByteWindow v = Scan(e1, pack, position);
		if (v != null) {
			statsRecorder.RecordHits(1);
			return v;
		}
		lock (DoLock(pack, position)) {
			WindowCache.Entry e2 = table.Get(slot);
			if (e2 != e1) {
				v = Scan(e2, pack, position);
				if (v != null) {
					statsRecorder.RecordHits(1);
					return v;
				}
			}
			v = Load(pack, position);
			WindowCache.IPageRef<ByteWindow> @ref = CreateRef(pack, position, v);
			Hit<ByteWindow>(@ref);
			for (; ; ) {
				WindowCache.Entry n = new WindowCache.Entry(Clean(e2), @ref);
				if (table.CompareAndSet(slot, e2, n)) {
					break;
				}
				e2 = table.Get(slot);
			}
		}
		if (evictLock.TryLock()) {
			try {
				Gc();
				Evict();
			}
			finally {
				evictLock.Unlock();
			}
		}
		return v;
	}

	private ByteWindow Scan(WindowCache.Entry n, Pack pack, long position) {
		for (; n != null; n = n.next) {
			WindowCache.IPageRef<ByteWindow> r = n.@ref;
			if (r.Pack == pack && r.Position == position) {
				ByteWindow v = r.Get();
				if (v != null) {
					Hit<ByteWindow>(r);
					return v;
				}
				n.Kill();
				break;
			}
		}
		return null;
	}

	private void Hit<V>(WindowCache.IPageRef<V> r) {
		// We don't need to be 100% accurate here. Its sufficient that at least
		// one thread performs the increment. Any other concurrent access at
		// exactly the same time can simply use the same clock value.
		//
		// Consequently we attempt the set, but we don't try to recover should
		// it fail. This is why we don't use getAndIncrement() here.
		//
		long c = clock.Get();
		clock.CompareAndSet(c, c + 1);
		r.LastAccess = c;
	}

	private void Evict() {
		while (IsFull) {
			int ptr = rng.NextInt(tableSize);
			WindowCache.Entry old = null;
			int slot = 0;
			for (int b = evictBatch - 1; b >= 0; b--, ptr++) {
				if (tableSize <= ptr) {
					ptr = 0;
				}
				for (WindowCache.Entry e = table.Get(ptr); e != null; e = e.next) {
					if (e.dead) {
						continue;
					}
					if (old == null || e.@ref.LastAccess < old.@ref.LastAccess) {
						old = e;
						slot = ptr;
					}
				}
			}
			if (old != null) {
				old.Kill();
				Gc();
				WindowCache.Entry e1 = table.Get(slot);
				table.CompareAndSet(slot, e1, Clean(e1));
			}
		}
	}

	/// <summary>Clear every entry from the cache.</summary>
	/// <remarks>
	/// This is a last-ditch effort to clear out the cache, such as before it
	/// gets replaced by another cache that is configured differently. This
	/// method tries to force every cached entry through <c>clear(PageRef)</c> to
	/// ensure that resources are correctly accounted for and cleaned up by the
	/// subclass. A concurrent reader loading entries while this method is
	/// running may cause resource accounting failures.
	/// </remarks>
	private void RemoveAll() {
		for (int s = 0; s < tableSize; s++) {
			WindowCache.Entry e1;
			do {
				e1 = table.Get(s);
				for (WindowCache.Entry e = e1; e != null; e = e.next) {
					e.Kill();
				}
			} while (!table.CompareAndSet(s, e1, null));
		}
		Gc();
	}

	/// <summary>Asynchronously clear all entries related to files.</summary>
	/// <param name="packs">the files to purge all entries of</param>
	/// <remarks>
	/// <para>
	/// Typically this method is invoked during <see cref="Pack.Close"/>, or
	/// <see cref="Pack.Close"/>, when we know the packs are never going to be
	/// useful to us again (for example, they no longer exist on disk after gc).
	/// A concurrent reader loading an entry from these same packs may cause a
	/// pack to become stuck in the cache anyway.
	///
	/// Work on clearing files will be split up into blocks so that removing
	/// can be shared by more than one thread. This potential work sharing
	/// can provide 2 optimizations for removals:
	/// </para><list type="number">
	/// <item><description> It provides an opportunity for separate removal requests to be
	/// consolidated into one removal pass.</description></item>
	/// <item><description> It can reduce removing thread latencies by sharing the removal work
	/// with other removing threads which otherwise might not have any work to do
	/// due to their removal request being consolidated. This makes the system
	/// more efficient and can actually reduce latencies as system load increases
	/// due to pack removals!</description></item>
	/// </list>
	/// The optimizations above are all achieved without blockng threads to wait
	/// for other threads to complete (although naturally there are some
	/// synchronization points), and while ensuring that no threads do more work
	/// than if they were the only thread available to perform a removal.
	/// </remarks>
	private void QueueRemoveAll(Set<Pack> packs) {
		lock (this) {
			packsToRemove.AddAll(packs);
			if (numRemovers >= idealNumRemovers) {
				return;
			}
			numRemovers++;
		}
		for (int numRemoved = 0; RemoveNextBlock(numRemoved); numRemoved++) {
			// empty
		}
		lock (this) {
			if (numRemovers > 0) {
				numRemovers--;
			}
		}
	}

	/// <summary>Determine which block to remove next, if any, and do so.</summary>
	/// <param name="numRemoved">the number of already processed block removals by the current thread</param>
	/// <returns>whether more processing should be done by the current thread</returns>
	private bool RemoveNextBlock(int numRemoved) {
		Set<Pack> toRemove;
		int block;
		lock (this) {
			if (packsBeingRemoved == null || blockBeingRemoved >= numRemovalBlocks - 1) {
				if (packsToRemove.IsEmpty()) {
					return false;
				}
				blockBeingRemoved = 0;
				packsBeingRemoved = packsToRemove;
				packsToRemove = new HashSet<Pack>();
			}
			else {
				blockBeingRemoved++;
			}
			toRemove = packsBeingRemoved;
			block = blockBeingRemoved;
		}
		RemoveBlock(toRemove, block);
		numRemoved++;
		/* Ensure threads never work on more than a full set of blocks (the equivalent
		 * of removing one Pack) */
		bool isLast = numRemoved >= numRemovalBlocks;
		lock (this) {
			if (numRemovers >= idealNumRemovers) {
				isLast = true;
			}
		}
		return !isLast;
	}

	/// <summary>Remove a block of entries for a Set of files</summary>
	/// <param name="packs">the files to purge all entries of</param>
	/// <param name="block">the specific block to process removals for</param>
	private void RemoveBlock(Set<Pack> packs, int block) {
		int starting = block * removalBlockSize;
		for (int s = starting; s < starting + removalBlockSize && s < tableSize; s++) {
			WindowCache.Entry e1 = table.Get(s);
			bool hasDead = false;
			for (WindowCache.Entry e = e1; e != null; e = e.next) {
				if (packs.Contains(e.@ref.Pack)) {
					e.Kill();
					hasDead = true;
				}
				else if (e.dead) {
					hasDead = true;
				}
			}
			if (hasDead) {
				table.CompareAndSet(s, e1, Clean(e1));
			}
		}
		Gc();
	}

	private void Gc() {
		queue.Gc();
	}

	private int Slot(Pack pack, long position) {
		return (Hash(pack.hash, position) >>> 1) % tableSize;
	}

	private WindowCache.Lock DoLock(Pack pack, long position) {
		return locks[(Hash(pack.hash, position) >>> 1) % locks.Length];
	}

	private static WindowCache.Entry Clean(WindowCache.Entry top) {
		while (top != null && top.dead) {
			top.@ref.Kill();
			top = top.next;
		}
		if (top == null) {
			return null;
		}
		WindowCache.Entry n = Clean(top.next);
		return n == top.next ? top : new WindowCache.Entry(n, top.@ref);
	}

	internal virtual bool IsPackedIndexGitUseStrongRefs => useStrongIndexRefs;

	internal class Entry {
		/// <summary>Next entry in the hash table's chain list.</summary>
		internal readonly WindowCache.Entry next;

		/// <summary>The referenced object.</summary>
		internal readonly WindowCache.IPageRef<ByteWindow> @ref;

		/// <summary>Marked true when ref.get() returns null and the ref is dead.</summary>
		/// <remarks>
		/// A true here indicates that the ref is no longer accessible, and that
		/// we therefore need to eventually purge this Entry object out of the
		/// bucket's chain.
		/// </remarks>
		internal volatile bool dead;

		internal Entry(WindowCache.Entry n, WindowCache.IPageRef<ByteWindow> r) {
			next = n;
			@ref = r;
		}

		internal void Kill() {
			dead = true;
			@ref.Kill();
		}
	}

	[Sharpen.JavaName("PageRef")]
	internal interface IPageRef<out T> {
		/// <summary>
		/// Returns this reference object's referent. If this reference object
		/// has been cleared, either by the program or by the garbage collector,
		/// then this method returns <c>null</c>.
		/// </summary>
		/// <returns>
		/// The object to which this reference refers, or
		///         <c>null</c> if this reference object has been cleared
		/// </returns>
		T Get();

		/// <summary>Kill this ref</summary>
		/// <returns>
		/// <c>true</c> if this reference object was successfully
		///         killed; <c>false</c> if it was already killed
		/// </returns>
		bool Kill();

		/// <summary>
		/// Get the <see cref="global::NGit.Internal.Storage.File.Pack"/> the
		/// referenced cache page is allocated for
		/// </summary>
		/// <value>
		/// the <see cref="global::NGit.Internal.Storage.File.Pack"/> the
		///         referenced cache page is allocated for
		/// </value>
		global::NGit.Internal.Storage.File.Pack Pack { get; }

		/// <summary>
		/// Get the position of the referenced cache page in the
		/// <see cref="global::NGit.Internal.Storage.File.Pack"/>
		/// </summary>
		/// <value>
		/// the position of the referenced cache page in the
		///         <see cref="global::NGit.Internal.Storage.File.Pack"/>
		/// </value>
		long Position { get; }

		/// <summary>Get size of cache page</summary>
		/// <value>size of cache page</value>
		int Size { get; }

		/// <summary>Get pseudo time of last access to this cache page</summary>
		/// <value>pseudo time of last access to this cache page</value>
		long LastAccess { get; set; }

		/// <summary>Whether this is a strong reference.</summary>
		/// <value><c>true</c> if this is a strong reference</value>
		bool IsStrongRef { get; }
	}

	/// <summary>A soft reference wrapped around a cached object.</summary>
	internal class SoftRef : SoftReference<ByteWindow>, WindowCache.IPageRef<ByteWindow> {
		internal readonly global::NGit.Internal.Storage.File.Pack pack;

		internal readonly long position;

		internal readonly int size;

		internal long lastAccess;

		protected internal SoftRef(global::NGit.Internal.Storage.File.Pack pack, long position, ByteWindow v, WindowCache.SoftCleanupQueue queue) : base(v, queue) {
			this.pack = pack;
			this.position = position;
			this.size = v.Size();
		}

		public virtual global::NGit.Internal.Storage.File.Pack Pack => pack;

		public virtual long Position => position;

		public virtual int Size => size;

		public virtual long LastAccess {
			get {
				return lastAccess;
			}
			set {
				this.lastAccess = value;
			}
		}

		public virtual bool Kill() {
			return Enqueue();
		}

		public virtual bool IsStrongRef => false;
	}

	/// <summary>A strong reference wrapped around a cached object.</summary>
	internal class StrongRef : WindowCache.IPageRef<ByteWindow> {
		internal ByteWindow referent;

		internal readonly global::NGit.Internal.Storage.File.Pack pack;

		internal readonly long position;

		internal readonly int size;

		internal long lastAccess;

		internal WindowCache.ICleanupQueue queue;

		protected internal StrongRef(global::NGit.Internal.Storage.File.Pack pack, long position, ByteWindow v, WindowCache.ICleanupQueue queue) {
			this.pack = pack;
			this.position = position;
			this.referent = v;
			this.size = v.Size();
			this.queue = queue;
		}

		public virtual global::NGit.Internal.Storage.File.Pack Pack => pack;

		public virtual long Position => position;

		public virtual int Size => size;

		public virtual long LastAccess {
			get {
				return lastAccess;
			}
			set {
				this.lastAccess = value;
			}
		}

		public virtual ByteWindow Get() {
			return referent;
		}

		public virtual bool Kill() {
			if (referent == null) {
				return false;
			}
			referent = null;
			return queue.Enqueue(this);
		}

		public virtual bool IsStrongRef => true;
	}

	[Sharpen.JavaName("CleanupQueue")]
	internal interface ICleanupQueue {
		bool Enqueue(WindowCache.IPageRef<ByteWindow> r);

		void Gc();
	}

	internal class SoftCleanupQueue : ReferenceQueue<ByteWindow>, WindowCache.ICleanupQueue {
		internal readonly WindowCache wc;

		internal SoftCleanupQueue(WindowCache cache) {
			this.wc = cache;
		}

		public virtual bool Enqueue(WindowCache.IPageRef<ByteWindow> r) {
			// no need to explicitly add soft references which are enqueued by
			// the JVM
			return false;
		}

		public virtual void Gc() {
			WindowCache.SoftRef r;
			while ((r = (WindowCache.SoftRef)(object)Poll()) != null) {
				wc.Clear(r);
				int s = wc.Slot(r.Pack, r.Position);
				WindowCache.Entry e1 = wc.table.Get(s);
				for (WindowCache.Entry n = e1; n != null; n = n.next) {
					if ((object)n.@ref == (object)r) {
						n.dead = true;
						wc.table.CompareAndSet(s, e1, WindowCache.Clean(e1));
						break;
					}
				}
			}
		}
	}

	internal class StrongCleanupQueue : WindowCache.ICleanupQueue {
		internal readonly WindowCache wc;

		internal readonly ConcurrentLinkedQueue<WindowCache.IPageRef<ByteWindow>> queue = new ConcurrentLinkedQueue<WindowCache.IPageRef<ByteWindow>>();

		internal StrongCleanupQueue(WindowCache wc) {
			this.wc = wc;
		}

		public virtual bool Enqueue(WindowCache.IPageRef<ByteWindow> r) {
			if (queue.Contains(r)) {
				return false;
			}
			return queue.Add(r);
		}

		public virtual void Gc() {
			WindowCache.IPageRef<ByteWindow> r;
			while ((r = queue.Poll()) != null) {
				wc.Clear(r);
				int s = wc.Slot(r.Pack, r.Position);
				WindowCache.Entry e1 = wc.table.Get(s);
				for (WindowCache.Entry n = e1; n != null; n = n.next) {
					if (n.@ref == r) {
						n.dead = true;
						wc.table.CompareAndSet(s, e1, WindowCache.Clean(e1));
						break;
					}
				}
			}
		}
	}

	internal sealed class Lock {
	}

	static WindowCache() {
		rng = new Random();
		{
			Reconfigure(new WindowCacheConfig());
		}
	}
}
