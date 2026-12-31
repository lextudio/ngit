/*
 * Copyright (C) 2019, Marc Strapetz <marc.strapetz@syntevo.com>
 * Copyright (C) 2019, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>
/// Simple limited size cache based on ConcurrentHashMap purging entries in LRU
/// order when reaching size limit
/// </summary>
/// <typeparam name="K">the type of keys maintained by this cache</typeparam>
/// <typeparam name="V">the type of mapped values</typeparam>
public class SimpleLruCache<K, V> {
	internal Lock @lock = new ReentrantLock();

	internal Map<K, SimpleLruCache.Entry<K, V>> map = new ConcurrentHashMap<K, SimpleLruCache.Entry<K, V>>();

	internal volatile int maximumSize;

	internal int purgeSize;

	// pseudo clock to implement LRU order of access to entries
	internal long time = 0L;

	/// <summary>Create a new cache</summary>
	/// <param name="maxSize">
	/// maximum size of the cache, to reduce need for synchronization
	///            this is not a hard limit. The real size of the cache could be
	///            slightly above this maximum if multiple threads put new values
	///            concurrently
	/// </param>
	/// <param name="purgeFactor">
	/// when the size of the map reaches maxSize the oldest entries
	///            will be purged to free up some space for new entries,
	///            <c>purgeFactor</c> is the fraction of <c>maxSize</c> to
	///            purge when this happens
	/// </param>
	public SimpleLruCache(int maxSize, float purgeFactor) {
		SimpleLruCache.CheckPurgeFactor(purgeFactor);
		this.maximumSize = maxSize;
		this.purgeSize = SimpleLruCache.PurgeSize(maxSize, purgeFactor);
	}

	/// <summary>
	/// Returns the value to which the specified key is mapped, or <c>null</c>
	/// if this map contains no mapping for the key.
	/// </summary>
	/// <param name="key">the key</param>
	/// <exception cref="System.NullReferenceException">if the specified key is null</exception>
	/// <returns>value mapped for this key, or <c>null</c> if no value is mapped</returns>
	/// <remarks>
	/// More formally, if this cache contains a mapping from a key <c>k</c> to a
	/// value <c>v</c> such that <c>key.equals(k)</c>, then this method returns
	/// <c>v</c>; otherwise it returns <c>null</c>. (There can be at most one
	/// such mapping.)
	/// </remarks>
	public virtual V Get(object key) {
		SimpleLruCache.Entry<K, V> entry = map.Get(key);
		if (entry != null) {
			entry.lastAccessed = Tick();
			return entry.value;
		}
		return default;
	}

	/// <summary>
	/// Maps the specified key to the specified value in this cache. Neither the
	/// key nor the value can be null.
	/// </summary>
	/// <param name="key">key with which the specified value is to be associated</param>
	/// <param name="value">value to be associated with the specified key</param>
	/// <returns>
	/// the previous value associated with <c>key</c>, or <c>null</c>
	///         if there was no mapping for <c>key</c>
	/// </returns>
	/// <exception cref="System.NullReferenceException">if the specified key or value is null</exception>
	/// <remarks>
	/// The value can be retrieved by calling the <c>get</c> method with a key
	/// that is equal to the original key.
	/// </remarks>
	public virtual V Put(K key, V value) {
		map.Put(key, new SimpleLruCache.Entry<K, V>(key, value, Tick()));
		if (map.Size() > maximumSize) {
			Purge();
		}
		return value;
	}

	internal long Tick() {
		return ++time;
	}

	/// <summary>Returns the current size of this cache</summary>
	/// <returns>the number of key-value mappings in this cache</returns>
	public virtual int Size() {
		return map.Size();
	}

	/// <summary>
	/// Reconfigures the cache. If <c>maxSize</c> is reduced some entries will
	/// be purged.
	/// </summary>
	/// <param name="maxSize">maximum size of the cache</param>
	/// <param name="purgeFactor">
	/// when the size of the map reaches maxSize the oldest entries
	///            will be purged to free up some space for new entries,
	///            <c>purgeFactor</c> is the fraction of <c>maxSize</c> to
	///            purge when this happens
	/// </param>
	public virtual void Configure(int maxSize, float purgeFactor) {
		@lock.Lock();
		try {
			SimpleLruCache.CheckPurgeFactor(purgeFactor);
			this.maximumSize = maxSize;
			this.purgeSize = SimpleLruCache.PurgeSize(maxSize, purgeFactor);
			if (map.Size() >= maximumSize) {
				Purge();
			}
		}
		finally {
			@lock.Unlock();
		}
	}

	internal void Purge() {
		// don't try to compete if another thread already has the lock
		if (@lock.TryLock()) {
			try {
				List<SimpleLruCache.Entry<K, V>> entriesToPurge = new ArrayList<SimpleLruCache.Entry<K, V>>(map.Values());
				// copy access times to avoid other threads interfere with
				// sorting
				foreach (SimpleLruCache.Entry<K, V> e in entriesToPurge) {
					e.CopyAccessTime();
				}
				Collections.Sort<SimpleLruCache.Entry<K, V>>(entriesToPurge, Comparator.ComparingLong<SimpleLruCache.Entry<K, V>>(new ToLongFunctionLambda<SimpleLruCache.Entry<K, V>>((o) => -o.lastAccessedSorting)));
				for (int index = purgeSize; index < entriesToPurge.Size(); index++) {
					map.Remove(entriesToPurge.Get(index).key);
				}
			}
			finally {
				@lock.Unlock();
			}
		}
	}
}

public static class SimpleLruCache {
	internal class Entry<K, V> {
		internal readonly K key;

		internal readonly V value;

		// pseudo clock timestamp of the last access to this entry
		internal long lastAccessed;

		internal long lastAccessedSorting;

		internal Entry(K key, V value, long lastAccessed) {
			this.key = key;
			this.value = value;
			this.lastAccessed = lastAccessed;
		}

		internal virtual void CopyAccessTime() {
			lastAccessedSorting = lastAccessed;
		}

		public override string ToString() {
			return "Entry [lastAccessed=" + lastAccessed + ", key=" + key + ", value=" + value + "]";
		}
	}

	internal static void CheckPurgeFactor(float purgeFactor) {
		if (purgeFactor <= 0 || purgeFactor >= 1) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidPurgeFactor, Float.ValueOf(purgeFactor)));
		}
	}

	internal static int PurgeSize(int maxSize, float purgeFactor) {
		return (int)((1 - purgeFactor) * maxSize);
	}
}
