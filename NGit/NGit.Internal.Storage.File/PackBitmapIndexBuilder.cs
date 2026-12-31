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
using Constants = NGit.Constants;
using IBitmapIndex = NGit.IBitmapIndex;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;

/// <summary>
/// Helper for constructing
/// <see cref="IPackBitmapIndex"/>es.
/// </summary>
public class PackBitmapIndexBuilder : BasePackBitmapIndex {
	[Sharpen.JavaName("MAX_XOR_OFFSET_SEARCH")] private const int MaxXorOffsetSearch = 10;

	private readonly EWAHCompressedBitmap commits;

	private readonly EWAHCompressedBitmap trees;

	private readonly EWAHCompressedBitmap blobs;

	private readonly EWAHCompressedBitmap tags;

	private readonly global::NGit.Util.BlockList<PackBitmapIndexBuilder.PositionEntry> byOffset;

	private readonly ArrayDeque<BasePackBitmapIndex.StoredBitmap> bitmapsToWriteXorBuffer = new ArrayDeque<BasePackBitmapIndex.StoredBitmap>();

	private List<PackBitmapIndexBuilder.StoredEntry> bitmapsToWrite = new ArrayList<PackBitmapIndexBuilder.StoredEntry>();

	internal readonly global::NGit.ObjectIdOwnerMap<PackBitmapIndexBuilder.PositionEntry> positionEntries = new global::NGit.ObjectIdOwnerMap<PackBitmapIndexBuilder.PositionEntry>();

	/// <summary>
	/// Creates a PackBitmapIndex used for building the contents of an index
	/// file.
	/// </summary>
	/// <param name="objects">
	/// objects sorted by name. The list must be initially sorted by
	///            ObjectId (name); it will be resorted in place.
	/// </param>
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
			int type = objects.Get(i).Type;
			switch (type) {
			case Constants.ObjCommit:
				commits.Set(i);
				break;
			case Constants.ObjTree:
				trees.Set(i);
				break;
			case Constants.ObjBlob:
				blobs.Set(i);
				break;
			case Constants.ObjTag:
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
		Collections.Sort<ObjectToPack>(entries, new ComparatorLambda<ObjectToPack>((a, b) => Long.Signum(a.Offset - b.Offset)));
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

	/// <summary>Get set of objects included in the pack.</summary>
	/// <value>set of objects included in the pack.</value>
	public virtual global::NGit.ObjectIdOwnerMap<global::NGit.ObjectIdOwnerMap.Entry> ObjectSet {
		get {
			global::NGit.ObjectIdOwnerMap<global::NGit.ObjectIdOwnerMap.Entry> r = new global::NGit.ObjectIdOwnerMap<global::NGit.ObjectIdOwnerMap.Entry>();
			foreach (PackBitmapIndexBuilder.PositionEntry e in byOffset) {
				r.Add<global::NGit.ObjectIdOwnerMap.Entry>(new Entry_1(this, e));
			}
			return r;
		}
	}

	/// <summary>Stores the bitmap for the objectId.</summary>
	/// <param name="objectId">the object id key for the bitmap.</param>
	/// <param name="bitmap">the bitmap</param>
	/// <param name="flags">the flags to be stored with the bitmap</param>
	public virtual void AddBitmap(AnyObjectId objectId, IBitmapIndex.IBitmap bitmap, int flags) {
		AddBitmap(objectId, bitmap.RetrieveCompressed(), flags);
	}

	/// <summary>
	/// Processes a commit and prepares its bitmap to write to the bitmap index
	/// file.
	/// </summary>
	/// <param name="c">the commit corresponds to the bitmap.</param>
	/// <param name="bitmap">the bitmap to be written.</param>
	/// <param name="flags">the flags of the commit.</param>
	public virtual void ProcessBitmapForWrite(BitmapCommit c, IBitmapIndex.IBitmap bitmap, int flags) {
		EWAHCompressedBitmap compressed = bitmap.RetrieveCompressed();
		compressed.Trim();
		BasePackBitmapIndex.StoredBitmap newest = new BasePackBitmapIndex.StoredBitmap(c, compressed, null, flags);
		bitmapsToWriteXorBuffer.Add(newest);
		if (bitmapsToWriteXorBuffer.Size() > MaxXorOffsetSearch) {
			bitmapsToWrite.Add(GenerateStoredEntry(bitmapsToWriteXorBuffer.PollFirst()));
		}
		if (c.IsAddToIndex) {
			// The Bitmap map in the base class is used to make revwalks
			// efficient, so only add bitmaps that keep it efficient without
			// bloating memory.
			AddBitmap(c, bitmap, flags);
		}
	}

	private PackBitmapIndexBuilder.StoredEntry GenerateStoredEntry(BasePackBitmapIndex.StoredBitmap bitmapToWrite) {
		int bestXorOffset = 0;
		EWAHCompressedBitmap bestBitmap = bitmapToWrite.Bitmap;
		int offset = 1;
		foreach (BasePackBitmapIndex.StoredBitmap curr in bitmapsToWriteXorBuffer) {
			EWAHCompressedBitmap bitmap = curr.Bitmap.Xor(bitmapToWrite.Bitmap);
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
		PackBitmapIndexBuilder.StoredEntry result = new PackBitmapIndexBuilder.StoredEntry(entry, entry.idxPosition, bestBitmap, bestXorOffset, bitmapToWrite.Flags);
		return result;
	}

	/// <summary>Stores the bitmap for the objectId.</summary>
	/// <param name="objectId">the object id key for the bitmap.</param>
	/// <param name="bitmap">the bitmap</param>
	/// <param name="flags">the flags to be stored with the bitmap</param>
	public virtual void AddBitmap(AnyObjectId objectId, EWAHCompressedBitmap bitmap, int flags) {
		bitmap.Trim();
		BasePackBitmapIndex.StoredBitmap result = new BasePackBitmapIndex.StoredBitmap(objectId, bitmap, null, flags);
		Bitmaps.Add<BasePackBitmapIndex.StoredBitmap>(result);
	}

	public override EWAHCompressedBitmap OfObjectType(EWAHCompressedBitmap bitmap, int type) {
		switch (type) {
		case Constants.ObjBlob:
			return Blobs.And(bitmap);
		case Constants.ObjTree:
			return Trees.And(bitmap);
		case Constants.ObjCommit:
			return Commits.And(bitmap);
		case Constants.ObjTag:
			return Tags.And(bitmap);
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

	/// <summary>Get the commit object bitmap.</summary>
	/// <value>the commit object bitmap.</value>
	public virtual EWAHCompressedBitmap Commits => commits;

	/// <summary>Get the tree object bitmap.</summary>
	/// <value>the tree object bitmap.</value>
	public virtual EWAHCompressedBitmap Trees => trees;

	/// <summary>Get the blob object bitmap.</summary>
	/// <value>the blob object bitmap.</value>
	public virtual EWAHCompressedBitmap Blobs => blobs;

	/// <summary>Get the tag object bitmap.</summary>
	/// <value>the tag object bitmap.</value>
	public virtual EWAHCompressedBitmap Tags => tags;

	/// <summary>Get the index storage options.</summary>
	/// <value>the index storage options.</value>
	public virtual int Options => PackBitmapIndexV1.OptFull;

	public override int GetBitmapCount() {
		return bitmapsToWriteXorBuffer.Size() + bitmapsToWrite.Size();
	}

	/// <summary>Remove all the bitmaps entries added.</summary>
	/// <param name="size">the expected number of bitmap entries to be written.</param>
	public virtual void ResetBitmaps(int size) {
		Bitmaps.Clear();
		bitmapsToWrite = new ArrayList<PackBitmapIndexBuilder.StoredEntry>(size);
	}

	public override int GetObjectCount() {
		return byOffset.Size();
	}

	/// <summary>Get list of xor compressed entries that need to be written.</summary>
	/// <returns>a list of the xor compressed entries.</returns>
	public virtual List<PackBitmapIndexBuilder.StoredEntry> GetCompressedBitmaps() {
		while (!bitmapsToWriteXorBuffer.IsEmpty()) {
			bitmapsToWrite.Add(GenerateStoredEntry(bitmapsToWriteXorBuffer.PollFirst()));
		}
		List<PackBitmapIndexBuilder.StoredEntry> bitmapsToReturn = new ArrayList<PackBitmapIndexBuilder.StoredEntry>(bitmapsToWrite);
		Collections.Reverse(bitmapsToReturn);
		return bitmapsToReturn;
	}

	/// <summary>Data object for the on disk representation of a bitmap entry.</summary>
	public sealed class StoredEntry {
		internal readonly global::NGit.ObjectId objectId;

		internal readonly long idxPosition;

		internal readonly EWAHCompressedBitmap bitmap;

		internal readonly int xorOffset;

		internal readonly int flags;

		/// <summary>Create a StoredEntry</summary>
		/// <param name="objectId">objectId of the object associated with the bitmap</param>
		/// <param name="idxPosition">
		/// position of this object into the pack index (i.e. sorted
		///            by sha1)
		/// </param>
		/// <param name="bitmap">bitmap associated with this object</param>
		/// <param name="xorOffset">
		/// offset of the bitmap against which this bitmap is
		///            xor-compressed. If 0, then this bitmap is not
		///            xor-compressed against any other bitmap
		/// </param>
		/// <param name="flags">flags for this bitmap</param>
		public StoredEntry(global::NGit.ObjectId objectId, long idxPosition, EWAHCompressedBitmap bitmap, int xorOffset, int flags) {
			this.objectId = objectId;
			this.idxPosition = idxPosition;
			this.bitmap = bitmap;
			this.xorOffset = xorOffset;
			this.flags = flags;
		}

		/// <summary>Get the bitmap</summary>
		/// <value>the bitmap</value>
		public EWAHCompressedBitmap Bitmap => bitmap;

		/// <summary>Get the xorOffset</summary>
		/// <value>the xorOffset</value>
		public int XorOffset => xorOffset;

		/// <summary>Get the flags</summary>
		/// <value>the flags</value>
		public int Flags => flags;

		/// <summary>
		/// The position of the object with this bitmap in the primary
		///         index (i.e. ordered by sha1)
		/// </summary>
		/// <value>
		/// the position of the object with this bitmap in the primary
		///         index (i.e. ordered by sha1)
		/// </value>
		public long IdxPosition => idxPosition;

		/// <summary>The objectId of the object associated with this bitmap</summary>
		/// <value>the objectId of the object associated with this bitmap</value>
		public global::NGit.ObjectId ObjectId => objectId;
	}

	internal sealed class PositionEntry : global::NGit.ObjectIdOwnerMap.Entry {
		internal readonly int idxPosition;

		internal int ridxPosition;

		internal PositionEntry(AnyObjectId objectId, int idxPosition) : base(objectId) {
			this.idxPosition = idxPosition;
		}
	}
}
