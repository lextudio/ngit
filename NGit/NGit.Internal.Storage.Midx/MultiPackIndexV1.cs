/*
 * Copyright (C) 2024, GerritForge Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Midx;

using Sharpen;
using AbbreviatedObjectId = NGit.AbbreviatedObjectId;
using AnyObjectId = NGit.AnyObjectId;
using JGitText = NGit.Internal.JGitText;
using MutableObjectId = NGit.MutableObjectId;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;

/*
 * Support for the MultiPackIndex v1 format.
 *
 * @see MultiPackIndex
 */
internal class MultiPackIndexV1 : MultiPackIndex {
	private readonly MultiPackIndexV1.OidLookup idx;

	private readonly string[] packNames;

	private readonly MultiPackIndexV1.OffsetLookup offsets;

	private readonly MultiPackIndexV1.ReverseIndex ridx;

	private readonly byte[] checksum;

	internal MultiPackIndexV1(int hashLength, int[] fanoutTable, byte[][] oidBuckets, string[] packNames, byte[] bitmappedPackfiles, byte[] objectOffsets, byte[] largeObjectOffsets, byte[] bitmapPackOrder, byte[] checksum) {
		this.idx = new MultiPackIndexV1.OidLookup(hashLength, fanoutTable, oidBuckets);
		this.offsets = new MultiPackIndexV1.OffsetLookup(objectOffsets, largeObjectOffsets);
		this.packNames = packNames;
		this.ridx = new MultiPackIndexV1.ReverseIndex(bitmapPackOrder, idx, offsets, bitmappedPackfiles);
		this.checksum = checksum;
	}

	public virtual string[] GetPackNames() {
		return packNames;
	}

	public virtual bool HasObject(AnyObjectId oid) {
		return idx.FindMultiPackIndexPosition(oid) != -1;
	}

	public virtual int FindPosition(AnyObjectId oid) {
		return idx.FindMultiPackIndexPosition(oid);
	}

	public virtual int FindBitmapPosition(MultiPackIndex.PackOffset po) {
		return ridx.FindBitmapPosition(po);
	}

	public virtual ObjectId GetObjectAtBitmapPosition(int bitmapPosition) {
		return ridx.GetObjectId(bitmapPosition);
	}

	public virtual ObjectId GetObjectAt(int position) {
		return idx.GetObjectAt(position);
	}

	public virtual int GetPackId(int position) {
		return offsets.GetPackId(position);
	}

	public virtual long GetOffset(int position) {
		return offsets.GetOffset(position);
	}

	public virtual int GetObjectCount() {
		return idx.GetObjectCount();
	}

	public virtual void Resolve(Set<ObjectId> matches, AbbreviatedObjectId id, int matchLimit) {
		idx.Resolve(matches, id, matchLimit);
	}

	public virtual byte[] GetChecksum() {
		return checksum;
	}

	public virtual long GetMemorySize() {
		int packNamesSize = Arrays.Stream<string>(packNames).MapToInt(new ToIntFunctionLambda<string>((s) => s.GetBytes(StandardCharsets.UTF_8).Length)).Sum();
		return packNamesSize + ridx.GetMemorySize() + idx.GetMemorySize() + offsets.GetMemorySize() + checksum.Length;
	}

	public override string ToString() {
		return "MultiPackIndexV1 {idx=" + idx + ", packfileNames=" + Arrays.ToString(packNames) + ", ridx=" + ridx + ", objectOffsets=" + offsets + '}';
	}

	public virtual MultiPackIndex.MidxIterator Iterator() {
		return new MultiPackIndexV1.LocalMidxIterator(this);
	}

	private static int ByteArrayLengh(byte[] array) {
		return array == null ? 0 : array.Length;
	}

	/*
	 * Wraps the small and large offset chunks (if exists), to lookup offsets.
	 */
	internal class OffsetLookup {
		internal const int OBJECT_OFFSETS_DATA_WIDTH = 8;

		internal const int BIT_31_ON = unchecked((int)0x80000000);

		internal const int TOGGLE_BIT_31 = 0x7fff_ffff;

		internal readonly byte[] offsets;

		internal readonly byte[] largeOffsets;

		/*
		 * Initialize the ObjectOffsets.
		 *
		 * @param offsets
		 *            content of ObjectOffset Chunk.
		 * @param largeOffsets
		 *            content of largo offsets chunks (can be null).
		 */
		internal OffsetLookup(byte[] offsets, byte[] largeOffsets) {
			this.offsets = offsets;
			this.largeOffsets = largeOffsets;
		}

		internal virtual int GetPackId(int position) {
			int offsetInChunk = position * OBJECT_OFFSETS_DATA_WIDTH;
			return NB.DecodeInt32(offsets, offsetInChunk);
		}

		internal virtual long GetOffset(int position) {
			int offsetInChunk = position * OBJECT_OFFSETS_DATA_WIDTH;
			int offset = NB.DecodeInt32(offsets, offsetInChunk + 4);
			if ((offset & BIT_31_ON) != 0) {
				if (largeOffsets == null) {
					return NB.DecodeUInt32(offsets, offsetInChunk + 4);
				}
				int bigOffsetPos = (offset & TOGGLE_BIT_31);
				return NB.DecodeInt64(largeOffsets, bigOffsetPos * 8);
			}
			return offset;
		}

		/*
		 * Get the metadata of a commit。
		 *
		 * @param position
		 *            the position in the multi-pack-index of the object.
		 * @param result
		 *            an instance of PackOffset to populate with the result.
		 */
		internal virtual void GetObjectOffset(int position, MultiPackIndex.PackOffset result) {
			result.SetValues(GetPackId(position), GetOffset(position));
		}

		internal virtual long GetMemorySize() {
			return (long)MultiPackIndexV1.ByteArrayLengh(offsets) + MultiPackIndexV1.ByteArrayLengh(largeOffsets);
		}
	}

	internal static readonly byte[] EMPTY_BUCKET = new byte[0];

	internal static int[] ParseFanoutTable(byte[] oidFanout) {
		if (oidFanout.Length != MultiPackIndexV1.OidLookup.FANOUT * 4) {
			throw new MultiPackIndexLoader.MultiPackIndexFormatException(MessageFormat.Format(JGitText.Get().expectedGot, MultiPackIndexV1.OidLookup.FANOUT * 4, oidFanout.Length));
		}
		int[] table = new int[MultiPackIndexV1.OidLookup.FANOUT];
		int prev = 0;
		for (int k = 0; k < table.Length; k++) {
			long uint32 = NB.DecodeUInt32(oidFanout, k * 4);
			if (uint32 > Integer.MAX_VALUE) {
				throw new MultiPackIndexLoader.MultiPackIndexFormatException(JGitText.Get().multiPackIndexFileIsTooLargeForJgit);
			}
			int val = (int)uint32;
			if (val < prev) {
				throw new MultiPackIndexLoader.MultiPackIndexFormatException(MessageFormat.Format(JGitText.Get().expectedGot, prev, val));
			}
			table[k] = val;
			prev = val;
		}
		return table;
	}

	/*
	 * Combines the fanout and oid list chunks, to lookup Oids with an efficient
	 * binary search. OIDs are partitioned into 256 buckets by their first byte
	 * to support more than {@code Integer.MAX_VALUE / hashLength} objects
	 * without overflowing a single {@code byte[]} array.
	 */
	internal class OidLookup {
		internal const int FANOUT = 256;

		internal readonly int hashLength;

		internal readonly int[] fanoutTable;

		internal readonly byte[][] oidBuckets;

		internal OidLookup(int hashLength, int[] fanoutTable, byte[][] oidBuckets) {
			this.hashLength = hashLength;
			this.fanoutTable = fanoutTable;
			this.oidBuckets = oidBuckets;
		}

		/*
		 * Find the position in the MultiPackIndex file of the specified id.
		 *
		 * @param id
		 *            the id for which the multi-pack-index position will be
		 *            found.
		 * @return the MultiPackIndex position or -1 if the object was not
		 *         found.
		 */
		internal virtual int FindMultiPackIndexPosition(AnyObjectId id) {
			int levelOne = id.GetFirstByte();
			int bucketStart = levelOne == 0 ? 0 : fanoutTable[levelOne - 1];
			int count = fanoutTable[levelOne] - bucketStart;
			byte[] bucket = oidBuckets[levelOne];
			int low = 0;
			int high = count;
			while (low < high) {
				int mid = (low + high) >>> 1;
				int cmp = id.CompareTo(bucket, hashLength * mid);
				if (cmp < 0) {
					high = mid;
				}
				else if (cmp == 0) {
					return bucketStart + mid;
				}
				else {
					low = mid + 1;
				}
			}
			return -1;
		}

		internal int FindBucket(int midxPosition) {
			if (midxPosition < 0 || midxPosition >= GetObjectCount()) {
				throw new System.IndexOutOfRangeException(Throwables.TextOf(midxPosition));
			}
			int low = 0;
			int high = FANOUT - 1;
			while (low < high) {
				int mid = (low + high) >>> 1;
				if (midxPosition < fanoutTable[mid]) {
					high = mid;
				}
				else {
					low = mid + 1;
				}
			}
			return low;
		}

		internal virtual ObjectId GetObjectAt(int midxPosition) {
			int b = FindBucket(midxPosition);
			int bucketStart = b == 0 ? 0 : fanoutTable[b - 1];
			return ObjectId.FromRaw(oidBuckets[b], (midxPosition - bucketStart) * hashLength);
		}

		internal virtual void Resolve(Set<ObjectId> matches, AbbreviatedObjectId id, int matchLimit) {
			if (matches.Size() >= matchLimit) {
				return;
			}
			if (GetObjectCount() == 0) {
				return;
			}
			int levelOne = id.GetFirstByte();
			int bucketStart = levelOne == 0 ? 0 : fanoutTable[levelOne - 1];
			int count = fanoutTable[levelOne] - bucketStart;
			if (count == 0) {
				return;
			}
			byte[] bucket = oidBuckets[levelOne];
			int low = 0;
			int high = count;
			int p = -1;
			bool found = false;
			while (low < high) {
				p = (low + high) >>> 1;
				int cmp = id.PrefixCompare(bucket, p * hashLength);
				if (cmp < 0) {
					high = p;
				}
				else if (cmp == 0) {
					found = true;
					break;
				}
				else {
					low = p + 1;
				}
			}
			if (!found) {
				return;
			}
			// Got a match.
			// We may have landed in the middle of the matches. Move
			// backwards to the start of matches, then walk forwards.
			while (0 < p && id.PrefixCompare(bucket, (p - 1) * hashLength) == 0) {
				p--;
			}
			while (p < count && id.PrefixCompare(bucket, p * hashLength) == 0 && matches.Size() < matchLimit) {
				matches.Add(ObjectId.FromRaw(bucket, p * hashLength));
				p++;
			}
		}

		internal virtual long GetMemorySize() {
			long oidBytes = 0;
			foreach (byte[] bucket in oidBuckets) {
				oidBytes += MultiPackIndexV1.ByteArrayLengh(bucket);
			}
			return 4L + oidBytes + (FANOUT * 4L);
		}

		internal virtual int GetObjectCount() {
			return fanoutTable[FANOUT - 1];
		}

		internal virtual void ReadOidAt(int position, MutableObjectId output) {
			int b = FindBucket(position);
			int bucketStart = b == 0 ? 0 : fanoutTable[b - 1];
			output.FromRaw(oidBuckets[b], (position - bucketStart) * hashLength);
		}
	}

	/*
	 * Iterates over a single midx
	 */
	internal class LocalMidxIterator : MultiPackIndex.MidxIterator {
		internal readonly MultiPackIndexV1 midx;

		internal int position;

		internal readonly MultiPackIndex.MutableEntry entry;

		/*
		 * Iterator over a single idx (ignoring the bse)
		 *
		 * @param midx
		 *            the midx to iterate
		 */
		internal LocalMidxIterator(MultiPackIndexV1 midx) {
			this.midx = midx;
			this.entry = new MultiPackIndex.MutableEntry();
		}

		public virtual bool HasNext() {
			return position < midx.idx.GetObjectCount();
		}

		public virtual MultiPackIndex.MutableEntry Next() {
			MultiPackIndex.MutableEntry current = Peek();
			position++;
			return current;
		}

		public virtual MultiPackIndex.MutableEntry Peek() {
			midx.idx.ReadOidAt(position, entry.oid);
			midx.offsets.GetObjectOffset(position, entry.packOffset);
			return entry;
		}

		public virtual List<string> GetPackNames() {
			return Arrays.AsList<string>(midx.GetPackNames());
		}

		public virtual void Reset() {
			position = 0;
		}
	}

	internal class ReverseIndex {
		internal readonly byte[] bitmappedPackfiles;

		internal readonly byte[] bitmapPackOrder;

		internal readonly MultiPackIndexV1.OffsetLookup offsets;

		internal readonly MultiPackIndexV1.OidLookup oids;

		internal ReverseIndex(byte[] bitmapPackOrder, MultiPackIndexV1.OidLookup oids, MultiPackIndexV1.OffsetLookup offsets, byte[] bitmappedPackfiles) {
			this.bitmappedPackfiles = bitmappedPackfiles;
			this.bitmapPackOrder = bitmapPackOrder;
			this.oids = oids;
			this.offsets = offsets;
		}

		public virtual int FindBitmapPosition(MultiPackIndex.PackOffset po) {
			if (bitmapPackOrder == null || bitmappedPackfiles == null) {
				return -1;
			}
			/*
			 * Bitmapped Packfiles (ID: {'B', 'T', 'M', 'P'}) Stores a table of
			 * two 4-byte unsigned integers in network order. Each table entry
			 * corresponds to a single pack (in the order that they appear above
			 * in the `PNAM` chunk). The values for each table entry are as
			 * follows: - The first bit position (in pseudo-pack order, see
			 * below) to contain an object from that pack. - The number of bits
			 * whose objects are selected from that pack.
			 */
			int packStartBit = NB.DecodeInt32(bitmappedPackfiles, po.GetPackId() * 8);
			int packBitLength = NB.DecodeInt32(bitmappedPackfiles, (po.GetPackId() * 8) + 4);
			return BinarySearch(packStartBit, packStartBit + packBitLength, po);
		}

		internal int BinarySearch(int start, int end, MultiPackIndex.PackOffset needle) {
			MultiPackIndex.PackOffset result = new MultiPackIndex.PackOffset();
			int low = start;
			int high = end;
			while (low < high) {
				int mid = (low + high) >>> 1;
				int midxPosition = NB.DecodeInt32(bitmapPackOrder, mid * 4);
				offsets.GetObjectOffset(midxPosition, result);
				int cmp = needle.CompareTo(result);
				if (cmp < 0) {
					high = mid;
				}
				else if (cmp == 0) {
					return mid;
				}
				else {
					low = mid + 1;
				}
			}
			return -1;
		}

		public virtual ObjectId GetObjectId(int bitmapPosition) {
			if (bitmapPackOrder == null) {
				return null;
			}
			int midxPosition = NB.DecodeInt32(bitmapPackOrder, bitmapPosition * 4);
			return oids.GetObjectAt(midxPosition);
		}

		public virtual long GetMemorySize() {
			return (long)MultiPackIndexV1.ByteArrayLengh(bitmapPackOrder) + MultiPackIndexV1.ByteArrayLengh(bitmappedPackfiles);
		}
	}

	global::Sharpen.Iterator<MultiPackIndex.MutableEntry> Iterable<MultiPackIndex.MutableEntry>.Iterator() {
		return Iterator();
	}
}
