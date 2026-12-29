/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Reftable;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using BlockSource = NGit.Internal.Storage.Io.BlockSource;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using LongList = NGit.Util.LongList;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;
using Ref = NGit.Ref;
using ReflogEntry = NGit.ReflogEntry;

/*
 * Reads a reftable formatted file.
 * <p>
 * {@code ReftableReader} is not thread-safe. Concurrent readers need their own
 * instance to read from the same file.
 */
public class ReftableReader : Reftable, AutoCloseable {
	private readonly BlockSource src;

	private int blockSize = -1;

	private long minUpdateIndex;

	private long maxUpdateIndex;

	private long refEnd;

	private long objPosition;

	private long objEnd;

	private long logPosition;

	private long logEnd;

	private int objIdLen;

	private long refIndexPosition = -1;

	private long objIndexPosition = -1;

	private long logIndexPosition = -1;

	private BlockReader refIndex;

	private BlockReader objIndex;

	private BlockReader logIndex;

	private global::NGit.Util.LongMap<BlockReader> indexCache;

	/*
	 * Initialize a new reftable reader.
	 *
	 * @param src
	 *            the file content to read.
	 */
	public ReftableReader(BlockSource src) {
		this.src = src;
	}

	/*
	 * Get the block size in bytes chosen for this file by the writer.
	 *
	 * @return the block size in bytes chosen for this file by the writer. Most
	 *         reads from the
	 *         {@link org.eclipse.jgit.internal.storage.io.BlockSource} will be
	 *         aligned to the block size.
	 * @throws java.io.IOException
	 *             file cannot be read.
	 */
	public virtual int BlockSize() {
		if (blockSize == -1) {
			ReadFileHeader();
		}
		return blockSize;
	}

	public override bool HasObjectMap() {
		if (objIndexPosition == -1) {
			ReadFileFooter();
		}
		// We have the map, we have no refs, or the table is small.
		return (objPosition > 0 || refEnd == 24 || refIndexPosition == 0);
	}

	/*
	 * {@inheritDoc}
	 */
	public override long MinUpdateIndex() {
		if (blockSize == -1) {
			ReadFileHeader();
		}
		return minUpdateIndex;
	}

	/*
	 * {@inheritDoc}
	 */
	public override long MaxUpdateIndex() {
		if (blockSize == -1) {
			ReadFileHeader();
		}
		return maxUpdateIndex;
	}

	public override RefCursor AllRefs() {
		if (blockSize == -1) {
			ReadFileHeader();
		}
		if (refEnd == 0) {
			ReadFileFooter();
		}
		src.AdviseSequentialRead(0, refEnd);
		ReftableReader.RefCursorImpl i = new ReftableReader.RefCursorImpl(this, refEnd, null, false);
		i.block = ReadBlock(0, refEnd);
		return i;
	}

	public override RefCursor SeekRef(string refName) {
		InitRefIndex();
		byte[] key = refName.GetBytes(StandardCharsets.UTF_8);
		ReftableReader.RefCursorImpl i = new ReftableReader.RefCursorImpl(this, refEnd, key, false);
		i.block = Seek(ReftableConstants.REF_BLOCK_TYPE, key, refIndex, 0, refEnd);
		return i;
	}

	public override RefCursor SeekRefsWithPrefix(string prefix) {
		InitRefIndex();
		byte[] key = prefix.GetBytes(StandardCharsets.UTF_8);
		ReftableReader.RefCursorImpl i = new ReftableReader.RefCursorImpl(this, refEnd, key, true);
		i.block = Seek(ReftableConstants.REF_BLOCK_TYPE, key, refIndex, 0, refEnd);
		return i;
	}

	public override RefCursor ByObjectId(AnyObjectId id) {
		InitObjIndex();
		ReftableReader.ObjCursorImpl i = new ReftableReader.ObjCursorImpl(this, refEnd, id);
		if (objIndex != null) {
			i.InitSeek();
		}
		else {
			i.InitScan();
		}
		return i;
	}

	public override LogCursor AllLogs() {
		InitLogIndex();
		if (logPosition > 0) {
			src.AdviseSequentialRead(logPosition, logEnd);
			ReftableReader.LogCursorImpl i = new ReftableReader.LogCursorImpl(this, logEnd, null);
			i.block = ReadBlock(logPosition, logEnd);
			return i;
		}
		return new EmptyLogCursor();
	}

	public override LogCursor SeekLog(string refName, long updateIndex) {
		InitLogIndex();
		if (logPosition > 0) {
			byte[] key = BlockWriter.LogEntry.Key(refName, updateIndex);
			byte[] match = refName.GetBytes(StandardCharsets.UTF_8);
			ReftableReader.LogCursorImpl i = new ReftableReader.LogCursorImpl(this, logEnd, match);
			i.block = Seek(ReftableConstants.LOG_BLOCK_TYPE, key, logIndex, logPosition, logEnd);
			return i;
		}
		return new EmptyLogCursor();
	}

	private BlockReader Seek(byte blockType, byte[] key, BlockReader idx, long startPos, long endPos) {
		if (idx != null) {
			// Walk through a possibly multi-level index to a leaf block.
			BlockReader block = idx;
			do {
				if (block.SeekKey(key) > 0) {
					return null;
				}
				long pos = block.ReadPositionFromIndex();
				block = ReadBlock(pos, endPos);
			} while (block.Type() == ReftableConstants.INDEX_BLOCK_TYPE);
			block.SeekKey(key);
			return block;
		}
		if (blockType == ReftableConstants.LOG_BLOCK_TYPE) {
			// No index. Log blocks are irregularly sized, so we can't do binary
			// search between blocks. Scan over blocks instead.
			BlockReader block = ReadBlock(startPos, endPos);
			for (; ; ) {
				if (block == null || block.Type() != ReftableConstants.LOG_BLOCK_TYPE) {
					return null;
				}
				int result = block.SeekKey(key);
				if (result <= 0) {
					// == 0 : we found the key.
					// < 0 : the key is before this block. Either the ref name is there
					// but only at a newer updateIndex, or it is absent. We leave it to
					// logcursor to distinguish between both cases.
					return block;
				}
				long pos = block.EndPosition();
				if (pos >= endPos) {
					return null;
				}
				block = ReadBlock(pos, endPos);
			}
		}
		return BinarySearch(blockType, key, startPos, endPos);
	}

	private BlockReader BinarySearch(byte blockType, byte[] key, long startPos, long endPos) {
		if (blockSize == 0) {
			BlockReader b = ReadBlock(startPos, endPos);
			if (blockType != b.Type()) {
				return null;
			}
			b.SeekKey(key);
			return b;
		}
		int low = (int)(startPos / blockSize);
		int end = BlocksIn(startPos, endPos);
		BlockReader block = null;
		do {
			int mid = (low + end) >>> 1;
			block = ReadBlock(((long)mid) * blockSize, endPos);
			if (blockType != block.Type()) {
				return null;
			}
			int cmp = block.SeekKey(key);
			if (cmp < 0) {
				end = mid;
			}
			else if (cmp == 0) {
				break;
			}
			else {
				low = mid + 1;
			}
		} while (low < end);
		return block;
	}

	private void ReadFileHeader() {
		ReadHeaderOrFooter(0, ReftableConstants.FILE_HEADER_LEN);
	}

	private void ReadFileFooter() {
		int ftrLen = ReftableConstants.FILE_FOOTER_LEN;
		byte[] ftr = ReadHeaderOrFooter(src.Size() - ftrLen, ftrLen);
		CRC32 crc = new CRC32();
		crc.Update(ftr, 0, ftrLen - 4);
		if (crc.GetValue() != NB.DecodeUInt32(ftr, ftrLen - 4)) {
			throw new System.IO.IOException(JGitText.Get().invalidReftableCRC);
		}
		refIndexPosition = NB.DecodeInt64(ftr, 24);
		long p = NB.DecodeInt64(ftr, 32);
		objPosition = p >>> 5;
		objIdLen = (int)(p & 0x1f);
		objIndexPosition = NB.DecodeInt64(ftr, 40);
		logPosition = NB.DecodeInt64(ftr, 48);
		logIndexPosition = NB.DecodeInt64(ftr, 56);
		if (refIndexPosition > 0) {
			refEnd = refIndexPosition;
		}
		else if (objPosition > 0) {
			refEnd = objPosition;
		}
		else if (logPosition > 0) {
			refEnd = logPosition;
		}
		else {
			refEnd = src.Size() - ftrLen;
		}
		if (objPosition > 0) {
			if (objIndexPosition > 0) {
				objEnd = objIndexPosition;
			}
			else if (logPosition > 0) {
				objEnd = logPosition;
			}
			else {
				objEnd = src.Size() - ftrLen;
			}
		}
		if (logPosition > 0) {
			if (logIndexPosition > 0) {
				logEnd = logIndexPosition;
			}
			else {
				logEnd = src.Size() - ftrLen;
			}
		}
	}

	private byte[] ReadHeaderOrFooter(long pos, int len) {
		ByteBuffer buf = src.Read(pos, len);
		if (buf.Position() != len) {
			throw new System.IO.IOException(JGitText.Get().shortReadOfBlock);
		}
		byte[] tmp = new byte[len];
		buf.Flip();
		buf.Get(tmp);
		if (!ReftableConstants.IsFileHeaderMagic(tmp, 0, len)) {
			throw new System.IO.IOException(JGitText.Get().invalidReftableFile);
		}
		int v = NB.DecodeInt32(tmp, 4);
		int version = v >>> 24;
		if ((sbyte)ReftableConstants.VERSION_1 != version) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unsupportedReftableVersion, Integer.ValueOf(version)));
		}
		if (blockSize == -1) {
			blockSize = v & 0xffffff;
		}
		minUpdateIndex = NB.DecodeInt64(tmp, 8);
		maxUpdateIndex = NB.DecodeInt64(tmp, 16);
		return tmp;
	}

	private void InitRefIndex() {
		if (refIndexPosition < 0) {
			ReadFileFooter();
		}
		if (refIndex == null && refIndexPosition > 0) {
			refIndex = ReadIndex(refIndexPosition);
		}
	}

	private void InitObjIndex() {
		if (objIndexPosition < 0) {
			ReadFileFooter();
		}
		if (objIndex == null && objIndexPosition > 0) {
			objIndex = ReadIndex(objIndexPosition);
		}
	}

	private void InitLogIndex() {
		if (logIndexPosition < 0) {
			ReadFileFooter();
		}
		if (logIndex == null && logIndexPosition > 0) {
			logIndex = ReadIndex(logIndexPosition);
		}
	}

	private BlockReader ReadIndex(long pos) {
		int sz = ReadBlockLen(pos);
		BlockReader i = new BlockReader();
		i.ReadBlock(src, pos, sz);
		i.VerifyIndex();
		return i;
	}

	private int ReadBlockLen(long pos) {
		int sz = pos == 0 ? ReftableConstants.FILE_HEADER_LEN + 4 : 4;
		ByteBuffer tmp = src.Read(pos, sz);
		if (tmp.Position() < sz) {
			throw new System.IO.IOException(JGitText.Get().invalidReftableFile);
		}
		byte[] buf;
		if (tmp.HasArray() && tmp.ArrayOffset() == 0) {
			buf = tmp.Array();
		}
		else {
			buf = new byte[sz];
			tmp.Flip();
			tmp.Get(buf);
		}
		if (pos == 0 && buf[ReftableConstants.FILE_HEADER_LEN] == ReftableConstants.FILE_BLOCK_TYPE) {
			return ReftableConstants.FILE_HEADER_LEN;
		}
		int p = pos == 0 ? ReftableConstants.FILE_HEADER_LEN : 0;
		return BlockReader.DecodeBlockLen(NB.DecodeInt32(buf, p));
	}

	private BlockReader ReadBlock(long pos, long end) {
		if (indexCache != null) {
			BlockReader b = indexCache.Get(pos);
			if (b != null) {
				return b;
			}
		}
		int sz = blockSize;
		if (sz == 0) {
			sz = ReadBlockLen(pos);
		}
		else if (pos + sz > end) {
			sz = (int)(end - pos);
			// last block may omit padding.
		}
		BlockReader b_1 = new BlockReader();
		b_1.ReadBlock(src, pos, sz);
		if (b_1.Type() == ReftableConstants.INDEX_BLOCK_TYPE) {
			if (indexCache == null) {
				indexCache = new global::NGit.Util.LongMap<BlockReader>();
			}
			indexCache.Put(pos, b_1);
		}
		return b_1;
	}

	private int BlocksIn(long pos, long end) {
		int blocks = (int)((end - pos) / blockSize);
		return end % blockSize == 0 ? blocks : (blocks + 1);
	}

	/*
	 * Get size of the reftable, in bytes.
	 *
	 * @return size of the reftable, in bytes.
	 * @throws java.io.IOException
	 *             size cannot be obtained.
	 */
	public virtual long Size() {
		return src.Size();
	}

	public virtual void Close() {
		src.Close();
	}

	internal class RefCursorImpl : RefCursor {
		internal readonly long scanEnd;

		internal readonly byte[] match;

		internal readonly bool prefix;

		internal Ref @ref;

		internal BlockReader block;

		internal RefCursorImpl(ReftableReader outer_, long scanEnd, byte[] match, bool prefix) {
			this.outer_ = outer_;
			this.scanEnd = scanEnd;
			this.match = match;
			this.prefix = prefix;
		}

		public override bool Next() {
			for (; ; ) {
				if (block == null || block.Type() != ReftableConstants.REF_BLOCK_TYPE) {
					return false;
				}
				else if (!block.Next()) {
					long pos = block.EndPosition();
					if (pos >= scanEnd) {
						return false;
					}
					block = outer_.ReadBlock(pos, scanEnd);
					continue;
				}
				block.ParseKey();
				if (match != null && !block.Match(match, prefix)) {
					block.SkipValue();
					return false;
				}
				@ref = block.ReadRef(outer_.minUpdateIndex);
				if (!outer_.includeDeletes && WasDeleted()) {
					continue;
				}
				return true;
			}
		}

		public override void SeekPastPrefix(string prefixName) {
			outer_.InitRefIndex();
			byte[] key = prefixName.GetBytes(StandardCharsets.UTF_8);
			ByteBuffer byteBuffer = ByteBuffer.Allocate(key.Length + 1);
			byteBuffer.Put(key);
			// Add the representation of the last byte lexicographically. Based on how UTF_8
			// representation works, this byte will be bigger lexicographically than any
			// UTF_8 character when translated into bytes, since 0xFF can never be a part of
			// a UTF_8 string.
			byteBuffer.Put(unchecked((byte)(0xFF)));
			block = outer_.Seek(ReftableConstants.REF_BLOCK_TYPE, byteBuffer.Array(), outer_.refIndex, 0, outer_.refEnd);
		}

		public override Ref GetRef() {
			return @ref;
		}

		public override void Close() {
			// Do nothing.
		}

		internal readonly ReftableReader outer_;
	}

	internal class LogCursorImpl : LogCursor {
		internal readonly long scanEnd;

		internal readonly byte[] match;

		internal string refName;

		internal long updateIndex;

		internal ReflogEntry entry;

		internal BlockReader block;

		/*
		 * Scans logs from this table until scanEnd position.
		 *
		 * @param scanEnd
		 *            end of the log data in the reftable.
		 * @param match
		 *            if non-null, limits the scan to precisely that refname.
		 */
		internal LogCursorImpl(ReftableReader outer_, long scanEnd, byte[] match) {
			this.outer_ = outer_;
			this.scanEnd = scanEnd;
			this.match = match;
		}

		public override bool Next() {
			for (; ; ) {
				if (block == null || block.Type() != ReftableConstants.LOG_BLOCK_TYPE) {
					return false;
				}
				else if (!block.Next()) {
					long pos = block.EndPosition();
					if (pos >= scanEnd) {
						return false;
					}
					block = outer_.ReadBlock(pos, scanEnd);
					continue;
				}
				block.ParseKey();
				if (match != null && !block.Match(match, false)) {
					block.SkipValue();
					return false;
				}
				refName = block.Name();
				updateIndex = block.ReadLogUpdateIndex();
				entry = block.ReadLogEntry();
				if (entry == null && !outer_.includeDeletes) {
					continue;
				}
				return true;
			}
		}

		public override string GetRefName() {
			return refName;
		}

		public override long GetUpdateIndex() {
			return updateIndex;
		}

		public override ReflogEntry GetReflogEntry() {
			return entry;
		}

		public override void Close() {
			// Do nothing.
		}

		internal readonly ReftableReader outer_;
	}

	internal static readonly LongList EMPTY_LONG_LIST = new LongList(0);

	internal class ObjCursorImpl : RefCursor {
		internal readonly long scanEnd;

		internal readonly ObjectId match;

		internal Ref @ref;

		internal int listIdx;

		internal LongList blockPos;

		internal BlockReader block;

		internal ObjCursorImpl(ReftableReader outer_, long scanEnd, AnyObjectId id) {
			this.outer_ = outer_;
			this.scanEnd = scanEnd;
			this.match = id.Copy();
		}

		internal virtual void InitSeek() {
			byte[] rawId = new byte[Constants.OBJECT_ID_LENGTH];
			match.CopyRawTo(rawId, 0);
			byte[] key = Arrays.CopyOf(rawId, outer_.objIdLen);
			BlockReader b = outer_.objIndex;
			do {
				if (b.SeekKey(key) > 0) {
					blockPos = EMPTY_LONG_LIST;
					return;
				}
				long pos = b.ReadPositionFromIndex();
				b = outer_.ReadBlock(pos, outer_.objEnd);
			} while (b.Type() == ReftableConstants.INDEX_BLOCK_TYPE);
			b.SeekKey(key);
			while (b.Next()) {
				b.ParseKey();
				if (b.Match(key, false)) {
					blockPos = b.ReadBlockPositionList();
					if (blockPos == null) {
						InitScan();
						return;
					}
					break;
				}
				b.SkipValue();
			}
			if (blockPos == null) {
				blockPos = EMPTY_LONG_LIST;
			}
			if (blockPos.Size() > 0) {
				long pos = blockPos.Get(listIdx++);
				block = outer_.ReadBlock(pos, scanEnd);
			}
		}

		internal virtual void InitScan() {
			block = outer_.ReadBlock(0, scanEnd);
		}

		public override bool Next() {
			for (; ; ) {
				if (block == null || block.Type() != ReftableConstants.REF_BLOCK_TYPE) {
					return false;
				}
				else if (!block.Next()) {
					long pos;
					if (blockPos != null) {
						if (listIdx >= blockPos.Size()) {
							return false;
						}
						pos = blockPos.Get(listIdx++);
					}
					else {
						pos = block.EndPosition();
					}
					if (pos >= scanEnd) {
						return false;
					}
					block = outer_.ReadBlock(pos, scanEnd);
					continue;
				}
				block.ParseKey();
				@ref = block.ReadRef(outer_.minUpdateIndex);
				ObjectId id = @ref.GetObjectId();
				if (id != null && match.Equals(id) && (outer_.includeDeletes || !WasDeleted())) {
					return true;
				}
			}
		}

		/*
		 * The implementation here would not be efficient complexity-wise since it
		 * expected that there are a small number of refs that match the same object id.
		 * In such case it's better to not even use this method (as the caller might
		 * expect it to be efficient).
		 */
		public override void SeekPastPrefix(string prefixName) {
			throw new System.NotSupportedException();
		}

		public override Ref GetRef() {
			return @ref;
		}

		public override void Close() {
			// Do nothing.
		}

		internal readonly ReftableReader outer_;
	}
}
