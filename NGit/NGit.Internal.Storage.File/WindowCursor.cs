/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2006-2008, Shawn O. Pearce <spearce@spearce.org> and others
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
using CachedPack = NGit.Internal.Storage.Pack.CachedPack;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using IBitmapIndex = NGit.IBitmapIndex;
using ICommitGraph = NGit.Internal.Storage.Commitgraph.ICommitGraph;
using IO = NGit.Internal.Util.IO;
using IObjectReuseAsIs = NGit.Internal.Storage.Pack.IObjectReuseAsIs;
using IProgressMonitor = NGit.IProgressMonitor;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using InflaterCache = NGit.InflaterCache;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackOutputStream = NGit.Internal.Storage.Pack.PackOutputStream;
using PackWriter = NGit.Internal.Storage.Pack.PackWriter;

/// <summary>Active handle to a ByteWindow.</summary>
internal sealed class WindowCursor : ObjectReader, IObjectReuseAsIs {
	/// <summary>Temporary buffer large enough for at least one raw object id.</summary>
	internal readonly byte[] tempId = new byte[Constants.ObjectIdLength];

	private readonly bool useObjectSizeIndex;

	private global::Sharpen.Inflater inf;

	private ByteWindow window;

	private global::NGit.Internal.Storage.File.DeltaBaseCache baseCache;

	private Pack lastPack;

	private readonly ObjectInserter createdFromInserter;

	internal readonly FileObjectDatabase db;

	internal WindowCursor(FileObjectDatabase db) {
		this.db = db;
		this.createdFromInserter = null;
		this.streamFileThreshold = WindowCache.GetStreamFileThreshold();
		this.useObjectSizeIndex = db == null ? false : db.Config.GetBoolean(ConfigConstants.ConfigPackSection, ConfigConstants.ConfigKeyUseObjectSizeIndex, false);
	}

	internal WindowCursor(FileObjectDatabase db, ObjectDirectoryInserter createdFromInserter) {
		this.db = db;
		this.createdFromInserter = createdFromInserter;
		this.streamFileThreshold = WindowCache.GetStreamFileThreshold();
		this.useObjectSizeIndex = db == null ? false : db.Config.GetBoolean(ConfigConstants.ConfigPackSection, ConfigConstants.ConfigKeyUseObjectSizeIndex, false);
	}

	internal global::NGit.Internal.Storage.File.DeltaBaseCache DeltaBaseCache {
		get {
			if (baseCache == null) {
				baseCache = new global::NGit.Internal.Storage.File.DeltaBaseCache();
			}
			return baseCache;
		}
	}

	public override ObjectReader NewReader() {
		return new WindowCursor(db);
	}

	public override IBitmapIndex BitmapIndex {
		get {
			foreach (Pack pack in db.Packs) {
				IPackBitmapIndex index = pack.BitmapIndex;
				if (index != null) {
					return new BitmapIndexImpl(index);
				}
			}
			return null;
		}
	}

	public override Optional<ICommitGraph> CommitGraph => db.CommitGraph;

	public Collection<CachedPack> GetCachedPacksAndUpdate(IBitmapIndex.IBitmapBuilder needBitmap) {
		List<CachedPack> toUseAsIs = new ArrayList<CachedPack>();
		foreach (Pack pack in db.Packs) {
			List<Pack> packs = pack.FullyIncludedIn(needBitmap);
			if (packs.IsEmpty()) {
				continue;
			}
			toUseAsIs.Add(new LocalCachedPack(packs));
		}
		return toUseAsIs;
	}

	public override Collection<ObjectId> Resolve(AbbreviatedObjectId id) {
		if (id.IsComplete) {
			return Collections.Singleton<ObjectId>(id.ToObjectId());
		}
		HashSet<ObjectId> matches = new HashSet<ObjectId>(4);
		db.Resolve(matches, id);
		return matches;
	}

	public override bool Has(AnyObjectId objectId) {
		return db.Has(objectId);
	}

	public override ObjectLoader Open(AnyObjectId objectId, int typeHint) {
		ObjectLoader ldr = db.OpenObject(this, objectId);
		if (ldr == null) {
			if (typeHint == ObjectReader.ObjAny) {
				throw new MissingObjectException(objectId.Copy(), JGitText.Get().unknownObjectType2);
			}
			throw new MissingObjectException(objectId.Copy(), typeHint);
		}
		if (typeHint != ObjectReader.ObjAny && ldr.Type != typeHint) {
			throw new IncorrectObjectTypeException(objectId.Copy(), typeHint);
		}
		return ldr;
	}

	public override Set<ObjectId> ShallowCommits => db.ShallowCommits;

	private long GetObjectSizeStorage(AnyObjectId objectId, int typeHint) {
		long sz = db.GetObjectSize(this, objectId);
		if (sz < 0) {
			if (typeHint == ObjectReader.ObjAny) {
				throw new MissingObjectException(objectId.Copy(), JGitText.Get().unknownObjectType2);
			}
			throw new MissingObjectException(objectId.Copy(), typeHint);
		}
		return sz;
	}

	public override long GetObjectSize(AnyObjectId objectId, int typeHint) {
		// Async queue uses hint OBJ_ANY
		if (typeHint != Constants.ObjBlob) {
			return GetObjectSizeStorage(objectId, typeHint);
		}
		Pack pack = FindPack(objectId);
		if (pack == null) {
			// Non-packed object (e.g. loose or in alternates)
			return GetObjectSizeStorage(objectId, typeHint);
		}
		if (useObjectSizeIndex && pack.HasObjectSizeIndex()) {
			long sz = pack.GetIndexedObjectSize(objectId);
			if (sz >= 0) {
				return sz;
			}
		}
		return GetObjectSizeStorage(objectId, typeHint);
	}

	public override bool IsNotLargerThan(AnyObjectId objectId, int typeHint, long size) {
		if (typeHint != Constants.ObjBlob) {
			return GetObjectSizeStorage(objectId, typeHint) <= size;
		}
		Pack pack = FindPack(objectId);
		if (pack == null || !pack.HasObjectSizeIndex()) {
			// Non-packed object (e.g. loose or in alternates)
			return GetObjectSizeStorage(objectId, typeHint) <= size;
		}
		return pack.GetIndexedObjectSize(objectId) <= size;
	}

	private Pack FindPack(AnyObjectId objectId) {
		if (lastPack != null && lastPack.HasObject(objectId)) {
			return lastPack;
		}
		foreach (Pack p in db.Packs) {
			if (p.HasObject(objectId)) {
				lastPack = p;
				return p;
			}
		}
		return null;
	}

	public LocalObjectToPack NewObjectToPack(AnyObjectId objectId, int type) {
		return new LocalObjectToPack(objectId, type);
	}

	public void SelectObjectRepresentation(PackWriter packer, IProgressMonitor monitor, Iterable<ObjectToPack> objects) {
		foreach (ObjectToPack otp in objects) {
			db.SelectObjectRepresentation(packer, otp, this);
			monitor.Update(1);
		}
	}

	public void CopyObjectAsIs(PackOutputStream @out, ObjectToPack otp, bool validate) {
		IO.ThrowIfInterrupted();
		LocalObjectToPack src = (LocalObjectToPack)otp;
		src.pack.CopyAsIs(@out, src, validate, this);
	}

	public void WriteObjects(PackOutputStream @out, List<ObjectToPack> list) {
		foreach (ObjectToPack otp in list) {
			@out.WriteObject(otp);
		}
	}

	/// <summary>Copy bytes from the window to a caller supplied buffer.</summary>
	/// <param name="pack">the file the desired window is stored within.</param>
	/// <param name="position">position within the file to read from.</param>
	/// <param name="dstbuf">destination buffer to copy into.</param>
	/// <param name="dstoff">offset within <c>dstbuf</c> to start copying into.</param>
	/// <param name="cnt">
	/// number of bytes to copy. This value may exceed the number of
	///            bytes remaining in the window starting at offset
	///            <c>position</c>.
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
	internal int Copy(Pack pack, long position, byte[] dstbuf, int dstoff, int cnt) {
		long length = pack.length;
		int need = cnt;
		while (need > 0 && position < length) {
			Pin(pack, position);
			int r = window.Copy(position, dstbuf, dstoff, need);
			position += r;
			dstoff += r;
			need -= r;
		}
		return cnt - need;
	}

	public void CopyPackAsIs(PackOutputStream @out, CachedPack pack) {
		((LocalCachedPack)pack).CopyAsIs(@out, this);
	}

	internal void CopyPackAsIs(Pack pack, long length, PackOutputStream @out) {
		long position = 12;
		long remaining = length - (12 + 20);
		while (0 < remaining) {
			Pin(pack, position);
			int ptr = (int)(position - window.start);
			int n = (int)JavaMath.Min(window.Size() - ptr, remaining);
			window.Write(@out, position, n);
			position += n;
			remaining -= n;
		}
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
	internal int Inflate(Pack pack, long position, byte[] dstbuf, bool headerOnly) {
		PrepareInflater();
		Pin(pack, position);
		position += window.SetInput(position, inf);
		for (int dstoff = 0; ; ) {
			int n = inf.Inflate(dstbuf, dstoff, dstbuf.Length - dstoff);
			dstoff += n;
			if (inf.Finished() || (headerOnly && dstoff == dstbuf.Length)) {
				return dstoff;
			}
			if (inf.NeedsInput()) {
				Pin(pack, position);
				position += window.SetInput(position, inf);
			}
			else if (n == 0) {
				throw new DataFormatException();
			}
		}
	}

	internal ByteArrayWindow QuickCopy(Pack p, long pos, long cnt) {
		Pin(p, pos);
		if (window is ByteArrayWindow && window.Contains(p, pos + (cnt - 1))) {
			return (ByteArrayWindow)window;
		}
		return null;
	}

	internal global::Sharpen.Inflater Inflater() {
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

	internal void Pin(Pack pack, long position) {
		ByteWindow w = window;
		if (w == null || !w.Contains(pack, position)) {
			// If memory is low, we may need what is in our window field to
			// be cleaned up by the GC during the get for the next window.
			// So we always clear it, even though we are just going to set
			// it again.
			//
			window = null;
			window = WindowCache.Get(pack, position);
		}
	}

	public override ObjectInserter CreatedFromInserter => createdFromInserter;

	/// <summary>Release the current window cursor.</summary>
	public override void Close() {
		window = null;
		baseCache = null;
		try {
			InflaterCache.Release(inf);
		}
		finally {
			inf = null;
		}
	}

	ObjectToPack IObjectReuseAsIs.NewObjectToPack(AnyObjectId a0, int a1) {
		return NewObjectToPack(a0, a1);
	}
}
