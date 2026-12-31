/*
 * Copyright (C) 2008-2011, Google Inc.
 * Copyright (C) 2006-2008, Shawn O. Pearce <spearce@spearce.org> and others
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
using BitmapIndexImpl = NGit.Internal.Storage.File.BitmapIndexImpl;
using CachedPack = NGit.Internal.Storage.Pack.CachedPack;
using Constants = NGit.Constants;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using InflaterCache = NGit.InflaterCache;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using ObjectReuseAsIs = NGit.Internal.Storage.Pack.ObjectReuseAsIs;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackBitmapIndex = NGit.Internal.Storage.File.PackBitmapIndex;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackOutputStream = NGit.Internal.Storage.Pack.PackOutputStream;
using PackWriter = NGit.Internal.Storage.Pack.PackWriter;
using ProgressMonitor = NGit.ProgressMonitor;

/// <summary>Reader to access repository content through.</summary>
/// <remarks>
/// See the base <see cref="ObjectReader"/> documentation for
/// details. Notably, a reader is not thread safe.
/// </remarks>
public class DfsReader : ObjectReader, ObjectReuseAsIs {
	[Sharpen.JavaName("MAX_RESOLVE_MATCHES")] private const int MaxResolveMatches = 256;

	/// <summary>Temporary buffer large enough for at least one raw object id.</summary>
	internal readonly byte[] tempId = new byte[Constants.ObjectIdLength];

	/// <summary>Database this reader loads objects from.</summary>
	internal readonly DfsObjDatabase db;

	internal readonly DfsReaderIoStats.Accumulator stats = new DfsReaderIoStats.Accumulator();

	private global::Sharpen.Inflater inf;

	private DfsBlock block;

	private global::NGit.Internal.Storage.Dfs.DeltaBaseCache baseCache;

	private DfsPackFile last;

	private bool avoidUnreachable;

	private List<DfsReader.PackLoadListener> packLoadListeners = new ArrayList<DfsReader.PackLoadListener>();

	/// <summary>Initialize a new DfsReader</summary>
	/// <param name="db">parent DfsObjDatabase.</param>
	protected internal DfsReader(DfsObjDatabase db) {
		this.db = db;
		this.streamFileThreshold = db.ReaderOptions.StreamFileThreshold;
	}

	internal virtual DfsReaderOptions Options => db.ReaderOptions;

	internal virtual global::NGit.Internal.Storage.Dfs.DeltaBaseCache DeltaBaseCache {
		get {
			if (baseCache == null) {
				baseCache = new global::NGit.Internal.Storage.Dfs.DeltaBaseCache(this);
			}
			return baseCache;
		}
	}

	public override ObjectReader NewReader() {
		return db.NewReader();
	}

	public override void SetAvoidUnreachableObjects(bool avoid) {
		avoidUnreachable = avoid;
	}

	public override global::NGit.BitmapIndex BitmapIndex {
		get {
			foreach (DfsPackFile pack in db.Packs) {
				PackBitmapIndex bitmapIndex = pack.GetBitmapIndex(this);
				if (bitmapIndex != null) {
					return CreateBitmapIndex(bitmapIndex);
				}
			}
			return null;
		}
	}

	/// <summary>Give subclasses a chance to record pack index stats</summary>
	/// <param name="packBitmapIndex">packBitmapIndex found in a pack (never null)</param>
	/// <returns>an instance of BitmapIndex</returns>
	protected internal virtual global::NGit.BitmapIndex CreateBitmapIndex(PackBitmapIndex packBitmapIndex) {
		return new BitmapIndexImpl(packBitmapIndex);
	}

	public override Optional<global::NGit.Internal.Storage.Commitgraph.CommitGraph> CommitGraph {
		get {
			foreach (DfsPackFile pack in db.Packs) {
				global::NGit.Internal.Storage.Commitgraph.CommitGraph cg = pack.GetCommitGraph(this);
				if (cg != null) {
					return Optional.Of<global::NGit.Internal.Storage.Commitgraph.CommitGraph>(cg);
				}
			}
			return Optional.Empty<global::NGit.Internal.Storage.Commitgraph.CommitGraph>();
		}
	}

	public virtual Collection<CachedPack> GetCachedPacksAndUpdate(global::NGit.BitmapIndex.BitmapBuilder needBitmap) {
		foreach (DfsPackFile pack in db.Packs) {
			// p != pack in the multipack index case
			List<DfsPackFile> p = pack.FullyIncludedIn(this, needBitmap);
			if (!p.IsEmpty()) {
				return p.Stream().Map<DfsCachedPack>(new FunctionLambda<DfsPackFile, DfsCachedPack>((a0_) => new DfsCachedPack(a0_))).Collect<List<CachedPack>, object>(Collectors.ToUnmodifiableList<CachedPack>());
			}
		}
		return Collections.EmptyList<CachedPack>();
	}

	public override Collection<ObjectId> Resolve(AbbreviatedObjectId id) {
		if (id.IsComplete) {
			return Collections.Singleton<ObjectId>(id.ToObjectId());
		}
		HashSet<ObjectId> matches = new HashSet<ObjectId>(4);
		DfsObjDatabase.PackList packList = db.GetPackList();
		ResolveImpl(packList, id, matches);
		if (matches.Size() < MaxResolveMatches && packList.Dirty()) {
			stats.scanPacks++;
			ResolveImpl(db.ScanPacks(packList), id, matches);
		}
		return matches;
	}

	private void ResolveImpl(DfsObjDatabase.PackList packList, AbbreviatedObjectId id, HashSet<ObjectId> matches) {
		foreach (DfsPackFile pack in packList.packs) {
			if (SkipGarbagePack(pack)) {
				continue;
			}
			pack.Resolve(this, matches, id, MaxResolveMatches);
			if (matches.Size() >= MaxResolveMatches) {
				break;
			}
		}
	}

	public override bool Has(AnyObjectId objectId) {
		return FindPack(objectId) >= 0;
	}

	private int FindPack(AnyObjectId objectId) {
		if (last != null && !SkipGarbagePack(last)) {
			int idxPos = last.FindIdxPosition(this, objectId);
			if (idxPos >= 0) {
				return idxPos;
			}
		}
		DfsObjDatabase.PackList packList = db.GetPackList();
		int idxPos_1 = FindInPackList(packList, objectId);
		if (idxPos_1 >= 0) {
			return idxPos_1;
		}
		else if (packList.Dirty()) {
			stats.scanPacks++;
			idxPos_1 = FindInPackList(db.ScanPacks(packList), objectId);
			return idxPos_1;
		}
		return -1;
	}

	// Leave "last" pointing to the pack and return the idx position of the
	// object (-1 if not found)
	private int FindInPackList(DfsObjDatabase.PackList packList, AnyObjectId objectId) {
		foreach (DfsPackFile pack in packList.packs) {
			if (pack == last || SkipGarbagePack(pack)) {
				continue;
			}
			int idxPos = pack.FindIdxPosition(this, objectId);
			if (idxPos >= 0) {
				last = pack;
				return idxPos;
			}
		}
		return -1;
	}

	public override ObjectLoader Open(AnyObjectId objectId, int typeHint) {
		ObjectLoader ldr;
		if (last != null && !SkipGarbagePack(last)) {
			ldr = last.Get(this, objectId);
			if (ldr != null) {
				return CheckType(ldr, objectId, typeHint);
			}
		}
		DfsObjDatabase.PackList packList = db.GetPackList();
		ldr = OpenImpl(packList, objectId);
		if (ldr != null) {
			return CheckType(ldr, objectId, typeHint);
		}
		if (packList.Dirty()) {
			stats.scanPacks++;
			ldr = OpenImpl(db.ScanPacks(packList), objectId);
			if (ldr != null) {
				return CheckType(ldr, objectId, typeHint);
			}
		}
		if (typeHint == ObjectReader.ObjAny) {
			throw new MissingObjectException(objectId.Copy(), JGitText.Get().unknownObjectType2);
		}
		throw new MissingObjectException(objectId.Copy(), typeHint);
	}

	private static ObjectLoader CheckType(ObjectLoader ldr, AnyObjectId id, int typeHint) {
		if (typeHint != ObjectReader.ObjAny && ldr.Type != typeHint) {
			throw new IncorrectObjectTypeException(id.Copy(), typeHint);
		}
		return ldr;
	}

	private ObjectLoader OpenImpl(DfsObjDatabase.PackList packList, AnyObjectId objectId) {
		foreach (DfsPackFile pack in packList.packs) {
			if (pack == last || SkipGarbagePack(pack)) {
				continue;
			}
			ObjectLoader ldr = pack.Get(this, objectId);
			if (ldr != null) {
				last = pack;
				return ldr;
			}
		}
		return null;
	}

	public override Set<ObjectId> ShallowCommits => Collections.EmptySet<ObjectId>();

	private static int CompareFoundObjects<T>(DfsReader.FoundObject<T> a, DfsReader.FoundObject<T> b) where T : ObjectId {
		int cmp = a.packIndex - b.packIndex;
		if (cmp == 0) {
			cmp = Long.Signum(a.offset - b.offset);
		}
		return cmp;
	}

	internal class FoundObject<T> where T : ObjectId {
		internal readonly T id;

		internal readonly DfsPackFile pack;

		internal readonly long offset;

		internal readonly int packIndex;

		internal FoundObject(T objectId, int packIdx, DfsPackFile pack, long offset) {
			this.id = objectId;
			this.pack = pack;
			this.offset = offset;
			this.packIndex = packIdx;
		}

		internal FoundObject(T objectId) {
			this.id = objectId;
			this.pack = null;
			this.offset = 0;
			this.packIndex = 0;
		}
	}

	private Iterable<DfsReader.FoundObject<T>> FindAll<T>(Iterable<T> objectIds) where T : ObjectId {
		HashSet<T> pending = new HashSet<T>();
		foreach (T id in objectIds) {
			pending.Add(id);
		}
		DfsObjDatabase.PackList packList = db.GetPackList();
		List<DfsReader.FoundObject<T>> r = new ArrayList<DfsReader.FoundObject<T>>();
		FindAllImpl<T>(packList, pending, r);
		if (!pending.IsEmpty() && packList.Dirty()) {
			stats.scanPacks++;
			FindAllImpl<T>(db.ScanPacks(packList), pending, r);
		}
		foreach (T t in pending) {
			r.Add(new DfsReader.FoundObject<T>(t));
		}
		Collections.Sort<DfsReader.FoundObject<T>>(r, new ComparatorLambda<DfsReader.FoundObject<T>>((a, b) => CompareFoundObjects<T>(a, b)));
		return r;
	}

	private void FindAllImpl<T>(DfsObjDatabase.PackList packList, HashSet<T> pending, List<DfsReader.FoundObject<T>> r) where T : ObjectId {
		DfsPackFile[] packs = packList.packs;
		if (packs.Length == 0) {
			return;
		}
		int lastIdx = 0;
		DfsPackFile lastPack = packs[lastIdx];
		HashSet<T> toRemove = new HashSet<T>();
		foreach (T t in pending) {
			if (!SkipGarbagePack(lastPack)) {
				try {
					long p = lastPack.FindOffset(this, t);
					if (0 < p) {
						r.Add(new DfsReader.FoundObject<T>(t, lastIdx, lastPack, p));
						toRemove.Add(t);
						continue;
					}
				}
				catch (System.IO.IOException e) {
					// Fall though and try to examine other packs.
				}
			}
			for (int i = 0; i < packs.Length; i++) {
				if (i == lastIdx) {
					continue;
				}
				DfsPackFile pack = packs[i];
				if (SkipGarbagePack(pack)) {
					continue;
				}
				try {
					long p = pack.FindOffset(this, t);
					if (0 < p) {
						r.Add(new DfsReader.FoundObject<T>(t, i, pack, p));
						toRemove.Add(t);
						lastIdx = i;
						lastPack = pack;
						goto OBJECT_SCAN_continue;
					}
				}
				catch (System.IO.IOException e) {
					// Examine other packs.
				}
			}
			OBJECT_SCAN_continue: ;
		}
		pending.RemoveAll(toRemove);
		last = lastPack;
	}

	private bool SkipGarbagePack(DfsPackFile pack) {
		return avoidUnreachable && pack.IsGarbage;
	}

	internal sealed class AsyncObjectLoaderQueue_1<T> : global::NGit.AsyncObjectLoaderQueue<T> where T : global::NGit.ObjectId {
		internal AsyncObjectLoaderQueue_1(DfsReader outer_, Iterator<DfsReader.FoundObject<T>> val_idItr, System.IO.IOException val_findAllError) {
			this.outer_ = outer_;
			this.val_idItr = val_idItr;
			this.val_findAllError = val_findAllError;
		}

		internal DfsReader.FoundObject<T> cur;

		public bool Next() {
			if (val_idItr.HasNext()) {
				cur = val_idItr.Next();
				return true;
			}
			else if (val_findAllError != null) {
				throw val_findAllError;
			}
			else {
				return false;
			}
		}

		public T Current => cur.id;

		public global::NGit.ObjectId ObjectId => cur.id;

		public ObjectLoader Open() {
			if (cur.pack == null) {
				throw new MissingObjectException(cur.id, JGitText.Get().unknownObjectType2);
			}
			return cur.pack.Load(this.outer_, cur.offset);
		}

		public bool Cancel(bool mayInterruptIfRunning) {
			return true;
		}

		public void Release() {
			// Nothing to clean up.
		}

		internal readonly Iterator<DfsReader.FoundObject<T>> val_idItr;

		internal readonly System.IO.IOException val_findAllError;

		internal readonly DfsReader outer_;
	}

	public override global::NGit.AsyncObjectLoaderQueue<T> Open<T>(Iterable<T> objectIds, bool reportMissing) {
		Iterable<DfsReader.FoundObject<T>> order;
		System.IO.IOException error = null;
		try {
			order = FindAll<T>(objectIds);
		}
		catch (System.IO.IOException e) {
			order = Collections.EmptyList<DfsReader.FoundObject<T>>();
			error = e;
		}
		Iterator<DfsReader.FoundObject<T>> idItr = order.Iterator();
		System.IO.IOException findAllError = error;
		return new AsyncObjectLoaderQueue_1<T>(this, idItr, findAllError);
	}

	internal sealed class AsyncObjectSizeQueue_2<T> : global::NGit.AsyncObjectSizeQueue<T> where T : global::NGit.ObjectId {
		internal AsyncObjectSizeQueue_2(DfsReader outer_, Iterator<DfsReader.FoundObject<T>> val_idItr, System.IO.IOException val_findAllError) {
			this.outer_ = outer_;
			this.val_idItr = val_idItr;
			this.val_findAllError = val_findAllError;
		}

		internal DfsReader.FoundObject<T> cur;

		internal long sz;

		public bool Next() {
			if (val_idItr.HasNext()) {
				cur = val_idItr.Next();
				if (cur.pack == null) {
					throw new MissingObjectException(cur.id, JGitText.Get().unknownObjectType2);
				}
				sz = cur.pack.GetObjectSize(this.outer_, cur.offset);
				return true;
			}
			else if (val_findAllError != null) {
				throw val_findAllError;
			}
			else {
				return false;
			}
		}

		public T Current => cur.id;

		public global::NGit.ObjectId ObjectId => cur.id;

		public long Size => sz;

		public bool Cancel(bool mayInterruptIfRunning) {
			return true;
		}

		public void Release() {
			// Nothing to clean up.
		}

		internal readonly Iterator<DfsReader.FoundObject<T>> val_idItr;

		internal readonly System.IO.IOException val_findAllError;

		internal readonly DfsReader outer_;
	}

	public override global::NGit.AsyncObjectSizeQueue<T> GetObjectSize<T>(Iterable<T> objectIds, bool reportMissing) {
		Iterable<DfsReader.FoundObject<T>> order;
		System.IO.IOException error = null;
		try {
			order = FindAll<T>(objectIds);
		}
		catch (System.IO.IOException e) {
			order = Collections.EmptyList<DfsReader.FoundObject<T>>();
			error = e;
		}
		Iterator<DfsReader.FoundObject<T>> idItr = order.Iterator();
		System.IO.IOException findAllError = error;
		return new AsyncObjectSizeQueue_2<T>(this, idItr, findAllError);
	}

	public override long GetObjectSize(AnyObjectId objectId, int typeHint) {
		int idxPos = FindPack(objectId);
		if (idxPos < 0) {
			if (typeHint == ObjectReader.ObjAny) {
				throw new MissingObjectException(objectId.Copy(), JGitText.Get().unknownObjectType2);
			}
			throw new MissingObjectException(objectId.Copy(), typeHint);
		}
		if (typeHint != Constants.ObjBlob || !SafeHasObjectSizeIndex(last)) {
			return last.GetObjectSize(this, objectId);
		}
		long sz = SafeGetIndexedObjectSize(last, idxPos);
		if (sz >= 0) {
			return sz;
		}
		return last.GetObjectSize(this, objectId);
	}

	public override bool IsNotLargerThan(AnyObjectId objectId, int typeHint, long limit) {
		int idxPos = FindPack(objectId);
		if (idxPos < 0) {
			if (typeHint == ObjectReader.ObjAny) {
				throw new MissingObjectException(objectId.Copy(), JGitText.Get().unknownObjectType2);
			}
			throw new MissingObjectException(objectId.Copy(), typeHint);
		}
		stats.isNotLargerThanCallCount += 1;
		if (typeHint != Constants.ObjBlob || !SafeHasObjectSizeIndex(last)) {
			return last.GetObjectSize(this, objectId) <= limit;
		}
		long sz = SafeGetIndexedObjectSize(last, idxPos);
		if (sz >= 0) {
			return sz <= limit;
		}
		if (IsLimitInsideIndexThreshold(last, limit)) {
			// With threshold T, not-found means object < T
			// If limit L > T, then object < T < L
			return true;
		}
		return last.GetObjectSize(this, objectId) <= limit;
	}

	private bool SafeHasObjectSizeIndex(DfsPackFile pack) {
		try {
			return pack.HasObjectSizeIndex(this);
		}
		catch (System.IO.IOException e) {
			return false;
		}
	}

	private long SafeGetIndexedObjectSize(DfsPackFile pack, int idxPos) {
		long sz;
		try {
			sz = pack.GetIndexedObjectSize(this, idxPos);
		}
		catch (System.IO.IOException e) {
			// If there is any error in the index, we should have seen it
			// on hasObjectSizeIndex.
			throw new System.InvalidOperationException(Throwables.TextOf(e), e);
		}
		if (sz < 0) {
			stats.objectSizeIndexMiss += 1;
		}
		else {
			stats.objectSizeIndexHit += 1;
		}
		return sz;
	}

	private bool IsLimitInsideIndexThreshold(DfsPackFile pack, long limit) {
		try {
			return pack.GetObjectSizeIndexThreshold(this) <= limit;
		}
		catch (System.IO.IOException e) {
			return false;
		}
	}

	public virtual DfsObjectToPack NewObjectToPack(AnyObjectId objectId, int type) {
		return new DfsObjectToPack(objectId, type);
	}

	public virtual void SelectObjectRepresentation(PackWriter packer, ProgressMonitor monitor, Iterable<ObjectToPack> objects) {
		// Don't check dirty bit on PackList; assume ObjectToPacks all came
		// from the current list.
		List<DfsPackFile> packs = SortPacksForSelectRepresentation();
		TrySelectRepresentation(packer, monitor, objects, packs, false);
		List<DfsPackFile> garbage = GarbagePacksForSelectRepresentation();
		if (!garbage.IsEmpty() && CheckGarbagePacks(objects)) {
			TrySelectRepresentation(packer, monitor, objects, garbage, true);
		}
	}

	private void TrySelectRepresentation(PackWriter packer, ProgressMonitor monitor, Iterable<ObjectToPack> objects, List<DfsPackFile> packs, bool skipFound) {
		foreach (DfsPackFile pack in packs) {
			List<DfsObjectToPack> inPack = pack.FindAllFromPack(this, objects, skipFound);
			if (inPack.IsEmpty()) {
				continue;
			}
			DfsObjectRepresentation rep = new DfsObjectRepresentation(pack);
			foreach (DfsObjectToPack otp in inPack) {
				// Populate rep.{offset,length} from the pack
				pack.FillRepresentation(rep, otp.Offset, this);
				otp.Offset = 0;
				packer.Select(otp, rep);
				// Set otp.offset from rep
				if (!otp.IsFound) {
					otp.SetFound();
					monitor.Update(1);
				}
			}
		}
	}

	[Sharpen.JavaName("PACK_SORT_FOR_REUSE")] private static readonly Comparator<DfsPackFile> PackSortForReuse = Comparator.Comparing<DfsPackFile, DfsPackDescription>(new FunctionLambda<DfsPackFile, DfsPackDescription>((a0_) => a0_.PackDescription), DfsPackDescription.ReuseComparator());

	private List<DfsPackFile> SortPacksForSelectRepresentation() {
		DfsPackFile[] packs = db.Packs;
		List<DfsPackFile> sorted = new ArrayList<DfsPackFile>(packs.Length);
		foreach (DfsPackFile p in packs) {
			if (p.PackDescription.PackSource != DfsObjDatabase.PackSource.UnreachableGarbage) {
				sorted.Add(p);
			}
		}
		Collections.Sort<DfsPackFile>(sorted, PackSortForReuse);
		return sorted;
	}

	private List<DfsPackFile> GarbagePacksForSelectRepresentation() {
		DfsPackFile[] packs = db.Packs;
		List<DfsPackFile> garbage = new ArrayList<DfsPackFile>(packs.Length);
		foreach (DfsPackFile p in packs) {
			if (p.PackDescription.PackSource == DfsObjDatabase.PackSource.UnreachableGarbage) {
				garbage.Add(p);
			}
		}
		return garbage;
	}

	private static bool CheckGarbagePacks(Iterable<ObjectToPack> objects) {
		foreach (ObjectToPack otp in objects) {
			if (!((DfsObjectToPack)otp).IsFound) {
				return true;
			}
		}
		return false;
	}

	public virtual void CopyObjectAsIs(PackOutputStream @out, ObjectToPack otp, bool validate) {
		DfsObjectToPack src = (DfsObjectToPack)otp;
		src.pack.CopyAsIs(@out, src, validate, this);
	}

	public virtual void WriteObjects(PackOutputStream @out, List<ObjectToPack> list) {
		foreach (ObjectToPack otp in list) {
			@out.WriteObject(otp);
		}
	}

	public virtual void CopyPackAsIs(PackOutputStream @out, CachedPack pack) {
		((DfsCachedPack)pack).CopyAsIs(@out, this);
	}

	/// <summary>Copy bytes from the window to a caller supplied buffer.</summary>
	/// <param name="file">the file the desired window is stored within.</param>
	/// <param name="position">position within the file to read from.</param>
	/// <param name="dstbuf">destination buffer to copy into.</param>
	/// <param name="dstoff">offset within <c>dstbuf</c> to start copying into.</param>
	/// <param name="cnt">
	/// number of bytes to copy. This value may exceed the number of
	///            bytes remaining in the window starting at offset
	///            <c>pos</c>.
	/// </param>
	/// <returns>
	/// number of bytes actually copied; this may be less than
	///         <c>cnt</c> if <c>cnt</c> exceeded the number of bytes
	///         available.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// this cursor does not match the provider or id and the proper
	///             window could not be acquired through the provider's cache.
	/// </exception>
	internal virtual int Copy(BlockBasedFile file, long position, byte[] dstbuf, int dstoff, int cnt) {
		if (cnt == 0) {
			return 0;
		}
		long length = file.length;
		if (0 <= length && length <= position) {
			return 0;
		}
		int need = cnt;
		do {
			Pin(file, position);
			int r = block.Copy(position, dstbuf, dstoff, need);
			position += r;
			dstoff += r;
			need -= r;
			if (length < 0) {
				length = file.length;
			}
		} while (0 < need && position < length);
		return cnt - need;
	}

	/// <summary>Inflate a region of the pack starting at <c>position</c>.</summary>
	/// <param name="pack">the file the desired window is stored within.</param>
	/// <param name="position">position within the file to read from.</param>
	/// <param name="dstbuf">
	/// destination buffer the inflater should output decompressed
	///            data to. Must be large enough to store the entire stream,
	///            unless headerOnly is true.
	/// </param>
	/// <param name="headerOnly">if true the caller wants only <c>dstbuf.length</c> bytes.</param>
	/// <returns>number of bytes inflated into <c>dstbuf</c>.</returns>
	/// <exception cref="System.IO.IOException">
	/// this cursor does not match the provider or id and the proper
	///             window could not be acquired through the provider's cache.
	/// </exception>
	/// <remarks>
	/// Throws <c>DataFormatException</c> the inflater encountered an invalid chunk of data. Data
	///             stream corruption is likely.
	/// </remarks>
	internal virtual int Inflate(DfsPackFile pack, long position, byte[] dstbuf, bool headerOnly) {
		long start = JavaSystem.NanoTime();
		PrepareInflater();
		Pin(pack, position);
		position += block.SetInput(position, inf);
		for (int dstoff = 0; ; ) {
			int n = inf.Inflate(dstbuf, dstoff, dstbuf.Length - dstoff);
			dstoff += n;
			if (inf.Finished() || (headerOnly && dstoff == dstbuf.Length)) {
				stats.inflatedBytes += dstoff;
				stats.inflationMicros += BlockBasedFile.ElapsedMicros(start);
				return dstoff;
			}
			else if (inf.NeedsInput()) {
				Pin(pack, position);
				position += block.SetInput(position, inf);
			}
			else if (n == 0) {
				throw new DataFormatException();
			}
		}
	}

	internal virtual DfsBlock QuickCopy(DfsPackFile p, long pos, long cnt) {
		Pin(p, pos);
		if (block.Contains(p.key, pos + (cnt - 1))) {
			return block;
		}
		return null;
	}

	internal virtual global::Sharpen.Inflater Inflater() {
		PrepareInflater();
		return inf;
	}

	private void PrepareInflater() {
		if (inf == null) {
			inf = InflaterCache.Get();
		}
		else {
			inf.Reset();
		}
	}

	internal virtual void Pin(BlockBasedFile file, long position) {
		if (block == null || !block.Contains(file.key, position)) {
			// If memory is low, we may need what is in our window field to
			// be cleaned up by the GC during the get for the next window.
			// So we always clear it, even though we are just going to set
			// it again.
			block = null;
			block = file.GetOrLoadBlock(position, this);
		}
	}

	internal virtual void Unpin() {
		block = null;
	}

	/// <summary>Get IO statistics accumulated by this reader.</summary>
	/// <value>IO statistics accumulated by this reader.</value>
	public virtual DfsReaderIoStats IoStats => new DfsReaderIoStats(stats);

	/// <summary>Announces when data is loaded by reader</summary>
	protected internal interface PackLoadListener {
		/// <summary>Immutable copy of a DFS block metadata</summary>
		public class DfsBlockData {
			internal readonly int identityHash;

			internal readonly int size;

			internal static DfsReader.PackLoadListener.DfsBlockData Of(DfsBlock src) {
				return new DfsReader.PackLoadListener.DfsBlockData(src);
			}

			internal DfsBlockData(DfsBlock src) {
				this.identityHash = JavaSystem.IdentityHashCode(src);
				this.size = src.Size();
			}

			public virtual int IdentityHash => identityHash;

			public virtual int Size => size;
		}

		/// <summary>
		/// This is called when an index reference (e.g. primary index, reverse
		/// index, ...) is set in the reader, regarless if loaded from scratch or
		/// copied from cache.
		///
		/// During the lifetime of the reader, the reference for an index should
		/// be set only once.
		/// </summary>
		/// <param name="packName">Name of the pack</param>
		/// <param name="src">Source of the pack (e.g. GC, COMPACT, ...)</param>
		/// <param name="ext">Extension in the pack (e.g. IDX, RIDX, ...)</param>
		/// <param name="size">Size of the data loaded (usually as bytes in disk)</param>
		/// <param name="loadedIdx">reference to the loaded index</param>
		void OnIndexLoad(string packName, DfsObjDatabase.PackSource src, PackExt ext, long size, object loadedIdx);

		/// <summary>
		/// This is called when a dfs block is loaded into the reader.
		///
		/// The reader keeps only one block at a time in memory, so during a
		/// request the same block could be loaded multiple times.
		/// </summary>
		/// <param name="packName">Name of the pack this block belongs to</param>
		/// <param name="src">Source of the pack (e.g. GC, COMPACT, ...)</param>
		/// <param name="ext">Extension in the pack (e.g. PACK or REFTABLE)</param>
		/// <param name="position">Offset in the file requested by caller</param>
		/// <param name="dfsBlockData">Metadata of the block</param>
		void OnBlockLoad(string packName, DfsObjDatabase.PackSource src, PackExt ext, long position, DfsReader.PackLoadListener.DfsBlockData dfsBlockData);
	}

	internal virtual void EmitIndexLoad(DfsPackDescription packDescription, PackExt ext, object loadedIdx) {
		packLoadListeners.ForEach(new ConsumerLambda<DfsReader.PackLoadListener>((listener) => listener.OnIndexLoad(packDescription.GetFileName(ext), packDescription.PackSource, ext, packDescription.GetFileSize(ext), loadedIdx)));
	}

	internal virtual void EmitBlockLoad(BlockBasedFile file, long position, DfsBlock dfsBlock) {
		packLoadListeners.ForEach(new ConsumerLambda<DfsReader.PackLoadListener>((listener) => listener.OnBlockLoad(file.FileName, file.desc.PackSource, file.ext, position, DfsReader.PackLoadListener.DfsBlockData.Of(dfsBlock))));
	}

	/// <summary>Add listener to record loads by this reader</summary>
	/// <param name="listener">a listener</param>
	protected internal virtual void AddPackLoadListener(DfsReader.PackLoadListener listener) {
		packLoadListeners.Add(listener);
	}

	/// <summary>Release the current window cursor.</summary>
	public override void Close() {
		last = null;
		block = null;
		baseCache = null;
		try {
			InflaterCache.Release(inf);
		}
		finally {
			inf = null;
		}
	}

	ObjectToPack ObjectReuseAsIs.NewObjectToPack(AnyObjectId a0, int a1) {
		return NewObjectToPack(a0, a1);
	}
}
