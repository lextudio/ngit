/*
 * Copyright (C) 2018, Konrad Windszus <konrad_w@gmx.de> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;

/// <summary>
/// Map with only up to n entries. If a new entry is added so that the map
/// contains more than those n entries the least-recently used entry is removed
/// from the map.
/// </summary>
/// <typeparam name="K">the type of keys maintained by this map</typeparam>
/// <typeparam name="V">the type of mapped values</typeparam>
public class LRUMap<K, V> : LinkedHashMap<K, V> {
	internal readonly int limit;

	/// <summary>
	/// Constructs an empty map which may contain at most the given amount of
	/// entries.
	/// </summary>
	/// <param name="initialCapacity">the initial capacity</param>
	/// <param name="limit">the number of entries the map should have at most</param>
	public LRUMap(int initialCapacity, int limit) : base(initialCapacity, 0.75f, true) {
		this.limit = limit;
	}

	protected override bool RemoveEldestEntry(Map.Entry<K, V> eldest) {
		return Size() > limit;
	}
}
