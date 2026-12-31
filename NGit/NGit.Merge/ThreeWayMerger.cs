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
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using RevCommit = NGit.Revwalk.RevCommit;
using RevTree = NGit.Revwalk.RevTree;

/// <summary>A merge of 2 trees, using a common base ancestor tree.</summary>
public abstract class ThreeWayMerger : Merger {
	private RevTree baseTree;

	private ObjectId baseCommitId;

	/// <summary>Create a new merge instance for a repository.</summary>
	/// <param name="local">the repository this merger will read and write data on.</param>
	protected internal ThreeWayMerger(global::NGit.Repository local) : base(local) {
	}

	/// <summary>Create a new merge instance for a repository.</summary>
	/// <param name="local">the repository this merger will read and write data on.</param>
	/// <param name="inCore">perform the merge in core with no working folder involved</param>
	protected internal ThreeWayMerger(global::NGit.Repository local, bool inCore) : this(local) {
	}

	/// <summary>Create a new in-core merge instance from an inserter.</summary>
	/// <param name="inserter">the inserter to write objects to.</param>
	protected internal ThreeWayMerger(global::NGit.ObjectInserter inserter) : base(inserter) {
	}

	/// <summary>Set the common ancestor tree.</summary>
	/// <param name="id">
	/// common base treeish; null to automatically compute the common
	///            base from the input commits during
	///            <see cref="ThreeWayMerger.Merge"/>.
	/// </param>
	/// <exception cref="IncorrectObjectTypeException">the object is not a treeish.</exception>
	/// <exception cref="MissingObjectException">the object does not exist.</exception>
	/// <exception cref="System.IO.IOException">the object could not be read.</exception>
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

	public override ObjectId BaseCommitId => baseCommitId;

	/// <summary>Create an iterator to walk the merge base.</summary>
	/// <returns>
	/// an iterator over the caller-specified merge base, or the natural
	///         merge base of the two input commits.
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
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
		return OpenTree(baseCommit.Tree);
	}
}
