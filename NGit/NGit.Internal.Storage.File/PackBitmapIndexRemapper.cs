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
using IBitmapIndex = NGit.IBitmapIndex;
using ObjectId = NGit.ObjectId;

/// <summary>
/// A PackBitmapIndex that remaps the bitmaps in the previous index to the
/// positions in the new pack index. Note, unlike typical PackBitmapIndex
/// implementations this implementation is not thread safe, as it is intended to
/// be used with a PackBitmapIndexBuilder, which is also not thread safe.
/// </summary>
public class PackBitmapIndexRemapper : IPackBitmapIndex, Iterable<PackBitmapIndexRemapper.Entry> {
	private readonly BasePackBitmapIndex oldPackIndex;

	internal readonly IPackBitmapIndex newPackIndex;

	private readonly BitSet inflated;

	private readonly int[] prevToNewMapping;

	private readonly bool reuseOldBitmapAsIs;

	/// <summary>
	/// A PackBitmapIndex that maps the positions in the prevBitmapIndex to the
	/// ones in the newIndex.
	/// </summary>
	/// <param name="prevBitmapIndex">the bitmap index with the old mapping.</param>
	/// <param name="newIndex">the bitmap index with the new mapping.</param>
	/// <returns>a bitmap index that attempts to do the mapping between the two.</returns>
	public static PackBitmapIndexRemapper NewPackBitmapIndex(IBitmapIndex prevBitmapIndex, IPackBitmapIndex newIndex) {
		if (!(prevBitmapIndex is BitmapIndexImpl)) {
			return new PackBitmapIndexRemapper(newIndex);
		}
		IPackBitmapIndex prevIndex = ((BitmapIndexImpl)prevBitmapIndex).PackBitmapIndex;
		if (!(prevIndex is BasePackBitmapIndex)) {
			return new PackBitmapIndexRemapper(newIndex);
		}
		return new PackBitmapIndexRemapper((BasePackBitmapIndex)prevIndex, newIndex);
	}

	private PackBitmapIndexRemapper(IPackBitmapIndex newPackIndex) {
		this.oldPackIndex = null;
		this.newPackIndex = newPackIndex;
		this.inflated = null;
		this.prevToNewMapping = null;
		this.reuseOldBitmapAsIs = false;
	}

	private PackBitmapIndexRemapper(BasePackBitmapIndex oldPackIndex, IPackBitmapIndex newPackIndex) {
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

	public virtual int BaseBitmapCount => newPackIndex.BaseBitmapCount;

	public virtual long BaseBitmapSizeInBytes => newPackIndex.BaseBitmapSizeInBytes;

	public virtual int XorBitmapCount => newPackIndex.XorBitmapCount;

	public virtual long XorBitmapSizeInBytes => newPackIndex.XorBitmapSizeInBytes;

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
					entry = new PackBitmapIndexRemapper.Entry(sb, sb.Flags);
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
		global::Sharpen.Iterator<BasePackBitmapIndex.StoredBitmap> it = oldPackIndex.Bitmaps.Iterator();
		return new Iterator_1(this, it);
	}

	public virtual EWAHCompressedBitmap GetBitmap(AnyObjectId objectId) {
		EWAHCompressedBitmap bitmap = newPackIndex.GetBitmap(objectId);
		if (bitmap != null || oldPackIndex == null) {
			return bitmap;
		}
		BasePackBitmapIndex.StoredBitmap oldBitmap = oldPackIndex.Bitmaps.Get(objectId);
		if (oldBitmap == null) {
			return null;
		}
		if (newPackIndex.FindPosition(objectId) == -1) {
			return null;
		}
		if (reuseOldBitmapAsIs) {
			return oldBitmap.Bitmap;
		}
		inflated.Clear();
		EWAHCompressedBitmap oldEWAHBitmap = oldBitmap.BitmapWithoutCaching;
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

	/// <summary>An entry in the old PackBitmapIndex.</summary>
	public sealed class Entry : ObjectId {
		internal readonly int flags;

		internal Entry(AnyObjectId src, int flags) : base(src) {
			this.flags = flags;
		}

		/// <summary>Get flags</summary>
		/// <value>the flags associated with the bitmap.</value>
		public int Flags => flags;
	}

	public virtual int GetBitmapCount() {
		// The count is only useful for the end index, not the remapper.
		return 0;
	}
}
