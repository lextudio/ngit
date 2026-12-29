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
using ObjectInserter = NGit.ObjectInserter;
using ObjectReader = NGit.ObjectReader;
using ProgressMonitor = NGit.ProgressMonitor;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFilter = NGit.Revwalk.Filter.RevFilter;
using RevObject = NGit.Revwalk.RevObject;
using RevTree = NGit.Revwalk.RevTree;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * Instance of a specific {@link org.eclipse.jgit.merge.MergeStrategy} for a
 * single {@link org.eclipse.jgit.lib.Repository}.
 */
public abstract class Merger {
	/*
	 * The repository this merger operates on.
	 * <p>
	 * Null if and only if the merger was constructed with {@link
	 * #Merger(ObjectInserter)}. Callers that want to assume the repo is not null
	 * (e.g. because of a previous check that the merger is not in-core) may use
	 * {@link #nonNullRepo()}.
	 */
	protected internal readonly Repository db;

	/* Reader to support {@link #walk} and other object loading. */
	protected internal ObjectReader reader;

	/* A RevWalk for computing merge bases, or listing incoming commits. */
	protected internal RevWalk walk;

	private ObjectInserter inserter;

	/* The original objects supplied in the merge; this can be any tree-ish. */
	protected internal RevObject[] sourceObjects;

	/* If {@link #sourceObjects}[i] is a commit, this is the commit. */
	protected internal RevCommit[] sourceCommits;

	/* The trees matching every entry in {@link #sourceObjects}. */
	protected internal RevTree[] sourceTrees;

	/*
	 * A progress monitor.
	 *
	 * @since 4.2
	 */
	protected internal ProgressMonitor monitor = NullProgressMonitor.INSTANCE;

	/*
	 * Create a new merge instance for a repository.
	 *
	 * @param local
	 *            the repository this merger will read and write data on.
	 */
	protected internal Merger(Repository local) {
		if (local == null) {
			throw new System.NullReferenceException(JGitText.Get().repositoryIsRequired);
		}
		db = local;
		inserter = local.NewObjectInserter();
		reader = inserter.NewReader();
		walk = new RevWalk(reader);
	}

	/*
	 * Create a new in-core merge instance from an inserter.
	 *
	 * @param oi
	 *            the inserter to write objects to. Will be closed at the
	 *            conclusion of {@code merge}, unless {@code flush} is false.
	 * @since 4.8
	 */
	protected internal Merger(ObjectInserter oi) {
		db = null;
		inserter = oi;
		reader = oi.NewReader();
		walk = new RevWalk(reader);
	}

	/*
	 * Get the repository this merger operates on.
	 *
	 * @return the repository this merger operates on.
	 */
	public virtual Repository GetRepository() {
		return db;
	}

	/*
	 * Get non-null repository instance
	 *
	 * @return non-null repository instance
	 * @throws java.lang.NullPointerException
	 *             if the merger was constructed without a repository.
	 * @since 4.8
	 */
	protected internal virtual Repository NonNullRepo() {
		if (db == null) {
			throw new System.NullReferenceException(JGitText.Get().repositoryIsRequired);
		}
		return db;
	}

	/*
	 * Get an object writer to create objects, writing objects to
	 * {@link #getRepository()}
	 *
	 * @return an object writer to create objects, writing objects to
	 *         {@link #getRepository()} (if a repository was provided).
	 */
	public virtual ObjectInserter GetObjectInserter() {
		return inserter;
	}

	/*
	 * Set the inserter this merger will use to create objects.
	 * <p>
	 * If an inserter was already set on this instance (such as by a prior set,
	 * or a prior call to {@link #getObjectInserter()}), the prior inserter as
	 * well as the in-progress walk will be released.
	 *
	 * @param oi
	 *            the inserter instance to use. Must be associated with the
	 *            repository instance returned by {@link #getRepository()} (if a
	 *            repository was provided). Will be closed at the conclusion of
	 *            {@code merge}, unless {@code flush} is false.
	 */
	public virtual void SetObjectInserter(ObjectInserter oi) {
		walk.Close();
		reader.Close();
		inserter.Close();
		inserter = oi;
		reader = oi.NewReader();
		walk = new RevWalk(reader);
	}

	/*
	 * Merge together two or more tree-ish objects.
	 * <p>
	 * Any tree-ish may be supplied as inputs. Commits and/or tags pointing at
	 * trees or commits may be passed as input objects.
	 *
	 * @param tips
	 *            source trees to be combined together. The merge base is not
	 *            included in this set.
	 * @return true if the merge was completed without conflicts; false if the
	 *         merge strategy cannot handle this merge or there were conflicts
	 *         preventing it from automatically resolving all paths.
	 * @throws IncorrectObjectTypeException
	 *             one of the input objects is not a commit, but the strategy
	 *             requires it to be a commit.
	 * @throws java.io.IOException
	 *             one or more sources could not be read, or outputs could not
	 *             be written to the Repository.
	 */
	public virtual bool Merge(params AnyObjectId[] tips) {
		return Merge(true, tips);
	}

	/*
	 * Merge together two or more tree-ish objects.
	 * <p>
	 * Any tree-ish may be supplied as inputs. Commits and/or tags pointing at
	 * trees or commits may be passed as input objects.
	 *
	 * @since 3.5
	 * @param flush
	 *            whether to flush and close the underlying object inserter when
	 *            finished to store any content-merged blobs and virtual merged
	 *            bases; if false, callers are responsible for flushing.
	 * @param tips
	 *            source trees to be combined together. The merge base is not
	 *            included in this set.
	 * @return true if the merge was completed without conflicts; false if the
	 *         merge strategy cannot handle this merge or there were conflicts
	 *         preventing it from automatically resolving all paths.
	 * @throws IncorrectObjectTypeException
	 *             one of the input objects is not a commit, but the strategy
	 *             requires it to be a commit.
	 * @throws java.io.IOException
	 *             one or more sources could not be read, or outputs could not
	 *             be written to the Repository.
	 */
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

	/*
	 * Get the ID of the commit that was used as merge base for merging
	 *
	 * @return the ID of the commit that was used as merge base for merging, or
	 *         null if no merge base was used or it was set manually
	 * @since 3.2
	 */
	public abstract ObjectId GetBaseCommitId();

	/*
	 * Return the merge base of two commits.
	 *
	 * @param a
	 *            the first commit in {@link #sourceObjects}.
	 * @param b
	 *            the second commit in {@link #sourceObjects}.
	 * @return the merge base of two commits
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             one of the input objects is not a commit.
	 * @throws java.io.IOException
	 *             objects are missing or multiple merge bases were found.
	 * @since 3.0
	 */
	protected internal virtual RevCommit GetBaseCommit(RevCommit a, RevCommit b) {
		walk.Reset();
		walk.SetRevFilter(RevFilter.MERGE_BASE);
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

	/*
	 * Open an iterator over a tree.
	 *
	 * @param treeId
	 *            the tree to scan; must be a tree (not a treeish).
	 * @return an iterator for the tree.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             the input object is not a tree.
	 * @throws java.io.IOException
	 *             the tree object is not found or cannot be read.
	 */
	protected internal virtual AbstractTreeIterator OpenTree(AnyObjectId treeId) {
		return new CanonicalTreeParser(null, reader, treeId);
	}

	/*
	 * Execute the merge.
	 * <p>
	 * This method is called from {@link #merge(AnyObjectId[])} after the
	 * {@link #sourceObjects}, {@link #sourceCommits} and {@link #sourceTrees}
	 * have been populated.
	 *
	 * @return true if the merge was completed without conflicts; false if the
	 *         merge strategy cannot handle this merge or there were conflicts
	 *         preventing it from automatically resolving all paths.
	 * @throws IncorrectObjectTypeException
	 *             one of the input objects is not a commit, but the strategy
	 *             requires it to be a commit.
	 * @throws java.io.IOException
	 *             one or more sources could not be read, or outputs could not
	 *             be written to the Repository.
	 */
	protected internal abstract bool MergeImpl();

	/*
	 * Get resulting tree.
	 *
	 * @return resulting tree, if {@link #merge(AnyObjectId[])} returned true.
	 */
	public abstract ObjectId GetResultTreeId();

	/*
	 * Set a progress monitor.
	 *
	 * @param monitor
	 *            Monitor to use, can be null to indicate no progress reporting
	 *            is desired.
	 * @since 4.2
	 */
	public virtual void SetProgressMonitor(ProgressMonitor monitor) {
		if (monitor == null) {
			this.monitor = NullProgressMonitor.INSTANCE;
		}
		else {
			this.monitor = monitor;
		}
	}
}
