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
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * Includes a commit only if the subfilter does not include the commit.
 */
public class NotRevFilter : RevFilter {
	/*
	 * Create a filter that negates the result of another filter.
	 *
	 * @param a
	 *            filter to negate.
	 * @return a filter that does the reverse of <code>a</code>.
	 */
	public static RevFilter Create(RevFilter a) {
		return new NotRevFilter(a);
	}

	private readonly RevFilter a;

	private NotRevFilter(RevFilter one) {
		a = one;
	}

	public override RevFilter Negate() {
		return a;
	}

	public override bool Include(RevWalk walker, RevCommit c) {
		return !a.Include(walker, c);
	}

	public override bool RequiresCommitBody() {
		return a.RequiresCommitBody();
	}

	public override RevFilter Clone() {
		return new NotRevFilter(a.Clone());
	}

	public override string ToString() {
		return "NOT " + a.ToString();
		//$NON-NLS-1$
	}
}
