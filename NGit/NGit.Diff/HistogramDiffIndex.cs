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

/*
 * Support {@link HistogramDiff} by computing occurrence counts of elements.
 * <p>
 * Each element in the range being considered is put into a hash table, tracking
 * the number of times that distinct element appears in the sequence. Once all
 * elements have been inserted from sequence A, each element of sequence B is
 * probed in the hash table and the longest common subsequence with the lowest
 * occurrence count in A is used as the result.
 *
 * @param <S>
 *            type of the base sequence.
 */
internal sealed class HistogramDiffIndex<S> where S : Sequence {
	internal readonly int maxChainLength;

	internal readonly HashedSequenceComparator<S> cmp;

	internal readonly HashedSequence<S> a;

	internal readonly HashedSequence<S> b;

	internal readonly Edit region;

	/* Keyed by {@link #hash(HashedSequence, int)} for {@link #recs} index. */
	internal readonly int[] table;

	/* Number of low bits to discard from a key to index {@link #table}. */
	internal readonly int keyShift;

	/*
	 * Describes a unique element in sequence A.
	 *
	 * The records in this table are actually 3-tuples of:
	 * <ul>
	 * <li>index of next record in this table that has same hash code</li>
	 * <li>index of first element in this occurrence chain</li>
	 * <li>occurrence count for this element (length of locs list)</li>
	 * </ul>
	 *
	 * The occurrence count is capped at {@link #MAX_CNT}, as the field is only
	 * a few bits wide. Elements that occur more frequently will have their
	 * count capped.
	 */
	internal long[] recs;

	/* Number of elements in {@link #recs}; also is the unique element count. */
	internal int recCnt;

	/*
	 * For {@code ptr}, {@code next[ptr - ptrShift]} has subsequent index.
	 *
	 * For the sequence element {@code ptr}, the value stored at location
	 * {@code next[ptr - ptrShift]} is the next occurrence of the exact same
	 * element in the sequence.
	 *
	 * Chains always run from the lowest index to the largest index. Therefore
	 * the array will store {@code next[1] = 2}, but never {@code next[2] = 1}.
	 * This allows a chain to terminate with {@code 0}, as {@code 0} would never
	 * be a valid next element.
	 *
	 * The array is sized to be {@code region.getLengthA()} and element indexes
	 * are converted to array indexes by subtracting {@link #ptrShift}, which is
	 * just a cached version of {@code region.beginA}.
	 */
	internal int[] next;

	/*
	 * For element {@code ptr} in A, index of the record in {@link #recs} array.
	 *
	 * The record at {@code recs[recIdx[ptr - ptrShift]]} is the record
	 * describing all occurrences of the element appearing in sequence A at
	 * position {@code ptr}. The record is needed to get the occurrence count of
	 * the element, or to locate all other occurrences of that element within
	 * sequence A. This index provides constant-time access to the record, and
	 * avoids needing to scan the hash chain.
	 */
	internal int[] recIdx;

	/* Value to subtract from element indexes to key {@link #next} array. */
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
		if (region.endA >= HistogramDiffIndex.MAX_PTR) {
			throw new System.ArgumentException(JGitText.Get().sequenceTooLargeForDiffAlgorithm);
		}
		int sz = r.GetLengthA();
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
					if (HistogramDiffIndex.MAX_CNT < newCnt) {
						newCnt = HistogramDiffIndex.MAX_CNT;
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
				int sz = JavaMath.Min(recs.Length << 1, 1 + region.GetLengthA());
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
				if (lcs.GetLengthA() < ae - @as || rc < cnt) {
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
	internal const int REC_NEXT_SHIFT = 28 + 8;

	internal const int REC_PTR_SHIFT = 8;

	internal const int REC_PTR_MASK = (1 << 28) - 1;

	internal const int REC_CNT_MASK = (1 << 8) - 1;

	internal const int MAX_PTR = HistogramDiffIndex.REC_PTR_MASK;

	internal const int MAX_CNT = (1 << 8) - 1;

	internal static long RecCreate(int next, int ptr, int cnt) {
		return ((long)next << HistogramDiffIndex.REC_NEXT_SHIFT) | ((long)ptr << HistogramDiffIndex.REC_PTR_SHIFT) | cnt;
	}

	internal static int RecNext(long rec) {
		return (int)(rec >>> HistogramDiffIndex.REC_NEXT_SHIFT);
	}

	internal static int RecPtr(long rec) {
		return ((int)(rec >>> HistogramDiffIndex.REC_PTR_SHIFT)) & HistogramDiffIndex.REC_PTR_MASK;
	}

	internal static int RecCnt(long rec) {
		return ((int)rec) & HistogramDiffIndex.REC_CNT_MASK;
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
