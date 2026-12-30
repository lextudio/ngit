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
using MultiPackIndex = NGit.Internal.Storage.Midx.MultiPackIndex;
using MultiPackIndexLoader = NGit.Internal.Storage.Midx.MultiPackIndexLoader;
using ObjectId = NGit.ObjectId;
using ObjectIdSet = NGit.ObjectIdSet;
using ObjectIdSetLambda = NGit.ObjectIdSetLambda;
using ObjectLoader = NGit.ObjectLoader;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackBitmapIndex = NGit.Internal.Storage.File.PackBitmapIndex;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackOutputStream = NGit.Internal.Storage.Pack.PackOutputStream;
using PackReverseIndex = NGit.Internal.Storage.File.PackReverseIndex;

/*
 * Implementation of a DfsPackfile that tries to solve the queries in a
 * multipack index before resorting to the real packs.
 * <p>
 * It uses the position in the multipack index of the objects as their "offset".
 */
public sealed class DfsPackFileMidxNPacks : DfsPackFileMidx {
	private const int REF_POSITION = 0;

	// The required packs, in the order specified in the multipack index
	// Initialized lazily, when the midx is loaded
	private readonly DfsPackFile[] packsInIdOrder;

	private MultiPackIndex midx;

	private readonly DfsPackFileMidx @base;

	private readonly DfsPackFileMidxNPacks.VOffsetCalculatorNPacks offsetCalculator;

	/*
	 * Create the DfsPackFileMidx instance for this midx with n packs
	 *
	 * @param cache
	 *            dfs block cache
	 * @param desc
	 *            description of the midx
	 * @param knownPacks
	 *            known packs, to translate the pack names in coveredPacks into
	 *            DfsPackFile instances. It must contain at least all packs
	 *            covered by this midx.
	 * @param base
	 *            base used by this midx.
	 */
	internal DfsPackFileMidxNPacks(DfsBlockCache cache, DfsPackDescription desc, List<DfsPackFile> knownPacks, DfsPackFileMidx @base) : base(cache, desc) {
		this.@base = @base;
		string[] coveredPackNames = desc.GetCoveredPacks().Stream().Map<string>(new FunctionLambda<DfsPackDescription, string>((a0_) => a0_.GetPackName())).ToArray<string>(new IntFunctionLambda<string[]>((a0_) => new string[a0_]));
		packsInIdOrder = GetPacksInMidxIdOrder(knownPacks, coveredPackNames);
		offsetCalculator = DfsPackFileMidxNPacks.VOffsetCalculatorNPacks.FromPacks(packsInIdOrder, @base != null ? @base.GetOffsetCalculator() : null);
		this.length = offsetCalculator.GetMaxOffset();
	}

	private MultiPackIndex Midx(DfsReader ctx) {
		if (midx != null) {
			return midx;
		}
		DfsStreamKey revKey = desc.GetStreamKey(PackExt.MULTI_PACK_INDEX);
		// Keep the value parsed in the loader, in case the Ref<> is
		// nullified in ClockBlockCacheTable#reserveSpace
		// before we read its value.
		AtomicReference<MultiPackIndex> loadedRef = new AtomicReference<MultiPackIndex>(null);
		DfsBlockCache.Ref<MultiPackIndex> cachedRef = cache.GetOrLoadRef<MultiPackIndex>(revKey, REF_POSITION, new DfsBlockCache.RefLoaderLambda<MultiPackIndex>(() => {
			DfsPackFileMidxNPacks.RefWithSize midx1 = LoadMultiPackIndex(ctx, desc);
			loadedRef.Set(midx1.idx);
			return new DfsBlockCache.Ref<MultiPackIndex>(revKey, REF_POSITION, midx1.size, midx1.idx);
		}));
		// if (loadedRef.get() == null) {
		// ctx.stats.ridxCacheHit;
		// }
		midx = cachedRef.Get() != null ? cachedRef.Get() : loadedRef.Get();
		return midx;
	}

	private static DfsPackFileMidxNPacks.RefWithSize LoadMultiPackIndex(DfsReader ctx, DfsPackDescription desc) {
		using (ReadableChannel rc = ctx.db.OpenFile(desc, PackExt.MULTI_PACK_INDEX))
		{
			MultiPackIndex midx = MultiPackIndexLoader.Read(DfsPackFile.AlignTo8kBlocks(rc));
			// ctx.stats.readIdxBytes += rc.position();
			return new DfsPackFileMidxNPacks.RefWithSize(midx, midx.GetMemorySize());
		}
	}

	internal sealed class RefWithSize {
		internal readonly MultiPackIndex idx;

		internal readonly long size;

		internal RefWithSize(MultiPackIndex idx, long size) {
			this.idx = idx;
			this.size = size;
		}

		/* @return idx */
		public MultiPackIndex Idx() {
			return idx;
		}

		/* @return size */
		public long Size() {
			return size;
		}

		public override bool Equals(object o) {
			if (!(o is DfsPackFileMidxNPacks.RefWithSize)) {
				return false;
			}
			DfsPackFileMidxNPacks.RefWithSize other = (DfsPackFileMidxNPacks.RefWithSize)o;
			return true && Objects.Equals(idx, other.idx) && Objects.Equals(size, other.size);
		}

		public override int GetHashCode() {
			return Objects.Hash(idx, size);
		}

		public override string ToString() {
			return "RefWithSize[" + "idx=" + idx + ", size=" + size + "]";
		}
	}

	private DfsPackFile[] GetPacksInMidxIdOrder(List<DfsPackFile> knownPacks, string[] packNames) {
		Map<string, DfsPackFile> byName = knownPacks.Stream().Collect<Map<string, DfsPackFile>, object>(Collectors.ToUnmodifiableMap<DfsPackFile, string, DfsPackFile>(new FunctionLambda<DfsPackFile, string>((p) => p.GetPackDescription().GetPackName()), Function.Identity<DfsPackFile>()));
		DfsPackFile[] result = new DfsPackFile[desc.GetCoveredPacks().Size()];
		for (int i = 0; i < packNames.Length; i++) {
			DfsPackFile pack = byName.Get(packNames[i]);
			if (pack == null) {
				// This should have been checked in the object db
				// when the pack description was loaded
				throw new System.InvalidOperationException("Required pack missing");
				//$NON-NLS-1$
			}
			result[i] = pack;
		}
		return result;
	}

	// Visible for testing
	protected internal override DfsPackFileMidxNPacks.VOffsetCalculatorNPacks GetOffsetCalculator() {
		return offsetCalculator;
	}

	public override ObjectIdSet AsObjectIdSet(DfsReader ctx) {
		MultiPackIndex multiPackIndex = Midx(ctx);
		return new ObjectIdSetLambda((arg0) => multiPackIndex.HasObject(arg0));
	}

	public override PackBitmapIndex GetBitmapIndex(DfsReader ctx) {
		// We have bitmaps only at the bottom of the midx or pack stack
		if (@base != null) {
			return @base.GetBitmapIndex(ctx);
		}
		if (ctx.GetOptions().ShouldUseMidxBitmaps() && GetPackDescription().HasFileExt(PackExt.BITMAP_INDEX)) {
			// Return our own bitmaps
			return base.GetBitmapIndex(ctx);
		}
		foreach (DfsPackFile pack in packsInIdOrder) {
			PackBitmapIndex bitmapIndex = pack.GetBitmapIndex(ctx);
			if (bitmapIndex != null) {
				return bitmapIndex;
			}
		}
		return null;
	}

	internal override List<DfsPackFile> FullyIncludedIn(DfsReader ctx, BitmapIndex.BitmapBuilder need) {
		List<DfsPackFile> fullyIncluded = new ArrayList<DfsPackFile>();
		foreach (DfsPackFile pack in packsInIdOrder) {
			List<DfsPackFile> includedPacks = pack.FullyIncludedIn(ctx, need);
			if (!includedPacks.IsEmpty()) {
				fullyIncluded.AddAll(includedPacks);
			}
		}
		if (@base != null) {
			fullyIncluded.AddAll(@base.FullyIncludedIn(ctx, need));
		}
		return fullyIncluded;
	}

	public override CommitGraph GetCommitGraph(DfsReader ctx) {
		foreach (DfsPackFile pack in packsInIdOrder) {
			CommitGraph cg = pack.GetCommitGraph(ctx);
			if (cg != null) {
				return cg;
			}
		}
		return null;
	}

	public override List<ObjectToPack> GetLocalObjects(DfsReader ctx) {
		MultiPackIndex midx = Midx(ctx);
		int localObjCount = Midx(ctx).GetObjectCount();
		List<ObjectToPack> otps = new ArrayList<ObjectToPack>(localObjCount);
		for (int idxPosition = 0; idxPosition < localObjCount; idxPosition++) {
			ObjectId oid = midx.GetObjectAt(idxPosition);
			long offset = offsetCalculator.Encode(midx.GetPackId(idxPosition), midx.GetOffset(idxPosition));
			int objectType = GetObjectType(ctx, offset);
			ObjectToPack otp = new ObjectToPack(oid, objectType);
			otp.SetOffset(offset);
			otps.Add(otp);
		}
		return otps;
	}

	public override PackReverseIndex GetReverseIdx(DfsReader ctx) {
		return new DfsPackFileMidxNPacks.MidxReverseIndex(ctx, this, @base == null ? 0 : @base.GetObjectCount(ctx), GetOffsetCalculator().baseMaxOffset, @base == null ? null : @base.GetReverseIdx(ctx));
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
		return Midx(ctx).GetObjectCount() + baseObjectCount;
	}

	protected internal override byte[] GetChecksum(DfsReader ctx) {
		return Midx(ctx).GetChecksum();
	}

	protected internal override MultiPackIndex.MidxIterator LocalIterator(DfsReader ctx) {
		return Midx(ctx).Iterator();
	}

	/*
	 * Packs indexed by this multipack index (base NOT included)
	 *
	 * @return packs indexed by this multipack index
	 */
	public override List<DfsPackFile> GetCoveredPacks() {
		return List.Of<DfsPackFile>(packsInIdOrder);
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

	internal override ObjectId GetObjectAt(DfsReader ctx, long nthPosition) {
		int baseObjectCount = @base == null ? 0 : @base.GetObjectCount(ctx);
		if (nthPosition >= baseObjectCount) {
			long localPosition = nthPosition - baseObjectCount;
			return Midx(ctx).GetObjectAt((int)localPosition);
		}
		return @base.GetObjectAt(ctx, nthPosition);
	}

	public override int FindIdxPosition(DfsReader ctx, AnyObjectId id) {
		int p = Midx(ctx).FindPosition(id);
		if (p >= 0) {
			int baseObjects = @base == null ? 0 : @base.GetObjectCount(ctx);
			return p + baseObjects;
		}
		if (@base == null) {
			return -1;
		}
		return @base.FindIdxPosition(ctx, id);
	}

	public override bool HasObject(DfsReader ctx, AnyObjectId id) {
		if (Midx(ctx).HasObject(id)) {
			return true;
		}
		if (@base == null) {
			return false;
		}
		return @base.HasObject(ctx, id);
	}

	internal override ObjectLoader Get(DfsReader ctx, AnyObjectId id) {
		int pos = Midx(ctx).FindPosition(id);
		if (pos >= 0) {
			return packsInIdOrder[Midx(ctx).GetPackId(pos)].Get(ctx, id);
		}
		if (@base == null) {
			return null;
		}
		return @base.Get(ctx, id);
	}

	internal override long FindOffset(DfsReader ctx, AnyObjectId id) {
		int pos = Midx(ctx).FindPosition(id);
		if (pos >= 0) {
			return offsetCalculator.Encode(Midx(ctx).GetPackId(pos), Midx(ctx).GetOffset(pos));
		}
		if (@base == null) {
			return -1;
		}
		return @base.FindOffset(ctx, id);
	}

	internal override void Resolve(DfsReader ctx, Set<ObjectId> matches, AbbreviatedObjectId id, int matchLimit) {
		Midx(ctx).Resolve(matches, id, matchLimit);
		if (matches.Size() < matchLimit && @base != null) {
			@base.Resolve(ctx, matches, id, matchLimit);
		}
	}

	internal override void CopyPackAsIs(PackOutputStream @out, DfsReader ctx) {
		// Assumming the order of the packs does not really matter
		foreach (DfsPackFile pack in packsInIdOrder) {
			pack.CopyPackAsIs(@out, ctx);
		}
		if (@base != null) {
			@base.CopyPackAsIs(@out, ctx);
		}
	}

	internal override long GetObjectSize(DfsReader ctx, AnyObjectId id) {
		int pos = Midx(ctx).FindPosition(id);
		if (pos >= 0) {
			return packsInIdOrder[Midx(ctx).GetPackId(pos)].GetObjectSize(ctx, id);
		}
		if (@base == null) {
			return -1;
		}
		return @base.GetObjectSize(ctx, id);
	}

	internal override bool HasObjectSizeIndex(DfsReader ctx) {
		return false;
	}

	internal override int GetObjectSizeIndexThreshold(DfsReader ctx) {
		return Integer.MAX_VALUE;
	}

	internal override long GetIndexedObjectSize(DfsReader ctx, int idxPosition) {
		// TODO(ifrade): if we forward to the pack, it reads its primary index
		return -1;
	}

	internal override List<DfsObjectToPack> FindAllFromPack(DfsReader ctx, Iterable<ObjectToPack> objects, bool skipFound) {
		List<DfsObjectToPack> tmp = new global::NGit.Util.BlockList<DfsObjectToPack>();
		List<ObjectToPack> notFoundHere = new global::NGit.Util.BlockList<ObjectToPack>();
		foreach (ObjectToPack obj in objects) {
			DfsObjectToPack otp = (DfsObjectToPack)obj;
			if (skipFound && otp.IsFound()) {
				continue;
			}
			int pos = Midx(ctx).FindPosition(otp);
			if (pos < 0) {
				notFoundHere.Add(otp);
				continue;
			}
			long p = offsetCalculator.Encode(Midx(ctx).GetPackId(pos), Midx(ctx).GetOffset(pos));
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

	// Visible for testing
	protected internal class VOffsetCalculatorNPacks : DfsPackFileMidx.VOffsetCalculator {
		internal readonly DfsPackFile[] packs;

		internal readonly long[] accSizes;

		internal readonly long baseMaxOffset;

		internal readonly DfsPackFileMidx.VOffsetCalculator baseOffsetCalculator;

		internal readonly DfsPackFileMidx.DfsPackOffset poBuffer = new DfsPackFileMidx.DfsPackOffset();

		internal static DfsPackFileMidxNPacks.VOffsetCalculatorNPacks FromPacks(DfsPackFile[] packsInIdOrder, DfsPackFileMidx.VOffsetCalculator baseOffsetCalculator) {
			long[] accSizes = new long[packsInIdOrder.Length + 1];
			accSizes[0] = 0;
			for (int i = 0; i < packsInIdOrder.Length; i++) {
				accSizes[i + 1] = accSizes[i] + packsInIdOrder[i].GetPackDescription().GetFileSize(PackExt.PACK);
			}
			return new DfsPackFileMidxNPacks.VOffsetCalculatorNPacks(packsInIdOrder, accSizes, baseOffsetCalculator);
		}

		internal VOffsetCalculatorNPacks(DfsPackFile[] packs, long[] packSizes, DfsPackFileMidx.VOffsetCalculator baseOffsetCalculator) {
			this.packs = packs;
			this.baseOffsetCalculator = baseOffsetCalculator;
			this.baseMaxOffset = baseOffsetCalculator != null ? baseOffsetCalculator.GetMaxOffset() : 0;
			accSizes = packSizes;
		}

		internal virtual long Encode(int packId, long offset) {
			return offset + accSizes[packId] + baseMaxOffset;
		}

		internal virtual long Encode(MultiPackIndex.PackOffset location) {
			if (location == null) {
				return -1;
			}
			return Encode(location.GetPackId(), location.GetOffset());
		}

		internal virtual MultiPackIndex.PackOffset DecodeLocal(long voffset, MultiPackIndex.PackOffset @out) {
			if (voffset == -1 || voffset < baseMaxOffset || voffset > GetMaxOffset()) {
				return null;
			}
			long localOffset = voffset - baseMaxOffset;
			for (int i = 1; i < accSizes.Length; i++) {
				if (localOffset <= accSizes[i]) {
					return @out.SetValues(i - 1, localOffset - accSizes[i - 1]);
				}
			}
			return null;
		}

		public virtual DfsPackFileMidx.DfsPackOffset Decode(long voffset) {
			if (voffset == -1) {
				return null;
			}
			if (voffset < baseMaxOffset) {
				return baseOffsetCalculator.Decode(voffset);
			}
			long localOffset = voffset - baseMaxOffset;
			for (int i = 0; i < accSizes.Length; i++) {
				if (localOffset <= accSizes[i]) {
					return poBuffer.SetValues(packs[i - 1], accSizes[i - 1] + baseMaxOffset, voffset);
				}
			}
			throw new System.ArgumentException("Asking offset beyond limits");
			//$NON-NLS-1$
		}

		public virtual long GetMaxOffset() {
			return accSizes[accSizes.Length - 1] + baseMaxOffset;
		}
	}

	internal sealed class MidxReverseIndex : PackReverseIndex {
		internal readonly PackReverseIndex parentRidx;

		internal readonly DfsPackFileMidxNPacks localMidx;

		internal readonly DfsReader ctx;

		internal readonly long baseObjectCount;

		internal readonly long baseMaxOffset;

		internal readonly MultiPackIndex.PackOffset localPoBuffer = new MultiPackIndex.PackOffset();

		internal MidxReverseIndex(DfsReader ctx, DfsPackFileMidxNPacks localMidx, long baseObjectCount, long baseMaxOffset, PackReverseIndex parentRidx) {
			this.ctx = ctx;
			this.parentRidx = parentRidx;
			this.localMidx = localMidx;
			this.baseObjectCount = baseObjectCount;
			this.baseMaxOffset = baseMaxOffset;
		}

		public void VerifyPackChecksum(string packFilePath) {
		}

		internal MultiPackIndex LoadLocalMidx() {
			try {
				return localMidx.Midx(ctx);
			}
			catch (System.IO.IOException e) {
				throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
			}
		}

		public ObjectId FindObject(long offset) {
			if (offset < baseMaxOffset) {
				return parentRidx.FindObject(offset);
			}
			MultiPackIndex.PackOffset localPo = localMidx.GetOffsetCalculator().DecodeLocal(offset, localPoBuffer);
			if (localPo == null) {
				return null;
			}
			int p = LoadLocalMidx().FindBitmapPosition(localPo);
			if (p == -1) {
				// If we found the local
				// position, this should NOT
				// happen
				throw new System.InvalidOperationException();
			}
			return LoadLocalMidx().GetObjectAtBitmapPosition(p);
		}

		public long FindNextOffset(long offset, long maxOffset) {
			throw new System.NotSupportedException();
		}

		public int FindPosition(long offset) {
			if (offset < baseMaxOffset) {
				return parentRidx.FindPosition(offset);
			}
			MultiPackIndex.PackOffset localPo = localMidx.GetOffsetCalculator().DecodeLocal(offset, localPoBuffer);
			if (localPo == null) {
				return -1;
			}
			return LoadLocalMidx().FindBitmapPosition(localPo) + (int)baseObjectCount;
		}

		public ObjectId FindObjectByPosition(int nthPosition) {
			if (nthPosition < baseObjectCount) {
				return parentRidx.FindObjectByPosition(nthPosition);
			}
			return LoadLocalMidx().GetObjectAtBitmapPosition(nthPosition - (int)baseObjectCount);
		}
	}
}
