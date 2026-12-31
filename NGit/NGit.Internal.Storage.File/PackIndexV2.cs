/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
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
using MissingObjectException = NGit.Errors.MissingObjectException;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;

/// <summary>Support for the pack index v2 format.</summary>
internal class PackIndexV2 : IPackIndex {
	[Sharpen.JavaName("IS_O64")] private const long IsO64 = 1L << 31;

	[Sharpen.JavaName("FANOUT")] private const int Fanout = 256;

	[Sharpen.JavaName("NO_INTS")] private static readonly int[] NoInts = new int[] {  };

	[Sharpen.JavaName("NO_BYTES")] private static readonly byte[] NoBytes = new byte[] {  };

	/// <summary>Footer checksum applied on the bottom of the pack file.</summary>
	protected internal byte[] packChecksum;

	private long objectCnt;

	private readonly long[] fanoutTable;

	/// <summary>256 arrays of contiguous object names.</summary>
	internal int[][] names;

	/// <summary>256 arrays of the 32 bit offset data, matching <c>names</c>.</summary>
	internal byte[][] offset32;

	/// <summary>256 arrays of the CRC-32 of objects, matching <c>names</c>.</summary>
	private byte[][] crc32;

	/// <summary>64 bit offset table.</summary>
	internal byte[] offset64;

	internal PackIndexV2(InputStream fd) {
		byte[] fanoutRaw = new byte[4 * Fanout];
		IO.ReadFully(fd, fanoutRaw, 0, fanoutRaw.Length);
		fanoutTable = new long[Fanout];
		for (int k = 0; k < Fanout; k++) {
			fanoutTable[k] = NB.DecodeUInt32(fanoutRaw, k * 4);
		}
		objectCnt = fanoutTable[Fanout - 1];
		names = new int[Fanout][];
		offset32 = new byte[Fanout][];
		crc32 = new byte[Fanout][];
		// Object name table. The size we can permit per fan-out bucket
		// is limited to Java's 2 GB per byte array limitation. That is
		// no more than 107,374,182 objects per fan-out.
		//
		for (int k = 0; k < Fanout; k++) {
			long bucketCnt;
			if (k == 0) {
				bucketCnt = fanoutTable[k];
			}
			else {
				bucketCnt = fanoutTable[k] - fanoutTable[k - 1];
			}
			if (bucketCnt == 0) {
				names[k] = NoInts;
				offset32[k] = NoBytes;
				crc32[k] = NoBytes;
				continue;
			}
			else if (bucketCnt < 0) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().indexFileCorruptedNegativeBucketCount, Long.ValueOf(bucketCnt)));
			}
			long nameLen = bucketCnt * Constants.ObjectIdLength;
			if (nameLen > Integer.MAX_VALUE - 8) {
				throw new System.IO.IOException(JGitText.Get().indexFileIsTooLargeForJgit);
			}
			int intNameLen = (int)nameLen;
			byte[] raw = new byte[intNameLen];
			int[] bin = new int[intNameLen >>> 2];
			IO.ReadFully(fd, raw, 0, raw.Length);
			for (int i = 0; i < bin.Length; i++) {
				bin[i] = NB.DecodeInt32(raw, i << 2);
			}
			names[k] = bin;
			offset32[k] = new byte[(int)(bucketCnt * 4)];
			crc32[k] = new byte[(int)(bucketCnt * 4)];
		}
		// CRC32 table.
		for (int k = 0; k < Fanout; k++) {
			IO.ReadFully(fd, crc32[k], 0, crc32[k].Length);
		}
		// 32 bit offset table. Any entries with the most significant bit
		// set require a 64 bit offset entry in another table.
		//
		int o64cnt = 0;
		for (int k = 0; k < Fanout; k++) {
			byte[] ofs = offset32[k];
			IO.ReadFully(fd, ofs, 0, ofs.Length);
			for (int p = 0; p < ofs.Length; p += 4) {
				if ((sbyte)ofs[p] < 0) {
					o64cnt++;
				}
			}
		}
		// 64 bit offset table. Most objects should not require an entry.
		//
		if (o64cnt > 0) {
			offset64 = new byte[o64cnt * 8];
			IO.ReadFully(fd, offset64, 0, offset64.Length);
		}
		else {
			offset64 = NoBytes;
		}
		packChecksum = new byte[20];
		IO.ReadFully(fd, packChecksum, 0, packChecksum.Length);
	}

	public virtual long GetObjectCount() {
		return objectCnt;
	}

	public virtual long Offset64Count => offset64.Length / 8;

	private int FindLevelOne(long nthPosition) {
		int levelOne = Arrays.BinarySearch(fanoutTable, nthPosition + 1);
		if (levelOne >= 0) {
			// If we hit the bucket exactly the item is in the bucket, or
			// any bucket before it which has the same object count.
			//
			long @base = fanoutTable[levelOne];
			while (levelOne > 0 && @base == fanoutTable[levelOne - 1]) {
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
		long @base = levelOne > 0 ? fanoutTable[levelOne - 1] : 0;
		return (int)(nthPosition - @base);
	}

	public virtual ObjectId GetObjectId(long nthPosition) {
		int levelOne = FindLevelOne(nthPosition);
		int p = GetLevelTwo(nthPosition, levelOne);
		int p4 = p << 2;
		return ObjectId.FromRaw(names[levelOne], p4 + p);
		// p * 5
	}

	public virtual long GetOffset(long nthPosition) {
		int levelOne = FindLevelOne(nthPosition);
		int levelTwo = GetLevelTwo(nthPosition, levelOne);
		return GetOffset(levelOne, levelTwo);
	}

	public virtual long FindOffset(AnyObjectId objId) {
		int levelOne = objId.FirstByte;
		int levelTwo = BinarySearchLevelTwo(objId, levelOne);
		if (levelTwo == -1) {
			return -1;
		}
		return GetOffset(levelOne, levelTwo);
	}

	public virtual int FindPosition(AnyObjectId objId) {
		int levelOne = objId.FirstByte;
		int levelTwo = BinarySearchLevelTwo(objId, levelOne);
		if (levelTwo < 0) {
			return -1;
		}
		long objsBefore = levelOne == 0 ? 0 : fanoutTable[levelOne - 1];
		return (int)objsBefore + levelTwo;
	}

	private long GetOffset(int levelOne, int levelTwo) {
		long p = NB.DecodeUInt32(offset32[levelOne], levelTwo << 2);
		if ((p & IsO64) != 0) {
			return NB.DecodeUInt64(offset64, (8 * (int)(p & ~IsO64)));
		}
		return p;
	}

	public virtual long FindCRC32(AnyObjectId objId) {
		int levelOne = objId.FirstByte;
		int levelTwo = BinarySearchLevelTwo(objId, levelOne);
		if (levelTwo == -1) {
			throw new MissingObjectException(objId.Copy(), "unknown");
		}
		//$NON-NLS-1$
		return NB.DecodeUInt32(crc32[levelOne], levelTwo << 2);
	}

	public virtual bool HasCRC32Support() {
		return true;
	}

	public virtual global::Sharpen.Iterator<IPackIndex.MutableEntry> Iterator() {
		return new PackIndexV2.EntriesIteratorV2(this);
	}

	public virtual void Resolve(Set<ObjectId> matches, AbbreviatedObjectId id, int matchLimit) {
		int[] data = names[id.FirstByte];
		int max = offset32[id.FirstByte].Length >>> 2;
		int high = max;
		if (high == 0) {
			return;
		}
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

	private static int IdOffset(int p) {
		return (p << 2) + p;
		// p * 5
	}

	private int BinarySearchLevelTwo(AnyObjectId objId, int levelOne) {
		int[] data = names[levelOne];
		int high = offset32[levelOne].Length >>> 2;
		if (high == 0) {
			return -1;
		}
		int low = 0;
		do {
			int mid = (low + high) >>> 1;
			int mid4 = mid << 2;
			int cmp;
			cmp = objId.CompareTo(data, mid4 + mid);
			// mid * 5
			if (cmp < 0) {
				high = mid;
			}
			else if (cmp == 0) {
				return mid;
			}
			else {
				low = mid + 1;
			}
		} while (low < high);
		return -1;
	}

	public virtual byte[] Checksum => packChecksum;

	public virtual long GetMemorySize() {
		return (Constants.ObjectIdLength + 8L) * objectCnt + offset64.Length;
	}

	internal class EntriesIteratorV2 : IPackIndex.EntriesIterator {
		internal int levelOne = 0;

		internal int levelTwo = 0;

		internal readonly PackIndexV2 packIndex;

		internal EntriesIteratorV2(PackIndexV2 packIndex) : base(packIndex.objectCnt) {
			this.packIndex = packIndex;
		}

		protected internal override void ReadNext() {
			for (; levelOne < packIndex.names.Length; levelOne++) {
				if (levelTwo < packIndex.names[levelOne].Length) {
					int idx = levelTwo / (Constants.ObjectIdLength / 4) * 4;
					long offset = NB.DecodeUInt32(packIndex.offset32[levelOne], idx);
					if ((offset & IsO64) != 0) {
						idx = (8 * (int)(offset & ~IsO64));
						offset = NB.DecodeUInt64(packIndex.offset64, idx);
					}
					base.SetOffset(offset);
					this.levelTwo += Constants.ObjectIdLength / 4;
					base.SetIdBuffer(packIndex.names[levelOne], levelTwo - Constants.ObjectIdLength / 4);
					return;
				}
				levelTwo = 0;
			}
			throw new NoSuchElementException();
		}
	}
}
