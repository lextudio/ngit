/*
 * Copyright (C) 2008, Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Treewalk.Filter;

using Sharpen;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>Includes an entry only if the subfilter does not include the entry.</summary>
public class NotTreeFilter : TreeFilter {
	/// <summary>Create a filter that negates the result of another filter.</summary>
	/// <param name="a">filter to negate.</param>
	/// <returns>a filter that does the reverse of <c>a</c>.</returns>
	public static TreeFilter Create(TreeFilter a) {
		return new NotTreeFilter(a);
	}

	private readonly TreeFilter a;

	private NotTreeFilter(TreeFilter one) {
		a = one;
	}

	public override TreeFilter Negate() {
		return a;
	}

	public override bool Include(TreeWalk walker) {
		return MatchFilter(walker) == 0;
	}

	public override int MatchFilter(TreeWalk walker) {
		int r = a.MatchFilter(walker);
		// switch 0 and 1, keep -1 as that defines a subpath that must be
		// traversed before a final verdict can be made.
		if (r == 0) {
			return 1;
		}
		if (r == 1) {
			return 0;
		}
		return -1;
	}

	public override bool ShouldBeRecursive() {
		return a.ShouldBeRecursive();
	}

	public override TreeFilter Clone() {
		TreeFilter n = a.Clone();
		return n == a ? this : new NotTreeFilter(n);
	}

	public override string ToString() {
		return "NOT " + a.ToString();
		//$NON-NLS-1$
	}
}
