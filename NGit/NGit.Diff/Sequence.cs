/*
 * Copyright (C) 2010, Google Inc.
 * Copyright (C) 2008-2009, Johannes E. Schindelin <johannes.schindelin@gmx.de> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Diff;

using Sharpen;

/// <summary>Arbitrary sequence of elements.</summary>
/// <remarks>
/// <para>
/// A sequence of elements is defined to contain elements in the index range
/// <c>[0, size())</c>, like a standard Java List implementation.
/// Unlike a List, the members of the sequence are not directly obtainable.
/// </para><para>
/// Implementations of Sequence are primarily intended for use in content
/// difference detection algorithms, to produce an
/// <see cref="EditList"/> of <see cref="Edit"/>
/// instances describing how two Sequence instances differ.
/// </para><para>
/// To be compared against another Sequence of the same type, a supporting
/// <see cref="SequenceComparator{S}"/> must also be supplied.</para>
/// </remarks>
public abstract class Sequence {
	/* @return total number of items in the sequence. */
	/// <summary>Get size</summary>
	/// <returns>size</returns>
	public abstract int Size();
}
