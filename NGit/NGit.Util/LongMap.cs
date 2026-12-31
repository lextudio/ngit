/*
 * Copyright (C) 2009, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;

/// <summary>Simple Map&lt;long, Object&gt;.</summary>
/// <typeparam name="V">type of the value instance.</typeparam>
public class LongMap<V> {
	internal LongMap.Node<V>[] table;

	/// <summary>Number of entries currently in the map.</summary>
	internal int size;

	/// <summary>Next <c>size</c> to trigger a <c>grow()</c>.</summary>
	internal int growAt;

	/// <summary>Initialize an empty LongMap.</summary>
	public LongMap() {
		table = LongMap.CreateArray<V>(64);
		growAt = (int)(table.Length * LongMap.LoadFactor);
	}

	/// <summary>Whether <c>key</c> is present in the map.</summary>
	/// <param name="key">the key to find.</param>
	/// <returns><c>true</c> if <c>key</c> is present in the map.</returns>
	public virtual bool ContainsKey(long key) {
		return Get(key) != null;
	}

	/// <summary>Get value for this <c>key</c></summary>
	/// <param name="key">the key to find.</param>
	/// <returns>stored value for this key, or <c>null</c>.</returns>
	public virtual V Get(long key) {
		for (LongMap.Node<V> n = table[Index(key)]; n != null; n = n.next) {
			if (n.key == key) {
				return n.value;
			}
		}
		return default;
	}

	/// <summary>Remove an entry from the map</summary>
	/// <param name="key">key to remove from the map.</param>
	/// <returns>old value of the key, or <c>null</c>.</returns>
	public virtual V Remove(long key) {
		LongMap.Node<V> n = table[Index(key)];
		LongMap.Node<V> prior = null;
		while (n != null) {
			if (n.key == key) {
				if (prior == null) {
					table[Index(key)] = n.next;
				}
				else {
					prior.next = n.next;
				}
				size--;
				return n.value;
			}
			prior = n;
			n = n.next;
		}
		return default;
	}

	/// <summary>Put a new entry into the map</summary>
	/// <param name="key">key to store <c>value</c> under.</param>
	/// <param name="value">new value.</param>
	/// <returns>prior value, or null.</returns>
	public virtual V Put(long key, V value) {
		for (LongMap.Node<V> n = table[Index(key)]; n != null; n = n.next) {
			if (n.key == key) {
				V o = n.value;
				n.value = value;
				return o;
			}
		}
		if (++size == growAt) {
			Grow();
		}
		Insert(new LongMap.Node<V>(key, value));
		return default;
	}

	internal void Insert(LongMap.Node<V> n) {
		int idx = Index(n.key);
		n.next = table[idx];
		table[idx] = n;
	}

	internal void Grow() {
		LongMap.Node<V>[] oldTable = table;
		int oldSize = table.Length;
		table = LongMap.CreateArray<V>(oldSize << 1);
		growAt = (int)(table.Length * LongMap.LoadFactor);
		for (int i = 0; i < oldSize; i++) {
			LongMap.Node<V> e = oldTable[i];
			while (e != null) {
				LongMap.Node<V> n = e.next;
				Insert(e);
				e = n;
			}
		}
	}

	internal int Index(long key) {
		int h = ((int)key) >>> 1;
		h ^= (h >>> 20) ^ (h >>> 12);
		return h & (table.Length - 1);
	}
}

public static class LongMap {
	[Sharpen.JavaName("LOAD_FACTOR")] internal const float LoadFactor = 0.75f;

	internal static LongMap.Node<V>[] CreateArray<V>(int sz) {
		return new LongMap.Node<V>[sz];
	}

	internal class Node<V> {
		internal readonly long key;

		internal V value;

		internal LongMap.Node<V> next;

		internal Node(long k, V v) {
			key = k;
			value = v;
		}
	}
}
