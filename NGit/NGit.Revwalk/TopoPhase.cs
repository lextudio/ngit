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

internal class TopoPhase {
	private readonly RevFlag testFlag;

	private readonly PriorityQueue<RevCommit> queue;

	protected internal readonly RevWalk walker;

	internal TopoPhase(RevWalk walker, string name) {
		this.walker = walker;
		this.testFlag = walker.NewFlag(name + "_SEEN");
		//$NON-NLS-1$
		this.queue = new PriorityQueue<RevCommit>(new ComparatorLambda<RevCommit>((a0_, a1_) => CompareGenThenDate(a0_, a1_)));
	}

	private static int CompareGenThenDate(RevCommit a, RevCommit b) {
		int genCompare = Integer.Compare(b.GetEffectiveGeneration(), a.GetEffectiveGeneration());
		if (genCompare != 0) {
			return genCompare;
		}
		return Integer.Compare(b.commitTime, a.commitTime);
	}

	internal void Enqueue(RevCommit c) {
		if (!c.Has(testFlag)) {
			RevWalkUtils.EnsureHeadersParsed(c, walker);
			c.Add(testFlag);
			queue.Offer(c);
		}
	}

	/*
	 * If the queue is not empty and the head of the queue has an effective
	 * generation equal to or higher than {@code minGeneration}, it is removed
	 * from the queue and returned.
	 * <p>
	 * Otherwise, {@code null} is returned
	 *
	 * @param minGeneration
	 *            The minimum desired generation number
	 * @return The head of the queue or {@code null}
	 */
	internal RevCommit TryRemove(int minGeneration) {
		RevCommit candidate = queue.Peek();
		if (candidate == null) {
			return null;
		}
		// No need to parse the commit before querying generation, since only
		// parsed commits can be added to the queue
		if (candidate.GetEffectiveGeneration() >= minGeneration) {
			queue.Remove();
			return candidate;
		}
		return null;
	}

	internal virtual int GetAllocatedFlags() {
		return testFlag.mask;
	}
}
