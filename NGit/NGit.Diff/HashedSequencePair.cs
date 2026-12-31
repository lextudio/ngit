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
/// Wraps two <see cref="Sequence"/> instances to cache their
/// element hash codes.
/// </summary>
/// <typeparam name="S">the base sequence type.</typeparam>
/// <remarks>
/// This pair wraps two sequences that contain cached hash codes for the input
/// sequences.
/// </remarks>
public class HashedSequencePair<S> where S : Sequence {
	internal readonly SequenceComparator<S> cmp;

	internal readonly S baseA;

	internal readonly S baseB;

	internal HashedSequence<S> cachedA;

	internal HashedSequence<S> cachedB;

	/// <summary>Construct a pair to provide fast hash codes.</summary>
	/// <param name="cmp">the base comparator for the sequence elements.</param>
	/// <param name="a">the A sequence.</param>
	/// <param name="b">the B sequence.</param>
	public HashedSequencePair(SequenceComparator<S> cmp, S a, S b) {
		this.cmp = cmp;
		this.baseA = a;
		this.baseB = b;
	}

	/// <summary>Get comparator</summary>
	/// <value>obtain a comparator that uses the cached hash codes</value>
	public virtual HashedSequenceComparator<S> Comparator => new HashedSequenceComparator<S>(cmp);

	/// <summary>Get A</summary>
	/// <value>wrapper around A that includes cached hash codes</value>
	public virtual HashedSequence<S> A {
		get {
			if (cachedA == null) {
				cachedA = Wrap(baseA);
			}
			return cachedA;
		}
	}

	/// <summary>Get B</summary>
	/// <value>wrapper around B that includes cached hash codes</value>
	public virtual HashedSequence<S> B {
		get {
			if (cachedB == null) {
				cachedB = Wrap(baseB);
			}
			return cachedB;
		}
	}

	internal HashedSequence<S> Wrap(S @base) {
		int end = @base.Size();
		int[] hashes = new int[end];
		for (int ptr = 0; ptr < end; ptr++) {
			hashes[ptr] = cmp.Hash(@base, ptr);
		}
		return new HashedSequence<S>(@base, hashes);
	}
}
