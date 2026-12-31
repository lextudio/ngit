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

/// <summary>
/// Equivalence function for a <see cref="Sequence"/> compared by
/// difference algorithm.
/// </summary>
/// <typeparam name="S">type of sequence the comparator supports.</typeparam>
/// <remarks>
/// <para>
/// Difference algorithms can use a comparator to compare portions of two
/// sequences and discover the minimal edits required to transform from one
/// sequence to the other sequence.
/// </para><para>
/// Indexes within a sequence are zero-based.</para>
/// </remarks>
public abstract class SequenceComparator<S> where S : Sequence {
	/// <summary>
	/// Compare two items to determine if they are equivalent.
	///
	/// It is permissible to compare sequence <c>a</c> with itself (by passing
	/// <c>a</c> again in position <c>b</c>).
	/// </summary>
	/// <param name="a">the first sequence.</param>
	/// <param name="ai">item of <c>ai</c> to compare.</param>
	/// <param name="b">the second sequence.</param>
	/// <param name="bi">item of <c>bi</c> to compare.</param>
	/// <returns>
	/// true if the two items are identical according to this function's
	///         equivalence rule.
	/// </returns>
	public abstract bool Equals(S a, int ai, S b, int bi);

	/// <summary>
	/// Get a hash value for an item in a sequence.
	///
	/// If two items are equal according to this comparator's
	/// <see cref="SequenceComparator{S}.Equals"/> method, then this hash
	/// method must produce the same integer result for both items.
	///
	/// It is not required for two items to have different hash values if they
	/// are unequal according to the <c>equals()</c> method.
	/// </summary>
	/// <param name="seq">the sequence.</param>
	/// <param name="ptr">the item to obtain the hash for.</param>
	/// <returns>hash the hash value.</returns>
	public abstract int Hash(S seq, int ptr);

	/// <summary>
	/// Modify the edit to remove common leading and trailing items.
	///
	/// The supplied edit <c>e</c> is reduced in size by moving the beginning A
	/// and B points so the edit does not cover any items that are in common
	/// between the two sequences. The ending A and B points are also shifted to
	/// remove common items from the end of the region.
	/// </summary>
	/// <param name="a">the first sequence.</param>
	/// <param name="b">the second sequence.</param>
	/// <param name="e">the edit to start with and update.</param>
	/// <returns>
	/// <c>e</c> if it was updated in-place, otherwise a new edit
	///         containing the reduced region.
	/// </returns>
	public virtual Edit ReduceCommonStartEnd(S a, S b, Edit e) {
		// Skip over items that are common at the start.
		//
		while (e.beginA < e.endA && e.beginB < e.endB && Equals(a, e.beginA, b, e.beginB)) {
			e.beginA++;
			e.beginB++;
		}
		// Skip over items that are common at the end.
		//
		while (e.beginA < e.endA && e.beginB < e.endB && Equals(a, e.endA - 1, b, e.endB - 1)) {
			e.endA--;
			e.endB--;
		}
		return e;
	}
}
