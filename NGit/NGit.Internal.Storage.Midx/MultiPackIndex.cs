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

/// <summary>An index over multiple packs</summary>
[Sharpen.JavaName("MultiPackIndex")]
public interface IMultiPackIndex : Iterable<IMultiPackIndex.MutableEntry> {
	/// <summary>Obtain the array of packfiles in the MultiPackIndex.</summary>
	/// <value>array of packnames refered in this multipack index</value>
	/// <remarks>The pack ids correspond to positions in this list.</remarks>
	string[] PackNames { get; }

	/// <summary>Does this index contains the object</summary>
	/// <param name="oid">object id</param>
	/// <returns>true of the index knows this the object</returns>
	bool HasObject(AnyObjectId oid);

	/// <summary>
	/// Position of the object in this midx, when all covered objects are ordered
	/// by SHA1.
	/// </summary>
	/// <param name="objectId">an object id</param>
	/// <returns>position of the object in this multipack index</returns>
	/// <remarks>
	/// As the midx removes duplicates, this position is NOT equivalent to
	/// "position in pack + total count of objects in previous packs in the
	/// stack".
	/// </remarks>
	int FindPosition(AnyObjectId objectId);

	/// <summary>
	/// Return the position in offset order (i.e. ridx or bitmap position) for
	/// the (packId, offset) pair.
	/// </summary>
	/// <param name="po">a location in the midx (packId, offset)</param>
	/// <returns>the position in the midx, in offset order</returns>
	int FindBitmapPosition(IMultiPackIndex.PackOffset po);

	/// <summary>
	/// Object id at the specified position in offset order (i.e. position in the
	/// ridx or bitmap)
	/// </summary>
	/// <param name="bitmapPosition">position in the bitmap</param>
	/// <returns>object id at that position.</returns>
	ObjectId GetObjectAtBitmapPosition(int bitmapPosition);

	/// <summary>ObjectId at this position in the midx</summary>
	/// <param name="position">position inside this midx in sha1 order</param>
	/// <returns>the object id at that position</returns>
	ObjectId GetObjectAt(int position);

	/// <summary>Pack id of the object at the specified position in this midx.</summary>
	/// <param name="position">position inside this midx in sha1 order</param>
	/// <returns>the pack id of the object at that position</returns>
	int GetPackId(int position);

	/// <summary>Offset of the object in its pack at the specified position in this midx.</summary>
	/// <param name="position">position inside this midx in sha1 order</param>
	/// <returns>the offset of the object in its pack</returns>
	long GetOffset(int position);

	/// <summary>Number of objects in this midx</summary>
	/// <value>number of objects in this midx</value>
	/// <remarks>
	/// This number doesn't match with the sum of objects in each covered pack
	/// because midx removes duplicates.
	/// </remarks>
	int ObjectCount { get; }

	/// <summary>Find objects matching the prefix abbreviation.</summary>
	/// <param name="matches">
	/// set to add any located ObjectIds to. This is an output
	///            parameter.
	/// </param>
	/// <param name="id">prefix to search for.</param>
	/// <param name="matchLimit">
	/// maximum number of results to return. At most this many
	///            ObjectIds should be added to matches before returning.
	/// </param>
	void Resolve(Set<ObjectId> matches, AbbreviatedObjectId id, int matchLimit);

	/// <summary>Index checksum of the contents of this midx file</summary>
	/// <value>checksum of the contents of this midx file</value>
	byte[] Checksum { get; }

	/// <summary>Memory size of this multipack index</summary>
	/// <value>size of this multipack index in memory, in bytes</value>
	long MemorySize { get; }

	/// <summary>Return an iterator over the local objects in this midx.</summary>
	/// <returns>iterator in sha1 order of the objects in this midx</returns>
	/// <remarks>In chained midxs, this iterator does not include the base midx.</remarks>
	IMultiPackIndex.IMidxIterator Iterator();

	/// <summary>An peekable iterator for the midx</summary>
	[Sharpen.JavaName("MidxIterator")]
	public interface IMidxIterator : global::Sharpen.Iterator<IMultiPackIndex.MutableEntry> {
		/// <summary>Like next() but without advancing the iterator.</summary>
		/// <returns>next() element in the iterator without advancing</returns>
		IMultiPackIndex.MutableEntry Peek();

		/// <summary>Pack names in the order of new packIds emitted by the iterator</summary>
		/// <value>pack names</value>
		List<string> PackNames { get; }

		/// <summary>Restart the iteration from the beginning</summary>
		void Reset();
	}

	/// <summary>(packId, offset) coordinates of an object</summary>
	/// <remarks>
	/// Mutable object to avoid creating many instances while looking for objects
	/// in the pack. Use #copy() to get a new instance with the data.
	/// </remarks>
	public class PackOffset : Comparable<IMultiPackIndex.PackOffset> {
		internal int packId;

		internal long offset;

		/// <summary>Return a new PackOffset with the defined data.</summary>
		/// <param name="packId">a pack id</param>
		/// <param name="offset">an offset</param>
		/// <returns>a new PackOffset instance with this data</returns>
		/// <remarks>This is for tests, as regular code reuses the instance</remarks>
		public static IMultiPackIndex.PackOffset Create(int packId, long offset) {
			return (new IMultiPackIndex.PackOffset()).SetValues(packId, offset);
		}

		public PackOffset() {
		}

		public virtual IMultiPackIndex.PackOffset SetValues(int packId, long offset) {
			this.packId = packId;
			this.offset = offset;
			return this;
		}

		public virtual int PackId => packId;

		public virtual long Offset => offset;

		public virtual IMultiPackIndex.PackOffset Copy() {
			IMultiPackIndex.PackOffset copy = new IMultiPackIndex.PackOffset();
			return copy.SetValues(this.packId, this.offset);
		}

		public virtual int CompareTo(IMultiPackIndex.PackOffset packOffset) {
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

	/// <summary>Entry from the midx with object id, pack id, offset (in pack)</summary>
	/// <remarks>Mutable so the iterator can reuse the instance for performance.</remarks>
	public class MutableEntry {
		protected internal readonly MutableObjectId oid = new MutableObjectId();

		protected internal readonly IMultiPackIndex.PackOffset packOffset = new IMultiPackIndex.PackOffset();

		/// <summary>
		/// Copy data from other into this instance, adding the shift to the
		/// packId
		/// </summary>
		/// <param name="other">another entry</param>
		/// <param name="shift">amount to add to the packid</param>
		/// <returns>this instance</returns>
		public virtual IMultiPackIndex.MutableEntry Fill(IMultiPackIndex.MutableEntry other, int shift) {
			oid.FromObjectId(other.oid);
			packOffset.SetValues(other.PackId + shift, other.Offset);
			return this;
		}

		public virtual MutableObjectId ObjectId => oid;

		public virtual int PackId => packOffset.PackId;

		public virtual long Offset => packOffset.Offset;

		public virtual void Clear() {
			oid.Clear();
			packOffset.SetValues(0, 0);
		}

		public override string ToString() {
			return Strings.Format("%s,%s", oid.Name(), packOffset);
		}
	}

	global::Sharpen.Iterator<IMultiPackIndex.MutableEntry> Iterable<IMultiPackIndex.MutableEntry>.Iterator() {
		return Iterator();
	}
}
