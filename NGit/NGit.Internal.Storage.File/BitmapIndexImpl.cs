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
using BitmapObject = NGit.BitmapObject;
using Constants = NGit.Constants;
using IBitmapIndex = NGit.IBitmapIndex;
using JGitText = NGit.Internal.JGitText;

/// <summary>A compressed bitmap representation of the entire object graph.</summary>
public class BitmapIndexImpl : IBitmapIndex {
	[Sharpen.JavaName("EXTRA_BITS")] private const int ExtraBits = 10 * 1024;

	internal readonly IPackBitmapIndex packIndex;

	internal readonly BitmapIndexImpl.MutableBitmapIndex mutableIndex;

	internal readonly int indexObjectCount;

	private IBitmapIndex.IBitmapLookupListener listener = IBitmapIndex.IBitmapLookupListener.Noop;

	/// <summary>Creates a BitmapIndex that is back by Compressed bitmaps.</summary>
	/// <param name="packIndex">the bitmap index for the pack.</param>
	public BitmapIndexImpl(IPackBitmapIndex packIndex) {
		this.packIndex = packIndex;
		mutableIndex = new BitmapIndexImpl.MutableBitmapIndex();
		indexObjectCount = packIndex.GetObjectCount();
	}

	internal virtual IPackBitmapIndex PackBitmapIndex => packIndex;

	public virtual BitmapIndexImpl.CompressedBitmap GetBitmap(AnyObjectId objectId) {
		EWAHCompressedBitmap compressed = packIndex.GetBitmap(objectId);
		if (compressed == null) {
			listener.OnBitmapNotFound(objectId);
			return null;
		}
		listener.OnBitmapFound(objectId);
		return new BitmapIndexImpl.CompressedBitmap(compressed, this);
	}

	public virtual BitmapIndexImpl.CompressedBitmapBuilder NewBitmapBuilder() {
		return new BitmapIndexImpl.CompressedBitmapBuilder(this);
	}

	public virtual void AddBitmapLookupListener(IBitmapIndex.IBitmapLookupListener l) {
		if (l == null) {
			throw new System.ArgumentException(JGitText.Get().bitmapUseNoopNoListener);
		}
		this.listener = l;
	}

	internal virtual int FindPosition(AnyObjectId objectId) {
		int position = packIndex.FindPosition(objectId);
		if (position < 0) {
			position = mutableIndex.FindPosition(objectId);
			if (position >= 0) {
				position += indexObjectCount;
			}
		}
		return position;
	}

	internal virtual int FindOrInsert(AnyObjectId objectId, int type) {
		int position = FindPosition(objectId);
		if (position < 0) {
			position = mutableIndex.FindOrInsert(objectId, type);
			position += indexObjectCount;
		}
		return position;
	}

	/// <summary>
	/// A bitset for representing small changes (set/remove individual bits)
	/// relative to an existing EWAH bitmap. Executing bit-vector operations will
	/// materialize the changes into a fresh EWAH bitmap
	/// </summary>
	internal sealed class ComboBitset {
		internal InflatingBitSet inflatingBitmap;

		internal BitSet toAdd;

		internal BitSet toRemove;

		internal ComboBitset() : this(new EWAHCompressedBitmap()) {
		}

		internal ComboBitset(EWAHCompressedBitmap bitmap) {
			this.inflatingBitmap = new InflatingBitSet(bitmap);
		}

		internal EWAHCompressedBitmap Combine() {
			EWAHCompressedBitmap toAddCompressed = null;
			if (toAdd != null) {
				toAddCompressed = toAdd.ToEWAHCompressedBitmap();
				toAdd = null;
			}
			EWAHCompressedBitmap toRemoveCompressed = null;
			if (toRemove != null) {
				toRemoveCompressed = toRemove.ToEWAHCompressedBitmap();
				toRemove = null;
			}
			if (toAddCompressed != null) {
				Or(toAddCompressed);
			}
			if (toRemoveCompressed != null) {
				AndNot(toRemoveCompressed);
			}
			return inflatingBitmap.Bitmap;
		}

		/* In-place or operation */
		internal void Or(EWAHCompressedBitmap inbits) {
			if (toRemove != null) {
				Combine();
			}
			inflatingBitmap = inflatingBitmap.Or(inbits);
		}

		/* In-place andNot operation */
		internal void AndNot(EWAHCompressedBitmap inbits) {
			if (toAdd != null || toRemove != null) {
				Combine();
			}
			inflatingBitmap = inflatingBitmap.AndNot(inbits);
		}

		/* In-place xor operation. */
		internal void Xor(EWAHCompressedBitmap inbits) {
			if (toAdd != null || toRemove != null) {
				Combine();
			}
			inflatingBitmap = inflatingBitmap.Xor(inbits);
		}

		internal bool Contains(int position) {
			if (toRemove != null && toRemove.Get(position)) {
				return false;
			}
			if (toAdd != null && toAdd.Get(position)) {
				return true;
			}
			return inflatingBitmap.Contains(position);
		}

		internal void Remove(int position) {
			if (toAdd != null) {
				toAdd.Clear(position);
			}
			if (inflatingBitmap.MaybeContains(position)) {
				if (toRemove == null) {
					toRemove = new BitSet(position + ExtraBits);
				}
				toRemove.Set(position);
			}
		}

		internal void Set(int position) {
			if (toRemove != null) {
				toRemove.Clear(position);
			}
			if (toAdd == null) {
				toAdd = new BitSet(position + ExtraBits);
			}
			toAdd.Set(position);
		}
	}

	public sealed class CompressedBitmapBuilder : IBitmapIndex.IBitmapBuilder {
		internal BitmapIndexImpl.ComboBitset bitset;

		internal readonly BitmapIndexImpl bitmapIndex;

		internal CompressedBitmapBuilder(BitmapIndexImpl bitmapIndex) {
			this.bitset = new BitmapIndexImpl.ComboBitset();
			this.bitmapIndex = bitmapIndex;
		}

		public bool Contains(AnyObjectId objectId) {
			int position = bitmapIndex.FindPosition(objectId);
			return 0 <= position && bitset.Contains(position);
		}

		public IBitmapIndex.IBitmapBuilder AddObject(AnyObjectId objectId, int type) {
			bitset.Set(bitmapIndex.FindOrInsert(objectId, type));
			return this;
		}

		public void Remove(AnyObjectId objectId) {
			int position = bitmapIndex.FindPosition(objectId);
			if (0 <= position) {
				bitset.Remove(position);
			}
		}

		public BitmapIndexImpl.CompressedBitmapBuilder Or(IBitmapIndex.IBitmap other) {
			bitset.Or(EwahBitmap(other));
			return this;
		}

		public BitmapIndexImpl.CompressedBitmapBuilder AndNot(IBitmapIndex.IBitmap other) {
			bitset.AndNot(EwahBitmap(other));
			return this;
		}

		public BitmapIndexImpl.CompressedBitmapBuilder Xor(IBitmapIndex.IBitmap other) {
			bitset.Xor(EwahBitmap(other));
			return this;
		}

		/// <returns>the fully built immutable bitmap</returns>
		public BitmapIndexImpl.CompressedBitmap Build() {
			return new BitmapIndexImpl.CompressedBitmap(bitset.Combine(), bitmapIndex);
		}

		public global::Sharpen.Iterator<BitmapObject> Iterator() {
			return Build().Iterator();
		}

		public int Cardinality() {
			return bitset.Combine().Cardinality();
		}

		public bool RemoveAllOrNone(IPackBitmapIndex index) {
			if (!bitmapIndex.packIndex.Equals(index)) {
				return false;
			}
			EWAHCompressedBitmap curr = bitset.Combine().Xor(BitmapIndexImpl.Ones(bitmapIndex.indexObjectCount));
			IntIterator ii = curr.IntIterator();
			if (ii.HasNext() && ii.Next() < bitmapIndex.indexObjectCount) {
				return false;
			}
			bitset = new BitmapIndexImpl.ComboBitset(curr);
			return true;
		}

		public BitmapIndexImpl BitmapIndex => bitmapIndex;

		public EWAHCompressedBitmap RetrieveCompressed() {
			return Build().RetrieveCompressed();
		}

		internal EWAHCompressedBitmap EwahBitmap(IBitmapIndex.IBitmap other) {
			if (other is BitmapIndexImpl.CompressedBitmap) {
				BitmapIndexImpl.CompressedBitmap b = (BitmapIndexImpl.CompressedBitmap)other;
				if (b.bitmapIndex != bitmapIndex) {
					throw new System.ArgumentException();
				}
				return b.bitmap;
			}
			if (other is BitmapIndexImpl.CompressedBitmapBuilder) {
				BitmapIndexImpl.CompressedBitmapBuilder b = (BitmapIndexImpl.CompressedBitmapBuilder)other;
				if (b.bitmapIndex != bitmapIndex) {
					throw new System.ArgumentException();
				}
				return b.bitset.Combine();
			}
			throw new System.ArgumentException();
		}

		IBitmapIndex.IBitmapBuilder IBitmapIndex.IBitmapBuilder.AndNot(IBitmapIndex.IBitmap a0) {
			return AndNot(a0);
		}

		IBitmapIndex.IBitmap IBitmapIndex.IBitmapBuilder.Build() {
			return Build();
		}

		IBitmapIndex IBitmapIndex.IBitmapBuilder.BitmapIndex => BitmapIndex;

		IBitmapIndex.IBitmapBuilder IBitmapIndex.IBitmapBuilder.Or(IBitmapIndex.IBitmap a0) {
			return Or(a0);
		}

		IBitmapIndex.IBitmapBuilder IBitmapIndex.IBitmapBuilder.Xor(IBitmapIndex.IBitmap a0) {
			return Xor(a0);
		}

		IBitmapIndex.IBitmap IBitmapIndex.IBitmap.AndNot(IBitmapIndex.IBitmap a0) {
			return AndNot(a0);
		}

		IBitmapIndex.IBitmap IBitmapIndex.IBitmap.Or(IBitmapIndex.IBitmap a0) {
			return Or(a0);
		}

		IBitmapIndex.IBitmap IBitmapIndex.IBitmap.Xor(IBitmapIndex.IBitmap a0) {
			return Xor(a0);
		}
	}

	/// <summary>Wrapper for a <c>EWAHCompressedBitmap</c> and <see cref="IPackBitmapIndex"/>.</summary>
	/// <remarks>
	/// For a EWAHCompressedBitmap <c>bitmap</c> representing a vector of
	/// bits, <c>new CompressedBitmap(bitmap, bitmapIndex)</c> represents the
	/// objects at those positions in <c>bitmapIndex.packIndex</c>.
	/// </remarks>
	public sealed class CompressedBitmap : IBitmapIndex.IBitmap {
		internal readonly EWAHCompressedBitmap bitmap;

		internal readonly BitmapIndexImpl bitmapIndex;

		/// <summary>Construct compressed bitmap for given bitmap and bitmap index</summary>
		/// <param name="bitmap">the bitmap</param>
		/// <param name="bitmapIndex">the bitmap index</param>
		public CompressedBitmap(EWAHCompressedBitmap bitmap, BitmapIndexImpl bitmapIndex) {
			this.bitmap = bitmap;
			this.bitmapIndex = bitmapIndex;
		}

		public BitmapIndexImpl.CompressedBitmap Or(IBitmapIndex.IBitmap other) {
			return new BitmapIndexImpl.CompressedBitmap(bitmap.Or(EwahBitmap(other)), bitmapIndex);
		}

		public BitmapIndexImpl.CompressedBitmap AndNot(IBitmapIndex.IBitmap other) {
			return new BitmapIndexImpl.CompressedBitmap(bitmap.AndNot(EwahBitmap(other)), bitmapIndex);
		}

		public BitmapIndexImpl.CompressedBitmap Xor(IBitmapIndex.IBitmap other) {
			return new BitmapIndexImpl.CompressedBitmap(bitmap.Xor(EwahBitmap(other)), bitmapIndex);
		}

		internal IntIterator OfObjectType(int type) {
			return bitmapIndex.packIndex.OfObjectType(bitmap, type).IntIterator();
		}

		internal sealed class Iterator_1 : global::Sharpen.Iterator<BitmapObject> {
			internal Iterator_1(BitmapIndexImpl.CompressedBitmap outer_, IntIterator val_dynamic, IntIterator val_commits, IntIterator val_trees, IntIterator val_blobs, IntIterator val_tags) {
				this.outer_ = outer_;
				this.val_dynamic = val_dynamic;
				this.val_commits = val_commits;
				this.val_trees = val_trees;
				this.val_blobs = val_blobs;
				this.val_tags = val_tags;
				Init_();
			}

			internal readonly BitmapIndexImpl.BitmapObjectImpl @out = new BitmapIndexImpl.BitmapObjectImpl();

			internal int type;

			internal IntIterator cached;

			public bool HasNext() {
				if (!cached.HasNext()) {
					if (val_commits.HasNext()) {
						type = Constants.ObjCommit;
						cached = val_commits;
					}
					else if (val_trees.HasNext()) {
						type = Constants.ObjTree;
						cached = val_trees;
					}
					else if (val_blobs.HasNext()) {
						type = Constants.ObjBlob;
						cached = val_blobs;
					}
					else if (val_tags.HasNext()) {
						type = Constants.ObjTag;
						cached = val_tags;
					}
					else {
						return false;
					}
				}
				return true;
			}

			public BitmapObject Next() {
				if (!HasNext()) {
					throw new NoSuchElementException();
				}
				int position = cached.Next();
				if (position < outer_.bitmapIndex.indexObjectCount) {
					@out.type = type;
					@out.objectId = outer_.bitmapIndex.packIndex.GetObject(position);
				}
				else {
					position -= outer_.bitmapIndex.indexObjectCount;
					BitmapIndexImpl.MutableEntry entry = outer_.bitmapIndex.mutableIndex.GetObject(position);
					@out.type = entry.type;
					@out.objectId = entry;
				}
				return @out;
			}

			public void Remove() {
				throw new System.NotSupportedException();
			}

			private void Init_() {
				cached = val_dynamic;
			}

			internal readonly IntIterator val_dynamic;

			internal readonly IntIterator val_commits;

			internal readonly IntIterator val_trees;

			internal readonly IntIterator val_blobs;

			internal readonly IntIterator val_tags;

			internal readonly BitmapIndexImpl.CompressedBitmap outer_;
		}

		public global::Sharpen.Iterator<BitmapObject> Iterator() {
			IntIterator dynamic = bitmap.AndNot(BitmapIndexImpl.Ones(bitmapIndex.indexObjectCount)).IntIterator();
			IntIterator commits = OfObjectType(Constants.ObjCommit);
			IntIterator trees = OfObjectType(Constants.ObjTree);
			IntIterator blobs = OfObjectType(Constants.ObjBlob);
			IntIterator tags = OfObjectType(Constants.ObjTag);
			return new Iterator_1(this, dynamic, commits, trees, blobs, tags);
		}

		public EWAHCompressedBitmap RetrieveCompressed() {
			return bitmap;
		}

		internal EWAHCompressedBitmap EwahBitmap(IBitmapIndex.IBitmap other) {
			if (other is BitmapIndexImpl.CompressedBitmap) {
				BitmapIndexImpl.CompressedBitmap b = (BitmapIndexImpl.CompressedBitmap)other;
				if (b.bitmapIndex != bitmapIndex) {
					throw new System.ArgumentException();
				}
				return b.bitmap;
			}
			if (other is BitmapIndexImpl.CompressedBitmapBuilder) {
				BitmapIndexImpl.CompressedBitmapBuilder b = (BitmapIndexImpl.CompressedBitmapBuilder)other;
				if (b.bitmapIndex != bitmapIndex) {
					throw new System.ArgumentException();
				}
				return b.bitset.Combine();
			}
			throw new System.ArgumentException();
		}

		IBitmapIndex.IBitmap IBitmapIndex.IBitmap.AndNot(IBitmapIndex.IBitmap a0) {
			return AndNot(a0);
		}

		IBitmapIndex.IBitmap IBitmapIndex.IBitmap.Or(IBitmapIndex.IBitmap a0) {
			return Or(a0);
		}

		IBitmapIndex.IBitmap IBitmapIndex.IBitmap.Xor(IBitmapIndex.IBitmap a0) {
			return Xor(a0);
		}
	}

	internal sealed class MutableBitmapIndex {
		internal readonly global::NGit.ObjectIdOwnerMap<BitmapIndexImpl.MutableEntry> revMap = new global::NGit.ObjectIdOwnerMap<BitmapIndexImpl.MutableEntry>();

		internal readonly global::NGit.Util.BlockList<BitmapIndexImpl.MutableEntry> revList = new global::NGit.Util.BlockList<BitmapIndexImpl.MutableEntry>();

		internal int FindPosition(AnyObjectId objectId) {
			BitmapIndexImpl.MutableEntry entry = revMap.Get(objectId);
			if (entry == null) {
				return -1;
			}
			return entry.position;
		}

		internal BitmapIndexImpl.MutableEntry GetObject(int position) {
			try {
				BitmapIndexImpl.MutableEntry entry = revList.Get(position);
				if (entry == null) {
					throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().objectNotFound, Strings.ValueOf(position)));
				}
				return entry;
			}
			catch (System.IndexOutOfRangeException ex) {
				throw new System.ArgumentException(Throwables.TextOf(ex), ex);
			}
		}

		internal int FindOrInsert(AnyObjectId objectId, int type) {
			BitmapIndexImpl.MutableEntry entry = new BitmapIndexImpl.MutableEntry(objectId, type, revList.Size());
			revList.Add(entry);
			revMap.Add<BitmapIndexImpl.MutableEntry>(entry);
			return entry.position;
		}
	}

	internal sealed class MutableEntry : global::NGit.ObjectIdOwnerMap.Entry {
		internal readonly int type;

		internal readonly int position;

		internal MutableEntry(AnyObjectId objectId, int type, int position) : base(objectId) {
			this.type = type;
			this.position = position;
		}
	}

	internal sealed class BitmapObjectImpl : BitmapObject {
		internal global::NGit.ObjectId objectId;

		internal int type;

		public override global::NGit.ObjectId ObjectId => objectId;

		public override int Type => type;
	}

	internal static EWAHCompressedBitmap Ones(int sizeInBits) {
		EWAHCompressedBitmap mask = new EWAHCompressedBitmap();
		mask.AddStreamOfEmptyWords(true, sizeInBits / EWAHCompressedBitmap.WORD_IN_BITS);
		int remaining = sizeInBits % EWAHCompressedBitmap.WORD_IN_BITS;
		if (remaining > 0) {
			mask.AddWord((1L << remaining) - 1, remaining);
		}
		return mask;
	}

	IBitmapIndex.IBitmap IBitmapIndex.GetBitmap(AnyObjectId a0) {
		return GetBitmap(a0);
	}

	IBitmapIndex.IBitmapBuilder IBitmapIndex.NewBitmapBuilder() {
		return NewBitmapBuilder();
	}
}
