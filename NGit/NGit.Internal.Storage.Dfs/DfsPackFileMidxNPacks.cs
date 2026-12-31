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
using IBitmapIndex = NGit.IBitmapIndex;
using ICommitGraph = NGit.Internal.Storage.Commitgraph.ICommitGraph;
using IMultiPackIndex = NGit.Internal.Storage.Midx.IMultiPackIndex;
using IObjectIdSet = NGit.IObjectIdSet;
using IPackBitmapIndex = NGit.Internal.Storage.File.IPackBitmapIndex;
using IPackReverseIndex = NGit.Internal.Storage.File.IPackReverseIndex;
using MultiPackIndexLoader = NGit.Internal.Storage.Midx.MultiPackIndexLoader;
using ObjectId = NGit.ObjectId;
using ObjectIdSetLambda = NGit.ObjectIdSetLambda;
using ObjectLoader = NGit.ObjectLoader;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackOutputStream = NGit.Internal.Storage.Pack.PackOutputStream;

/// <summary>
/// Implementation of a DfsPackfile that tries to solve the queries in a
/// multipack index before resorting to the real packs.
/// </summary>
/// <remarks>It uses the position in the multipack index of the objects as their "offset".</remarks>
public sealed class DfsPackFileMidxNPacks : DfsPackFileMidx {
	private const int REF_POSITION = 0;

	// The required packs, in the order specified in the multipack index
	// Initialized lazily, when the midx is loaded
	private readonly DfsPackFile[] packsInIdOrder;

	private IMultiPackIndex midx;

	private readonly DfsPackFileMidx @base;

	private readonly DfsPackFileMidxNPacks.VOffsetCalculatorNPacks offsetCalculator;

	/// <summary>Create the DfsPackFileMidx instance for this midx with n packs</summary>
	/// <param name="cache">dfs block cache</param>
	/// <param name="desc">description of the midx</param>
	/// <param name="knownPacks">
	/// known packs, to translate the pack names in coveredPacks into
	///            DfsPackFile instances. It must contain at least all packs
	///            covered by this midx.
	/// </param>
	/// <param name="base">base used by this midx.</param>
	internal DfsPackFileMidxNPacks(DfsBlockCache cache, DfsPackDescription desc, List<DfsPackFile> knownPacks, DfsPackFileMidx @base) : base(cache, desc) {
		this.@base = @base;
		string[] coveredPackNames = desc.CoveredPacks.Stream().Map<string>(new FunctionLambda<DfsPackDescription, string>((a0_) => a0_.PackName)).ToArray<string>(new IntFunctionLambda<string[]>((a0_) => new string[a0_]));
		packsInIdOrder = GetPacksInMidxIdOrder(knownPacks, coveredPackNames);
		offsetCalculator = DfsPackFileMidxNPacks.VOffsetCalculatorNPacks.FromPacks(packsInIdOrder, @base != null ? @base.OffsetCalculator : null);
		this.length = offsetCalculator.MaxOffset;
	}

	private IMultiPackIndex Midx(DfsReader ctx) {
		if (midx != null) {
			return midx;
		}
		DfsStreamKey revKey = desc.GetStreamKey(PackExt.MultiPackIndex);
		// Keep the value parsed in the loader, in case the Ref<> is
		// nullified in ClockBlockCacheTable#reserveSpace
		// before we read its value.
		AtomicReference<IMultiPackIndex> loadedRef = new AtomicReference<IMultiPackIndex>(null);
		DfsBlockCache.Ref<IMultiPackIndex> cachedRef = cache.GetOrLoadRef<IMultiPackIndex>(revKey, REF_POSITION, new DfsBlockCache.RefLoaderLambda<IMultiPackIndex>(() => {
			DfsPackFileMidxNPacks.RefWithSize midx1 = LoadMultiPackIndex(ctx, desc);
			loadedRef.Set(midx1.idx);
			return new DfsBlockCache.Ref<IMultiPackIndex>(revKey, REF_POSITION, midx1.size, midx1.idx);
		}));
		// if (loadedRef.get() == null) {
		// ctx.stats.ridxCacheHit;
		// }
		midx = cachedRef.Get() != null ? cachedRef.Get() : loadedRef.Get();
		return midx;
	}

	private static DfsPackFileMidxNPacks.RefWithSize LoadMultiPackIndex(DfsReader ctx, DfsPackDescription desc) {
		using (IReadableChannel rc = ctx.db.OpenFile(desc, PackExt.MultiPackIndex))
		{
			IMultiPackIndex midx = MultiPackIndexLoader.Read(DfsPackFile.AlignTo8kBlocks(rc));
			// ctx.stats.readIdxBytes += rc.position();
			return new DfsPackFileMidxNPacks.RefWithSize(midx, midx.MemorySize);
		}
	}

	internal sealed class RefWithSize {
		internal readonly IMultiPackIndex idx;

		internal readonly long size;

		internal RefWithSize(IMultiPackIndex idx, long size) {
			this.idx = idx;
			this.size = size;
		}

		/// <returns>idx</returns>
		public IMultiPackIndex Idx() {
			return idx;
		}

		/// <returns>size</returns>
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
		Map<string, DfsPackFile> byName = knownPacks.Stream().Collect<Map<string, DfsPackFile>, object>(Collectors.ToUnmodifiableMap<DfsPackFile, string, DfsPackFile>(new FunctionLambda<DfsPackFile, string>((p) => p.PackDescription.PackName), Function.Identity<DfsPackFile>()));
		DfsPackFile[] result = new DfsPackFile[desc.CoveredPacks.Size()];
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
	protected internal override DfsPackFileMidxNPacks.VOffsetCalculatorNPacks OffsetCalculator => offsetCalculator;

	public override IObjectIdSet AsObjectIdSet(DfsReader ctx) {
		IMultiPackIndex multiPackIndex = Midx(ctx);
		return new ObjectIdSetLambda((arg0) => multiPackIndex.HasObject(arg0));
	}

	public override IPackBitmapIndex GetBitmapIndex(DfsReader ctx) {
		// We have bitmaps only at the bottom of the midx or pack stack
		if (@base != null) {
			return @base.GetBitmapIndex(ctx);
		}
		if (ctx.Options.ShouldUseMidxBitmaps() && PackDescription.HasFileExt(PackExt.BitmapIndex)) {
			// Return our own bitmaps
			return base.GetBitmapIndex(ctx);
		}
		foreach (DfsPackFile pack in packsInIdOrder) {
			IPackBitmapIndex bitmapIndex = pack.GetBitmapIndex(ctx);
			if (bitmapIndex != null) {
				return bitmapIndex;
			}
		}
		return null;
	}

	internal override List<DfsPackFile> FullyIncludedIn(DfsReader ctx, IBitmapIndex.IBitmapBuilder need) {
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

	public override ICommitGraph GetCommitGraph(DfsReader ctx) {
		foreach (DfsPackFile pack in packsInIdOrder) {
			ICommitGraph cg = pack.GetCommitGraph(ctx);
			if (cg != null) {
				return cg;
			}
		}
		return null;
	}

	public override List<ObjectToPack> GetLocalObjects(DfsReader ctx) {
		IMultiPackIndex midx = Midx(ctx);
		int localObjCount = Midx(ctx).ObjectCount;
		List<ObjectToPack> otps = new ArrayList<ObjectToPack>(localObjCount);
		for (int idxPosition = 0; idxPosition < localObjCount; idxPosition++) {
			ObjectId oid = midx.GetObjectAt(idxPosition);
			long offset = offsetCalculator.Encode(midx.GetPackId(idxPosition), midx.GetOffset(idxPosition));
			int objectType = GetObjectType(ctx, offset);
			ObjectToPack otp = new ObjectToPack(oid, objectType);
			otp.Offset = offset;
			otps.Add(otp);
		}
		return otps;
	}

	public override IPackReverseIndex GetReverseIdx(DfsReader ctx) {
		return new DfsPackFileMidxNPacks.MidxReverseIndex(ctx, this, @base == null ? 0 : @base.GetObjectCount(ctx), OffsetCalculator.baseMaxOffset, @base == null ? null : @base.GetReverseIdx(ctx));
	}

	/// <summary>
	/// Count of objects in this pack (i.e. including, recursively, its
	/// base)
	/// </summary>
	/// <param name="ctx">a reader</param>
	/// <returns>count of objects in this pack, including its bases</returns>
	/// <exception cref="System.IO.IOException">an error reading a midx in the chain</exception>
	protected internal override int GetObjectCount(DfsReader ctx) {
		int baseObjectCount = @base == null ? 0 : @base.GetObjectCount(ctx);
		return Midx(ctx).ObjectCount + baseObjectCount;
	}

	protected internal override byte[] GetChecksum(DfsReader ctx) {
		return Midx(ctx).Checksum;
	}

	protected internal override IMultiPackIndex.IMidxIterator LocalIterator(DfsReader ctx) {
		return Midx(ctx).Iterator();
	}

	/// <summary>Packs indexed by this multipack index (base NOT included)</summary>
	/// <value>packs indexed by this multipack index</value>
	public override List<DfsPackFile> CoveredPacks => List.Of<DfsPackFile>(packsInIdOrder);

	/// <summary>Base of this multipack index</summary>
	/// <value>the base of this multipack index</value>
	/// <remarks>If this midx is part of a chain, this is its parent</remarks>
	public override DfsPackFileMidx MultipackIndexBase => @base;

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
			if (skipFound && otp.IsFound) {
				continue;
			}
			int pos = Midx(ctx).FindPosition(otp);
			if (pos < 0) {
				notFoundHere.Add(otp);
				continue;
			}
			long p = offsetCalculator.Encode(Midx(ctx).GetPackId(pos), Midx(ctx).GetOffset(pos));
			otp.Offset = p;
			tmp.Add(otp);
		}
		if (@base != null && !notFoundHere.IsEmpty()) {
			List<DfsObjectToPack> inChain = @base.FindAllFromPack(ctx, notFoundHere, skipFound);
			tmp.AddAll(inChain);
		}
		tmp.Sort(DfsPackFile.OffsetSort);
		return tmp;
	}

	// Visible for testing
	protected internal class VOffsetCalculatorNPacks : DfsPackFileMidx.IVOffsetCalculator {
		internal readonly DfsPackFile[] packs;

		internal readonly long[] accSizes;

		internal readonly long baseMaxOffset;

		internal readonly DfsPackFileMidx.IVOffsetCalculator baseOffsetCalculator;

		internal readonly DfsPackFileMidx.DfsPackOffset poBuffer = new DfsPackFileMidx.DfsPackOffset();

		internal static DfsPackFileMidxNPacks.VOffsetCalculatorNPacks FromPacks(DfsPackFile[] packsInIdOrder, DfsPackFileMidx.IVOffsetCalculator baseOffsetCalculator) {
			long[] accSizes = new long[packsInIdOrder.Length + 1];
			accSizes[0] = 0;
			for (int i = 0; i < packsInIdOrder.Length; i++) {
				accSizes[i + 1] = accSizes[i] + packsInIdOrder[i].PackDescription.GetFileSize(PackExt.Pack);
			}
			return new DfsPackFileMidxNPacks.VOffsetCalculatorNPacks(packsInIdOrder, accSizes, baseOffsetCalculator);
		}

		internal VOffsetCalculatorNPacks(DfsPackFile[] packs, long[] packSizes, DfsPackFileMidx.IVOffsetCalculator baseOffsetCalculator) {
			this.packs = packs;
			this.baseOffsetCalculator = baseOffsetCalculator;
			this.baseMaxOffset = baseOffsetCalculator != null ? baseOffsetCalculator.MaxOffset : 0;
			accSizes = packSizes;
		}

		internal virtual long Encode(int packId, long offset) {
			return offset + accSizes[packId] + baseMaxOffset;
		}

		internal virtual long Encode(IMultiPackIndex.PackOffset location) {
			if (location == null) {
				return -1;
			}
			return Encode(location.PackId, location.Offset);
		}

		internal virtual IMultiPackIndex.PackOffset DecodeLocal(long voffset, IMultiPackIndex.PackOffset @out) {
			if (voffset == -1 || voffset < baseMaxOffset || voffset > MaxOffset) {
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

		public virtual long MaxOffset => accSizes[accSizes.Length - 1] + baseMaxOffset;
	}

	internal sealed class MidxReverseIndex : IPackReverseIndex {
		internal readonly IPackReverseIndex parentRidx;

		internal readonly DfsPackFileMidxNPacks localMidx;

		internal readonly DfsReader ctx;

		internal readonly long baseObjectCount;

		internal readonly long baseMaxOffset;

		internal readonly IMultiPackIndex.PackOffset localPoBuffer = new IMultiPackIndex.PackOffset();

		internal MidxReverseIndex(DfsReader ctx, DfsPackFileMidxNPacks localMidx, long baseObjectCount, long baseMaxOffset, IPackReverseIndex parentRidx) {
			this.ctx = ctx;
			this.parentRidx = parentRidx;
			this.localMidx = localMidx;
			this.baseObjectCount = baseObjectCount;
			this.baseMaxOffset = baseMaxOffset;
		}

		public void VerifyPackChecksum(string packFilePath) {
		}

		internal IMultiPackIndex LoadLocalMidx() {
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
			IMultiPackIndex.PackOffset localPo = localMidx.OffsetCalculator.DecodeLocal(offset, localPoBuffer);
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
			IMultiPackIndex.PackOffset localPo = localMidx.OffsetCalculator.DecodeLocal(offset, localPoBuffer);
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
