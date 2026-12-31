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
using IMultiPackIndex = NGit.Internal.Storage.Midx.IMultiPackIndex;
using IPackIndex = NGit.Internal.Storage.File.IPackIndex;
using IPackReverseIndex = NGit.Internal.Storage.File.IPackReverseIndex;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackOutputStream = NGit.Internal.Storage.Pack.PackOutputStream;

/// <summary>DfsPackFile with the extra methods to support midx.</summary>
/// <remarks>
/// <para>
/// This is an abstract class to keep the inheritance from DfsPackFile and allow
/// a dummy implementation for single packs.
/// </para><para>
/// We implement at this level methods that just translate midx to pack offsets
/// and forward to the pack.</para>
/// </remarks>
public abstract class DfsPackFileMidx : DfsPackFile {
	/// <summary>Create a midx pack</summary>
	/// <param name="cache">dfs block cache</param>
	/// <param name="desc">description of the pack, covering at least one other pack</param>
	/// <param name="requiredPacks">DfsPackFile instances of the covered packs</param>
	/// <param name="base">midx acting a base of this</param>
	/// <returns>a midx pack</returns>
	public static DfsPackFileMidx Create(DfsBlockCache cache, DfsPackDescription desc, List<DfsPackFile> requiredPacks, DfsPackFileMidx @base) {
		if (desc.CoveredPacks.Size() == 1) {
			string coveredPackName = desc.CoveredPacks.Get(0).PackName;
			DfsPackFile coveredPack = requiredPacks.Stream().Filter(new PredicateLambda<DfsPackFile>((p) => p.PackDescription.PackName.Equals(coveredPackName))).FindFirst().OrElseThrow();
			return new DfsPackFileMidxSingle(cache, desc, coveredPack, @base);
		}
		return new DfsPackFileMidxNPacks(cache, desc, requiredPacks, @base);
	}

	/// <summary>Default constructor</summary>
	/// <param name="cache">dfs block cache</param>
	/// <param name="desc">midx pack description</param>
	protected internal DfsPackFileMidx(DfsBlockCache cache, DfsPackDescription desc) : base(cache, desc) {
	}

	/// <summary>Base of this multipack index</summary>
	/// <value>the base of this multipack index</value>
	/// <remarks>If this midx is part of a chain, this is its parent</remarks>
	public abstract DfsPackFileMidx MultipackIndexBase { get; }

	/// <summary>Packs indexed by this multipack index (base NOT included) in midx order.</summary>
	/// <value>
	/// packs indexed by this multipack index in the order used inside
	///         the midx.
	/// </value>
	public abstract List<DfsPackFile> CoveredPacks { get; }

	/// <summary>All packs indexed by this multipack index and its chain</summary>
	/// <value>packs indexed by this multipack index and its parents.</value>
	/// <remarks>
	/// This does not include the inner multipack indexes themselves, only their
	/// covered packs.
	/// </remarks>
	public virtual List<DfsPackFile> AllCoveredPacks {
		get {
			List<DfsPackFile> coveredPacks = new ArrayList<DfsPackFile>(CoveredPacks);
			DfsPackFileMidx @base = MultipackIndexBase;
			while (@base != null) {
				coveredPacks.AddAll(@base.CoveredPacks);
				@base = @base.MultipackIndexBase;
			}
			return coveredPacks;
		}
	}

	/// <summary>
	/// Get the objectId at the corresponding position in the midx chain up to
	/// this point
	/// </summary>
	/// <param name="ctx">a reader for the midx data</param>
	/// <param name="nthPosition">position in midx chain</param>
	/// <returns>the objectId</returns>
	/// <exception cref="System.IO.IOException">a problem reading midx bytes</exception>
	/// <remarks>
	/// In a chain with midx-tip (100 objects) and midx-base (50 objects),
	/// positions 0-49 belong to the base midx and 50-149 to the tip midx.
	/// </remarks>
	internal abstract ObjectId GetObjectAt(DfsReader ctx, long nthPosition);

	/// <summary>
	/// Count of objects in this pack (i.e. including, recursively, its
	/// base)
	/// </summary>
	/// <param name="ctx">a reader</param>
	/// <returns>count of objects in this pack, including its bases</returns>
	/// <exception cref="System.IO.IOException">an error reading a midx in the chain</exception>
	protected internal virtual int GetObjectCount(DfsReader ctx) {
		return (int)PackDescription.ObjectCount;
	}

	/// <summary>Return checksum of the midx</summary>
	/// <param name="ctx">a reader</param>
	/// <returns>checksum of the midx</returns>
	/// <exception cref="System.IO.IOException">an error reading the file</exception>
	protected internal abstract byte[] GetChecksum(DfsReader ctx);

	/// <summary>Get a midx iterator over the contents of *this* midx, without the base.</summary>
	/// <param name="ctx">a ready</param>
	/// <returns>an iterator over the objects in this midx in sha1 order</returns>
	/// <exception cref="System.IO.IOException">an error loading the underlying data</exception>
	protected internal abstract IMultiPackIndex.IMidxIterator LocalIterator(DfsReader ctx);

	public sealed override IPackIndex GetPackIndex(DfsReader ctx) {
		return new DfsPackFileMidx.MidxPackIndex(this, ctx);
	}

	/// <summary>
	/// Return all objects in this midx (not recursively) as ObjectToPack
	/// instances (oid, offset, type). Ordered by sha1.
	/// </summary>
	/// <param name="ctx">a reader</param>
	/// <returns>
	/// list of objects in this midx (NOT in its chain) with offset and
	///         type
	/// </returns>
	/// <exception cref="System.IO.IOException">an error reading the midx</exception>
	/// <remarks>
	/// ObjectToPack is the preferred format for the bitmap builder. This can
	/// probably be optimized.
	/// </remarks>
	public abstract List<ObjectToPack> GetLocalObjects(DfsReader ctx);

	public abstract override IPackReverseIndex GetReverseIdx(DfsReader ctx);

	internal override ObjectLoader Load(DfsReader ctx, long midxOffset) {
		DfsPackFileMidx.DfsPackOffset location = OffsetCalculator.Decode(midxOffset);
		if (location == null) {
			return null;
		}
		return location.Pack.Load(ctx, location.PackOffset);
	}

	internal override void CopyAsIs(PackOutputStream @out, DfsObjectToPack src, bool validate, DfsReader ctx) {
		if ((object)src.pack != (object)this) {
			throw new System.ArgumentException("pack mismatch in object description");
			//$NON-NLS-1$
		}
		DfsPackFileMidx.DfsPackOffset location = OffsetCalculator.Decode(src.offset);
		// The real pack requires the real offset
		src.offset = location.PackOffset;
		location.Pack.CopyAsIs(@out, src, validate, ctx);
		// Restore, just in case
		src.offset = location.PackStart + location.PackOffset;
	}

	internal sealed override byte[] GetDeltaHeader(DfsReader ctx, long pos) {
		DfsPackFileMidx.DfsPackOffset location = OffsetCalculator.Decode(pos);
		return location.Pack.GetDeltaHeader(ctx, location.PackOffset);
	}

	internal sealed override int GetObjectType(DfsReader ctx, long pos) {
		DfsPackFileMidx.DfsPackOffset location = OffsetCalculator.Decode(pos);
		return location.Pack.GetObjectType(ctx, location.PackOffset);
	}

	internal sealed override long GetObjectSize(DfsReader ctx, long pos) {
		if (pos < 0) {
			return -1;
		}
		DfsPackFileMidx.DfsPackOffset location = OffsetCalculator.Decode(pos);
		return location.Pack.GetObjectSize(ctx, location.PackOffset);
	}

	internal sealed override void FillRepresentation(DfsObjectRepresentation r, long offset, DfsReader ctx) {
		DfsPackFileMidx.DfsPackOffset location = OffsetCalculator.Decode(offset);
		if (location == null) {
			throw new System.ArgumentException("Invalid offset in midx");
			//$NON-NLS-1$
		}
		// This will load the reverse index. The multipack index removes
		// duplicated objects, so next offset in midx is not necessarily the
		// following object in pack.
		location.Pack.FillRepresentation(r, location.PackOffset, ctx);
		// We return *our* midx offset, not the one in the pack
		r.offset = offset;
	}

	internal sealed override void FillRepresentation(DfsObjectRepresentation r, long offset, DfsReader ctx, IPackReverseIndex rev) {
		// This method shouldn't be called on the midx pack
		throw new System.NotSupportedException();
	}

	internal sealed override bool IsCorrupt(long offset) {
		// The index must have been loaded before to have this offset
		DfsPackFileMidx.DfsPackOffset location = OffsetCalculator.Decode(offset);
		if (location == null) {
			throw new System.ArgumentException("Invalid offset in midx");
			//$NON-NLS-1$
		}
		return location.Pack.IsCorrupt(location.PackOffset);
	}

	internal sealed override DfsBlock ReadOneBlock(long pos, DfsReader ctx, IReadableChannel rc) {
		// The index must have been loaded before to have this offset
		DfsPackFileMidx.DfsPackOffset location = OffsetCalculator.Decode(pos);
		return new DfsBlockMidx(location.Pack.ReadOneBlock(location.PackOffset, ctx, rc), location.PackStart);
	}

	internal sealed override DfsBlock GetOrLoadBlock(long pos, DfsReader ctx) {
		// The index must have been loaded before to have this offset
		DfsPackFileMidx.DfsPackOffset location = OffsetCalculator.Decode(pos);
		return new DfsBlockMidx(location.Pack.GetOrLoadBlock(location.PackOffset, ctx), location.PackStart);
	}

	/// <summary>Get the object calculator of this midx</summary>
	/// <value>an offset calculator for this midx (including its chain)</value>
	protected internal abstract DfsPackFileMidx.IVOffsetCalculator OffsetCalculator { get; }

	/// <summary>
	/// Translates from midx-offset (considering all packs concatenated in midx
	/// order) to (pack, offset) pair. This covers the whole midx chain.
	/// </summary>
	[Sharpen.JavaName("VOffsetCalculator")]
	protected internal interface IVOffsetCalculator {
		/// <summary>Return the pair of pack and offset from a midx offset</summary>
		/// <param name="voffset">an offset in the midx chain</param>
		/// <returns>the corresponding pack and offset pair</returns>
		DfsPackFileMidx.DfsPackOffset Decode(long voffset);

		/// <summary>Max offset for this DfsPackFileMidx</summary>
		/// <value>max offset for this pack (including its parents)</value>
		long MaxOffset { get; }
	}

	/// <summary>
	/// Data object that keeps a location readable as midx-offset or as
	/// (pack/offset).
	/// </summary>
	/// <remarks>
	/// midx-offset is the offset considering the concatenation of all covered
	/// packs in midx order. Only in the first pack of the base of the midx
	/// chain, the pack offsets match the midx offsets.
	/// </remarks>
	protected internal sealed class DfsPackOffset {
		internal DfsPackFile pack;

		internal long packStart;

		internal long midxOffset;

		/// <summary>Set a location in this instance</summary>
		/// <param name="pack">the pack that contains the object</param>
		/// <param name="packStart">midx-offset where the pack starts</param>
		/// <param name="midxOffset">midx-offset</param>
		/// <returns>an instance with this data</returns>
		internal DfsPackFileMidx.DfsPackOffset SetValues(DfsPackFile pack, long packStart, long midxOffset) {
			this.pack = pack;
			this.packStart = packStart;
			this.midxOffset = midxOffset;
			return this;
		}

		/// <summary>Set only the midx-offset</summary>
		/// <param name="midxOffset">offset in the midx</param>
		/// <returns>and updated DfsPackOffset instance</returns>
		internal DfsPackFileMidx.DfsPackOffset SetMidxOffset(long midxOffset) {
			this.midxOffset = midxOffset;
			return this;
		}

		/// <summary>The pack containing the object</summary>
		/// <value>the pack</value>
		internal DfsPackFile Pack => pack;

		/// <summary>Where the pack starts in the total midx concat of packs</summary>
		/// <value>
		/// offset where the pack starts, when all packs are concatenated
		///         in midx order.
		/// </value>
		/// <remarks>
		/// After loading a block, callers will use "midx-offsets" to refer to
		/// positions. We need this to bring the value to the block.
		/// </remarks>
		internal long PackStart => packStart;

		/// <summary>Offset inside the pack (regular offset)</summary>
		/// <value>offset inside the pack</value>
		internal long PackOffset => midxOffset - packStart;
	}

	internal class MidxPackIndex : IPackIndex {
		internal readonly DfsPackFileMidx pack;

		internal readonly DfsReader ctx;

		internal MidxPackIndex(DfsPackFileMidx pack, DfsReader ctx) {
			this.pack = pack;
			this.ctx = ctx;
		}

		public virtual global::Sharpen.Iterator<IPackIndex.MutableEntry> Iterator() {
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

		public virtual long Offset64Count {
			get {
				// TODO(ifrade): This method seems to be used only for stats.
				// Maybe we can just remove it.
				return 0;
			}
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

		public virtual byte[] Checksum {
			get {
				throw new System.NotSupportedException();
			}
		}
	}
}
