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

/*
 * Filter applying a {@link org.eclipse.jgit.treewalk.filter.TreeFilter} against
 * changed paths in each commit.
 * <p>
 * Each commit is differenced concurrently against all of its parents to look
 * for tree entries that are interesting to the
 * {@link org.eclipse.jgit.treewalk.filter.TreeFilter}.
 *
 * @since 3.5
 */
public class TreeRevFilter : RevFilter {
	private const int PARSED = RevWalk.PARSED;

	private const int UNINTERESTING = RevWalk.UNINTERESTING;

	private const int FILTER_APPLIED = RevWalk.TREE_REV_FILTER_APPLIED;

	private readonly int rewriteFlag;

	private readonly TreeWalk pathFilter;

	private readonly TreeFilter.MutableBoolean changedPathFilterUsed = new TreeFilter.MutableBoolean();

	private readonly RevWalk.RevFilterStats stats;

	/*
	 * Create a {@link org.eclipse.jgit.revwalk.filter.RevFilter} from a
	 * {@link org.eclipse.jgit.treewalk.filter.TreeFilter}.
	 *
	 * @param walker
	 *            walker used for reading trees.
	 * @param t
	 *            filter to compare against any changed paths in each commit. If
	 *            a {@link org.eclipse.jgit.revwalk.FollowFilter}, will be
	 *            replaced with a new filter following new paths after a rename.
	 * @since 3.5
	 */
	public TreeRevFilter(RevWalk walker, TreeFilter t) : this(walker, t, 0) {
	}

	/*
	 * Create a filter for the first phase of a parent-rewriting limited
	 * revision walk.
	 * <p>
	 * This filter is ANDed to evaluate before all other filters and ties the
	 * configured {@link TreeFilter} into the revision walking process.
	 * <p>
	 * If no interesting tree entries are found the commit is colored with
	 * {@code rewriteFlag}, allowing a later pass implemented by
	 * {@link RewriteGenerator} to remove those colored commits from the DAG.
	 *
	 * @see RewriteGenerator
	 *
	 * @param walker
	 *            walker used for reading trees.
	 * @param t
	 *            filter to compare against any changed paths in each commit. If
	 *            a {@link FollowFilter}, will be replaced with a new filter
	 *            following new paths after a rename.
	 * @param rewriteFlag
	 *            flag to color commits to be removed from the simplified DAT.
	 */
	internal TreeRevFilter(RevWalk walker, TreeFilter t, int rewriteFlag) {
		pathFilter = new TreeWalk(walker.reader);
		pathFilter.SetFilter(t);
		pathFilter.SetRecursive(t.ShouldBeRecursive());
		this.rewriteFlag = rewriteFlag;
		stats = walker.GetRevFilterStats();
	}

	public override RevFilter Clone() {
		throw new System.NotSupportedException();
	}

	public override bool Include(RevWalk walker, RevCommit c) {
		c.flags |= FILTER_APPLIED;
		stats.IncrementCommitsThroughTreeRevFilter();
		bool shouldInclude = ShouldInclude(walker, c);
		if (!shouldInclude) {
			c.flags |= rewriteFlag;
		}
		return shouldInclude;
	}

	private bool ShouldInclude(RevWalk walker, RevCommit c) {
		changedPathFilterUsed.Reset();
		TreeFilter tf = pathFilter.GetFilter();
		bool shouldTreeWalk = tf.ShouldTreeWalk(c, walker, changedPathFilterUsed);
		if (!shouldTreeWalk) {
			stats.IncrementChangedPathFilterNegative();
			if (c.GetParentCount() > 1) {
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
		RevCommit[] pList = c.GetParents();
		int nParents = pList.Length;
		TreeWalk tw = pathFilter;
		ObjectId[] trees = new ObjectId[nParents + 1];
		for (int i = 0; i < nParents; i++) {
			RevCommit p = c.GetParent(i);
			if ((p.flags & PARSED) == 0) {
				p.ParseHeaders(walker);
			}
			trees[i] = p.GetTree();
		}
		trees[nParents] = c.GetTree();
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
			if (adds > 0 && tw.GetFilter() is FollowFilter) {
				// One of the paths we care about was added in this
				// commit. We need to update our filter to its older
				// name, if we can discover it. Find out what that is.
				//
				UpdateFollowFilter(trees, ((FollowFilter)tw.GetFilter()).cfg, c);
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
					if ((p.flags & UNINTERESTING) != 0) {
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
					tw.Reset(pList[i].GetTree());
					if (!tw.Next()) {
						pList[i].parents = RevCommit.NO_PARENTS;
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

	/*
	 * Return how many times a changed path filter correctly predicted that a
	 * path was changed in a commit, for statistics gathering purposes.
	 *
	 * @return count of true positives
	 * @since 6.7
	 * @deprecated See {@link RevWalk#getRevFilterStats()}
	 */
	public virtual long GetChangedPathFilterTruePositive() {
		return stats.GetChangedPathFilterTruePositive();
	}

	/*
	 * Return how many times a changed path filter wrongly predicted that a path
	 * was changed in a commit, for statistics gathering purposes.
	 *
	 * @return count of false positives
	 * @since 6.7
	 * @deprecated See {@link RevWalk#getRevFilterStats()}
	 */
	public virtual long GetChangedPathFilterFalsePositive() {
		return stats.GetChangedPathFilterFalsePositive();
	}

	/*
	 * Return how many times a changed path filter predicted that a path was not
	 * changed in a commit (allowing that commit to be skipped), for statistics
	 * gathering purposes.
	 *
	 * @return count of negatives
	 * @since 6.7
	 * @deprecated See {@link RevWalk#getRevFilterStats()}
	 */
	public virtual long GetChangedPathFilterNegative() {
		return stats.GetChangedPathFilterNegative();
	}

	private void UpdateFollowFilter(ObjectId[] trees, DiffConfig cfg, RevCommit commit) {
		TreeWalk tw = pathFilter;
		FollowFilter oldFilter = (FollowFilter)tw.GetFilter();
		tw.SetFilter(TreeFilter.ANY_DIFF);
		tw.Reset(trees);
		List<DiffEntry> files = DiffEntry.Scan(tw);
		RenameDetector rd = new RenameDetector(tw.GetObjectReader(), cfg);
		rd.AddAll(files);
		files = rd.Compute();
		TreeFilter newFilter = oldFilter;
		foreach (DiffEntry ent in files) {
			if (IsRename(ent) && ent.GetNewPath().Equals(oldFilter.GetPath())) {
				newFilter = FollowFilter.Create(ent.GetOldPath(), cfg);
				RenameCallback callback = oldFilter.GetRenameCallback();
				if (callback != null) {
					callback.Renamed(ent, commit);
					// forward the callback to the new follow filter
					((FollowFilter)newFilter).SetRenameCallback(callback);
				}
				break;
			}
		}
		tw.SetFilter(newFilter);
	}

	private static bool IsRename(DiffEntry ent) {
		return ent.GetChangeType() == DiffEntry.ChangeType.RENAME || ent.GetChangeType() == DiffEntry.ChangeType.COPY;
	}
}
