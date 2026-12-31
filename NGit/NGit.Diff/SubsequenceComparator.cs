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
/// Wrap another comparator for use with
/// <see cref="Subsequence{S}"/>.
/// </summary>
/// <typeparam name="S">the base sequence type.</typeparam>
/// <remarks>
/// This comparator acts as a proxy for the real comparator, translating element
/// indexes on the fly by adding the subsequence's begin offset to them.
/// Comparators of this type must be used with a
/// <see cref="Subsequence{S}"/>.
/// </remarks>
public sealed class SubsequenceComparator<S> : SequenceComparator<Subsequence<S>> where S : Sequence {
	internal readonly SequenceComparator<S> cmp;

	/// <summary>Construct a comparator wrapping another comparator.</summary>
	/// <param name="cmp">the real comparator.</param>
	public SubsequenceComparator(SequenceComparator<S> cmp) {
		this.cmp = cmp;
	}

	public override bool Equals(Subsequence<S> a, int ai, Subsequence<S> b, int bi) {
		return cmp.Equals(a.@base, ai + a.begin, b.@base, bi + b.begin);
	}

	public override int Hash(Subsequence<S> seq, int ptr) {
		return cmp.Hash(seq.@base, ptr + seq.begin);
	}
}
