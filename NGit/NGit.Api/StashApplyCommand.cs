/*
 * Copyright (C) 2012, 2023 GitHub Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using AbstractTreeIterator = NGit.Treewalk.AbstractTreeIterator;
using Checkout = NGit.Dircache.Checkout;
using CheckoutConflictException = NGit.Errors.CheckoutConflictException;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using ContentMergeStrategy = NGit.Merge.ContentMergeStrategy;
using CoreConfig = NGit.CoreConfig;
using DirCache = NGit.Dircache.DirCache;
using DirCacheBuilder = NGit.Dircache.DirCacheBuilder;
using DirCacheCheckout = NGit.Dircache.DirCacheCheckout;
using DirCacheEntry = NGit.Dircache.DirCacheEntry;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using InvalidRefNameException = NGit.Api.Errors.InvalidRefNameException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using MergeStrategy = NGit.Merge.MergeStrategy;
using Merger = NGit.Merge.Merger;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;
using Repository = NGit.Repository;
using RepositoryState = NGit.RepositoryState;
using ResolveMerger = NGit.Merge.ResolveMerger;
using RevCommit = NGit.Revwalk.RevCommit;
using RevTree = NGit.Revwalk.RevTree;
using RevWalk = NGit.Revwalk.RevWalk;
using StashApplyFailureException = NGit.Api.Errors.StashApplyFailureException;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeModifiedEvent = NGit.Events.WorkingTreeModifiedEvent;
using WorkingTreeModifiedListener = NGit.Events.WorkingTreeModifiedListener;
using WrongRepositoryStateException = NGit.Api.Errors.WrongRepositoryStateException;

/*
 * Command class to apply a stashed commit.
 *
 * This class behaves like <em>git stash apply --index</em>, i.e. it tries to
 * recover the stashed index state in addition to the working tree state.
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-stash.html"
 *      >Git documentation about Stash</a>
 * @since 2.0
 */
public class StashApplyCommand : GitCommand<ObjectId> {
	private const string DEFAULT_REF = "stash@{0}";

	//$NON-NLS-1$
	private string stashRef;

	private bool restoreIndex = true;

	private bool restoreUntracked = true;

	private bool ignoreRepositoryState;

	private MergeStrategy strategy = MergeStrategy.RECURSIVE;

	private ContentMergeStrategy contentStrategy;

	private MergeCommand.ConflictStyle conflictStyle;

	/*
	 * Create command to apply the changes of a stashed commit
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository} to apply the stash
	 *            to
	 */
	public StashApplyCommand(Repository repo) : base(repo) {
	}

	/*
	 * Set the stash reference to apply
	 * <p>
	 * This will default to apply the latest stashed commit (stash@{0}) if
	 * unspecified
	 *
	 * @param stashRef
	 *            name of the stash {@code Ref} to apply
	 * @return {@code this}
	 */
	public virtual StashApplyCommand SetStashRef(string stashRef) {
		this.stashRef = stashRef;
		return this;
	}

	/*
	 * Whether to ignore the repository state when applying the stash
	 *
	 * @param willIgnoreRepositoryState
	 *            whether to ignore the repository state when applying the stash
	 * @return {@code this}
	 * @since 3.2
	 */
	public virtual StashApplyCommand IgnoreRepositoryState(bool willIgnoreRepositoryState) {
		this.ignoreRepositoryState = willIgnoreRepositoryState;
		return this;
	}

	private ObjectId GetStashId() {
		string revision = stashRef != null ? stashRef : DEFAULT_REF;
		ObjectId stashId;
		try {
			stashId = repo.Resolve(revision);
		}
		catch (System.IO.IOException e) {
			throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().stashResolveFailed, revision), e);
		}
		if (stashId == null) {
			throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().stashResolveFailed, revision));
		}
		return stashId;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Apply the changes in a stashed commit to the working directory and index
	 */
	public override ObjectId Call() {
		CheckCallable();
		if (!ignoreRepositoryState && repo.GetRepositoryState() != RepositoryState.SAFE) {
			throw new WrongRepositoryStateException(MessageFormat.Format(JGitText.Get().stashApplyOnUnsafeRepository, repo.GetRepositoryState()));
		}
		try {
			using (ObjectReader reader = repo.NewObjectReader())
			using (RevWalk revWalk = new RevWalk(reader))
			{
				ObjectId headCommit = repo.Resolve(Constants.HEAD);
				if (headCommit == null) {
					throw new NoHeadException(JGitText.Get().stashApplyWithoutHead);
				}
				ObjectId stashId = GetStashId();
				RevCommit stashCommit = revWalk.ParseCommit(stashId);
				if (stashCommit.GetParentCount() < 2 || stashCommit.GetParentCount() > 3) {
					throw new JGitInternalException(MessageFormat.Format(JGitText.Get().stashCommitIncorrectNumberOfParents, stashId.Name(), Integer.ValueOf(stashCommit.GetParentCount())));
				}
				ObjectId headTree = repo.Resolve(Constants.HEAD + "^{tree}");
				//$NON-NLS-1$
				ObjectId stashIndexCommit = revWalk.ParseCommit(stashCommit.GetParent(1));
				ObjectId stashHeadCommit = stashCommit.GetParent(0);
				ObjectId untrackedCommit = null;
				if (restoreUntracked && stashCommit.GetParentCount() == 3) {
					untrackedCommit = revWalk.ParseCommit(stashCommit.GetParent(2));
				}
				Merger merger = strategy.NewMerger(repo);
				bool mergeSucceeded;
				if (merger is ResolveMerger resolveMerger) {
					resolveMerger.SetCommitNames(new string[] { "stashed HEAD", "HEAD", "stash" });
					//$NON-NLS-1$
					resolveMerger.SetBase(stashHeadCommit);
					resolveMerger.SetWorkingTreeIterator(new FileTreeIterator(repo));
					resolveMerger.SetContentMergeStrategy(contentStrategy);
					resolveMerger.SetConflictStyle(GetConflictStyle());
					mergeSucceeded = resolveMerger.Merge(headCommit, stashCommit);
					List<string> modifiedByMerge = resolveMerger.GetModifiedFiles();
					if (!modifiedByMerge.IsEmpty()) {
						repo.FireEvent<WorkingTreeModifiedListener>(new WorkingTreeModifiedEvent(modifiedByMerge, null));
					}
				}
				else {
					mergeSucceeded = merger.Merge(headCommit, stashCommit);
				}
				if (mergeSucceeded) {
					DirCache dc = repo.LockDirCache();
					DirCacheCheckout dco = new DirCacheCheckout(repo, headTree, dc, merger.GetResultTreeId());
					dco.SetFailOnConflict(true);
					dco.Checkout();
					// Ignoring failed deletes....
					if (restoreIndex) {
						Merger ixMerger = strategy.NewMerger(repo, true);
						if (ixMerger is ResolveMerger resolveMerger_1) {
							resolveMerger_1.SetCommitNames(new string[] { "stashed HEAD", "HEAD", "stashed index" });
							//$NON-NLS-1$//$NON-NLS-2$
							resolveMerger_1.SetBase(stashHeadCommit);
							resolveMerger_1.SetContentMergeStrategy(contentStrategy);
							resolveMerger_1.SetConflictStyle(GetConflictStyle());
						}
						bool ok = ixMerger.Merge(headCommit, stashIndexCommit);
						if (ok) {
							ResetIndex(revWalk.ParseTree(ixMerger.GetResultTreeId()));
						}
						else {
							throw new StashApplyFailureException(JGitText.Get().stashApplyConflict);
						}
					}
					if (untrackedCommit != null) {
						Merger untrackedMerger = strategy.NewMerger(repo, true);
						if (untrackedMerger is ResolveMerger resolveMerger_1) {
							resolveMerger_1.SetCommitNames(new string[] { "null", "HEAD", "untracked files" });
							//$NON-NLS-1$
							// There is no common base for HEAD & untracked files
							// because the commit for untracked files has no parent.
							// If we use stashHeadCommit as common base (as in the
							// other merges) we potentially report conflicts for
							// files which are not even member of untracked files
							// commit.
							resolveMerger_1.SetBase(null);
							resolveMerger_1.SetContentMergeStrategy(contentStrategy);
							resolveMerger_1.SetConflictStyle(GetConflictStyle());
						}
						bool ok = untrackedMerger.Merge(headCommit, untrackedCommit);
						if (ok) {
							try {
								RevTree untrackedTree = revWalk.ParseTree(untrackedCommit);
								ResetUntracked(untrackedTree);
							}
							catch (CheckoutConflictException e) {
								throw new StashApplyFailureException(JGitText.Get().stashApplyConflict, e);
							}
						}
						else {
							throw new StashApplyFailureException(JGitText.Get().stashApplyConflict);
						}
					}
				}
				else {
					throw new StashApplyFailureException(JGitText.Get().stashApplyConflict);
				}
				return stashId;
			}
		}
		catch (JGitInternalException e) {
			throw e;
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(JGitText.Get().stashApplyFailed, e);
		}
	}

	/*
	 * Whether to restore the index state
	 *
	 * @param restoreIndex
	 *            true (default) if the command should restore the index state
	 * @return {@code this}
	 * @since 5.3
	 */
	public virtual StashApplyCommand SetRestoreIndex(bool restoreIndex) {
		this.restoreIndex = restoreIndex;
		return this;
	}

	/*
	 * Set the <code>MergeStrategy</code> to use.
	 *
	 * @param strategy
	 *            The merge strategy to use in order to merge during this
	 *            command execution.
	 * @return {@code this}
	 * @since 3.4
	 */
	public virtual StashApplyCommand SetStrategy(MergeStrategy strategy) {
		this.strategy = strategy;
		return this;
	}

	/*
	 * Sets the content merge strategy to use if the
	 * {@link #setStrategy(MergeStrategy) merge strategy} is "resolve" or
	 * "recursive".
	 *
	 * @param strategy
	 *            the {@link ContentMergeStrategy} to be used
	 * @return {@code this}
	 * @since 5.12
	 */
	public virtual StashApplyCommand SetContentMergeStrategy(ContentMergeStrategy strategy) {
		CheckCallable();
		this.contentStrategy = strategy;
		return this;
	}

	/*
	 * Sets the conflict style to be used when formatting merge conflicts.
	 *
	 * @param conflictStyle
	 *            a {@link org.eclipse.jgit.api.MergeCommand.ConflictStyle}
	 * @return {@code this}
	 * @since 7.6
	 */
	public virtual StashApplyCommand SetConflictStyle(MergeCommand.ConflictStyle conflictStyle) {
		this.conflictStyle = conflictStyle;
		return this;
	}

	private MergeCommand.ConflictStyle GetConflictStyle() {
		return conflictStyle != null ? conflictStyle : repo.GetConfig().GetEnum<MergeCommand.ConflictStyle>(ConfigConstants.CONFIG_MERGE_SECTION, null, ConfigConstants.CONFIG_KEY_CONFLICTSTYLE, MergeCommand.ConflictStyle.MERGE);
	}

	/*
	 * Whether the command should restore untracked files
	 *
	 * @param restoreUntracked
	 *            true (default) if the command should restore untracked files
	 * @return {@code this}
	 * @since 5.3
	 */
	public virtual StashApplyCommand SetRestoreUntracked(bool restoreUntracked) {
		this.restoreUntracked = restoreUntracked;
		return this;
	}

	private void ResetIndex(RevTree tree) {
		DirCache dc = repo.LockDirCache();
		try {
			using (TreeWalk walk = new TreeWalk(repo))
			{
				DirCacheBuilder builder = dc.Builder();
				walk.AddTree(tree);
				walk.AddTree(new DirCacheIterator(dc));
				walk.SetRecursive(true);
				while (walk.Next()) {
					AbstractTreeIterator cIter = walk.GetTree<AbstractTreeIterator>(0, typeof(AbstractTreeIterator));
					if (cIter == null) {
						// Not in commit, don't add to new index
						continue;
					}
					DirCacheEntry entry = new DirCacheEntry(walk.GetRawPath());
					entry.SetFileMode(cIter.GetEntryFileMode());
					entry.SetObjectIdFromRaw(cIter.IdBuffer(), cIter.IdOffset());
					DirCacheIterator dcIter = walk.GetTree<DirCacheIterator>(1, typeof(DirCacheIterator));
					if (dcIter != null && dcIter.IdEqual(cIter)) {
						DirCacheEntry indexEntry = dcIter.GetDirCacheEntry();
						entry.SetLastModified(indexEntry.GetLastModifiedInstant());
						entry.SetLength(indexEntry.GetLength());
					}
					builder.Add(entry);
				}
				builder.Commit();
			}
		}
		finally {
			dc.Unlock();
		}
	}

	private void ResetUntracked(RevTree tree) {
		Set<string> actuallyModifiedPaths = new HashSet<string>();
		Checkout checkout = (new Checkout(repo)).SetRecursiveDeletion(true);
		// TODO maybe NameConflictTreeWalk ?
		try {
			using (TreeWalk walk = new TreeWalk(repo))
			{
				walk.AddTree(tree);
				walk.AddTree(new FileTreeIterator(repo));
				walk.SetRecursive(true);
				ObjectReader reader = walk.GetObjectReader();
				while (walk.Next()) {
					AbstractTreeIterator cIter = walk.GetTree<AbstractTreeIterator>(0, typeof(AbstractTreeIterator));
					if (cIter == null) {
						continue;
					}
					CoreConfig.EolStreamType eolStreamType = walk.GetEolStreamType(TreeWalk.OperationType.CHECKOUT_OP);
					DirCacheEntry entry = new DirCacheEntry(walk.GetRawPath());
					entry.SetFileMode(cIter.GetEntryFileMode());
					entry.SetObjectIdFromRaw(cIter.IdBuffer(), cIter.IdOffset());
					FileTreeIterator fIter = walk.GetTree<FileTreeIterator>(1, typeof(FileTreeIterator));
					string gitPath = entry.GetPathString();
					if (fIter != null) {
						if (fIter.IsModified(entry, true, reader)) {
							// file exists and is dirty
							throw new CheckoutConflictException(gitPath);
						}
					}
					CheckoutPath(entry, gitPath, reader, checkout, new DirCacheCheckout.CheckoutMetadata(eolStreamType, null));
					actuallyModifiedPaths.Add(gitPath);
				}
			}
		}
		finally {
			if (!actuallyModifiedPaths.IsEmpty()) {
				repo.FireEvent<WorkingTreeModifiedListener>(new WorkingTreeModifiedEvent(actuallyModifiedPaths, null));
			}
		}
	}

	private void CheckoutPath(DirCacheEntry entry, string gitPath, ObjectReader reader, Checkout checkout, DirCacheCheckout.CheckoutMetadata checkoutMetadata) {
		try {
			checkout.DoCheckout(entry, checkoutMetadata, reader, gitPath);
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().checkoutConflictWithFile, entry.GetPathString()), e);
		}
	}
}
