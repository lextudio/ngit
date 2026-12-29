/*
 * Copyright (c) 2026 Vector Informatik GmbH
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using RevFilter = NGit.Revwalk.Filter.RevFilter;

internal class TopoSortPendingGenerator : Generator {
	private readonly int output;

	private readonly TopoExplorePhase explorePhase;

	private readonly TopoInDegreePhase inDegreePhase;

	protected internal TopoSortPendingGenerator(RevWalk walker, AbstractRevQueue pending, RevFilter filter, int output, bool canDispose) : base(walker.IsFirstParent()) {
		this.output = (output | Generator.SORT_COMMIT_TIME_DESC | Generator.SORT_TOPO) & ~Generator.NEEDS_REWRITE;
		this.explorePhase = new TopoExplorePhase(walker, filter, canDispose);
		this.inDegreePhase = new TopoInDegreePhase(walker, explorePhase, (output & Generator.NEEDS_REWRITE) != 0);
		inDegreePhase.Initialize(pending);
		int allocatedFlags = explorePhase.GetAllocatedFlags();
		allocatedFlags |= inDegreePhase.GetAllocatedFlags();
		walker.FreeFlagOnReset(allocatedFlags);
	}

	internal override int OutputType() {
		return output;
	}

	public override RevCommit Next() {
		while (true) {
			RevCommit c = inDegreePhase.NextReady();
			if (c == null) {
				return null;
			}
			c.Add(RevFlag.SEEN);
			if (explorePhase.HasPassedFilter(c)) {
				return c;
			}
		}
	}
}
