/*
 * Copyright (C) 2008-2011, Google Inc.
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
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
using BinaryDelta = NGit.Internal.Storage.Pack.BinaryDelta;
using ChangedPathFilter = NGit.Internal.Storage.Commitgraph.ChangedPathFilter;
using CommitGraphLoader = NGit.Internal.Storage.Commitgraph.CommitGraphLoader;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using IBitmapIndex = NGit.IBitmapIndex;
using ICommitGraph = NGit.Internal.Storage.Commitgraph.ICommitGraph;
using IObjectIdSet = NGit.IObjectIdSet;
using IPackBitmapIndex = NGit.Internal.Storage.File.IPackBitmapIndex;
using IPackIndex = NGit.Internal.Storage.File.IPackIndex;
using IPackObjectSizeIndex = NGit.Internal.Storage.File.IPackObjectSizeIndex;
using IPackReverseIndex = NGit.Internal.Storage.File.IPackReverseIndex;
using JGitText = NGit.Internal.JGitText;
using LargeObjectException = NGit.Errors.LargeObjectException;
using LongList = NGit.Util.LongList;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackInvalidException = NGit.Errors.PackInvalidException;
using PackObjectSizeIndexLoader = NGit.Internal.Storage.File.PackObjectSizeIndexLoader;
using PackOutputStream = NGit.Internal.Storage.Pack.PackOutputStream;
using PackReverseIndexFactory = NGit.Internal.Storage.File.PackReverseIndexFactory;
using Repository = NGit.Repository;
using StoredObjectRepresentation = NGit.Internal.Storage.Pack.StoredObjectRepresentation;
using StoredObjectRepresentationNotAvailableException = NGit.Errors.StoredObjectRepresentationNotAvailableException;

/// <summary>
/// A Git version 2 pack file representation. A pack file contains Git objects in
/// delta packed format yielding high compression of lots of object where some
/// objects are similar.
/// </summary>
public class DfsPackFile : BlockBasedFile {
	[Sharpen.JavaName("REF_POSITION")] private const long RefPosition = 0;

	/// <summary>Order objects by offset</summary>
	[Sharpen.JavaName("OFFSET_SORT")] protected internal static readonly Comparator<DfsObjectToPack> OffsetSort = new ComparatorLambda<DfsObjectToPack>((a, b) => Long.Signum(a.Offset - b.Offset));

	/// <summary>Loader for the default file-based <see cref="IPackBitmapIndex"/> implementation.</summary>
	[Sharpen.JavaName("DEFAULT_BITMAP_LOADER")] public static readonly DfsPackFile.IPackBitmapIndexLoader DefaultBitmapLoader = new DfsPackFile.StreamPackBitmapIndexLoader();

	/// <summary>Index mapping <see cref="ObjectId"/> to position within the pack stream.</summary>
	private volatile IPackIndex index;

	/// <summary>Reverse version of <c>index</c> mapping position to <see cref="ObjectId"/>.</summary>
	private volatile IPackReverseIndex reverseIndex;

	/// <summary>Index of compressed bitmap mapping entire object graph.</summary>
	private volatile IPackBitmapIndex bitmapIndex;

	/// <summary>Index of compressed commit graph mapping entire object graph.</summary>
	private volatile ICommitGraph commitGraph;

	private readonly DfsPackFile.IPackBitmapIndexLoader bitmapLoader;

	/// <summary>Index by size</summary>
	private bool objectSizeIndexLoadAttempted;

	private volatile IPackObjectSizeIndex objectSizeIndex;

	/// <summary>Objects we have tried to read, and discovered to be corrupt.</summary>
	/// <remarks>
	/// The list is allocated after the first corruption is found, and filled in
	/// as more entries are discovered. Typically this list is never used, as
	/// pack files do not usually contain corrupt objects.
	/// </remarks>
	private volatile LongList corruptObjects;

	/// <summary>Lock for <c>corruptObjects</c>.</summary>
	private readonly object corruptObjectsLock = new object();

	private readonly DfsPackFile.IIndexFactory indexFactory;

	/// <summary>Returns the indexes for this pack.</summary>
	/// <remarks>
	/// <para>
	/// We define indexes in different sub interfaces to allow implementing the
	/// indexes over different combinations of backends.
	/// </para><para>
	/// Implementations decide if/how to cache the indexes. The calling
	/// DfsPackFile will keep the reference to the index as long as it needs it.</para>
	/// </remarks>
	[Sharpen.JavaName("IndexFactory")]
	public interface IIndexFactory {
		/// <summary>Take care of loading the primary and reverse indexes for this pack.</summary>
		[Sharpen.JavaName("PackIndexes")]
		public interface IPackIndexes {
			/// <summary>Load the primary index for the pack.</summary>
			/// <param name="ctx">reader to find the raw bytes</param>
			/// <returns>a primary index</returns>
			/// <exception cref="System.IO.IOException">a problem finding/parsing the index</exception>
			IPackIndex Index(DfsReader ctx);

			/// <summary>Load the reverse index of the pack</summary>
			/// <param name="ctx">reader to find the raw bytes</param>
			/// <param name="idx">
			/// primary index for this reverse index (probably loaded
			///            via #index(DfsReader))
			/// </param>
			/// <returns>the reverse index of the pack</returns>
			/// <exception cref="System.IO.IOException">a problem finding/parsing the reverse index</exception>
			IPackReverseIndex ReverseIndex(DfsReader ctx, IPackIndex idx);
		}

		/// <summary>Returns a provider of the primary and reverse indexes of this pack</summary>
		/// <returns>an implementation of the <see cref="DfsPackFile.IIndexFactory.IPackIndexes"/> interface</returns>
		DfsPackFile.IIndexFactory.IPackIndexes GetPackIndexes();
	}

	public sealed class IndexFactoryLambda(System.Func<DfsPackFile.IIndexFactory.IPackIndexes> body) : IIndexFactory {
		public DfsPackFile.IIndexFactory.IPackIndexes GetPackIndexes() {
			return body();
		}
	}

	/// <summary>Construct a reader for an existing, packfile.</summary>
	/// <param name="cache">cache that owns the pack data.</param>
	/// <param name="desc">description of the pack within the DFS.</param>
	internal DfsPackFile(DfsBlockCache cache, DfsPackDescription desc) : this(cache, desc, DefaultBitmapLoader, new DfsPackFile.CachedStreamIndexFactory(cache, desc)) {
	}

	/// <summary>Create an instance of DfsPackFile with a custom bitmap loader</summary>
	/// <param name="cache">cache that owns the pack data</param>
	/// <param name="desc">description of the pack within the DFS</param>
	/// <param name="bitmapLoader">loader to get the bitmaps of this pack (if any)</param>
	/// <param name="indexFactory">an IndexFactory to get references to the indexes of this pack</param>
	public DfsPackFile(DfsBlockCache cache, DfsPackDescription desc, DfsPackFile.IPackBitmapIndexLoader bitmapLoader, DfsPackFile.IIndexFactory indexFactory) : base(cache, desc, PackExt.Pack) {
		int bs = desc.GetBlockSize(PackExt.Pack);
		if (bs > 0) {
			SetBlockSize(bs);
		}
		long sz = desc.GetFileSize(PackExt.Pack);
		length = sz > 0 ? sz : -1;
		this.bitmapLoader = bitmapLoader;
		this.indexFactory = indexFactory;
	}

	/// <summary>Get description that was originally used to configure this pack file.</summary>
	/// <value>description that was originally used to configure this pack file.</value>
	public virtual DfsPackDescription PackDescription => desc;

	/// <summary>Whether the pack index file is loaded and cached in memory.</summary>
	/// <value>whether the pack index file is loaded and cached in memory.</value>
	public virtual bool IsIndexLoaded => index != null;

	internal virtual void SetPackIndex(IPackIndex idx) {
		cache.PutRef<IPackIndex>(desc.GetStreamKey(PackExt.Index), idx.GetMemorySize(), idx);
		index = idx;
	}

	/// <summary>Get a view of this packfile as a set of objects</summary>
	/// <param name="ctx">reader context</param>
	/// <returns>a view of this packfile as a set of objects</returns>
	/// <exception cref="System.IO.IOException">cannot load the backing data from storage</exception>
	/// <remarks>
	/// To use when the caller only needs to check inclusion (without specific
	/// order or getting offsets).
	/// </remarks>
	public virtual IObjectIdSet AsObjectIdSet(DfsReader ctx) {
		return GetPackIndex(ctx);
	}

	/// <summary>Get the PackIndex for this PackFile.</summary>
	/// <param name="ctx">
	/// reader context to support reading from the backing store if
	///            the index is not already loaded in memory.
	/// </param>
	/// <returns>the PackIndex.</returns>
	/// <exception cref="System.IO.IOException">the pack index is not available, or is corrupt.</exception>
	public virtual IPackIndex GetPackIndex(DfsReader ctx) {
		if (index != null) {
			return index;
		}
		if (invalid) {
			throw new PackInvalidException(FileName, invalidatingCause);
		}
		Repository.GetGlobalListenerList().Dispatch<IBeforeDfsPackIndexLoadedListener>(new BeforeDfsPackIndexLoadedEvent(this));
		try {
			index = indexFactory.GetPackIndexes().Index(ctx);
			if (index == null) {
				throw new System.IO.IOException("Couldn't get a reference to the primary index");
				//$NON-NLS-1$
			}
			ctx.EmitIndexLoad(desc, PackExt.Index, index);
			return index;
		}
		catch (System.IO.IOException e) {
			invalid = true;
			invalidatingCause = e;
			throw e;
		}
	}

	internal bool IsGarbage => desc.PackSource == DfsObjDatabase.PackSource.UnreachableGarbage;

	/// <summary>Get the BitmapIndex for this PackFile.</summary>
	/// <param name="ctx">
	/// reader context to support reading from the backing store if
	///            the index is not already loaded in memory.
	/// </param>
	/// <returns>the BitmapIndex.</returns>
	/// <exception cref="System.IO.IOException">the bitmap index is not available, or is corrupt.</exception>
	public virtual IPackBitmapIndex GetBitmapIndex(DfsReader ctx) {
		if (invalid || IsGarbage || !bitmapLoader.HasBitmaps(desc)) {
			return null;
		}
		if (bitmapIndex != null) {
			return bitmapIndex;
		}
		if (!bitmapLoader.KeepInDfs(desc)) {
			DfsPackFile.IPackBitmapIndexLoader.LoadResult result = bitmapLoader.LoadPackBitmapIndex(ctx, this);
			if (bitmapIndex == null && result.bitmapIndex != null) {
				bitmapIndex = result.bitmapIndex;
			}
			return bitmapIndex;
		}
		DfsStreamKey bitmapKey = desc.GetStreamKey(PackExt.BitmapIndex);
		AtomicBoolean cacheHit = new AtomicBoolean(true);
		DfsBlockCache.Ref<IPackBitmapIndex> idxref = cache.GetOrLoadRef<IPackBitmapIndex>(bitmapKey, RefPosition, new DfsBlockCache.RefLoaderLambda<IPackBitmapIndex>(() => {
			cacheHit.Set(false);
			return LoadBitmapIndex(ctx, bitmapKey);
		}));
		if (cacheHit.Get()) {
			ctx.stats.bitmapCacheHit++;
		}
		IPackBitmapIndex bmidx = idxref.Get();
		if (bitmapIndex == null && bmidx != null) {
			bitmapIndex = bmidx;
		}
		ctx.EmitIndexLoad(desc, PackExt.BitmapIndex, bitmapIndex);
		return bitmapIndex;
	}

	/// <summary>Get the Commit Graph for this PackFile.</summary>
	/// <param name="ctx">
	/// reader context to support reading from the backing store if
	///            the index is not already loaded in memory.
	/// </param>
	/// <returns>
	/// <see cref="ICommitGraph"/>,
	///         null if pack doesn't have it.
	/// </returns>
	/// <exception cref="System.IO.IOException">the Commit Graph is not available, or is corrupt.</exception>
	public virtual ICommitGraph GetCommitGraph(DfsReader ctx) {
		if (invalid || IsGarbage || !desc.HasFileExt(PackExt.CommitGraph)) {
			return null;
		}
		int changedPathsVersion = GetChangedPathsVersion(ctx.db.Repository.GetConfig());
		if (commitGraph != null) {
			return (changedPathsVersion == -1 || changedPathsVersion >= 2) ? commitGraph : new DfsPackFile.CommitGraphWithoutCpf(commitGraph);
		}
		DfsStreamKey commitGraphKey = desc.GetStreamKey(PackExt.CommitGraph);
		AtomicBoolean cacheHit = new AtomicBoolean(true);
		DfsBlockCache.Ref<ICommitGraph> cgref = cache.GetOrLoadRef<ICommitGraph>(commitGraphKey, RefPosition, new DfsBlockCache.RefLoaderLambda<ICommitGraph>(() => {
			cacheHit.Set(false);
			return LoadCommitGraph(ctx, commitGraphKey, changedPathsVersion);
		}));
		if (cacheHit.Get()) {
			ctx.stats.commitGraphCacheHit++;
		}
		ICommitGraph cg = cgref.Get();
		if (commitGraph == null && cg != null) {
			commitGraph = cg;
		}
		ctx.EmitIndexLoad(desc, PackExt.CommitGraph, commitGraph);
		return (changedPathsVersion == -1 || changedPathsVersion >= 2) ? commitGraph : new DfsPackFile.CommitGraphWithoutCpf(commitGraph);
	}

	/// <summary>Get the PackReverseIndex for this PackFile.</summary>
	/// <param name="ctx">
	/// reader context to support reading from the backing store if
	///            the index is not already loaded in memory
	/// </param>
	/// <returns>the PackReverseIndex</returns>
	/// <exception cref="System.IO.IOException">the pack index is not available, or is corrupt</exception>
	public virtual IPackReverseIndex GetReverseIdx(DfsReader ctx) {
		if (reverseIndex != null) {
			return reverseIndex;
		}
		reverseIndex = indexFactory.GetPackIndexes().ReverseIndex(ctx, GetPackIndex(ctx));
		if (reverseIndex == null) {
			throw new System.IO.IOException("Couldn't get a reference to the reverse index");
			//$NON-NLS-1$
		}
		ctx.EmitIndexLoad(desc, PackExt.ReverseIndex, reverseIndex);
		return reverseIndex;
	}

	private IPackObjectSizeIndex GetObjectSizeIndex(DfsReader ctx) {
		if (objectSizeIndex != null) {
			return objectSizeIndex;
		}
		if (objectSizeIndexLoadAttempted || !ctx.Options.ShouldUseObjectSizeIndex() || !desc.HasFileExt(PackExt.ObjectSizeIndex)) {
			// Pack doesn't have object size index
			return null;
		}
		DfsStreamKey objSizeKey = desc.GetStreamKey(PackExt.ObjectSizeIndex);
		AtomicBoolean cacheHit = new AtomicBoolean(true);
		try {
			DfsBlockCache.Ref<IPackObjectSizeIndex> sizeIdxRef = cache.GetOrLoadRef<IPackObjectSizeIndex>(objSizeKey, RefPosition, new DfsBlockCache.RefLoaderLambda<IPackObjectSizeIndex>(() => {
				cacheHit.Set(false);
				return LoadObjectSizeIndex(ctx, objSizeKey);
			}));
			if (cacheHit.Get()) {
				ctx.stats.objectSizeIndexCacheHit++;
			}
			IPackObjectSizeIndex sizeIdx = sizeIdxRef.Get();
			if (objectSizeIndex == null && sizeIdx != null) {
				objectSizeIndex = sizeIdx;
			}
		}
		finally {
			objectSizeIndexLoadAttempted = true;
		}
		// Object size index is optional, it can be null and that's fine
		if (objectSizeIndex != null) {
			ctx.EmitIndexLoad(desc, PackExt.ObjectSizeIndex, objectSizeIndex);
		}
		return objectSizeIndex;
	}

	/// <summary>Check if an object is stored within this pack.</summary>
	/// <param name="ctx">
	/// reader context to support reading from the backing store if
	///            the index is not already loaded in memory.
	/// </param>
	/// <param name="id">object to be located.</param>
	/// <returns>true if the object exists in this pack; false if it does not.</returns>
	/// <exception cref="System.IO.IOException">the pack index is not available, or is corrupt.</exception>
	public virtual bool HasObject(DfsReader ctx, AnyObjectId id) {
		long offset = GetPackIndex(ctx).FindOffset(id);
		return 0 < offset && !IsCorrupt(offset);
	}

	public virtual int FindIdxPosition(DfsReader ctx, AnyObjectId id) {
		return GetPackIndex(ctx).FindPosition(id);
	}

	/// <summary>Get an object from this pack.</summary>
	/// <param name="ctx">temporary working space associated with the calling thread.</param>
	/// <param name="id">the object to obtain from the pack. Must not be null.</param>
	/// <returns>
	/// the object loader for the requested object if it is contained in
	///         this pack; null if the object was not found.
	/// </returns>
	/// <exception cref="System.IO.IOException">the pack file or the index could not be read.</exception>
	internal virtual ObjectLoader Get(DfsReader ctx, AnyObjectId id) {
		long offset = GetPackIndex(ctx).FindOffset(id);
		return 0 < offset && !IsCorrupt(offset) ? Load(ctx, offset) : null;
	}

	internal virtual long FindOffset(DfsReader ctx, AnyObjectId id) {
		return GetPackIndex(ctx).FindOffset(id);
	}

	/// <summary>
	/// Return objects in the list available in this pack, sorted in (pack,
	/// offset) order.
	/// </summary>
	/// <param name="ctx">a reader</param>
	/// <param name="objects">objects we are looking for</param>
	/// <param name="skipFound">ignore objects already found.</param>
	/// <returns>list of objects with pack and offset set.</returns>
	/// <exception cref="System.IO.IOException">an error occurred</exception>
	internal virtual List<DfsObjectToPack> FindAllFromPack(DfsReader ctx, Iterable<ObjectToPack> objects, bool skipFound) {
		List<DfsObjectToPack> tmp = new global::NGit.Util.BlockList<DfsObjectToPack>();
		foreach (ObjectToPack obj in objects) {
			DfsObjectToPack otp = (DfsObjectToPack)obj;
			if (skipFound && otp.IsFound) {
				continue;
			}
			long p = GetPackIndex(ctx).FindOffset(otp);
			if (p <= 0 || IsCorrupt(p)) {
				continue;
			}
			otp.Offset = p;
			tmp.Add(otp);
		}
		Collections.Sort<DfsObjectToPack>(tmp, OffsetSort);
		return tmp;
	}

	internal virtual void Resolve(DfsReader ctx, Set<ObjectId> matches, AbbreviatedObjectId id, int matchLimit) {
		GetPackIndex(ctx).Resolve(matches, id, matchLimit);
	}

	private byte[] Decompress(long position, int sz, DfsReader ctx) {
		byte[] dstbuf;
		try {
			dstbuf = new byte[sz];
		}
		catch (System.OutOfMemoryException noMemory) {
			// The size may be larger than our heap allows, return null to
			// let the caller know allocation isn't possible and it should
			// use the large object streaming approach instead.
			//
			// For example, this can occur when sz is 640 MB, and JRE
			// maximum heap size is only 256 MB. Even if the JRE has
			// 200 MB free, it cannot allocate a 640 MB byte array.
			return null;
		}
		if (ctx.Inflate(this, position, dstbuf, false) != sz) {
			throw new System.IO.EndOfStreamException(MessageFormat.Format(JGitText.Get().shortCompressedStreamAt, Long.ValueOf(position)));
		}
		return dstbuf;
	}

	internal virtual void CopyPackAsIs(PackOutputStream @out, DfsReader ctx) {
		// If the length hasn't been determined yet, pin to set it.
		if (length == -1) {
			ctx.Pin(this, 0);
			ctx.Unpin();
		}
		using (IReadableChannel rc = ctx.db.OpenFile(desc, PackExt.Pack))
		{
			int sz = ctx.Options.StreamPackBufferSize;
			if (sz > 0) {
				rc.SetReadAheadBytes(sz);
			}
			//TODO(ifrade): report ctx.emitBlockLoaded for this copy
			if (cache.ShouldCopyThroughCache(length)) {
				CopyPackThroughCache(@out, ctx, rc);
			}
			else {
				CopyPackBypassCache(@out, rc);
			}
		}
	}

	private void CopyPackThroughCache(PackOutputStream @out, DfsReader ctx, IReadableChannel rc) {
		long position = 12;
		long remaining = length - (12 + 20);
		while (0 < remaining) {
			DfsBlock b = cache.GetOrLoad(this, position, ctx, new DfsBlockCache.ReadableChannelSupplierLambda(() => rc));
			int ptr = (int)(position - b.start);
			if (b.Size() <= ptr) {
				throw PackfileIsTruncated();
			}
			int n = (int)JavaMath.Min(b.Size() - ptr, remaining);
			b.Write(@out, position, n);
			position += n;
			remaining -= n;
		}
	}

	private long CopyPackBypassCache(PackOutputStream @out, IReadableChannel rc) {
		ByteBuffer buf = NewCopyBuffer(@out, rc);
		long position = 12;
		long remaining = length - (12 + 20);
		bool packHeadSkipped = false;
		while (0 < remaining) {
			DfsBlock b = cache.Get<DfsBlock>(key, AlignToBlock(position));
			if (b != null) {
				int ptr = (int)(position - b.start);
				if (b.Size() <= ptr) {
					throw PackfileIsTruncated();
				}
				int n = (int)JavaMath.Min(b.Size() - ptr, remaining);
				b.Write(@out, position, n);
				position += n;
				remaining -= n;
				rc.Position(position);
				packHeadSkipped = true;
				continue;
			}
			// Need to skip the 'PACK' header for the first read
			int ptr_1 = packHeadSkipped ? 0 : 12;
			buf.Position(0);
			int bufLen = BlockBasedFile.Read(rc, buf);
			if (bufLen <= ptr_1) {
				throw PackfileIsTruncated();
			}
			int n_1 = (int)JavaMath.Min(bufLen - ptr_1, remaining);
			@out.Write(buf.Array(), ptr_1, n_1);
			position += n_1;
			remaining -= n_1;
			packHeadSkipped = true;
		}
		return position;
	}

	private ByteBuffer NewCopyBuffer(PackOutputStream @out, IReadableChannel rc) {
		int bs = BlockSize(rc);
		byte[] copyBuf = @out.CopyBuffer;
		if (bs > copyBuf.Length) {
			copyBuf = new byte[bs];
		}
		return ByteBuffer.Wrap(copyBuf, 0, bs);
	}

	internal virtual void CopyAsIs(PackOutputStream @out, DfsObjectToPack src, bool validate, DfsReader ctx) {
		CRC32 crc1 = validate ? new CRC32() : null;
		CRC32 crc2 = validate ? new CRC32() : null;
		byte[] buf = @out.CopyBuffer;
		// Rip apart the header so we can discover the size.
		//
		try {
			ReadFully(src.offset, buf, 0, 20, ctx);
		}
		catch (System.IO.IOException ioError) {
			throw new StoredObjectRepresentationNotAvailableException(ioError);
		}
		int c = buf[0] & 0xff;
		int typeCode = (c >> 4) & 7;
		long inflatedLength = c & 15;
		int shift = 4;
		int headerCnt = 1;
		while ((c & 0x80) != 0) {
			c = buf[headerCnt++] & 0xff;
			inflatedLength += ((long)(c & 0x7f)) << shift;
			shift += 7;
		}
		if (typeCode == Constants.ObjOfsDelta) {
			do {
				c = buf[headerCnt++] & 0xff;
			} while ((c & 128) != 0);
			if (validate) {
				System.Diagnostics.Debug.Assert((crc1 != null && crc2 != null));
				crc1.Update(buf, 0, headerCnt);
				crc2.Update(buf, 0, headerCnt);
			}
		}
		else if (typeCode == Constants.ObjRefDelta) {
			if (validate) {
				System.Diagnostics.Debug.Assert((crc1 != null && crc2 != null));
				crc1.Update(buf, 0, headerCnt);
				crc2.Update(buf, 0, headerCnt);
			}
			ReadFully(src.offset + headerCnt, buf, 0, 20, ctx);
			if (validate) {
				System.Diagnostics.Debug.Assert((crc1 != null && crc2 != null));
				crc1.Update(buf, 0, 20);
				crc2.Update(buf, 0, 20);
			}
			headerCnt += 20;
		}
		else if (validate) {
			System.Diagnostics.Debug.Assert((crc1 != null && crc2 != null));
			crc1.Update(buf, 0, headerCnt);
			crc2.Update(buf, 0, headerCnt);
		}
		long dataOffset = src.offset + headerCnt;
		long dataLength = src.length;
		long expectedCRC;
		DfsBlock quickCopy;
		// Verify the object isn't corrupt before sending. If it is,
		// we report it missing instead.
		//
		try {
			quickCopy = ctx.QuickCopy(this, dataOffset, dataLength);
			if (validate && GetPackIndex(ctx).HasCRC32Support()) {
				System.Diagnostics.Debug.Assert((crc1 != null));
				// Index has the CRC32 code cached, validate the object.
				//
				expectedCRC = GetPackIndex(ctx).FindCRC32(src);
				if (quickCopy != null) {
					quickCopy.Crc32(crc1, dataOffset, (int)dataLength);
				}
				else {
					long pos = dataOffset;
					long cnt = dataLength;
					while (cnt > 0) {
						int n = (int)JavaMath.Min(cnt, buf.Length);
						ReadFully(pos, buf, 0, n, ctx);
						crc1.Update(buf, 0, n);
						pos += n;
						cnt -= n;
					}
				}
				if (crc1.GetValue() != expectedCRC) {
					SetCorrupt(src.offset);
					throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().objectAtHasBadZlibStream, Long.ValueOf(src.offset), FileName));
				}
			}
			else if (validate) {
				System.Diagnostics.Debug.Assert((crc1 != null));
				// We don't have a CRC32 code in the index, so compute it
				// now while inflating the raw data to get zlib to tell us
				// whether or not the data is safe.
				//
				Inflater inf = ctx.Inflater();
				byte[] tmp = new byte[1024];
				if (quickCopy != null) {
					quickCopy.Check(inf, tmp, dataOffset, (int)dataLength);
				}
				else {
					long pos = dataOffset;
					long cnt = dataLength;
					while (cnt > 0) {
						int n = (int)JavaMath.Min(cnt, buf.Length);
						ReadFully(pos, buf, 0, n, ctx);
						crc1.Update(buf, 0, n);
						inf.SetInput(buf, 0, n);
						while (inf.Inflate(tmp, 0, tmp.Length) > 0) {
							continue;
						}
						pos += n;
						cnt -= n;
					}
				}
				if (!inf.Finished() || inf.GetBytesRead() != dataLength) {
					SetCorrupt(src.offset);
					throw new System.IO.EndOfStreamException(MessageFormat.Format(JGitText.Get().shortCompressedStreamAt, Long.ValueOf(src.offset)));
				}
				expectedCRC = crc1.GetValue();
			}
			else {
				expectedCRC = -1;
			}
		}
		catch (DataFormatException dataFormat) {
			SetCorrupt(src.offset);
			CorruptObjectException corruptObject = new CorruptObjectException(MessageFormat.Format(JGitText.Get().objectAtHasBadZlibStream, Long.ValueOf(src.offset), FileName), dataFormat);
			throw new StoredObjectRepresentationNotAvailableException(corruptObject);
		}
		catch (System.IO.IOException ioError) {
			throw new StoredObjectRepresentationNotAvailableException(ioError);
		}
		if (quickCopy != null) {
			// The entire object fits into a single byte array window slice,
			// and we have it pinned.  Write this out without copying.
			//
			@out.WriteHeader(src, inflatedLength);
			quickCopy.Write(@out, dataOffset, (int)dataLength);
		}
		else if (dataLength <= buf.Length) {
			// Tiny optimization: Lots of objects are very small deltas or
			// deflated commits that are likely to fit in the copy buffer.
			//
			if (!validate) {
				long pos = dataOffset;
				long cnt = dataLength;
				while (cnt > 0) {
					int n = (int)JavaMath.Min(cnt, buf.Length);
					ReadFully(pos, buf, 0, n, ctx);
					pos += n;
					cnt -= n;
				}
			}
			@out.WriteHeader(src, inflatedLength);
			@out.Write(buf, 0, (int)dataLength);
		}
		else {
			// Now we are committed to sending the object. As we spool it out,
			// check its CRC32 code to make sure there wasn't corruption between
			// the verification we did above, and us actually outputting it.
			//
			@out.WriteHeader(src, inflatedLength);
			long pos = dataOffset;
			long cnt = dataLength;
			while (cnt > 0) {
				int n = (int)JavaMath.Min(cnt, buf.Length);
				ReadFully(pos, buf, 0, n, ctx);
				if (validate) {
					System.Diagnostics.Debug.Assert((crc2 != null));
					crc2.Update(buf, 0, n);
				}
				@out.Write(buf, 0, n);
				pos += n;
				cnt -= n;
			}
			if (validate) {
				System.Diagnostics.Debug.Assert((crc2 != null));
				if (crc2.GetValue() != expectedCRC) {
					throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().objectAtHasBadZlibStream, Long.ValueOf(src.offset), FileName));
				}
			}
		}
	}

	private System.IO.IOException PackfileIsTruncated() {
		invalid = true;
		System.IO.IOException exc = new System.IO.IOException(MessageFormat.Format(JGitText.Get().packfileIsTruncated, FileName));
		invalidatingCause = exc;
		return exc;
	}

	private void ReadFully(long position, byte[] dstbuf, int dstoff, int cnt, DfsReader ctx) {
		while (cnt > 0) {
			int copied = ctx.Copy(this, position, dstbuf, dstoff, cnt);
			if (copied == 0) {
				throw new System.IO.EndOfStreamException();
			}
			position += copied;
			dstoff += copied;
			cnt -= copied;
		}
	}

	internal virtual ObjectLoader Load(DfsReader ctx, long pos) {
		try {
			byte[] ib = ctx.tempId;
			DfsPackFile.Delta delta = null;
			byte[] data = null;
			int type = Constants.ObjBad;
			bool cached = false;
			for (; ; ) {
				ReadFully(pos, ib, 0, 20, ctx);
				int c = ib[0] & 0xff;
				int typeCode = (c >> 4) & 7;
				long sz = c & 15;
				int shift = 4;
				int p = 1;
				while ((c & 0x80) != 0) {
					c = ib[p++] & 0xff;
					sz += ((long)(c & 0x7f)) << shift;
					shift += 7;
				}
				switch (typeCode) {
				case Constants.ObjCommit:
				case Constants.ObjTree:
				case Constants.ObjBlob:
				case Constants.ObjTag:
					{
						if (delta != null) {
							data = Decompress(pos + p, (int)sz, ctx);
							type = typeCode;
							goto SEARCH_break;
						}
						if (sz < ctx.StreamFileThreshold) {
							data = Decompress(pos + p, (int)sz, ctx);
							if (data != null) {
								return new ObjectLoader.SmallObject(typeCode, data);
							}
						}
						return new LargePackedWholeObject(typeCode, sz, pos, p, this, ctx.db);
					}
				case Constants.ObjOfsDelta:
					{
						c = ib[p++] & 0xff;
						long @base = c & 127;
						while ((c & 128) != 0) {
							@base += 1;
							c = ib[p++] & 0xff;
							@base <<= 7;
							@base += (c & 127);
						}
						@base = pos - @base;
						delta = new DfsPackFile.Delta(delta, pos, (int)sz, p, @base);
						if (sz != delta.deltaSize) {
							goto SEARCH_break;
						}
						DeltaBaseCache.Entry e = ctx.DeltaBaseCache.Get(key, @base);
						if (e != null) {
							type = e.type;
							data = e.data;
							cached = true;
							goto SEARCH_break;
						}
						pos = @base;
						goto SEARCH_continue;
					}
				case Constants.ObjRefDelta:
					{
						ReadFully(pos + p, ib, 0, 20, ctx);
						long @base = FindDeltaBase(ctx, ObjectId.FromRaw(ib));
						delta = new DfsPackFile.Delta(delta, pos, (int)sz, p + 20, @base);
						if (sz != delta.deltaSize) {
							goto SEARCH_break;
						}
						DeltaBaseCache.Entry e = ctx.DeltaBaseCache.Get(key, @base);
						if (e != null) {
							type = e.type;
							data = e.data;
							cached = true;
							goto SEARCH_break;
						}
						pos = @base;
						goto SEARCH_continue;
					}
				default:
					throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unknownObjectType, Integer.ValueOf(typeCode)));
				}
				SEARCH_continue: ;
			}
			SEARCH_break: ;
			// At this point there is at least one delta to apply to data.
			// (Whole objects with no deltas to apply return early above.)
			if (data == null) {
				throw new LargeObjectException();
			}
			System.Diagnostics.Debug.Assert((delta != null));
			do {
				// Cache only the base immediately before desired object.
				if (cached) {
					cached = false;
				}
				else if (delta.next == null) {
					ctx.DeltaBaseCache.Put(key, delta.basePos, type, data);
				}
				pos = delta.deltaPos;
				byte[] cmds = Decompress(pos + delta.hdrLen, delta.deltaSize, ctx);
				if (cmds == null) {
					data = null;
					// Discard base in case of OutOfMemoryError
					throw new LargeObjectException();
				}
				long sz = BinaryDelta.GetResultSize(cmds);
				if (Integer.MAX_VALUE <= sz) {
					throw new LargeObjectException.ExceedsByteArrayLimit();
				}
				byte[] result;
				try {
					result = new byte[(int)sz];
				}
				catch (System.OutOfMemoryException tooBig) {
					data = null;
					// Discard base in case of OutOfMemoryError
					cmds = null;
					throw new LargeObjectException.OutOfMemory(tooBig);
				}
				BinaryDelta.Apply(data, cmds, result);
				data = result;
				delta = delta.next;
			} while (delta != null);
			return new ObjectLoader.SmallObject(type, data);
		}
		catch (DataFormatException dfe) {
			throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().objectAtHasBadZlibStream, Long.ValueOf(pos), FileName), dfe);
		}
	}

	private long FindDeltaBase(DfsReader ctx, ObjectId baseId) {
		long ofs = GetPackIndex(ctx).FindOffset(baseId);
		if (ofs < 0) {
			throw new MissingObjectException(baseId, JGitText.Get().missingDeltaBase);
		}
		return ofs;
	}

	internal class Delta {
		/// <summary>Child that applies onto this object.</summary>
		internal readonly DfsPackFile.Delta next;

		/// <summary>Offset of the delta object.</summary>
		internal readonly long deltaPos;

		/// <summary>Size of the inflated delta stream.</summary>
		internal readonly int deltaSize;

		/// <summary>Total size of the delta's pack entry header (including base).</summary>
		internal readonly int hdrLen;

		/// <summary>Offset of the base object this delta applies onto.</summary>
		internal readonly long basePos;

		internal Delta(DfsPackFile.Delta next, long ofs, int sz, int hdrLen, long baseOffset) {
			this.next = next;
			this.deltaPos = ofs;
			this.deltaSize = sz;
			this.hdrLen = hdrLen;
			this.basePos = baseOffset;
		}
	}

	internal virtual byte[] GetDeltaHeader(DfsReader wc, long pos) {
		// The delta stream starts as two variable length integers. If we
		// assume they are 64 bits each, we need 16 bytes to encode them,
		// plus 2 extra bytes for the variable length overhead. So 18 is
		// the longest delta instruction header.
		//
		byte[] hdr = new byte[32];
		wc.Inflate(this, pos, hdr, true);
		return hdr;
	}

	internal virtual int GetObjectType(DfsReader ctx, long pos) {
		byte[] ib = ctx.tempId;
		for (; ; ) {
			ReadFully(pos, ib, 0, 20, ctx);
			int c = ib[0] & 0xff;
			int type = (c >> 4) & 7;
			switch (type) {
			case Constants.ObjCommit:
			case Constants.ObjTree:
			case Constants.ObjBlob:
			case Constants.ObjTag:
				return type;
			case Constants.ObjOfsDelta:
				{
					int p = 1;
					while ((c & 0x80) != 0) {
						c = ib[p++] & 0xff;
					}
					c = ib[p++] & 0xff;
					long ofs = c & 127;
					while ((c & 128) != 0) {
						ofs += 1;
						c = ib[p++] & 0xff;
						ofs <<= 7;
						ofs += (c & 127);
					}
					pos = pos - ofs;
					continue;
				}
			case Constants.ObjRefDelta:
				{
					int p = 1;
					while ((c & 0x80) != 0) {
						c = ib[p++] & 0xff;
					}
					ReadFully(pos + p, ib, 0, 20, ctx);
					pos = FindDeltaBase(ctx, ObjectId.FromRaw(ib));
					continue;
				}
			default:
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unknownObjectType, Integer.ValueOf(type)));
			}
		}
	}

	internal virtual long GetObjectSize(DfsReader ctx, AnyObjectId id) {
		long offset = GetPackIndex(ctx).FindOffset(id);
		return 0 < offset ? GetObjectSize(ctx, offset) : -1;
	}

	internal virtual long GetObjectSize(DfsReader ctx, long pos) {
		byte[] ib = ctx.tempId;
		ReadFully(pos, ib, 0, 20, ctx);
		int c = ib[0] & 0xff;
		int type = (c >> 4) & 7;
		long sz = c & 15;
		int shift = 4;
		int p = 1;
		while ((c & 0x80) != 0) {
			c = ib[p++] & 0xff;
			sz += ((long)(c & 0x7f)) << shift;
			shift += 7;
		}
		long deltaAt;
		switch (type) {
		case Constants.ObjCommit:
		case Constants.ObjTree:
		case Constants.ObjBlob:
		case Constants.ObjTag:
			return sz;
		case Constants.ObjOfsDelta:
			c = ib[p++] & 0xff;
			while ((c & 128) != 0) {
				c = ib[p++] & 0xff;
			}
			deltaAt = pos + p;
			break;
		case Constants.ObjRefDelta:
			deltaAt = pos + p + 20;
			break;
		default:
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unknownObjectType, Integer.ValueOf(type)));
		}
		try {
			return BinaryDelta.GetResultSize(GetDeltaHeader(ctx, deltaAt));
		}
		catch (DataFormatException dfe) {
			throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().objectAtHasBadZlibStream, Long.ValueOf(pos), FileName), dfe);
		}
	}

	/// <summary>
	/// Return if this packfile has an object size index attached.
	///
	/// This loads the index if it is not already in memory.
	/// </summary>
	/// <param name="ctx">
	/// reader context to support reading from the backing store if
	///            the object size index is not already loaded in memory.
	/// </param>
	/// <returns>true if the packfile has an object size index.</returns>
	/// <exception cref="System.IO.IOException">a problem accessing storage while looking for the index</exception>
	internal virtual bool HasObjectSizeIndex(DfsReader ctx) {
		return GetObjectSizeIndex(ctx) != null;
	}

	/// <summary>
	/// Return minimum size for an object to be included in the object size
	/// index.
	///
	/// Caller must make sure the pack has an object size index with
	/// <c>hasObjectSizeIndex</c> before calling this method.
	/// </summary>
	/// <param name="ctx">
	/// reader context to support reading from the backing store if
	///            the object size index is not already loaded in memory.
	/// </param>
	/// <returns>minimum size for indexing in bytes</returns>
	/// <exception cref="System.IO.IOException">no object size index or a problem loading it.</exception>
	internal virtual int GetObjectSizeIndexThreshold(DfsReader ctx) {
		IPackObjectSizeIndex idx = GetObjectSizeIndex(ctx);
		if (idx == null) {
			throw new System.IO.IOException("Asking threshold of non-existing obj-size");
			//$NON-NLS-1$
		}
		return idx.Threshold;
	}

	/// <summary>
	/// Return the size of the object from the object-size index. The object
	/// should be a blob. Any other type is not indexed and returns -1.
	/// </summary>
	/// <param name="ctx">
	/// reader context to support reading from the backing store if
	///            the object size index is not already loaded in memory.
	/// </param>
	/// <param name="idxPosition">
	/// position in the primary index of the object we are looking
	///            for, as returned by findIdxPosition
	/// </param>
	/// <returns>
	/// size of the object from the index. Negative if object is not in
	///         the index (below threshold or not a blob)
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// could not read the object size index. IO problem or the pack
	///             doesn't have it.
	/// </exception>
	/// <remarks>
	/// Caller MUST pass a valid index position, as returned by
	/// <c>findIdxPosition(DfsReader, AnyObjectId)</c> and verify the pack has
	/// object size index (e.g. with <c>hasObjectSizeIndex(DfsReader)</c>)
	/// before asking the indexed size.
	/// </remarks>
	internal virtual long GetIndexedObjectSize(DfsReader ctx, int idxPosition) {
		if (idxPosition < 0) {
			throw new System.ArgumentException("Invalid index position");
			//$NON-NLS-1$
		}
		IPackObjectSizeIndex sizeIdx = GetObjectSizeIndex(ctx);
		if (sizeIdx == null) {
			throw new System.InvalidOperationException("Asking indexed size from a pack without object size index");
			//$NON-NLS-1$
		}
		return sizeIdx.GetSize(idxPosition);
	}

	/// <summary>Return pack(s) with all its objects included in the bitmap.</summary>
	/// <param name="ctx">a reader</param>
	/// <param name="need">
	/// bitmap with the required objects. It can be modified in this
	///            call. The objects from the returned packs are removed from the
	///            bitmap.
	/// </param>
	/// <returns>list of packs with ALL their objects in the bitmap.</returns>
	/// <exception cref="System.IO.IOException">error reading the bitmap index.</exception>
	/// <remarks>
	/// <para>
	/// The bitmap is modified removing the objects in the returned packs.
	/// </para><para>
	/// The list could contain more than one pack in the multipack-index case.</para>
	/// </remarks>
	internal virtual List<DfsPackFile> FullyIncludedIn(DfsReader ctx, IBitmapIndex.IBitmapBuilder need) {
		IPackBitmapIndex bi = this.GetBitmapIndex(ctx);
		if (bi != null && need.RemoveAllOrNone(bi)) {
			return Collections.SingletonList<DfsPackFile>(this);
		}
		return Collections.EmptyList<DfsPackFile>();
	}

	/// <summary>
	/// Populates the representation object with the details of how the object at
	/// "pos" is stored in this pack (e.g. whole or deltified, its packed
	/// length).
	/// </summary>
	/// <param name="r">represention object to carry data</param>
	/// <param name="offset">offset in this pack of the object</param>
	/// <param name="ctx">a reader</param>
	/// <exception cref="System.IO.IOException">an error reading the object from disk</exception>
	internal virtual void FillRepresentation(DfsObjectRepresentation r, long offset, DfsReader ctx) {
		FillRepresentation(r, offset, ctx, GetReverseIdx(ctx));
	}

	/// <summary>
	/// Populates the representation object with the details of how the object at
	/// "pos" is stored in this pack (e.g. whole or deltified, its packed
	/// length).
	/// </summary>
	/// <param name="r">represention object to carry data</param>
	/// <param name="offset">offset in this pack of the object</param>
	/// <param name="ctx">a reader</param>
	/// <param name="rev">reverse index of this pack</param>
	/// <exception cref="System.IO.IOException">an error reading the object from disk</exception>
	internal virtual void FillRepresentation(DfsObjectRepresentation r, long offset, DfsReader ctx, IPackReverseIndex rev) {
		r.offset = offset;
		byte[] ib = ctx.tempId;
		ReadFully(offset, ib, 0, 20, ctx);
		int c = ib[0] & 0xff;
		int p = 1;
		int typeCode = (c >> 4) & 7;
		while ((c & 0x80) != 0) {
			c = ib[p++] & 0xff;
		}
		long len = rev.FindNextOffset(offset, length - 20) - offset;
		switch (typeCode) {
		case Constants.ObjCommit:
		case Constants.ObjTree:
		case Constants.ObjBlob:
		case Constants.ObjTag:
			r.format = StoredObjectRepresentation.PackWhole;
			r.baseId = null;
			r.length = len - p;
			return;
		case Constants.ObjOfsDelta:
			{
				c = ib[p++] & 0xff;
				long ofs = c & 127;
				while ((c & 128) != 0) {
					ofs += 1;
					c = ib[p++] & 0xff;
					ofs <<= 7;
					ofs += (c & 127);
				}
				r.format = StoredObjectRepresentation.PackDelta;
				r.baseId = rev.FindObject(offset - ofs);
				r.length = len - p;
				return;
			}
		case Constants.ObjRefDelta:
			{
				ReadFully(offset + p, ib, 0, 20, ctx);
				r.format = StoredObjectRepresentation.PackDelta;
				r.baseId = ObjectId.FromRaw(ib);
				r.length = len - p - 20;
				return;
			}
		default:
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unknownObjectType, Integer.ValueOf(typeCode)));
		}
	}

	internal virtual bool IsCorrupt(long offset) {
		LongList list = corruptObjects;
		if (list == null) {
			return false;
		}
		lock (list) {
			return list.Contains(offset);
		}
	}

	private void SetCorrupt(long offset) {
		LongList list = corruptObjects;
		if (list == null) {
			lock (corruptObjectsLock) {
				list = corruptObjects;
				if (list == null) {
					list = new LongList();
					corruptObjects = list;
				}
			}
		}
		lock (list) {
			list.Add(offset);
		}
	}

	private DfsBlockCache.Ref<IPackObjectSizeIndex> LoadObjectSizeIndex(DfsReader ctx, DfsStreamKey objectSizeIndexKey) {
		ctx.stats.readObjectSizeIndex++;
		long start = JavaSystem.NanoTime();
		long size = 0;
		System.Exception parsingError = null;
		try {
			using (IReadableChannel rc = ctx.db.OpenFile(desc, PackExt.ObjectSizeIndex))
			{
				try {
					objectSizeIndex = PackObjectSizeIndexLoader.Load(AlignTo8kBlocks(rc));
					size = rc.Position();
				}
				catch (System.IO.IOException e) {
					parsingError = e;
				}
			}
		}
		catch (System.IO.IOException e) {
			// No object size index in this pack
			return new DfsBlockCache.Ref<IPackObjectSizeIndex>(objectSizeIndexKey, RefPosition, 0, null);
		}
		if (parsingError != null) {
			throw new System.IO.IOException(MessageFormat.Format(DfsText.Get().shortReadOfIndex, desc.GetFileName(PackExt.ObjectSizeIndex)), parsingError);
		}
		ctx.stats.readObjectSizeIndexBytes += size;
		ctx.stats.readObjectSizeIndexMicros += BlockBasedFile.ElapsedMicros(start);
		return new DfsBlockCache.Ref<IPackObjectSizeIndex>(objectSizeIndexKey, RefPosition, size, objectSizeIndex);
	}

	private DfsBlockCache.Ref<IPackBitmapIndex> LoadBitmapIndex(DfsReader ctx, DfsStreamKey bitmapKey) {
		ctx.stats.readBitmap++;
		long start = JavaSystem.NanoTime();
		DfsPackFile.IPackBitmapIndexLoader.LoadResult result = bitmapLoader.LoadPackBitmapIndex(ctx, this);
		bitmapIndex = result.bitmapIndex;
		ctx.stats.readBitmapIdxBytes += result.bytesRead;
		ctx.stats.readBitmapIdxMicros += BlockBasedFile.ElapsedMicros(start);
		return new DfsBlockCache.Ref<IPackBitmapIndex>(bitmapKey, RefPosition, result.bytesRead, result.bitmapIndex);
	}

	private DfsBlockCache.Ref<ICommitGraph> LoadCommitGraph(DfsReader ctx, DfsStreamKey cgkey, int changedPathsVersion) {
		ctx.stats.readCommitGraph++;
		long start = JavaSystem.NanoTime();
		try {
			using (IReadableChannel rc = ctx.db.OpenFile(desc, PackExt.CommitGraph))
			{
				long size;
				ICommitGraph cg;
				try {
					// We always load changedPathsFilters. When disabled with 0,
					// caller hides them with a wrapper
					cg = CommitGraphLoader.Read(AlignTo8kBlocks(rc), changedPathsVersion == 0 ? -1 : changedPathsVersion);
				}
				finally {
					size = rc.Position();
					ctx.stats.readCommitGraphBytes += size;
					ctx.stats.readCommitGraphMicros += BlockBasedFile.ElapsedMicros(start);
				}
				commitGraph = cg;
				return new DfsBlockCache.Ref<ICommitGraph>(cgkey, RefPosition, size, cg);
			}
		}
		catch (System.IO.IOException e) {
			throw new System.IO.IOException(MessageFormat.Format(DfsText.Get().cannotReadCommitGraph, desc.GetFileName(PackExt.CommitGraph)), e);
		}
	}

	private int GetChangedPathsVersion(Config repoConfig) {
		try {
			int? version = repoConfig.GetInt(ConfigConstants.ConfigCommitGraphSection, ConfigConstants.ConfigKeyChangedPathsVersion);
			if (version != null) {
				return version.IntValue();
			}
			return repoConfig.GetBoolean(ConfigConstants.ConfigCommitGraphSection, ConfigConstants.ConfigKeyReadChangedPaths, false) ? -1 : 0;
		}
		catch (System.ArgumentException e) {
			return 0;
		}
	}

	internal static InputStream AlignTo8kBlocks(IReadableChannel rc) {
		// TODO(ifrade): This is not reading from DFS, so the channel should
		// know better the right blocksize. I don't know why this was done in
		// the first place, verify and remove if not needed.
		InputStream @in = Channels.NewInputStream(rc);
		int wantSize = 8192;
		int bs = rc.BlockSize();
		if (0 < bs && bs < wantSize) {
			bs = (wantSize / bs) * bs;
		}
		else if (bs <= 0) {
			bs = wantSize;
		}
		return new BufferedInputStream(@in, bs);
	}

	/// <summary>Loads the PackBitmapIndex associated with this packfile</summary>
	[Sharpen.JavaName("PackBitmapIndexLoader")]
	public interface IPackBitmapIndexLoader {
		/// <summary>Does this pack has bitmaps associated?</summary>
		/// <param name="desc">the pack</param>
		/// <returns>true if the pack has bitmaps</returns>
		bool HasBitmaps(DfsPackDescription desc);

		/// <summary>
		/// If the returned instance must be kept in DFS cache
		///
		/// It should be true when the instance is expensive to load and can be
		/// reused.
		/// </summary>
		/// <param name="desc">the pack</param>
		/// <returns>true if the returned bitmap index should be kept in DFS</returns>
		bool KeepInDfs(DfsPackDescription desc);

		/// <summary>
		/// Returns a PackBitmapIndex for this pack, if the pack has bitmaps
		/// associated.
		/// </summary>
		/// <param name="ctx">the reader</param>
		/// <param name="pack">the pack</param>
		/// <returns>the pack bitmap index and bytes size (when applicable)</returns>
		/// <exception cref="System.IO.IOException">error accessing storage</exception>
		DfsPackFile.IPackBitmapIndexLoader.LoadResult LoadPackBitmapIndex(DfsReader ctx, DfsPackFile pack);

		/// <summary>
		/// The instance of the pack bitmap index and the amount of bytes loaded.
		///
		/// The bytes can be 0, if the implementation doesn't do any initial
		/// loading.
		/// </summary>
		public class LoadResult {
			/// <summary>The loaded <see cref="IPackBitmapIndex"/>.</summary>
			public readonly IPackBitmapIndex bitmapIndex;

			/// <summary>The bytes read upon initial load (may be 0).</summary>
			public readonly long bytesRead;

			/// <summary>Constructs the LoadResult.</summary>
			/// <param name="packBitmapIndex">the loaded index.</param>
			/// <param name="bytesRead">the bytes read upon loading.</param>
			public LoadResult(IPackBitmapIndex packBitmapIndex, long bytesRead) {
				this.bitmapIndex = packBitmapIndex;
				this.bytesRead = bytesRead;
			}
		}
	}

	/// <summary>Load the packbitmapindex from the BITMAP_INDEX pack extension</summary>
	internal sealed class StreamPackBitmapIndexLoader : DfsPackFile.IPackBitmapIndexLoader {
		public bool HasBitmaps(DfsPackDescription desc) {
			return desc.HasFileExt(PackExt.BitmapIndex);
		}

		public bool KeepInDfs(DfsPackDescription desc) {
			return true;
		}

		public DfsPackFile.IPackBitmapIndexLoader.LoadResult LoadPackBitmapIndex(DfsReader ctx, DfsPackFile pack) {
			DfsPackDescription desc = pack.PackDescription;
			try {
				using (IReadableChannel rc = ctx.db.OpenFile(desc, PackExt.BitmapIndex))
				{
					long size;
					IPackBitmapIndex bmidx;
					try {
						bmidx = IPackBitmapIndex.Read(DfsPackFile.AlignTo8kBlocks(rc), new IPackBitmapIndex.SupplierWithIOExceptionLambda<IPackIndex>(() => pack.GetPackIndex(ctx)), new IPackBitmapIndex.SupplierWithIOExceptionLambda<IPackReverseIndex>(() => pack.GetReverseIdx(ctx)), ctx.Options.ShouldLoadRevIndexInParallel());
					}
					finally {
						size = rc.Position();
					}
					return new DfsPackFile.IPackBitmapIndexLoader.LoadResult(bmidx, size);
				}
			}
			catch (System.IO.EndOfStreamException e) {
				throw new System.IO.IOException(MessageFormat.Format(DfsText.Get().shortReadOfIndex, desc.GetFileName(PackExt.BitmapIndex)), e);
			}
			catch (System.IO.IOException e) {
				throw new System.IO.IOException(MessageFormat.Format(DfsText.Get().cannotReadIndex, desc.GetFileName(PackExt.BitmapIndex)), e);
			}
		}
	}

	/// <summary>
	/// An index factory backed by Dfs streams and references cached in
	/// DfsBlockCache
	/// </summary>
	public sealed class CachedStreamIndexFactory : DfsPackFile.IIndexFactory {
		internal readonly DfsPackFile.CachedStreamPackIndexes indexes;

		/// <summary>An index factory</summary>
		/// <param name="cache">DFS block cache to use for the references</param>
		/// <param name="desc">This factory loads indexes for this package</param>
		public CachedStreamIndexFactory(DfsBlockCache cache, DfsPackDescription desc) {
			this.indexes = new DfsPackFile.CachedStreamPackIndexes(cache, desc);
		}

		public DfsPackFile.IIndexFactory.IPackIndexes GetPackIndexes() {
			return indexes;
		}
	}

	/// <summary>
	/// Load primary and reverse index from Dfs streams and cache the references
	/// in DfsBlockCache.
	/// </summary>
	public sealed class CachedStreamPackIndexes : DfsPackFile.IIndexFactory.IPackIndexes {
		internal readonly DfsBlockCache cache;

		internal readonly DfsPackDescription desc;

		/// <summary>An index factory</summary>
		/// <param name="cache">DFS block cache to use for the references</param>
		/// <param name="desc">This factory loads indexes for this package</param>
		public CachedStreamPackIndexes(DfsBlockCache cache, DfsPackDescription desc) {
			this.cache = cache;
			this.desc = desc;
		}

		public IPackIndex Index(DfsReader ctx) {
			DfsStreamKey idxKey = desc.GetStreamKey(PackExt.Index);
			// Keep the value parsed in the loader, in case the Ref<> is
			// nullified in ClockBlockCacheTable#reserveSpace
			// before we read its value.
			AtomicReference<IPackIndex> loadedRef = new AtomicReference<IPackIndex>(null);
			DfsBlockCache.Ref<IPackIndex> cachedRef = cache.GetOrLoadRef<IPackIndex>(idxKey, RefPosition, new DfsBlockCache.RefLoaderLambda<IPackIndex>(() => {
				DfsPackFile.RefWithSize<IPackIndex> idx = LoadPackIndex(ctx, desc);
				loadedRef.Set(idx.@ref);
				return new DfsBlockCache.Ref<IPackIndex>(idxKey, RefPosition, idx.size, idx.@ref);
			}));
			if (loadedRef.Get() == null) {
				ctx.stats.idxCacheHit++;
			}
			return cachedRef.Get() != null ? cachedRef.Get() : loadedRef.Get();
		}

		internal static DfsPackFile.RefWithSize<IPackIndex> LoadPackIndex(DfsReader ctx, DfsPackDescription desc) {
			try {
				ctx.stats.readIdx++;
				long start = JavaSystem.NanoTime();
				try {
					using (IReadableChannel rc = ctx.db.OpenFile(desc, PackExt.Index))
					{
						IPackIndex idx = IPackIndex.Read(DfsPackFile.AlignTo8kBlocks(rc));
						ctx.stats.readIdxBytes += rc.Position();
						return new DfsPackFile.RefWithSize<IPackIndex>(idx, idx.GetMemorySize());
					}
				}
				finally {
					ctx.stats.readIdxMicros += BlockBasedFile.ElapsedMicros(start);
				}
			}
			catch (System.IO.EndOfStreamException e) {
				throw new System.IO.IOException(MessageFormat.Format(DfsText.Get().shortReadOfIndex, desc.GetFileName(PackExt.Index)), e);
			}
			catch (System.IO.IOException e) {
				throw new System.IO.IOException(MessageFormat.Format(DfsText.Get().cannotReadIndex, desc.GetFileName(PackExt.Index)), e);
			}
		}

		public IPackReverseIndex ReverseIndex(DfsReader ctx, IPackIndex idx) {
			DfsStreamKey revKey = desc.GetStreamKey(PackExt.ReverseIndex);
			// Keep the value parsed in the loader, in case the Ref<> is
			// nullified in ClockBlockCacheTable#reserveSpace
			// before we read its value.
			AtomicReference<IPackReverseIndex> loadedRef = new AtomicReference<IPackReverseIndex>(null);
			DfsBlockCache.Ref<IPackReverseIndex> cachedRef = cache.GetOrLoadRef<IPackReverseIndex>(revKey, RefPosition, new DfsBlockCache.RefLoaderLambda<IPackReverseIndex>(() => {
				DfsPackFile.RefWithSize<IPackReverseIndex> ridx = LoadReverseIdx(ctx, idx);
				loadedRef.Set(ridx.@ref);
				return new DfsBlockCache.Ref<IPackReverseIndex>(revKey, RefPosition, ridx.size, ridx.@ref);
			}));
			if (loadedRef.Get() == null) {
				ctx.stats.ridxCacheHit++;
			}
			return cachedRef.Get() != null ? cachedRef.Get() : loadedRef.Get();
		}

		internal static DfsPackFile.RefWithSize<IPackReverseIndex> LoadReverseIdx(DfsReader ctx, IPackIndex idx) {
			ctx.stats.readReverseIdx++;
			long start = JavaSystem.NanoTime();
			IPackReverseIndex revidx = PackReverseIndexFactory.ComputeFromIndex(idx);
			ctx.stats.readReverseIdxMicros += BlockBasedFile.ElapsedMicros(start);
			return new DfsPackFile.RefWithSize<IPackReverseIndex>(revidx, idx.GetObjectCount() * 8);
		}
	}

	internal sealed class RefWithSize<V> {
		internal readonly V @ref;

		internal readonly long size;

		internal RefWithSize(V @ref, long size) {
			this.@ref = @ref;
			this.size = size;
		}
	}

	/// <summary>Decorator to hide the ChangedPathFilters from the underlying commit graph</summary>
	internal sealed class CommitGraphWithoutCpf : ICommitGraph {
		internal readonly ICommitGraph @delegate;

		internal CommitGraphWithoutCpf(ICommitGraph @delegate) {
			this.@delegate = @delegate;
		}

		public int FindGraphPosition(AnyObjectId commit) {
			return @delegate.FindGraphPosition(commit);
		}

		public ICommitGraph.ICommitData GetCommitData(int graphPos) {
			return @delegate.GetCommitData(graphPos);
		}

		public ObjectId GetObjectId(int graphPos) {
			return @delegate.GetObjectId(graphPos);
		}

		public ChangedPathFilter GetChangedPathFilter(int graphPos) {
			return null;
		}

		public long CommitCnt => @delegate.CommitCnt;

		/// <returns>delegate</returns>
		public ICommitGraph Delegate() {
			return @delegate;
		}

		public override bool Equals(object o) {
			if (!(o is DfsPackFile.CommitGraphWithoutCpf)) {
				return false;
			}
			DfsPackFile.CommitGraphWithoutCpf other = (DfsPackFile.CommitGraphWithoutCpf)o;
			return true && Objects.Equals(@delegate, other.@delegate);
		}

		public override int GetHashCode() {
			return Objects.Hash(@delegate);
		}

		public override string ToString() {
			return "CommitGraphWithoutCpf[" + "delegate=" + @delegate + "]";
		}
	}
}
