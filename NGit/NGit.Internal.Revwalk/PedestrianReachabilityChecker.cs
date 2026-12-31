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
using IReachabilityChecker = NGit.Revwalk.IReachabilityChecker;
using RevCommit = NGit.Revwalk.RevCommit;
using RevSort = NGit.Revwalk.RevSort;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>
/// Checks the reachability walking the graph from the starters towards the
/// target.
/// </summary>
public class PedestrianReachabilityChecker : IReachabilityChecker {
	private readonly bool topoSort;

	private readonly RevWalk walk;

	/// <summary>New instance of the reachability checker using a existing walk.</summary>
	/// <param name="topoSort">walk commits in topological order</param>
	/// <param name="walk">RevWalk instance to reuse. Caller retains ownership.</param>
	public PedestrianReachabilityChecker(bool topoSort, RevWalk walk) {
		this.topoSort = topoSort;
		this.walk = walk;
	}

	public virtual Optional<RevCommit> AreAllReachable(Collection<RevCommit> targets, Stream<RevCommit> starters) {
		walk.Reset();
		if (topoSort) {
			walk.Sort(RevSort.Topo);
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
