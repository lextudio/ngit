/*
 * Copyright (C) 2026, Google LLC
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using AbbreviatedObjectId = NGit.AbbreviatedObjectId;
using AnyObjectId = NGit.AnyObjectId;
using Config = NGit.Config;
using Constants = NGit.Constants;
using IBitmapIndex = NGit.IBitmapIndex;
using IMultiPackIndex = NGit.Internal.Storage.Midx.IMultiPackIndex;
using JGitText = NGit.Internal.JGitText;
using MidxMetadataReader = NGit.Internal.Storage.Midx.MidxMetadataReader;
using MultiPackIndexLoader = NGit.Internal.Storage.Midx.MultiPackIndexLoader;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackInvalidException = NGit.Errors.PackInvalidException;
using PackOutputStream = NGit.Internal.Storage.Pack.PackOutputStream;

/// <summary>A pack that uses internally a midx</summary>
/// <remarks>
/// This pack answers what it can directly from the midx (e.g. hasObject) and
/// sends to the right pack other calls (e.g. reading the actual object).
/// </remarks>
public class PackMidx : Pack {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(PackMidx));

	private readonly List<Pack> packsInIdOrder;

	private readonly PackMidx.OffsetCalculator offsetCalculator;

	private volatile global::NGit.Internal.Util.IOptionally<IMultiPackIndex> midx = global::NGit.Internal.Util.IOptionally.DoEmpty<IMultiPackIndex>();

	// TODO(ifrade): Encapsulate invalid/invalidatingCause in Pack to reuse here
	private System.IO.IOException invalidatingCause;

	/// <summary>Construct a reader for existing, pre-indexed packfiles.</summary>
	/// <param name="cfg">configuration this directory consults for write settings.</param>
	/// <param name="midxFile">path of the <c>.midx</c> file holding the data.</param>
	/// <param name="knownPacks">packs in the repo to find the packs covered by this midx</param>
	/// <exception cref="System.IO.IOException">an error reading any of the files involved</exception>
	public PackMidx(Config cfg, File midxFile, List<Pack> knownPacks) : base(cfg, midxFile, null) {
		MidxMetadataReader.MidxMetadata midxMeta = MidxMetadataReader.Read(midxFile);
		// Maybe we could load only the packnames chunk at this point
		SetPackChecksum(midxMeta.Checksum());
		string[] packNames = midxMeta.PackNames().ToArray<string>(new string[0]);
		Map<string, Pack> knownPacksByName = knownPacks.Stream().Collect<Map<string, Pack>, object>(Collectors.ToMap<Pack, string, Pack>(new FunctionLambda<Pack, string>((p) => p.PackFile.Create(PackExt.Index).GetName()), Function.Identity<Pack>()));
		packsInIdOrder = Arrays.Stream<string>(packNames).Map<Pack>(new FunctionLambda<string, Pack>((arg0) => knownPacksByName.Get(arg0))).Filter(new PredicateLambda<Pack>((a0_) => Objects.NonNull(a0_))).ToList();
		if (packsInIdOrder.Size() != packNames.Length) {
			throw new System.IO.IOException("Midx refers to packs not in the pack list");
			//$NON-NLS-1$
		}
		offsetCalculator = new PackMidx.OffsetCalculator(packsInIdOrder.Stream().MapToLong(new ToLongFunctionLambda<Pack>((p) => p.PackFile.Length())).ToArray());
		ObjectId checksumHex = ObjectId.FromRaw(midxMeta.Checksum());
		File midxBitmaps = new File(midxFile.GetParentFile(), Strings.Format("%s-%s.bitmap", Constants.MidxFile, checksumHex.Name()));
		if (midxBitmaps.Exists()) {
			if (midxMeta.HasReverseIndex()) {
				SetBitmapIndexFile(new global::NGit.Internal.Storage.File.PackFile(midxBitmaps));
			}
			else {
				// git 2.34/2.35 wrote the bitmap with a separate .rev file
				// and no RIDX chunk, so the positions are unresolvable.
				// Ignore and warn.
				LOG.Warn(MessageFormat.Format(JGitText.Get().midxBitmapWithoutReverseIndex, midxBitmaps.GetName()));
			}
		}
	}

	/// <summary>Return the packs covered by this midx (in midx order)</summary>
	/// <value>packs covered by this midx</value>
	public override List<Pack> CoveredPacks => packsInIdOrder;

	protected internal override List<Pack> FullyIncludedIn(IBitmapIndex.IBitmapBuilder needBitmaps) {
		IPackBitmapIndex bitmapIndex = BitmapIndex;
		if (needBitmaps.RemoveAllOrNone(bitmapIndex)) {
			return CoveredPacks;
		}
		return Collections.EmptyList<Pack>();
	}

	// The index views are created on each call, so that only the Optionally
	// holding the midx keeps it reachable.
	public override IPackIndex Index {
		get {
			try {
				return new PackMidx.MidxPackIndex(Midx, offsetCalculator);
			}
			catch (System.IO.IOException e) {
				throw new UncheckedIOException(e);
			}
		}
	}

	public override IPackReverseIndex ReverseIdx {
		get {
			try {
				return new PackMidx.MidxPackReverseIndex(Midx, offsetCalculator);
			}
			catch (System.IO.IOException e) {
				throw new UncheckedIOException(e);
			}
		}
	}

	public override bool HasObjectSizeIndex() {
		return false;
	}

	public override long ObjectSizeIndexCount => 0;

	public override long GetIndexedObjectSize(AnyObjectId id) {
		throw new System.NotSupportedException();
	}

	public override bool HasObject(AnyObjectId id) {
		return Midx.HasObject(id);
	}

	public override bool ShouldBeKept() {
		return false;
	}

	internal override ObjectLoader Get(WindowCursor curs, AnyObjectId id) {
		int pos = Midx.FindPosition(id);
		if (pos < 0) {
			return null;
		}
		return packsInIdOrder.Get(Midx.GetPackId(pos)).Get(curs, id);
	}

	internal override void Resolve(Set<ObjectId> matches, AbbreviatedObjectId id, int matchLimit) {
		Midx.Resolve(matches, id, matchLimit);
	}

	protected internal override void CloseIndices() {
		lock (this) {
			foreach (Pack p in CoveredPacks) {
				p.CloseIndices();
			}
			midx = global::NGit.Internal.Util.IOptionally.DoEmpty<IMultiPackIndex>();
			base.CloseIndices();
		}
	}

	public override global::Sharpen.Iterator<IPackIndex.MutableEntry> Iterator() {
		return Index.Iterator();
	}

	internal override long ObjectCount => Midx.ObjectCount;

	internal override ObjectId FindObjectForOffset(long offset) {
		IMultiPackIndex.PackOffset decode = offsetCalculator.Decode(offset);
		if (decode == null) {
			return null;
		}
		IMultiPackIndex theMidx = Midx;
		int bitmapPosition = theMidx.FindBitmapPosition(decode);
		if (bitmapPosition < 0) {
			throw new System.InvalidOperationException("Object in midx without ridx position");
		}
		return theMidx.GetObjectAtBitmapPosition(bitmapPosition);
	}

	internal override ObjectId PackChecksum {
		get {
			try {
				return ObjectId.FromRaw(Midx.Checksum);
			}
			catch (System.IO.IOException e) {
				throw new UncheckedIOException(e);
			}
		}
	}

	internal override void CopyPackAsIs(PackOutputStream @out, WindowCursor curs) {
		foreach (Pack p in packsInIdOrder) {
			p.CopyPackAsIs(@out, curs);
		}
	}

	internal override bool BeginWindowCache() {
		bool startedWindow = false;
		foreach (Pack p in packsInIdOrder) {
			startedWindow |= p.BeginWindowCache();
		}
		return startedWindow;
	}

	internal override bool EndWindowCache() {
		bool lastWindow = false;
		foreach (Pack p in packsInIdOrder) {
			lastWindow |= p.EndWindowCache();
		}
		return lastWindow;
	}

	internal override ByteArrayWindow Read(long pos, int size) {
		IMultiPackIndex.PackOffset po = offsetCalculator.Decode(pos);
		if (po == null) {
			throw new System.ArgumentException("Invalid offset " + pos);
		}
		return packsInIdOrder.Get(po.PackId).Read(po.Offset, size);
	}

	internal override ByteWindow Mmap(long pos, int size) {
		IMultiPackIndex.PackOffset po = offsetCalculator.Decode(pos);
		if (po == null) {
			throw new System.ArgumentException("Invalid offset " + pos);
		}
		return packsInIdOrder.Get(po.PackId).Mmap(po.Offset, size);
	}

	internal override ObjectLoader Load(WindowCursor curs, long pos) {
		IMultiPackIndex.PackOffset po = offsetCalculator.Decode(pos);
		if (po == null) {
			throw new System.ArgumentException("Invalid offset " + pos);
		}
		return packsInIdOrder.Get(po.PackId).Load(curs, po.Offset);
	}

	internal override byte[] GetDeltaHeader(WindowCursor wc, long pos) {
		IMultiPackIndex.PackOffset po = offsetCalculator.Decode(pos);
		if (po == null) {
			throw new System.ArgumentException("Invalid offset " + pos);
		}
		return packsInIdOrder.Get(po.PackId).GetDeltaHeader(wc, po.Offset);
	}

	internal override int GetObjectType(WindowCursor curs, long pos) {
		IMultiPackIndex.PackOffset po = offsetCalculator.Decode(pos);
		if (po == null) {
			throw new System.ArgumentException("Invalid offset " + pos);
		}
		return packsInIdOrder.Get(po.PackId).GetObjectType(curs, po.Offset);
	}

	internal override long GetObjectSize(WindowCursor curs, AnyObjectId id) {
		int pos = Midx.FindPosition(id);
		if (pos < 0) {
			return -1;
		}
		return packsInIdOrder.Get(Midx.GetPackId(pos)).GetObjectSize(curs, Midx.GetOffset(pos));
	}

	internal override long GetObjectSize(WindowCursor curs, long pos) {
		IMultiPackIndex.PackOffset po = offsetCalculator.Decode(pos);
		if (po == null) {
			throw new System.ArgumentException("Invalid offset " + pos);
		}
		return packsInIdOrder.Get(po.PackId).GetObjectSize(curs, po.Offset);
	}

	internal override LocalObjectRepresentation Representation(WindowCursor curs, AnyObjectId objectId) {
		int pos = Midx.FindPosition(objectId);
		if (pos < 0) {
			return null;
		}
		return packsInIdOrder.Get(Midx.GetPackId(pos)).Representation(curs, objectId);
	}

	private IMultiPackIndex Midx {
		get {
			Optional<IMultiPackIndex> optional = midx.Optional;
			if (optional.IsPresent()) {
				return optional.Get();
			}
			return MemoizeMidxIfNeeded();
		}
	}

	private IMultiPackIndex MemoizeMidxIfNeeded() {
		lock (this) {
			if (Invalid()) {
				throw new PackInvalidException(PackFile, invalidatingCause);
			}
			Optional<IMultiPackIndex> optional = midx.Optional;
			if (optional.IsPresent()) {
				return optional.Get();
			}
			try {
				IMultiPackIndex loadedMidx = MultiPackIndexLoader.Open(PackFile);
				midx = Optionally<IMultiPackIndex>(loadedMidx);
				return loadedMidx;
			}
			catch (System.IO.IOException e) {
				SetInvalid();
				invalidatingCause = e;
				throw e;
			}
		}
	}

	internal class OffsetCalculator {
		internal readonly long[] accSizes;

		internal OffsetCalculator(long[] packSizes) {
			accSizes = new long[packSizes.Length];
			accSizes[0] = 0;
			for (int i = 1; i < packSizes.Length; i++) {
				accSizes[i] = accSizes[i - 1] + packSizes[i - 1];
			}
		}

		internal virtual long Encode(int packId, long offset) {
			return accSizes[packId] + offset;
		}

		// TODO: Callers of this method only need primitive packId and offset
		// values. Providing primitive lookup methods on OffsetCalculator would
		// avoid allocating a PackOffset instance per call.
		internal virtual IMultiPackIndex.PackOffset Decode(long totalOffset) {
			if (totalOffset < 0) {
				return null;
			}
			for (int i = accSizes.Length - 1; i >= 0; i--) {
				if (totalOffset >= accSizes[i]) {
					return IMultiPackIndex.PackOffset.Create(i, totalOffset - accSizes[i]);
				}
			}
			return null;
		}
	}

	internal class MidxPackIndex : IPackIndex {
		internal readonly IMultiPackIndex midx;

		internal readonly PackMidx.OffsetCalculator offsetCalculator;

		internal MidxPackIndex(IMultiPackIndex midx, PackMidx.OffsetCalculator offsetCalculator) {
			this.midx = midx;
			this.offsetCalculator = offsetCalculator;
		}

		internal sealed class Iterator_1 : global::Sharpen.Iterator<IPackIndex.MutableEntry> {
			internal Iterator_1(PackMidx.MidxPackIndex outer_, IMultiPackIndex.IMidxIterator val_it) {
				this.outer_ = outer_;
				this.val_it = val_it;
			}

			internal readonly IPackIndex.MutableEntry me = new IPackIndex.MutableEntry();

			public bool HasNext() {
				return val_it.HasNext();
			}

			public IPackIndex.MutableEntry Next() {
				IMultiPackIndex.MutableEntry entry = val_it.Next();
				me.idBuffer.FromObjectId(entry.ObjectId);
				me.offset = outer_.offsetCalculator.Encode(entry.PackId, entry.Offset);
				return me;
			}

			internal readonly IMultiPackIndex.IMidxIterator val_it;

			internal readonly PackMidx.MidxPackIndex outer_;
		}

		public virtual global::Sharpen.Iterator<IPackIndex.MutableEntry> Iterator() {
			IMultiPackIndex.IMidxIterator it = midx.Iterator();
			return new Iterator_1(this, it);
		}

		public virtual long GetObjectCount() {
			return midx.ObjectCount;
		}

		public virtual long Offset64Count => 0;

		public virtual ObjectId GetObjectId(long nthPosition) {
			if (nthPosition < 0) {
				throw new System.ArgumentException();
			}
			return midx.GetObjectAt((int)nthPosition);
		}

		public virtual long GetOffset(long nthPosition) {
			return offsetCalculator.Encode(midx.GetPackId((int)nthPosition), midx.GetOffset((int)nthPosition));
		}

		public virtual long FindOffset(AnyObjectId objId) {
			int pos = midx.FindPosition(objId);
			if (pos < 0) {
				return -1;
			}
			return offsetCalculator.Encode(midx.GetPackId(pos), midx.GetOffset(pos));
		}

		public virtual int FindPosition(AnyObjectId objId) {
			return midx.FindPosition(objId);
		}

		public virtual long FindCRC32(AnyObjectId objId) {
			throw new System.NotSupportedException();
		}

		public virtual bool HasCRC32Support() {
			return false;
		}

		public virtual void Resolve(Set<ObjectId> matches, AbbreviatedObjectId id, int matchLimit) {
			midx.Resolve(matches, id, matchLimit);
		}

		public virtual byte[] Checksum => midx.Checksum;
	}

	internal sealed class MidxPackReverseIndex : IPackReverseIndex {
		internal readonly IMultiPackIndex midx;

		internal readonly PackMidx.OffsetCalculator offsetCalculator;

		internal MidxPackReverseIndex(IMultiPackIndex midx, PackMidx.OffsetCalculator offsetCalculator) {
			this.midx = midx;
			this.offsetCalculator = offsetCalculator;
		}

		public void VerifyPackChecksum(string packFilePath) {
		}

		public ObjectId FindObject(long offset) {
			IMultiPackIndex.PackOffset po = offsetCalculator.Decode(offset);
			int revPos = midx.FindBitmapPosition(po);
			return midx.GetObjectAtBitmapPosition(revPos);
		}

		public long FindNextOffset(long offset, long maxOffset) {
			throw new System.NotSupportedException();
		}

		public int FindPosition(long offset) {
			IMultiPackIndex.PackOffset po = offsetCalculator.Decode(offset);
			return midx.FindBitmapPosition(po);
		}

		public ObjectId FindObjectByPosition(int nthPosition) {
			return midx.GetObjectAtBitmapPosition(nthPosition);
		}
	}
}
