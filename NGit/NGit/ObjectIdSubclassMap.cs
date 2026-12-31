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

/// <summary>
/// Fast, efficient map specifically for <see cref="ObjectId"/>
/// subclasses.
/// </summary>
/// <typeparam name="V">type of subclass of ObjectId that will be stored in the map.</typeparam>
/// <remarks>
/// <para>
/// This map provides an efficient translation from any ObjectId instance to a
/// cached subclass of ObjectId that has the same value.
/// </para><para>
/// If object instances are stored in only one map,
/// <see cref="ObjectIdOwnerMap{V}"/> is a more efficient
/// implementation.</para>
/// </remarks>
public class ObjectIdSubclassMap<V> : Iterable<V>, IObjectIdSet where V : ObjectId {
	internal int size;

	internal int grow;

	internal int mask;

	internal V[] table;

	/// <summary>Create an empty map.</summary>
	public ObjectIdSubclassMap() {
		InitTable(ObjectIdSubclassMap.InitialTableSize);
	}

	/// <summary>Remove all entries from this map.</summary>
	public virtual void Clear() {
		size = 0;
		InitTable(ObjectIdSubclassMap.InitialTableSize);
	}

	/// <summary>Lookup an existing mapping.</summary>
	/// <param name="toFind">the object identifier to find.</param>
	/// <returns>the instance mapped to toFind, or null if no mapping exists.</returns>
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

	/// <summary>Returns true if this map contains the specified object.</summary>
	public virtual bool Contains(AnyObjectId toFind) {
		return Get(toFind) != null;
	}

	/// <summary>Store an object for future lookup.</summary>
	/// <typeparam name="Q">type of values</typeparam>
	/// <param name="newValue">the object to store.</param>
	/// <remarks>
	/// An existing mapping for must not be in this map. Callers must
	/// first call <see cref="ObjectIdSubclassMap{V}.Get"/> to verify there is no current
	/// mapping prior to adding a new mapping, or use
	/// <see cref="ObjectIdSubclassMap{V}.AddIfAbsent"/>.
	/// </remarks>
	public virtual void Add<Q>(Q newValue) where Q : V {
		if (++size == grow) {
			Grow();
		}
		Insert(newValue);
	}

	/// <summary>Store an object for future lookup.</summary>
	/// <typeparam name="Q">type of values</typeparam>
	/// <param name="newValue">the object to store.</param>
	/// <returns>
	/// <c>newValue</c> if stored, or the prior value already stored and
	///         that would have been returned had the caller used
	///         <c>get(newValue)</c> first.
	/// </returns>
	/// <remarks>
	/// Stores <c>newValue</c>, but only if there is not already an object for
	/// the same object name. Callers can tell if the value is new by checking
	/// the return value with reference equality:
	///
	/// <code>
	/// V obj = ...;
	/// boolean wasNew = map.addIfAbsent(obj) == obj;
	/// </code>
	/// </remarks>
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

	/// <summary>Get number of objects in map</summary>
	/// <returns>number of objects in map</returns>
	public virtual int Size() {
		return size;
	}

	/// <summary>Whether <see cref="ObjectIdSubclassMap{V}.Size"/> is 0.</summary>
	/// <value>true if <see cref="ObjectIdSubclassMap{V}.Size"/> is 0.</value>
	public virtual bool IsEmpty => size == 0;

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
	[Sharpen.JavaName("INITIAL_TABLE_SIZE")] internal const int InitialTableSize = 2048;
}
