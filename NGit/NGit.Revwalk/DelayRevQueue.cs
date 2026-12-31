/*
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;

/// <summary>Delays commits to be at least <c>PendingGenerator.OVER_SCAN</c> late.</summary>
/// <remarks>
/// <para>
/// This helps to "fix up" weird corner cases resulting from clock skew, by
/// slowing down what we produce to the caller we get a better chance to ensure
/// PendingGenerator reached back far enough in the graph to correctly mark
/// commits <c>RevWalk.UNINTERESTING</c> if necessary.
/// </para><para>
/// This generator should appear before <see cref="FixUninterestingGenerator"/> if the
/// lower level <c>pending</c> isn't already fully buffered.</para>
/// </remarks>
internal sealed class DelayRevQueue : Generator {
	[Sharpen.JavaName("OVER_SCAN")] private const int OverScan = PendingGenerator.OverScan;

	private readonly Generator pending;

	private readonly FIFORevQueue delay;

	private int size;

	internal DelayRevQueue(Generator g) : base(g.firstParent) {
		pending = g;
		delay = new FIFORevQueue();
	}

	internal override int OutputType() {
		return pending.OutputType();
	}

	public override RevCommit Next() {
		while (size < OverScan) {
			RevCommit c = pending.Next();
			if (c == null) {
				break;
			}
			delay.Add(c);
			size++;
		}
		RevCommit c_1 = delay.Next();
		if (c_1 == null) {
			return null;
		}
		size--;
		return c_1;
	}
}
