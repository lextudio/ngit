/*
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/*
 * Fast, efficient map specifically for {@link org.eclipse.jgit.lib.ObjectId}
 * subclasses.
 * <p>
 * This map provides an efficient translation from any ObjectId instance to a
 * cached subclass of ObjectId that has the same value.
 * <p>
 * If object instances are stored in only one map,
 * {@link org.eclipse.jgit.lib.ObjectIdOwnerMap} is a more efficient
 * implementation.
 *
 * @param <V>
 *            type of subclass of ObjectId that will be stored in the map.
 */
public class ObjectIdSubclassMap<V> : Iterable<V>, ObjectIdSet where V : ObjectId {
	internal int size;

	internal int grow;

	internal int mask;

	internal V[] table;

	/*
	 * Create an empty map.
	 */
	public ObjectIdSubclassMap() {
		InitTable(ObjectIdSubclassMap.INITIAL_TABLE_SIZE);
	}

	/*
	 * Remove all entries from this map.
	 */
	public virtual void Clear() {
		size = 0;
		InitTable(ObjectIdSubclassMap.INITIAL_TABLE_SIZE);
	}

	/*
	 * Lookup an existing mapping.
	 *
	 * @param toFind
	 *            the object identifier to find.
	 * @return the instance mapped to toFind, or null if no mapping exists.
	 */
	public virtual V Get(AnyObjectId toFind) {
		int msk = mask;
		int i = toFind.w1 & msk;
		V[] tbl = table;
		V obj;
		while ((obj = tbl[i]) != null) {
			if (AnyObjectId.IsEqual(obj, toFind)) {
				return obj;
			}
			i = (i + 1) & msk;
		}
		return default;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Returns true if this map contains the specified object.
	 */
	public virtual bool Contains(AnyObjectId toFind) {
		return Get(toFind) != null;
	}

	/*
	 * Store an object for future lookup.
	 * <p>
	 * An existing mapping for <b>must not</b> be in this map. Callers must
	 * first call {@link #get(AnyObjectId)} to verify there is no current
	 * mapping prior to adding a new mapping, or use
	 * {@link #addIfAbsent(ObjectId)}.
	 *
	 * @param <Q>
	 *            type of values
	 * @param newValue
	 *            the object to store.
	 */
	public virtual void Add<Q>(Q newValue) where Q : V {
		if (++size == grow) {
			Grow();
		}
		Insert(newValue);
	}

	/*
	 * Store an object for future lookup.
	 * <p>
	 * Stores {@code newValue}, but only if there is not already an object for
	 * the same object name. Callers can tell if the value is new by checking
	 * the return value with reference equality:
	 *
	 * <pre>
	 * V obj = ...;
	 * boolean wasNew = map.addIfAbsent(obj) == obj;
	 * </pre>
	 *
	 * @param <Q>
	 *            type of values
	 * @param newValue
	 *            the object to store.
	 * @return {@code newValue} if stored, or the prior value already stored and
	 *         that would have been returned had the caller used
	 *         {@code get(newValue)} first.
	 */
	public virtual V AddIfAbsent<Q>(Q newValue) where Q : V {
		int msk = mask;
		int i = newValue.w1 & msk;
		V[] tbl = table;
		V obj;
		while ((obj = tbl[i]) != null) {
			if (AnyObjectId.IsEqual(obj, newValue)) {
				return obj;
			}
			i = (i + 1) & msk;
		}
		if (++size == grow) {
			Grow();
			Insert(newValue);
		}
		else {
			tbl[i] = newValue;
		}
		return newValue;
	}

	/*
	 * Get number of objects in map
	 *
	 * @return number of objects in map
	 */
	public virtual int Size() {
		return size;
	}

	/*
	 * Whether {@link #size()} is 0.
	 *
	 * @return true if {@link #size()} is 0.
	 */
	public virtual bool IsEmpty() {
		return size == 0;
	}

	internal sealed class Iterator_1 : global::Sharpen.Iterator<V> {
		internal Iterator_1(ObjectIdSubclassMap<V> outer_) {
			this.outer_ = outer_;
		}

		internal int found;

		internal int i;

		public bool HasNext() {
			return found < outer_.size;
		}

		public V Next() {
			while (i < outer_.table.Length) {
				V v = outer_.table[i++];
				if (v != null) {
					found++;
					return v;
				}
			}
			throw new NoSuchElementException();
		}

		public void Remove() {
			throw new System.NotSupportedException();
		}

		internal readonly ObjectIdSubclassMap<V> outer_;
	}

	public virtual global::Sharpen.Iterator<V> Iterator() {
		return new Iterator_1(this);
	}

	internal void Insert(V newValue) {
		int msk = mask;
		int j = newValue.w1 & msk;
		V[] tbl = table;
		while (tbl[j] != null) {
			j = (j + 1) & msk;
		}
		tbl[j] = newValue;
	}

	internal void Grow() {
		V[] oldTable = table;
		int oldSize = table.Length;
		InitTable(oldSize << 1);
		for (int i = 0; i < oldSize; i++) {
			V obj = oldTable[i];
			if (obj != null) {
				Insert(obj);
			}
		}
	}

	internal void InitTable(int sz) {
		grow = sz >> 1;
		mask = sz - 1;
		table = CreateArray(sz);
	}

	internal V[] CreateArray(int sz) {
		return new V[sz];
	}
}

public static class ObjectIdSubclassMap {
	internal const int INITIAL_TABLE_SIZE = 2048;
}
