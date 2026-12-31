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

/// <summary>An extended form of Bram Cohen's patience diff algorithm.</summary>
/// <remarks>
/// <para>
/// This implementation was derived by using the 4 rules that are outlined in
/// Bram Cohen's <see href="http://bramcohen.livejournal.com/73318.html">blog</see>,
/// and then was further extended to support low-occurrence common elements.
/// </para><para>
/// The basic idea of the algorithm is to create a histogram of occurrences for
/// each element of sequence A. Each element of sequence B is then considered in
/// turn. If the element also exists in sequence A, and has a lower occurrence
/// count, the positions are considered as a candidate for the longest common
/// subsequence (LCS). After scanning of B is complete the LCS that has the
/// lowest number of occurrences is chosen as a split point. The region is split
/// around the LCS, and the algorithm is recursively applied to the sections
/// before and after the LCS.
/// </para><para>
/// By always selecting a LCS position with the lowest occurrence count, this
/// algorithm behaves exactly like Bram Cohen's patience diff whenever there is a
/// unique common element available between the two sequences. When no unique
/// elements exist, the lowest occurrence element is chosen instead. This offers
/// more readable diffs than simply falling back on the standard Myers' O(ND)
/// algorithm would produce.
/// </para><para>
/// To prevent the algorithm from having an O(N^2) running time, an upper limit
/// on the number of unique elements in a histogram bucket is configured by
/// <see cref="HistogramDiff.SetMaxChainLength"/>. If sequence A has more than this many
/// elements that hash into the same hash bucket, the algorithm passes the region
/// to <see cref="HistogramDiff.SetFallbackAlgorithm"/>. If no fallback algorithm is
/// configured, the region is emitted as a replace edit.
/// </para><para>
/// During scanning of sequence B, any element of A that occurs more than
/// <see cref="HistogramDiff.SetMaxChainLength"/> times is never considered for an LCS match
/// position, even if it is common between the two sequences. This limits the
/// number of locations in sequence A that must be considered to find the LCS,
/// and helps maintain a lower running time bound.
/// </para><para>
/// So long as <see cref="HistogramDiff.SetMaxChainLength"/> is a small constant (such as 64),
/// the algorithm runs in O(N * D) time, where N is the sum of the input lengths
/// and D is the number of edits in the resulting EditList. If the supplied
/// <see cref="SequenceComparator{S}"/> has a good hash function,
/// this implementation typically out-performs
/// <see cref="MyersDiff{S}"/>, even though its theoretical running
/// time is the same.
/// </para><para>
/// This implementation has an internal limitation that prevents it from handling
/// sequences with more than 268,435,456 (2^28) elements.</para>
/// </remarks>
public class HistogramDiff : LowLevelDiffAlgorithm {
	/// <summary>Algorithm to use when there are too many element occurrences.</summary>
	internal DiffAlgorithm fallback = MyersDiff.INSTANCE;

	/// <summary>
	/// Maximum number of positions to consider for a given element hash.
	///
	/// All elements with the same hash are stored into a single chain. The chain
	/// size is capped to ensure search is linear time at O(len_A + len_B) rather
	/// than quadratic at O(len_A * len_B).
	/// </summary>
	internal int maxChainLength = 64;

	/// <summary>Set the algorithm used when there are too many element occurrences.</summary>
	/// <param name="alg">
	/// the secondary algorithm. If null the region will be denoted as
	///            a single REPLACE block.
	/// </param>
	public virtual void SetFallbackAlgorithm(DiffAlgorithm alg) {
		fallback = alg;
	}

	/// <summary>
	/// Maximum number of positions to consider for a given element hash.
	///
	/// All elements with the same hash are stored into a single chain. The chain
	/// size is capped to ensure search is linear time at O(len_A + len_B) rather
	/// than quadratic at O(len_A * len_B).
	/// </summary>
	/// <param name="maxLen">new maximum length.</param>
	public virtual void SetMaxChainLength(int maxLen) {
		maxChainLength = maxLen;
	}

	public override void DiffNonCommon<S>(EditList edits, HashedSequenceComparator<S> cmp, HashedSequence<S> a, HashedSequence<S> b, Edit region) {
		(new HistogramDiff.State<S>(this, edits, cmp, a, b)).DiffRegion(region);
	}

	internal class State<S> where S : Sequence {
		internal readonly HashedSequenceComparator<S> cmp;

		internal readonly HashedSequence<S> a;

		internal readonly HashedSequence<S> b;

		internal readonly List<Edit> queue = new ArrayList<Edit>();

		/// <summary>Result edits we have determined that must be made to convert a to b.</summary>
		internal readonly EditList edits;

		internal State(HistogramDiff outer_, EditList edits, HashedSequenceComparator<S> cmp, HashedSequence<S> a, HashedSequence<S> b) {
			this.outer_ = outer_;
			this.cmp = cmp;
			this.a = a;
			this.b = b;
			this.edits = edits;
		}

		internal virtual void DiffRegion(Edit r) {
			DiffReplace(r);
			while (!queue.IsEmpty()) {
				Diff(queue.Remove(queue.Size() - 1));
			}
		}

		internal void DiffReplace(Edit r) {
			Edit lcs = (new HistogramDiffIndex<S>(outer_.maxChainLength, cmp, a, b, r)).FindLongestCommonSequence();
			if (lcs != null) {
				// If we were given an edit, we can prove a result here.
				//
				if (lcs.IsEmpty) {
					// An empty edit indicates there is nothing in common.
					// Replace the entire region.
					//
					edits.Add(r);
				}
				else {
					queue.Add(r.After(lcs));
					queue.Add(r.Before(lcs));
				}
			}
			else if (outer_.fallback is LowLevelDiffAlgorithm) {
				LowLevelDiffAlgorithm fb = (LowLevelDiffAlgorithm)outer_.fallback;
				fb.DiffNonCommon<S>(edits, cmp, a, b, r);
			}
			else if (outer_.fallback != null) {
				SubsequenceComparator<HashedSequence<S>> cs = Subcmp();
				Subsequence<HashedSequence<S>> @as = Subsequence.A<HashedSequence<S>>(a, r);
				Subsequence<HashedSequence<S>> bs = Subsequence.B<HashedSequence<S>>(b, r);
				EditList res = outer_.fallback.DiffNonCommon<Subsequence<HashedSequence<S>>>(cs, @as, bs);
				edits.AddAll(Subsequence.ToBase<HashedSequence<S>>(res, @as, bs));
			}
			else {
				edits.Add(r);
			}
		}

		internal void Diff(Edit r) {
			switch (r.GetType().Ordinal()) {
			case 0 /* INSERT */:
			case 1 /* DELETE */:
				edits.Add(r);
				break;
			case 2 /* REPLACE */:
				if (r.LengthA == 1 && r.LengthB == 1) {
					edits.Add(r);
				}
				else {
					DiffReplace(r);
				}
				break;
			case 3 /* EMPTY */:
			default:
				throw new System.InvalidOperationException();
			}
		}

		internal SubsequenceComparator<HashedSequence<S>> Subcmp() {
			return new SubsequenceComparator<HashedSequence<S>>(cmp);
		}

		internal readonly HistogramDiff outer_;
	}
}
