/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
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
using BinaryDelta = NGit.Internal.Storage.Pack.BinaryDelta;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using FileUtils = NGit.Util.FileUtils;
using Hex = NGit.Util.Hex;
using IBitmapIndex = NGit.IBitmapIndex;
using JGitText = NGit.Internal.JGitText;
using LargeObjectException = NGit.Errors.LargeObjectException;
using LongList = NGit.Util.LongList;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NB = NGit.Util.NB;
using NoPackSignatureException = NGit.Errors.NoPackSignatureException;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackInvalidException = NGit.Errors.PackInvalidException;
using PackMismatchException = NGit.Errors.PackMismatchException;
using PackOutputStream = NGit.Internal.Storage.Pack.PackOutputStream;
using RawParseUtils = NGit.Util.RawParseUtils;
using StoredObjectRepresentationNotAvailableException = NGit.Errors.StoredObjectRepresentationNotAvailableException;
using UnpackException = NGit.Errors.UnpackException;
using UnsupportedPackIndexVersionException = NGit.Errors.UnsupportedPackIndexVersionException;
using UnsupportedPackVersionException = NGit.Errors.UnsupportedPackVersionException;

/// <summary>
/// A Git version 2 pack file representation. A pack file contains Git objects in
/// delta packed format yielding high compression of lots of object where some
/// objects are similar.
/// </summary>
public class Pack : Iterable<IPackIndex.MutableEntry> {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(Pack));

	/// <summary>Sorts PackFiles to be most recently created to least recently created.</summary>
	[Sharpen.JavaName("SORT")] public static readonly Comparator<Pack> Sort = new ComparatorLambda<Pack>((a, b) => b.packLastModified.CompareTo(a.packLastModified));

	private bool useStrongRefs;

	private readonly global::NGit.Internal.Storage.File.PackFile packFile;

	private global::NGit.Internal.Storage.File.PackFile keepFile;

	internal readonly int hash;

	private RandomAccessFile fd;

	/// <summary>For managing open/close accounting of <c>fd</c>.</summary>
	private readonly object activeLock = new object();

	/// <summary>Serializes reads performed against <c>fd</c>.</summary>
	private readonly object readLock = new object();

	internal long length;

	private int activeWindows;

	private int activeCopyRawData;

	internal Instant packLastModified;

	private PackFileSnapshot fileSnapshot;

	private volatile bool invalid;

	private volatile System.Exception invalidatingCause;

	private volatile global::NGit.Internal.Storage.File.PackFile bitmapIdxFile;

	private AtomicInteger transientErrorCount = new AtomicInteger();

	private byte[] packChecksum;

	private volatile global::NGit.Internal.Util.IOptionally<IPackIndex> loadedIdx = global::NGit.Internal.Util.IOptionally.DoEmpty<IPackIndex>();

	private volatile global::NGit.Internal.Util.IOptionally<IPackReverseIndex> reverseIdx = global::NGit.Internal.Util.IOptionally.DoEmpty<IPackReverseIndex>();

	private volatile IPackObjectSizeIndex loadedObjSizeIdx;

	private volatile bool attemptLoadObjSizeIdx;

	private volatile global::NGit.Internal.Util.IOptionally<IPackBitmapIndex> bitmapIdx = global::NGit.Internal.Util.IOptionally.DoEmpty<IPackBitmapIndex>();

	/// <summary>Objects we have tried to read, and discovered to be corrupt.</summary>
	/// <remarks>
	/// The list is allocated after the first corruption is found, and filled in
	/// as more entries are discovered. Typically this list is never used, as
	/// pack files do not usually contain corrupt objects.
	/// </remarks>
	private volatile LongList corruptObjects;

	/// <summary>Construct a reader for an existing, pre-indexed packfile.</summary>
	/// <param name="cfg">configuration this directory consults for write settings.</param>
	/// <param name="packFile">path of the <c>.pack</c> file holding the data.</param>
	/// <param name="bitmapIdxFile">existing bitmap index file with the same base as the pack</param>
	public Pack(Config cfg, File packFile, global::NGit.Internal.Storage.File.PackFile bitmapIdxFile) {
		useStrongRefs = cfg.GetBoolean(ConfigConstants.ConfigCoreSection, ConfigConstants.ConfigKeyPackedIndexGitUseStrongrefs, WindowCache.GetInstance().IsPackedIndexGitUseStrongRefs);
		this.packFile = new global::NGit.Internal.Storage.File.PackFile(packFile);
		this.fileSnapshot = PackFileSnapshot.Save(packFile);
		this.packLastModified = fileSnapshot.LastModifiedInstant();
		this.bitmapIdxFile = bitmapIdxFile;
		// Multiply by 31 here so we can more directly combine with another
		// value in WindowCache.hash(), without doing the multiply there.
		//
		hash = JavaSystem.IdentityHashCode(this) * 31;
		length = Long.MAX_VALUE;
	}

	/// <summary>Set the checksum of this pack</summary>
	/// <param name="checksum">the checksum</param>
	protected internal virtual void SetPackChecksum(byte[] checksum) {
		this.packChecksum = checksum;
	}

	/// <summary>Packs covered by this pack</summary>
	/// <value>list of packs covered by this pack.</value>
	/// <remarks>
	/// For regular packs, this list is empty. For midx packs, this list has the
	/// names of packs indexed by the midx.
	/// </remarks>
	public virtual List<Pack> CoveredPacks => Collections.EmptyList<Pack>();

	private IPackIndex Idx() {
		Optional<IPackIndex> optional = loadedIdx.Optional;
		if (optional.IsPresent()) {
			return optional.Get();
		}
		return MemoizeIdxIfNeeded();
	}

	private IPackIndex MemoizeIdxIfNeeded() {
		lock (this) {
			Optional<IPackIndex> optional = loadedIdx.Optional;
			if (optional.IsPresent()) {
				return optional.Get();
			}
			if (invalid) {
				throw new PackInvalidException(packFile, invalidatingCause);
			}
			try {
				long start = JavaSystem.CurrentTimeMillis();
				global::NGit.Internal.Storage.File.PackFile idxFile = packFile.Create(PackExt.Index);
				IPackIndex idx = IPackIndex.Open(idxFile);
				if (Log.IsDebugEnabled()) {
					Log.Debug(Strings.Format("Opening pack index %s, size %.3f MB took %d ms", idxFile.GetAbsolutePath(), Float.ValueOf(idxFile.Length() / (1024f * 1024)), Long.ValueOf(JavaSystem.CurrentTimeMillis() - start)));
				}
				if (packChecksum == null) {
					packChecksum = idx.Checksum;
					fileSnapshot.SetChecksum(ObjectId.FromRaw(packChecksum));
				}
				else if (!Arrays.Equals(packChecksum, idx.Checksum)) {
					throw new PackMismatchException(MessageFormat.Format(JGitText.Get().packChecksumMismatch, packFile.GetPath(), PackExt.Pack.Extension, Hex.ToHexString(packChecksum), PackExt.Index.Extension, Hex.ToHexString(idx.Checksum)));
				}
				loadedIdx = Optionally<IPackIndex>(idx);
				return idx;
			}
			catch (InterruptedIOException e) {
				// don't invalidate the pack, we are interrupted from
				// another thread
				throw e;
			}
			catch (System.IO.IOException e) {
				invalid = true;
				invalidatingCause = e;
				throw e;
			}
		}
	}

	private IPackObjectSizeIndex ObjectSizeIndex() {
		if (loadedObjSizeIdx != null) {
			return loadedObjSizeIdx;
		}
		if (attemptLoadObjSizeIdx) {
			return null;
		}
		lock (this) {
			if (loadedObjSizeIdx != null) {
				return loadedObjSizeIdx;
			}
			IPackObjectSizeIndex sizeIdx;
			try {
				long start = JavaSystem.CurrentTimeMillis();
				global::NGit.Internal.Storage.File.PackFile sizeIdxFile = packFile.Create(PackExt.ObjectSizeIndex);
				if (attemptLoadObjSizeIdx || !sizeIdxFile.Exists()) {
					attemptLoadObjSizeIdx = true;
					return null;
				}
				using (FileInputStream fd = new FileInputStream(sizeIdxFile.GetAbsoluteFile()))
				using (InputStream @in = new BufferedInputStream(fd))
				{
					sizeIdx = PackObjectSizeIndexLoader.Load(@in);
				}
				if (Log.IsDebugEnabled()) {
					Log.Debug(Strings.Format("Opening obj size index %s, size %.3f MB took %d ms", sizeIdxFile.GetAbsolutePath(), Float.ValueOf(sizeIdxFile.Length() / (1024f * 1024)), Long.ValueOf(JavaSystem.CurrentTimeMillis() - start)));
				}
				loadedObjSizeIdx = sizeIdx;
			}
			catch (InterruptedIOException e) {
				// don't invalidate the pack, we are interrupted from
				// another thread
				return null;
			}
			finally {
				attemptLoadObjSizeIdx = true;
			}
		}
		return loadedObjSizeIdx;
	}

	/// <summary>Get the File object which locates this pack on disk.</summary>
	/// <value>the File object which locates this pack on disk.</value>
	public virtual global::NGit.Internal.Storage.File.PackFile PackFile => packFile;

	/// <summary>Get the index for this pack file.</summary>
	/// <value>the index for this pack file.</value>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual IPackIndex Index => Idx();

	/// <summary>Get the object size index for this pack file</summary>
	/// <returns>
	/// the object size index for this pack file if it exists (null
	///         otherwise)
	/// </returns>
	/// <exception cref="System.IO.IOException">problem reading the index</exception>
	public virtual bool HasObjectSizeIndex() {
		return ObjectSizeIndex() != null;
	}

	/// <summary>Number of objects in the object-size index of this pack</summary>
	/// <value>
	/// number of objects in the index (0 if either the index is empty or
	///         it doesn't exist)
	/// </value>
	/// <exception cref="System.IO.IOException">if an IO error occurred while reading the index</exception>
	public virtual long ObjectSizeIndexCount {
		get {
			if (!HasObjectSizeIndex()) {
				return 0;
			}
			return ObjectSizeIndex().ObjectCount;
		}
	}

	/// <summary>
	/// Return the size of the object from the object-size index.
	///
	/// Caller MUST check that the pack has object-size index
	/// (<see cref="Pack.HasObjectSizeIndex"/>) and that the pack contains the object.
	/// </summary>
	/// <param name="id">object id of an object in the pack</param>
	/// <returns>
	/// size of the object from the index. Negative if the object is not
	///         in the index.
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred while reading the index</exception>
	public virtual long GetIndexedObjectSize(AnyObjectId id) {
		int idxPos = Idx().FindPosition(id);
		if (idxPos < 0) {
			return -1;
		}
		IPackObjectSizeIndex sizeIdx = ObjectSizeIndex();
		if (sizeIdx == null) {
			throw new System.InvalidOperationException("Asking indexed size from a pack without object size index");
			//$NON-NLS-1$
		}
		return sizeIdx.GetSize(idxPos);
	}

	/// <summary>Get name extracted from <c>pack-*.pack</c> pattern.</summary>
	/// <value>name extracted from <c>pack-*.pack</c> pattern.</value>
	public virtual string PackName => packFile.Id;

	/// <summary>Determine if an object is contained within the pack file.</summary>
	/// <param name="id">the object to look for. Must not be null.</param>
	/// <returns>true if the object is in this pack; false otherwise.</returns>
	/// <exception cref="System.IO.IOException">the index file cannot be loaded into memory.</exception>
	/// <remarks>
	/// For performance reasons only the index file is searched; the main pack
	/// content is ignored entirely.
	/// </remarks>
	public virtual bool HasObject(AnyObjectId id) {
		long offset = Idx().FindOffset(id);
		return 0 < offset && !IsCorrupt(offset);
	}

	/// <summary>Determines whether a .keep file exists for this pack file.</summary>
	/// <returns>true if a .keep file exist.</returns>
	public virtual bool ShouldBeKept() {
		if (keepFile == null) {
			keepFile = packFile.Create(PackExt.Keep);
		}
		return keepFile.Exists();
	}

	/// <summary>Get an object from this pack.</summary>
	/// <param name="curs">temporary working space associated with the calling thread.</param>
	/// <param name="id">the object to obtain from the pack. Must not be null.</param>
	/// <returns>
	/// the object loader for the requested object if it is contained in
	///         this pack; null if the object was not found.
	/// </returns>
	/// <exception cref="System.IO.IOException">the pack file or the index could not be read.</exception>
	internal virtual ObjectLoader Get(WindowCursor curs, AnyObjectId id) {
		long offset = Idx().FindOffset(id);
		return 0 < offset && !IsCorrupt(offset) ? Load(curs, offset) : null;
	}

	internal virtual void Resolve(Set<ObjectId> matches, AbbreviatedObjectId id, int matchLimit) {
		Idx().Resolve(matches, id, matchLimit);
	}

	/// <summary>Close the resources utilized by these pack files</summary>
	/// <param name="packs">packs to close</param>
	public static void Close(Set<Pack> packs) {
		Set<Pack> toPurge = new HashSet<Pack>(packs);
		packs.ForEach(new ConsumerLambda<Pack>((p) => toPurge.AddAll(p.CoveredPacks)));
		WindowCache.Purge(toPurge);
		packs.ForEach(new ConsumerLambda<Pack>((p) => p.CloseIndices()));
	}

	/// <summary>Close the resources utilized by this pack file</summary>
	public virtual void Close() {
		WindowCache.Purge(this);
		CloseIndices();
	}

	/// <summary>Clear the indexes referenced in this pack.</summary>
	/// <remarks>Subclasses override this method to clear references to any index they add</remarks>
	protected internal virtual void CloseIndices() {
		lock (this) {
			loadedIdx = global::NGit.Internal.Util.IOptionally.DoEmpty<IPackIndex>();
			reverseIdx = global::NGit.Internal.Util.IOptionally.DoEmpty<IPackReverseIndex>();
			bitmapIdx = global::NGit.Internal.Util.IOptionally.DoEmpty<IPackBitmapIndex>();
		}
	}

	/// <summary>
	/// Provide iterator over entries in associated pack index, that should also
	/// exist in this pack file. Objects returned by such iterator are mutable
	/// during iteration.
	/// </summary>
	/// <remarks>Iterator returns objects in SHA-1 lexicographical order.</remarks>
	public virtual global::Sharpen.Iterator<IPackIndex.MutableEntry> Iterator() {
		try {
			return Idx().Iterator();
		}
		catch (System.IO.IOException e) {
			return Collections.EmptyList<IPackIndex.MutableEntry>().Iterator();
		}
	}

	/// <summary>
	/// Obtain the total number of objects available in this pack. This method
	/// relies on pack index, giving number of effectively available objects.
	/// </summary>
	/// <value>number of objects in index of this pack, likewise in this pack</value>
	/// <exception cref="System.IO.IOException">the index file cannot be loaded into memory.</exception>
	internal virtual long ObjectCount => Idx().GetObjectCount();

	/// <summary>
	/// Search for object id with the specified start offset in associated pack
	/// (reverse) index.
	/// </summary>
	/// <param name="offset">start offset of object to find</param>
	/// <returns>object id for this offset, or null if no object was found</returns>
	/// <exception cref="System.IO.IOException">the index file cannot be loaded into memory.</exception>
	internal virtual ObjectId FindObjectForOffset(long offset) {
		return ReverseIdx.FindObject(offset);
	}

	/// <summary>
	/// Return the @<see cref="global::NGit.Internal.Storage.File.FileSnapshot"/> associated to the underlying packfile
	/// that has been used when the object was created.
	/// </summary>
	/// <value>
	/// the packfile @<see cref="global::NGit.Internal.Storage.File.FileSnapshot"/> that the object is loaded from.
	/// </value>
	internal virtual PackFileSnapshot FileSnapshot => fileSnapshot;

	internal virtual AnyObjectId PackChecksum => ObjectId.FromRaw(packChecksum);

	private byte[] Decompress(long position, int sz, WindowCursor curs) {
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
		if (curs.Inflate(this, position, dstbuf, false) != sz) {
			throw new System.IO.EndOfStreamException(MessageFormat.Format(JGitText.Get().shortCompressedStreamAt, Long.ValueOf(position)));
		}
		return dstbuf;
	}

	internal virtual void CopyPackAsIs(PackOutputStream @out, WindowCursor curs) {
		// Pin the first window, this ensures the length is accurate.
		curs.Pin(this, 0);
		curs.CopyPackAsIs(this, length, @out);
	}

	internal void CopyAsIs(PackOutputStream @out, LocalObjectToPack src, bool validate, WindowCursor curs) {
		BeginCopyAsIs();
		try {
			CopyAsIs2(@out, src, validate, curs);
		}
		finally {
			EndCopyAsIs();
		}
	}

	private void CopyAsIs2(PackOutputStream @out, LocalObjectToPack src, bool validate, WindowCursor curs) {
		CRC32 crc1 = validate ? new CRC32() : null;
		CRC32 crc2 = validate ? new CRC32() : null;
		byte[] buf = @out.CopyBuffer;
		// Set before the first write to out.
		// A failure after this point is an output-stream error,
		// not a missing object, and must not be retried.
		bool isWriteStarted = false;
		// Rip apart the header so we can discover the size.
		//
		try {
			ReadFully(src.offset, buf, 0, 20, curs);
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
				ReadFully(src.offset + headerCnt, buf, 0, 20, curs);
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
			ByteArrayWindow quickCopy;
			// Verify the object isn't corrupt before sending. If it is,
			// we report it missing instead.
			//
			try {
				quickCopy = curs.QuickCopy(this, dataOffset, dataLength);
				if (validate && Idx().HasCRC32Support()) {
					System.Diagnostics.Debug.Assert((crc1 != null));
					// Index has the CRC32 code cached, validate the object.
					//
					expectedCRC = Idx().FindCRC32(src);
					if (quickCopy != null) {
						quickCopy.Crc32(crc1, dataOffset, (int)dataLength);
					}
					else {
						long pos = dataOffset;
						long cnt = dataLength;
						while (cnt > 0) {
							int n = (int)JavaMath.Min(cnt, buf.Length);
							ReadFully(pos, buf, 0, n, curs);
							crc1.Update(buf, 0, n);
							pos += n;
							cnt -= n;
						}
					}
					if (crc1.GetValue() != expectedCRC) {
						SetCorrupt(src.offset);
						throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().objectAtHasBadZlibStream, Long.ValueOf(src.offset), PackFile));
					}
				}
				else if (validate) {
					// We don't have a CRC32 code in the index, so compute it
					// now while inflating the raw data to get zlib to tell us
					// whether or not the data is safe.
					//
					Inflater inf = curs.Inflater();
					byte[] tmp = new byte[1024];
					if (quickCopy != null) {
						quickCopy.Check(inf, tmp, dataOffset, (int)dataLength);
					}
					else {
						System.Diagnostics.Debug.Assert((crc1 != null));
						long pos = dataOffset;
						long cnt = dataLength;
						while (cnt > 0) {
							int n = (int)JavaMath.Min(cnt, buf.Length);
							ReadFully(pos, buf, 0, n, curs);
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
					System.Diagnostics.Debug.Assert((crc1 != null));
					expectedCRC = crc1.GetValue();
				}
				else {
					expectedCRC = -1;
				}
			}
			catch (DataFormatException dataFormat) {
				SetCorrupt(src.offset);
				CorruptObjectException corruptObject = new CorruptObjectException(MessageFormat.Format(JGitText.Get().objectAtHasBadZlibStream, Long.ValueOf(src.offset), PackFile), dataFormat);
				throw new StoredObjectRepresentationNotAvailableException(corruptObject);
			}
			if (quickCopy != null) {
				// The entire object fits into a single byte array window slice,
				// and we have it pinned.  Write this out without copying.
				//
				isWriteStarted = true;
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
						ReadFully(pos, buf, 0, n, curs);
						pos += n;
						cnt -= n;
					}
				}
				isWriteStarted = true;
				@out.WriteHeader(src, inflatedLength);
				@out.Write(buf, 0, (int)dataLength);
			}
			else {
				// Now we are committed to sending the object. As we spool it out,
				// check its CRC32 code to make sure there wasn't corruption between
				// the verification we did above, and us actually outputting it.
				//
				long pos = dataOffset;
				long cnt = dataLength;
				while (cnt > 0) {
					int n = (int)JavaMath.Min(cnt, buf.Length);
					ReadFully(pos, buf, 0, n, curs);
					if (validate) {
						System.Diagnostics.Debug.Assert((crc2 != null));
						crc2.Update(buf, 0, n);
					}
					cnt -= n;
					if (!isWriteStarted) {
						if (invalid && cnt > 0) {
							// Since this is not the last iteration and the packfile is invalid,
							// better to assume the iterations will not all complete here while
							// it is still likely recoverable.
							throw new StoredObjectRepresentationNotAvailableException(invalidatingCause);
						}
						isWriteStarted = true;
						@out.WriteHeader(src, inflatedLength);
					}
					@out.Write(buf, 0, n);
					pos += n;
				}
				if (validate) {
					System.Diagnostics.Debug.Assert((crc2 != null));
					if (crc2.GetValue() != expectedCRC) {
						throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().objectAtHasBadZlibStream, Long.ValueOf(src.offset), PackFile));
					}
				}
			}
		}
		catch (System.IO.IOException ioError) {
			if (!isWriteStarted) {
				throw new StoredObjectRepresentationNotAvailableException(ioError);
			}
			throw ioError;
		}
	}

	internal virtual bool Invalid() {
		return invalid;
	}

	internal virtual void SetInvalid() {
		invalid = true;
	}

	internal virtual int IncrementTransientErrorCount() {
		return transientErrorCount.IncrementAndGet();
	}

	internal virtual void ResetTransientErrorCount() {
		transientErrorCount.Set(0);
	}

	private void ReadFully(long position, byte[] dstbuf, int dstoff, int cnt, WindowCursor curs) {
		if (curs.Copy(this, position, dstbuf, dstoff, cnt) != cnt) {
			throw new System.IO.EndOfStreamException();
		}
	}

	private void BeginCopyAsIs() {
		lock (activeLock) {
			if (++activeCopyRawData == 1 && activeWindows == 0) {
				try {
					DoOpen();
				}
				catch (System.IO.IOException thisPackNotValid) {
					throw new StoredObjectRepresentationNotAvailableException(thisPackNotValid);
				}
			}
		}
	}

	private void EndCopyAsIs() {
		lock (activeLock) {
			if (--activeCopyRawData == 0 && activeWindows == 0) {
				DoClose();
			}
		}
	}

	internal virtual bool BeginWindowCache() {
		lock (activeLock) {
			if (++activeWindows == 1) {
				if (activeCopyRawData == 0) {
					DoOpen();
				}
				return true;
			}
			return false;
		}
	}

	internal virtual bool EndWindowCache() {
		lock (activeLock) {
			bool r = --activeWindows == 0;
			if (r && activeCopyRawData == 0) {
				DoClose();
			}
			return r;
		}
	}

	private void DoOpen() {
		if (invalid) {
			OpenFail(invalidatingCause);
			throw new PackInvalidException(packFile, invalidatingCause);
		}
		try {
			lock (readLock) {
				fd = new RandomAccessFile(packFile, "r");
				//$NON-NLS-1$
				length = fd.Length();
				OnOpenPack();
			}
		}
		catch (InterruptedIOException e) {
			// don't invalidate the pack, we are interrupted from another thread
			OpenFail(e);
			throw e;
		}
		catch (System.IO.FileNotFoundException fn) {
			if (!packFile.Exists()) {
				// Failure to open an existing file may be related to a temporary lack of resources
				// (e.g. max open files)
				invalid = true;
			}
			OpenFail(fn);
			throw fn;
		}
		catch (System.IO.EndOfStreamException pe) {
			invalid = true;
			// exceptions signaling permanent problems with a pack
			OpenFail(pe);
			throw pe;
		}
		catch (AccessDeniedException pe) {
			invalid = true;
			// exceptions signaling permanent problems with a pack
			OpenFail(pe);
			throw pe;
		}
		catch (NoSuchFileException pe) {
			invalid = true;
			// exceptions signaling permanent problems with a pack
			OpenFail(pe);
			throw pe;
		}
		catch (CorruptObjectException pe) {
			invalid = true;
			// exceptions signaling permanent problems with a pack
			OpenFail(pe);
			throw pe;
		}
		catch (NoPackSignatureException pe) {
			invalid = true;
			// exceptions signaling permanent problems with a pack
			OpenFail(pe);
			throw pe;
		}
		catch (PackMismatchException pe) {
			invalid = true;
			// exceptions signaling permanent problems with a pack
			OpenFail(pe);
			throw pe;
		}
		catch (UnpackException pe) {
			invalid = true;
			// exceptions signaling permanent problems with a pack
			OpenFail(pe);
			throw pe;
		}
		catch (UnsupportedPackIndexVersionException pe) {
			invalid = true;
			// exceptions signaling permanent problems with a pack
			OpenFail(pe);
			throw pe;
		}
		catch (UnsupportedPackVersionException pe) {
			invalid = true;
			// exceptions signaling permanent problems with a pack
			OpenFail(pe);
			throw pe;
		}
		catch (System.IO.IOException ioe) {
			if (FileUtils.IsStaleFileHandleInCausalChain(ioe)) {
				invalid = true;
			}
			OpenFail(ioe);
			throw ioe;
		}
		catch (System.Exception ge) when (Sharpen.Throwables.IsRuntime(ge)) {
			// generic exceptions could be transient so we should not mark the
			// pack invalid to avoid false MissingObjectExceptions
			OpenFail(ge);
			throw ge;
		}
	}

	private void OpenFail(System.Exception cause) {
		activeWindows = 0;
		activeCopyRawData = 0;
		invalidatingCause = cause;
		DoClose();
	}

	private void DoClose() {
		lock (readLock) {
			if (fd != null) {
				try {
					fd.Close();
				}
				catch (System.IO.IOException err) {
					// Ignore a close event. We had it open only for reading.
					// There should not be errors related to network buffers
					// not flushed, etc.
				}
				fd = null;
			}
		}
	}

	internal virtual ByteArrayWindow Read(long pos, int size) {
		lock (readLock) {
			if (invalid || fd == null) {
				// Due to concurrency between a read and another packfile invalidation thread
				// one thread could come up to this point and then fail with NPE.
				// Detect the situation and throw a proper exception so that can be properly
				// managed by the main packfile search loop and the Git client won't receive
				// any failures.
				throw new PackInvalidException(packFile, invalidatingCause);
			}
			if (length < pos + size) {
				size = (int)(length - pos);
			}
			byte[] buf = new byte[size];
			fd.Seek(pos);
			fd.ReadFully(buf, 0, size);
			return new ByteArrayWindow(this, pos, buf);
		}
	}

	internal virtual ByteWindow Mmap(long pos, int size) {
		lock (readLock) {
			if (length < pos + size) {
				size = (int)(length - pos);
			}
			MappedByteBuffer map;
			try {
				map = fd.GetChannel().Map(FileChannel.MapMode.READ_ONLY, pos, size);
			}
			catch (System.IO.IOException ioe1) {
				// The most likely reason this failed is the JVM has run out
				// of virtual memory. We need to discard quickly, and try to
				// force the GC to finalize and release any existing mappings.
				//
				JavaSystem.Gc();
				JavaSystem.RunFinalization();
				map = fd.GetChannel().Map(FileChannel.MapMode.READ_ONLY, pos, size);
			}
			if (map.HasArray()) {
				return new ByteArrayWindow(this, pos, map.Array());
			}
			return new ByteBufferWindow(this, pos, map);
		}
	}

	private void OnOpenPack() {
		IPackIndex idx = Idx();
		byte[] buf = new byte[20];
		fd.Seek(0);
		fd.ReadFully(buf, 0, 12);
		if (RawParseUtils.Match(buf, 0, Constants.PackSignature) != 4) {
			throw new NoPackSignatureException(JGitText.Get().notAPACKFile);
		}
		long vers = NB.DecodeUInt32(buf, 4);
		long packCnt = NB.DecodeUInt32(buf, 8);
		if (vers != 2 && vers != 3) {
			throw new UnsupportedPackVersionException(vers);
		}
		if (packCnt != idx.GetObjectCount()) {
			throw new PackMismatchException(MessageFormat.Format(JGitText.Get().packObjectCountMismatch, Long.ValueOf(packCnt), Long.ValueOf(idx.GetObjectCount()), PackFile));
		}
		fd.Seek(length - 20);
		fd.ReadFully(buf, 0, 20);
		if (!Arrays.Equals(buf, packChecksum)) {
			throw new PackMismatchException(MessageFormat.Format(JGitText.Get().packChecksumMismatch, PackFile, PackExt.Pack.Extension, Hex.ToHexString(buf), PackExt.Index.Extension, Hex.ToHexString(idx.Checksum)));
		}
	}

	internal virtual ObjectLoader Load(WindowCursor curs, long pos) {
		try {
			byte[] ib = curs.tempId;
			Pack.Delta delta = null;
			byte[] data = null;
			int type = Constants.ObjBad;
			bool cached = false;
			for (; ; ) {
				ReadFully(pos, ib, 0, 20, curs);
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
						if (delta != null || sz < curs.StreamFileThreshold) {
							data = Decompress(pos + p, (int)sz, curs);
						}
						if (delta != null) {
							type = typeCode;
							goto SEARCH_break;
						}
						if (data != null) {
							return new ObjectLoader.SmallObject(typeCode, data);
						}
						return new LargePackedWholeObject(typeCode, sz, pos, p, this, curs.db);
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
						delta = new Pack.Delta(delta, pos, (int)sz, p, @base);
						if (sz != delta.deltaSize) {
							goto SEARCH_break;
						}
						DeltaBaseCache.Entry e = curs.DeltaBaseCache.Get(this, @base);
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
						ReadFully(pos + p, ib, 0, 20, curs);
						long @base = FindDeltaBase(ObjectId.FromRaw(ib));
						delta = new Pack.Delta(delta, pos, (int)sz, p + 20, @base);
						if (sz != delta.deltaSize) {
							goto SEARCH_break;
						}
						DeltaBaseCache.Entry e = curs.DeltaBaseCache.Get(this, @base);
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
				throw new System.IO.IOException(JGitText.Get().inMemoryBufferLimitExceeded);
			}
			System.Diagnostics.Debug.Assert((delta != null));
			do {
				// Cache only the base immediately before desired object.
				if (cached) {
					cached = false;
				}
				else if (delta.next == null) {
					curs.DeltaBaseCache.Store(this, delta.basePos, data, type);
				}
				pos = delta.deltaPos;
				byte[] cmds = Decompress(pos + delta.hdrLen, delta.deltaSize, curs);
				if (cmds == null) {
					data = null;
					// Discard base in case of OutOfMemoryError
					throw new LargeObjectException.OutOfMemory(new System.OutOfMemoryException());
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
					throw new LargeObjectException.OutOfMemory(tooBig);
				}
				BinaryDelta.Apply(data, cmds, result);
				data = result;
				delta = delta.next;
			} while (delta != null);
			return new ObjectLoader.SmallObject(type, data);
		}
		catch (DataFormatException dfe) {
			throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().objectAtHasBadZlibStream, Long.ValueOf(pos), PackFile), dfe);
		}
	}

	private long FindDeltaBase(ObjectId baseId) {
		long ofs = Idx().FindOffset(baseId);
		if (ofs < 0) {
			throw new MissingObjectException(baseId, JGitText.Get().missingDeltaBase);
		}
		return ofs;
	}

	internal class Delta {
		/// <summary>Child that applies onto this object.</summary>
		internal readonly Pack.Delta next;

		/// <summary>Offset of the delta object.</summary>
		internal readonly long deltaPos;

		/// <summary>Size of the inflated delta stream.</summary>
		internal readonly int deltaSize;

		/// <summary>Total size of the delta's pack entry header (including base).</summary>
		internal readonly int hdrLen;

		/// <summary>Offset of the base object this delta applies onto.</summary>
		internal readonly long basePos;

		internal Delta(Pack.Delta next, long ofs, int sz, int hdrLen, long baseOffset) {
			this.next = next;
			this.deltaPos = ofs;
			this.deltaSize = sz;
			this.hdrLen = hdrLen;
			this.basePos = baseOffset;
		}
	}

	internal virtual byte[] GetDeltaHeader(WindowCursor wc, long pos) {
		// The delta stream starts as two variable length integers. If we
		// assume they are 64 bits each, we need 16 bytes to encode them,
		// plus 2 extra bytes for the variable length overhead. So 18 is
		// the longest delta instruction header.
		//
		byte[] hdr = new byte[18];
		wc.Inflate(this, pos, hdr, true);
		return hdr;
	}

	internal virtual int GetObjectType(WindowCursor curs, long pos) {
		byte[] ib = curs.tempId;
		for (; ; ) {
			ReadFully(pos, ib, 0, 20, curs);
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
					ReadFully(pos + p, ib, 0, 20, curs);
					pos = FindDeltaBase(ObjectId.FromRaw(ib));
					continue;
				}
			default:
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unknownObjectType, Integer.ValueOf(type)));
			}
		}
	}

	internal virtual long GetObjectSize(WindowCursor curs, AnyObjectId id) {
		long offset = Idx().FindOffset(id);
		return 0 < offset ? GetObjectSize(curs, offset) : -1;
	}

	internal virtual long GetObjectSize(WindowCursor curs, long pos) {
		byte[] ib = curs.tempId;
		ReadFully(pos, ib, 0, 20, curs);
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
			return BinaryDelta.GetResultSize(GetDeltaHeader(curs, deltaAt));
		}
		catch (DataFormatException e) {
			throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().objectAtHasBadZlibStream, Long.ValueOf(pos), PackFile), e);
		}
	}

	internal virtual LocalObjectRepresentation Representation(WindowCursor curs, AnyObjectId objectId) {
		long pos = Idx().FindOffset(objectId);
		if (pos < 0) {
			return null;
		}
		byte[] ib = curs.tempId;
		ReadFully(pos, ib, 0, 20, curs);
		int c = ib[0] & 0xff;
		int p = 1;
		int typeCode = (c >> 4) & 7;
		while ((c & 0x80) != 0) {
			c = ib[p++] & 0xff;
		}
		long len = (FindEndOffset(pos) - pos);
		switch (typeCode) {
		case Constants.ObjCommit:
		case Constants.ObjTree:
		case Constants.ObjBlob:
		case Constants.ObjTag:
			return LocalObjectRepresentation.NewWhole(this, pos, len - p);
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
				ofs = pos - ofs;
				return LocalObjectRepresentation.NewDelta(this, pos, len - p, ofs);
			}
		case Constants.ObjRefDelta:
			{
				len -= p;
				len -= Constants.ObjectIdLength;
				ReadFully(pos + p, ib, 0, 20, curs);
				ObjectId id = ObjectId.FromRaw(ib);
				return LocalObjectRepresentation.NewDelta(this, pos, len, id);
			}
		default:
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unknownObjectType, Integer.ValueOf(typeCode)));
		}
	}

	private long FindEndOffset(long startOffset) {
		long maxOffset = length - 20;
		return ReverseIdx.FindNextOffset(startOffset, maxOffset);
	}

	internal virtual IPackBitmapIndex BitmapIndex {
		get {
			Optional<IPackBitmapIndex> optional = bitmapIdx.Optional;
			if (optional.IsPresent()) {
				return optional.Get();
			}
			return MemoizeBitmapIndexIfNeeded();
		}
	}

	private IPackBitmapIndex MemoizeBitmapIndexIfNeeded() {
		lock (this) {
			if (invalid || bitmapIdxFile == null) {
				return null;
			}
			Optional<IPackBitmapIndex> optional = bitmapIdx.Optional;
			if (optional.IsPresent()) {
				return optional.Get();
			}
			try {
				IPackBitmapIndex idx = IPackBitmapIndex.Open(bitmapIdxFile, Index, ReverseIdx);
				// At this point, idx() will have set packChecksum.
				if (Arrays.Equals(packChecksum, idx.PackChecksum)) {
					bitmapIdx = Optionally<IPackBitmapIndex>(idx);
					return idx;
				}
			}
			catch (System.IO.FileNotFoundException e) {
				// Once upon a time the bitmap or index files existed. Now one
				// of them has been removed. Most likely an external gc has
				// removed index, packfile or the bitmap
			}
			catch (System.IO.IOException e) {
				if (!FileUtils.IsStaleFileHandleInCausalChain(e)) {
					throw e;
				}
				// Ignore NFS stale handle exception the same way as
				// FileNotFoundException above.
			}
			bitmapIdxFile = null;
			return null;
		}
	}

	internal virtual void SetBitmapIndexFile(global::NGit.Internal.Storage.File.PackFile bitmapIndexFile) {
		this.bitmapIdxFile = bitmapIndexFile;
	}

	/// <summary>Return the pack if all its objects are included in the need bitmaps.</summary>
	/// <param name="needBitmaps">
	/// bitmap with needed objects. Modified in this method: If a pack
	///            is fully included in the bitmap, the pack objects are removed
	///            from the bitmap.
	/// </param>
	/// <returns>list of packs fully included in the bitmap</returns>
	/// <exception cref="System.IO.IOException">an error reading the bitmap index of this pack</exception>
	protected internal virtual List<Pack> FullyIncludedIn(IBitmapIndex.IBitmapBuilder needBitmaps) {
		IPackBitmapIndex bitmapIndex = BitmapIndex;
		if (needBitmaps.RemoveAllOrNone(bitmapIndex)) {
			return Collections.SingletonList<Pack>(this);
		}
		return Collections.EmptyList<Pack>();
	}

	/// <summary>Get the reverse index of this pack</summary>
	/// <value>a reverse index</value>
	/// <exception cref="System.IO.IOException">an error loading or calculating the reverse index.</exception>
	public virtual IPackReverseIndex ReverseIdx {
		get {
			Optional<IPackReverseIndex> optional = reverseIdx.Optional;
			if (optional.IsPresent()) {
				return optional.Get();
			}
			return MemoizeReverseIdxIfNeeded();
		}
	}

	private IPackReverseIndex MemoizeReverseIdxIfNeeded() {
		lock (this) {
			if (invalid) {
				throw new PackInvalidException(packFile, invalidatingCause);
			}
			Optional<IPackReverseIndex> optional = reverseIdx.Optional;
			if (optional.IsPresent()) {
				return optional.Get();
			}
			global::NGit.Internal.Storage.File.PackFile reverseIndexFile = packFile.Create(PackExt.ReverseIndex);
			IPackReverseIndex revIdx = PackReverseIndexFactory.OpenOrCompute(reverseIndexFile, ObjectCount, new IPackBitmapIndex.SupplierWithIOExceptionLambda<IPackIndex>(() => Index));
			revIdx.VerifyPackChecksum(PackFile.GetPath());
			reverseIdx = Optionally<IPackReverseIndex>(revIdx);
			return revIdx;
		}
	}

	private bool IsCorrupt(long offset) {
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
			lock (readLock) {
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

	public override string ToString() {
		return "Pack [packFileName=" + packFile.GetName() + ", length=" + packFile.Length() + ", packChecksum=" + ObjectId.FromRaw(packChecksum).Name() + "]";
	}

	/// <summary>Wrap the reference in an Optionally</summary>
	/// <param name="element">reference</param>
	/// <returns>Optionally with the reference inside</returns>
	/// <typeparam name="T">the type</typeparam>
	protected internal virtual global::NGit.Internal.Util.IOptionally<T> Optionally<T>(T element) {
		return useStrongRefs ? new global::NGit.Internal.Util.IOptionally.Hard<T>(element) : new global::NGit.Internal.Util.IOptionally.Soft<T>(element);
	}
}
