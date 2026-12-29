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
using BitmapIndex = NGit.BitmapIndex;
using Config = NGit.Config;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using MidxMetadataReader = NGit.Internal.Storage.Midx.MidxMetadataReader;
using MultiPackIndex = NGit.Internal.Storage.Midx.MultiPackIndex;
using MultiPackIndexLoader = NGit.Internal.Storage.Midx.MultiPackIndexLoader;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackInvalidException = NGit.Errors.PackInvalidException;
using PackOutputStream = NGit.Internal.Storage.Pack.PackOutputStream;

/*
 * A pack that uses internally a midx
 * <p>
 * This pack answers what it can directly from the midx (e.g. hasObject) and
 * sends to the right pack other calls (e.g. reading the actual object).
 */
public class PackMidx : Pack {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(PackMidx));

	private readonly List<Pack> packsInIdOrder;

	private readonly PackMidx.OffsetCalculator offsetCalculator;

	private volatile global::NGit.Internal.Util.Optionally<MultiPackIndex> midx = global::NGit.Internal.Util.Optionally.DoEmpty<MultiPackIndex>();

	// TODO(ifrade): Encapsulate invalid/invalidatingCause in Pack to reuse here
	private System.IO.IOException invalidatingCause;

	/*
	 * Construct a reader for existing, pre-indexed packfiles.
	 *
	 * @param cfg
	 *            configuration this directory consults for write settings.
	 * @param midxFile
	 *            path of the <code>.midx</code> file holding the data.
	 * @param knownPacks
	 *            packs in the repo to find the packs covered by this midx
	 * @throws IOException
	 *             an error reading any of the files involved
	 */
	public PackMidx(Config cfg, File midxFile, List<Pack> knownPacks) : base(cfg, midxFile, null) {
		MidxMetadataReader.MidxMetadata midxMeta = MidxMetadataReader.Read(midxFile);
		// Maybe we could load only the packnames chunk at this point
		SetPackChecksum(midxMeta.Checksum());
		string[] packNames = midxMeta.PackNames().ToArray<string>(new string[0]);
		Map<string, Pack> knownPacksByName = knownPacks.Stream().Collect<Map<string, Pack>, object>(Collectors.ToMap<Pack, string, Pack>(new FunctionLambda<Pack, string>((p) => p.GetPackFile().Create(PackExt.INDEX).GetName()), Function.Identity<Pack>()));
		packsInIdOrder = Arrays.Stream<string>(packNames).Map<Pack>(new FunctionLambda<string, Pack>((arg0) => knownPacksByName.Get(arg0))).Filter(new PredicateLambda<Pack>((a0_) => Objects.NonNull(a0_))).ToList();
		if (packsInIdOrder.Size() != packNames.Length) {
			throw new System.IO.IOException("Midx refers to packs not in the pack list");
			//$NON-NLS-1$
		}
		offsetCalculator = new PackMidx.OffsetCalculator(packsInIdOrder.Stream().MapToLong(new ToLongFunctionLambda<Pack>((p) => p.GetPackFile().Length())).ToArray());
		ObjectId checksumHex = ObjectId.FromRaw(midxMeta.Checksum());
		File midxBitmaps = new File(midxFile.GetParentFile(), Strings.Format("%s-%s.bitmap", Constants.MIDX_FILE, checksumHex.Name()));
		if (midxBitmaps.Exists()) {
			if (midxMeta.HasReverseIndex()) {
				SetBitmapIndexFile(new PackFile(midxBitmaps));
			}
			else {
				// git 2.34/2.35 wrote the bitmap with a separate .rev file
				// and no RIDX chunk, so the positions are unresolvable.
				// Ignore and warn.
				LOG.Warn(MessageFormat.Format(JGitText.Get().midxBitmapWithoutReverseIndex, midxBitmaps.GetName()));
			}
		}
	}

	/*
	 * Return the packs covered by this midx (in midx order)
	 *
	 * @return packs covered by this midx
	 */
	public override List<Pack> GetCoveredPacks() {
		return packsInIdOrder;
	}

	protected internal override List<Pack> FullyIncludedIn(BitmapIndex.BitmapBuilder needBitmaps) {
		PackBitmapIndex bitmapIndex = GetBitmapIndex();
		if (needBitmaps.RemoveAllOrNone(bitmapIndex)) {
			return GetCoveredPacks();
		}
		return Collections.EmptyList<Pack>();
	}

	// The index views are created on each call, so that only the Optionally
	// holding the midx keeps it reachable.
	public override PackIndex GetIndex() {
		try {
			return new PackMidx.MidxPackIndex(GetMidx(), offsetCalculator);
		}
		catch (System.IO.IOException e) {
			throw new UncheckedIOException(e);
		}
	}

	public override PackReverseIndex GetReverseIdx() {
		try {
			return new PackMidx.MidxPackReverseIndex(GetMidx(), offsetCalculator);
		}
		catch (System.IO.IOException e) {
			throw new UncheckedIOException(e);
		}
	}

	public override bool HasObjectSizeIndex() {
		return false;
	}

	public override long GetObjectSizeIndexCount() {
		return 0;
	}

	public override long GetIndexedObjectSize(AnyObjectId id) {
		throw new System.NotSupportedException();
	}

	public override bool HasObject(AnyObjectId id) {
		return GetMidx().HasObject(id);
	}

	public override bool ShouldBeKept() {
		return false;
	}

	internal override ObjectLoader Get(WindowCursor curs, AnyObjectId id) {
		int pos = GetMidx().FindPosition(id);
		if (pos < 0) {
			return null;
		}
		return packsInIdOrder.Get(GetMidx().GetPackId(pos)).Get(curs, id);
	}

	internal override void Resolve(Set<ObjectId> matches, AbbreviatedObjectId id, int matchLimit) {
		GetMidx().Resolve(matches, id, matchLimit);
	}

	protected internal override void CloseIndices() {
		lock (this) {
			foreach (Pack p in GetCoveredPacks()) {
				p.CloseIndices();
			}
			midx = global::NGit.Internal.Util.Optionally.DoEmpty<MultiPackIndex>();
			base.CloseIndices();
		}
	}

	public override global::Sharpen.Iterator<PackIndex.MutableEntry> Iterator() {
		return GetIndex().Iterator();
	}

	internal override long GetObjectCount() {
		return GetMidx().GetObjectCount();
	}

	internal override ObjectId FindObjectForOffset(long offset) {
		MultiPackIndex.PackOffset decode = offsetCalculator.Decode(offset);
		if (decode == null) {
			return null;
		}
		MultiPackIndex theMidx = GetMidx();
		int bitmapPosition = theMidx.FindBitmapPosition(decode);
		if (bitmapPosition < 0) {
			throw new System.InvalidOperationException("Object in midx without ridx position");
		}
		return theMidx.GetObjectAtBitmapPosition(bitmapPosition);
	}

	internal override ObjectId GetPackChecksum() {
		try {
			return ObjectId.FromRaw(GetMidx().GetChecksum());
		}
		catch (System.IO.IOException e) {
			throw new UncheckedIOException(e);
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
		MultiPackIndex.PackOffset po = offsetCalculator.Decode(pos);
		if (po == null) {
			throw new System.ArgumentException("Invalid offset " + pos);
		}
		return packsInIdOrder.Get(po.GetPackId()).Read(po.GetOffset(), size);
	}

	internal override ByteWindow Mmap(long pos, int size) {
		MultiPackIndex.PackOffset po = offsetCalculator.Decode(pos);
		if (po == null) {
			throw new System.ArgumentException("Invalid offset " + pos);
		}
		return packsInIdOrder.Get(po.GetPackId()).Mmap(po.GetOffset(), size);
	}

	internal override ObjectLoader Load(WindowCursor curs, long pos) {
		MultiPackIndex.PackOffset po = offsetCalculator.Decode(pos);
		if (po == null) {
			throw new System.ArgumentException("Invalid offset " + pos);
		}
		return packsInIdOrder.Get(po.GetPackId()).Load(curs, po.GetOffset());
	}

	internal override byte[] GetDeltaHeader(WindowCursor wc, long pos) {
		MultiPackIndex.PackOffset po = offsetCalculator.Decode(pos);
		if (po == null) {
			throw new System.ArgumentException("Invalid offset " + pos);
		}
		return packsInIdOrder.Get(po.GetPackId()).GetDeltaHeader(wc, po.GetOffset());
	}

	internal override int GetObjectType(WindowCursor curs, long pos) {
		MultiPackIndex.PackOffset po = offsetCalculator.Decode(pos);
		if (po == null) {
			throw new System.ArgumentException("Invalid offset " + pos);
		}
		return packsInIdOrder.Get(po.GetPackId()).GetObjectType(curs, po.GetOffset());
	}

	internal override long GetObjectSize(WindowCursor curs, AnyObjectId id) {
		int pos = GetMidx().FindPosition(id);
		if (pos < 0) {
			return -1;
		}
		return packsInIdOrder.Get(GetMidx().GetPackId(pos)).GetObjectSize(curs, GetMidx().GetOffset(pos));
	}

	internal override long GetObjectSize(WindowCursor curs, long pos) {
		MultiPackIndex.PackOffset po = offsetCalculator.Decode(pos);
		if (po == null) {
			throw new System.ArgumentException("Invalid offset " + pos);
		}
		return packsInIdOrder.Get(po.GetPackId()).GetObjectSize(curs, po.GetOffset());
	}

	internal override LocalObjectRepresentation Representation(WindowCursor curs, AnyObjectId objectId) {
		int pos = GetMidx().FindPosition(objectId);
		if (pos < 0) {
			return null;
		}
		return packsInIdOrder.Get(GetMidx().GetPackId(pos)).Representation(curs, objectId);
	}

	private MultiPackIndex GetMidx() {
		Optional<MultiPackIndex> optional = midx.GetOptional();
		if (optional.IsPresent()) {
			return optional.Get();
		}
		return MemoizeMidxIfNeeded();
	}

	private MultiPackIndex MemoizeMidxIfNeeded() {
		lock (this) {
			if (Invalid()) {
				throw new PackInvalidException(GetPackFile(), invalidatingCause);
			}
			Optional<MultiPackIndex> optional = midx.GetOptional();
			if (optional.IsPresent()) {
				return optional.Get();
			}
			try {
				MultiPackIndex loadedMidx = MultiPackIndexLoader.Open(GetPackFile());
				midx = Optionally<MultiPackIndex>(loadedMidx);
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
		internal virtual MultiPackIndex.PackOffset Decode(long totalOffset) {
			if (totalOffset < 0) {
				return null;
			}
			for (int i = accSizes.Length - 1; i >= 0; i--) {
				if (totalOffset >= accSizes[i]) {
					return MultiPackIndex.PackOffset.Create(i, totalOffset - accSizes[i]);
				}
			}
			return null;
		}
	}

	internal class MidxPackIndex : PackIndex {
		internal readonly MultiPackIndex midx;

		internal readonly PackMidx.OffsetCalculator offsetCalculator;

		internal MidxPackIndex(MultiPackIndex midx, PackMidx.OffsetCalculator offsetCalculator) {
			this.midx = midx;
			this.offsetCalculator = offsetCalculator;
		}

		internal sealed class Iterator_1 : global::Sharpen.Iterator<PackIndex.MutableEntry> {
			internal Iterator_1(PackMidx.MidxPackIndex outer_, MultiPackIndex.MidxIterator val_it) {
				this.outer_ = outer_;
				this.val_it = val_it;
			}

			internal readonly PackIndex.MutableEntry me = new PackIndex.MutableEntry();

			public bool HasNext() {
				return val_it.HasNext();
			}

			public PackIndex.MutableEntry Next() {
				MultiPackIndex.MutableEntry entry = val_it.Next();
				me.idBuffer.FromObjectId(entry.GetObjectId());
				me.offset = outer_.offsetCalculator.Encode(entry.GetPackId(), entry.GetOffset());
				return me;
			}

			internal readonly MultiPackIndex.MidxIterator val_it;

			internal readonly PackMidx.MidxPackIndex outer_;
		}

		public virtual global::Sharpen.Iterator<PackIndex.MutableEntry> Iterator() {
			MultiPackIndex.MidxIterator it = midx.Iterator();
			return new Iterator_1(this, it);
		}

		public virtual long GetObjectCount() {
			return midx.GetObjectCount();
		}

		public virtual long GetOffset64Count() {
			return 0;
		}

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

		public virtual byte[] GetChecksum() {
			return midx.GetChecksum();
		}
	}

	internal sealed class MidxPackReverseIndex : PackReverseIndex {
		internal readonly MultiPackIndex midx;

		internal readonly PackMidx.OffsetCalculator offsetCalculator;

		internal MidxPackReverseIndex(MultiPackIndex midx, PackMidx.OffsetCalculator offsetCalculator) {
			this.midx = midx;
			this.offsetCalculator = offsetCalculator;
		}

		public void VerifyPackChecksum(string packFilePath) {
		}

		public ObjectId FindObject(long offset) {
			MultiPackIndex.PackOffset po = offsetCalculator.Decode(offset);
			int revPos = midx.FindBitmapPosition(po);
			return midx.GetObjectAtBitmapPosition(revPos);
		}

		public long FindNextOffset(long offset, long maxOffset) {
			throw new System.NotSupportedException();
		}

		public int FindPosition(long offset) {
			MultiPackIndex.PackOffset po = offsetCalculator.Decode(offset);
			return midx.FindBitmapPosition(po);
		}

		public ObjectId FindObjectByPosition(int nthPosition) {
			return midx.GetObjectAtBitmapPosition(nthPosition);
		}
	}
}
