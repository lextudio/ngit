/*
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2012, Research In Motion Limited and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Merge;

using Sharpen;
using AbstractTreeIterator = NGit.Treewalk.AbstractTreeIterator;
using AnyObjectId = NGit.AnyObjectId;
using EmptyTreeIterator = NGit.Treewalk.EmptyTreeIterator;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevTree = NGit.Revwalk.RevTree;

/*
 * A merge of 2 trees, using a common base ancestor tree.
 */
public abstract class ThreeWayMerger : Merger {
	private RevTree baseTree;

	private ObjectId baseCommitId;

	/*
	 * Create a new merge instance for a repository.
	 *
	 * @param local
	 *            the repository this merger will read and write data on.
	 */
	protected internal ThreeWayMerger(Repository local) : base(local) {
	}

	/*
	 * Create a new merge instance for a repository.
	 *
	 * @param local
	 *            the repository this merger will read and write data on.
	 * @param inCore
	 *            perform the merge in core with no working folder involved
	 */
	protected internal ThreeWayMerger(Repository local, bool inCore) : this(local) {
	}

	/*
	 * Create a new in-core merge instance from an inserter.
	 *
	 * @param inserter
	 *            the inserter to write objects to.
	 * @since 4.8
	 */
	protected internal ThreeWayMerger(ObjectInserter inserter) : base(inserter) {
	}

	/*
	 * Set the common ancestor tree.
	 *
	 * @param id
	 *            common base treeish; null to automatically compute the common
	 *            base from the input commits during
	 *            {@link #merge(AnyObjectId...)}.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             the object is not a treeish.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the object does not exist.
	 * @throws java.io.IOException
	 *             the object could not be read.
	 */
	public virtual void SetBase(AnyObjectId id) {
		if (id != null) {
			baseTree = walk.ParseTree(id);
		}
		else {
			baseTree = null;
		}
	}

	public override bool Merge(params AnyObjectId[] tips) {
		if (tips.Length != 2) {
			return false;
		}
		return base.Merge(tips);
	}

	public override ObjectId GetBaseCommitId() {
		return baseCommitId;
	}

	/*
	 * Create an iterator to walk the merge base.
	 *
	 * @return an iterator over the caller-specified merge base, or the natural
	 *         merge base of the two input commits.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	protected internal virtual AbstractTreeIterator MergeBase() {
		if (baseTree != null) {
			return OpenTree(baseTree);
		}
		RevCommit baseCommit = (baseCommitId != null) ? walk.ParseCommit(baseCommitId) : GetBaseCommit(sourceCommits[0], sourceCommits[1]);
		if (baseCommit == null) {
			baseCommitId = null;
			return new EmptyTreeIterator();
		}
		baseCommitId = baseCommit.ToObjectId();
		return OpenTree(baseCommit.GetTree());
	}
}
