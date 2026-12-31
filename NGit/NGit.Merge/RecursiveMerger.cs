/*
 * Copyright (C) 2012, Research In Motion Limited
 * Copyright (C) 2012, Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
/*
 * Contributors:
 *    George Young - initial API and implementation
 *    Christian Halstrick - initial API and implementation
 */
namespace NGit.Merge;

using Sharpen;
using AbstractTreeIterator = NGit.Treewalk.AbstractTreeIterator;
using CommitBuilder = NGit.CommitBuilder;
using Config = NGit.Config;
using DirCache = NGit.Dircache.DirCache;
using EmptyTreeIterator = NGit.Treewalk.EmptyTreeIterator;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitText = NGit.Internal.JGitText;
using NoMergeBaseException = NGit.Errors.NoMergeBaseException;
using ObjectId = NGit.ObjectId;
using PersonIdent = NGit.PersonIdent;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFilter = NGit.Revwalk.Filter.RevFilter;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;

/// <summary>
/// A three-way merger performing a content-merge if necessary across multiple
/// bases using recursion
///
/// This merger extends the resolve merger and does several things differently:
///
/// - allow more than one merge base, up to a maximum
///
/// - uses "Lists" instead of Arrays for chained types
///
/// - recursively merges the merge bases together to compute a usable base
/// </summary>
public class RecursiveMerger : ResolveMerger {
	/// <summary>
	/// The maximum number of merge bases. This merge will stop when the number
	/// of merge bases exceeds this value
	/// </summary>
	public readonly int MAX_BASES = 200;

	/// <summary>
	/// Normal recursive merge when you want a choice of DirCache placement
	/// inCore
	/// </summary>
	/// <param name="local">a <see cref="global::NGit.Repository"/> object.</param>
	/// <param name="inCore">a boolean.</param>
	protected internal RecursiveMerger(global::NGit.Repository local, bool inCore) : base(local, inCore) {
	}

	/// <summary>Normal recursive merge, implies not inCore</summary>
	/// <param name="local">a <see cref="global::NGit.Repository"/> object.</param>
	protected internal RecursiveMerger(global::NGit.Repository local) : this(local, false) {
	}

	/// <summary>Normal recursive merge, implies inCore.</summary>
	/// <param name="inserter">an <see cref="global::NGit.ObjectInserter"/> object.</param>
	/// <param name="config">the repository configuration</param>
	protected internal RecursiveMerger(global::NGit.ObjectInserter inserter, Config config) : base(inserter, config) {
	}

	/// <summary>
	/// Get a single base commit for two given commits. If the two source commits
	/// have more than one base commit recursively merge the base commits
	/// together until you end up with a single base commit.
	/// </summary>
	protected internal override RevCommit GetBaseCommit(RevCommit a, RevCommit b) {
		return GetBaseCommit(a, b, 0);
	}

	/// <summary>
	/// Get a single base commit for two given commits. If the two source commits
	/// have more than one base commit recursively merge the base commits
	/// together until a virtual common base commit has been found.
	/// </summary>
	/// <param name="a">the first commit to be merged</param>
	/// <param name="b">the second commit to be merged</param>
	/// <param name="callDepth">the callDepth when this method is called recursively</param>
	/// <returns>
	/// the merge base of two commits. If a criss-cross merge required a
	///         synthetic merge base this commit is visible only the merger's
	///         RevWalk and will not be in the repository.
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <exception cref="IncorrectObjectTypeException">one of the input objects is not a commit.</exception>
	/// <exception cref="NoMergeBaseException">
	/// too many merge bases are found or the computation of a common
	///             merge base failed (e.g. because of a conflict).
	/// </exception>
	protected internal virtual RevCommit GetBaseCommit(RevCommit a, RevCommit b, int callDepth) {
		ArrayList<RevCommit> baseCommits = new ArrayList<RevCommit>();
		walk.Reset();
		walk.RevFilter = RevFilter.MERGE_BASE;
		walk.MarkStart(a);
		walk.MarkStart(b);
		RevCommit c;
		while ((c = walk.Next()) != null) {
			baseCommits.Add(c);
		}
		if (baseCommits.IsEmpty()) {
			return null;
		}
		if (baseCommits.Size() == 1) {
			return baseCommits.Get(0);
		}
		if (baseCommits.Size() >= MAX_BASES) {
			throw new NoMergeBaseException(NoMergeBaseException.MergeBaseFailureReason.TOO_MANY_MERGE_BASES, MessageFormat.Format(JGitText.Get().mergeRecursiveTooManyMergeBasesFor, Integer.ValueOf(MAX_BASES), a.Name(), b.Name(), Integer.ValueOf(baseCommits.Size())));
		}
		// We know we have more than one base commit. We have to do merges now
		// to determine a single base commit. We don't want to spoil the current
		// dircache and working tree with the results of this intermediate
		// merges. Therefore set the dircache to a new in-memory dircache and
		// disable that we update the working-tree. We set this back to the
		// original values once a single base commit is created.
		RevCommit currentBase = baseCommits.Get(0);
		DirCache oldDircache = dircache;
		bool oldIncore = inCore;
		WorkingTreeIterator oldWTreeIt = workingTreeIterator;
		workingTreeIterator = null;
		try {
			dircache = DirCache.Read(reader, currentBase.Tree);
			inCore = true;
			List<RevCommit> parents = new ArrayList<RevCommit>();
			parents.Add(currentBase);
			for (int commitIdx = 1; commitIdx < baseCommits.Size(); commitIdx++) {
				RevCommit nextBase = baseCommits.Get(commitIdx);
				if (commitIdx >= MAX_BASES) {
					throw new NoMergeBaseException(NoMergeBaseException.MergeBaseFailureReason.TOO_MANY_MERGE_BASES, MessageFormat.Format(JGitText.Get().mergeRecursiveTooManyMergeBasesFor, Integer.ValueOf(MAX_BASES), a.Name(), b.Name(), Integer.ValueOf(baseCommits.Size())));
				}
				parents.Add(nextBase);
				RevCommit bc = GetBaseCommit(currentBase, nextBase, callDepth + 1);
				AbstractTreeIterator bcTree = (bc == null) ? new EmptyTreeIterator() : OpenTree(bc.Tree);
				if (MergeTrees(bcTree, currentBase.Tree, nextBase.Tree, true)) {
					currentBase = CreateCommitForTree(resultTree, parents);
				}
				else {
					string failedPaths = FailingPathsMessage();
					throw new NoMergeBaseException(NoMergeBaseException.MergeBaseFailureReason.CONFLICTS_DURING_MERGE_BASE_CALCULATION, MessageFormat.Format(JGitText.Get().mergeRecursiveConflictsWhenMergingCommonAncestors, currentBase.GetName(), nextBase.GetName(), failedPaths));
				}
			}
		}
		finally {
			inCore = oldIncore;
			dircache = oldDircache;
			workingTreeIterator = oldWTreeIt;
			unmergedPaths.Clear();
			mergeResults.Clear();
			failingPaths.Clear();
		}
		return currentBase;
	}

	/// <summary>
	/// Create a new commit by explicitly specifying the content tree and the
	/// parents. The commit message is not set and author/committer are set to
	/// the current user.
	/// </summary>
	/// <param name="tree">the tree this commit should capture</param>
	/// <param name="parents">the list of parent commits</param>
	/// <returns>a new commit visible only within this merger's RevWalk.</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private RevCommit CreateCommitForTree(ObjectId tree, List<RevCommit> parents) {
		CommitBuilder c = new CommitBuilder();
		c.SetTreeId(tree);
		c.SetParentIds(parents);
		c.Author = MockAuthor(parents);
		c.Committer = c.Author;
		return RevCommit.Parse(walk, c.Build());
	}

	private static PersonIdent MockAuthor(List<RevCommit> parents) {
		string name = (typeof(RecursiveMerger)).GetSimpleName();
		int time = 0;
		foreach (RevCommit p in parents) {
			time = JavaMath.Max(time, p.CommitTime);
		}
		return new PersonIdent(name, name + "@JGit", Instant.OfEpochSecond(time + 1), ZoneOffset.UTC);
	}

	private string FailingPathsMessage() {
		int max = 25;
		string failedPaths = failingPaths.EntrySet().Stream().Limit(max).Map<string>(new FunctionLambda<Map.Entry<string, ResolveMerger.MergeFailureReason>, string>((entry) => entry.GetKey() + ":" + entry.GetValue())).Collect<string, object>(Collectors.Joining(Strings.Chars("\n")));
		//$NON-NLS-1$
		if (failingPaths.Size() > max) {
			failedPaths = Strings.Format("%s\n... (%s failing paths omitted)", failedPaths, Integer.ValueOf(failingPaths.Size() - max));
		}
		return failedPaths;
	}
}
