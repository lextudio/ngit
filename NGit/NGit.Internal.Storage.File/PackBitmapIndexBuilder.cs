/*
 * Copyright (C) 2012, Google Inc. and others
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
using BitmapCommit = NGit.Internal.Storage.Pack.BitmapCommit;
using BitmapIndex = NGit.BitmapIndex;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;

/*
 * Helper for constructing
 * {@link org.eclipse.jgit.internal.storage.file.PackBitmapIndex}es.
 */
public class PackBitmapIndexBuilder : BasePackBitmapIndex {
	private const int MAX_XOR_OFFSET_SEARCH = 10;

	private readonly EWAHCompressedBitmap commits;

	private readonly EWAHCompressedBitmap trees;

	private readonly EWAHCompressedBitmap blobs;

	private readonly EWAHCompressedBitmap tags;

	private readonly global::NGit.Util.BlockList<PackBitmapIndexBuilder.PositionEntry> byOffset;

	private readonly ArrayDeque<BasePackBitmapIndex.StoredBitmap> bitmapsToWriteXorBuffer = new ArrayDeque<BasePackBitmapIndex.StoredBitmap>();

	private List<PackBitmapIndexBuilder.StoredEntry> bitmapsToWrite = new ArrayList<PackBitmapIndexBuilder.StoredEntry>();

	internal readonly global::NGit.ObjectIdOwnerMap<PackBitmapIndexBuilder.PositionEntry> positionEntries = new global::NGit.ObjectIdOwnerMap<PackBitmapIndexBuilder.PositionEntry>();

	/*
	 * Creates a PackBitmapIndex used for building the contents of an index
	 * file.
	 *
	 * @param objects
	 *            objects sorted by name. The list must be initially sorted by
	 *            ObjectId (name); it will be resorted in place.
	 */
	public PackBitmapIndexBuilder(List<ObjectToPack> objects) : base(new global::NGit.ObjectIdOwnerMap<BasePackBitmapIndex.StoredBitmap>()) {
		byOffset = new global::NGit.Util.BlockList<PackBitmapIndexBuilder.PositionEntry>(objects.Size());
		SortByOffsetAndIndex(byOffset, positionEntries, objects);
		// 64 objects fit in a single long word (64 bits).
		// On average a repository is 30% commits, 30% trees, 30% blobs.
		// Initialize bitmap capacity for worst case to minimize growing.
		int sizeInWords = JavaMath.Max(4, byOffset.Size() / 64 / 3);
		commits = new EWAHCompressedBitmap(sizeInWords);
		trees = new EWAHCompressedBitmap(sizeInWords);
		blobs = new EWAHCompressedBitmap(sizeInWords);
		tags = new EWAHCompressedBitmap(sizeInWords);
		for (int i = 0; i < objects.Size(); i++) {
			int type = objects.Get(i).GetType();
			switch (type) {
			case Constants.OBJ_COMMIT:
				commits.Set(i);
				break;
			case Constants.OBJ_TREE:
				trees.Set(i);
				break;
			case Constants.OBJ_BLOB:
				blobs.Set(i);
				break;
			case Constants.OBJ_TAG:
				tags.Set(i);
				break;
			default:
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().badObjectType, Strings.ValueOf(type)));
			}
		}
		commits.Trim();
		trees.Trim();
		blobs.Trim();
		tags.Trim();
	}

	private static void SortByOffsetAndIndex(global::NGit.Util.BlockList<PackBitmapIndexBuilder.PositionEntry> byOffset, global::NGit.ObjectIdOwnerMap<PackBitmapIndexBuilder.PositionEntry> positionEntries, List<ObjectToPack> entries) {
		for (int i = 0; i < entries.Size(); i++) {
			positionEntries.Add<PackBitmapIndexBuilder.PositionEntry>(new PackBitmapIndexBuilder.PositionEntry(entries.Get(i), i));
		}
		Collections.Sort<ObjectToPack>(entries, new ComparatorLambda<ObjectToPack>((a, b) => Long.Signum(a.GetOffset() - b.GetOffset())));
		for (int i = 0; i < entries.Size(); i++) {
			PackBitmapIndexBuilder.PositionEntry e = positionEntries.Get(entries.Get(i));
			e.ridxPosition = i;
			byOffset.Add(e);
		}
	}

	internal sealed class Entry_1 : global::NGit.ObjectIdOwnerMap.Entry {
		internal Entry_1(PackBitmapIndexBuilder outer_, AnyObjectId base0_) : base(base0_) {
			this.outer_ = outer_;
		}

		internal readonly PackBitmapIndexBuilder outer_;
	}

	/*
	 * Get set of objects included in the pack.
	 *
	 * @return set of objects included in the pack.
	 */
	public virtual global::NGit.ObjectIdOwnerMap<global::NGit.ObjectIdOwnerMap.Entry> GetObjectSet() {
		global::NGit.ObjectIdOwnerMap<global::NGit.ObjectIdOwnerMap.Entry> r = new global::NGit.ObjectIdOwnerMap<global::NGit.ObjectIdOwnerMap.Entry>();
		foreach (PackBitmapIndexBuilder.PositionEntry e in byOffset) {
			r.Add<global::NGit.ObjectIdOwnerMap.Entry>(new Entry_1(this, e));
		}
		return r;
	}

	/*
	 * Stores the bitmap for the objectId.
	 *
	 * @param objectId
	 *            the object id key for the bitmap.
	 * @param bitmap
	 *            the bitmap
	 * @param flags
	 *            the flags to be stored with the bitmap
	 */
	public virtual void AddBitmap(AnyObjectId objectId, BitmapIndex.Bitmap bitmap, int flags) {
		AddBitmap(objectId, bitmap.RetrieveCompressed(), flags);
	}

	/*
	 * Processes a commit and prepares its bitmap to write to the bitmap index
	 * file.
	 *
	 * @param c
	 *            the commit corresponds to the bitmap.
	 * @param bitmap
	 *            the bitmap to be written.
	 * @param flags
	 *            the flags of the commit.
	 */
	public virtual void ProcessBitmapForWrite(BitmapCommit c, BitmapIndex.Bitmap bitmap, int flags) {
		EWAHCompressedBitmap compressed = bitmap.RetrieveCompressed();
		compressed.Trim();
		BasePackBitmapIndex.StoredBitmap newest = new BasePackBitmapIndex.StoredBitmap(c, compressed, null, flags);
		bitmapsToWriteXorBuffer.Add(newest);
		if (bitmapsToWriteXorBuffer.Size() > MAX_XOR_OFFSET_SEARCH) {
			bitmapsToWrite.Add(GenerateStoredEntry(bitmapsToWriteXorBuffer.PollFirst()));
		}
		if (c.IsAddToIndex()) {
			// The Bitmap map in the base class is used to make revwalks
			// efficient, so only add bitmaps that keep it efficient without
			// bloating memory.
			AddBitmap(c, bitmap, flags);
		}
	}

	private PackBitmapIndexBuilder.StoredEntry GenerateStoredEntry(BasePackBitmapIndex.StoredBitmap bitmapToWrite) {
		int bestXorOffset = 0;
		EWAHCompressedBitmap bestBitmap = bitmapToWrite.GetBitmap();
		int offset = 1;
		foreach (BasePackBitmapIndex.StoredBitmap curr in bitmapsToWriteXorBuffer) {
			EWAHCompressedBitmap bitmap = curr.GetBitmap().Xor(bitmapToWrite.GetBitmap());
			if (bitmap.SizeInBytes() < bestBitmap.SizeInBytes()) {
				bestBitmap = bitmap;
				bestXorOffset = offset;
			}
			offset++;
		}
		PackBitmapIndexBuilder.PositionEntry entry = positionEntries.Get(bitmapToWrite);
		if (entry == null) {
			throw new System.InvalidOperationException();
		}
		bestBitmap.Trim();
		PackBitmapIndexBuilder.StoredEntry result = new PackBitmapIndexBuilder.StoredEntry(entry, entry.idxPosition, bestBitmap, bestXorOffset, bitmapToWrite.GetFlags());
		return result;
	}

	/*
	 * Stores the bitmap for the objectId.
	 *
	 * @param objectId
	 *            the object id key for the bitmap.
	 * @param bitmap
	 *            the bitmap
	 * @param flags
	 *            the flags to be stored with the bitmap
	 */
	public virtual void AddBitmap(AnyObjectId objectId, EWAHCompressedBitmap bitmap, int flags) {
		bitmap.Trim();
		BasePackBitmapIndex.StoredBitmap result = new BasePackBitmapIndex.StoredBitmap(objectId, bitmap, null, flags);
		GetBitmaps().Add<BasePackBitmapIndex.StoredBitmap>(result);
	}

	public override EWAHCompressedBitmap OfObjectType(EWAHCompressedBitmap bitmap, int type) {
		switch (type) {
		case Constants.OBJ_BLOB:
			return GetBlobs().And(bitmap);
		case Constants.OBJ_TREE:
			return GetTrees().And(bitmap);
		case Constants.OBJ_COMMIT:
			return GetCommits().And(bitmap);
		case Constants.OBJ_TAG:
			return GetTags().And(bitmap);
		}
		throw new System.ArgumentException();
	}

	public override int FindPosition(AnyObjectId objectId) {
		PackBitmapIndexBuilder.PositionEntry entry = positionEntries.Get(objectId);
		if (entry == null) {
			return -1;
		}
		return entry.ridxPosition;
	}

	public override ObjectId GetObject(int position) {
		ObjectId objectId = byOffset.Get(position);
		if (objectId == null) {
			throw new System.ArgumentException();
		}
		return objectId;
	}

	/*
	 * Get the commit object bitmap.
	 *
	 * @return the commit object bitmap.
	 */
	public virtual EWAHCompressedBitmap GetCommits() {
		return commits;
	}

	/*
	 * Get the tree object bitmap.
	 *
	 * @return the tree object bitmap.
	 */
	public virtual EWAHCompressedBitmap GetTrees() {
		return trees;
	}

	/*
	 * Get the blob object bitmap.
	 *
	 * @return the blob object bitmap.
	 */
	public virtual EWAHCompressedBitmap GetBlobs() {
		return blobs;
	}

	/*
	 * Get the tag object bitmap.
	 *
	 * @return the tag object bitmap.
	 */
	public virtual EWAHCompressedBitmap GetTags() {
		return tags;
	}

	/*
	 * Get the index storage options.
	 *
	 * @return the index storage options.
	 */
	public virtual int GetOptions() {
		return PackBitmapIndexV1.OPT_FULL;
	}

	public override int GetBitmapCount() {
		return bitmapsToWriteXorBuffer.Size() + bitmapsToWrite.Size();
	}

	/*
	 * Remove all the bitmaps entries added.
	 *
	 * @param size
	 *            the expected number of bitmap entries to be written.
	 */
	public virtual void ResetBitmaps(int size) {
		GetBitmaps().Clear();
		bitmapsToWrite = new ArrayList<PackBitmapIndexBuilder.StoredEntry>(size);
	}

	public override int GetObjectCount() {
		return byOffset.Size();
	}

	/*
	 * Get list of xor compressed entries that need to be written.
	 *
	 * @return a list of the xor compressed entries.
	 */
	public virtual List<PackBitmapIndexBuilder.StoredEntry> GetCompressedBitmaps() {
		while (!bitmapsToWriteXorBuffer.IsEmpty()) {
			bitmapsToWrite.Add(GenerateStoredEntry(bitmapsToWriteXorBuffer.PollFirst()));
		}
		List<PackBitmapIndexBuilder.StoredEntry> bitmapsToReturn = new ArrayList<PackBitmapIndexBuilder.StoredEntry>(bitmapsToWrite);
		Collections.Reverse(bitmapsToReturn);
		return bitmapsToReturn;
	}

	/* Data object for the on disk representation of a bitmap entry. */
	public sealed class StoredEntry {
		internal readonly ObjectId objectId;

		internal readonly long idxPosition;

		internal readonly EWAHCompressedBitmap bitmap;

		internal readonly int xorOffset;

		internal readonly int flags;

		/*
		 * Create a StoredEntry
		 *
		 * @param objectId
		 *            objectId of the object associated with the bitmap
		 * @param idxPosition
		 *            position of this object into the pack index (i.e. sorted
		 *            by sha1)
		 * @param bitmap
		 *            bitmap associated with this object
		 * @param xorOffset
		 *            offset of the bitmap against which this bitmap is
		 *            xor-compressed. If 0, then this bitmap is not
		 *            xor-compressed against any other bitmap
		 * @param flags
		 *            flags for this bitmap
		 */
		public StoredEntry(ObjectId objectId, long idxPosition, EWAHCompressedBitmap bitmap, int xorOffset, int flags) {
			this.objectId = objectId;
			this.idxPosition = idxPosition;
			this.bitmap = bitmap;
			this.xorOffset = xorOffset;
			this.flags = flags;
		}

		/*
		 * Get the bitmap
		 *
		 * @return the bitmap
		 */
		public EWAHCompressedBitmap GetBitmap() {
			return bitmap;
		}

		/*
		 * Get the xorOffset
		 *
		 * @return the xorOffset
		 */
		public int GetXorOffset() {
			return xorOffset;
		}

		/*
		 * Get the flags
		 *
		 * @return the flags
		 */
		public int GetFlags() {
			return flags;
		}

		/*
		 * @return the position of the object with this bitmap in the primary
		 *         index (i.e. ordered by sha1)
		 */
		public long GetIdxPosition() {
			return idxPosition;
		}

		/*
		 * @return the objectId of the object associated with this bitmap
		 */
		public ObjectId GetObjectId() {
			return objectId;
		}
	}

	internal sealed class PositionEntry : global::NGit.ObjectIdOwnerMap.Entry {
		internal readonly int idxPosition;

		internal int ridxPosition;

		internal PositionEntry(AnyObjectId objectId, int idxPosition) : base(objectId) {
			this.idxPosition = idxPosition;
		}
	}
}
