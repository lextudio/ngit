/*
 * Copyright (C) 2024, GerritForge Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Midx;

using Sharpen;
using AbbreviatedObjectId = NGit.AbbreviatedObjectId;
using AnyObjectId = NGit.AnyObjectId;
using MutableObjectId = NGit.MutableObjectId;
using ObjectId = NGit.ObjectId;

/*
 * An index over multiple packs
 */
public interface MultiPackIndex : Iterable<MultiPackIndex.MutableEntry> {
	/*
	 * Obtain the array of packfiles in the MultiPackIndex.
	 * <p>
	 * The pack ids correspond to positions in this list.
	 *
	 * @return array of packnames refered in this multipack index
	 */
	string[] GetPackNames();

	/*
	 * Does this index contains the object
	 *
	 * @param oid
	 *            object id
	 * @return true of the index knows this the object
	 */
	bool HasObject(AnyObjectId oid);

	/*
	 * Position of the object in this midx, when all covered objects are ordered
	 * by SHA1.
	 * <p>
	 * As the midx removes duplicates, this position is NOT equivalent to
	 * "position in pack + total count of objects in previous packs in the
	 * stack".
	 *
	 * @param objectId
	 *            an object id
	 * @return position of the object in this multipack index
	 */
	int FindPosition(AnyObjectId objectId);

	/*
	 * Return the position in offset order (i.e. ridx or bitmap position) for
	 * the (packId, offset) pair.
	 *
	 * @param po
	 *            a location in the midx (packId, offset)
	 * @return the position in the midx, in offset order
	 */
	int FindBitmapPosition(MultiPackIndex.PackOffset po);

	/*
	 * Object id at the specified position in offset order (i.e. position in the
	 * ridx or bitmap)
	 *
	 * @param bitmapPosition
	 *            position in the bitmap
	 * @return object id at that position.
	 */
	ObjectId GetObjectAtBitmapPosition(int bitmapPosition);

	/*
	 * ObjectId at this position in the midx
	 *
	 * @param position
	 *            position inside this midx in sha1 order
	 * @return the object id at that position
	 */
	ObjectId GetObjectAt(int position);

	/*
	 * Pack id of the object at the specified position in this midx.
	 *
	 * @param position
	 *            position inside this midx in sha1 order
	 * @return the pack id of the object at that position
	 */
	int GetPackId(int position);

	/*
	 * Offset of the object in its pack at the specified position in this midx.
	 *
	 * @param position
	 *            position inside this midx in sha1 order
	 * @return the offset of the object in its pack
	 */
	long GetOffset(int position);

	/*
	 * Number of objects in this midx
	 * <p>
	 * This number doesn't match with the sum of objects in each covered pack
	 * because midx removes duplicates.
	 *
	 * @return number of objects in this midx
	 */
	int GetObjectCount();

	/*
	 * Find objects matching the prefix abbreviation.
	 *
	 * @param matches
	 *            set to add any located ObjectIds to. This is an output
	 *            parameter.
	 * @param id
	 *            prefix to search for.
	 * @param matchLimit
	 *            maximum number of results to return. At most this many
	 *            ObjectIds should be added to matches before returning.
	 */
	void Resolve(Set<ObjectId> matches, AbbreviatedObjectId id, int matchLimit);

	/*
	 * Index checksum of the contents of this midx file
	 *
	 * @return checksum of the contents of this midx file
	 */
	byte[] GetChecksum();

	/*
	 * Memory size of this multipack index
	 *
	 * @return size of this multipack index in memory, in bytes
	 */
	long GetMemorySize();

	/*
	 * Return an iterator over the <em>local</em> objects in this midx.
	 * <p>
	 * In chained midxs, this iterator does not include the base midx.
	 *
	 * @return iterator in sha1 order of the objects in this midx
	 */
	MultiPackIndex.MidxIterator Iterator();

	/*
	 * An peekable iterator for the midx
	 */
	public interface MidxIterator : global::Sharpen.Iterator<MultiPackIndex.MutableEntry> {
		/*
		 * Like next() but without advancing the iterator.
		 *
		 * @return next() element in the iterator without advancing
		 */
		MultiPackIndex.MutableEntry Peek();

		/*
		 * Pack names in the order of new packIds emitted by the iterator
		 *
		 * @return pack names
		 */
		List<string> GetPackNames();

		/*
		 * Restart the iteration from the beginning
		 */
		void Reset();
	}

	/*
	 * (packId, offset) coordinates of an object
	 * <p>
	 * Mutable object to avoid creating many instances while looking for objects
	 * in the pack. Use #copy() to get a new instance with the data.
	 */
	public class PackOffset : Comparable<MultiPackIndex.PackOffset> {
		internal int packId;

		internal long offset;

		/*
		 * Return a new PackOffset with the defined data.
		 * <p>
		 * This is for tests, as regular code reuses the instance
		 *
		 * @param packId
		 *            a pack id
		 * @param offset
		 *            an offset
		 * @return a new PackOffset instance with this data
		 */
		public static MultiPackIndex.PackOffset Create(int packId, long offset) {
			return (new MultiPackIndex.PackOffset()).SetValues(packId, offset);
		}

		public PackOffset() {
		}

		public virtual MultiPackIndex.PackOffset SetValues(int packId, long offset) {
			this.packId = packId;
			this.offset = offset;
			return this;
		}

		public virtual int GetPackId() {
			return packId;
		}

		public virtual long GetOffset() {
			return offset;
		}

		public virtual MultiPackIndex.PackOffset Copy() {
			MultiPackIndex.PackOffset copy = new MultiPackIndex.PackOffset();
			return copy.SetValues(this.packId, this.offset);
		}

		public virtual int CompareTo(MultiPackIndex.PackOffset packOffset) {
			int cmp = this.packId - packOffset.packId;
			if (cmp != 0) {
				return cmp;
			}
			return Long.Compare(this.offset, packOffset.offset);
		}

		public override string ToString() {
			return Strings.Format("PackOffset(packId=%d|offset=%d)", packId, offset);
		}
	}

	/*
	 * Entry from the midx with object id, pack id, offset (in pack)
	 * <p>
	 * Mutable so the iterator can reuse the instance for performance.
	 */
	public class MutableEntry {
		protected internal readonly MutableObjectId oid = new MutableObjectId();

		protected internal readonly MultiPackIndex.PackOffset packOffset = new MultiPackIndex.PackOffset();

		/*
		 * Copy data from other into this instance, adding the shift to the
		 * packId
		 *
		 * @param other
		 *            another entry
		 * @param shift
		 *            amount to add to the packid
		 * @return this instance
		 */
		public virtual MultiPackIndex.MutableEntry Fill(MultiPackIndex.MutableEntry other, int shift) {
			oid.FromObjectId(other.oid);
			packOffset.SetValues(other.GetPackId() + shift, other.GetOffset());
			return this;
		}

		public virtual MutableObjectId GetObjectId() {
			return oid;
		}

		public virtual int GetPackId() {
			return packOffset.GetPackId();
		}

		public virtual long GetOffset() {
			return packOffset.GetOffset();
		}

		public virtual void Clear() {
			oid.Clear();
			packOffset.SetValues(0, 0);
		}

		public override string ToString() {
			return Strings.Format("%s,%s", oid.Name(), packOffset);
		}
	}

	global::Sharpen.Iterator<MultiPackIndex.MutableEntry> Iterable<MultiPackIndex.MutableEntry>.Iterator() {
		return Iterator();
	}
}
