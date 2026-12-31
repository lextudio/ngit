/*
 * Copyright (C) 2025, Google LLC
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Midx;

using Sharpen;
using IPackIndex = NGit.Internal.Storage.File.IPackIndex;
using IProgressMonitor = NGit.IProgressMonitor;
using MutableObjectId = NGit.MutableObjectId;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackedObjectInfo = NGit.Transport.PackedObjectInfo;

/// <summary>Collect the stats and offers an iterator over the union of n-pack indexes.</summary>
/// <remarks>
/// <para>
/// The multipack index is a list of (sha1, packid, offset) ordered by sha1. We
/// can build it from the individual pack indexes (sha1, offset) ordered by sha1,
/// with a simple merge ignoring duplicates.
/// </para><para>
/// This class encapsulates the merging logic and precalculates the stats that
/// the index needs (like total count of objects). To limit memory consumption,
/// it does the merge as it goes during the iteration and iterators use mutable
/// entries. The stats of the combined index are calculated in an iteration at
/// construction time.</para>
/// </remarks>
public class PackIndexMerger {
	[Sharpen.JavaName("LIMIT_31_BITS")] private const int Limit31Bits = unchecked((1 << 31) - 1);

	[Sharpen.JavaName("LIMIT_32_BITS")] private const long Limit32Bits = (1L << 32) - 1;

	private readonly IMultiPackIndex.IMidxIterator midxIterator;

	private readonly bool needsLargeOffsetsChunk;

	private readonly int offsetsOver31BitsCount;

	private readonly int uniqueObjectCount;

	private readonly int[] objectsPerPack;

	private readonly long[] maxOffsetPerPack;

	private readonly List<string> packnames;

	private readonly List<PackIndexMerger.IObjectTypeLookup> objectTypeLookups;

	/// <summary>Lookup for the git object type of an entry at a given offset in a pack.</summary>
	[Sharpen.JavaName("ObjectTypeLookup")]
	public interface IObjectTypeLookup {
		/// <summary>
		/// Return the git object type (e.g. <c>OBJ_COMMIT</c>) for the object
		/// at <c>offset</c>.
		/// </summary>
		/// <param name="offset">offset within the pack</param>
		/// <returns>object type constant</returns>
		/// <exception cref="System.IO.IOException">an error reading the object type</exception>
		int GetObjectType(long offset);
	}

	public sealed class ObjectTypeLookupLambda(System.Func<long, int> body) : IObjectTypeLookup {
		public int GetObjectType(long a0) {
			return body(a0);
		}
	}

	/// <summary>Builder collecting the inputs for the merger.</summary>
	/// <remarks>
	/// Order matters. In case of duplicates, the merger chooses the object in
	/// the first pack it appears.
	/// </remarks>
	public class Builder {
		internal readonly List<IMultiPackIndex.IMidxIterator> packIndexes = new ArrayList<IMultiPackIndex.IMidxIterator>();

		internal readonly List<PackIndexMerger.IObjectTypeLookup> objectTypeLookups = new ArrayList<PackIndexMerger.IObjectTypeLookup>();

		internal IProgressMonitor pm = NullProgressMonitor.Instance;

		/// <summary>Add a regular pack to the midx</summary>
		/// <param name="name">name of the pack</param>
		/// <param name="idx">primary index of the pack</param>
		/// <returns>this builder</returns>
		public virtual PackIndexMerger.Builder AddPack(string name, IPackIndex idx) {
			return AddPack(name, idx, null);
		}

		/// <summary>Add a regular pack to the midx with object type lookup</summary>
		/// <param name="name">name of the pack</param>
		/// <param name="idx">primary index of the pack</param>
		/// <param name="objectTypeLookup">
		/// lookup function for object types by offset (needed for
		///            <c>toObjectsToPack</c>)
		/// </param>
		/// <returns>this builder</returns>
		public virtual PackIndexMerger.Builder AddPack(string name, IPackIndex idx, PackIndexMerger.IObjectTypeLookup objectTypeLookup) {
			packIndexes.Add(MidxIterators.FromPackIndexIterator(name, idx));
			objectTypeLookups.Add(objectTypeLookup);
			return this;
		}

		/// <summary>
		/// Add an in-memory pack (represented by its SHA-1 sorted objects) to
		/// the midx.
		/// </summary>
		/// <param name="name">name of the pack</param>
		/// <param name="objects">
		/// objects in the pack, sorted in SHA-1 order, with offsets
		///            and types populated
		/// </param>
		/// <returns>this builder</returns>
		public virtual PackIndexMerger.Builder AddPack<T0_>(string name, List<T0_> objects) where T0_ : PackedObjectInfo {
			packIndexes.Add(MidxIterators.FromObjectsToPack(name, objects));
			objectTypeLookups.Add(new PackIndexMerger.PackedObjectTypeLookup(Collections.ListOf<PackedObjectInfo>(objects)));
			return this;
		}

		/// <summary>Add data from this midx iterator to the merge</summary>
		/// <param name="midx">a midx iterator</param>
		/// <returns>this builder</returns>
		/// <remarks>Packs are kept in the order of the iterator.</remarks>
		public virtual PackIndexMerger.Builder AddMidx(IMultiPackIndex.IMidxIterator midx) {
			packIndexes.Add(midx);
			for (int i = 0; i < midx.PackNames.Size(); i++) {
				objectTypeLookups.Add(null);
			}
			return this;
		}

		/// <summary>Add a progress monitor to the build process</summary>
		/// <param name="pm">a progress monitor</param>
		/// <returns>this builder</returns>
		/// <remarks>
		/// Give visibility over the first iteration of the packs calculating the
		/// data needed for midx headers (unique object count, if large offsets
		/// are needed...)
		/// </remarks>
		public virtual PackIndexMerger.Builder SetProgressMonitor(IProgressMonitor pm) {
			this.pm = pm;
			return this;
		}

		/// <summary>Build the merger instance</summary>
		/// <returns>a merger instance</returns>
		public virtual PackIndexMerger Build() {
			return new PackIndexMerger(MidxIterators.Dedup(MidxIterators.Join(packIndexes)), objectTypeLookups, pm);
		}
	}

	/// <summary>Create a builder</summary>
	/// <returns>an empty builder</returns>
	public static PackIndexMerger.Builder DoBuilder() {
		return new PackIndexMerger.Builder();
	}

	/// <summary>A common view of the input pack indexes</summary>
	/// <param name="midxIterator">MidxIterator built by deduping union of all pack indexes</param>
	/// <param name="objectTypeLookups">lookup functions for object types per pack</param>
	/// <param name="pm">a progress monitor</param>
	private PackIndexMerger(IMultiPackIndex.IMidxIterator midxIterator, List<PackIndexMerger.IObjectTypeLookup> objectTypeLookups, IProgressMonitor pm) {
		this.midxIterator = midxIterator;
		this.packnames = midxIterator.PackNames;
		this.objectTypeLookups = objectTypeLookups;
		objectsPerPack = new int[packnames.Size()];
		maxOffsetPerPack = new long[packnames.Size()];
		pm.BeginTask("Iterating objects for midx headers", IProgressMonitor.Unknown);
		// Iterate for duplicates and counts that we need to build the chunk
		// headers.
		int objectCount = 0;
		bool hasLargeOffsets = false;
		int over31bits = 0;
		MutableObjectId lastSeen = new MutableObjectId();
		while (midxIterator.HasNext()) {
			IMultiPackIndex.MutableEntry entry = midxIterator.Next();
			// If there is at least one offset value larger than 2^32-1, then
			// the large offset chunk must exist, and offsets larger than
			// 2^31-1 must be stored in it instead
			if (entry.Offset > Limit32Bits) {
				hasLargeOffsets = true;
			}
			if (entry.Offset > Limit31Bits) {
				over31bits++;
			}
			lastSeen.FromObjectId(entry.oid);
			objectCount++;
			// TODO(ifrade): we can calculate the fanout table already here.
			// It saves an iteration over all objects for only 1Kb of memory
			int packId = entry.PackId;
			objectsPerPack[packId]++;
			if (entry.Offset > maxOffsetPerPack[packId]) {
				maxOffsetPerPack[packId] = entry.Offset;
			}
			pm.Update(1);
		}
		uniqueObjectCount = objectCount;
		offsetsOver31BitsCount = over31bits;
		needsLargeOffsetsChunk = hasLargeOffsets;
		pm.EndTask();
	}

	/// <summary>Object count of the merged index (i.e. without duplicates)</summary>
	/// <value>object count of the merged index</value>
	public virtual int UniqueObjectCount => uniqueObjectCount;

	/// <summary>If any object in any of the indexes has an offset over 2^32-1</summary>
	/// <returns>true if there is any object with offset &gt; 2^32 -1</returns>
	internal virtual bool NeedsLargeOffsetsChunk() {
		return needsLargeOffsetsChunk;
	}

	/// <summary>How many object have offsets over 2^31-1</summary>
	/// <value>number of objects with offsets over 2^31-1</value>
	/// <remarks>
	/// Per multipack index spec, IF there is large offset chunk, all this
	/// offsets should be there.
	/// </remarks>
	internal virtual int OffsetsOver31BitsCount => offsetsOver31BitsCount;

	/// <summary>Number of objects selected for the midx per pack id</summary>
	/// <value>
	/// array where position n contains the amount of objects selected
	///         for pack id n
	/// </value>
	internal virtual int[] ObjectsPerPack => objectsPerPack;

	/// <summary>List of pack names in alphabetical order.</summary>
	/// <value>List of pack names, in the order used by the merge.</value>
	/// <remarks>
	/// Order matters: In case of duplicates, the multipack index prefers the
	/// first package with it. This is in the same order we are using to
	/// prioritize duplicates.
	/// </remarks>
	internal virtual List<string> PackNames => packnames;

	/// <summary>How many packs are being merged</summary>
	/// <returns>count of packs merged</returns>
	internal virtual int GetPackCount() {
		return packnames.Size();
	}

	/// <summary>Iterator over the merged indexes in sha1 order without duplicates</summary>
	/// <returns>an iterator in sha1 order without duplicates.</returns>
	/// <remarks>
	/// <para>
	/// This always returns the same iterator resetted. We don't support two
	/// iterators over this merged data.
	/// </para><para>
	/// The returned entry in the iterator is mutable, callers should NOT keep a
	/// reference to it.</para>
	/// </remarks>
	public virtual IMultiPackIndex.IMidxIterator BySha1Iterator() {
		midxIterator.Reset();
		return midxIterator;
	}

	/// <summary>
	/// Convert the merged index entries into a list of <see cref="ObjectToPack"/> in
	/// SHA-1 order.
	/// </summary>
	/// <param name="pm">progress monitor</param>
	/// <param name="byId">map populated with the created <see cref="ObjectToPack"/> instances</param>
	/// <returns>list of <see cref="ObjectToPack"/> in SHA-1 order</returns>
	/// <exception cref="System.IO.IOException">an error reading object types</exception>
	/// <remarks>
	/// Each returned <see cref="ObjectToPack"/> has a synthetic offset assigned so
	/// that sorting by offset orders objects by <c>(packId, offset)</c>.
	/// </remarks>
	public virtual List<ObjectToPack> ToObjectsToPack(IProgressMonitor pm, global::NGit.ObjectIdOwnerMap<ObjectToPack> byId) {
		long[] accPackSize = new long[packnames.Size()];
		for (int i = 1; i < packnames.Size(); i++) {
			accPackSize[i] = accPackSize[i - 1] + maxOffsetPerPack[i - 1] + 1;
		}
		pm.BeginTask("Converting midx to ObjectsToPack", UniqueObjectCount);
		List<ObjectToPack> result = new ArrayList<ObjectToPack>(UniqueObjectCount);
		IMultiPackIndex.IMidxIterator it = BySha1Iterator();
		while (it.HasNext()) {
			IMultiPackIndex.MutableEntry entry = it.Next();
			PackIndexMerger.IObjectTypeLookup lookup = objectTypeLookups.Get(entry.PackId);
			if (lookup == null) {
				throw new System.InvalidOperationException("No ObjectTypeLookup provided for pack " + packnames.Get(entry.PackId));
			}
			int objectType = lookup.GetObjectType(entry.Offset);
			ObjectToPack o = new ObjectToPack(entry.ObjectId.ToObjectId(), objectType);
			o.Offset = accPackSize[entry.PackId] + entry.Offset;
			result.Add(o);
			byId.Add<ObjectToPack>(o);
			pm.Update(1);
		}
		pm.EndTask();
		return result;
	}

	internal class PackedObjectTypeLookup : PackIndexMerger.IObjectTypeLookup {
		internal readonly List<PackedObjectInfo> objects;

		internal readonly int size;

		internal int cursor;

		internal PackedObjectTypeLookup(List<PackedObjectInfo> objects) {
			this.objects = objects;
			this.size = objects.Size();
		}

		public virtual int GetObjectType(long offset) {
			// Offsets are looked up in SHA-1 order (the same order as objects),
			// so start searching right after the last matched position and wrap
			// around just in case.
			for (int i = 0; i < size; i++) {
				int idx = (cursor + i) % size;
				PackedObjectInfo obj = objects.Get(idx);
				if (obj.Offset == offset) {
					cursor = (idx + 1) % size;
					return obj.Type;
				}
			}
			throw new System.ArgumentException("No object found at offset " + offset);
			//$NON-NLS-1$
		}
	}
}
