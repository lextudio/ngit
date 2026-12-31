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

/// <summary>Compares two sequences primarily based upon hash codes.</summary>
public abstract class LowLevelDiffAlgorithm : DiffAlgorithm {
	public override EditList DiffNonCommon<S>(SequenceComparator<S> cmp, S a, S b) {
		HashedSequencePair<S> p = new HashedSequencePair<S>(cmp, a, b);
		HashedSequenceComparator<S> hc = p.Comparator;
		HashedSequence<S> ha = p.A;
		HashedSequence<S> hb = p.B;
		p = null;
		EditList res = new EditList();
		Edit region = new Edit(0, a.Size(), 0, b.Size());
		DiffNonCommon<S>(res, hc, ha, hb, region);
		return res;
	}

	/// <summary>
	/// Compare two sequences and identify a list of edits between them.
	///
	/// This method should be invoked only after the two sequences have been
	/// proven to have no common starting or ending elements. The expected
	/// elimination of common starting and ending elements is automatically
	/// performed by the <see cref="DiffAlgorithm.Diff"/>
	/// method, which invokes this method using
	/// <see cref="Subsequence{S}"/>s.
	/// </summary>
	/// <typeparam name="S">type of Sequence compared</typeparam>
	/// <param name="edits">result list to append the region's edits onto.</param>
	/// <param name="cmp">the comparator supplying the element equivalence function.</param>
	/// <param name="a">
	/// the first (also known as old or pre-image) sequence. Edits
	///            returned by this algorithm will reference indexes using the
	///            'A' side: <see cref="Edit.BeginA"/>,
	///            <see cref="Edit.EndA"/>.
	/// </param>
	/// <param name="b">
	/// the second (also known as new or post-image) sequence. Edits
	///            returned by this algorithm will reference indexes using the
	///            'B' side: <see cref="Edit.BeginB"/>,
	///            <see cref="Edit.EndB"/>.
	/// </param>
	/// <param name="region">the region being compared within the two sequences.</param>
	public abstract void DiffNonCommon<S>(EditList edits, HashedSequenceComparator<S> cmp, HashedSequence<S> a, HashedSequence<S> b, Edit region) where S : Sequence;
}
