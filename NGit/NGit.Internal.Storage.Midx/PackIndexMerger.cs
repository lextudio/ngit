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
using MutableObjectId = NGit.MutableObjectId;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackIndex = NGit.Internal.Storage.File.PackIndex;
using PackedObjectInfo = NGit.Transport.PackedObjectInfo;
using ProgressMonitor = NGit.ProgressMonitor;

/*
 * Collect the stats and offers an iterator over the union of n-pack indexes.
 * <p>
 * The multipack index is a list of (sha1, packid, offset) ordered by sha1. We
 * can build it from the individual pack indexes (sha1, offset) ordered by sha1,
 * with a simple merge ignoring duplicates.
 * <p>
 * This class encapsulates the merging logic and precalculates the stats that
 * the index needs (like total count of objects). To limit memory consumption,
 * it does the merge as it goes during the iteration and iterators use mutable
 * entries. The stats of the combined index are calculated in an iteration at
 * construction time.
 */
public class PackIndexMerger {
	private const int LIMIT_31_BITS = unchecked((1 << 31) - 1);

	private const long LIMIT_32_BITS = (1L << 32) - 1;

	private readonly MultiPackIndex.MidxIterator midxIterator;

	private readonly bool needsLargeOffsetsChunk;

	private readonly int offsetsOver31BitsCount;

	private readonly int uniqueObjectCount;

	private readonly int[] objectsPerPack;

	private readonly long[] maxOffsetPerPack;

	private readonly List<string> packnames;

	private readonly List<PackIndexMerger.ObjectTypeLookup> objectTypeLookups;

	/*
	 * Lookup for the git object type of an entry at a given offset in a pack.
	 */
	public interface ObjectTypeLookup {
		/*
		 * Return the git object type (e.g. {@code OBJ_COMMIT}) for the object
		 * at {@code offset}.
		 *
		 * @param offset
		 *            offset within the pack
		 * @return object type constant
		 * @throws IOException
		 *             an error reading the object type
		 */
		int GetObjectType(long offset);
	}

	public sealed class ObjectTypeLookupLambda(System.Func<long, int> body) : ObjectTypeLookup {
		public int GetObjectType(long a0) {
			return body(a0);
		}
	}

	/*
	 * Builder collecting the inputs for the merger.
	 * <p>
	 * Order matters. In case of duplicates, the merger chooses the object in
	 * the first pack it appears.
	 */
	public class Builder {
		internal readonly List<MultiPackIndex.MidxIterator> packIndexes = new ArrayList<MultiPackIndex.MidxIterator>();

		internal readonly List<PackIndexMerger.ObjectTypeLookup> objectTypeLookups = new ArrayList<PackIndexMerger.ObjectTypeLookup>();

		internal ProgressMonitor pm = NullProgressMonitor.INSTANCE;

		/*
		 * Add a regular pack to the midx
		 *
		 * @param name
		 *            name of the pack
		 * @param idx
		 *            primary index of the pack
		 * @return this builder
		 */
		public virtual PackIndexMerger.Builder AddPack(string name, PackIndex idx) {
			return AddPack(name, idx, null);
		}

		/*
		 * Add a regular pack to the midx with object type lookup
		 *
		 * @param name
		 *            name of the pack
		 * @param idx
		 *            primary index of the pack
		 * @param objectTypeLookup
		 *            lookup function for object types by offset (needed for
		 *            {@link #toObjectsToPack})
		 * @return this builder
		 */
		public virtual PackIndexMerger.Builder AddPack(string name, PackIndex idx, PackIndexMerger.ObjectTypeLookup objectTypeLookup) {
			packIndexes.Add(MidxIterators.FromPackIndexIterator(name, idx));
			objectTypeLookups.Add(objectTypeLookup);
			return this;
		}

		/*
		 * Add an in-memory pack (represented by its SHA-1 sorted objects) to
		 * the midx.
		 *
		 * @param name
		 *            name of the pack
		 * @param objects
		 *            objects in the pack, sorted in SHA-1 order, with offsets
		 *            and types populated
		 * @return this builder
		 */
		public virtual PackIndexMerger.Builder AddPack<T0_>(string name, List<T0_> objects) where T0_ : PackedObjectInfo {
			packIndexes.Add(MidxIterators.FromObjectsToPack(name, objects));
			objectTypeLookups.Add(new PackIndexMerger.PackedObjectTypeLookup(Collections.ListOf<PackedObjectInfo>(objects)));
			return this;
		}

		/*
		 * Add data from this midx iterator to the merge
		 * <p>
		 * Packs are kept in the order of the iterator.
		 *
		 * @param midx
		 *            a midx iterator
		 * @return this builder
		 */
		public virtual PackIndexMerger.Builder AddMidx(MultiPackIndex.MidxIterator midx) {
			packIndexes.Add(midx);
			for (int i = 0; i < midx.GetPackNames().Size(); i++) {
				objectTypeLookups.Add(null);
			}
			return this;
		}

		/*
		 * Add a progress monitor to the build process
		 * <p>
		 * Give visibility over the first iteration of the packs calculating the
		 * data needed for midx headers (unique object count, if large offsets
		 * are needed...)
		 *
		 * @param pm
		 *            a progress monitor
		 * @return this builder
		 */
		public virtual PackIndexMerger.Builder SetProgressMonitor(ProgressMonitor pm) {
			this.pm = pm;
			return this;
		}

		/*
		 * Build the merger instance
		 *
		 * @return a merger instance
		 */
		public virtual PackIndexMerger Build() {
			return new PackIndexMerger(MidxIterators.Dedup(MidxIterators.Join(packIndexes)), objectTypeLookups, pm);
		}
	}

	/*
	 * Create a builder
	 *
	 * @return an empty builder
	 */
	public static PackIndexMerger.Builder DoBuilder() {
		return new PackIndexMerger.Builder();
	}

	/*
	 * A common view of the input pack indexes
	 *
	 * @param midxIterator
	 *            MidxIterator built by deduping union of all pack indexes
	 * @param objectTypeLookups
	 *            lookup functions for object types per pack
	 * @param pm
	 *            a progress monitor
	 */
	private PackIndexMerger(MultiPackIndex.MidxIterator midxIterator, List<PackIndexMerger.ObjectTypeLookup> objectTypeLookups, ProgressMonitor pm) {
		this.midxIterator = midxIterator;
		this.packnames = midxIterator.GetPackNames();
		this.objectTypeLookups = objectTypeLookups;
		objectsPerPack = new int[packnames.Size()];
		maxOffsetPerPack = new long[packnames.Size()];
		pm.BeginTask("Iterating objects for midx headers", ProgressMonitor.UNKNOWN);
		// Iterate for duplicates and counts that we need to build the chunk
		// headers.
		int objectCount = 0;
		bool hasLargeOffsets = false;
		int over31bits = 0;
		MutableObjectId lastSeen = new MutableObjectId();
		while (midxIterator.HasNext()) {
			MultiPackIndex.MutableEntry entry = midxIterator.Next();
			// If there is at least one offset value larger than 2^32-1, then
			// the large offset chunk must exist, and offsets larger than
			// 2^31-1 must be stored in it instead
			if (entry.GetOffset() > LIMIT_32_BITS) {
				hasLargeOffsets = true;
			}
			if (entry.GetOffset() > LIMIT_31_BITS) {
				over31bits++;
			}
			lastSeen.FromObjectId(entry.oid);
			objectCount++;
			// TODO(ifrade): we can calculate the fanout table already here.
			// It saves an iteration over all objects for only 1Kb of memory
			int packId = entry.GetPackId();
			objectsPerPack[packId]++;
			if (entry.GetOffset() > maxOffsetPerPack[packId]) {
				maxOffsetPerPack[packId] = entry.GetOffset();
			}
			pm.Update(1);
		}
		uniqueObjectCount = objectCount;
		offsetsOver31BitsCount = over31bits;
		needsLargeOffsetsChunk = hasLargeOffsets;
		pm.EndTask();
	}

	/*
	 * Object count of the merged index (i.e. without duplicates)
	 *
	 * @return object count of the merged index
	 */
	public virtual int GetUniqueObjectCount() {
		return uniqueObjectCount;
	}

	/*
	 * If any object in any of the indexes has an offset over 2^32-1
	 *
	 * @return true if there is any object with offset > 2^32 -1
	 */
	internal virtual bool NeedsLargeOffsetsChunk() {
		return needsLargeOffsetsChunk;
	}

	/*
	 * How many object have offsets over 2^31-1
	 * <p>
	 * Per multipack index spec, IF there is large offset chunk, all this
	 * offsets should be there.
	 *
	 * @return number of objects with offsets over 2^31-1
	 */
	internal virtual int GetOffsetsOver31BitsCount() {
		return offsetsOver31BitsCount;
	}

	/*
	 * Number of objects selected for the midx per pack id
	 *
	 * @return array where position n contains the amount of objects selected
	 *         for pack id n
	 */
	internal virtual int[] GetObjectsPerPack() {
		return objectsPerPack;
	}

	/*
	 * List of pack names in alphabetical order.
	 * <p>
	 * Order matters: In case of duplicates, the multipack index prefers the
	 * first package with it. This is in the same order we are using to
	 * prioritize duplicates.
	 *
	 * @return List of pack names, in the order used by the merge.
	 */
	internal virtual List<string> GetPackNames() {
		return packnames;
	}

	/*
	 * How many packs are being merged
	 *
	 * @return count of packs merged
	 */
	internal virtual int GetPackCount() {
		return packnames.Size();
	}

	/*
	 * Iterator over the merged indexes in sha1 order without duplicates
	 * <p>
	 * This always returns the same iterator resetted. We don't support two
	 * iterators over this merged data.
	 * <p>
	 * The returned entry in the iterator is mutable, callers should NOT keep a
	 * reference to it.
	 *
	 * @return an iterator in sha1 order without duplicates.
	 */
	public virtual MultiPackIndex.MidxIterator BySha1Iterator() {
		midxIterator.Reset();
		return midxIterator;
	}

	/*
	 * Convert the merged index entries into a list of {@link ObjectToPack} in
	 * SHA-1 order.
	 * <p>
	 * Each returned {@link ObjectToPack} has a synthetic offset assigned so
	 * that sorting by offset orders objects by {@code (packId, offset)}.
	 *
	 * @param pm
	 *            progress monitor
	 * @param byId
	 *            map populated with the created {@link ObjectToPack} instances
	 * @return list of {@link ObjectToPack} in SHA-1 order
	 * @throws IOException
	 *             an error reading object types
	 */
	public virtual List<ObjectToPack> ToObjectsToPack(ProgressMonitor pm, global::NGit.ObjectIdOwnerMap<ObjectToPack> byId) {
		long[] accPackSize = new long[packnames.Size()];
		for (int i = 1; i < packnames.Size(); i++) {
			accPackSize[i] = accPackSize[i - 1] + maxOffsetPerPack[i - 1] + 1;
		}
		pm.BeginTask("Converting midx to ObjectsToPack", GetUniqueObjectCount());
		List<ObjectToPack> result = new ArrayList<ObjectToPack>(GetUniqueObjectCount());
		MultiPackIndex.MidxIterator it = BySha1Iterator();
		while (it.HasNext()) {
			MultiPackIndex.MutableEntry entry = it.Next();
			PackIndexMerger.ObjectTypeLookup lookup = objectTypeLookups.Get(entry.GetPackId());
			if (lookup == null) {
				throw new System.InvalidOperationException("No ObjectTypeLookup provided for pack " + packnames.Get(entry.GetPackId()));
			}
			int objectType = lookup.GetObjectType(entry.GetOffset());
			ObjectToPack o = new ObjectToPack(entry.GetObjectId().ToObjectId(), objectType);
			o.SetOffset(accPackSize[entry.GetPackId()] + entry.GetOffset());
			result.Add(o);
			byId.Add<ObjectToPack>(o);
			pm.Update(1);
		}
		pm.EndTask();
		return result;
	}

	internal class PackedObjectTypeLookup : PackIndexMerger.ObjectTypeLookup {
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
				if (obj.GetOffset() == offset) {
					cursor = (idx + 1) % size;
					return obj.GetType();
				}
			}
			throw new System.ArgumentException("No object found at offset " + offset);
			//$NON-NLS-1$
		}
	}
}
