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
using MultiPackIndex = NGit.Internal.Storage.Midx.MultiPackIndex;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackIndex = NGit.Internal.Storage.File.PackIndex;
using PackOutputStream = NGit.Internal.Storage.Pack.PackOutputStream;
using PackReverseIndex = NGit.Internal.Storage.File.PackReverseIndex;

/*
 * DfsPackFile with the extra methods to support midx.
 * <p>
 * This is an abstract class to keep the inheritance from DfsPackFile and allow
 * a dummy implementation for single packs.
 * <p>
 * We implement at this level methods that just translate midx to pack offsets
 * and forward to the pack.
 */
public abstract class DfsPackFileMidx : DfsPackFile {
	/*
	 * Create a midx pack
	 *
	 * @param cache
	 *            dfs block cache
	 * @param desc
	 *            description of the pack, covering at least one other pack
	 * @param requiredPacks
	 *            DfsPackFile instances of the covered packs
	 * @param base
	 *            midx acting a base of this
	 * @return a midx pack
	 */
	public static DfsPackFileMidx Create(DfsBlockCache cache, DfsPackDescription desc, List<DfsPackFile> requiredPacks, DfsPackFileMidx @base) {
		if (desc.GetCoveredPacks().Size() == 1) {
			string coveredPackName = desc.GetCoveredPacks().Get(0).GetPackName();
			DfsPackFile coveredPack = requiredPacks.Stream().Filter(new PredicateLambda<DfsPackFile>((p) => p.GetPackDescription().GetPackName().Equals(coveredPackName))).FindFirst().OrElseThrow();
			return new DfsPackFileMidxSingle(cache, desc, coveredPack, @base);
		}
		return new DfsPackFileMidxNPacks(cache, desc, requiredPacks, @base);
	}

	/*
	 * Default constructor
	 *
	 * @param cache
	 *            dfs block cache
	 * @param desc
	 *            midx pack description
	 */
	protected internal DfsPackFileMidx(DfsBlockCache cache, DfsPackDescription desc) : base(cache, desc) {
	}

	/*
	 * Base of this multipack index
	 * <p>
	 * If this midx is part of a chain, this is its parent
	 *
	 * @return the base of this multipack index
	 */
	public abstract DfsPackFileMidx GetMultipackIndexBase();

	/*
	 * Packs indexed by this multipack index (base NOT included) in midx order.
	 *
	 * @return packs indexed by this multipack index in the order used inside
	 *         the midx.
	 */
	public abstract List<DfsPackFile> GetCoveredPacks();

	/*
	 * All packs indexed by this multipack index and its chain
	 * <p>
	 * This does not include the inner multipack indexes themselves, only their
	 * covered packs.
	 *
	 * @return packs indexed by this multipack index and its parents.
	 */
	public virtual List<DfsPackFile> GetAllCoveredPacks() {
		List<DfsPackFile> coveredPacks = new ArrayList<DfsPackFile>(GetCoveredPacks());
		DfsPackFileMidx @base = GetMultipackIndexBase();
		while (@base != null) {
			coveredPacks.AddAll(@base.GetCoveredPacks());
			@base = @base.GetMultipackIndexBase();
		}
		return coveredPacks;
	}

	/*
	 * Get the objectId at the corresponding position in the midx chain up to
	 * this point
	 * <p>
	 * In a chain with midx-tip (100 objects) and midx-base (50 objects),
	 * positions 0-49 belong to the base midx and 50-149 to the tip midx.
	 *
	 * @param ctx
	 *            a reader for the midx data
	 * @param nthPosition
	 *            position in midx chain
	 * @return the objectId
	 * @throws IOException
	 *             a problem reading midx bytes
	 */
	internal abstract ObjectId GetObjectAt(DfsReader ctx, long nthPosition);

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
	protected internal virtual int GetObjectCount(DfsReader ctx) {
		return (int)GetPackDescription().GetObjectCount();
	}

	/*
	 * Return checksum of the midx
	 *
	 * @param ctx
	 *            a reader
	 * @return checksum of the midx
	 * @throws IOException
	 *             an error reading the file
	 */
	protected internal abstract byte[] GetChecksum(DfsReader ctx);

	/*
	 * Get a midx iterator over the contents of *this* midx, without the base.
	 *
	 * @param ctx
	 *            a ready
	 * @return an iterator over the objects in this midx in sha1 order
	 * @throws IOException
	 *             an error loading the underlying data
	 */
	protected internal abstract MultiPackIndex.MidxIterator LocalIterator(DfsReader ctx);

	public sealed override PackIndex GetPackIndex(DfsReader ctx) {
		return new DfsPackFileMidx.MidxPackIndex(this, ctx);
	}

	/*
	 * Return all objects in this midx (not recursively) as ObjectToPack
	 * instances (oid, offset, type). Ordered by sha1.
	 * <p>
	 * ObjectToPack is the preferred format for the bitmap builder. This can
	 * probably be optimized.
	 *
	 * @param ctx
	 *            a reader
	 * @return list of objects in this midx (NOT in its chain) with offset and
	 *         type
	 * @throws IOException
	 *             an error reading the midx
	 */
	public abstract List<ObjectToPack> GetLocalObjects(DfsReader ctx);

	public abstract override PackReverseIndex GetReverseIdx(DfsReader ctx);

	internal override ObjectLoader Load(DfsReader ctx, long midxOffset) {
		DfsPackFileMidx.DfsPackOffset location = GetOffsetCalculator().Decode(midxOffset);
		if (location == null) {
			return null;
		}
		return location.GetPack().Load(ctx, location.GetPackOffset());
	}

	internal override void CopyAsIs(PackOutputStream @out, DfsObjectToPack src, bool validate, DfsReader ctx) {
		if ((object)src.pack != (object)this) {
			throw new System.ArgumentException("pack mismatch in object description");
			//$NON-NLS-1$
		}
		DfsPackFileMidx.DfsPackOffset location = GetOffsetCalculator().Decode(src.offset);
		// The real pack requires the real offset
		src.offset = location.GetPackOffset();
		location.GetPack().CopyAsIs(@out, src, validate, ctx);
		// Restore, just in case
		src.offset = location.GetPackStart() + location.GetPackOffset();
	}

	internal sealed override byte[] GetDeltaHeader(DfsReader ctx, long pos) {
		DfsPackFileMidx.DfsPackOffset location = GetOffsetCalculator().Decode(pos);
		return location.GetPack().GetDeltaHeader(ctx, location.GetPackOffset());
	}

	internal sealed override int GetObjectType(DfsReader ctx, long pos) {
		DfsPackFileMidx.DfsPackOffset location = GetOffsetCalculator().Decode(pos);
		return location.GetPack().GetObjectType(ctx, location.GetPackOffset());
	}

	internal sealed override long GetObjectSize(DfsReader ctx, long pos) {
		if (pos < 0) {
			return -1;
		}
		DfsPackFileMidx.DfsPackOffset location = GetOffsetCalculator().Decode(pos);
		return location.GetPack().GetObjectSize(ctx, location.GetPackOffset());
	}

	internal sealed override void FillRepresentation(DfsObjectRepresentation r, long offset, DfsReader ctx) {
		DfsPackFileMidx.DfsPackOffset location = GetOffsetCalculator().Decode(offset);
		if (location == null) {
			throw new System.ArgumentException("Invalid offset in midx");
			//$NON-NLS-1$
		}
		// This will load the reverse index. The multipack index removes
		// duplicated objects, so next offset in midx is not necessarily the
		// following object in pack.
		location.GetPack().FillRepresentation(r, location.GetPackOffset(), ctx);
		// We return *our* midx offset, not the one in the pack
		r.offset = offset;
	}

	internal sealed override void FillRepresentation(DfsObjectRepresentation r, long offset, DfsReader ctx, PackReverseIndex rev) {
		// This method shouldn't be called on the midx pack
		throw new System.NotSupportedException();
	}

	internal sealed override bool IsCorrupt(long offset) {
		// The index must have been loaded before to have this offset
		DfsPackFileMidx.DfsPackOffset location = GetOffsetCalculator().Decode(offset);
		if (location == null) {
			throw new System.ArgumentException("Invalid offset in midx");
			//$NON-NLS-1$
		}
		return location.GetPack().IsCorrupt(location.GetPackOffset());
	}

	internal sealed override DfsBlock ReadOneBlock(long pos, DfsReader ctx, ReadableChannel rc) {
		// The index must have been loaded before to have this offset
		DfsPackFileMidx.DfsPackOffset location = GetOffsetCalculator().Decode(pos);
		return new DfsBlockMidx(location.GetPack().ReadOneBlock(location.GetPackOffset(), ctx, rc), location.GetPackStart());
	}

	internal sealed override DfsBlock GetOrLoadBlock(long pos, DfsReader ctx) {
		// The index must have been loaded before to have this offset
		DfsPackFileMidx.DfsPackOffset location = GetOffsetCalculator().Decode(pos);
		return new DfsBlockMidx(location.GetPack().GetOrLoadBlock(location.GetPackOffset(), ctx), location.GetPackStart());
	}

	/*
	 * Get the object calculator of this midx
	 *
	 * @return an offset calculator for this midx (including its chain)
	 */
	protected internal abstract DfsPackFileMidx.VOffsetCalculator GetOffsetCalculator();

	/*
	 * Translates from midx-offset (considering all packs concatenated in midx
	 * order) to (pack, offset) pair. This covers the whole midx chain.
	 *
	 * @implNote implementations take care of the encoding and chaining offset
	 *           calculators.
	 */
	protected internal interface VOffsetCalculator {
		/*
		 * Return the pair of pack and offset from a midx offset
		 *
		 * @param voffset
		 *            an offset in the midx chain
		 * @return the corresponding pack and offset pair
		 */
		DfsPackFileMidx.DfsPackOffset Decode(long voffset);

		/*
		 * Max offset for this DfsPackFileMidx
		 *
		 * @return max offset for this pack (including its parents)
		 */
		long GetMaxOffset();
	}

	/*
	 * Data object that keeps a location readable as midx-offset or as
	 * (pack/offset).
	 * <p>
	 * midx-offset is the offset considering the concatenation of all covered
	 * packs in midx order. Only in the first pack of the base of the midx
	 * chain, the pack offsets match the midx offsets.
	 */
	protected internal sealed class DfsPackOffset {
		internal DfsPackFile pack;

		internal long packStart;

		internal long midxOffset;

		/*
		 * Set a location in this instance
		 *
		 * @param pack
		 *            the pack that contains the object
		 * @param packStart
		 *            midx-offset where the pack starts
		 * @param midxOffset
		 *            midx-offset
		 * @return an instance with this data
		 */
		internal DfsPackFileMidx.DfsPackOffset SetValues(DfsPackFile pack, long packStart, long midxOffset) {
			this.pack = pack;
			this.packStart = packStart;
			this.midxOffset = midxOffset;
			return this;
		}

		/*
		 * Set only the midx-offset
		 *
		 * @param midxOffset
		 *            offset in the midx
		 * @return and updated DfsPackOffset instance
		 */
		internal DfsPackFileMidx.DfsPackOffset SetMidxOffset(long midxOffset) {
			this.midxOffset = midxOffset;
			return this;
		}

		/*
		 * The pack containing the object
		 *
		 * @return the pack
		 */
		internal DfsPackFile GetPack() {
			return pack;
		}

		/*
		 * Where the pack starts in the total midx concat of packs
		 * <p>
		 * After loading a block, callers will use "midx-offsets" to refer to
		 * positions. We need this to bring the value to the block.
		 *
		 * @return offset where the pack starts, when all packs are concatenated
		 *         in midx order.
		 */
		internal long GetPackStart() {
			return packStart;
		}

		/*
		 * Offset inside the pack (regular offset)
		 *
		 * @return offset inside the pack
		 */
		internal long GetPackOffset() {
			return midxOffset - packStart;
		}
	}

	internal class MidxPackIndex : PackIndex {
		internal readonly DfsPackFileMidx pack;

		internal readonly DfsReader ctx;

		internal MidxPackIndex(DfsPackFileMidx pack, DfsReader ctx) {
			this.pack = pack;
			this.ctx = ctx;
		}

		public virtual global::Sharpen.Iterator<PackIndex.MutableEntry> Iterator() {
			throw new System.NotSupportedException("Not implemented yet");
		}

		public virtual long GetObjectCount() {
			try {
				return pack.GetObjectCount(ctx);
			}
			catch (System.IO.IOException e) {
				throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
			}
		}

		public virtual long GetOffset64Count() {
			// TODO(ifrade): This method seems to be used only for stats.
			// Maybe we can just remove it.
			return 0;
		}

		public virtual ObjectId GetObjectId(long nthPosition) {
			try {
				return pack.GetObjectAt(ctx, nthPosition);
			}
			catch (System.IO.IOException e) {
				throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
			}
		}

		public virtual long GetOffset(long nthPosition) {
			ObjectId objectAt;
			try {
				objectAt = pack.GetObjectAt(ctx, nthPosition);
			}
			catch (System.IO.IOException e) {
				throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
			}
			if (objectAt == null) {
				return -1;
			}
			return FindOffset(objectAt);
		}

		public virtual long FindOffset(AnyObjectId objId) {
			try {
				return pack.FindOffset(ctx, objId);
			}
			catch (System.IO.IOException e) {
				throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
			}
		}

		public virtual int FindPosition(AnyObjectId objId) {
			try {
				return pack.FindIdxPosition(ctx, objId);
			}
			catch (System.IO.IOException e) {
				throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
			}
		}

		public virtual long FindCRC32(AnyObjectId objId) {
			throw new System.NotSupportedException();
		}

		public virtual bool HasCRC32Support() {
			return false;
		}

		public virtual void Resolve(Set<ObjectId> matches, AbbreviatedObjectId id, int matchLimit) {
			pack.Resolve(ctx, matches, id, matchLimit);
		}

		public virtual byte[] GetChecksum() {
			throw new System.NotSupportedException();
		}
	}
}
