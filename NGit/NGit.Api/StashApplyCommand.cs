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
using IWorkingTreeModifiedListener = NGit.Events.IWorkingTreeModifiedListener;
using InvalidRefNameException = NGit.Api.Errors.InvalidRefNameException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using MergeStrategy = NGit.Merge.MergeStrategy;
using Merger = NGit.Merge.Merger;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;
using RepositoryState = NGit.RepositoryState;
using ResolveMerger = NGit.Merge.ResolveMerger;
using RevCommit = NGit.Revwalk.RevCommit;
using RevTree = NGit.Revwalk.RevTree;
using RevWalk = NGit.Revwalk.RevWalk;
using StashApplyFailureException = NGit.Api.Errors.StashApplyFailureException;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeModifiedEvent = NGit.Events.WorkingTreeModifiedEvent;
using WrongRepositoryStateException = NGit.Api.Errors.WrongRepositoryStateException;

/// <summary>
/// Command class to apply a stashed commit.
///
/// This class behaves like git stash apply --index, i.e. it tries to
/// recover the stashed index state in addition to the working tree state.
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-stash.html"/>
public class StashApplyCommand : GitCommand<ObjectId> {
	[Sharpen.JavaName("DEFAULT_REF")] private const string DefaultRef = "stash@{0}";

	//$NON-NLS-1$
	private string stashRef;

	private bool restoreIndex = true;

	private bool restoreUntracked = true;

	private bool ignoreRepositoryState;

	private MergeStrategy strategy = MergeStrategy.Recursive;

	private ContentMergeStrategy contentStrategy;

	private MergeCommand.ConflictStyle conflictStyle;

	/// <summary>Create command to apply the changes of a stashed commit</summary>
	/// <param name="repo">
	/// the <see cref="global::NGit.Repository"/> to apply the stash
	///            to
	/// </param>
	public StashApplyCommand(global::NGit.Repository repo) : base(repo) {
	}

	/// <summary>Set the stash reference to apply</summary>
	/// <param name="stashRef">name of the stash <c>Ref</c> to apply</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// This will default to apply the latest stashed commit (stash@{0}) if
	/// unspecified
	/// </remarks>
	public virtual StashApplyCommand SetStashRef(string stashRef) {
		this.stashRef = stashRef;
		return this;
	}

	/// <summary>Whether to ignore the repository state when applying the stash</summary>
	/// <param name="willIgnoreRepositoryState">whether to ignore the repository state when applying the stash</param>
	/// <returns><c>this</c></returns>
	public virtual StashApplyCommand IgnoreRepositoryState(bool willIgnoreRepositoryState) {
		this.ignoreRepositoryState = willIgnoreRepositoryState;
		return this;
	}

	private ObjectId GetStashId() {
		string revision = stashRef != null ? stashRef : DefaultRef;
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

	/// <summary>Apply the changes in a stashed commit to the working directory and index</summary>
	public override ObjectId Call() {
		CheckCallable();
		if (!ignoreRepositoryState && repo.RepositoryState != RepositoryState.Safe) {
			throw new WrongRepositoryStateException(MessageFormat.Format(JGitText.Get().stashApplyOnUnsafeRepository, repo.RepositoryState));
		}
		try {
			using (ObjectReader reader = repo.NewObjectReader())
			using (RevWalk revWalk = new RevWalk(reader))
			{
				ObjectId headCommit = repo.Resolve(Constants.Head);
				if (headCommit == null) {
					throw new NoHeadException(JGitText.Get().stashApplyWithoutHead);
				}
				ObjectId stashId = GetStashId();
				RevCommit stashCommit = revWalk.ParseCommit(stashId);
				if (stashCommit.ParentCount < 2 || stashCommit.ParentCount > 3) {
					throw new JGitInternalException(MessageFormat.Format(JGitText.Get().stashCommitIncorrectNumberOfParents, stashId.Name(), Integer.ValueOf(stashCommit.ParentCount)));
				}
				ObjectId headTree = repo.Resolve(Constants.Head + "^{tree}");
				//$NON-NLS-1$
				ObjectId stashIndexCommit = revWalk.ParseCommit(stashCommit.GetParent(1));
				ObjectId stashHeadCommit = stashCommit.GetParent(0);
				ObjectId untrackedCommit = null;
				if (restoreUntracked && stashCommit.ParentCount == 3) {
					untrackedCommit = revWalk.ParseCommit(stashCommit.GetParent(2));
				}
				Merger merger = strategy.NewMerger(repo);
				bool mergeSucceeded;
				if (merger is ResolveMerger resolveMerger) {
					resolveMerger.CommitNames = new string[] { "stashed HEAD", "HEAD", "stash" };
					//$NON-NLS-1$
					resolveMerger.SetBase(stashHeadCommit);
					resolveMerger.SetWorkingTreeIterator(new FileTreeIterator(repo));
					resolveMerger.ContentMergeStrategy = contentStrategy;
					resolveMerger.SetConflictStyle(GetConflictStyle());
					mergeSucceeded = resolveMerger.Merge(headCommit, stashCommit);
					List<string> modifiedByMerge = resolveMerger.ModifiedFiles;
					if (!modifiedByMerge.IsEmpty()) {
						repo.FireEvent<IWorkingTreeModifiedListener>(new WorkingTreeModifiedEvent(modifiedByMerge, null));
					}
				}
				else {
					mergeSucceeded = merger.Merge(headCommit, stashCommit);
				}
				if (mergeSucceeded) {
					DirCache dc = repo.LockDirCache();
					DirCacheCheckout dco = new DirCacheCheckout(repo, headTree, dc, merger.ResultTreeId);
					dco.SetFailOnConflict(true);
					dco.Checkout();
					// Ignoring failed deletes....
					if (restoreIndex) {
						Merger ixMerger = strategy.NewMerger(repo, true);
						if (ixMerger is ResolveMerger resolveMerger_1) {
							resolveMerger_1.CommitNames = new string[] { "stashed HEAD", "HEAD", "stashed index" };
							//$NON-NLS-1$//$NON-NLS-2$
							resolveMerger_1.SetBase(stashHeadCommit);
							resolveMerger_1.ContentMergeStrategy = contentStrategy;
							resolveMerger_1.SetConflictStyle(GetConflictStyle());
						}
						bool ok = ixMerger.Merge(headCommit, stashIndexCommit);
						if (ok) {
							ResetIndex(revWalk.ParseTree(ixMerger.ResultTreeId));
						}
						else {
							throw new StashApplyFailureException(JGitText.Get().stashApplyConflict);
						}
					}
					if (untrackedCommit != null) {
						Merger untrackedMerger = strategy.NewMerger(repo, true);
						if (untrackedMerger is ResolveMerger resolveMerger_1) {
							resolveMerger_1.CommitNames = new string[] { "null", "HEAD", "untracked files" };
							//$NON-NLS-1$
							// There is no common base for HEAD & untracked files
							// because the commit for untracked files has no parent.
							// If we use stashHeadCommit as common base (as in the
							// other merges) we potentially report conflicts for
							// files which are not even member of untracked files
							// commit.
							resolveMerger_1.SetBase(null);
							resolveMerger_1.ContentMergeStrategy = contentStrategy;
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

	/// <summary>Whether to restore the index state</summary>
	/// <param name="restoreIndex">true (default) if the command should restore the index state</param>
	/// <returns><c>this</c></returns>
	public virtual StashApplyCommand SetRestoreIndex(bool restoreIndex) {
		this.restoreIndex = restoreIndex;
		return this;
	}

	/// <summary>Set the <c>MergeStrategy</c> to use.</summary>
	/// <param name="strategy">
	/// The merge strategy to use in order to merge during this
	///            command execution.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual StashApplyCommand SetStrategy(MergeStrategy strategy) {
		this.strategy = strategy;
		return this;
	}

	/// <summary>
	/// Sets the content merge strategy to use if the
	/// <see cref="StashApplyCommand.SetStrategy">merge strategy</see> is "resolve" or
	/// "recursive".
	/// </summary>
	/// <param name="strategy">the <see cref="ContentMergeStrategy"/> to be used</param>
	/// <returns><c>this</c></returns>
	public virtual StashApplyCommand SetContentMergeStrategy(ContentMergeStrategy strategy) {
		CheckCallable();
		this.contentStrategy = strategy;
		return this;
	}

	/// <summary>Sets the conflict style to be used when formatting merge conflicts.</summary>
	/// <param name="conflictStyle">a <see cref="MergeCommand.ConflictStyle"/></param>
	/// <returns><c>this</c></returns>
	public virtual StashApplyCommand SetConflictStyle(MergeCommand.ConflictStyle conflictStyle) {
		this.conflictStyle = conflictStyle;
		return this;
	}

	private MergeCommand.ConflictStyle GetConflictStyle() {
		return conflictStyle != null ? conflictStyle : repo.GetConfig().GetEnum<MergeCommand.ConflictStyle>(ConfigConstants.ConfigMergeSection, null, ConfigConstants.ConfigKeyConflictstyle, MergeCommand.ConflictStyle.Merge);
	}

	/// <summary>Whether the command should restore untracked files</summary>
	/// <param name="restoreUntracked">true (default) if the command should restore untracked files</param>
	/// <returns><c>this</c></returns>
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
				walk.IsRecursive = true;
				while (walk.Next()) {
					AbstractTreeIterator cIter = walk.GetTree<AbstractTreeIterator>(0, typeof(AbstractTreeIterator));
					if (cIter == null) {
						// Not in commit, don't add to new index
						continue;
					}
					DirCacheEntry entry = new DirCacheEntry(walk.RawPath);
					entry.FileMode = cIter.EntryFileMode;
					entry.SetObjectIdFromRaw(cIter.IdBuffer(), cIter.IdOffset());
					DirCacheIterator dcIter = walk.GetTree<DirCacheIterator>(1, typeof(DirCacheIterator));
					if (dcIter != null && dcIter.IdEqual(cIter)) {
						DirCacheEntry indexEntry = dcIter.DirCacheEntry;
						entry.SetLastModified(indexEntry.LastModifiedInstant);
						entry.Length = indexEntry.Length;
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
				walk.IsRecursive = true;
				ObjectReader reader = walk.ObjectReader;
				while (walk.Next()) {
					AbstractTreeIterator cIter = walk.GetTree<AbstractTreeIterator>(0, typeof(AbstractTreeIterator));
					if (cIter == null) {
						continue;
					}
					CoreConfig.EolStreamType eolStreamType = walk.GetEolStreamType(TreeWalk.OperationType.CheckoutOp);
					DirCacheEntry entry = new DirCacheEntry(walk.RawPath);
					entry.FileMode = cIter.EntryFileMode;
					entry.SetObjectIdFromRaw(cIter.IdBuffer(), cIter.IdOffset());
					FileTreeIterator fIter = walk.GetTree<FileTreeIterator>(1, typeof(FileTreeIterator));
					string gitPath = entry.PathString;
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
				repo.FireEvent<IWorkingTreeModifiedListener>(new WorkingTreeModifiedEvent(actuallyModifiedPaths, null));
			}
		}
	}

	private void CheckoutPath(DirCacheEntry entry, string gitPath, ObjectReader reader, Checkout checkout, DirCacheCheckout.CheckoutMetadata checkoutMetadata) {
		try {
			checkout.DoCheckout(entry, checkoutMetadata, reader, gitPath);
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().checkoutConflictWithFile, entry.PathString), e);
		}
	}
}
