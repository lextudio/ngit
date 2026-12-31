/*
 * Copyright (C) 2008-2013, Google Inc.
 * Copyright (C) 2016, Laurent Delaigue <laurent.delaigue@obeo.fr> and others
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
using CanonicalTreeParser = NGit.Treewalk.CanonicalTreeParser;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitText = NGit.Internal.JGitText;
using NoMergeBaseException = NGit.Errors.NoMergeBaseException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;
using ProgressMonitor = NGit.ProgressMonitor;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFilter = NGit.Revwalk.Filter.RevFilter;
using RevObject = NGit.Revwalk.RevObject;
using RevTree = NGit.Revwalk.RevTree;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>
/// Instance of a specific <see cref="MergeStrategy"/> for a
/// single <see cref="Repository"/>.
/// </summary>
public abstract class Merger {
	/// <summary>The repository this merger operates on.</summary>
	/// <remarks>
	/// Null if and only if the merger was constructed with <see cref="Merger"/>. Callers that want to assume the repo is not null
	/// (e.g. because of a previous check that the merger is not in-core) may use
	/// <see cref="Merger.NonNullRepo"/>.
	/// </remarks>
	protected internal readonly global::NGit.Repository db;

	/// <summary>Reader to support <see cref="Merger.walk"/> and other object loading.</summary>
	protected internal ObjectReader reader;

	/// <summary>A RevWalk for computing merge bases, or listing incoming commits.</summary>
	protected internal RevWalk walk;

	private global::NGit.ObjectInserter inserter;

	/// <summary>The original objects supplied in the merge; this can be any tree-ish.</summary>
	protected internal RevObject[] sourceObjects;

	/// <summary>If <see cref="Merger.sourceObjects"/>[i] is a commit, this is the commit.</summary>
	protected internal RevCommit[] sourceCommits;

	/// <summary>The trees matching every entry in <see cref="Merger.sourceObjects"/>.</summary>
	protected internal RevTree[] sourceTrees;

	/// <summary>A progress monitor.</summary>
	protected internal ProgressMonitor monitor = NullProgressMonitor.INSTANCE;

	/// <summary>Create a new merge instance for a repository.</summary>
	/// <param name="local">the repository this merger will read and write data on.</param>
	protected internal Merger(global::NGit.Repository local) {
		if (local == null) {
			throw new System.NullReferenceException(JGitText.Get().repositoryIsRequired);
		}
		db = local;
		inserter = local.NewObjectInserter();
		reader = inserter.NewReader();
		walk = new RevWalk(reader);
	}

	/// <summary>Create a new in-core merge instance from an inserter.</summary>
	/// <param name="oi">
	/// the inserter to write objects to. Will be closed at the
	///            conclusion of <c>merge</c>, unless <c>flush</c> is false.
	/// </param>
	protected internal Merger(global::NGit.ObjectInserter oi) {
		db = null;
		inserter = oi;
		reader = oi.NewReader();
		walk = new RevWalk(reader);
	}

	/// <summary>Get the repository this merger operates on.</summary>
	/// <value>the repository this merger operates on.</value>
	public virtual global::NGit.Repository Repository => db;

	/// <summary>Get non-null repository instance</summary>
	/// <returns>non-null repository instance</returns>
	/// <exception cref="System.NullReferenceException">if the merger was constructed without a repository.</exception>
	protected internal virtual global::NGit.Repository NonNullRepo() {
		if (db == null) {
			throw new System.NullReferenceException(JGitText.Get().repositoryIsRequired);
		}
		return db;
	}

	/// <summary>
	/// Get an object writer to create objects, writing objects to
	/// <see cref="Merger.Repository"/>
	/// </summary>
	/// <value>
	/// an object writer to create objects, writing objects to
	///         <see cref="Merger.Repository"/> (if a repository was provided).
	/// </value>
	public virtual global::NGit.ObjectInserter ObjectInserter {
		get {
			return inserter;
		}
		set {
			walk.Close();
			reader.Close();
			inserter.Close();
			inserter = value;
			reader = value.NewReader();
			walk = new RevWalk(reader);
		}
	}

	/// <summary>Merge together two or more tree-ish objects.</summary>
	/// <param name="tips">
	/// source trees to be combined together. The merge base is not
	///            included in this set.
	/// </param>
	/// <returns>
	/// true if the merge was completed without conflicts; false if the
	///         merge strategy cannot handle this merge or there were conflicts
	///         preventing it from automatically resolving all paths.
	/// </returns>
	/// <exception cref="IncorrectObjectTypeException">
	/// one of the input objects is not a commit, but the strategy
	///             requires it to be a commit.
	/// </exception>
	/// <exception cref="System.IO.IOException">
	/// one or more sources could not be read, or outputs could not
	///             be written to the Repository.
	/// </exception>
	/// <remarks>
	/// Any tree-ish may be supplied as inputs. Commits and/or tags pointing at
	/// trees or commits may be passed as input objects.
	/// </remarks>
	public virtual bool Merge(params AnyObjectId[] tips) {
		return Merge(true, tips);
	}

	/// <summary>Merge together two or more tree-ish objects.</summary>
	/// <param name="flush">
	/// whether to flush and close the underlying object inserter when
	///            finished to store any content-merged blobs and virtual merged
	///            bases; if false, callers are responsible for flushing.
	/// </param>
	/// <param name="tips">
	/// source trees to be combined together. The merge base is not
	///            included in this set.
	/// </param>
	/// <returns>
	/// true if the merge was completed without conflicts; false if the
	///         merge strategy cannot handle this merge or there were conflicts
	///         preventing it from automatically resolving all paths.
	/// </returns>
	/// <exception cref="IncorrectObjectTypeException">
	/// one of the input objects is not a commit, but the strategy
	///             requires it to be a commit.
	/// </exception>
	/// <exception cref="System.IO.IOException">
	/// one or more sources could not be read, or outputs could not
	///             be written to the Repository.
	/// </exception>
	/// <remarks>
	/// Any tree-ish may be supplied as inputs. Commits and/or tags pointing at
	/// trees or commits may be passed as input objects.
	/// </remarks>
	public virtual bool Merge(bool flush, params AnyObjectId[] tips) {
		sourceObjects = new RevObject[tips.Length];
		for (int i = 0; i < tips.Length; i++) {
			sourceObjects[i] = walk.ParseAny(tips[i]);
		}
		sourceCommits = new RevCommit[sourceObjects.Length];
		for (int i = 0; i < sourceObjects.Length; i++) {
			try {
				sourceCommits[i] = walk.ParseCommit(sourceObjects[i]);
			}
			catch (IncorrectObjectTypeException err) {
				sourceCommits[i] = null;
			}
		}
		sourceTrees = new RevTree[sourceObjects.Length];
		for (int i = 0; i < sourceObjects.Length; i++) {
			sourceTrees[i] = walk.ParseTree(sourceObjects[i]);
		}
		try {
			bool ok = MergeImpl();
			if (ok && flush) {
				inserter.Flush();
			}
			return ok;
		}
		finally {
			if (flush) {
				inserter.Close();
			}
			reader.Close();
		}
	}

	/// <summary>Get the ID of the commit that was used as merge base for merging</summary>
	/// <value>
	/// the ID of the commit that was used as merge base for merging, or
	///         null if no merge base was used or it was set manually
	/// </value>
	public abstract ObjectId BaseCommitId { get; }

	/// <summary>Return the merge base of two commits.</summary>
	/// <param name="a">the first commit in <see cref="Merger.sourceObjects"/>.</param>
	/// <param name="b">the second commit in <see cref="Merger.sourceObjects"/>.</param>
	/// <returns>the merge base of two commits</returns>
	/// <exception cref="IncorrectObjectTypeException">one of the input objects is not a commit.</exception>
	/// <exception cref="System.IO.IOException">objects are missing or multiple merge bases were found.</exception>
	protected internal virtual RevCommit GetBaseCommit(RevCommit a, RevCommit b) {
		walk.Reset();
		walk.RevFilter = RevFilter.MERGE_BASE;
		walk.MarkStart(a);
		walk.MarkStart(b);
		RevCommit @base = walk.Next();
		if (@base == null) {
			return null;
		}
		RevCommit base2 = walk.Next();
		if (base2 != null) {
			throw new NoMergeBaseException(NoMergeBaseException.MergeBaseFailureReason.MULTIPLE_MERGE_BASES_NOT_SUPPORTED, MessageFormat.Format(JGitText.Get().multipleMergeBasesFor, a.Name(), b.Name(), @base.Name(), base2.Name()));
		}
		return @base;
	}

	/// <summary>Open an iterator over a tree.</summary>
	/// <param name="treeId">the tree to scan; must be a tree (not a treeish).</param>
	/// <returns>an iterator for the tree.</returns>
	/// <exception cref="IncorrectObjectTypeException">the input object is not a tree.</exception>
	/// <exception cref="System.IO.IOException">the tree object is not found or cannot be read.</exception>
	protected internal virtual AbstractTreeIterator OpenTree(AnyObjectId treeId) {
		return new CanonicalTreeParser(null, reader, treeId);
	}

	/// <summary>Execute the merge.</summary>
	/// <returns>
	/// true if the merge was completed without conflicts; false if the
	///         merge strategy cannot handle this merge or there were conflicts
	///         preventing it from automatically resolving all paths.
	/// </returns>
	/// <exception cref="IncorrectObjectTypeException">
	/// one of the input objects is not a commit, but the strategy
	///             requires it to be a commit.
	/// </exception>
	/// <exception cref="System.IO.IOException">
	/// one or more sources could not be read, or outputs could not
	///             be written to the Repository.
	/// </exception>
	/// <remarks>
	/// This method is called from <see cref="Merger.Merge"/> after the
	/// <see cref="Merger.sourceObjects"/>, <see cref="Merger.sourceCommits"/> and <see cref="Merger.sourceTrees"/>
	/// have been populated.
	/// </remarks>
	protected internal abstract bool MergeImpl();

	/// <summary>Get resulting tree.</summary>
	/// <value>resulting tree, if <see cref="Merger.Merge"/> returned true.</value>
	public abstract ObjectId ResultTreeId { get; }

	/// <summary>Set a progress monitor.</summary>
	/// <param name="monitor">
	/// Monitor to use, can be null to indicate no progress reporting
	///            is desired.
	/// </param>
	public virtual void SetProgressMonitor(ProgressMonitor monitor) {
		if (monitor == null) {
			this.monitor = NullProgressMonitor.INSTANCE;
		}
		else {
			this.monitor = monitor;
		}
	}
}
