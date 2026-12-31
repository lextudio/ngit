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
using BlockSource = NGit.Internal.Storage.Io.BlockSource;
using CheckoutEntry = NGit.CheckoutEntry;
using Constants = NGit.Constants;
using InflaterCache = NGit.InflaterCache;
using JGitText = NGit.Internal.JGitText;
using LongList = NGit.Util.LongList;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using PersonIdent = NGit.PersonIdent;
using RawParseUtils = NGit.Util.RawParseUtils;
using Ref = NGit.Ref;
using ReflogEntry = NGit.ReflogEntry;
using SymbolicRef = NGit.SymbolicRef;

/// <summary>
/// Reads a single block for <see cref="ReftableReader"/>. Instances are tied to a
/// specific block in the file so are not reused for other blocks. Instances hold
/// an offset into the block.
/// </summary>
internal class BlockReader {
	private byte blockType;

	private long endPosition;

	private byte[] buf;

	private int bufLen;

	private int ptr;

	private int keysStart;

	private int keysEnd;

	private int restartCnt;

	private int restartTbl;

	private byte[] nameBuf = new byte[256];

	private int nameLen;

	private int valueType;

	internal virtual byte Type() {
		return blockType;
	}

	internal virtual long EndPosition() {
		return endPosition;
	}

	internal virtual bool Next() {
		return ptr < keysEnd;
	}

	internal virtual void ParseKey() {
		int pfx = ReadVarint32();
		valueType = ReadVarint32();
		int sfx = valueType >>> 3;
		if (pfx + sfx > nameBuf.Length) {
			int n = JavaMath.Max(pfx + sfx, nameBuf.Length * 2);
			nameBuf = Arrays.CopyOf(nameBuf, n);
		}
		JavaSystem.Arraycopy(buf, ptr, nameBuf, pfx, sfx);
		ptr += sfx;
		nameLen = pfx + sfx;
	}

	internal virtual string Name() {
		int len = nameLen;
		if (blockType == ReftableConstants.LOG_BLOCK_TYPE) {
			len -= 9;
		}
		return RawParseUtils.Decode(StandardCharsets.UTF_8, nameBuf, 0, len);
	}

	// Matches the key against a name or a prefix. For reflogs, only the
	// refname is matched, and the updateIndex suffix is ignored.
	internal virtual bool Match(byte[] match, bool matchIsPrefix) {
		int len = nameLen;
		if (blockType == ReftableConstants.LOG_BLOCK_TYPE) {
			len -= 9;
		}
		if (matchIsPrefix) {
			return len >= match.Length && BlockWriter.Compare(match, 0, match.Length, nameBuf, 0, match.Length) == 0;
		}
		return BlockWriter.Compare(match, 0, match.Length, nameBuf, 0, len) == 0;
	}

	internal virtual long ReadPositionFromIndex() {
		if (blockType != ReftableConstants.INDEX_BLOCK_TYPE) {
			throw InvalidBlock();
		}
		ReadVarint32();
		// skip prefix length
		int n = ReadVarint32() >>> 3;
		ptr += n;
		// skip name
		return ReadVarint64();
	}

	internal virtual long ReadUpdateIndexDelta() {
		return ReadVarint64();
	}

	internal virtual Ref ReadRef(long minUpdateIndex) {
		long updateIndex = minUpdateIndex + ReadUpdateIndexDelta();
		string name = RawParseUtils.Decode(StandardCharsets.UTF_8, nameBuf, 0, nameLen);
		switch (valueType & ReftableConstants.VALUE_TYPE_MASK) {
		case ReftableConstants.VALUE_NONE:
			// delete
			return NewRef(name, updateIndex);
		case ReftableConstants.VALUE_1ID:
			return new ObjectIdRef.PeeledNonTag(Ref.Storage.PACKED, name, ReadValueId(), updateIndex);
		case ReftableConstants.VALUE_2ID:
			{
				// annotated tag
				ObjectId id1 = ReadValueId();
				ObjectId id2 = ReadValueId();
				return new ObjectIdRef.PeeledTag(Ref.Storage.PACKED, name, id1, id2, updateIndex);
			}
		case ReftableConstants.VALUE_SYMREF:
			{
				string val = ReadValueString();
				return new SymbolicRef(name, NewRef(val, updateIndex), updateIndex);
			}
		default:
			throw InvalidBlock();
		}
	}

	internal virtual LongList ReadBlockPositionList() {
		int n = valueType & ReftableConstants.VALUE_TYPE_MASK;
		if (n == 0) {
			n = ReadVarint32();
			if (n == 0) {
				return null;
			}
		}
		LongList b = new LongList(n);
		b.Add(ReadVarint64());
		for (int j = 1; j < n; j++) {
			long prior = b.Get(j - 1);
			b.Add(prior + ReadVarint64());
		}
		return b;
	}

	internal virtual long ReadLogUpdateIndex() {
		return ReftableConstants.ReverseUpdateIndex(NB.DecodeUInt64(nameBuf, nameLen - 8));
	}

	internal sealed class ReflogEntry_1 : ReflogEntry {
		internal ReflogEntry_1(BlockReader outer_, ObjectId val_oldId, ObjectId val_newId, PersonIdent val_who, string val_msg) {
			this.outer_ = outer_;
			this.val_oldId = val_oldId;
			this.val_newId = val_newId;
			this.val_who = val_who;
			this.val_msg = val_msg;
		}

		public ObjectId OldId => val_oldId;

		public ObjectId NewId => val_newId;

		public PersonIdent Who => val_who;

		public string Comment => val_msg;

		public CheckoutEntry ParseCheckout() {
			return null;
		}

		internal readonly ObjectId val_oldId;

		internal readonly ObjectId val_newId;

		internal readonly PersonIdent val_who;

		internal readonly string val_msg;

		internal readonly BlockReader outer_;
	}

	internal virtual ReflogEntry ReadLogEntry() {
		if ((valueType & ReftableConstants.VALUE_TYPE_MASK) == ReftableConstants.LOG_NONE) {
			return null;
		}
		ObjectId oldId = ReadValueId();
		ObjectId newId = ReadValueId();
		PersonIdent who = ReadPersonIdent();
		string msg = ReadValueString();
		return new ReflogEntry_1(this, oldId, newId, who, msg);
	}

	private ObjectId ReadValueId() {
		ObjectId id = ObjectId.FromRaw(buf, ptr);
		ptr += Constants.OBJECT_ID_LENGTH;
		return id;
	}

	private string ReadValueString() {
		int len = ReadVarint32();
		int end = ptr + len;
		string s = RawParseUtils.Decode(StandardCharsets.UTF_8, buf, ptr, end);
		ptr = end;
		return s;
	}

	private PersonIdent ReadPersonIdent() {
		string name = ReadValueString();
		string email = ReadValueString();
		long epochSeconds = ReadVarint64();
		ZoneOffset tz = ZoneOffset.OfTotalSeconds(ReadInt16() * 60);
		return new PersonIdent(name, email, Instant.OfEpochSecond(epochSeconds), tz);
	}

	internal virtual void ReadBlock(BlockSource src, long pos, int fileBlockSize) {
		ReadBlockIntoBuf(src, pos, fileBlockSize);
		ParseBlockStart(src, pos, fileBlockSize);
	}

	private void ReadBlockIntoBuf(BlockSource src, long pos, int size) {
		ByteBuffer b = src.Read(pos, size);
		bufLen = b.Position();
		if (bufLen <= 0) {
			throw InvalidBlock();
		}
		if (b.HasArray() && b.ArrayOffset() == 0) {
			buf = b.Array();
		}
		else {
			buf = new byte[bufLen];
			b.Flip();
			b.Get(buf);
		}
		endPosition = pos + bufLen;
	}

	private void ParseBlockStart(BlockSource src, long pos, int fileBlockSize) {
		ptr = 0;
		if (pos == 0) {
			if (bufLen == ReftableConstants.FILE_HEADER_LEN) {
				SetupEmptyFileBlock();
				return;
			}
			ptr += ReftableConstants.FILE_HEADER_LEN;
			// first block begins with file header
		}
		int typeAndSize = NB.DecodeInt32(buf, ptr);
		ptr += 4;
		blockType = (byte)(typeAndSize >>> 24);
		int blockLen = DecodeBlockLen(typeAndSize);
		if (blockType == ReftableConstants.LOG_BLOCK_TYPE) {
			// Log blocks must be inflated after the header.
			long deflatedSize = InflateBuf(src, pos, blockLen, fileBlockSize);
			endPosition = pos + 4 + deflatedSize;
		}
		else if (bufLen < blockLen) {
			ReadBlockIntoBuf(src, pos, blockLen);
		}
		else if (bufLen > blockLen) {
			bufLen = blockLen;
		}
		if (blockType != ReftableConstants.FILE_BLOCK_TYPE) {
			restartCnt = NB.DecodeUInt16(buf, bufLen - 2);
			restartTbl = bufLen - (restartCnt * 3 + 2);
			keysStart = ptr;
			keysEnd = restartTbl;
		}
		else {
			keysStart = ptr;
			keysEnd = ptr;
		}
	}

	internal static int DecodeBlockLen(int typeAndSize) {
		return typeAndSize & 0xffffff;
	}

	private long InflateBuf(BlockSource src, long pos, int blockLen, int fileBlockSize) {
		byte[] dst = new byte[blockLen];
		JavaSystem.Arraycopy(buf, 0, dst, 0, 4);
		long deflatedSize = 0;
		Inflater inf = InflaterCache.Get();
		try {
			inf.SetInput(buf, ptr, bufLen - ptr);
			for (int o = 4; ; ) {
				int n = inf.Inflate(dst, o, dst.Length - o);
				o += n;
				if (inf.Finished()) {
					deflatedSize = inf.GetBytesRead();
					break;
				}
				else if (n <= 0 && inf.NeedsInput()) {
					long p = pos + 4 + inf.GetBytesRead();
					ReadBlockIntoBuf(src, p, fileBlockSize);
					inf.SetInput(buf, 0, bufLen);
				}
				else if (n <= 0) {
					throw InvalidBlock();
				}
			}
		}
		catch (DataFormatException e) {
			throw InvalidBlock(e);
		}
		finally {
			InflaterCache.Release(inf);
		}
		buf = dst;
		bufLen = dst.Length;
		return deflatedSize;
	}

	private void SetupEmptyFileBlock() {
		// An empty reftable has only the file header in first block.
		blockType = ReftableConstants.FILE_BLOCK_TYPE;
		ptr = ReftableConstants.FILE_HEADER_LEN;
		restartCnt = 0;
		restartTbl = bufLen;
		keysStart = bufLen;
		keysEnd = bufLen;
	}

	internal virtual void VerifyIndex() {
		if (blockType != ReftableConstants.INDEX_BLOCK_TYPE) {
			throw InvalidBlock();
		}
	}

	/// <summary>Finds a key in the block and positions the current pointer on its record.</summary>
	/// <param name="key">key to find.</param>
	/// <returns>
	/// <c>&lt;0</c> if the key occurs before the start of this block;
	///         <c>0</c> if the block is positioned on the key; <c>&gt;0</c> if
	///         the key occurs after the last key of this block.
	/// </returns>
	/// <remarks>
	/// <para>
	/// As a side-effect this method arranges for the current pointer to be near
	/// or exactly on <c>key</c>, allowing other methods to access data from
	/// that current record:
	/// </para><list type="bullet">
	/// <item><description><c>name()</c>
	/// </description></item><item><description><c>match(byte[], boolean)</c>
	/// </description></item><item><description><c>readRef(long)</c>
	/// </description></item><item><description><c>readLogUpdateIndex()</c>
	/// </description></item><item><description><c>readLogEntry()</c>
	/// </description></item><item><description><c>readBlockPositionList()</c>
	/// </description></item></list>
	/// </remarks>
	internal virtual int SeekKey(byte[] key) {
		int low = 0;
		int end = restartCnt;
		for (; ; ) {
			int mid = (low + end) >>> 1;
			int p = NB.DecodeUInt24(buf, restartTbl + mid * 3);
			ptr = p + 1;
			// skip 0 prefix length
			int n = ReadVarint32() >>> 3;
			int cmp = BlockWriter.Compare(key, 0, key.Length, buf, ptr, n);
			if (cmp < 0) {
				end = mid;
			}
			else if (cmp == 0) {
				ptr = p;
				return 0;
			}
			else {
				low = mid + 1;
			}
			if (low >= end) {
				return ScanToKey(key, p, low, cmp);
			}
		}
	}

	/// <summary>Performs the linear search step within a restart interval.</summary>
	/// <param name="key">key the caller wants to find.</param>
	/// <param name="rPtr">current record pointer from restart table binary search.</param>
	/// <param name="rIdx">current restart table index.</param>
	/// <param name="rCmp">result of compare from restart table binary search.</param>
	/// <returns>
	/// <c>&lt;0</c> if the key occurs before the start of this block;
	///         <c>0</c> if the block is positioned on the key; <c>&gt;0</c> if
	///         the key occurs after the last key of this block.
	/// </returns>
	/// <remarks>
	/// Starts at a restart position whose key sorts before (or equal to)
	/// <c>key</c> and walks sequentially through the following prefix
	/// compressed records to find <c>key</c>.
	/// </remarks>
	private int ScanToKey(byte[] key, int rPtr, int rIdx, int rCmp) {
		if (rCmp < 0) {
			if (rIdx == 0) {
				ptr = keysStart;
				return -1;
			}
			ptr = NB.DecodeUInt24(buf, restartTbl + (rIdx - 1) * 3);
		}
		else {
			ptr = rPtr;
		}
		int cmp;
		do {
			int savePtr = ptr;
			ParseKey();
			cmp = BlockWriter.Compare(key, 0, key.Length, nameBuf, 0, nameLen);
			if (cmp <= 0) {
				// cmp < 0, name should be in this block, but is not.
				// cmp = 0, block is positioned at name.
				ptr = savePtr;
				return cmp < 0 && savePtr == keysStart ? -1 : 0;
			}
			SkipValue();
		} while (ptr < keysEnd);
		return cmp;
	}

	internal virtual void SkipValue() {
		switch (blockType) {
		case ReftableConstants.REF_BLOCK_TYPE:
			ReadVarint64();
			// update_index_delta
			switch (valueType & ReftableConstants.VALUE_TYPE_MASK) {
			case ReftableConstants.VALUE_NONE:
				return;
			case ReftableConstants.VALUE_1ID:
				ptr += Constants.OBJECT_ID_LENGTH;
				return;
			case ReftableConstants.VALUE_2ID:
				ptr += 2 * Constants.OBJECT_ID_LENGTH;
				return;
			case ReftableConstants.VALUE_SYMREF:
				SkipString();
				return;
			}
			break;
		case ReftableConstants.OBJ_BLOCK_TYPE:
			{
				int n = valueType & ReftableConstants.VALUE_TYPE_MASK;
				if (n == 0) {
					n = ReadVarint32();
				}
				while (n-- > 0) {
					ReadVarint32();
				}
				return;
			}
		case ReftableConstants.INDEX_BLOCK_TYPE:
			ReadVarint32();
			return;
		case ReftableConstants.LOG_BLOCK_TYPE:
			if ((valueType & ReftableConstants.VALUE_TYPE_MASK) == ReftableConstants.LOG_NONE) {
				return;
			}
			else if ((valueType & ReftableConstants.VALUE_TYPE_MASK) == ReftableConstants.LOG_DATA) {
				ptr += 2 * Constants.OBJECT_ID_LENGTH;
				// oldId, newId
				SkipString();
				// name
				SkipString();
				// email
				ReadVarint64();
				// time
				ptr += 2;
				// tz
				SkipString();
				// msg
				return;
			}
			break;
		}
		throw new System.InvalidOperationException();
	}

	private void SkipString() {
		int n = ReadVarint32();
		// string length
		ptr += n;
	}

	private short ReadInt16() {
		short result = (short)NB.DecodeUInt16(buf, ptr);
		ptr += 2;
		return result;
	}

	private int ReadVarint32() {
		byte c = buf[ptr++];
		int val = c & 0x7f;
		while ((c & 0x80) != 0) {
			c = buf[ptr++];
			val++;
			val <<= 7;
			val |= (c & 0x7f);
		}
		return val;
	}

	private long ReadVarint64() {
		byte c = buf[ptr++];
		long val = c & 0x7f;
		while ((c & 0x80) != 0) {
			c = buf[ptr++];
			val++;
			val <<= 7;
			val |= (c & 0x7f);
		}
		return val;
	}

	private static Ref NewRef(string name, long updateIndex) {
		return new ObjectIdRef.Unpeeled(Ref.Storage.NEW, name, null, updateIndex);
	}

	private static System.IO.IOException InvalidBlock() {
		return InvalidBlock(null);
	}

	private static System.IO.IOException InvalidBlock(System.Exception cause) {
		return new System.IO.IOException(JGitText.Get().invalidReftableBlock, cause);
	}
}
