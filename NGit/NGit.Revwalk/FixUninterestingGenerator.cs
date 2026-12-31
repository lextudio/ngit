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

/// <summary>Filters out commits marked <c>RevWalk.UNINTERESTING</c>.</summary>
/// <remarks>
/// This generator is only in front of another generator that has fully buffered
/// commits, such that we are called only after the <see cref="PendingGenerator"/> has
/// exhausted its input queue and given up. It skips over any uninteresting
/// commits that may have leaked out of the PendingGenerator due to clock skew
/// being detected in the commit objects.
/// </remarks>
internal sealed class FixUninterestingGenerator : Generator {
	private readonly Generator pending;

	internal FixUninterestingGenerator(Generator g) : base(g.firstParent) {
		pending = g;
	}

	internal override int OutputType() {
		return pending.OutputType();
	}

	public override RevCommit Next() {
		for (; ; ) {
			RevCommit c = pending.Next();
			if (c == null) {
				return null;
			}
			if ((c.flags & RevWalk.UNINTERESTING) == 0) {
				return c;
			}
		}
	}
}
