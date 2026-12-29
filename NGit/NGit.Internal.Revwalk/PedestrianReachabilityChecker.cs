/*
 * Copyright (C) 2019, Google LLC. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Revwalk;

using Sharpen;
using ReachabilityChecker = NGit.Revwalk.ReachabilityChecker;
using RevCommit = NGit.Revwalk.RevCommit;
using RevSort = NGit.Revwalk.RevSort;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * Checks the reachability walking the graph from the starters towards the
 * target.
 */
public class PedestrianReachabilityChecker : ReachabilityChecker {
	private readonly bool topoSort;

	private readonly RevWalk walk;

	/*
	 * New instance of the reachability checker using a existing walk.
	 *
	 * @param topoSort
	 *            walk commits in topological order
	 * @param walk
	 *            RevWalk instance to reuse. Caller retains ownership.
	 */
	public PedestrianReachabilityChecker(bool topoSort, RevWalk walk) {
		this.topoSort = topoSort;
		this.walk = walk;
	}

	public virtual Optional<RevCommit> AreAllReachable(Collection<RevCommit> targets, Stream<RevCommit> starters) {
		walk.Reset();
		if (topoSort) {
			walk.Sort(RevSort.TOPO);
		}
		foreach (RevCommit target in targets) {
			walk.MarkStart(target);
		}
		Iterator<RevCommit> iterator = starters.Iterator();
		while (iterator.HasNext()) {
			walk.MarkUninteresting(iterator.Next());
		}
		return Optional.OfNullable<RevCommit>(walk.Next());
	}
}
