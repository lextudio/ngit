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

/*
 * Fast, efficient map for {@link org.eclipse.jgit.lib.ObjectId} subclasses in
 * only one map.
 * <p>
 * To use this map type, applications must have their entry value type extend
 * from {@link org.eclipse.jgit.lib.ObjectIdOwnerMap.Entry}, which itself
 * extends from ObjectId.
 * <p>
 * Object instances may only be stored in <b>ONE</b> ObjectIdOwnerMap. This
 * restriction exists because the map stores internal map state within each
 * object instance. If an instance is be placed in another ObjectIdOwnerMap it
 * could corrupt one or both map's internal state.
 * <p>
 * If an object instance must be in more than one map, applications may use
 * ObjectIdOwnerMap for one of the maps, and
 * {@link org.eclipse.jgit.lib.ObjectIdSubclassMap} for the other map(s). It is
 * encouraged to use ObjectIdOwnerMap for the map that is accessed most often,
 * as this implementation runs faster than the more general ObjectIdSubclassMap
 * implementation.
 *
 * @param <V>
 *            type of subclass of ObjectId that will be stored in the map.
 */
public class ObjectIdOwnerMap<V> : Iterable<V>, ObjectIdSet where V : ObjectIdOwnerMap.Entry {
	/*
	 * Top level directory of the segments.
	 * <p>
	 * The low {@link #bits} of the SHA-1 are used to select the segment from
	 * this directory. Each segment is constant sized at 2^SEGMENT_BITS.
	 */
	internal V[][] directory;

	/* Total number of objects in this map. */
	internal int size;

	/* The map doubles in capacity when {@link #size} reaches this target. */
	internal int grow;

	/* Number of low bits used to form the index into {@link #directory}. */
	internal int bits;

	/* Low bit mask to index into {@link #directory}, {@code 2^bits-1}. */
	internal int mask;

	/*
	 * Create an empty map.
	 */
	public ObjectIdOwnerMap() {
		bits = 0;
		mask = 0;
		grow = ObjectIdOwnerMap.ComputeGrowAt(bits);
		directory = new V[ObjectIdOwnerMap.INITIAL_DIRECTORY][];
		directory[0] = NewSegment();
	}

	/*
	 * Remove all entries from this map.
	 */
	public virtual void Clear() {
		size = 0;
		foreach (V[] tbl in directory) {
			if (tbl == null) {
				break;
			}
			Arrays.Fill(tbl, default);
		}
	}

	/*
	 * Lookup an existing mapping.
	 *
	 * @param toFind
	 *            the object identifier to find.
	 * @return the instance mapped to toFind, or null if no mapping exists.
	 */
	public virtual V Get(AnyObjectId toFind) {
		if (toFind == null) {
			return default;
		}
		int h = toFind.w1;
		V obj = directory[h & mask][h >>> ObjectIdOwnerMap.SEGMENT_SHIFT];
		for (; obj != null; obj = (V)(object)obj.next) {
			if (ObjectIdOwnerMap.Equals(obj, toFind)) {
				return obj;
			}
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
	 * {@link #addIfAbsent(Entry)}.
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
		int h = newValue.w1;
		V[] table = directory[h & mask];
		h >>>= ObjectIdOwnerMap.SEGMENT_SHIFT;
		newValue.next = table[h];
		table[h] = newValue;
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
		int h = newValue.w1;
		V[] table = directory[h & mask];
		h >>>= ObjectIdOwnerMap.SEGMENT_SHIFT;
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

	/*
	 * Get number of objects in this map.
	 *
	 * @return number of objects in this map.
	 */
	public virtual int Size() {
		return size;
	}

	/*
	 * Whether this map is empty
	 *
	 * @return true if {@link #size()} is 0.
	 */
	public virtual bool IsEmpty() {
		return size == 0;
	}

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
		return new V[1 << ObjectIdOwnerMap.SEGMENT_BITS];
	}
}

public static class ObjectIdOwnerMap {
	/* Size of the initial directory, will grow as necessary. */
	internal const int INITIAL_DIRECTORY = 1024;

	/* Number of bits in a segment's index. Segments are 2^11 in size. */
	internal const int SEGMENT_BITS = 11;

	internal const int SEGMENT_SHIFT = 32 - ObjectIdOwnerMap.SEGMENT_BITS;

	internal static int ComputeGrowAt(int bits) {
		return 1 << (bits + ObjectIdOwnerMap.SEGMENT_BITS);
	}

	internal static bool Equals(AnyObjectId firstObjectId, AnyObjectId secondObjectId) {
		return firstObjectId.w2 == secondObjectId.w2 && firstObjectId.w3 == secondObjectId.w3 && firstObjectId.w4 == secondObjectId.w4 && firstObjectId.w5 == secondObjectId.w5 && firstObjectId.w1 == secondObjectId.w1;
	}

	/* Type of entry stored in the {@link ObjectIdOwnerMap}. */
	public abstract class Entry : ObjectId {
		internal ObjectIdOwnerMap.Entry next;

		/*
		 * Initialize this entry with a specific ObjectId.
		 *
		 * @param id
		 *            the id the entry represents.
		 */
		public Entry(AnyObjectId id) : base(id) {
		}
	}
}
