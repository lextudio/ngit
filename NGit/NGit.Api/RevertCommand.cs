/*
 * Copyright (C) 2010, 2024 Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using CommitConfig = NGit.CommitConfig;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using DirCacheCheckout = NGit.Dircache.DirCacheCheckout;
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using IWorkingTreeModifiedListener = NGit.Events.IWorkingTreeModifiedListener;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using MergeMessageFormatter = NGit.Merge.MergeMessageFormatter;
using MergeStrategy = NGit.Merge.MergeStrategy;
using MultipleParentsNotAllowedException = NGit.Api.Errors.MultipleParentsNotAllowedException;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using ResolveMerger = NGit.Merge.ResolveMerger;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using WorkingTreeModifiedEvent = NGit.Events.WorkingTreeModifiedEvent;

/// <summary>
/// A class used to execute a <c>revert</c> command. It has setters for all
/// supported options and arguments of this command and a <c>call()</c> method
/// to finally execute the command. Each instance of this class should only be
/// used for one invocation of the command (means: one call to <c>call()</c>)
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-revert.html"/>
public class RevertCommand : GitCommand<RevCommit> {
	private List<IRef> commits = new ArrayList<IRef>();

	private string ourCommitName = null;

	private bool insertChangeId;

	private List<IRef> revertedRefs = new ArrayList<IRef>();

	private MergeResult failingResult;

	private List<string> unmergedPaths;

	private MergeStrategy strategy = MergeStrategy.Recursive;

	private IProgressMonitor monitor = NullProgressMonitor.Instance;

	private MergeCommand.ConflictStyle conflictStyle;

	/// <summary>Constructor for RevertCommand.</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal RevertCommand(global::NGit.Repository repo) : base(repo) {
	}

	/// <summary>
	/// Executes the <c>revert</c> command with all the options and parameters
	/// collected by the setter methods (e.g. <see cref="RevertCommand.Include"/> of this
	/// class. Each instance of this class should only be used for one invocation
	/// of the command. Don't call this method twice on an instance.
	/// </summary>
	public override RevCommit Call() {
		RevCommit newHead = null;
		CheckCallable();
		try {
			using (RevWalk revWalk = new RevWalk(repo))
			{
				// get the head commit
				IRef headRef = repo.ExactRef(Constants.Head);
				if (headRef == null) {
					throw new NoHeadException(JGitText.Get().commitOnRepoWithoutHEADCurrentlyNotSupported);
				}
				RevCommit headCommit = revWalk.ParseCommit(headRef.ObjectId);
				newHead = headCommit;
				// loop through all refs to be reverted
				foreach (IRef src in commits) {
					// get the commit to be reverted
					// handle annotated tags
					ObjectId srcObjectId = src.PeeledObjectId;
					if (srcObjectId == null) {
						srcObjectId = src.ObjectId;
					}
					RevCommit srcCommit = revWalk.ParseCommit(srcObjectId);
					// get the parent of the commit to revert
					if (srcCommit.ParentCount != 1) {
						throw new MultipleParentsNotAllowedException(MessageFormat.Format(JGitText.Get().canOnlyRevertCommitsWithOneParent, srcCommit.Name(), Integer.ValueOf(srcCommit.ParentCount)));
					}
					RevCommit srcParent = srcCommit.GetParent(0);
					revWalk.ParseHeaders(srcParent);
					string ourName = CalculateOurName(headRef);
					string revertName = srcCommit.Id.Abbreviate(Constants.ObjectIdAbbrevStringLength).Name() + ' ' + srcCommit.ShortMessage;
					ResolveMerger merger = (ResolveMerger)strategy.NewMerger(repo);
					merger.SetConflictStyle(GetConflictStyle());
					merger.SetWorkingTreeIterator(new FileTreeIterator(repo));
					merger.SetBase(srcCommit.Tree);
					merger.CommitNames = new string[] { "BASE", ourName, revertName };
					//$NON-NLS-1$
					string shortMessage = "Revert \"" + srcCommit.FirstMessageLine + '"';
					string newMessage = shortMessage + "\n\n" + "This reverts commit " + srcCommit.Id.GetName() + ".\n";
					//$NON-NLS-1$
					if (merger.Merge(headCommit, srcParent)) {
						if (!merger.ModifiedFiles.IsEmpty()) {
							repo.FireEvent<IWorkingTreeModifiedListener>(new WorkingTreeModifiedEvent(merger.ModifiedFiles, null));
						}
						if (AnyObjectId.IsEqual(headCommit.Tree.Id, merger.ResultTreeId)) {
							continue;
						}
						DirCacheCheckout dco = new DirCacheCheckout(repo, headCommit.Tree, repo.LockDirCache(), merger.ResultTreeId);
						dco.SetFailOnConflict(true);
						dco.SetProgressMonitor(monitor);
						dco.Checkout();
						using (Git git = new Git(Repository))
						{
							newHead = git.Commit().SetMessage(newMessage).SetInsertChangeId(insertChangeId).SetReflogComment("revert: " + shortMessage).Call();
						}
						revertedRefs.Add(src);
						headCommit = newHead;
					}
					else {
						unmergedPaths = merger.UnmergedPaths;
						Map<string, ResolveMerger.MergeFailureReason> failingPaths = merger.GetFailingPaths();
						if (failingPaths != null) {
							failingResult = new MergeResult(null, merger.BaseCommitId, new ObjectId[] { headCommit.Id, srcParent.Id }, MergeResult.MergeStatus.Failed, strategy, merger.MergeResults, failingPaths, null);
						}
						else {
							failingResult = new MergeResult(null, merger.BaseCommitId, new ObjectId[] { headCommit.Id, srcParent.Id }, MergeResult.MergeStatus.Conflicting, strategy, merger.MergeResults, failingPaths, null);
						}
						if (!merger.Failed() && !unmergedPaths.IsEmpty()) {
							CommitConfig config = repo.GetConfig().Get<CommitConfig>(CommitConfig.Key);
							char commentChar = config.GetCommentChar(newMessage);
							string message = (new MergeMessageFormatter()).FormatWithConflicts(newMessage, merger.UnmergedPaths, commentChar);
							repo.WriteRevertHead(srcCommit.Id);
							repo.WriteMergeCommitMsg(message);
						}
						return null;
					}
				}
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().exceptionCaughtDuringExecutionOfRevertCommand, e), e);
		}
		return newHead;
	}

	/// <summary>Include a <c>Ref</c> to a commit to be reverted</summary>
	/// <param name="commit">a reference to a commit to be reverted into the current head</param>
	/// <returns><c>this</c></returns>
	public virtual RevertCommand Include(IRef commit) {
		CheckCallable();
		commits.Add(commit);
		return this;
	}

	/// <summary>Include a commit to be reverted</summary>
	/// <param name="commit">the Id of a commit to be reverted into the current head</param>
	/// <returns><c>this</c></returns>
	public virtual RevertCommand Include(AnyObjectId commit) {
		return Include(commit.GetName(), commit);
	}

	/// <summary>Include a commit to be reverted</summary>
	/// <param name="name">name of a <c>Ref</c> referring to the commit</param>
	/// <param name="commit">the Id of a commit which is reverted into the current head</param>
	/// <returns><c>this</c></returns>
	public virtual RevertCommand Include(string name, AnyObjectId commit) {
		return Include(new ObjectIdRef.Unpeeled(IRef.Storage.Loose, name, commit.Copy()));
	}

	/// <summary>Set the name to be used in the "OURS" place for conflict markers</summary>
	/// <param name="ourCommitName">
	/// the name that should be used in the "OURS" place for conflict
	///            markers
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual RevertCommand SetOurCommitName(string ourCommitName) {
		this.ourCommitName = ourCommitName;
		return this;
	}

	private string CalculateOurName(IRef headRef) {
		if (ourCommitName != null) {
			return ourCommitName;
		}
		string targetRefName = headRef.Target.Name;
		string headName = global::NGit.Repository.ShortenRefName(targetRefName);
		return headName;
	}

	/// <summary>Get the list of successfully reverted <see cref="IRef"/>'s.</summary>
	/// <value>
	/// the list of successfully reverted
	///         <see cref="IRef"/>'s. Never <c>null</c> but
	///         maybe an empty list if no commit was successfully cherry-picked
	/// </value>
	public virtual List<IRef> RevertedRefs => revertedRefs;

	/// <summary>Get the result of a merge failure</summary>
	/// <value>
	/// the result of a merge failure, <c>null</c> if no merge
	///         failure occurred during the revert
	/// </value>
	public virtual MergeResult FailingResult => failingResult;

	/// <summary>Get unmerged paths</summary>
	/// <value>the unmerged paths, will be null if no merge conflicts</value>
	public virtual List<string> UnmergedPaths => unmergedPaths;

	/// <summary>Set the merge strategy to use for this revert command</summary>
	/// <param name="strategy">The merge strategy to use for this revert command.</param>
	/// <returns><c>this</c></returns>
	public virtual RevertCommand SetStrategy(MergeStrategy strategy) {
		this.strategy = strategy;
		return this;
	}

	/// <summary>
	/// The progress monitor associated with the revert operation. By default,
	/// this is set to <c>NullProgressMonitor</c>
	/// </summary>
	/// <seealso cref="NullProgressMonitor"/>
	/// <param name="monitor">a <see cref="IProgressMonitor"/></param>
	/// <returns><c>this</c></returns>
	public virtual RevertCommand SetProgressMonitor(IProgressMonitor monitor) {
		if (monitor == null) {
			monitor = NullProgressMonitor.Instance;
		}
		this.monitor = monitor;
		return this;
	}

	/// <summary>Defines whether to add a Gerrit change ID to each revert commit message.</summary>
	/// <param name="insertChangeId">whether to insert a change ID</param>
	/// <returns><c>this</c></returns>
	public virtual RevertCommand SetInsertChangeId(bool insertChangeId) {
		this.insertChangeId = insertChangeId;
		return this;
	}

	/// <summary>Sets the conflict style to be used when formatting merge conflicts.</summary>
	/// <param name="conflictStyle">a <see cref="MergeCommand.ConflictStyle"/></param>
	/// <returns><c>this</c></returns>
	public virtual RevertCommand SetConflictStyle(MergeCommand.ConflictStyle conflictStyle) {
		this.conflictStyle = conflictStyle;
		return this;
	}

	private MergeCommand.ConflictStyle GetConflictStyle() {
		return conflictStyle != null ? conflictStyle : repo.GetConfig().GetEnum<MergeCommand.ConflictStyle>(ConfigConstants.ConfigMergeSection, null, ConfigConstants.ConfigKeyConflictstyle, MergeCommand.ConflictStyle.Merge);
	}
}
