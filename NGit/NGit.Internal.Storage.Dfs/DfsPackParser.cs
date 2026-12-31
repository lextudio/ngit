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
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using IPackIndex = NGit.Internal.Storage.File.IPackIndex;
using IPackLock = NGit.Transport.IPackLock;
using IProgressMonitor = NGit.IProgressMonitor;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackParser = NGit.Transport.PackParser;
using PackedObjectInfo = NGit.Transport.PackedObjectInfo;

/// <summary>Parses a pack stream into the DFS, by creating a new pack and index.</summary>
public class DfsPackParser : PackParser {
	private readonly DfsObjDatabase objdb;

	private readonly DfsInserter objins;

	/// <summary>CRC-32 computation for objects that are appended onto the pack.</summary>
	private readonly CRC32 crc;

	/// <summary>Running SHA-1 of the entire pack stream.</summary>
	private readonly MessageDigest packDigest;

	/// <summary>Block size to use when caching data for read back.</summary>
	private int blockSize;

	/// <summary>Current end of the pack file.</summary>
	private long packEnd;

	/// <summary>Checksum of the entire pack file.</summary>
	private byte[] packHash;

	/// <summary>Compresses delta bases when completing a thin pack.</summary>
	private Deflater def;

	/// <summary>True if the pack is an empty pack.</summary>
	private bool isEmptyPack;

	/// <summary>Name of the pack file, computed in <see cref="DfsPackParser.OnPackHeader"/>.</summary>
	private DfsPackDescription packDsc;

	/// <summary>Key used during delta resolution reading delta chains.</summary>
	private DfsStreamKey packKey;

	/// <summary>If the index was small enough, the entire index after writing.</summary>
	private IPackIndex packIndex;

	/// <summary>Stream to the DFS storage, opened during <see cref="DfsPackParser.OnPackHeader"/>.</summary>
	private DfsOutputStream @out;

	/// <summary>Data being written that has not yet been cached.</summary>
	private byte[] currBuf;

	private long currPos;

	// Position of currBuf in the file.
	private int currEnd;

	// Position inside of currBuf to append to next.
	/// <summary>Cache the chunks were stored into or get read back from.</summary>
	private DfsBlockCache blockCache;

	/// <summary>Cached block that is being read.</summary>
	private long readPos;

	private DfsBlock readBlock;

	/// <summary>Initialize a new pack parser.</summary>
	/// <param name="db">database the objects will be imported into.</param>
	/// <param name="ins">inserter the parser will use to help it inject the objects.</param>
	/// <param name="in">the stream to parse.</param>
	protected internal DfsPackParser(DfsObjDatabase db, DfsInserter ins, InputStream @in) : base(db, @in) {
		this.objdb = db;
		this.objins = ins;
		this.crc = new CRC32();
		this.packDigest = Constants.NewMessageDigest();
	}

	public override IPackLock Parse(IProgressMonitor receiving, IProgressMonitor resolving) {
		bool rollback = true;
		try {
			blockCache = DfsBlockCache.GetInstance();
			base.Parse(receiving, resolving);
			if (isEmptyPack) {
				return null;
			}
			Buffer(packHash, 0, packHash.Length);
			if (currEnd != 0) {
				FlushBlock();
			}
			@out.Close();
			@out = null;
			currBuf = null;
			readBlock = null;
			packDsc.AddFileExt(PackExt.Pack);
			packDsc.SetFileSize(PackExt.Pack, packEnd);
			packDsc.SetBlockSize(PackExt.Pack, blockSize);
			WritePackIndex();
			objins.WriteObjectSizeIndex(packDsc, GetSortedObjectList(null));
			objdb.CommitPack(Collections.SingletonList<DfsPackDescription>(packDsc), null);
			rollback = false;
			DfsPackFile p = objdb.CreateDfsPackFile(blockCache, packDsc);
			p.SetBlockSize(blockSize);
			if (packIndex != null) {
				p.SetPackIndex(packIndex);
			}
			objdb.AddPack(p);
			return null;
		}
		finally {
			blockCache = null;
			currBuf = null;
			readBlock = null;
			if (def != null) {
				def.End();
				def = null;
			}
			if (@out != null) {
				try {
					@out.Close();
				}
				catch (System.IO.IOException err) {
					// Ignore a close error, rollbackPack is also important.
				}
				@out = null;
			}
			if (rollback && packDsc != null) {
				try {
					objdb.RollbackPack(Collections.SingletonList<DfsPackDescription>(packDsc));
				}
				finally {
					packDsc = null;
				}
			}
		}
	}

	/// <summary>Get description of the imported pack, if one was made.</summary>
	/// <value>description of the imported pack, if one was made.</value>
	public virtual DfsPackDescription PackDescription => packDsc;

	protected internal override void OnPackHeader(long objectCount) {
		if (objectCount == 0) {
			isEmptyPack = true;
			currBuf = new byte[256];
			return;
		}
		packDsc = objdb.NewPack(DfsObjDatabase.PackSource.Receive);
		@out = objdb.WriteFile(packDsc, PackExt.Pack);
		packKey = packDsc.GetStreamKey(PackExt.Pack);
		int size = @out.BlockSize();
		if (size <= 0) {
			size = blockCache.BlockSize;
		}
		else if (size < blockCache.BlockSize) {
			size = (blockCache.BlockSize / size) * size;
		}
		blockSize = size;
		currBuf = new byte[blockSize];
	}

	protected internal override void OnBeginWholeObject(long streamPosition, int type, long inflatedSize) {
		crc.Reset();
	}

	protected internal override void OnEndWholeObject(PackedObjectInfo info) {
		info.CRC = (int)crc.GetValue();
	}

	protected internal override void OnBeginOfsDelta(long streamPosition, long baseStreamPosition, long inflatedSize) {
		crc.Reset();
	}

	protected internal override void OnBeginRefDelta(long streamPosition, AnyObjectId baseId, long inflatedSize) {
		crc.Reset();
	}

	protected internal override PackParser.UnresolvedDelta OnEndDelta() {
		PackParser.UnresolvedDelta delta = new PackParser.UnresolvedDelta();
		delta.CRC = (int)crc.GetValue();
		return delta;
	}

	protected internal override void OnInflatedObjectData(PackedObjectInfo obj, int typeCode, byte[] data) {
		// DfsPackParser ignores this event.
	}

	protected internal override void OnObjectHeader(PackParser.Source src, byte[] raw, int pos, int len) {
		crc.Update(raw, pos, len);
	}

	protected internal override void OnObjectData(PackParser.Source src, byte[] raw, int pos, int len) {
		crc.Update(raw, pos, len);
	}

	protected internal override void OnStoreStream(byte[] raw, int pos, int len) {
		Buffer(raw, pos, len);
		packDigest.Update(raw, pos, len);
	}

	private void Buffer(byte[] raw, int pos, int len) {
		while (0 < len) {
			int n = JavaMath.Min(len, currBuf.Length - currEnd);
			if (n == 0) {
				DfsBlock v = FlushBlock();
				currBuf = new byte[blockSize];
				currEnd = 0;
				currPos += v.Size();
				continue;
			}
			JavaSystem.Arraycopy(raw, pos, currBuf, currEnd, n);
			pos += n;
			len -= n;
			currEnd += n;
			packEnd += n;
		}
	}

	private DfsBlock FlushBlock() {
		if (isEmptyPack) {
			throw new System.IO.IOException(DfsText.Get().willNotStoreEmptyPack);
		}
		@out.Write(currBuf, 0, currEnd);
		byte[] buf;
		if (currEnd == currBuf.Length) {
			buf = currBuf;
		}
		else {
			buf = new byte[currEnd];
			JavaSystem.Arraycopy(currBuf, 0, buf, 0, currEnd);
		}
		DfsBlock v = new DfsBlock(packKey, currPos, buf);
		readBlock = v;
		blockCache.Put(v);
		return v;
	}

	protected internal override void OnPackFooter(byte[] hash) {
		// The base class will validate the original hash matches
		// what the stream has stored at the end. We are called
		// only if the hash was good. Save it in case there are no
		// missing bases to append.
		packHash = hash;
	}

	protected internal override PackParser.ObjectTypeAndSize SeekDatabase(PackedObjectInfo obj, PackParser.ObjectTypeAndSize info) {
		readPos = obj.Offset;
		crc.Reset();
		return ReadObjectHeader(info);
	}

	protected internal override PackParser.ObjectTypeAndSize SeekDatabase(PackParser.UnresolvedDelta delta, PackParser.ObjectTypeAndSize info) {
		readPos = delta.Offset;
		crc.Reset();
		return ReadObjectHeader(info);
	}

	protected internal override int ReadDatabase(byte[] dst, int pos, int cnt) {
		if (cnt == 0) {
			return 0;
		}
		if (currPos <= readPos) {
			// Requested read is still buffered. Copy direct from buffer.
			int p = (int)(readPos - currPos);
			int n = JavaMath.Min(cnt, currEnd - p);
			if (n == 0) {
				throw new System.IO.EndOfStreamException();
			}
			JavaSystem.Arraycopy(currBuf, p, dst, pos, n);
			readPos += n;
			return n;
		}
		if (readBlock == null || !readBlock.Contains(packKey, readPos)) {
			long start = ToBlockStart(readPos);
			readBlock = blockCache.Get<DfsBlock>(packKey, start);
			if (readBlock == null) {
				int size = (int)JavaMath.Min(blockSize, packEnd - start);
				byte[] buf = new byte[size];
				if (Read(start, buf, 0, size) != size) {
					throw new System.IO.EndOfStreamException();
				}
				readBlock = new DfsBlock(packKey, start, buf);
				blockCache.Put(readBlock);
			}
		}
		int n_1 = readBlock.Copy(readPos, dst, pos, cnt);
		readPos += n_1;
		return n_1;
	}

	private int Read(long pos, byte[] dst, int off, int len) {
		if (len == 0) {
			return 0;
		}
		int cnt = 0;
		while (0 < len) {
			int r = @out.Read(pos, ByteBuffer.Wrap(dst, off, len));
			if (r <= 0) {
				break;
			}
			pos += r;
			off += r;
			len -= r;
			cnt += r;
		}
		return cnt != 0 ? cnt : -1;
	}

	private long ToBlockStart(long pos) {
		return (pos / blockSize) * blockSize;
	}

	protected internal override bool CheckCRC(int oldCRC) {
		return oldCRC == (int)crc.GetValue();
	}

	protected internal override bool OnAppendBase(int typeCode, byte[] data, PackedObjectInfo info) {
		info.Offset = packEnd;
		byte[] buf = Buffer();
		int sz = data.Length;
		int len = 0;
		buf[len++] = (byte)((typeCode << 4) | (sz & 15));
		sz >>>= 4;
		while (sz > 0) {
			buf[len - 1] |= unchecked((byte)(0x80));
			buf[len++] = (byte)(sz & 0x7f);
			sz >>>= 7;
		}
		packDigest.Update(buf, 0, len);
		crc.Reset();
		crc.Update(buf, 0, len);
		Buffer(buf, 0, len);
		if (def == null) {
			def = new Deflater(Deflater.DEFAULT_COMPRESSION, false);
		}
		else {
			def.Reset();
		}
		def.SetInput(data);
		def.Finish();
		while (!def.Finished()) {
			len = def.Deflate(buf);
			packDigest.Update(buf, 0, len);
			crc.Update(buf, 0, len);
			Buffer(buf, 0, len);
		}
		info.CRC = (int)crc.GetValue();
		return true;
	}

	protected internal override void OnEndThinPack() {
		// Normally when a thin pack is closed the pack header gets
		// updated to reflect the actual object count. This is not going
		// to be possible on most DFS backends, so instead we allow
		// the header to have an incorrect count, but we do change the
		// trailing digest to be correct.
		packHash = packDigest.Digest();
	}

	private void WritePackIndex() {
		List<PackedObjectInfo> list = GetSortedObjectList(null);
		packIndex = objins.WritePackIndex(packDsc, packHash, list);
	}
}
