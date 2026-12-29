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

/*
 * Wrap another comparator for use with
 * {@link org.eclipse.jgit.diff.Subsequence}.
 * <p>
 * This comparator acts as a proxy for the real comparator, translating element
 * indexes on the fly by adding the subsequence's begin offset to them.
 * Comparators of this type must be used with a
 * {@link org.eclipse.jgit.diff.Subsequence}.
 *
 * @param <S>
 *            the base sequence type.
 */
public sealed class SubsequenceComparator<S> : SequenceComparator<Subsequence<S>> where S : Sequence {
	internal readonly SequenceComparator<S> cmp;

	/*
	 * Construct a comparator wrapping another comparator.
	 *
	 * @param cmp
	 *            the real comparator.
	 */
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
