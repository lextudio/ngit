/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2007-2009, Robin Rosenberg <robin.rosenberg@dewire.com>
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
using Constants = NGit.Constants;
using IO = NGit.Util.IO;
using JGitText = NGit.Internal.JGitText;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;

internal class PackIndexV1 : IPackIndex {
	[Sharpen.JavaName("IDX_HDR_LEN")] private const int IdxHdrLen = 256 * 4;

	[Sharpen.JavaName("RECORD_SIZE")] private const int RecordSize = 4 + Constants.ObjectIdLength;

	private readonly long[] idxHeader;

	/// <summary>Footer checksum applied on the bottom of the pack file.</summary>
	protected internal byte[] packChecksum;

	internal byte[][] idxdata;

	private long objectCnt;

	internal PackIndexV1(InputStream fd, byte[] hdr) {
		byte[] fanoutTable = new byte[IdxHdrLen];
		JavaSystem.Arraycopy(hdr, 0, fanoutTable, 0, hdr.Length);
		IO.ReadFully(fd, fanoutTable, hdr.Length, IdxHdrLen - hdr.Length);
		idxHeader = new long[256];
		// really unsigned 32-bit...
		for (int k = 0; k < idxHeader.Length; k++) {
			idxHeader[k] = NB.DecodeUInt32(fanoutTable, k * 4);
		}
		idxdata = new byte[idxHeader.Length][];
		for (int k = 0; k < idxHeader.Length; k++) {
			long n;
			if (k == 0) {
				n = idxHeader[k];
			}
			else {
				n = idxHeader[k] - idxHeader[k - 1];
			}
			if (n > 0) {
				long len = n * (Constants.ObjectIdLength + 4);
				if (len > Integer.MAX_VALUE - 8) {
					throw new System.IO.IOException(JGitText.Get().indexFileIsTooLargeForJgit);
				}
				idxdata[k] = new byte[(int)len];
				IO.ReadFully(fd, idxdata[k], 0, idxdata[k].Length);
			}
		}
		objectCnt = idxHeader[255];
		packChecksum = new byte[20];
		IO.ReadFully(fd, packChecksum, 0, packChecksum.Length);
	}

	public virtual long GetObjectCount() {
		return objectCnt;
	}

	public virtual long Offset64Count {
		get {
			long n64 = 0;
			foreach (IPackIndex.MutableEntry e in this) {
				if (e.Offset >= Integer.MAX_VALUE) {
					n64++;
				}
			}
			return n64;
		}
	}

	private int FindLevelOne(long nthPosition) {
		int levelOne = Arrays.BinarySearch(idxHeader, nthPosition + 1);
		if (levelOne >= 0) {
			// If we hit the bucket exactly the item is in the bucket, or
			// any bucket before it which has the same object count.
			//
			long @base = idxHeader[levelOne];
			while (levelOne > 0 && @base == idxHeader[levelOne - 1]) {
				levelOne--;
			}
		}
		else {
			// The item is in the bucket we would insert it into.
			//
			levelOne = -(levelOne + 1);
		}
		return levelOne;
	}

	private int GetLevelTwo(long nthPosition, int levelOne) {
		long @base = levelOne > 0 ? idxHeader[levelOne - 1] : 0;
		return (int)(nthPosition - @base);
	}

	public virtual ObjectId GetObjectId(long nthPosition) {
		int levelOne = FindLevelOne(nthPosition);
		int p = GetLevelTwo(nthPosition, levelOne);
		int dataIdx = IdOffset(p);
		return ObjectId.FromRaw(idxdata[levelOne], dataIdx);
	}

	public virtual long GetOffset(long nthPosition) {
		int levelOne = FindLevelOne(nthPosition);
		int levelTwo = GetLevelTwo(nthPosition, levelOne);
		int p = (4 + Constants.ObjectIdLength) * levelTwo;
		return NB.DecodeUInt32(idxdata[levelOne], p);
	}

	public virtual long FindOffset(AnyObjectId objId) {
		int levelOne = objId.FirstByte;
		byte[] data = idxdata[levelOne];
		int pos = LevelTwoPosition(objId, data);
		if (pos < 0) {
			return -1;
		}
		// The records are (offset, objectid), pos points to objectId
		int b0 = data[pos - 4] & 0xff;
		int b1 = data[pos - 3] & 0xff;
		int b2 = data[pos - 2] & 0xff;
		int b3 = data[pos - 1] & 0xff;
		return (((long)b0) << 24) | (b1 << 16) | (b2 << 8) | b3;
	}

	public virtual int FindPosition(AnyObjectId objId) {
		int levelOne = objId.FirstByte;
		int levelTwo = LevelTwoPosition(objId, idxdata[levelOne]);
		if (levelTwo < 0) {
			return -1;
		}
		long objsBefore = levelOne == 0 ? 0 : idxHeader[levelOne - 1];
		return (int)objsBefore + ((levelTwo - 4) / RecordSize);
	}

	/// <summary>
	/// Find position in level two data of this objectId
	///
	/// Records are (offset, objectId), so to read the corresponding offset,
	/// caller must substract from this position.
	/// </summary>
	/// <param name="objId">ObjectId we are looking for</param>
	/// <param name="data">
	/// Blob of second level data with a series of (offset, objectid)
	///            pairs where we should find objId
	/// </param>
	/// <returns>
	/// position in the byte[] where the objectId starts. -1 if not
	///         found.
	/// </returns>
	private int LevelTwoPosition(AnyObjectId objId, byte[] data) {
		if (data == null || data.Length == 0) {
			return -1;
		}
		int high = data.Length / (4 + Constants.ObjectIdLength);
		int low = 0;
		do {
			int mid = (low + high) >>> 1;
			int pos = IdOffset(mid);
			int cmp = objId.CompareTo(data, pos);
			if (cmp < 0) {
				high = mid;
			}
			else if (cmp == 0) {
				return pos;
			}
			else {
				low = mid + 1;
			}
		} while (low < high);
		return -1;
	}

	public virtual long FindCRC32(AnyObjectId objId) {
		throw new System.NotSupportedException();
	}

	public virtual bool HasCRC32Support() {
		return false;
	}

	public virtual global::Sharpen.Iterator<IPackIndex.MutableEntry> Iterator() {
		return new PackIndexV1.EntriesIteratorV1(this);
	}

	public virtual void Resolve(Set<ObjectId> matches, AbbreviatedObjectId id, int matchLimit) {
		byte[] data = idxdata[id.FirstByte];
		if (data == null) {
			return;
		}
		int max = data.Length / (4 + Constants.ObjectIdLength);
		int high = max;
		int low = 0;
		do {
			int p = (low + high) >>> 1;
			int cmp = id.PrefixCompare(data, IdOffset(p));
			if (cmp < 0) {
				high = p;
			}
			else if (cmp == 0) {
				// We may have landed in the middle of the matches.  Move
				// backwards to the start of matches, then walk forwards.
				//
				while (0 < p && id.PrefixCompare(data, IdOffset(p - 1)) == 0) {
					p--;
				}
				for (; p < max && id.PrefixCompare(data, IdOffset(p)) == 0; p++) {
					matches.Add(ObjectId.FromRaw(data, IdOffset(p)));
					if (matches.Size() > matchLimit) {
						break;
					}
				}
				return;
			}
			else {
				low = p + 1;
			}
		} while (low < high);
	}

	private static int IdOffset(int mid) {
		return (RecordSize * mid) + 4;
	}

	public virtual byte[] Checksum => packChecksum;

	public virtual long GetMemorySize() {
		return RecordSize * objectCnt;
	}

	internal class EntriesIteratorV1 : IPackIndex.EntriesIterator {
		internal int levelOne;

		internal int levelTwo;

		internal readonly PackIndexV1 packIndex;

		internal EntriesIteratorV1(PackIndexV1 packIndex) : base(packIndex.objectCnt) {
			this.packIndex = packIndex;
		}

		protected internal override void ReadNext() {
			for (; levelOne < packIndex.idxdata.Length; levelOne++) {
				if (packIndex.idxdata[levelOne] == null) {
					continue;
				}
				if (levelTwo < packIndex.idxdata[levelOne].Length) {
					base.SetOffset(NB.DecodeUInt32(packIndex.idxdata[levelOne], levelTwo));
					this.levelTwo += Constants.ObjectIdLength + 4;
					base.SetIdBuffer(packIndex.idxdata[levelOne], levelTwo - Constants.ObjectIdLength);
					return;
				}
				levelTwo = 0;
			}
			throw new NoSuchElementException();
		}
	}
}
