/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk.Filter;

using Sharpen;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFlag = NGit.Revwalk.RevFlag;
using RevFlagSet = NGit.Revwalk.RevFlagSet;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * Matches only commits with some/all RevFlags already set.
 */
public abstract class RevFlagFilter : RevFilter {
	/*
	 * Create a new filter that tests for a single flag.
	 *
	 * @param a
	 *            the flag to test.
	 * @return filter that selects only commits with flag <code>a</code>.
	 */
	public static RevFilter Has(RevFlag a) {
		RevFlagSet s = new RevFlagSet();
		s.Add(a);
		return new RevFlagFilter.HasAll(s);
	}

	/*
	 * Create a new filter that tests all flags in a set.
	 *
	 * @param a
	 *            set of flags to test.
	 * @return filter that selects only commits with all flags in <code>a</code>.
	 */
	public static RevFilter DoHasAll(params RevFlag[] a) {
		RevFlagSet set = new RevFlagSet();
		set.AddAll(Arrays.AsList<RevFlag>(a));
		return new RevFlagFilter.HasAll(set);
	}

	/*
	 * Create a new filter that tests all flags in a set.
	 *
	 * @param a
	 *            set of flags to test.
	 * @return filter that selects only commits with all flags in <code>a</code>.
	 */
	public static RevFilter DoHasAll(RevFlagSet a) {
		return new RevFlagFilter.HasAll(new RevFlagSet(a));
	}

	/*
	 * Create a new filter that tests for any flag in a set.
	 *
	 * @param a
	 *            set of flags to test.
	 * @return filter that selects only commits with any flag in <code>a</code>.
	 */
	public static RevFilter DoHasAny(params RevFlag[] a) {
		RevFlagSet set = new RevFlagSet();
		set.AddAll(Arrays.AsList<RevFlag>(a));
		return new RevFlagFilter.HasAny(set);
	}

	/*
	 * Create a new filter that tests for any flag in a set.
	 *
	 * @param a
	 *            set of flags to test.
	 * @return filter that selects only commits with any flag in <code>a</code>.
	 */
	public static RevFilter DoHasAny(RevFlagSet a) {
		return new RevFlagFilter.HasAny(new RevFlagSet(a));
	}

	internal readonly RevFlagSet flags;

	internal RevFlagFilter(RevFlagSet m) {
		flags = m;
	}

	public override RevFilter Clone() {
		return this;
	}

	public override string ToString() {
		return base.ToString() + flags;
	}

	internal class HasAll : RevFlagFilter {
		internal HasAll(RevFlagSet m) : base(m) {
		}

		public override bool Include(RevWalk walker, RevCommit c) {
			return c.HasAll(flags);
		}

		public override bool RequiresCommitBody() {
			return false;
		}
	}

	internal class HasAny : RevFlagFilter {
		internal HasAny(RevFlagSet m) : base(m) {
		}

		public override bool Include(RevWalk walker, RevCommit c) {
			return c.HasAny(flags);
		}

		public override bool RequiresCommitBody() {
			return false;
		}
	}
}
