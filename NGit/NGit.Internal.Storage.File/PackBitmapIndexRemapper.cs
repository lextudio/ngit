/*
 * Copyright (C) 2013, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using BitmapIndex = NGit.BitmapIndex;
using ObjectId = NGit.ObjectId;

/*
 * A PackBitmapIndex that remaps the bitmaps in the previous index to the
 * positions in the new pack index. Note, unlike typical PackBitmapIndex
 * implementations this implementation is not thread safe, as it is intended to
 * be used with a PackBitmapIndexBuilder, which is also not thread safe.
 */
public class PackBitmapIndexRemapper : PackBitmapIndex, Iterable<PackBitmapIndexRemapper.Entry> {
	private readonly BasePackBitmapIndex oldPackIndex;

	internal readonly PackBitmapIndex newPackIndex;

	private readonly BitSet inflated;

	private readonly int[] prevToNewMapping;

	private readonly bool reuseOldBitmapAsIs;

	/*
	 * A PackBitmapIndex that maps the positions in the prevBitmapIndex to the
	 * ones in the newIndex.
	 *
	 * @param prevBitmapIndex
	 *            the bitmap index with the old mapping.
	 * @param newIndex
	 *            the bitmap index with the new mapping.
	 * @return a bitmap index that attempts to do the mapping between the two.
	 */
	public static PackBitmapIndexRemapper NewPackBitmapIndex(BitmapIndex prevBitmapIndex, PackBitmapIndex newIndex) {
		if (!(prevBitmapIndex is BitmapIndexImpl)) {
			return new PackBitmapIndexRemapper(newIndex);
		}
		PackBitmapIndex prevIndex = ((BitmapIndexImpl)prevBitmapIndex).GetPackBitmapIndex();
		if (!(prevIndex is BasePackBitmapIndex)) {
			return new PackBitmapIndexRemapper(newIndex);
		}
		return new PackBitmapIndexRemapper((BasePackBitmapIndex)prevIndex, newIndex);
	}

	private PackBitmapIndexRemapper(PackBitmapIndex newPackIndex) {
		this.oldPackIndex = null;
		this.newPackIndex = newPackIndex;
		this.inflated = null;
		this.prevToNewMapping = null;
		this.reuseOldBitmapAsIs = false;
	}

	private PackBitmapIndexRemapper(BasePackBitmapIndex oldPackIndex, PackBitmapIndex newPackIndex) {
		this.oldPackIndex = oldPackIndex;
		this.newPackIndex = newPackIndex;
		inflated = new BitSet(newPackIndex.GetObjectCount());
		int[] prevToNewMappingTmp = new int[oldPackIndex.GetObjectCount()];
		bool allPositionsMatch = true;
		for (int pos = 0; pos < prevToNewMappingTmp.Length; pos++) {
			prevToNewMappingTmp[pos] = newPackIndex.FindPosition(oldPackIndex.GetObject(pos));
			if (prevToNewMappingTmp[pos] != pos) {
				allPositionsMatch = false;
			}
		}
		this.reuseOldBitmapAsIs = allPositionsMatch;
		// We do not need it!
		this.prevToNewMapping = allPositionsMatch ? null : prevToNewMappingTmp;
	}

	public virtual int FindPosition(AnyObjectId objectId) {
		return newPackIndex.FindPosition(objectId);
	}

	public virtual ObjectId GetObject(int position) {
		return newPackIndex.GetObject(position);
	}

	public virtual int GetObjectCount() {
		return newPackIndex.GetObjectCount();
	}

	public virtual int GetBaseBitmapCount() {
		return newPackIndex.GetBaseBitmapCount();
	}

	public virtual long GetBaseBitmapSizeInBytes() {
		return newPackIndex.GetBaseBitmapSizeInBytes();
	}

	public virtual int GetXorBitmapCount() {
		return newPackIndex.GetXorBitmapCount();
	}

	public virtual long GetXorBitmapSizeInBytes() {
		return newPackIndex.GetXorBitmapSizeInBytes();
	}

	public virtual EWAHCompressedBitmap OfObjectType(EWAHCompressedBitmap bitmap, int type) {
		return newPackIndex.OfObjectType(bitmap, type);
	}

	internal sealed class Iterator_1 : global::Sharpen.Iterator<PackBitmapIndexRemapper.Entry> {
		internal Iterator_1(PackBitmapIndexRemapper outer_, global::Sharpen.Iterator<BasePackBitmapIndex.StoredBitmap> val_it) {
			this.outer_ = outer_;
			this.val_it = val_it;
		}

		internal PackBitmapIndexRemapper.Entry entry;

		public bool HasNext() {
			while (entry == null && val_it.HasNext()) {
				BasePackBitmapIndex.StoredBitmap sb = val_it.Next();
				if (outer_.newPackIndex.FindPosition(sb) != -1) {
					entry = new PackBitmapIndexRemapper.Entry(sb, sb.GetFlags());
				}
			}
			return entry != null;
		}

		public PackBitmapIndexRemapper.Entry Next() {
			if (!HasNext()) {
				throw new NoSuchElementException();
			}
			PackBitmapIndexRemapper.Entry res = entry;
			entry = null;
			return res;
		}

		public void Remove() {
			throw new System.NotSupportedException();
		}

		internal readonly global::Sharpen.Iterator<BasePackBitmapIndex.StoredBitmap> val_it;

		internal readonly PackBitmapIndexRemapper outer_;
	}

	public virtual global::Sharpen.Iterator<PackBitmapIndexRemapper.Entry> Iterator() {
		if (oldPackIndex == null) {
			return Collections.EmptyList<PackBitmapIndexRemapper.Entry>().Iterator();
		}
		global::Sharpen.Iterator<BasePackBitmapIndex.StoredBitmap> it = oldPackIndex.GetBitmaps().Iterator();
		return new Iterator_1(this, it);
	}

	public virtual EWAHCompressedBitmap GetBitmap(AnyObjectId objectId) {
		EWAHCompressedBitmap bitmap = newPackIndex.GetBitmap(objectId);
		if (bitmap != null || oldPackIndex == null) {
			return bitmap;
		}
		BasePackBitmapIndex.StoredBitmap oldBitmap = oldPackIndex.GetBitmaps().Get(objectId);
		if (oldBitmap == null) {
			return null;
		}
		if (newPackIndex.FindPosition(objectId) == -1) {
			return null;
		}
		if (reuseOldBitmapAsIs) {
			return oldBitmap.GetBitmap();
		}
		inflated.Clear();
		EWAHCompressedBitmap oldEWAHBitmap = oldBitmap.GetBitmapWithoutCaching();
		if (oldEWAHBitmap.SizeInBits() > oldPackIndex.GetObjectCount()) {
			throw new System.InvalidOperationException(Strings.Format("Bitmap from old index has %d bits but index has only %d objects (new index has %d objects)", oldEWAHBitmap.SizeInBits(), oldPackIndex.GetObjectCount(), newPackIndex.GetObjectCount()));
		}
		for (IntIterator i = oldEWAHBitmap.IntIterator(); i.HasNext(); ) {
			inflated.Set(prevToNewMapping[i.Next()]);
		}
		bitmap = inflated.ToEWAHCompressedBitmap();
		bitmap.Trim();
		return bitmap;
	}

	/* An entry in the old PackBitmapIndex. */
	public sealed class Entry : ObjectId {
		internal readonly int flags;

		internal Entry(AnyObjectId src, int flags) : base(src) {
			this.flags = flags;
		}

		/*
		 * Get flags
		 *
		 * @return the flags associated with the bitmap.
		 */
		public int GetFlags() {
			return flags;
		}
	}

	public virtual int GetBitmapCount() {
		// The count is only useful for the end index, not the remapper.
		return 0;
	}
}
