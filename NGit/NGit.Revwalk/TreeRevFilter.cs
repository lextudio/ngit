/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using DiffConfig = NGit.Diff.DiffConfig;
using DiffEntry = NGit.Diff.DiffEntry;
using ObjectId = NGit.ObjectId;
using RenameDetector = NGit.Diff.RenameDetector;
using RevFilter = NGit.Revwalk.Filter.RevFilter;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>
/// Filter applying a <see cref="TreeFilter"/> against
/// changed paths in each commit.
/// </summary>
/// <remarks>
/// Each commit is differenced concurrently against all of its parents to look
/// for tree entries that are interesting to the
/// <see cref="TreeFilter"/>.
/// </remarks>
public class TreeRevFilter : RevFilter {
	[Sharpen.JavaName("PARSED")] private const int Parsed = RevWalk.Parsed;

	[Sharpen.JavaName("UNINTERESTING")] private const int Uninteresting = RevWalk.Uninteresting;

	[Sharpen.JavaName("FILTER_APPLIED")] private const int FilterApplied = RevWalk.TreeRevFilterApplied;

	private readonly int rewriteFlag;

	private readonly TreeWalk pathFilter;

	private readonly TreeFilter.MutableBoolean changedPathFilterUsed = new TreeFilter.MutableBoolean();

	private readonly RevWalk.RevFilterStats stats;

	/// <summary>
	/// Create a <see cref="RevFilter"/> from a
	/// <see cref="TreeFilter"/>.
	/// </summary>
	/// <param name="walker">walker used for reading trees.</param>
	/// <param name="t">
	/// filter to compare against any changed paths in each commit. If
	///            a <see cref="FollowFilter"/>, will be
	///            replaced with a new filter following new paths after a rename.
	/// </param>
	public TreeRevFilter(RevWalk walker, TreeFilter t) : this(walker, t, 0) {
	}

	/// <summary>
	/// Create a filter for the first phase of a parent-rewriting limited
	/// revision walk.
	/// </summary>
	/// <seealso cref="RewriteGenerator"/>
	/// <param name="walker">walker used for reading trees.</param>
	/// <param name="t">
	/// filter to compare against any changed paths in each commit. If
	///            a <see cref="FollowFilter"/>, will be replaced with a new filter
	///            following new paths after a rename.
	/// </param>
	/// <param name="rewriteFlag">flag to color commits to be removed from the simplified DAT.</param>
	/// <remarks>
	/// <para>
	/// This filter is ANDed to evaluate before all other filters and ties the
	/// configured <see cref="TreeFilter"/> into the revision walking process.
	/// </para><para>
	/// If no interesting tree entries are found the commit is colored with
	/// <c>rewriteFlag</c>, allowing a later pass implemented by
	/// <see cref="RewriteGenerator"/> to remove those colored commits from the DAG.</para>
	/// </remarks>
	internal TreeRevFilter(RevWalk walker, TreeFilter t, int rewriteFlag) {
		pathFilter = new TreeWalk(walker.reader);
		pathFilter.Filter = t;
		pathFilter.IsRecursive = t.ShouldBeRecursive();
		this.rewriteFlag = rewriteFlag;
		stats = walker.GetRevFilterStats();
	}

	public override RevFilter Clone() {
		throw new System.NotSupportedException();
	}

	public override bool Include(RevWalk walker, RevCommit c) {
		c.flags |= FilterApplied;
		stats.IncrementCommitsThroughTreeRevFilter();
		bool shouldInclude = ShouldInclude(walker, c);
		if (!shouldInclude) {
			c.flags |= rewriteFlag;
		}
		return shouldInclude;
	}

	private bool ShouldInclude(RevWalk walker, RevCommit c) {
		changedPathFilterUsed.Reset();
		TreeFilter tf = pathFilter.Filter;
		bool shouldTreeWalk = tf.ShouldTreeWalk(c, walker, changedPathFilterUsed);
		if (!shouldTreeWalk) {
			stats.IncrementChangedPathFilterNegative();
			if (c.ParentCount > 1) {
				stats.IncrementNumMergeCommitsUsedBaseParentAsRedirect();
				c.parents = new RevCommit[] { c.GetParent(0) };
			}
			return false;
		}
		bool shouldInclude = IncludeByTreeWalk(walker, c);
		if (changedPathFilterUsed.Get()) {
			if (shouldInclude) {
				stats.IncrementChangedPathFilterTruePositive();
			}
			else {
				stats.IncrementChangedPathFilterFalsePositive();
			}
		}
		return shouldInclude;
	}

	private bool IncludeByTreeWalk(RevWalk walker, RevCommit c) {
		RevCommit[] pList = c.Parents;
		int nParents = pList.Length;
		TreeWalk tw = pathFilter;
		ObjectId[] trees = new ObjectId[nParents + 1];
		for (int i = 0; i < nParents; i++) {
			RevCommit p = c.GetParent(i);
			if ((p.flags & Parsed) == 0) {
				p.ParseHeaders(walker);
			}
			trees[i] = p.Tree;
		}
		trees[nParents] = c.Tree;
		tw.Reset(trees);
		stats.IncrementNumTreesParsedInTreeRevFilter(trees.Length);
		if (nParents == 0) {
			// We have no parents to compare against. Consider us to be
			// REWRITE only if we have no paths matching our filter.
			//
			if (tw.Next()) {
				return true;
			}
			return false;
		}
		else if (nParents == 1) {
			// We have exactly one parent. This is a very common case.
			//
			int chgs = 0;
			int adds = 0;
			while (tw.Next()) {
				walker.CheckCancelled();
				chgs++;
				if (tw.GetRawMode(0) == 0 && tw.GetRawMode(1) != 0) {
					adds++;
				}
				else {
					break;
					// no point in looking at this further.
				}
			}
			if (chgs == 0) {
				// No changes, so our tree is effectively the same as
				// our parent tree. We pass the buck to our parent.
				//
				return false;
			}
			// We have interesting items, but neither of the special
			// cases denoted above.
			//
			if (adds > 0 && tw.Filter is FollowFilter) {
				// One of the paths we care about was added in this
				// commit. We need to update our filter to its older
				// name, if we can discover it. Find out what that is.
				//
				UpdateFollowFilter(trees, ((FollowFilter)tw.Filter).cfg, c);
			}
			return true;
		}
		else {
			// We are a merge commit. We can only be REWRITE if we are same
			// to _all_ parents. We may also be able to eliminate a parent if
			// it does not contribute changes to us. Such a parent may be an
			// uninteresting side branch.
			//
			int[] chgs = new int[nParents];
			int[] adds = new int[nParents];
			while (tw.Next()) {
				int myMode = tw.GetRawMode(nParents);
				for (int i = 0; i < nParents; i++) {
					walker.CheckCancelled();
					int pMode = tw.GetRawMode(i);
					if (myMode == pMode && tw.IdEqual(i, nParents)) {
						continue;
					}
					chgs[i]++;
					if (pMode == 0 && myMode != 0) {
						adds[i]++;
					}
				}
			}
			bool same = false;
			bool diff = false;
			for (int i = 0; i < nParents; i++) {
				if (chgs[i] == 0) {
					// No changes, so our tree is effectively the same as
					// this parent tree. We pass the buck to only this one
					// parent commit.
					//
					RevCommit p = pList[i];
					if ((p.flags & Uninteresting) != 0) {
						// This parent was marked as not interesting by the
						// application. We should look for another parent
						// that is interesting.
						//
						same = true;
						continue;
					}
					if (i == 0) {
						stats.IncrementNumMergeCommitsUsedBaseParentAsRedirect();
					}
					else {
						stats.IncrementNumMergeCommitsUsedPullRequestParentAsRedirect();
					}
					c.parents = new RevCommit[] { p };
					return false;
				}
				if (chgs[i] == adds[i]) {
					// All of the differences from this parent were because we
					// added files that they did not have. This parent is our
					// "empty tree root" and thus their history is not relevant.
					// Cut our grandparents to be an empty list.
					//
					tw.Reset(pList[i].Tree);
					if (!tw.Next()) {
						pList[i].parents = RevCommit.NoParents;
					}
				}
				// We have an interesting difference relative to this parent.
				//
				diff = true;
			}
			if (diff && !same) {
				// We did not abort above, so we are different in at least one
				// way from all of our parents. We have to take the blame for
				// that difference.
				//
				stats.IncrementNumMergeCommitsHadNoRedirect();
				return true;
			}
			// We are the same as all of our parents. We must keep them
			// as they are and allow those parents to flow into pending
			// for further scanning.
			//
			stats.IncrementNumMergeCommitsHadNoDiffButNoInterestingParent();
			return false;
		}
	}

	public override bool RequiresCommitBody() {
		return false;
	}

	/// <summary>
	/// Return how many times a changed path filter correctly predicted that a
	/// path was changed in a commit, for statistics gathering purposes.
	/// </summary>
	/// <value>count of true positives</value>
	/// <remarks>Deprecated. See <see cref="RevWalk.GetRevFilterStats"/></remarks>
	public virtual long ChangedPathFilterTruePositive => stats.ChangedPathFilterTruePositive;

	/// <summary>
	/// Return how many times a changed path filter wrongly predicted that a path
	/// was changed in a commit, for statistics gathering purposes.
	/// </summary>
	/// <value>count of false positives</value>
	/// <remarks>Deprecated. See <see cref="RevWalk.GetRevFilterStats"/></remarks>
	public virtual long ChangedPathFilterFalsePositive => stats.ChangedPathFilterFalsePositive;

	/// <summary>
	/// Return how many times a changed path filter predicted that a path was not
	/// changed in a commit (allowing that commit to be skipped), for statistics
	/// gathering purposes.
	/// </summary>
	/// <value>count of negatives</value>
	/// <remarks>Deprecated. See <see cref="RevWalk.GetRevFilterStats"/></remarks>
	public virtual long ChangedPathFilterNegative => stats.ChangedPathFilterNegative;

	private void UpdateFollowFilter(ObjectId[] trees, DiffConfig cfg, RevCommit commit) {
		TreeWalk tw = pathFilter;
		FollowFilter oldFilter = (FollowFilter)tw.Filter;
		tw.Filter = TreeFilter.AnyDiff;
		tw.Reset(trees);
		List<DiffEntry> files = DiffEntry.Scan(tw);
		RenameDetector rd = new RenameDetector(tw.ObjectReader, cfg);
		rd.AddAll(files);
		files = rd.Compute();
		TreeFilter newFilter = oldFilter;
		foreach (DiffEntry ent in files) {
			if (IsRename(ent) && ent.NewPath.Equals(oldFilter.Path)) {
				newFilter = FollowFilter.Create(ent.OldPath, cfg);
				RenameCallback callback = oldFilter.RenameCallback;
				if (callback != null) {
					callback.Renamed(ent, commit);
					// forward the callback to the new follow filter
					((FollowFilter)newFilter).RenameCallback = callback;
				}
				break;
			}
		}
		tw.Filter = newFilter;
	}

	private static bool IsRename(DiffEntry ent) {
		return ent.GetChangeType() == DiffEntry.ChangeType.Rename || ent.GetChangeType() == DiffEntry.ChangeType.Copy;
	}
}
