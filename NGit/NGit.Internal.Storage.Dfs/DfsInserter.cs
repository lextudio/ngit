/*
 * Copyright (C) 2011, Google Inc. and others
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
using BasePackIndexWriter = NGit.Internal.Storage.File.BasePackIndexWriter;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using CountingOutputStream = NGit.Util.Io.CountingOutputStream;
using IO = NGit.Util.IO;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitText = NGit.Internal.JGitText;
using LargeObjectException = NGit.Errors.LargeObjectException;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using ObjectStream = NGit.ObjectStream;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackIndex = NGit.Internal.Storage.File.PackIndex;
using PackObjectSizeIndexWriter = NGit.Internal.Storage.File.PackObjectSizeIndexWriter;
using PackedObjectInfo = NGit.Transport.PackedObjectInfo;
using SHA1 = NGit.Util.Sha1.SHA1;
using TemporaryBuffer = NGit.Util.TemporaryBuffer;

/*
 * Inserts objects into the DFS.
 */
public class DfsInserter : ObjectInserter {
	/* Always produce version 2 indexes, to get CRC data. */
	private const int INDEX_VERSION = 2;

	internal readonly DfsObjDatabase db;

	private readonly int minBytesForObjectSizeIndex;

	internal int compression = Deflater.BEST_COMPRESSION;

	internal List<PackedObjectInfo> objectList;

	internal global::NGit.ObjectIdOwnerMap<PackedObjectInfo> objectMap;

	internal DfsBlockCache cache;

	internal DfsStreamKey packKey;

	internal DfsPackDescription packDsc;

	internal DfsInserter.PackStream packOut;

	private bool rollback;

	private ObjectReader reader;

	/*
	 * Initialize a new inserter.
	 *
	 * @param db
	 *            database the inserter writes to.
	 */
	protected internal DfsInserter(DfsObjDatabase db) {
		this.db = db;
		this.minBytesForObjectSizeIndex = db.GetRepository().GetConfig().GetInt(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_MIN_BYTES_OBJ_SIZE_INDEX, -1);
	}

	internal virtual void SetCompressionLevel(int compression) {
		this.compression = compression;
	}

	public override DfsPackParser NewPackParser(InputStream @in) {
		return new DfsPackParser(db, this, @in);
	}

	public override ObjectReader NewReader() {
		return new DfsInserter.Reader(this);
	}

	public override ObjectId Insert(int type, byte[] data, int off, int len) {
		ObjectId id = IdFor(type, data, off, len);
		if (objectMap != null && objectMap.Contains(id)) {
			return id;
		}
		// Ignore unreachable (garbage) objects here.
		if (Has(id)) {
			return id;
		}
		long offset = BeginObject(type, len);
		packOut.compress.Write(data, off, len);
		packOut.compress.Finish();
		return EndObject(id, offset, len, type);
	}

	private bool Has(AnyObjectId id) {
		if (reader == null) {
			reader = db.NewReader();
			reader.SetAvoidUnreachableObjects(true);
		}
		return reader.Has(id);
	}

	public override ObjectId Insert(int type, long len, InputStream @in) {
		byte[] buf = InsertBuffer(len);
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
		long inLength = len;
		while (0 < inLength) {
			int n = @in.Read(buf, 0, (int)JavaMath.Min(buf.Length, inLength));
			if (n <= 0) {
				throw new System.IO.EndOfStreamException();
			}
			md.Update(buf, 0, n);
			packOut.compress.Write(buf, 0, n);
			inLength -= n;
		}
		packOut.compress.Finish();
		return EndObject(md.ToObjectId(), offset, len, type);
	}

	private byte[] InsertBuffer(long len) {
		byte[] buf = Buffer();
		if (len <= buf.Length) {
			return buf;
		}
		if (len < db.GetReaderOptions().GetStreamFileThreshold()) {
			try {
				return new byte[(int)len];
			}
			catch (System.OutOfMemoryException noMem) {
				return buf;
			}
		}
		return buf;
	}

	public override void Flush() {
		if (packDsc == null) {
			return;
		}
		if (packOut == null) {
			throw new System.IO.IOException();
		}
		byte[] packHash = packOut.WritePackFooter();
		packDsc.AddFileExt(PackExt.PACK);
		packDsc.SetFileSize(PackExt.PACK, packOut.GetCount());
		packOut.Close();
		packOut = null;
		SortObjectsById();
		PackIndex index = WritePackIndex(packDsc, packHash, objectList);
		WriteObjectSizeIndex(packDsc, objectList);
		db.CommitPack(Collections.SingletonList<DfsPackDescription>(packDsc), null);
		rollback = false;
		DfsPackFile p = db.CreateDfsPackFile(cache, packDsc);
		if (index != null) {
			p.SetPackIndex(index);
		}
		db.AddPack(p);
		Clear();
	}

	public override void Close() {
		if (packOut != null) {
			try {
				packOut.Close();
			}
			catch (System.IO.IOException err) {
				// Ignore a close failure, the pack should be removed.
			}
			finally {
				packOut = null;
			}
		}
		if (rollback && packDsc != null) {
			try {
				db.RollbackPack(Collections.SingletonList<DfsPackDescription>(packDsc));
			}
			finally {
				packDsc = null;
				rollback = false;
			}
		}
		if (reader != null) {
			try {
				reader.Close();
			}
			finally {
				reader = null;
			}
		}
		Clear();
	}

	private void Clear() {
		objectList = null;
		objectMap = null;
		packKey = null;
		packDsc = null;
	}

	private long BeginObject(int type, long len) {
		if (packOut == null) {
			BeginPack();
		}
		long offset = packOut.GetCount();
		packOut.BeginObject(type, len);
		return offset;
	}

	private ObjectId EndObject(ObjectId id, long offset, long inflatedSize, int type) {
		PackedObjectInfo obj = new PackedObjectInfo(id);
		obj.SetType(type);
		obj.SetOffset(offset);
		obj.SetCRC((int)packOut.crc32.GetValue());
		obj.SetFullSize(inflatedSize);
		objectList.Add(obj);
		objectMap.AddIfAbsent<PackedObjectInfo>(obj);
		return id;
	}

	private void BeginPack() {
		objectList = new global::NGit.Util.BlockList<PackedObjectInfo>();
		objectMap = new global::NGit.ObjectIdOwnerMap<PackedObjectInfo>();
		cache = DfsBlockCache.GetInstance();
		rollback = true;
		packDsc = db.NewPack(DfsObjDatabase.PackSource.INSERT);
		DfsOutputStream dfsOut = db.WriteFile(packDsc, PackExt.PACK);
		packDsc.SetBlockSize(PackExt.PACK, dfsOut.BlockSize());
		packOut = new DfsInserter.PackStream(this, dfsOut);
		packKey = packDsc.GetStreamKey(PackExt.PACK);
		// Write the header as though it were a single object pack.
		byte[] buf = packOut.hdrBuf;
		JavaSystem.Arraycopy(Constants.PACK_SIGNATURE, 0, buf, 0, 4);
		NB.EncodeInt32(buf, 4, 2);
		// Always use pack version 2.
		NB.EncodeInt32(buf, 8, 1);
		// Always assume 1 object.
		packOut.Write(buf, 0, 12);
	}

	private void SortObjectsById() {
		Collections.Sort<PackedObjectInfo>(objectList);
	}

	private TemporaryBuffer.Heap MaybeGetTemporaryBuffer(List<PackedObjectInfo> list) {
		if (list.Size() <= 58000) {
			return new TemporaryBuffer.Heap(2 << 20);
		}
		return null;
	}

	internal virtual PackIndex WritePackIndex(DfsPackDescription pack, byte[] packHash, List<PackedObjectInfo> list) {
		pack.SetIndexVersion(INDEX_VERSION);
		pack.SetObjectCount(list.Size());
		// If there are less than 58,000 objects, the entire index fits in under
		// 2 MiB. Callers will probably need the index immediately, so buffer
		// the index in process and load from the buffer.
		PackIndex packIndex = null;
		using (TemporaryBuffer.Heap buf = MaybeGetTemporaryBuffer(list))
		using (DfsOutputStream os = db.WriteFile(pack, PackExt.INDEX))
		using (CountingOutputStream cnt = new CountingOutputStream(os))
		{
			if (buf != null) {
				Index(buf, packHash, list);
				packIndex = PackIndex.Read(buf.OpenInputStream());
				buf.WriteTo(cnt, null);
			}
			else {
				Index(cnt, packHash, list);
			}
			pack.AddFileExt(PackExt.INDEX);
			pack.SetBlockSize(PackExt.INDEX, os.BlockSize());
			pack.SetFileSize(PackExt.INDEX, cnt.GetCount());
		}
		return packIndex;
	}

	private static void Index(OutputStream @out, byte[] packHash, List<PackedObjectInfo> list) {
		BasePackIndexWriter.CreateVersion(@out, INDEX_VERSION).Write(list, packHash);
	}

	internal virtual void WriteObjectSizeIndex(DfsPackDescription pack, List<PackedObjectInfo> packedObjs) {
		if (minBytesForObjectSizeIndex < 0) {
			return;
		}
		using (DfsOutputStream os = db.WriteFile(pack, PackExt.OBJECT_SIZE_INDEX))
		using (CountingOutputStream cnt = new CountingOutputStream(os))
		{
			PackObjectSizeIndexWriter.CreateWriter(os, minBytesForObjectSizeIndex).Write(packedObjs);
			pack.AddFileExt(PackExt.OBJECT_SIZE_INDEX);
			pack.SetBlockSize(PackExt.OBJECT_SIZE_INDEX, os.BlockSize());
			pack.SetFileSize(PackExt.OBJECT_SIZE_INDEX, cnt.GetCount());
		}
	}

	internal class PackStream : OutputStream {
		internal readonly DfsOutputStream @out;

		internal readonly MessageDigest md;

		internal readonly byte[] hdrBuf;

		internal readonly Deflater deflater;

		internal readonly int blockSize;

		internal long currPos;

		// Position of currBuf[0] in the output stream.
		internal int currPtr;

		// Number of bytes in currBuf.
		internal byte[] currBuf;

		internal readonly CRC32 crc32;

		internal readonly DeflaterOutputStream compress;

		internal PackStream(DfsInserter outer_, DfsOutputStream @out) {
			this.outer_ = outer_;
			this.@out = @out;
			hdrBuf = new byte[32];
			md = Constants.NewMessageDigest();
			crc32 = new CRC32();
			deflater = new Deflater(outer_.compression);
			compress = new DeflaterOutputStream(this, deflater, 8192);
			int size = @out.BlockSize();
			if (size <= 0) {
				size = outer_.cache.GetBlockSize();
			}
			else if (size < outer_.cache.GetBlockSize()) {
				size = (outer_.cache.GetBlockSize() / size) * size;
			}
			blockSize = size;
			currBuf = new byte[blockSize];
		}

		internal virtual long GetCount() {
			return currPos + currPtr;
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
			md.Update(data, off, len);
			WriteNoHash(data, off, len);
		}

		internal void WriteNoHash(byte[] data, int off, int len) {
			while (0 < len) {
				int n = JavaMath.Min(len, currBuf.Length - currPtr);
				if (n == 0) {
					FlushBlock();
					currBuf = new byte[blockSize];
					continue;
				}
				JavaSystem.Arraycopy(data, off, currBuf, currPtr, n);
				off += n;
				len -= n;
				currPtr += n;
			}
		}

		internal void FlushBlock() {
			@out.Write(currBuf, 0, currPtr);
			byte[] buf;
			if (currPtr == currBuf.Length) {
				buf = currBuf;
			}
			else {
				buf = CopyOf(currBuf, 0, currPtr);
			}
			outer_.cache.Put(new DfsBlock(outer_.packKey, currPos, buf));
			currPos += currPtr;
			currPtr = 0;
			currBuf = null;
		}

		internal byte[] CopyOf(byte[] src, int ptr, int cnt) {
			byte[] dst = new byte[cnt];
			JavaSystem.Arraycopy(src, ptr, dst, 0, cnt);
			return dst;
		}

		internal virtual byte[] WritePackFooter() {
			byte[] packHash = md.Digest();
			WriteNoHash(packHash, 0, packHash.Length);
			if (currPtr != 0) {
				FlushBlock();
			}
			return packHash;
		}

		internal virtual int Read(long pos, byte[] dst, int ptr, int cnt) {
			int r = 0;
			while (pos < currPos && r < cnt) {
				DfsBlock b = GetOrLoadBlock(pos);
				int n = b.Copy(pos, dst, ptr + r, cnt - r);
				pos += n;
				r += n;
			}
			if (currPos <= pos && r < cnt) {
				int s = (int)(pos - currPos);
				int n = JavaMath.Min(currPtr - s, cnt - r);
				JavaSystem.Arraycopy(currBuf, s, dst, ptr + r, n);
				r += n;
			}
			return r;
		}

		internal virtual byte[] Inflate(DfsReader ctx, long pos, int len) {
			byte[] dstbuf;
			try {
				dstbuf = new byte[len];
			}
			catch (System.OutOfMemoryException noMemory) {
				return null;
				// Caller will switch to large object streaming.
			}
			Inflater inf = ctx.Inflater();
			pos += SetInput(pos, inf);
			for (int dstoff = 0; ; ) {
				int n = inf.Inflate(dstbuf, dstoff, dstbuf.Length - dstoff);
				dstoff += n;
				if (inf.Finished()) {
					return dstbuf;
				}
				if (inf.NeedsInput()) {
					pos += SetInput(pos, inf);
				}
				else if (n == 0) {
					throw new DataFormatException();
				}
			}
		}

		internal int SetInput(long pos, Inflater inf) {
			if (pos < currPos) {
				return GetOrLoadBlock(pos).SetInput(pos, inf);
			}
			if (pos < currPos + currPtr) {
				int s = (int)(pos - currPos);
				int n = currPtr - s;
				inf.SetInput(currBuf, s, n);
				return n;
			}
			throw new System.IO.EndOfStreamException(JGitText.Get().unexpectedEofInPack);
		}

		internal DfsBlock GetOrLoadBlock(long pos) {
			long s = ToBlockStart(pos);
			DfsBlock b = outer_.cache.Get<DfsBlock>(outer_.packKey, s);
			if (b != null) {
				return b;
			}
			byte[] d = new byte[blockSize];
			for (int p = 0; p < blockSize; ) {
				int n = @out.Read(s + p, ByteBuffer.Wrap(d, p, blockSize - p));
				if (n <= 0) {
					throw new System.IO.EndOfStreamException(JGitText.Get().unexpectedEofInPack);
				}
				p += n;
			}
			b = new DfsBlock(outer_.packKey, s, d);
			outer_.cache.Put(b);
			return b;
		}

		internal long ToBlockStart(long pos) {
			return (pos / blockSize) * blockSize;
		}

		public override void Close() {
			deflater.End();
			@out.Close();
		}

		internal readonly DfsInserter outer_;
	}

	internal class Reader : ObjectReader {
		internal DfsReader ctx;

		public override ObjectReader NewReader() {
			return outer_.db.NewReader();
		}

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
			int cnt = outer_.packOut.Read(obj.GetOffset(), buf, 0, 20);
			if (cnt <= 0) {
				throw new System.IO.EndOfStreamException(JGitText.Get().unexpectedEofInPack);
			}
			int c = buf[0] & 0xff;
			int type = (c >> 4) & 7;
			if (type == Constants.OBJ_OFS_DELTA || type == Constants.OBJ_REF_DELTA) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotReadBackDelta, Integer.ToString(type)));
			}
			if (typeHint != ObjectReader.OBJ_ANY && type != typeHint) {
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
			long zpos = obj.GetOffset() + ptr;
			if (sz < ctx.GetStreamFileThreshold()) {
				byte[] data = Inflate(obj, zpos, (int)sz);
				if (data != null) {
					return new ObjectLoader.SmallObject(type, data);
				}
			}
			return new DfsInserter.StreamLoader(this.outer_, obj.Copy(), type, sz, outer_.packKey, zpos);
		}

		internal byte[] Inflate(PackedObjectInfo obj, long zpos, int sz) {
			try {
				return outer_.packOut.Inflate(ctx, zpos, sz);
			}
			catch (DataFormatException dfe) {
				throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().objectAtHasBadZlibStream, Long.ValueOf(obj.GetOffset()), outer_.packDsc.GetFileName(PackExt.PACK)), dfe);
			}
		}

		public override bool Has(AnyObjectId objectId) {
			return (outer_.objectMap != null && outer_.objectMap.Contains(objectId)) || ctx.Has(objectId);
		}

		public override Set<ObjectId> GetShallowCommits() {
			return ctx.GetShallowCommits();
		}

		public override ObjectInserter GetCreatedFromInserter() {
			return this.outer_;
		}

		public override void Close() {
			ctx.Close();
		}

		public Reader(DfsInserter outer_) {
			this.outer_ = outer_;
			Init_();
		}

		private void Init_() {
			ctx = outer_.db.NewReader();
		}

		internal readonly DfsInserter outer_;
	}

	internal class StreamLoader : ObjectLoader {
		internal readonly ObjectId id;

		internal readonly int type;

		internal readonly long size;

		internal readonly DfsStreamKey srcPack;

		internal readonly long pos;

		internal StreamLoader(DfsInserter outer_, ObjectId id, int type, long sz, DfsStreamKey key, long pos) {
			this.outer_ = outer_;
			this.id = id;
			this.type = type;
			this.size = sz;
			this.srcPack = key;
			this.pos = pos;
		}

		internal sealed class Filter_1 : ObjectStream.Filter {
			internal Filter_1(DfsInserter.StreamLoader outer_, DfsReader val_ctx, int base0_, long base1_, InputStream base2_) : base(base0_, base1_, base2_) {
				this.outer_ = outer_;
				this.val_ctx = val_ctx;
			}

			public override void Close() {
				val_ctx.Close();
				base.Close();
			}

			internal readonly DfsReader val_ctx;

			internal readonly DfsInserter.StreamLoader outer_;
		}

		public override ObjectStream OpenStream() {
			DfsReader ctx = outer_.db.NewReader();
			if (srcPack != outer_.packKey) {
				try {
					// Post DfsInserter.flush() use the normal code path.
					// The newly created pack is registered in the cache.
					return ctx.Open(id, type).OpenStream();
				}
				finally {
					ctx.Close();
				}
			}
			int bufsz = 8192;
			Inflater inf = ctx.Inflater();
			return new Filter_1(this, ctx, type, size, new BufferedInputStream(new InflaterInputStream(new DfsInserter.ReadBackStream(this.outer_, pos), inf, bufsz), bufsz));
		}

		public override int GetType() {
			return type;
		}

		public override long GetSize() {
			return size;
		}

		public override bool IsLarge() {
			return true;
		}

		public override byte[] GetCachedBytes() {
			throw new LargeObjectException.ExceedsLimit(outer_.db.GetReaderOptions().GetStreamFileThreshold(), size);
		}

		internal readonly DfsInserter outer_;
	}

	internal sealed class ReadBackStream : InputStream {
		internal long pos;

		internal ReadBackStream(DfsInserter outer_, long offset) {
			this.outer_ = outer_;
			pos = offset;
		}

		public override int Read() {
			byte[] b = new byte[1];
			int n = Read(b);
			return n == 1 ? b[0] & 0xff : -1;
		}

		public override int Read(byte[] buf, int ptr, int len) {
			int n = outer_.packOut.Read(pos, buf, ptr, len);
			if (n > 0) {
				pos += n;
			}
			return n;
		}

		internal readonly DfsInserter outer_;
	}
}
