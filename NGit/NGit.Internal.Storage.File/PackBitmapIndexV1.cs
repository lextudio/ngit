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
using Constants = NGit.Constants;
using IO = NGit.Util.IO;
using JGitText = NGit.Internal.JGitText;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;

/// <summary>Support for the pack bitmap index v1 format.</summary>
/// <seealso cref="PackBitmapIndex"/>
internal class PackBitmapIndexV1 : BasePackBitmapIndex, PackBitmapIndex {
	[Sharpen.JavaName("MAGIC")] internal static readonly byte[] Magic = new byte[] { unchecked((byte)('B')), unchecked((byte)('I')), unchecked((byte)('T')), unchecked((byte)('M')) };

	[Sharpen.JavaName("OPT_FULL")] internal const int OptFull = 1;

	[Sharpen.JavaName("MAX_XOR_OFFSET")] private const int MaxXorOffset = 126;

	private byte[] packChecksum;

	internal sealed class ThreadFactory_1 : ThreadFactory {
		internal ThreadFactory_1() {
		}

		internal readonly ThreadFactory baseFactory = Executors.DefaultThreadFactory();

		internal readonly AtomicInteger threadNumber = new AtomicInteger(0);

		public Thread NewThread(Runnable runnable) {
			Thread thread = baseFactory.NewThread(runnable);
			thread.SetName("JGit-PackBitmapIndexV1-" + threadNumber.GetAndIncrement());
			thread.SetDaemon(true);
			return thread;
		}
	}

	private static readonly ExecutorService executor = Executors.NewCachedThreadPool(new ThreadFactory_1());

	private readonly global::NGit.Internal.Storage.File.PackIndex packIndex;

	private readonly PackReverseIndex reverseIndex;

	private readonly EWAHCompressedBitmap commits;

	private readonly EWAHCompressedBitmap trees;

	private readonly EWAHCompressedBitmap blobs;

	private readonly EWAHCompressedBitmap tags;

	private readonly global::NGit.ObjectIdOwnerMap<BasePackBitmapIndex.StoredBitmap> bitmaps;

	internal PackBitmapIndexV1(InputStream fd, global::NGit.Internal.Storage.File.PackIndex packIndex, PackReverseIndex reverseIndex) : this(fd, new PackBitmapIndex.SupplierWithIOExceptionLambda<global::NGit.Internal.Storage.File.PackIndex>(() => packIndex), new PackBitmapIndex.SupplierWithIOExceptionLambda<PackReverseIndex>(() => reverseIndex), false) {
	}

	internal PackBitmapIndexV1(InputStream fd, PackBitmapIndex.SupplierWithIOException<global::NGit.Internal.Storage.File.PackIndex> packIndexSupplier, PackBitmapIndex.SupplierWithIOException<PackReverseIndex> reverseIndexSupplier, bool loadParallelRevIndex) : base(new global::NGit.ObjectIdOwnerMap<BasePackBitmapIndex.StoredBitmap>()) {
		// An entry is object id, xor offset, flag byte, and a length encoded
		// bitmap. The object id is an int32 of the nth position sorted by name.
		this.bitmaps = Bitmaps;
		// Optionally start loading reverse index in parallel to loading bitmap
		// from storage.
		Future<PackReverseIndex> reverseIndexFuture = null;
		if (loadParallelRevIndex) {
			reverseIndexFuture = executor.Submit<PackReverseIndex>(new CallableLambda<PackReverseIndex>(() => reverseIndexSupplier.Get()));
		}
		byte[] scratch = new byte[32];
		IO.ReadFully(fd, scratch, 0, scratch.Length);
		// Check the magic bytes
		for (int i = 0; i < Magic.Length; i++) {
			if (scratch[i] != Magic[i]) {
				byte[] actual = new byte[Magic.Length];
				JavaSystem.Arraycopy(scratch, 0, actual, 0, Magic.Length);
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().expectedGot, Arrays.ToString(Magic), Arrays.ToString(actual)));
			}
		}
		// Read the version (2 bytes)
		int version = NB.DecodeUInt16(scratch, 4);
		if (version != 1) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unsupportedPackIndexVersion, Integer.ValueOf(version)));
		}
		// Read the options (2 bytes)
		int opts = NB.DecodeUInt16(scratch, 6);
		if ((opts & OptFull) == 0) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().expectedGot, Integer.ValueOf(OptFull), Integer.ValueOf(opts)));
		}
		// Read the number of entries (1 int32)
		long numEntries = NB.DecodeUInt32(scratch, 8);
		if (numEntries > Integer.MAX_VALUE) {
			throw new System.IO.IOException(JGitText.Get().indexFileIsTooLargeForJgit);
		}
		// Checksum applied on the bottom of the corresponding pack file.
		this.packChecksum = new byte[20];
		JavaSystem.Arraycopy(scratch, 12, packChecksum, 0, packChecksum.Length);
		// Read the bitmaps for the Git types
		SimpleDataInput dataInput = new SimpleDataInput(fd);
		this.commits = ReadBitmap(dataInput);
		this.trees = ReadBitmap(dataInput);
		this.blobs = ReadBitmap(dataInput);
		this.tags = ReadBitmap(dataInput);
		// Read full bitmap from storage first.
		List<PackBitmapIndexV1.IdxPositionBitmap> idxPositionBitmapList = new ArrayList<PackBitmapIndexV1.IdxPositionBitmap>();
		// The xor offset is a single byte offset back in the list of entries.
		PackBitmapIndexV1.IdxPositionBitmap[] recentBitmaps = new PackBitmapIndexV1.IdxPositionBitmap[MaxXorOffset];
		for (int i = 0; i < (int)numEntries; i++) {
			IO.ReadFully(fd, scratch, 0, 6);
			int nthObjectId = NB.DecodeInt32(scratch, 0);
			int xorOffset = (sbyte)scratch[4];
			int flags = (sbyte)scratch[5];
			EWAHCompressedBitmap bitmap = ReadBitmap(dataInput);
			if (nthObjectId < 0) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().invalidId, Strings.ValueOf(nthObjectId)));
			}
			if (xorOffset < 0) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().invalidId, Strings.ValueOf(xorOffset)));
			}
			if (xorOffset > MaxXorOffset) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().expectedLessThanGot, Strings.ValueOf(MaxXorOffset), Strings.ValueOf(xorOffset)));
			}
			if (xorOffset > i) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().expectedLessThanGot, Strings.ValueOf(i), Strings.ValueOf(xorOffset)));
			}
			PackBitmapIndexV1.IdxPositionBitmap xorIdxPositionBitmap = null;
			if (xorOffset > 0) {
				int index = (i - xorOffset);
				xorIdxPositionBitmap = recentBitmaps[index % recentBitmaps.Length];
				if (xorIdxPositionBitmap == null) {
					throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().invalidId, Strings.ValueOf(xorOffset)));
				}
			}
			PackBitmapIndexV1.IdxPositionBitmap idxPositionBitmap = new PackBitmapIndexV1.IdxPositionBitmap(nthObjectId, xorIdxPositionBitmap, bitmap, flags);
			idxPositionBitmapList.Add(idxPositionBitmap);
			recentBitmaps[i % recentBitmaps.Length] = idxPositionBitmap;
		}
		this.packIndex = packIndexSupplier.Get();
		for (int i = 0; i < idxPositionBitmapList.Size(); ++i) {
			PackBitmapIndexV1.IdxPositionBitmap idxPositionBitmap = idxPositionBitmapList.Get(i);
			ObjectId objectId = packIndex.GetObjectId(idxPositionBitmap.nthObjectId);
			BasePackBitmapIndex.StoredBitmap sb = new BasePackBitmapIndex.StoredBitmap(objectId, idxPositionBitmap.bitmap, idxPositionBitmap.XorStoredBitmap, idxPositionBitmap.flags);
			// Save the StoredBitmap for a possible future XorStoredBitmap
			// reference.
			idxPositionBitmap.sb = sb;
			bitmaps.Add<BasePackBitmapIndex.StoredBitmap>(sb);
		}
		PackReverseIndex computedReverseIndex;
		if (loadParallelRevIndex && reverseIndexFuture != null) {
			try {
				computedReverseIndex = reverseIndexFuture.Get();
			}
			catch (System.Threading.ThreadInterruptedException e) {
				// Fallback to loading reverse index through a supplier.
				computedReverseIndex = reverseIndexSupplier.Get();
			}
			catch (ExecutionException e) {
				// Fallback to loading reverse index through a supplier.
				computedReverseIndex = reverseIndexSupplier.Get();
			}
		}
		else {
			computedReverseIndex = reverseIndexSupplier.Get();
		}
		this.reverseIndex = computedReverseIndex;
	}

	public override int FindPosition(AnyObjectId objectId) {
		long offset = packIndex.FindOffset(objectId);
		if (offset == -1) {
			return -1;
		}
		return reverseIndex.FindPosition(offset);
	}

	public override ObjectId GetObject(int position) {
		ObjectId objectId = reverseIndex.FindObjectByPosition(position);
		if (objectId == null) {
			throw new System.ArgumentException();
		}
		return objectId;
	}

	public override int GetObjectCount() {
		return (int)packIndex.GetObjectCount();
	}

	public override EWAHCompressedBitmap OfObjectType(EWAHCompressedBitmap bitmap, int type) {
		switch (type) {
		case Constants.ObjBlob:
			return blobs.And(bitmap);
		case Constants.ObjTree:
			return trees.And(bitmap);
		case Constants.ObjCommit:
			return commits.And(bitmap);
		case Constants.ObjTag:
			return tags.And(bitmap);
		}
		throw new System.ArgumentException();
	}

	public override int GetBitmapCount() {
		return bitmaps.Size();
	}

	public override bool Equals(object o) {
		// Indexes of the same pack, e.g. loaded again after the pack's
		// indexes were dropped, use the same bit positions.
		if (o is PackBitmapIndexV1) {
			return Arrays.Equals(packChecksum, ((PackBitmapIndexV1)o).packChecksum);
		}
		return false;
	}

	public override int GetHashCode() {
		return Arrays.HashCode(packChecksum);
	}

	public virtual byte[] PackChecksum => this.packChecksum;

	internal virtual global::NGit.Internal.Storage.File.PackIndex PackIndex => packIndex;

	private static EWAHCompressedBitmap ReadBitmap(DataInput dataInput) {
		EWAHCompressedBitmap bitmap = new EWAHCompressedBitmap();
		bitmap.Deserialize(dataInput);
		return bitmap;
	}

	/// <summary>
	/// Temporary holder of object position in pack index and other metadata for
	/// <c>StoredBitmap</c>.
	/// </summary>
	internal sealed class IdxPositionBitmap {
		internal int nthObjectId;

		internal PackBitmapIndexV1.IdxPositionBitmap xorIdxPositionBitmap;

		internal EWAHCompressedBitmap bitmap;

		internal int flags;

		internal BasePackBitmapIndex.StoredBitmap sb;

		internal IdxPositionBitmap(int nthObjectId, PackBitmapIndexV1.IdxPositionBitmap xorIdxPositionBitmap, EWAHCompressedBitmap bitmap, int flags) {
			this.nthObjectId = nthObjectId;
			this.xorIdxPositionBitmap = xorIdxPositionBitmap;
			this.bitmap = bitmap;
			this.flags = flags;
		}

		internal BasePackBitmapIndex.StoredBitmap XorStoredBitmap => xorIdxPositionBitmap == null ? null : xorIdxPositionBitmap.sb;
	}
}
