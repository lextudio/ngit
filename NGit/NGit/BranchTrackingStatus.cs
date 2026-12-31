/*
 * Copyright (C) 2011, Robin Stocker <robin@nibor.org>
 * Copyright (C) 2012, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFilter = NGit.Revwalk.Filter.RevFilter;
using RevWalk = NGit.Revwalk.RevWalk;
using RevWalkUtils = NGit.Revwalk.RevWalkUtils;

/// <summary>Status of a branch's relation to its remote-tracking branch.</summary>
public class BranchTrackingStatus {
	/// <summary>
	/// Compute the tracking status for the <c>branchName</c> in
	/// <c>repository</c>.
	/// </summary>
	/// <param name="repository">the git repository to compute the status from</param>
	/// <param name="branchName">the local branch</param>
	/// <returns>the tracking status, or null if it is not known</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static BranchTrackingStatus Of(Repository repository, string branchName) {
		string shortBranchName = Repository.ShortenRefName(branchName);
		string fullBranchName = Constants.R_HEADS + shortBranchName;
		BranchConfig branchConfig = new BranchConfig(repository.GetConfig(), shortBranchName);
		string trackingBranch = branchConfig.TrackingBranch;
		if (trackingBranch == null) {
			return null;
		}
		Ref tracking = repository.ExactRef(trackingBranch);
		if (tracking == null) {
			return null;
		}
		Ref local = repository.ExactRef(fullBranchName);
		if (local == null) {
			return null;
		}
		using (RevWalk walk = new RevWalk(repository))
		{
			RevCommit localCommit = walk.ParseCommit(local.ObjectId);
			RevCommit trackingCommit = walk.ParseCommit(tracking.ObjectId);
			walk.RevFilter = RevFilter.MERGE_BASE;
			walk.MarkStart(localCommit);
			walk.MarkStart(trackingCommit);
			RevCommit mergeBase = walk.Next();
			walk.Reset();
			walk.RevFilter = RevFilter.ALL;
			int aheadCount = RevWalkUtils.Count(walk, localCommit, mergeBase);
			int behindCount = RevWalkUtils.Count(walk, trackingCommit, mergeBase);
			return new BranchTrackingStatus(trackingBranch, aheadCount, behindCount);
		}
	}

	private readonly string remoteTrackingBranch;

	private readonly int aheadCount;

	private readonly int behindCount;

	private BranchTrackingStatus(string remoteTrackingBranch, int aheadCount, int behindCount) {
		this.remoteTrackingBranch = remoteTrackingBranch;
		this.aheadCount = aheadCount;
		this.behindCount = behindCount;
	}

	/// <summary>Get full remote-tracking branch name</summary>
	/// <value>full remote-tracking branch name</value>
	public virtual string RemoteTrackingBranch => remoteTrackingBranch;

	/// <summary>
	/// Get number of commits that the local branch is ahead of the
	/// remote-tracking branch
	/// </summary>
	/// <value>
	/// number of commits that the local branch is ahead of the
	///         remote-tracking branch
	/// </value>
	public virtual int AheadCount => aheadCount;

	/// <summary>
	/// Get number of commits that the local branch is behind of the
	/// remote-tracking branch
	/// </summary>
	/// <value>
	/// number of commits that the local branch is behind of the
	///         remote-tracking branch
	/// </value>
	public virtual int BehindCount => behindCount;
}
