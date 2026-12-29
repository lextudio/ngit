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
 * {@link org.eclipse.jgit.diff.HashedSequence}.
 * <p>
 * This comparator acts as a proxy for the real comparator, evaluating the
 * cached hash code before testing the underlying comparator's equality.
 * Comparators of this type must be used with a
 * {@link org.eclipse.jgit.diff.HashedSequence}.
 * <p>
 * To construct an instance of this type use
 * {@link org.eclipse.jgit.diff.HashedSequencePair}.
 *
 * @param <S>
 *            the base sequence type.
 */
public sealed class HashedSequenceComparator<S> : SequenceComparator<HashedSequence<S>> where S : Sequence {
	internal readonly SequenceComparator<S> cmp;

	internal HashedSequenceComparator(SequenceComparator<S> cmp) {
		this.cmp = cmp;
	}

	public override bool Equals(HashedSequence<S> a, int ai, HashedSequence<S> b, int bi) {
		return a.hashes[ai] == b.hashes[bi] && cmp.Equals(a.@base, ai, b.@base, bi);
	}

	public override int Hash(HashedSequence<S> seq, int ptr) {
		return seq.hashes[ptr];
	}
}
