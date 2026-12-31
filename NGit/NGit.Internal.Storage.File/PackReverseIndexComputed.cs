/*
 * Copyright (C) 2023, Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using IntList = NGit.Util.IntList;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;

/// <summary>
/// Reverse index for forward pack index which is computed from the forward pack
/// index.
/// </summary>
/// <remarks>Creating an instance uses bucket sort on the entries in the forward index.</remarks>
internal sealed class PackReverseIndexComputed : IPackReverseIndex {
	/// <summary>Index we were created from, and that has our ObjectId data.</summary>
	private readonly IPackIndex index;

	/// <summary>
	/// The difference in offset between the start of an offset bucket and the
	/// start of its succeeding bucket.
	/// </summary>
	private readonly long bucketSize;

	/// <summary>The indexes into indexPosInOffsetOrder at which the next bucket starts.</summary>
	/// <remarks>
	/// <para>
	/// For example, given offset o (and therefore bucket = o / bucketSize), the
	/// indexPos corresponding to o will be contained in the range
	/// indexPosInOffsetOrder[nextBucketStart[bucket - 1]] inclusive to
	/// indexPosInOffsetOrder[nextBucketStart[bucket]] exclusive.
	/// </para><para>
	/// This range information can speed up #binarySearch by identifying the
	/// relevant bucket and only searching within its range.
	/// </para><para>
	/// See <c>binarySearch</c></para>
	/// </remarks>
	private readonly int[] nextBucketStart;

	/// <summary>Mapping from indices in offset order to indices in SHA-1 order.</summary>
	private readonly int[] indexPosInOffsetOrder;

	/// <summary>
	/// Create reverse index from straight/forward pack index, by indexing all
	/// its entries.
	/// </summary>
	/// <param name="packIndex">forward index - entries to (reverse) index.</param>
	internal PackReverseIndexComputed(IPackIndex packIndex) {
		index = packIndex;
		long rawCnt = index.GetObjectCount();
		if (rawCnt + 1 > Integer.MAX_VALUE) {
			throw new System.ArgumentException(JGitText.Get().hugeIndexesAreNotSupportedByJgitYet);
		}
		int cnt = (int)rawCnt;
		if (cnt == 0) {
			bucketSize = Long.MAX_VALUE;
			nextBucketStart = new int[1];
			indexPosInOffsetOrder = new int[0];
			return;
		}
		// Sort the index positions according to the corresponding pack offsets.
		// Use bucket sort since the offsets are somewhat uniformly distributed
		// over the range (0, pack size).
		long[] offsetsInIndexOrder = new long[cnt];
		long maxOffset = 0;
		int i = 0;
		foreach (IPackIndex.MutableEntry entry in index) {
			long offset = entry.Offset;
			offsetsInIndexOrder[i++] = offset;
			if (offset > maxOffset) {
				maxOffset = offset;
			}
		}
		bucketSize = maxOffset / cnt + 1;
		// The values in each bucket, stored as a linked list. Given a bucket,
		// headValues[bucket] contains the first value,
		// furtherValues[headValues[bucket]] contains the second,
		// furtherValues[furtherValues[headValues[bucket]]] the third, and so
		// on. The linked list stops when a value is 0. The values themselves
		// are shifted index positions. There won't be any
		// collisions because every index position is unique.
		int[] headValues = new int[cnt];
		int[] furtherValues = new int[cnt + 1];
		for (int indexPos = 0; indexPos < cnt; indexPos++) {
			// The offset determines which bucket this index position falls
			// into, since the goal is sort into offset order.
			long offset = offsetsInIndexOrder[indexPos];
			int bucket = (int)(offset / bucketSize);
			// Store the index positions as 1-indexed so that default
			// initialized value 0 can be interpreted as the end of the bucket
			// values.
			int asBucketValue = indexPos + 1;
			// If there is an existing value in this bucket, push the value to
			// the front of the linked list.
			int current = headValues[bucket];
			headValues[bucket] = asBucketValue;
			furtherValues[asBucketValue] = current;
		}
		int nthByOffset = 0;
		indexPosInOffsetOrder = new int[cnt];
		nextBucketStart = headValues;
		// Reuse the allocation
		IntList bucketBuffer = new IntList();
		for (int bi = 0; bi < headValues.Length; bi++) {
			bucketBuffer.Clear();
			for (int vi = headValues[bi]; vi > 0; vi = furtherValues[vi]) {
				bucketBuffer.Add(vi - 1);
			}
			bucketBuffer.Sort(new IntList.IntComparatorLambda((a, b) => Long.Compare(offsetsInIndexOrder[a], offsetsInIndexOrder[b])));
			for (int j = 0; j < bucketBuffer.Size(); j++) {
				indexPosInOffsetOrder[nthByOffset++] = bucketBuffer.Get(j);
			}
			nextBucketStart[bi] = nthByOffset;
		}
	}

	public void VerifyPackChecksum(string packFilePath) {
		// There is no file with a checksum.
	}

	public ObjectId FindObject(long offset) {
		int ith = BinarySearch(offset);
		if (ith < 0) {
			return null;
		}
		return index.GetObjectId(indexPosInOffsetOrder[ith]);
	}

	public long FindNextOffset(long offset, long maxOffset) {
		int ith = BinarySearch(offset);
		if (ith < 0) {
			throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().cantFindObjectInReversePackIndexForTheSpecifiedOffset, Long.ValueOf(offset)));
		}
		if (ith + 1 == indexPosInOffsetOrder.Length) {
			return maxOffset;
		}
		return index.GetOffset(indexPosInOffsetOrder[ith + 1]);
	}

	public int FindPosition(long offset) {
		return BinarySearch(offset);
	}

	private int BinarySearch(long offset) {
		int bucket = (int)(offset / bucketSize);
		int low = bucket == 0 ? 0 : nextBucketStart[bucket - 1];
		int high = nextBucketStart[bucket];
		while (low < high) {
			int mid = (low + high) >>> 1;
			long o = index.GetOffset(indexPosInOffsetOrder[mid]);
			if (offset < o) {
				high = mid;
			}
			else if (offset == o) {
				return mid;
			}
			else {
				low = mid + 1;
			}
		}
		return -1;
	}

	public ObjectId FindObjectByPosition(int nthPosition) {
		return index.GetObjectId(indexPosInOffsetOrder[nthPosition]);
	}
}
