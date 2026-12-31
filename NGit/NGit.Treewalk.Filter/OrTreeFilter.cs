/*
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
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
using JGitText = NGit.Internal.JGitText;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>Includes a tree entry if any subfilters include the same tree entry.</summary>
/// <remarks>
/// Classic shortcut behavior is used, so evaluation of the
/// <see cref="TreeFilter.Include"/> method
/// stops as soon as a true result is obtained. Applications can improve
/// filtering performance by placing faster filters that are more likely to
/// accept a result earlier in the list.
/// </remarks>
public abstract class OrTreeFilter : TreeFilter {
	/// <summary>Create a filter with two filters, one of which must match.</summary>
	/// <param name="a">first filter to test.</param>
	/// <param name="b">second filter to test.</param>
	/// <returns>a filter that must match at least one input filter.</returns>
	public static TreeFilter Create(TreeFilter a, TreeFilter b) {
		if (a == TreeFilter.All || b == TreeFilter.All) {
			return TreeFilter.All;
		}
		return new OrTreeFilter.Binary(a, b);
	}

	/// <summary>Create a filter around many filters, one of which must match.</summary>
	/// <param name="list">
	/// list of filters to match against. Must contain at least 2
	///            filters.
	/// </param>
	/// <returns>a filter that must match at least one input filter.</returns>
	public static TreeFilter Create(TreeFilter[] list) {
		if (list.Length == 2) {
			return Create(list[0], list[1]);
		}
		if (list.Length < 2) {
			throw new System.ArgumentException(JGitText.Get().atLeastTwoFiltersNeeded);
		}
		TreeFilter[] subfilters = new TreeFilter[list.Length];
		JavaSystem.Arraycopy(list, 0, subfilters, 0, list.Length);
		return new OrTreeFilter.List(subfilters);
	}

	/// <summary>Create a filter around many filters, one of which must match.</summary>
	/// <param name="list">
	/// list of filters to match against. Must contain at least 2
	///            filters.
	/// </param>
	/// <returns>a filter that must match at least one input filter.</returns>
	public static TreeFilter Create(Collection<TreeFilter> list) {
		if (list.Size() < 2) {
			throw new System.ArgumentException(JGitText.Get().atLeastTwoFiltersNeeded);
		}
		TreeFilter[] subfilters = new TreeFilter[list.Size()];
		list.ToArray<TreeFilter>(subfilters);
		if (subfilters.Length == 2) {
			return Create(subfilters[0], subfilters[1]);
		}
		return new OrTreeFilter.List(subfilters);
	}

	internal class Binary : OrTreeFilter {
		internal readonly TreeFilter a;

		internal readonly TreeFilter b;

		internal Binary(TreeFilter one, TreeFilter two) {
			a = one;
			b = two;
		}

		public override bool Include(TreeWalk walker) {
			return MatchFilter(walker) <= 0;
		}

		public override int MatchFilter(TreeWalk walker) {
			int ra = a.MatchFilter(walker);
			if (ra == 0) {
				return 0;
			}
			int rb = b.MatchFilter(walker);
			if (rb == 0) {
				return 0;
			}
			if (ra == -1 || rb == -1) {
				return -1;
			}
			return 1;
		}

		public override bool ShouldTreeWalk(RevCommit c, RevWalk rw, TreeFilter.MutableBoolean cpfUsed) {
			return a.ShouldTreeWalk(c, rw, cpfUsed) || b.ShouldTreeWalk(c, rw, cpfUsed);
		}

		public override bool ShouldBeRecursive() {
			return a.ShouldBeRecursive() || b.ShouldBeRecursive();
		}

		public override TreeFilter Clone() {
			return new OrTreeFilter.Binary(a.Clone(), b.Clone());
		}

		public override string ToString() {
			return "(" + a.ToString() + " OR " + b.ToString() + ")";
		}
	}

	internal class List : OrTreeFilter {
		internal readonly TreeFilter[] subfilters;

		internal List(TreeFilter[] list) {
			subfilters = list;
		}

		public override bool Include(TreeWalk walker) {
			return MatchFilter(walker) <= 0;
		}

		public override int MatchFilter(TreeWalk walker) {
			int m = 1;
			foreach (TreeFilter f in subfilters) {
				int r = f.MatchFilter(walker);
				if (r == 0) {
					return 0;
				}
				if (r == -1) {
					m = -1;
				}
			}
			return m;
		}

		public override bool ShouldTreeWalk(RevCommit c, RevWalk rw, TreeFilter.MutableBoolean cpfUsed) {
			return Arrays.Stream<TreeFilter>(subfilters).AnyMatch(new PredicateLambda<TreeFilter>((t) => t.ShouldTreeWalk(c, rw, cpfUsed)));
		}

		public override bool ShouldBeRecursive() {
			foreach (TreeFilter f in subfilters) {
				if (f.ShouldBeRecursive()) {
					return true;
				}
			}
			return false;
		}

		public override TreeFilter Clone() {
			TreeFilter[] s = new TreeFilter[subfilters.Length];
			for (int i = 0; i < s.Length; i++) {
				s[i] = subfilters[i].Clone();
			}
			return new OrTreeFilter.List(s);
		}

		public override string ToString() {
			StringBuilder r = new StringBuilder();
			r.Append("(");
			//$NON-NLS-1$
			for (int i = 0; i < subfilters.Length; i++) {
				if (i > 0) {
					r.Append(" OR ");
				}
				//$NON-NLS-1$
				r.Append(subfilters[i].ToString());
			}
			r.Append(")");
			//$NON-NLS-1$
			return r.ToString();
		}
	}
}
