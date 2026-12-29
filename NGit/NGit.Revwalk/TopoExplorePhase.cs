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

internal sealed class TopoExplorePhase : TopoPhase {
	private readonly RevFlag topoPassedFilterFlag;

	private readonly RevFilter filter;

	private readonly bool canDispose;

	internal TopoExplorePhase(RevWalk walker, RevFilter filter, bool canDispose) : base(walker, "EXPLORE") {
		//$NON-NLS-1$
		this.topoPassedFilterFlag = walker.NewFlag("TOPO_PASSED_FILTER");
		//$NON-NLS-1$
		this.filter = filter;
		this.canDispose = canDispose;
	}

	internal void Explore(int minGeneration) {
		RevCommit c;
		while ((c = TryRemove(minGeneration)) != null) {
			if (!PropagateUninteresting(c) && PassThroughFilter(c)) {
				c.Add(topoPassedFilterFlag);
			}
			foreach (RevCommit p in c.GetParents()) {
				Enqueue(p);
			}
		}
	}

	internal override int GetAllocatedFlags() {
		return base.GetAllocatedFlags() | topoPassedFilterFlag.mask;
	}

	internal bool HasPassedFilter(RevCommit c) {
		return c.Has(topoPassedFilterFlag);
	}

	private bool PropagateUninteresting(RevCommit c) {
		walker.CarryFlagsImpl(c);
		return c.Has(RevFlag.UNINTERESTING);
	}

	private bool PassThroughFilter(RevCommit c) {
		bool hadBody = c.GetRawBuffer() != null;
		if (filter.RequiresCommitBody() && !hadBody) {
			c.ParseBody(walker);
		}
		bool passesFilter = filter.Include(walker, c);
		if (!hadBody && canDispose) {
			c.DisposeBody();
		}
		return passesFilter;
	}
}
