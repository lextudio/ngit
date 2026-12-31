/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Fsck;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using CorruptPackIndexException = NGit.Errors.CorruptPackIndexException;
using IPackIndex = NGit.Internal.Storage.File.IPackIndex;
using IReadableChannel = NGit.Internal.Storage.Dfs.IReadableChannel;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectChecker = NGit.ObjectChecker;
using ObjectDatabase = NGit.ObjectDatabase;
using PackParser = NGit.Transport.PackParser;
using PackedObjectInfo = NGit.Transport.PackedObjectInfo;

/// <summary>A read-only pack parser for object validity checking.</summary>
public class FsckPackParser : PackParser {
	private readonly CRC32 crc;

	private readonly IReadableChannel channel;

	private readonly Set<FsckError.CorruptObject> corruptObjects = new HashSet<FsckError.CorruptObject>();

	private long expectedObjectCount = -1L;

	private long offset;

	private int blockSize;

	/// <summary>Constructor for FsckPackParser</summary>
	/// <param name="db">the object database which stores repository's data.</param>
	/// <param name="channel">readable channel of the pack file.</param>
	public FsckPackParser(ObjectDatabase db, IReadableChannel channel) : base(db, Channels.NewInputStream(channel)) {
		this.channel = channel;
		CheckObjectCollisions = false;
		this.crc = new CRC32();
		this.blockSize = channel.BlockSize() > 0 ? channel.BlockSize() : 65536;
	}

	protected internal override void OnPackHeader(long objCnt) {
		if (expectedObjectCount >= 0) {
			// Some DFS pack files don't contain the correct object count, e.g.
			// INSERT/RECEIVE packs don't always contain the correct object
			// count in their headers. Overwrite the expected object count
			// after parsing the pack header.
			SetExpectedObjectCount(expectedObjectCount);
		}
	}

	protected internal override void OnBeginWholeObject(long streamPosition, int type, long inflatedSize) {
		crc.Reset();
	}

	protected internal override void OnObjectHeader(PackParser.Source src, byte[] raw, int pos, int len) {
		crc.Update(raw, pos, len);
	}

	protected internal override void OnObjectData(PackParser.Source src, byte[] raw, int pos, int len) {
		crc.Update(raw, pos, len);
	}

	protected internal override void OnEndWholeObject(PackedObjectInfo info) {
		info.CRC = (int)crc.GetValue();
	}

	protected internal override void OnBeginOfsDelta(long deltaStreamPosition, long baseStreamPosition, long inflatedSize) {
		crc.Reset();
	}

	protected internal override void OnBeginRefDelta(long deltaStreamPosition, AnyObjectId baseId, long inflatedSize) {
		crc.Reset();
	}

	protected internal override PackParser.UnresolvedDelta OnEndDelta() {
		PackParser.UnresolvedDelta delta = new PackParser.UnresolvedDelta();
		delta.CRC = (int)crc.GetValue();
		return delta;
	}

	protected internal override void OnInflatedObjectData(PackedObjectInfo obj, int typeCode, byte[] data) {
		// FsckPackParser ignores this event.
	}

	protected internal override void VerifySafeObject(AnyObjectId id, int type, byte[] data) {
		try {
			base.VerifySafeObject(id, type, data);
		}
		catch (CorruptObjectException e) {
			corruptObjects.Add(new FsckError.CorruptObject(id.ToObjectId(), type, e.ErrorType));
		}
	}

	protected internal override void OnPackFooter(byte[] hash) {
		// Do nothing.
	}

	protected internal override bool OnAppendBase(int typeCode, byte[] data, PackedObjectInfo info) {
		// Do nothing.
		return false;
	}

	protected internal override void OnEndThinPack() {
		// Do nothing.
	}

	protected internal override PackParser.ObjectTypeAndSize SeekDatabase(PackedObjectInfo obj, PackParser.ObjectTypeAndSize info) {
		crc.Reset();
		offset = obj.Offset;
		return ReadObjectHeader(info);
	}

	protected internal override PackParser.ObjectTypeAndSize SeekDatabase(PackParser.UnresolvedDelta delta, PackParser.ObjectTypeAndSize info) {
		crc.Reset();
		offset = delta.Offset;
		return ReadObjectHeader(info);
	}

	protected internal override int ReadDatabase(byte[] dst, int pos, int cnt) {
		// read from input instead of database.
		int n = Read(offset, dst, pos, cnt);
		if (n > 0) {
			offset += n;
		}
		return n;
	}

	internal virtual int Read(long channelPosition, byte[] dst, int pos, int cnt) {
		long block = channelPosition / blockSize;
		byte[] bytes = ReadFromChannel(block);
		if (bytes == null) {
			return -1;
		}
		int offs = (int)(channelPosition - block * blockSize);
		int bytesToCopy = JavaMath.Min(cnt, bytes.Length - offs);
		if (bytesToCopy < 1) {
			return -1;
		}
		JavaSystem.Arraycopy(bytes, offs, dst, pos, bytesToCopy);
		return bytesToCopy;
	}

	private byte[] ReadFromChannel(long block) {
		channel.Position(block * blockSize);
		ByteBuffer buf = ByteBuffer.Allocate(blockSize);
		int totalBytesRead = 0;
		while (totalBytesRead < blockSize) {
			int bytesRead = channel.Read(buf);
			if (bytesRead == -1) {
				if (totalBytesRead == 0) {
					return null;
				}
				return Arrays.CopyOf(buf.Array(), totalBytesRead);
			}
			totalBytesRead += bytesRead;
		}
		return buf.Array();
	}

	protected internal override bool CheckCRC(int oldCRC) {
		return oldCRC == (int)crc.GetValue();
	}

	protected internal override void OnStoreStream(byte[] raw, int pos, int len) {
		// Do nothing.
	}

	/// <summary>
	/// Get corrupt objects reported by
	/// <see cref="ObjectChecker"/>
	/// </summary>
	/// <value>
	/// corrupt objects that are reported by
	///         <see cref="ObjectChecker"/>.
	/// </value>
	public virtual Set<FsckError.CorruptObject> CorruptObjects => corruptObjects;

	/// <summary>Verify the existing index file with all objects from the pack.</summary>
	/// <param name="idx">index file associate with the pack</param>
	/// <exception cref="CorruptPackIndexException">when the index file is corrupt.</exception>
	public virtual void VerifyIndex(IPackIndex idx) {
		global::NGit.ObjectIdOwnerMap<FsckPackParser.ObjFromPack> inPack = new global::NGit.ObjectIdOwnerMap<FsckPackParser.ObjFromPack>();
		for (int i = 0; i < ObjectCount; i++) {
			PackedObjectInfo entry = GetObject(i);
			inPack.Add<FsckPackParser.ObjFromPack>(new FsckPackParser.ObjFromPack(entry));
			long offs = idx.FindOffset(entry);
			if (offs == -1) {
				throw new CorruptPackIndexException(MessageFormat.Format(JGitText.Get().missingObject, Integer.ValueOf(entry.Type), entry.GetName()), CorruptPackIndexException.ErrorType.MissingObj);
			}
			else if (offs != entry.Offset) {
				throw new CorruptPackIndexException(MessageFormat.Format(JGitText.Get().mismatchOffset, entry.GetName()), CorruptPackIndexException.ErrorType.MismatchOffset);
			}
			try {
				if (idx.HasCRC32Support() && (int)idx.FindCRC32(entry) != entry.CRC) {
					throw new CorruptPackIndexException(MessageFormat.Format(JGitText.Get().mismatchCRC, entry.GetName()), CorruptPackIndexException.ErrorType.MismatchCrc);
				}
			}
			catch (MissingObjectException e) {
				CorruptPackIndexException cpe = new CorruptPackIndexException(MessageFormat.Format(JGitText.Get().missingCRC, entry.GetName()), CorruptPackIndexException.ErrorType.MissingCrc);
				cpe.InitCause(e);
				throw cpe;
			}
		}
		foreach (IPackIndex.MutableEntry entry in idx) {
			if (!inPack.Contains(entry.ToObjectId())) {
				throw new CorruptPackIndexException(MessageFormat.Format(JGitText.Get().unknownObjectInIndex, entry.Name()), CorruptPackIndexException.ErrorType.UnknownObj);
			}
		}
	}

	/// <summary>
	/// Set the object count for overwriting the expected object count from pack
	/// header.
	/// </summary>
	/// <param name="objectCount">the actual expected object count.</param>
	public virtual void OverwriteObjectCount(long objectCount) {
		this.expectedObjectCount = objectCount;
	}

	internal class ObjFromPack : global::NGit.ObjectIdOwnerMap.Entry {
		internal ObjFromPack(AnyObjectId id) : base(id) {
		}
	}
}
