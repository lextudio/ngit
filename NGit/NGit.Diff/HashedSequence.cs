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
/// Wraps a <see cref="Sequence"/> to assign hash codes to
/// elements.
/// </summary>
/// <typeparam name="S">the base sequence type.</typeparam>
/// <remarks>
/// <para>
/// This sequence acts as a proxy for the real sequence, caching element hash
/// codes so they don't need to be recomputed each time. Sequences of this type
/// must be used with a <see cref="HashedSequenceComparator{S}"/>.
/// </para><para>
/// To construct an instance of this type use
/// <see cref="HashedSequencePair{S}"/>.</para>
/// </remarks>
public sealed class HashedSequence<S> : Sequence where S : Sequence {
	internal readonly S @base;

	internal readonly int[] hashes;

	internal HashedSequence(S @base, int[] hashes) {
		this.@base = @base;
		this.hashes = hashes;
	}

	public override int Size() {
		return @base.Size();
	}
}
