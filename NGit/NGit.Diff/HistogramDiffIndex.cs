/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Diff;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>Support <see cref="HistogramDiff"/> by computing occurrence counts of elements.</summary>
/// <typeparam name="S">type of the base sequence.</typeparam>
/// <remarks>
/// Each element in the range being considered is put into a hash table, tracking
/// the number of times that distinct element appears in the sequence. Once all
/// elements have been inserted from sequence A, each element of sequence B is
/// probed in the hash table and the longest common subsequence with the lowest
/// occurrence count in A is used as the result.
/// </remarks>
internal sealed class HistogramDiffIndex<S> where S : Sequence {
	internal readonly int maxChainLength;

	internal readonly HashedSequenceComparator<S> cmp;

	internal readonly HashedSequence<S> a;

	internal readonly HashedSequence<S> b;

	internal readonly Edit region;

	/// <summary>Keyed by <c>hash(HashedSequence, int)</c> for <c>recs</c> index.</summary>
	internal readonly int[] table;

	/// <summary>Number of low bits to discard from a key to index <c>table</c>.</summary>
	internal readonly int keyShift;

	/// <summary>
	/// Describes a unique element in sequence A.
	///
	/// The records in this table are actually 3-tuples of:
	/// </summary>
	/// <remarks>
	/// <list type="bullet">
	/// <item><description>index of next record in this table that has same hash code</description></item>
	/// <item><description>index of first element in this occurrence chain</description></item>
	/// <item><description>occurrence count for this element (length of locs list)</description></item>
	/// </list>
	///
	/// The occurrence count is capped at <c>MAX_CNT</c>, as the field is only
	/// a few bits wide. Elements that occur more frequently will have their
	/// count capped.
	/// </remarks>
	internal long[] recs;

	/// <summary>Number of elements in <c>recs</c>; also is the unique element count.</summary>
	internal int recCnt;

	/// <summary>
	/// For <c>ptr</c>, <c>next[ptr - ptrShift]</c> has subsequent index.
	///
	/// For the sequence element <c>ptr</c>, the value stored at location
	/// <c>next[ptr - ptrShift]</c> is the next occurrence of the exact same
	/// element in the sequence.
	///
	/// Chains always run from the lowest index to the largest index. Therefore
	/// the array will store <c>next[1] = 2</c>, but never <c>next[2] = 1</c>.
	/// This allows a chain to terminate with <c>0</c>, as <c>0</c> would never
	/// be a valid next element.
	///
	/// The array is sized to be <c>region.getLengthA()</c> and element indexes
	/// are converted to array indexes by subtracting <c>ptrShift</c>, which is
	/// just a cached version of <c>region.beginA</c>.
	/// </summary>
	internal int[] next;

	/// <summary>
	/// For element <c>ptr</c> in A, index of the record in <c>recs</c> array.
	///
	/// The record at <c>recs[recIdx[ptr - ptrShift]]</c> is the record
	/// describing all occurrences of the element appearing in sequence A at
	/// position <c>ptr</c>. The record is needed to get the occurrence count of
	/// the element, or to locate all other occurrences of that element within
	/// sequence A. This index provides constant-time access to the record, and
	/// avoids needing to scan the hash chain.
	/// </summary>
	internal int[] recIdx;

	/// <summary>Value to subtract from element indexes to key <c>next</c> array.</summary>
	internal int ptrShift;

	internal Edit lcs;

	internal int cnt;

	internal bool hasCommon;

	internal HistogramDiffIndex(int maxChainLength, HashedSequenceComparator<S> cmp, HashedSequence<S> a, HashedSequence<S> b, Edit r) {
		this.maxChainLength = maxChainLength;
		this.cmp = cmp;
		this.a = a;
		this.b = b;
		this.region = r;
		if (region.endA >= HistogramDiffIndex.MaxPtr) {
			throw new System.ArgumentException(JGitText.Get().sequenceTooLargeForDiffAlgorithm);
		}
		int sz = r.LengthA;
		int tableBits = HistogramDiffIndex.TableBits(sz);
		table = new int[1 << tableBits];
		keyShift = 32 - tableBits;
		ptrShift = r.beginA;
		recs = new long[JavaMath.Max(4, sz >>> 3)];
		next = new int[sz];
		recIdx = new int[sz];
	}

	internal Edit FindLongestCommonSequence() {
		if (!ScanA()) {
			return null;
		}
		lcs = new Edit(0, 0);
		cnt = maxChainLength + 1;
		for (int bPtr = region.beginB; bPtr < region.endB; ) {
			bPtr = TryLongestCommonSequence(bPtr);
		}
		return hasCommon && maxChainLength < cnt ? null : lcs;
	}

	internal bool ScanA() {
		// Scan the elements backwards, inserting them into the hash table
		// as we go. Going in reverse places the earliest occurrence of any
		// element at the start of the chain, so we consider earlier matches
		// before later matches.
		//
		for (int ptr = region.endA - 1; region.beginA <= ptr; ptr--) {
			int tIdx = Hash(a, ptr);
			int chainLen = 0;
			for (int rIdx = table[tIdx]; rIdx != 0; ) {
				long rec = recs[rIdx];
				if (cmp.Equals(a, HistogramDiffIndex.RecPtr(rec), a, ptr)) {
					// ptr is identical to another element. Insert it onto
					// the front of the existing element chain.
					//
					int newCnt = HistogramDiffIndex.RecCnt(rec) + 1;
					if (HistogramDiffIndex.MaxCnt < newCnt) {
						newCnt = HistogramDiffIndex.MaxCnt;
					}
					recs[rIdx] = HistogramDiffIndex.RecCreate(HistogramDiffIndex.RecNext(rec), ptr, newCnt);
					next[ptr - ptrShift] = HistogramDiffIndex.RecPtr(rec);
					recIdx[ptr - ptrShift] = rIdx;
					goto SCAN_continue;
				}
				rIdx = HistogramDiffIndex.RecNext(rec);
				chainLen++;
			}
			if (chainLen == maxChainLength) {
				return false;
			}
			// This is the first time we have ever seen this particular
			// element in the sequence. Construct a new chain for it.
			//
			int rIdx_1 = ++recCnt;
			if (rIdx_1 == recs.Length) {
				int sz = JavaMath.Min(recs.Length << 1, 1 + region.LengthA);
				long[] n = new long[sz];
				JavaSystem.Arraycopy(recs, 0, n, 0, recs.Length);
				recs = n;
			}
			recs[rIdx_1] = HistogramDiffIndex.RecCreate(table[tIdx], ptr, 1);
			recIdx[ptr - ptrShift] = rIdx_1;
			table[tIdx] = rIdx_1;
			SCAN_continue: ;
		}
		return true;
	}

	internal int TryLongestCommonSequence(int bPtr) {
		int bNext = bPtr + 1;
		int rIdx = table[Hash(b, bPtr)];
		for (long rec; rIdx != 0; rIdx = HistogramDiffIndex.RecNext(rec)) {
			rec = recs[rIdx];
			// If there are more occurrences in A, don't use this chain.
			if (HistogramDiffIndex.RecCnt(rec) > cnt) {
				if (!hasCommon) {
					hasCommon = cmp.Equals(a, HistogramDiffIndex.RecPtr(rec), b, bPtr);
				}
				continue;
			}
			int @as = HistogramDiffIndex.RecPtr(rec);
			if (!cmp.Equals(a, @as, b, bPtr)) {
				continue;
			}
			hasCommon = true;
			for (; ; ) {
				int np = next[@as - ptrShift];
				int bs = bPtr;
				int ae = @as + 1;
				int be = bs + 1;
				int rc = HistogramDiffIndex.RecCnt(rec);
				while (region.beginA < @as && region.beginB < bs && cmp.Equals(a, @as - 1, b, bs - 1)) {
					@as--;
					bs--;
					if (1 < rc) {
						rc = JavaMath.Min(rc, HistogramDiffIndex.RecCnt(recs[recIdx[@as - ptrShift]]));
					}
				}
				while (ae < region.endA && be < region.endB && cmp.Equals(a, ae, b, be)) {
					if (1 < rc) {
						rc = JavaMath.Min(rc, HistogramDiffIndex.RecCnt(recs[recIdx[ae - ptrShift]]));
					}
					ae++;
					be++;
				}
				if (bNext < be) {
					bNext = be;
				}
				if (lcs.LengthA < ae - @as || rc < cnt) {
					// If this region is the longest, or there are less
					// occurrences of it in A, its now our LCS.
					//
					lcs.beginA = @as;
					lcs.beginB = bs;
					lcs.endA = ae;
					lcs.endB = be;
					cnt = rc;
				}
				// Because we added elements in reverse order index 0
				// cannot possibly be the next position. Its the first
				// element of the sequence and thus would have been the
				// value of as at the start of the TRY_LOCATIONS loop.
				//
				if (np == 0) {
					goto TRY_LOCATIONS_break;
				}
				while (np < ae) {
					// The next location to consider was actually within
					// the LCS we examined above. Don't reconsider it.
					//
					np = next[np - ptrShift];
					if (np == 0) {
						goto TRY_LOCATIONS_break;
					}
				}
				@as = np;
			}
			TRY_LOCATIONS_break: ;
		}
		return bNext;
	}

	internal int Hash(HashedSequence<S> s, int idx) {
		return (cmp.Hash(s, idx) * unchecked((int)0x9e370001)) >>> keyShift;
	}
}

internal static class HistogramDiffIndex {
	[Sharpen.JavaName("REC_NEXT_SHIFT")] internal const int RecNextShift = 28 + 8;

	[Sharpen.JavaName("REC_PTR_SHIFT")] internal const int RecPtrShift = 8;

	[Sharpen.JavaName("REC_PTR_MASK")] internal const int RecPtrMask = (1 << 28) - 1;

	[Sharpen.JavaName("REC_CNT_MASK")] internal const int RecCntMask = (1 << 8) - 1;

	[Sharpen.JavaName("MAX_PTR")] internal const int MaxPtr = HistogramDiffIndex.RecPtrMask;

	[Sharpen.JavaName("MAX_CNT")] internal const int MaxCnt = (1 << 8) - 1;

	internal static long RecCreate(int next, int ptr, int cnt) {
		return ((long)next << HistogramDiffIndex.RecNextShift) | ((long)ptr << HistogramDiffIndex.RecPtrShift) | cnt;
	}

	internal static int RecNext(long rec) {
		return (int)(rec >>> HistogramDiffIndex.RecNextShift);
	}

	internal static int RecPtr(long rec) {
		return ((int)(rec >>> HistogramDiffIndex.RecPtrShift)) & HistogramDiffIndex.RecPtrMask;
	}

	internal static int RecCnt(long rec) {
		return ((int)rec) & HistogramDiffIndex.RecCntMask;
	}

	internal static int TableBits(int sz) {
		int bits = 31 - Integer.NumberOfLeadingZeros(sz);
		if (bits == 0) {
			bits = 1;
		}
		if (1 << bits < sz) {
			bits++;
		}
		return bits;
	}
}
