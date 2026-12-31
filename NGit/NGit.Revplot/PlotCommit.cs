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
using IRef = NGit.IRef;
using RevCommit = NGit.Revwalk.RevCommit;

/// <summary>A commit reference to a commit in the DAG.</summary>
/// <seealso cref="PlotCommitList{L}"/>
public class PlotCommit : RevCommit {
	[Sharpen.JavaName("NO_CHILDREN")] internal static readonly PlotCommit[] NoChildren = new PlotCommit[] {  };

	[Sharpen.JavaName("NO_LANES")] internal static readonly PlotLane[] NoLanes = new PlotLane[] {  };

	[Sharpen.JavaName("NO_REFS")] internal static readonly IRef[] NoRefs = new IRef[] {  };

	internal PlotLane[] forkingOffLanes;

	internal PlotLane[] passingLanes;

	internal PlotLane[] mergingLanes;

	internal PlotLane lane;

	internal PlotCommit[] children;

	internal IRef[] refs;

	/// <summary>Create a new commit.</summary>
	/// <param name="id">the identity of this commit.</param>
	protected internal PlotCommit(AnyObjectId id) : this(id, -1) {
	}

	/// <summary>Create a new commit.</summary>
	/// <param name="id">the identity of this commit.</param>
	/// <param name="graphPosition">the position of this commit in the commit graph</param>
	protected internal PlotCommit(AnyObjectId id, int graphPosition) : base(id, graphPosition) {
		forkingOffLanes = NoLanes;
		passingLanes = NoLanes;
		mergingLanes = NoLanes;
		children = NoChildren;
		refs = NoRefs;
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
			if (!c.Id.Equals(children[0].Id)) {
				children = new PlotCommit[] { children[0], c };
			}
			break;
		default:
			foreach (PlotCommit pc in children) {
				if (c.Id.Equals(pc.Id)) {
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

	/// <summary>Get the number of child commits listed in this commit.</summary>
	/// <value>number of children; always a positive value but can be 0.</value>
	public int ChildCount => children.Length;

	/// <summary>Get the nth child from this commit's child list.</summary>
	/// <param name="nth">
	/// child index to obtain. Must be in the range 0 through
	///            <see cref="PlotCommit.ChildCount"/>-1.
	/// </param>
	/// <returns>the specified child.</returns>
	/// <remarks>Throws <c>java.lang.ArrayIndexOutOfBoundsException</c> an invalid child index was specified.</remarks>
	public PlotCommit GetChild(int nth) {
		return children[nth];
	}

	/// <summary>Determine if the given commit is a child (descendant) of this commit.</summary>
	/// <param name="c">the commit to test.</param>
	/// <returns>true if the given commit built on top of this commit.</returns>
	public bool IsChild(PlotCommit c) {
		foreach (PlotCommit a in children) {
			if (a == c) {
				return true;
			}
		}
		return false;
	}

	/// <summary>Get the number of refs for this commit.</summary>
	/// <value>number of refs; always a positive value but can be 0.</value>
	public int RefCount => refs.Length;

	/// <summary>Get the nth Ref from this commit's ref list.</summary>
	/// <param name="nth">
	/// ref index to obtain. Must be in the range 0 through
	///            <see cref="PlotCommit.RefCount"/>-1.
	/// </param>
	/// <returns>the specified ref.</returns>
	/// <remarks>Throws <c>java.lang.ArrayIndexOutOfBoundsException</c> an invalid ref index was specified.</remarks>
	public IRef GetRef(int nth) {
		return refs[nth];
	}

	/// <summary>Obtain the lane this commit has been plotted into.</summary>
	/// <value>the assigned lane for this commit.</value>
	public PlotLane Lane => lane;

	public override void Reset() {
		forkingOffLanes = NoLanes;
		passingLanes = NoLanes;
		mergingLanes = NoLanes;
		children = NoChildren;
		lane = null;
		base.Reset();
	}
}
