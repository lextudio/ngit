/*
 * Copyright (C) 2011, Google Inc. and others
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
/// Fast, efficient map for <see cref="ObjectId"/> subclasses in
/// only one map.
/// </summary>
/// <typeparam name="V">type of subclass of ObjectId that will be stored in the map.</typeparam>
/// <remarks>
/// <para>
/// To use this map type, applications must have their entry value type extend
/// from <see cref="ObjectIdOwnerMap.Entry"/>, which itself
/// extends from ObjectId.
/// </para><para>
/// Object instances may only be stored in ONE ObjectIdOwnerMap. This
/// restriction exists because the map stores internal map state within each
/// object instance. If an instance is be placed in another ObjectIdOwnerMap it
/// could corrupt one or both map's internal state.
/// </para><para>
/// If an object instance must be in more than one map, applications may use
/// ObjectIdOwnerMap for one of the maps, and
/// <see cref="ObjectIdSubclassMap{V}"/> for the other map(s). It is
/// encouraged to use ObjectIdOwnerMap for the map that is accessed most often,
/// as this implementation runs faster than the more general ObjectIdSubclassMap
/// implementation.</para>
/// </remarks>
public class ObjectIdOwnerMap<V> : Iterable<V>, IObjectIdSet where V : ObjectIdOwnerMap.Entry {
	/// <summary>Top level directory of the segments.</summary>
	/// <remarks>
	/// The low <c>bits</c> of the SHA-1 are used to select the segment from
	/// this directory. Each segment is constant sized at 2^SEGMENT_BITS.
	/// </remarks>
	internal V[][] directory;

	/// <summary>Total number of objects in this map.</summary>
	internal int size;

	/// <summary>The map doubles in capacity when <c>size</c> reaches this target.</summary>
	internal int grow;

	/// <summary>Number of low bits used to form the index into <c>directory</c>.</summary>
	internal int bits;

	/// <summary>Low bit mask to index into <c>directory</c>, <c>2^bits-1</c>.</summary>
	internal int mask;

	/// <summary>Create an empty map.</summary>
	public ObjectIdOwnerMap() {
		bits = 0;
		mask = 0;
		grow = ObjectIdOwnerMap.ComputeGrowAt(bits);
		directory = new V[ObjectIdOwnerMap.InitialDirectory][];
		directory[0] = NewSegment();
	}

	/// <summary>Remove all entries from this map.</summary>
	public virtual void Clear() {
		size = 0;
		foreach (V[] tbl in directory) {
			if (tbl == null) {
				break;
			}
			Arrays.Fill(tbl, default);
		}
	}

	/// <summary>Lookup an existing mapping.</summary>
	/// <param name="toFind">the object identifier to find.</param>
	/// <returns>the instance mapped to toFind, or null if no mapping exists.</returns>
	public virtual V Get(AnyObjectId toFind) {
		if (toFind == null) {
			return default;
		}
		int h = toFind.w1;
		V obj = directory[h & mask][h >>> ObjectIdOwnerMap.SegmentShift];
		for (; obj != null; obj = (V)(object)obj.next) {
			if (ObjectIdOwnerMap.Equals(obj, toFind)) {
				return obj;
			}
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
	/// first call <see cref="ObjectIdOwnerMap{V}.Get"/> to verify there is no current
	/// mapping prior to adding a new mapping, or use
	/// <see cref="ObjectIdOwnerMap{V}.AddIfAbsent"/>.
	/// </remarks>
	public virtual void Add<Q>(Q newValue) where Q : V {
		if (++size == grow) {
			Grow();
		}
		int h = newValue.w1;
		V[] table = directory[h & mask];
		h >>>= ObjectIdOwnerMap.SegmentShift;
		newValue.next = table[h];
		table[h] = newValue;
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
		int h = newValue.w1;
		V[] table = directory[h & mask];
		h >>>= ObjectIdOwnerMap.SegmentShift;
		for (V obj = table[h]; obj != null; obj = (V)(object)obj.next) {
			if (ObjectIdOwnerMap.Equals(obj, newValue)) {
				return obj;
			}
		}
		newValue.next = table[h];
		table[h] = newValue;
		if (++size == grow) {
			Grow();
		}
		return newValue;
	}

	/// <summary>Get number of objects in this map.</summary>
	/// <returns>number of objects in this map.</returns>
	public virtual int Size() {
		return size;
	}

	/// <summary>Whether this map is empty</summary>
	/// <value>true if <see cref="ObjectIdOwnerMap{V}.Size"/> is 0.</value>
	public virtual bool IsEmpty => size == 0;

	internal sealed class Iterator_1 : global::Sharpen.Iterator<V> {
		internal Iterator_1(ObjectIdOwnerMap<V> outer_) {
			this.outer_ = outer_;
		}

		internal int found;

		internal int dirIdx;

		internal int tblIdx;

		internal V next;

		public bool HasNext() {
			return found < outer_.size;
		}

		public V Next() {
			if (next != null) {
				return Found(next);
			}
			for (; ; ) {
				V[] table = outer_.directory[dirIdx];
				if (tblIdx == table.Length) {
					if (++dirIdx >= (1 << outer_.bits)) {
						throw new NoSuchElementException();
					}
					table = outer_.directory[dirIdx];
					tblIdx = 0;
				}
				while (tblIdx < table.Length) {
					V v = table[tblIdx++];
					if (v != null) {
						return Found(v);
					}
				}
			}
		}

		internal V Found(V v) {
			found++;
			next = (V)(object)v.next;
			return v;
		}

		public void Remove() {
			throw new System.NotSupportedException();
		}

		internal readonly ObjectIdOwnerMap<V> outer_;
	}

	public virtual global::Sharpen.Iterator<V> Iterator() {
		return new Iterator_1(this);
	}

	internal void Grow() {
		int oldDirLen = 1 << bits;
		int s = 1 << bits;
		bits++;
		mask = (1 << bits) - 1;
		grow = ObjectIdOwnerMap.ComputeGrowAt(bits);
		// Quadruple the directory if it needs to expand. Expanding the
		// directory is expensive because it generates garbage, so try
		// to avoid doing it often.
		//
		int newDirLen = 1 << bits;
		if (directory.Length < newDirLen) {
			V[][] newDir = new V[newDirLen << 1][];
			JavaSystem.Arraycopy(directory, 0, newDir, 0, oldDirLen);
			directory = newDir;
		}
		// For every bucket of every old segment, split the chain between
		// the old segment and the new segment's corresponding bucket. To
		// select between them use the lowest bit that was just added into
		// the mask above. This causes the table to double in capacity.
		//
		for (int dirIdx = 0; dirIdx < oldDirLen; dirIdx++) {
			V[] oldTable = directory[dirIdx];
			V[] newTable = NewSegment();
			for (int i = 0; i < oldTable.Length; i++) {
				V chain0 = default;
				V chain1 = default;
				V next;
				for (V obj = oldTable[i]; obj != null; obj = next) {
					next = (V)(object)obj.next;
					if ((obj.w1 & s) == 0) {
						obj.next = chain0;
						chain0 = obj;
					}
					else {
						obj.next = chain1;
						chain1 = obj;
					}
				}
				oldTable[i] = chain0;
				newTable[i] = chain1;
			}
			directory[oldDirLen + dirIdx] = newTable;
		}
	}

	internal V[] NewSegment() {
		return new V[1 << ObjectIdOwnerMap.SegmentBits];
	}
}

public static class ObjectIdOwnerMap {
	/// <summary>Size of the initial directory, will grow as necessary.</summary>
	[Sharpen.JavaName("INITIAL_DIRECTORY")] internal const int InitialDirectory = 1024;

	/// <summary>Number of bits in a segment's index. Segments are 2^11 in size.</summary>
	[Sharpen.JavaName("SEGMENT_BITS")] internal const int SegmentBits = 11;

	[Sharpen.JavaName("SEGMENT_SHIFT")] internal const int SegmentShift = 32 - ObjectIdOwnerMap.SegmentBits;

	internal static int ComputeGrowAt(int bits) {
		return 1 << (bits + ObjectIdOwnerMap.SegmentBits);
	}

	internal static bool Equals(AnyObjectId firstObjectId, AnyObjectId secondObjectId) {
		return firstObjectId.w2 == secondObjectId.w2 && firstObjectId.w3 == secondObjectId.w3 && firstObjectId.w4 == secondObjectId.w4 && firstObjectId.w5 == secondObjectId.w5 && firstObjectId.w1 == secondObjectId.w1;
	}

	/// <summary>Type of entry stored in the <see cref="ObjectIdOwnerMap{V}"/>.</summary>
	public abstract class Entry : ObjectId {
		internal ObjectIdOwnerMap.Entry next;

		/// <summary>Initialize this entry with a specific ObjectId.</summary>
		/// <param name="id">the id the entry represents.</param>
		public Entry(AnyObjectId id) : base(id) {
		}
	}
}
