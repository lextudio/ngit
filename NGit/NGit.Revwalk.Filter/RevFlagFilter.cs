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

/// <summary>Matches only commits with some/all RevFlags already set.</summary>
public abstract class RevFlagFilter : RevFilter {
	/// <summary>Create a new filter that tests for a single flag.</summary>
	/// <param name="a">the flag to test.</param>
	/// <returns>filter that selects only commits with flag <c>a</c>.</returns>
	public static RevFilter Has(RevFlag a) {
		RevFlagSet s = new RevFlagSet();
		s.Add(a);
		return new RevFlagFilter.HasAll(s);
	}

	/// <summary>Create a new filter that tests all flags in a set.</summary>
	/// <param name="a">set of flags to test.</param>
	/// <returns>filter that selects only commits with all flags in <c>a</c>.</returns>
	public static RevFilter DoHasAll(params RevFlag[] a) {
		RevFlagSet set = new RevFlagSet();
		set.AddAll(Arrays.AsList<RevFlag>(a));
		return new RevFlagFilter.HasAll(set);
	}

	/// <summary>Create a new filter that tests all flags in a set.</summary>
	/// <param name="a">set of flags to test.</param>
	/// <returns>filter that selects only commits with all flags in <c>a</c>.</returns>
	public static RevFilter DoHasAll(RevFlagSet a) {
		return new RevFlagFilter.HasAll(new RevFlagSet(a));
	}

	/// <summary>Create a new filter that tests for any flag in a set.</summary>
	/// <param name="a">set of flags to test.</param>
	/// <returns>filter that selects only commits with any flag in <c>a</c>.</returns>
	public static RevFilter DoHasAny(params RevFlag[] a) {
		RevFlagSet set = new RevFlagSet();
		set.AddAll(Arrays.AsList<RevFlag>(a));
		return new RevFlagFilter.HasAny(set);
	}

	/// <summary>Create a new filter that tests for any flag in a set.</summary>
	/// <param name="a">set of flags to test.</param>
	/// <returns>filter that selects only commits with any flag in <c>a</c>.</returns>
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
