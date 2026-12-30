/*
 * Copyright (C) 2008, 2014 Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revplot;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Ref = NGit.Ref;
using RevCommit = NGit.Revwalk.RevCommit;

/*
 * A commit reference to a commit in the DAG.
 *
 * @see PlotCommitList
 */
public class PlotCommit : RevCommit {
	internal static readonly PlotCommit[] NO_CHILDREN = new PlotCommit[] {  };

	internal static readonly PlotLane[] NO_LANES = new PlotLane[] {  };

	internal static readonly Ref[] NO_REFS = new Ref[] {  };

	internal PlotLane[] forkingOffLanes;

	internal PlotLane[] passingLanes;

	internal PlotLane[] mergingLanes;

	internal PlotLane lane;

	internal PlotCommit[] children;

	internal Ref[] refs;

	/*
	 * Create a new commit.
	 *
	 * @param id
	 *            the identity of this commit.
	 */
	protected internal PlotCommit(AnyObjectId id) : this(id, -1) {
	}

	/*
	 * Create a new commit.
	 *
	 * @param id
	 *            the identity of this commit.
	 * @param graphPosition
	 *            the position of this commit in the commit graph
	 * @since 7.8
	 */
	protected internal PlotCommit(AnyObjectId id, int graphPosition) : base(id, graphPosition) {
		forkingOffLanes = NO_LANES;
		passingLanes = NO_LANES;
		mergingLanes = NO_LANES;
		children = NO_CHILDREN;
		refs = NO_REFS;
	}

	internal virtual void AddForkingOffLane(PlotLane f) {
		forkingOffLanes = AddLane(f, forkingOffLanes);
	}

	internal virtual void AddPassingLane(PlotLane c) {
		passingLanes = AddLane(c, passingLanes);
	}

	internal virtual void AddMergingLane(PlotLane m) {
		mergingLanes = AddLane(m, mergingLanes);
	}

	private static PlotLane[] AddLane(PlotLane l, PlotLane[] lanes) {
		int cnt = lanes.Length;
		switch (cnt) {
		case 0:
			lanes = new PlotLane[] { l };
			break;
		case 1:
			lanes = new PlotLane[] { lanes[0], l };
			break;
		default:
			PlotLane[] n = new PlotLane[cnt + 1];
			JavaSystem.Arraycopy(lanes, 0, n, 0, cnt);
			n[cnt] = l;
			lanes = n;
			break;
		}
		return lanes;
	}

	internal virtual void AddChild(PlotCommit c) {
		int cnt = children.Length;
		switch (cnt) {
		case 0:
			children = new PlotCommit[] { c };
			break;
		case 1:
			if (!c.GetId().Equals(children[0].GetId())) {
				children = new PlotCommit[] { children[0], c };
			}
			break;
		default:
			foreach (PlotCommit pc in children) {
				if (c.GetId().Equals(pc.GetId())) {
					return;
				}
			}
			PlotCommit[] n = new PlotCommit[cnt + 1];
			JavaSystem.Arraycopy(children, 0, n, 0, cnt);
			n[cnt] = c;
			children = n;
			break;
		}
	}

	/*
	 * Get the number of child commits listed in this commit.
	 *
	 * @return number of children; always a positive value but can be 0.
	 */
	public int GetChildCount() {
		return children.Length;
	}

	/*
	 * Get the nth child from this commit's child list.
	 *
	 * @param nth
	 *            child index to obtain. Must be in the range 0 through
	 *            {@link #getChildCount()}-1.
	 * @return the specified child.
	 * @throws java.lang.ArrayIndexOutOfBoundsException
	 *             an invalid child index was specified.
	 */
	public PlotCommit GetChild(int nth) {
		return children[nth];
	}

	/*
	 * Determine if the given commit is a child (descendant) of this commit.
	 *
	 * @param c
	 *            the commit to test.
	 * @return true if the given commit built on top of this commit.
	 */
	public bool IsChild(PlotCommit c) {
		foreach (PlotCommit a in children) {
			if (a == c) {
				return true;
			}
		}
		return false;
	}

	/*
	 * Get the number of refs for this commit.
	 *
	 * @return number of refs; always a positive value but can be 0.
	 */
	public int GetRefCount() {
		return refs.Length;
	}

	/*
	 * Get the nth Ref from this commit's ref list.
	 *
	 * @param nth
	 *            ref index to obtain. Must be in the range 0 through
	 *            {@link #getRefCount()}-1.
	 * @return the specified ref.
	 * @throws java.lang.ArrayIndexOutOfBoundsException
	 *             an invalid ref index was specified.
	 */
	public Ref GetRef(int nth) {
		return refs[nth];
	}

	/*
	 * Obtain the lane this commit has been plotted into.
	 *
	 * @return the assigned lane for this commit.
	 */
	public PlotLane GetLane() {
		return lane;
	}

	public override void Reset() {
		forkingOffLanes = NO_LANES;
		passingLanes = NO_LANES;
		mergingLanes = NO_LANES;
		children = NO_CHILDREN;
		lane = null;
		base.Reset();
	}
}
