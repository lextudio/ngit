/*
 * Copyright (C) 2025, Google LLC.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using AbbreviatedObjectId = NGit.AbbreviatedObjectId;
using AnyObjectId = NGit.AnyObjectId;
using BitmapIndex = NGit.BitmapIndex;
using CommitGraph = NGit.Internal.Storage.Commitgraph.CommitGraph;
using IO = NGit.Util.IO;
using JGitText = NGit.Internal.JGitText;
using MidxIterators = NGit.Internal.Storage.Midx.MidxIterators;
using MultiPackIndex = NGit.Internal.Storage.Midx.MultiPackIndex;
using ObjectId = NGit.ObjectId;
using ObjectIdSet = NGit.ObjectIdSet;
using ObjectLoader = NGit.ObjectLoader;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackBitmapIndex = NGit.Internal.Storage.File.PackBitmapIndex;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackIndex = NGit.Internal.Storage.File.PackIndex;
using PackOutputStream = NGit.Internal.Storage.Pack.PackOutputStream;
using PackReverseIndex = NGit.Internal.Storage.File.PackReverseIndex;

/*
 * A single pack that looks like a midx, to be used in the midx chain
 */
public sealed class DfsPackFileMidxSingle : DfsPackFileMidx {
	private readonly DfsPackFileMidxSingle.SingleVOffsetCalculator offsetCalculator;

	private readonly DfsPackFile pack;

	private readonly DfsPackFileMidx @base;

	private byte[] checksum;

	private readonly DfsPackFileMidxSingle.LocalPackOffset poBuffer = new DfsPackFileMidxSingle.LocalPackOffset();

	internal DfsPackFileMidxSingle(DfsBlockCache cache, DfsPackDescription midxDesc, DfsPackFile pack, DfsPackFileMidx @base) : base(cache, midxDesc) {
		this.pack = pack;
		offsetCalculator = new DfsPackFileMidxSingle.SingleVOffsetCalculator(this.pack, @base != null ? @base.GetOffsetCalculator() : null);
		this.length = offsetCalculator.GetMaxOffset();
		this.@base = @base;
	}

	// Visible for testing
	protected internal override DfsPackFileMidx.VOffsetCalculator GetOffsetCalculator() {
		return offsetCalculator;
	}

	public override ObjectIdSet AsObjectIdSet(DfsReader ctx) {
		return pack.AsObjectIdSet(ctx);
	}

	public override PackReverseIndex GetReverseIdx(DfsReader ctx) {
		return new DfsPackFileMidxSingle.MidxReverseIndex(pack.GetReverseIdx(ctx), offsetCalculator.baseMaxOffset, @base == null ? null : @base.GetReverseIdx(ctx), @base == null ? 0 : @base.GetObjectCount(ctx));
	}

	public override PackBitmapIndex GetBitmapIndex(DfsReader ctx) {
		// TODO(ifrade): at some point we will have bitmaps over the multipack
		// index
		// At the moment bitmap is in GC, at the end of the chain
		if (@base != null) {
			return @base.GetBitmapIndex(ctx);
		}
		return pack.GetBitmapIndex(ctx);
	}

	internal override List<DfsPackFile> FullyIncludedIn(DfsReader ctx, BitmapIndex.BitmapBuilder need) {
		List<DfsPackFile> fullyIncluded = new ArrayList<DfsPackFile>();
		List<DfsPackFile> includedPacks = pack.FullyIncludedIn(ctx, need);
		if (!includedPacks.IsEmpty()) {
			fullyIncluded.AddAll(includedPacks);
		}
		if (@base != null) {
			fullyIncluded.AddAll(@base.FullyIncludedIn(ctx, need));
		}
		return fullyIncluded;
	}

	public override CommitGraph GetCommitGraph(DfsReader ctx) {
		return pack.GetCommitGraph(ctx);
	}

	/*
	 * Count of objects in this <b>pack</b> (i.e. including, recursively, its
	 * base)
	 *
	 * @param ctx
	 *            a reader
	 * @return count of objects in this pack, including its bases
	 * @throws IOException
	 *             an error reading a midx in the chain
	 */
	protected internal override int GetObjectCount(DfsReader ctx) {
		int baseObjectCount = @base == null ? 0 : @base.GetObjectCount(ctx);
		return (int)pack.GetPackDescription().GetObjectCount() + baseObjectCount;
	}

	protected internal override byte[] GetChecksum(DfsReader ctx) {
		if (checksum == null) {
			long checksumPos = desc.GetFileSize(PackExt.MULTI_PACK_INDEX) - 20;
			if (checksumPos <= 0) {
				throw new System.InvalidOperationException("Midx stream too short");
			}
			using (ReadableChannel rc = ctx.db.OpenFile(desc, PackExt.MULTI_PACK_INDEX))
			{
				rc.Position(checksumPos);
				byte[] buf = new byte[20];
				if (IO.Read(rc, buf, 0, 20) != 20) {
					throw new System.IO.EndOfStreamException(JGitText.Get().shortReadOfBlock);
				}
				checksum = buf;
			}
		}
		return checksum;
	}

	protected internal override MultiPackIndex.MidxIterator LocalIterator(DfsReader ctx) {
		string packName = pack.GetPackDescription().GetPackName();
		PackIndex packIndex = pack.GetPackIndex(ctx);
		return MidxIterators.FromPackIndexIterator(packName, packIndex);
	}

	/*
	 * Packs indexed by this multipack index (base NOT included)
	 *
	 * @return packs indexed by this multipack index
	 */
	public override List<DfsPackFile> GetCoveredPacks() {
		return List.Of<DfsPackFile>(pack);
	}

	/*
	 * Base of this multipack index
	 * <p>
	 * If this midx is part of a chain, this is its parent
	 *
	 * @return the base of this multipack index
	 */
	public override DfsPackFileMidx GetMultipackIndexBase() {
		return @base;
	}

	public override int FindIdxPosition(DfsReader ctx, AnyObjectId id) {
		int p = pack.FindIdxPosition(ctx, id);
		if (p >= 0) {
			int baseObjects = @base == null ? 0 : @base.GetObjectCount(ctx);
			return p + baseObjects;
		}
		if (@base == null) {
			return -1;
		}
		return @base.FindIdxPosition(ctx, id);
	}

	internal override ObjectId GetObjectAt(DfsReader ctx, long nthPosition) {
		int baseObjects = @base == null ? 0 : @base.GetObjectCount(ctx);
		if (nthPosition >= baseObjects) {
			long localPosition = nthPosition - baseObjects;
			return pack.GetPackIndex(ctx).GetObjectId(localPosition);
		}
		return @base.GetObjectAt(ctx, nthPosition);
	}

	public override bool HasObject(DfsReader ctx, AnyObjectId id) {
		if (pack.HasObject(ctx, id)) {
			return true;
		}
		if (@base == null) {
			return false;
		}
		return @base.HasObject(ctx, id);
	}

	internal override ObjectLoader Get(DfsReader ctx, AnyObjectId id) {
		ObjectLoader objectLoader = pack.Get(ctx, id);
		if (objectLoader != null) {
			return objectLoader;
		}
		if (@base == null) {
			return null;
		}
		return @base.Get(ctx, id);
	}

	private MultiPackIndex.PackOffset Find(DfsReader ctx, AnyObjectId id) {
		long offset = pack.FindOffset(ctx, id);
		if (offset >= 0) {
			poBuffer.SetOffset(offset);
			return poBuffer;
		}
		return null;
	}

	internal override long FindOffset(DfsReader ctx, AnyObjectId id) {
		MultiPackIndex.PackOffset po = Find(ctx, id);
		if (po != null) {
			return offsetCalculator.Encode(po);
		}
		if (@base == null) {
			return -1;
		}
		return @base.FindOffset(ctx, id);
	}

	internal override void Resolve(DfsReader ctx, Set<ObjectId> matches, AbbreviatedObjectId id, int matchLimit) {
		pack.Resolve(ctx, matches, id, matchLimit);
		if (matches.Size() < matchLimit && @base != null) {
			@base.Resolve(ctx, matches, id, matchLimit);
		}
	}

	internal override void CopyPackAsIs(PackOutputStream @out, DfsReader ctx) {
		pack.CopyPackAsIs(@out, ctx);
		if (@base != null) {
			@base.CopyPackAsIs(@out, ctx);
		}
	}

	internal override long GetObjectSize(DfsReader ctx, AnyObjectId id) {
		long objectSize = pack.GetObjectSize(ctx, id);
		if (objectSize >= 0) {
			return objectSize;
		}
		if (@base == null) {
			return -1;
		}
		return @base.GetObjectSize(ctx, id);
	}

	internal override bool HasObjectSizeIndex(DfsReader ctx) {
		// TODO(ifrade): If the base has object size index, we can say yes
		return false;
	}

	internal override int GetObjectSizeIndexThreshold(DfsReader ctx) {
		return Integer.MAX_VALUE;
	}

	internal override long GetIndexedObjectSize(DfsReader ctx, int idxPosition) {
		return -1;
	}

	public override List<ObjectToPack> GetLocalObjects(DfsReader ctx) {
		PackIndex idx = GetPackIndex(ctx);
		int localObjCount = (int)idx.GetObjectCount();
		List<ObjectToPack> otps = new ArrayList<ObjectToPack>(localObjCount);
		for (int idxPosition = 0; idxPosition < localObjCount; idxPosition++) {
			ObjectId oid = idx.GetObjectId(idxPosition);
			long offset = idx.GetOffset(idxPosition);
			int objectType = GetObjectType(ctx, offset);
			ObjectToPack otp = new ObjectToPack(oid, objectType);
			otp.SetOffset(offset);
			otps.Add(otp);
		}
		return otps;
	}

	internal override List<DfsObjectToPack> FindAllFromPack(DfsReader ctx, Iterable<ObjectToPack> objects, bool skipFound) {
		List<DfsObjectToPack> tmp = new global::NGit.Util.BlockList<DfsObjectToPack>();
		List<ObjectToPack> notFoundHere = new global::NGit.Util.BlockList<ObjectToPack>();
		foreach (ObjectToPack obj in objects) {
			DfsObjectToPack otp = (DfsObjectToPack)obj;
			if (skipFound && otp.IsFound()) {
				continue;
			}
			long p = offsetCalculator.Encode(Find(ctx, otp));
			if (p < 0) {
				notFoundHere.Add(otp);
				continue;
			}
			otp.SetOffset(p);
			tmp.Add(otp);
		}
		if (@base != null && !notFoundHere.IsEmpty()) {
			List<DfsObjectToPack> inChain = @base.FindAllFromPack(ctx, notFoundHere, skipFound);
			tmp.AddAll(inChain);
		}
		tmp.Sort(DfsPackFile.OFFSET_SORT);
		return tmp;
	}

	/*
	 * As this pack is always at the bottom, midx-offset is always offset
	 */
	internal class SingleVOffsetCalculator : DfsPackFileMidx.VOffsetCalculator {
		internal readonly long packSize;

		internal readonly DfsPackFileMidx.DfsPackOffset poBuffer = new DfsPackFileMidx.DfsPackOffset();

		internal readonly DfsPackFileMidx.VOffsetCalculator baseOffsetCalculator;

		internal readonly long baseMaxOffset;

		internal SingleVOffsetCalculator(DfsPackFile realPack, DfsPackFileMidx.VOffsetCalculator @base) {
			this.packSize = realPack.GetPackDescription().GetFileSize(PackExt.PACK);
			this.baseOffsetCalculator = @base;
			baseMaxOffset = @base != null ? @base.GetMaxOffset() : 0;
			poBuffer.SetValues(realPack, baseMaxOffset, 0);
		}

		internal virtual long Encode(MultiPackIndex.PackOffset location) {
			if (location == null) {
				return -1;
			}
			if (location.GetOffset() > packSize || location.GetPackId() != 0) {
				throw new System.ArgumentException(Strings.Format("Invalid midx location (packId: %d, offset: %d)", location.GetPackId(), location.GetOffset()));
			}
			return location.GetOffset() + baseMaxOffset;
		}

		public virtual DfsPackFileMidx.DfsPackOffset Decode(long voffset) {
			if (voffset == -1) {
				return null;
			}
			if (voffset < baseMaxOffset) {
				return baseOffsetCalculator.Decode(voffset);
			}
			long localOffset = voffset - baseMaxOffset;
			if (localOffset > packSize) {
				throw new System.ArgumentException("Asking offset beyond limits");
				//$NON-NLS-1$
			}
			return poBuffer.SetMidxOffset(voffset);
		}

		public virtual long GetMaxOffset() {
			return packSize + baseMaxOffset;
		}
	}

	/*
	 * A packOffset with the packId and packStart fixed to 0
	 */
	internal class LocalPackOffset : MultiPackIndex.PackOffset {
		internal virtual void SetOffset(long offset) {
			base.SetValues(0, offset);
		}
	}

	internal class MidxReverseIndex : PackReverseIndex {
		internal readonly long baseMaxOffset;

		internal readonly long baseObjectCount;

		internal readonly PackReverseIndex baseRidx;

		internal readonly PackReverseIndex ridx;

		internal MidxReverseIndex(PackReverseIndex ridx, long baseMaxOffset, PackReverseIndex baseRidx, long baseObjectCount) {
			this.ridx = ridx;
			this.baseMaxOffset = baseMaxOffset;
			this.baseRidx = baseRidx;
			this.baseObjectCount = baseObjectCount;
		}

		public virtual void VerifyPackChecksum(string packFilePath) {
		}

		public virtual ObjectId FindObject(long offset) {
			if (offset < baseMaxOffset) {
				return baseRidx.FindObject(offset);
			}
			long localOffset = offset - baseMaxOffset;
			return ridx.FindObject(localOffset);
		}

		public virtual long FindNextOffset(long offset, long maxOffset) {
			// TODO(ifrade): In this single-pack midx we can actually implement
			// this
			throw new System.NotSupportedException();
		}

		public virtual int FindPosition(long offset) {
			if (offset < baseMaxOffset) {
				return baseRidx.FindPosition(offset);
			}
			long localOffset = offset - baseMaxOffset;
			return ridx.FindPosition(localOffset) + (int)baseObjectCount;
		}

		public virtual ObjectId FindObjectByPosition(int nthPosition) {
			if (nthPosition < baseObjectCount) {
				return baseRidx.FindObjectByPosition(nthPosition);
			}
			long localPosition = nthPosition - baseObjectCount;
			// TODO(ifrade): Check downcasting
			return ridx.FindObjectByPosition((int)localPosition);
		}
	}
}
