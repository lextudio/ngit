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
/// Wraps a <see cref="Sequence"/> to have a narrower range of
/// elements.
/// </summary>
/// <typeparam name="S">the base sequence type.</typeparam>
/// <remarks>
/// This sequence acts as a proxy for the real sequence, translating element
/// indexes on the fly by adding <c>begin</c> to them. Sequences of this type
/// must be used with a <see cref="SubsequenceComparator{S}"/>.
/// </remarks>
public sealed class Subsequence<S> : Sequence where S : Sequence {
	internal readonly S @base;

	internal readonly int begin;

	internal readonly int size;

	/// <summary>
	/// Construct a subset of another sequence.
	///
	/// The size of the subsequence will be <c>end - begin</c>.
	/// </summary>
	/// <param name="base">the real sequence.</param>
	/// <param name="begin">
	/// First element index of <c>base</c> that will be part of this
	///            new subsequence. The element at <c>begin</c> will be this
	///            sequence's element 0.
	/// </param>
	/// <param name="end">
	/// One past the last element index of <c>base</c> that will be
	///            part of this new subsequence.
	/// </param>
	public Subsequence(S @base, int begin, int end) {
		this.@base = @base;
		this.begin = begin;
		this.size = end - begin;
	}

	public override int Size() {
		return size;
	}
}

public static class Subsequence {
	/// <summary>Construct a subsequence around the A region/base sequence.</summary>
	/// <typeparam name="S">type of returned Sequence</typeparam>
	/// <param name="a">the A sequence.</param>
	/// <param name="region">the region of <c>a</c> to create a subsequence around.</param>
	/// <returns>subsequence of <c>base</c> as described by A in <c>region</c>.</returns>
	public static Subsequence<S> A<S>(S a, Edit region) where S : Sequence {
		return new Subsequence<S>(a, region.beginA, region.endA);
	}

	/// <summary>Construct a subsequence around the B region/base sequence.</summary>
	/// <typeparam name="S">type of returned Sequence</typeparam>
	/// <param name="b">the B sequence.</param>
	/// <param name="region">the region of <c>b</c> to create a subsequence around.</param>
	/// <returns>subsequence of <c>base</c> as described by B in <c>region</c>.</returns>
	public static Subsequence<S> B<S>(S b, Edit region) where S : Sequence {
		return new Subsequence<S>(b, region.beginB, region.endB);
	}

	/// <summary>Adjust the Edit to reflect positions in the base sequence.</summary>
	/// <typeparam name="S">type of returned Sequence</typeparam>
	/// <param name="e">
	/// edit to adjust in-place. Prior to invocation the indexes are
	///            in terms of the two subsequences; after invocation the indexes
	///            are in terms of the base sequences.
	/// </param>
	/// <param name="a">the A sequence.</param>
	/// <param name="b">the B sequence.</param>
	public static void ToBase<S>(Edit e, Subsequence<S> a, Subsequence<S> b) where S : Sequence {
		e.beginA += a.begin;
		e.endA += a.begin;
		e.beginB += b.begin;
		e.endB += b.begin;
	}

	/// <summary>Adjust the Edits to reflect positions in the base sequence.</summary>
	/// <typeparam name="S">type of returned Sequence</typeparam>
	/// <param name="edits">
	/// edits to adjust in-place. Prior to invocation the indexes are
	///            in terms of the two subsequences; after invocation the indexes
	///            are in terms of the base sequences.
	/// </param>
	/// <param name="a">the A sequence.</param>
	/// <param name="b">the B sequence.</param>
	/// <returns>always <c>edits</c> (as the list was updated in-place).</returns>
	public static EditList ToBase<S>(EditList edits, Subsequence<S> a, Subsequence<S> b) where S : Sequence {
		foreach (Edit e in edits) {
			Subsequence.ToBase<S>(e, a, b);
		}
		return edits;
	}
}
