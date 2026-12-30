/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org>,
 * Copyright (C) 2010, Christian Halstrick <christian.halstrick@sap.com>
 * Copyright (C) 2014, Konrad Kügler and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revplot;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * An ordered list of {@link org.eclipse.jgit.revplot.PlotCommit} subclasses.
 * <p>
 * Commits are allocated into lanes as they enter the list, based upon their
 * connections between descendant (child) commits and ancestor (parent) commits.
 * <p>
 * The source of the list must be a {@link org.eclipse.jgit.revplot.PlotWalk}
 * and {@link #fillTo(int)} must be used to populate the list.
 *
 * @param <L>
 *            type of lane used by the application.
 */
public class PlotCommitList<L> : global::NGit.Revwalk.RevCommitList<PlotCommit> where L : PlotLane {
	internal int positionsAllocated;

	internal readonly TreeSet<int?> freePositions = new TreeSet<int?>();

	internal readonly HashSet<PlotLane> activeLanes = new HashSet<PlotLane>(32);

	/* number of (child) commits on a lane */
	internal readonly HashMap<PlotLane, int?> laneLength = new HashMap<PlotLane, int?>(32);

	public override void Clear() {
		base.Clear();
		positionsAllocated = 0;
		freePositions.Clear();
		activeLanes.Clear();
		laneLength.Clear();
	}

	public override void Source(RevWalk w) {
		if (!(w is PlotWalk)) {
			throw new System.InvalidCastException(MessageFormat.Format(JGitText.Get().classCastNotA, (typeof(PlotWalk)).GetName()));
		}
		base.Source(w);
	}

	/*
	 * Find the set of lanes passing through a commit's row.
	 * <p>
	 * Lanes passing through a commit are lanes that the commit is not directly
	 * on, but that need to travel through this commit to connect a descendant
	 * (child) commit to an ancestor (parent) commit. Typically these lanes will
	 * be drawn as lines in the passed commit's box, and the passed commit won't
	 * appear to be connected to those lines.
	 * <p>
	 * This method modifies the passed collection by adding the lanes in any
	 * order.
	 *
	 * @param currCommit
	 *            the commit the caller needs to get the lanes from.
	 * @param result
	 *            collection to add the passing lanes into.
	 */
	public virtual void FindPassingThrough(PlotCommit currCommit, Collection<L> result) {
		foreach (PlotLane p in currCommit.passingLanes) {
			result.Add((L)(object)p);
		}
	}

	protected internal override void Enter(int index, PlotCommit currCommit) {
		SetupChildren(currCommit);
		int nChildren = currCommit.GetChildCount();
		if (nChildren == 0) {
			currCommit.lane = NextFreeLane();
		}
		else if (nChildren == 1 && currCommit.children[0].GetParentCount() < 2) {
			// Only one child, child has only us as their parent.
			// Stay in the same lane as the child.
			PlotCommit c = currCommit.children[0];
			currCommit.lane = c.lane;
			int? len = laneLength.Get(currCommit.lane);
			len = len != null ? Integer.ValueOf(len.IntValue() + 1) : Integer.ValueOf(0);
			laneLength.Put(currCommit.lane, len);
		}
		else {
			// More than one child, or our child is a merge.
			// We look for the child lane the current commit should continue.
			// Candidate lanes for this are those with children, that have the
			// current commit as their first parent.
			// There can be multiple candidate lanes. In that case the longest
			// lane is chosen, as this is usually the lane representing the
			// branch the commit actually was made on.
			// When there are no candidate lanes (i.e. the current commit has
			// only children whose non-first parent it is) we place the current
			// commit on a new lane.
			// The lane the current commit will be placed on:
			PlotLane reservedLane = null;
			PlotCommit childOnReservedLane = null;
			int lengthOfReservedLane = -1;
			for (int i = 0; i < nChildren; i++) {
				PlotCommit c = currCommit.children[i];
				if ((object)c.GetParent(0) == (object)currCommit) {
					int? len = laneLength.Get(c.lane);
					// we may be the first parent for multiple lines of
					// development, try to continue the longest one
					if (len.IntValue() > lengthOfReservedLane) {
						reservedLane = c.lane;
						childOnReservedLane = c;
						lengthOfReservedLane = len.IntValue();
					}
				}
			}
			if (reservedLane != null) {
				currCommit.lane = reservedLane;
				laneLength.Put(reservedLane, Integer.ValueOf(lengthOfReservedLane + 1));
				HandleBlockedLanes(index, currCommit, childOnReservedLane);
			}
			else {
				currCommit.lane = NextFreeLane();
				HandleBlockedLanes(index, currCommit, null);
			}
			// close lanes of children, if there are no first parents that might
			// want to continue the child lanes
			for (int i = 0; i < nChildren; i++) {
				PlotCommit c = currCommit.children[i];
				PlotCommit firstParent = (PlotCommit)c.GetParent(0);
				if (firstParent.lane != null && firstParent.lane != c.lane) {
					CloseLane(c.lane);
				}
			}
		}
		ContinueActiveLanes(currCommit);
		if (currCommit.GetParentCount() == 0) {
			CloseLane(currCommit.lane);
		}
	}

	internal void ContinueActiveLanes(PlotCommit currCommit) {
		foreach (PlotLane lane in activeLanes) {
			if (lane != currCommit.lane) {
				currCommit.AddPassingLane(lane);
			}
		}
	}

	/*
	 * Sets up fork and merge information in the involved PlotCommits.
	 * Recognizes and handles blockades that involve forking or merging arcs.
	 *
	 * @param index
	 *            the index of <code>currCommit</code> in the list
	 * @param currCommit
	 *            the current commit
	 * @param childOnLane
	 *            the direct child on the same lane as <code>currCommit</code>,
	 *            may be null if <code>currCommit</code> is the first commit on
	 *            the lane
	 */
	internal void HandleBlockedLanes(int index, PlotCommit currCommit, PlotCommit childOnLane) {
		foreach (PlotCommit child in currCommit.children) {
			if (child == childOnLane) {
				continue;
			}
			// simple continuations of lanes are handled by
			// continueActiveLanes() calls in enter()
			// Is the child a merge or is it forking off?
			bool childIsMerge = (object)child.GetParent(0) != (object)currCommit;
			if (childIsMerge) {
				PlotLane laneToUse = currCommit.lane;
				laneToUse = HandleMerge(index, currCommit, childOnLane, child, laneToUse);
				child.AddMergingLane(laneToUse);
			}
			else {
				// We want to draw a forking arc in the child's lane.
				// As an active lane, the child lane already continues
				// (unblocked) up to this commit, we only need to mark it as
				// forking off from the current commit.
				PlotLane laneToUse = child.lane;
				currCommit.AddForkingOffLane(laneToUse);
			}
		}
	}

	// Handles the case where currCommit is a non-first parent of the child
	internal PlotLane HandleMerge(int index, PlotCommit currCommit, PlotCommit childOnLane, PlotCommit child, PlotLane laneToUse) {
		// find all blocked positions between currCommit and this child
		int childIndex = index;
		// useless initialization, should
		// always be set in the loop below
		BitSet blockedPositions = new BitSet();
		for (int r = index - 1; r >= 0; r--) {
			PlotCommit rObj = Get(r);
			if (rObj == child) {
				childIndex = r;
				break;
			}
			PlotCommitList.AddBlockedPosition(blockedPositions, rObj);
		}
		// handle blockades
		if (blockedPositions.Get(laneToUse.GetPosition())) {
			// We want to draw a merging arc in our lane to the child,
			// which is on another lane, but our lane is blocked.
			// Check if childOnLane is beetween commit and the child we
			// are currently processing
			bool needDetour = false;
			if (childOnLane != null) {
				for (int r = index - 1; r > childIndex; r--) {
					PlotCommit rObj = Get(r);
					if (rObj == childOnLane) {
						needDetour = true;
						break;
					}
				}
			}
			if (needDetour) {
				// It is childOnLane which is blocking us. Repositioning
				// our lane would not help, because this repositions the
				// child too, keeping the blockade.
				// Instead, we create a "detour lane" which gets us
				// around the blockade. That lane has no commits on it.
				laneToUse = NextFreeLane(blockedPositions);
				currCommit.AddForkingOffLane(laneToUse);
				CloseLane(laneToUse);
			}
			else {
				// The blockade is (only) due to other (already closed)
				// lanes at the current lane's position. In this case we
				// reposition the current lane.
				// We are the first commit on this lane, because
				// otherwise the child commit on this lane would have
				// kept other lanes from blocking us. Since we are the
				// first commit, we can freely reposition.
				int newPos = GetFreePosition(blockedPositions);
				freePositions.Add(Integer.ValueOf(laneToUse.GetPosition()));
				laneToUse.position = newPos;
			}
		}
		// Actually connect currCommit to the merge child
		DrawLaneToChild(index, child, laneToUse);
		return laneToUse;
	}

	/*
	 * Connects the commit at commitIndex to the child, using the given lane.
	 * All blockades on the lane must be resolved before calling this method.
	 *
	 * @param commitIndex
	 *            commit index
	 * @param child
	 *            child to connect
	 * @param laneToContinue
	 *            lane to continue
	 */
	internal void DrawLaneToChild(int commitIndex, PlotCommit child, PlotLane laneToContinue) {
		for (int r = commitIndex - 1; r >= 0; r--) {
			PlotCommit rObj = Get(r);
			if (rObj == child) {
				break;
			}
			if (rObj != null) {
				rObj.AddPassingLane(laneToContinue);
			}
		}
	}

	internal void CloseLane(PlotLane lane) {
		if (activeLanes.Remove(lane)) {
			RecycleLane((L)(object)lane);
			laneLength.Remove(lane);
			freePositions.Add(Integer.ValueOf(lane.GetPosition()));
		}
	}

	internal void SetupChildren(PlotCommit currCommit) {
		int nParents = currCommit.GetParentCount();
		for (int i = 0; i < nParents; i++) {
			((PlotCommit)currCommit.GetParent(i)).AddChild(currCommit);
		}
	}

	internal PlotLane NextFreeLane() {
		return NextFreeLane(null);
	}

	internal PlotLane NextFreeLane(BitSet blockedPositions) {
		PlotLane p = CreateLane();
		p.position = GetFreePosition(blockedPositions);
		activeLanes.Add(p);
		laneLength.Put(p, Integer.ValueOf(1));
		return p;
	}

	/*
	 * @param blockedPositions
	 *            may be null
	 * @return a free lane position
	 */
	internal int GetFreePosition(BitSet blockedPositions) {
		if (freePositions.IsEmpty()) {
			return positionsAllocated++;
		}
		if (blockedPositions != null) {
			foreach (int? pos in freePositions) {
				if (!blockedPositions.Get(pos.IntValue())) {
					freePositions.Remove(pos);
					return pos.IntValue();
				}
			}
			return positionsAllocated++;
		}
		int? min = freePositions.First();
		freePositions.Remove(min);
		return min.IntValue();
	}

	/*
	 * Create a new {@link PlotLane} appropriate for this particular
	 * {@link PlotCommitList}.
	 *
	 * @return a new {@link PlotLane} appropriate for this particular
	 *         {@link PlotCommitList}.
	 */
	protected internal virtual L CreateLane() {
		return (L)(object)(new PlotLane());
	}

	/*
	 * Return colors and other reusable information to the plotter when a lane
	 * is no longer needed.
	 *
	 * @param lane
	 *            a lane
	 */
	protected internal virtual void RecycleLane(L lane) {
		// Nothing.
	}
}

public static class PlotCommitList {
	internal const int MAX_LENGTH = 25;

	internal static void AddBlockedPosition(BitSet blockedPositions, PlotCommit rObj) {
		if (rObj != null) {
			PlotLane lane = rObj.GetLane();
			// Positions may be blocked by a commit on a lane.
			if (lane != null) {
				blockedPositions.Set(lane.GetPosition());
			}
			// Positions may also be blocked by forking off and merging lanes.
			// We don't consider passing lanes, because every passing lane forks
			// off and merges at it ends.
			foreach (PlotLane l in rObj.forkingOffLanes) {
				blockedPositions.Set(l.GetPosition());
			}
			foreach (PlotLane l in rObj.mergingLanes) {
				blockedPositions.Set(l.GetPosition());
			}
		}
	}
}
