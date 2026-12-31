/*
 * Copyright (C) 2017, Google Inc.
 * and other copyright owners as documented in the project's IP log.
 *
 * This program and the accompanying materials are made available
 * under the terms of the Eclipse Distribution License v1.0 which
 * accompanies this distribution, is reproduced below, and is
 * available at http://www.eclipse.org/org/documents/edl-v10.php
 *
 * All rights reserved.
 *
 * Redistribution and use in source and binary forms, with or
 * without modification, are permitted provided that the following
 * conditions are met:
 *
 * - Redistributions of source code must retain the above copyright
 *	 notice, this list of conditions and the following disclaimer.
 *
 * - Redistributions in binary form must reproduce the above
 *	 copyright notice, this list of conditions and the following
 *	 disclaimer in the documentation and/or other materials provided
 *	 with the distribution.
 *
 * - Neither the name of the Eclipse Foundation, Inc. nor the
 *	 names of its contributors may be used to endorse or promote
 *	 products derived from this software without specific prior
 *	 written permission.
 *
 * THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND
 * CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES,
 * INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES
 * OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE
 * ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR
 * CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
 * SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT
 * NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES;
 * LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
 * CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT,
 * STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE)
 * ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF
 * ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using AbbreviatedObjectId = NGit.AbbreviatedObjectId;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using CountingOutputStream = NGit.Util.Io.CountingOutputStream;
using FileUtils = NGit.Util.FileUtils;
using IO = NGit.Util.IO;
using IPackIndexWriter = NGit.Internal.Storage.Pack.IPackIndexWriter;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using InflaterCache = NGit.InflaterCache;
using JGitText = NGit.Internal.JGitText;
using LargeObjectException = NGit.Errors.LargeObjectException;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using ObjectStream = NGit.ObjectStream;
using PackConfig = NGit.Storage.Pack.PackConfig;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackParser = NGit.Transport.PackParser;
using PackedObjectInfo = NGit.Transport.PackedObjectInfo;
using SHA1 = NGit.Util.Sha1.SHA1;

/// <summary>
/// Object inserter that inserts one pack per call to <see cref="PackInserter.Flush"/>, and never
/// inserts loose objects.
/// </summary>
public class PackInserter : ObjectInserter {
	/// <summary>Always produce version 2 indexes, to get CRC data.</summary>
	[Sharpen.JavaName("INDEX_VERSION")] private const int IndexVersion = 2;

	private readonly ObjectDirectory db;

	private List<PackedObjectInfo> objectList;

	private global::NGit.ObjectIdOwnerMap<PackedObjectInfo> objectMap;

	private bool rollback;

	private bool checkExisting = true;

	private int compression = Deflater.BEST_COMPRESSION;

	private File tmpPack;

	private PackInserter.PackStream packOut;

	private global::Sharpen.Inflater cachedInflater;

	private PackConfig pconfig;

	internal PackInserter(ObjectDirectory db) {
		this.db = db;
		this.pconfig = new PackConfig(db.Config);
	}

	/// <summary>Whether to check if objects exist in the repo</summary>
	/// <param name="check">
	/// if <c>false</c>, will write out possibly-duplicate objects
	///            without first checking whether they exist in the repo; default
	///            is true.
	/// </param>
	public virtual void CheckExisting(bool check) {
		checkExisting = check;
	}

	/// <summary>Set compression level for zlib deflater.</summary>
	/// <param name="compression">compression level for zlib deflater.</param>
	public virtual void SetCompressionLevel(int compression) {
		this.compression = compression;
	}

	internal virtual int BufferSize => Buffer().Length;

	public override ObjectId Insert(int type, byte[] data, int off, int len) {
		ObjectId id = IdFor(type, data, off, len);
		if (objectMap != null && objectMap.Contains(id)) {
			return id;
		}
		// Ignore loose objects, which are potentially unreachable.
		if (checkExisting && db.HasPackedObject(id)) {
			return id;
		}
		long offset = BeginObject(type, len);
		packOut.compress.Write(data, off, len);
		packOut.compress.Finish();
		return EndObject(id, offset, len, type);
	}

	public override ObjectId Insert(int type, long len, InputStream @in) {
		byte[] buf = Buffer();
		if (len <= buf.Length) {
			IO.ReadFully(@in, buf, 0, (int)len);
			return Insert(type, buf, 0, (int)len);
		}
		long offset = BeginObject(type, len);
		SHA1 md = Digest();
		md.Update(Constants.EncodedTypeString(type));
		md.Update(unchecked((byte)(' ')));
		md.Update(Constants.EncodeASCII(len));
		md.Update(unchecked((byte)(0)));
		while (0 < len) {
			int n = @in.Read(buf, 0, (int)JavaMath.Min(buf.Length, len));
			if (n <= 0) {
				throw new System.IO.EndOfStreamException();
			}
			md.Update(buf, 0, n);
			packOut.compress.Write(buf, 0, n);
			len -= n;
		}
		packOut.compress.Finish();
		return EndObject(md.ToObjectId(), offset, len, type);
	}

	private long BeginObject(int type, long len) {
		if (packOut == null) {
			BeginPack();
		}
		long offset = packOut.Offset;
		packOut.BeginObject(type, len);
		return offset;
	}

	private ObjectId EndObject(ObjectId id, long offset, long len, int type) {
		PackedObjectInfo obj = new PackedObjectInfo(id);
		obj.SetType(type);
		obj.Offset = offset;
		obj.CRC = (int)packOut.crc32.GetValue();
		obj.FullSize = len;
		objectList.Add(obj);
		objectMap.AddIfAbsent<PackedObjectInfo>(obj);
		return id;
	}

	private static File IdxFor(File packFile) {
		string p = packFile.GetName();
		return new File(packFile.GetParentFile(), p.SubstringTo(0, p.LastIndexOfOrdinal('.')) + ".idx");
		//$NON-NLS-1$
	}

	private static File GetFileFor(File packFile, PackExt ext) {
		string p = packFile.GetName();
		return new File(packFile.GetParentFile(), p.SubstringTo(0, p.LastIndexOfOrdinal('.')) + ext.Extension);
	}

	private void BeginPack() {
		objectList = new global::NGit.Util.BlockList<PackedObjectInfo>();
		objectMap = new global::NGit.ObjectIdOwnerMap<PackedObjectInfo>();
		rollback = true;
		tmpPack = File.CreateTempFile("insert_", ".pack", db.Directory);
		//$NON-NLS-1$ //$NON-NLS-2$
		packOut = new PackInserter.PackStream(this, tmpPack);
		// Write the header as though it were a single object pack.
		packOut.Write(packOut.hdrBuf, 0, WritePackHeader(packOut.hdrBuf, 1));
	}

	private static int WritePackHeader(byte[] buf, int objectCount) {
		JavaSystem.Arraycopy(Constants.PackSignature, 0, buf, 0, 4);
		NB.EncodeInt32(buf, 4, 2);
		// Always use pack version 2.
		NB.EncodeInt32(buf, 8, objectCount);
		return 12;
	}

	public override PackParser NewPackParser(InputStream @in) {
		throw new System.NotSupportedException();
	}

	public override ObjectReader NewReader() {
		return new PackInserter.Reader(this);
	}

	public override void Flush() {
		if (tmpPack == null) {
			return;
		}
		if (packOut == null) {
			throw new System.IO.IOException();
		}
		byte[] packHash;
		try {
			packHash = packOut.FinishPack();
		}
		finally {
			packOut = null;
		}
		Collections.Sort<PackedObjectInfo>(objectList);
		File tmpIdx = IdxFor(tmpPack);
		// TODO(nasserg) Use PackFile?
		WritePackIndex(tmpIdx, packHash, objectList);
		File tmpObjSizeIdx = null;
		if (pconfig.IsWriteObjSizeIndex) {
			tmpObjSizeIdx = GetFileFor(tmpPack, PackExt.ObjectSizeIndex);
			WriteObjectSizeIndex(tmpObjSizeIdx, objectList, pconfig);
		}
		PackFile realPack = new PackFile(db.PackDirectory, ComputeName(objectList), PackExt.Pack);
		db.CloseAllPackHandles(realPack);
		tmpPack.SetReadOnly();
		FileUtils.Rename(tmpPack, realPack, StandardCopyOption.ATOMIC_MOVE);
		PackFile realIdx = realPack.Create(PackExt.Index);
		tmpIdx.SetReadOnly();
		try {
			FileUtils.Rename(tmpIdx, realIdx, StandardCopyOption.ATOMIC_MOVE);
		}
		catch (System.IO.IOException e) {
			File newIdx = new File(realIdx.GetParentFile(), realIdx.GetName() + ".new");
			//$NON-NLS-1$
			try {
				FileUtils.Rename(tmpIdx, newIdx, StandardCopyOption.ATOMIC_MOVE);
			}
			catch (System.IO.IOException e2) {
				newIdx = tmpIdx;
				e = e2;
			}
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().panicCantRenameIndexFile, newIdx, realIdx), e);
		}
		if (tmpObjSizeIdx != null) {
			PackFile realObjSizeIdx = realPack.Create(PackExt.ObjectSizeIndex);
			tmpObjSizeIdx.SetReadOnly();
			FileUtils.Rename(tmpObjSizeIdx, realObjSizeIdx, StandardCopyOption.ATOMIC_MOVE);
		}
		bool interrupted = false;
		try {
			FileSnapshot snapshot = FileSnapshot.Save(realPack);
			if (pconfig.DoWaitPreventRacyPack(snapshot.Size())) {
				snapshot.WaitUntilNotRacy();
			}
		}
		catch (System.Threading.ThreadInterruptedException e) {
			interrupted = true;
		}
		try {
			db.OpenPack(realPack);
			rollback = false;
		}
		finally {
			Clear();
			if (interrupted) {
				// Re-set interrupted flag
				Thread.CurrentThread().Interrupt();
			}
		}
	}

	private static void WritePackIndex(File idx, byte[] packHash, List<PackedObjectInfo> list) {
		using (OutputStream os = new FileOutputStream(idx))
		{
			IPackIndexWriter w = BasePackIndexWriter.CreateVersion(os, IndexVersion);
			w.Write(list, packHash);
		}
	}

	private static void WriteObjectSizeIndex(File objIdx, List<PackedObjectInfo> list, PackConfig cfg) {
		using (OutputStream os = new FileOutputStream(objIdx))
		{
			PackObjectSizeIndexWriter w = PackObjectSizeIndexWriter.CreateWriter(os, cfg.MinBytesForObjSizeIndex);
			w.Write(list);
		}
	}

	private ObjectId ComputeName(List<PackedObjectInfo> list) {
		SHA1 md = Digest().Reset();
		byte[] buf = Buffer();
		foreach (PackedObjectInfo otp in list) {
			otp.CopyRawTo(buf, 0);
			md.Update(buf, 0, Constants.ObjectIdLength);
		}
		return ObjectId.FromRaw(md.Digest());
	}

	public override void Close() {
		try {
			if (packOut != null) {
				try {
					packOut.Close();
				}
				catch (System.IO.IOException err) {
					// Ignore a close failure, the pack should be removed.
				}
			}
			if (rollback && tmpPack != null) {
				try {
					FileUtils.Delete(tmpPack);
				}
				catch (System.IO.IOException e) {
					// Still delete idx.
				}
				try {
					FileUtils.Delete(IdxFor(tmpPack));
				}
				catch (System.IO.IOException e) {
					// Ignore error deleting temp idx.
				}
				rollback = false;
			}
		}
		finally {
			Clear();
			try {
				InflaterCache.Release(cachedInflater);
			}
			finally {
				cachedInflater = null;
			}
		}
	}

	private void Clear() {
		objectList = null;
		objectMap = null;
		tmpPack = null;
		packOut = null;
	}

	private global::Sharpen.Inflater Inflater() {
		if (cachedInflater == null) {
			cachedInflater = InflaterCache.Get();
		}
		else {
			cachedInflater.Reset();
		}
		return cachedInflater;
	}

	/// <summary>Stream that writes to a pack file.</summary>
	/// <remarks>
	/// <para>
	/// Backed by two views of the same open file descriptor: a random-access file,
	/// and an output stream. Seeking in the file causes subsequent writes to the
	/// output stream to occur wherever the file pointer is pointing, so we need to
	/// take care to always seek to the end of the file before writing a new
	/// object.
	/// </para><para>
	/// Callers should always use <c>seek(long)</c> to seek, rather than reaching
	/// into the file member. As long as this contract is followed, calls to <c>write(byte[], int, int)</c> are guaranteed to write at the end of the file,
	/// even if there have been intermediate seeks.</para>
	/// </remarks>
	internal class PackStream : OutputStream {
		internal readonly byte[] hdrBuf;

		internal readonly CRC32 crc32;

		internal readonly DeflaterOutputStream compress;

		internal readonly RandomAccessFile file;

		internal readonly CountingOutputStream @out;

		internal readonly Deflater deflater;

		internal bool atEnd;

		internal PackStream(PackInserter outer_, File pack) {
			this.outer_ = outer_;
			file = new RandomAccessFile(pack, "rw");
			//$NON-NLS-1$
			@out = new CountingOutputStream(new FileOutputStream(file.GetFD()));
			deflater = new Deflater(outer_.compression);
			compress = new DeflaterOutputStream(this, deflater, 8192);
			hdrBuf = new byte[32];
			crc32 = new CRC32();
			atEnd = true;
		}

		internal virtual long Offset {
			get {
				// This value is accurate as long as we only ever write to the end of the
				// file, and don't seek back to overwrite any previous segments. Although
				// this is subtle, storing the stream counter this way is still preferable
				// to returning file.length() here, as it avoids a syscall and possible
				// IOException.
				return @out.Count;
			}
		}

		internal virtual void Seek(long offset) {
			file.Seek(offset);
			atEnd = false;
		}

		internal virtual void BeginObject(int objectType, long length) {
			crc32.Reset();
			deflater.Reset();
			Write(hdrBuf, 0, EncodeTypeSize(objectType, length));
		}

		internal int EncodeTypeSize(int type, long rawLength) {
			long nextLength = rawLength >>> 4;
			hdrBuf[0] = (byte)((nextLength > 0 ? 0x80 : 0x00) | (type << 4) | (rawLength & 0x0F));
			rawLength = nextLength;
			int n = 1;
			while (rawLength > 0) {
				nextLength >>>= 7;
				hdrBuf[n++] = (byte)((nextLength > 0 ? 0x80 : 0x00) | (rawLength & 0x7F));
				rawLength = nextLength;
			}
			return n;
		}

		public override void Write(int b) {
			hdrBuf[0] = (byte)b;
			Write(hdrBuf, 0, 1);
		}

		public override void Write(byte[] data, int off, int len) {
			crc32.Update(data, off, len);
			if (!atEnd) {
				file.Seek(file.Length());
				atEnd = true;
			}
			@out.Write(data, off, len);
		}

		internal virtual byte[] FinishPack() {
			// Overwrite placeholder header with actual object count, then hash. This
			// method intentionally uses direct seek/write calls rather than the
			// wrappers which keep track of atEnd. This leaves atEnd, the file
			// pointer, and out's counter in an inconsistent state; that's ok, since
			// this method closes the file anyway.
			try {
				file.Seek(0);
				@out.Write(hdrBuf, 0, PackInserter.WritePackHeader(hdrBuf, outer_.objectList.Size()));
				byte[] buf = outer_.Buffer();
				SHA1 md = outer_.Digest().Reset();
				file.Seek(0);
				while (true) {
					int r = file.Read(buf);
					if (r < 0) {
						break;
					}
					md.Update(buf, 0, r);
				}
				byte[] packHash = md.Digest();
				@out.Write(packHash, 0, packHash.Length);
				return packHash;
			}
			finally {
				Close();
			}
		}

		public override void Close() {
			deflater.End();
			try {
				@out.Close();
			}
			finally {
				file.Close();
			}
		}

		internal virtual byte[] Inflate(long filePos, int len) {
			byte[] dstbuf;
			try {
				dstbuf = new byte[len];
			}
			catch (System.OutOfMemoryException noMemory) {
				return null;
				// Caller will switch to large object streaming.
			}
			byte[] srcbuf = outer_.Buffer();
			global::Sharpen.Inflater inf = outer_.Inflater();
			filePos += SetInput(filePos, inf, srcbuf);
			for (int dstoff = 0; ; ) {
				int n = inf.Inflate(dstbuf, dstoff, dstbuf.Length - dstoff);
				dstoff += n;
				if (inf.Finished()) {
					return dstbuf;
				}
				if (inf.NeedsInput()) {
					filePos += SetInput(filePos, inf, srcbuf);
				}
				else if (n == 0) {
					throw new DataFormatException();
				}
			}
		}

		internal int SetInput(long filePos, global::Sharpen.Inflater inf, byte[] buf) {
			if (file.GetFilePointer() != filePos) {
				Seek(filePos);
			}
			int n = file.Read(buf);
			if (n < 0) {
				throw new System.IO.EndOfStreamException(JGitText.Get().unexpectedEofInPack);
			}
			inf.SetInput(buf, 0, n);
			return n;
		}

		internal readonly PackInserter outer_;
	}

	internal class Reader : ObjectReader {
		internal readonly ObjectReader ctx;

		internal Reader(PackInserter outer_) {
			this.outer_ = outer_;
			ctx = outer_.db.NewReader();
			StreamFileThreshold = ctx.StreamFileThreshold;
		}

		public override ObjectReader NewReader() {
			return outer_.db.NewReader();
		}

		public override ObjectInserter CreatedFromInserter => this.outer_;

		public override Collection<ObjectId> Resolve(AbbreviatedObjectId id) {
			Collection<ObjectId> stored = ctx.Resolve(id);
			if (outer_.objectList == null) {
				return stored;
			}
			Set<ObjectId> r = new HashSet<ObjectId>(stored.Size() + 2);
			r.AddAll(stored);
			foreach (PackedObjectInfo obj in outer_.objectList) {
				if (id.PrefixCompare(obj) == 0) {
					r.Add(obj.Copy());
				}
			}
			return r;
		}

		public override ObjectLoader Open(AnyObjectId objectId, int typeHint) {
			if (outer_.objectMap == null) {
				return ctx.Open(objectId, typeHint);
			}
			PackedObjectInfo obj = outer_.objectMap.Get(objectId);
			if (obj == null) {
				return ctx.Open(objectId, typeHint);
			}
			byte[] buf = outer_.Buffer();
			outer_.packOut.Seek(obj.Offset);
			int cnt = outer_.packOut.file.Read(buf, 0, 20);
			if (cnt <= 0) {
				throw new System.IO.EndOfStreamException(JGitText.Get().unexpectedEofInPack);
			}
			int c = buf[0] & 0xff;
			int type = (c >> 4) & 7;
			if (type == Constants.ObjOfsDelta || type == Constants.ObjRefDelta) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotReadBackDelta, Integer.ToString(type)));
			}
			if (typeHint != ObjectReader.ObjAny && type != typeHint) {
				throw new IncorrectObjectTypeException(objectId.Copy(), typeHint);
			}
			long sz = c & 0x0f;
			int ptr = 1;
			int shift = 4;
			while ((c & 0x80) != 0) {
				if (ptr >= cnt) {
					throw new System.IO.EndOfStreamException(JGitText.Get().unexpectedEofInPack);
				}
				c = buf[ptr++] & 0xff;
				sz += ((long)(c & 0x7f)) << shift;
				shift += 7;
			}
			long zpos = obj.Offset + ptr;
			if (sz < StreamFileThreshold) {
				byte[] data = Inflate(obj, zpos, (int)sz);
				if (data != null) {
					return new ObjectLoader.SmallObject(type, data);
				}
			}
			return new PackInserter.Reader.StreamLoader(this, type, sz, zpos);
		}

		internal byte[] Inflate(PackedObjectInfo obj, long zpos, int sz) {
			try {
				return outer_.packOut.Inflate(zpos, sz);
			}
			catch (DataFormatException dfe) {
				throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().objectAtHasBadZlibStream, Long.ValueOf(obj.Offset), outer_.tmpPack.GetAbsolutePath()), dfe);
			}
		}

		public override Set<ObjectId> ShallowCommits => ctx.ShallowCommits;

		public override void Close() {
			ctx.Close();
		}

		internal class StreamLoader : ObjectLoader {
			internal readonly int type;

			internal readonly long size;

			internal readonly long pos;

			internal StreamLoader(PackInserter.Reader outer_, int type, long size, long pos) {
				this.outer_ = outer_;
				this.type = type;
				this.size = size;
				this.pos = pos;
			}

			internal sealed class FilterInputStream_1 : FilterInputStream {
				internal FilterInputStream_1(PackInserter.Reader.StreamLoader outer_, InputStream base0_) : base(base0_) {
					this.outer_ = outer_;
				}

				// atEnd was already set to false by the previous seek, but it's
				// technically possible for a caller to call insert on the
				// inserter in the middle of reading from this stream. Behavior is
				// undefined in this case, so it would arguably be ok to ignore,
				// but it's not hard to at least make an attempt to not corrupt
				// the data.
				public override int Read() {
					outer_.outer_.outer_.packOut.atEnd = false;
					return base.Read();
				}

				public override int Read(byte[] b) {
					outer_.outer_.outer_.packOut.atEnd = false;
					return base.Read(b);
				}

				public override int Read(byte[] b, int off, int len) {
					outer_.outer_.outer_.packOut.atEnd = false;
					return base.Read(b, off, len);
				}

				public override void Close() {
					// Never close underlying RandomAccessFile, which lasts the
					// lifetime of the enclosing PackStream.
				}

				internal readonly PackInserter.Reader.StreamLoader outer_;
			}

			public override ObjectStream OpenStream() {
				int bufsz = outer_.outer_.Buffer().Length;
				outer_.outer_.packOut.Seek(pos);
				InputStream fileStream = new FilterInputStream_1(this, Channels.NewInputStream(outer_.outer_.packOut.file.GetChannel()));
				return new ObjectStream.Filter(type, size, new BufferedInputStream(new InflaterInputStream(fileStream, outer_.outer_.Inflater(), bufsz), bufsz));
			}

			public override int Type => type;

			public override long Size => size;

			public override byte[] CachedBytes {
				get {
					throw new LargeObjectException.ExceedsLimit(outer_.StreamFileThreshold, size);
				}
			}

			internal readonly PackInserter.Reader outer_;
		}

		internal readonly PackInserter outer_;
	}
}
