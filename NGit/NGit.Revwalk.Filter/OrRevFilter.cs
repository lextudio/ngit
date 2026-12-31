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
namespace NGit.Revwalk.Filter;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>Includes a commit if any subfilters include the same commit.</summary>
/// <remarks>
/// Classic shortcut behavior is used, so evaluation of the
/// <see cref="RevFilter.Include"/>
/// method stops as soon as a true result is obtained. Applications can improve
/// filtering performance by placing faster filters that are more likely to
/// accept a result earlier in the list.
/// </remarks>
public abstract class OrRevFilter : RevFilter {
	/// <summary>Create a filter with two filters, one of which must match.</summary>
	/// <param name="a">first filter to test.</param>
	/// <param name="b">second filter to test.</param>
	/// <returns>a filter that must match at least one input filter.</returns>
	public static RevFilter Create(RevFilter a, RevFilter b) {
		if (a == RevFilter.All || b == RevFilter.All) {
			return RevFilter.All;
		}
		return new OrRevFilter.Binary(a, b);
	}

	/// <summary>Create a filter around many filters, one of which must match.</summary>
	/// <param name="list">
	/// list of filters to match against. Must contain at least 2
	///            filters.
	/// </param>
	/// <returns>a filter that must match at least one input filter.</returns>
	public static RevFilter Create(RevFilter[] list) {
		if (list.Length == 2) {
			return Create(list[0], list[1]);
		}
		if (list.Length < 2) {
			throw new System.ArgumentException(JGitText.Get().atLeastTwoFiltersNeeded);
		}
		RevFilter[] subfilters = new RevFilter[list.Length];
		JavaSystem.Arraycopy(list, 0, subfilters, 0, list.Length);
		return new OrRevFilter.List(subfilters);
	}

	/// <summary>Create a filter around many filters, one of which must match.</summary>
	/// <param name="list">
	/// list of filters to match against. Must contain at least 2
	///            filters.
	/// </param>
	/// <returns>a filter that must match at least one input filter.</returns>
	public static RevFilter Create(Collection<RevFilter> list) {
		if (list.Size() < 2) {
			throw new System.ArgumentException(JGitText.Get().atLeastTwoFiltersNeeded);
		}
		RevFilter[] subfilters = new RevFilter[list.Size()];
		list.ToArray<RevFilter>(subfilters);
		if (subfilters.Length == 2) {
			return Create(subfilters[0], subfilters[1]);
		}
		return new OrRevFilter.List(subfilters);
	}

	internal class Binary : OrRevFilter {
		internal readonly RevFilter a;

		internal readonly RevFilter b;

		internal readonly bool requiresCommitBody;

		internal Binary(RevFilter one, RevFilter two) {
			a = one;
			b = two;
			requiresCommitBody = a.RequiresCommitBody() || b.RequiresCommitBody();
		}

		public override bool Include(RevWalk walker, RevCommit c) {
			return a.Include(walker, c) || b.Include(walker, c);
		}

		public override bool RequiresCommitBody() {
			return requiresCommitBody;
		}

		public override RevFilter Clone() {
			return new OrRevFilter.Binary(a.Clone(), b.Clone());
		}

		public override string ToString() {
			return "(" + a.ToString() + " OR " + b.ToString() + ")";
		}
	}

	internal class List : OrRevFilter {
		internal readonly RevFilter[] subfilters;

		internal readonly bool requiresCommitBody;

		internal List(RevFilter[] list) {
			subfilters = list;
			bool rcb = false;
			foreach (RevFilter filter in subfilters) {
				rcb |= filter.RequiresCommitBody();
			}
			requiresCommitBody = rcb;
		}

		public override bool Include(RevWalk walker, RevCommit c) {
			foreach (RevFilter f in subfilters) {
				if (f.Include(walker, c)) {
					return true;
				}
			}
			return false;
		}

		public override bool RequiresCommitBody() {
			return requiresCommitBody;
		}

		public override RevFilter Clone() {
			RevFilter[] s = new RevFilter[subfilters.Length];
			for (int i = 0; i < s.Length; i++) {
				s[i] = subfilters[i].Clone();
			}
			return new OrRevFilter.List(s);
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
