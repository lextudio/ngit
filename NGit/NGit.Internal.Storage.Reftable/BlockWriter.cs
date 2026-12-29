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
using Constants = NGit.Constants;
using IntList = NGit.Util.IntList;
using JGitText = NGit.Internal.JGitText;
using LongList = NGit.Util.LongList;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;
using PersonIdent = NGit.PersonIdent;
using Ref = NGit.Ref;

/* Formats and writes blocks for {@link ReftableWriter}. */
internal class BlockWriter {
	private readonly byte blockType;

	private readonly byte keyType;

	private readonly List<BlockWriter.Entry> entries;

	private readonly int blockLimitBytes;

	private readonly int restartInterval;

	private int entriesSumBytes;

	private int restartCnt;

	internal BlockWriter(byte type, byte kt, int bs, int ri) {
		blockType = type;
		keyType = kt;
		blockLimitBytes = bs;
		restartInterval = ri;
		entries = new ArrayList<BlockWriter.Entry>(EstimateEntryCount(type, kt, bs));
	}

	private static int EstimateEntryCount(byte blockType, byte keyType, int blockLimitBytes) {
		double avgBytesPerEntry;
		switch (blockType) {
		case ReftableConstants.REF_BLOCK_TYPE:
		default:
			avgBytesPerEntry = 35.31;
			break;
		case ReftableConstants.OBJ_BLOCK_TYPE:
			avgBytesPerEntry = 4.19;
			break;
		case ReftableConstants.LOG_BLOCK_TYPE:
			avgBytesPerEntry = 101.14;
			break;
		case ReftableConstants.INDEX_BLOCK_TYPE:
			switch (keyType) {
			case ReftableConstants.REF_BLOCK_TYPE:
			case ReftableConstants.LOG_BLOCK_TYPE:
			default:
				avgBytesPerEntry = 27.44;
				break;
			case ReftableConstants.OBJ_BLOCK_TYPE:
				avgBytesPerEntry = 11.57;
				break;
			}
			break;
		}
		int cnt = (int)JavaMath.Ceil(blockLimitBytes / avgBytesPerEntry);
		return JavaMath.Min(cnt, 4096);
	}

	internal virtual byte BlockType() {
		return blockType;
	}

	internal virtual bool PadBetweenBlocks() {
		return PadBetweenBlocks(blockType) || (blockType == ReftableConstants.INDEX_BLOCK_TYPE && PadBetweenBlocks(keyType));
	}

	internal static bool PadBetweenBlocks(byte type) {
		return type == ReftableConstants.REF_BLOCK_TYPE || type == ReftableConstants.OBJ_BLOCK_TYPE;
	}

	internal virtual byte[] LastKey() {
		return entries.Get(entries.Size() - 1).key;
	}

	internal virtual int CurrentSize() {
		return ComputeBlockBytes(0, false);
	}

	internal virtual void MustAdd(BlockWriter.Entry entry) {
		if (!TryAdd(entry, true)) {
			// Insanely long names need a larger block size.
			throw BlockSizeTooSmall(entry);
		}
	}

	internal virtual bool TryAdd(BlockWriter.Entry entry) {
		if (entry is BlockWriter.ObjEntry && ComputeBlockBytes(entry.SizeBytes(), 1) > blockLimitBytes) {
			// If the ObjEntry has so many ref block pointers that its
			// encoding overflows any block, reconfigure it to tell readers to
			// instead scan all refs for this ObjectId. That significantly
			// shrinks the entry to a very small size, which may now fit into
			// this block.
			((BlockWriter.ObjEntry)entry).MarkScanRequired();
		}
		if (TryAdd(entry, true)) {
			return true;
		}
		else if (NextShouldBeRestart()) {
			// It was time for another restart, but the entry doesn't fit
			// with its complete key, as the block is nearly full. Try to
			// force it to fit with prefix compression rather than waste
			// the tail of the block with padding.
			return TryAdd(entry, false);
		}
		return false;
	}

	private bool TryAdd(BlockWriter.Entry entry, bool tryRestart) {
		byte[] key = entry.key;
		int prefixLen = 0;
		bool restart = tryRestart && NextShouldBeRestart();
		if (!restart) {
			BlockWriter.Entry priorEntry = entries.Get(entries.Size() - 1);
			byte[] prior = priorEntry.key;
			prefixLen = CommonPrefix(prior, prior.Length, key);
			if (prefixLen <= 5 && keyType == ReftableConstants.REF_BLOCK_TYPE) {
				// Force restart points at transitions between namespaces
				// such as "refs/heads/" to "refs/tags/".
				restart = true;
				prefixLen = 0;
			}
			else if (prefixLen == 0) {
				restart = true;
			}
		}
		entry.restart = restart;
		entry.prefixLen = prefixLen;
		int entryBytes = entry.SizeBytes();
		if (ComputeBlockBytes(entryBytes, restart) > blockLimitBytes) {
			return false;
		}
		entriesSumBytes += entryBytes;
		entries.Add(entry);
		if (restart) {
			restartCnt++;
		}
		return true;
	}

	private bool NextShouldBeRestart() {
		int cnt = entries.Size();
		return (cnt == 0 || ((cnt + 1) % restartInterval) == 0) && restartCnt < ReftableConstants.MAX_RESTARTS;
	}

	private int ComputeBlockBytes(int entryBytes, bool restart) {
		return ComputeBlockBytes(entriesSumBytes + entryBytes, restartCnt + (restart ? 1 : 0));
	}

	private static int ComputeBlockBytes(int entryBytes, int restartCnt) {
		return 4 + entryBytes + restartCnt * 3 + 2;
		// 2-byte restart_count
	}

	internal virtual void WriteTo(ReftableOutputStream os) {
		os.BeginBlock(blockType);
		IntList restarts = new IntList(restartCnt);
		foreach (BlockWriter.Entry entry in entries) {
			if (entry.restart) {
				restarts.Add(os.BytesWrittenInBlock());
			}
			entry.WriteKey(os);
			entry.WriteValue(os);
		}
		if (restarts.Size() == 0 || restarts.Size() > ReftableConstants.MAX_RESTARTS) {
			throw new System.InvalidOperationException();
		}
		for (int i = 0; i < restarts.Size(); i++) {
			os.WriteInt24(restarts.Get(i));
		}
		os.WriteInt16(restarts.Size());
		os.FlushBlock();
	}

	private BlockSizeTooSmallException BlockSizeTooSmall(BlockWriter.Entry entry) {
		// Compute size required to fit this entry by itself.
		int min = ReftableConstants.FILE_HEADER_LEN + ComputeBlockBytes(entry.SizeBytes(), 1);
		return new BlockSizeTooSmallException(min);
	}

	internal static int CommonPrefix(byte[] a, int n, byte[] b) {
		int len = JavaMath.Min(n, JavaMath.Min(a.Length, b.Length));
		for (int i = 0; i < len; i++) {
			if (a[i] != b[i]) {
				return i;
			}
		}
		return len;
	}

	internal static int EncodeSuffixAndType(int sfx, int valueType) {
		return (sfx << 3) | valueType;
	}

	internal static int Compare(byte[] a, int ai, int aLen, byte[] b, int bi, int bLen) {
		int aEnd = ai + aLen;
		int bEnd = bi + bLen;
		while (ai < aEnd && bi < bEnd) {
			int c = (a[ai++] & 0xff) - (b[bi++] & 0xff);
			if (c != 0) {
				return c;
			}
		}
		return aLen - bLen;
	}

	internal abstract class Entry {
		internal static int Compare(BlockWriter.Entry ea, BlockWriter.Entry eb) {
			byte[] a = ea.key;
			byte[] b = eb.key;
			return BlockWriter.Compare(a, 0, a.Length, b, 0, b.Length);
		}

		internal readonly byte[] key;

		internal int prefixLen;

		internal bool restart;

		internal Entry(byte[] key) {
			this.key = key;
		}

		internal virtual void WriteKey(ReftableOutputStream os) {
			int sfxLen = key.Length - prefixLen;
			os.WriteVarint(prefixLen);
			os.WriteVarint(BlockWriter.EncodeSuffixAndType(sfxLen, ValueType()));
			os.Write(key, prefixLen, sfxLen);
		}

		internal virtual int SizeBytes() {
			int sfxLen = key.Length - prefixLen;
			int sfx = BlockWriter.EncodeSuffixAndType(sfxLen, ValueType());
			return ReftableOutputStream.ComputeVarintSize(prefixLen) + ReftableOutputStream.ComputeVarintSize(sfx) + sfxLen + ValueSize();
		}

		internal abstract byte BlockType();

		internal abstract int ValueType();

		internal abstract int ValueSize();

		internal abstract void WriteValue(ReftableOutputStream os);
	}

	internal class IndexEntry : BlockWriter.Entry {
		internal readonly long blockPosition;

		internal IndexEntry(byte[] key, long blockPosition) : base(key) {
			this.blockPosition = blockPosition;
		}

		internal override byte BlockType() {
			return ReftableConstants.INDEX_BLOCK_TYPE;
		}

		internal override int ValueType() {
			return 0;
		}

		internal override int ValueSize() {
			return ReftableOutputStream.ComputeVarintSize(blockPosition);
		}

		internal override void WriteValue(ReftableOutputStream os) {
			os.WriteVarint(blockPosition);
		}
	}

	internal class RefEntry : BlockWriter.Entry {
		internal readonly Ref @ref;

		internal readonly long updateIndexDelta;

		internal RefEntry(Ref @ref, long updateIndexDelta) : base(NameUtf8(@ref)) {
			this.@ref = @ref;
			this.updateIndexDelta = updateIndexDelta;
		}

		internal override byte BlockType() {
			return ReftableConstants.REF_BLOCK_TYPE;
		}

		internal override int ValueType() {
			if (@ref.IsSymbolic()) {
				return ReftableConstants.VALUE_SYMREF;
			}
			else if (@ref.GetStorage() == Ref.Storage.NEW && @ref.GetObjectId() == null) {
				return ReftableConstants.VALUE_NONE;
			}
			else if (@ref.GetPeeledObjectId() != null) {
				return ReftableConstants.VALUE_2ID;
			}
			else {
				return ReftableConstants.VALUE_1ID;
			}
		}

		internal override int ValueSize() {
			int n = ReftableOutputStream.ComputeVarintSize(updateIndexDelta);
			switch (ValueType()) {
			case ReftableConstants.VALUE_NONE:
				return n;
			case ReftableConstants.VALUE_1ID:
				return n + Constants.OBJECT_ID_LENGTH;
			case ReftableConstants.VALUE_2ID:
				return n + 2 * Constants.OBJECT_ID_LENGTH;
			case ReftableConstants.VALUE_SYMREF:
				if (@ref.IsSymbolic()) {
					int nameLen = NameUtf8(@ref.GetTarget()).Length;
					return n + ReftableOutputStream.ComputeVarintSize(nameLen) + nameLen;
				}
				break;
			}
			throw new System.InvalidOperationException();
		}

		internal override void WriteValue(ReftableOutputStream os) {
			os.WriteVarint(updateIndexDelta);
			switch (ValueType()) {
			case ReftableConstants.VALUE_NONE:
				return;
			case ReftableConstants.VALUE_1ID:
				{
					ObjectId id1 = @ref.GetObjectId();
					if (!@ref.IsPeeled()) {
						throw new System.IO.IOException(JGitText.Get().peeledRefIsRequired);
					}
					else if (id1 == null) {
						throw new System.IO.IOException(JGitText.Get().invalidId0);
					}
					os.WriteId(id1);
					return;
				}
			case ReftableConstants.VALUE_2ID:
				{
					ObjectId id1 = @ref.GetObjectId();
					ObjectId id2 = @ref.GetPeeledObjectId();
					if (!@ref.IsPeeled()) {
						throw new System.IO.IOException(JGitText.Get().peeledRefIsRequired);
					}
					else if (id1 == null || id2 == null) {
						throw new System.IO.IOException(JGitText.Get().invalidId0);
					}
					os.WriteId(id1);
					os.WriteId(id2);
					return;
				}
			case ReftableConstants.VALUE_SYMREF:
				if (@ref.IsSymbolic()) {
					os.WriteVarintString(@ref.GetTarget().GetName());
					return;
				}
				break;
			}
			throw new System.InvalidOperationException();
		}

		internal static byte[] NameUtf8(Ref @ref) {
			return @ref.GetName().GetBytes(StandardCharsets.UTF_8);
		}
	}

	internal class ObjEntry : BlockWriter.Entry {
		internal readonly LongList blockPos;

		internal ObjEntry(int idLen, ObjectId id, LongList blockPos) : base(Key(idLen, id)) {
			this.blockPos = blockPos;
		}

		internal static byte[] Key(int idLen, ObjectId id) {
			byte[] key = new byte[Constants.OBJECT_ID_LENGTH];
			id.CopyRawTo(key, 0);
			if (idLen < Constants.OBJECT_ID_LENGTH) {
				return Arrays.CopyOf(key, idLen);
			}
			return key;
		}

		internal virtual void MarkScanRequired() {
			blockPos.Clear();
		}

		internal override byte BlockType() {
			return ReftableConstants.OBJ_BLOCK_TYPE;
		}

		internal override int ValueType() {
			int cnt = blockPos.Size();
			return cnt != 0 && cnt <= ReftableConstants.VALUE_TYPE_MASK ? cnt : 0;
		}

		internal override int ValueSize() {
			int cnt = blockPos.Size();
			if (cnt == 0) {
				return ReftableOutputStream.ComputeVarintSize(0);
			}
			int n = 0;
			if (cnt > ReftableConstants.VALUE_TYPE_MASK) {
				n += ReftableOutputStream.ComputeVarintSize(cnt);
			}
			n += ReftableOutputStream.ComputeVarintSize(blockPos.Get(0));
			for (int j = 1; j < cnt; j++) {
				long prior = blockPos.Get(j - 1);
				long b = blockPos.Get(j);
				n += ReftableOutputStream.ComputeVarintSize(b - prior);
			}
			return n;
		}

		internal override void WriteValue(ReftableOutputStream os) {
			int cnt = blockPos.Size();
			if (cnt == 0) {
				os.WriteVarint(0);
				return;
			}
			if (cnt > ReftableConstants.VALUE_TYPE_MASK) {
				os.WriteVarint(cnt);
			}
			os.WriteVarint(blockPos.Get(0));
			for (int j = 1; j < cnt; j++) {
				long prior = blockPos.Get(j - 1);
				long b = blockPos.Get(j);
				os.WriteVarint(b - prior);
			}
		}
	}

	internal class DeleteLogEntry : BlockWriter.Entry {
		internal DeleteLogEntry(string refName, long updateIndex) : base(BlockWriter.LogEntry.Key(refName, updateIndex)) {
		}

		internal override byte BlockType() {
			return ReftableConstants.LOG_BLOCK_TYPE;
		}

		internal override int ValueType() {
			return ReftableConstants.LOG_NONE;
		}

		internal override int ValueSize() {
			return 0;
		}

		internal override void WriteValue(ReftableOutputStream os) {
			// Nothing in a delete log record.
		}
	}

	internal class LogEntry : BlockWriter.Entry {
		internal readonly ObjectId oldId;

		internal readonly ObjectId newId;

		internal readonly long timeSecs;

		internal readonly short tz;

		internal readonly byte[] name;

		internal readonly byte[] email;

		internal readonly byte[] msg;

		internal LogEntry(string refName, long updateIndex, PersonIdent who, ObjectId oldId, ObjectId newId, string message) : base(Key(refName, updateIndex)) {
			this.oldId = oldId;
			this.newId = newId;
			this.timeSecs = who.GetWhenAsInstant().GetEpochSecond();
			this.tz = (short)(who.GetZoneOffset().GetTotalSeconds() / 60);
			this.name = who.GetName().GetBytes(StandardCharsets.UTF_8);
			this.email = who.GetEmailAddress().GetBytes(StandardCharsets.UTF_8);
			this.msg = message.GetBytes(StandardCharsets.UTF_8);
		}

		internal static byte[] Key(string @ref, long index) {
			byte[] name = @ref.GetBytes(StandardCharsets.UTF_8);
			byte[] key = Arrays.CopyOf(name, name.Length + 1 + 8);
			NB.EncodeInt64(key, key.Length - 8, ReftableConstants.ReverseUpdateIndex(index));
			return key;
		}

		internal override byte BlockType() {
			return ReftableConstants.LOG_BLOCK_TYPE;
		}

		internal override int ValueType() {
			return ReftableConstants.LOG_DATA;
		}

		internal override int ValueSize() {
			return 2 * Constants.OBJECT_ID_LENGTH + ReftableOutputStream.ComputeVarintSize(name.Length) + name.Length + ReftableOutputStream.ComputeVarintSize(email.Length) + email.Length + ReftableOutputStream.ComputeVarintSize(timeSecs) + 2 + ReftableOutputStream.ComputeVarintSize(msg.Length) + msg.Length;
		}

		internal override void WriteValue(ReftableOutputStream os) {
			os.WriteId(oldId);
			os.WriteId(newId);
			os.WriteVarintString(name);
			os.WriteVarintString(email);
			os.WriteVarint(timeSecs);
			os.WriteInt16(tz);
			os.WriteVarintString(msg);
		}
	}
}
