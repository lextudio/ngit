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
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using MergeMessageFormatter = NGit.Merge.MergeMessageFormatter;
using MergeStrategy = NGit.Merge.MergeStrategy;
using MultipleParentsNotAllowedException = NGit.Api.Errors.MultipleParentsNotAllowedException;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using Repository = NGit.Repository;
using ResolveMerger = NGit.Merge.ResolveMerger;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using WorkingTreeModifiedEvent = NGit.Events.WorkingTreeModifiedEvent;
using WorkingTreeModifiedListener = NGit.Events.WorkingTreeModifiedListener;

/*
 * A class used to execute a {@code revert} command. It has setters for all
 * supported options and arguments of this command and a {@link #call()} method
 * to finally execute the command. Each instance of this class should only be
 * used for one invocation of the command (means: one call to {@link #call()})
 *
 * @see <a
 *      href="http://www.kernel.org/pub/software/scm/git/docs/git-revert.html"
 *      >Git documentation about revert</a>
 */
public class RevertCommand : GitCommand<RevCommit> {
	private List<Ref> commits = new ArrayList<Ref>();

	private string ourCommitName = null;

	private bool insertChangeId;

	private List<Ref> revertedRefs = new ArrayList<Ref>();

	private MergeResult failingResult;

	private List<string> unmergedPaths;

	private MergeStrategy strategy = MergeStrategy.RECURSIVE;

	private ProgressMonitor monitor = NullProgressMonitor.INSTANCE;

	private MergeCommand.ConflictStyle conflictStyle;

	/*
	 * <p>
	 * Constructor for RevertCommand.
	 * </p>
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	protected internal RevertCommand(Repository repo) : base(repo) {
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Executes the {@code revert} command with all the options and parameters
	 * collected by the setter methods (e.g. {@link #include(Ref)} of this
	 * class. Each instance of this class should only be used for one invocation
	 * of the command. Don't call this method twice on an instance.
	 */
	public override RevCommit Call() {
		RevCommit newHead = null;
		CheckCallable();
		try {
			using (RevWalk revWalk = new RevWalk(repo))
			{
				// get the head commit
				Ref headRef = repo.ExactRef(Constants.HEAD);
				if (headRef == null) {
					throw new NoHeadException(JGitText.Get().commitOnRepoWithoutHEADCurrentlyNotSupported);
				}
				RevCommit headCommit = revWalk.ParseCommit(headRef.GetObjectId());
				newHead = headCommit;
				// loop through all refs to be reverted
				foreach (Ref src in commits) {
					// get the commit to be reverted
					// handle annotated tags
					ObjectId srcObjectId = src.GetPeeledObjectId();
					if (srcObjectId == null) {
						srcObjectId = src.GetObjectId();
					}
					RevCommit srcCommit = revWalk.ParseCommit(srcObjectId);
					// get the parent of the commit to revert
					if (srcCommit.GetParentCount() != 1) {
						throw new MultipleParentsNotAllowedException(MessageFormat.Format(JGitText.Get().canOnlyRevertCommitsWithOneParent, srcCommit.Name(), Integer.ValueOf(srcCommit.GetParentCount())));
					}
					RevCommit srcParent = srcCommit.GetParent(0);
					revWalk.ParseHeaders(srcParent);
					string ourName = CalculateOurName(headRef);
					string revertName = srcCommit.GetId().Abbreviate(Constants.OBJECT_ID_ABBREV_STRING_LENGTH).Name() + ' ' + srcCommit.GetShortMessage();
					ResolveMerger merger = (ResolveMerger)strategy.NewMerger(repo);
					merger.SetConflictStyle(GetConflictStyle());
					merger.SetWorkingTreeIterator(new FileTreeIterator(repo));
					merger.SetBase(srcCommit.GetTree());
					merger.SetCommitNames(new string[] { "BASE", ourName, revertName });
					//$NON-NLS-1$
					string shortMessage = "Revert \"" + srcCommit.GetFirstMessageLine() + '"';
					string newMessage = shortMessage + "\n\n" + "This reverts commit " + srcCommit.GetId().GetName() + ".\n";
					//$NON-NLS-1$
					if (merger.Merge(headCommit, srcParent)) {
						if (!merger.GetModifiedFiles().IsEmpty()) {
							repo.FireEvent<WorkingTreeModifiedListener>(new WorkingTreeModifiedEvent(merger.GetModifiedFiles(), null));
						}
						if (AnyObjectId.IsEqual(headCommit.GetTree().GetId(), merger.GetResultTreeId())) {
							continue;
						}
						DirCacheCheckout dco = new DirCacheCheckout(repo, headCommit.GetTree(), repo.LockDirCache(), merger.GetResultTreeId());
						dco.SetFailOnConflict(true);
						dco.SetProgressMonitor(monitor);
						dco.Checkout();
						using (Git git = new Git(GetRepository()))
						{
							newHead = git.Commit().SetMessage(newMessage).SetInsertChangeId(insertChangeId).SetReflogComment("revert: " + shortMessage).Call();
						}
						revertedRefs.Add(src);
						headCommit = newHead;
					}
					else {
						unmergedPaths = merger.GetUnmergedPaths();
						Map<string, ResolveMerger.MergeFailureReason> failingPaths = merger.GetFailingPaths();
						if (failingPaths != null) {
							failingResult = new MergeResult(null, merger.GetBaseCommitId(), new ObjectId[] { headCommit.GetId(), srcParent.GetId() }, MergeResult.MergeStatus.FAILED, strategy, merger.GetMergeResults(), failingPaths, null);
						}
						else {
							failingResult = new MergeResult(null, merger.GetBaseCommitId(), new ObjectId[] { headCommit.GetId(), srcParent.GetId() }, MergeResult.MergeStatus.CONFLICTING, strategy, merger.GetMergeResults(), failingPaths, null);
						}
						if (!merger.Failed() && !unmergedPaths.IsEmpty()) {
							CommitConfig config = repo.GetConfig().Get<CommitConfig>(CommitConfig.KEY);
							char commentChar = config.GetCommentChar(newMessage);
							string message = (new MergeMessageFormatter()).FormatWithConflicts(newMessage, merger.GetUnmergedPaths(), commentChar);
							repo.WriteRevertHead(srcCommit.GetId());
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

	/*
	 * Include a {@code Ref} to a commit to be reverted
	 *
	 * @param commit
	 *            a reference to a commit to be reverted into the current head
	 * @return {@code this}
	 */
	public virtual RevertCommand Include(Ref commit) {
		CheckCallable();
		commits.Add(commit);
		return this;
	}

	/*
	 * Include a commit to be reverted
	 *
	 * @param commit
	 *            the Id of a commit to be reverted into the current head
	 * @return {@code this}
	 */
	public virtual RevertCommand Include(AnyObjectId commit) {
		return Include(commit.GetName(), commit);
	}

	/*
	 * Include a commit to be reverted
	 *
	 * @param name
	 *            name of a {@code Ref} referring to the commit
	 * @param commit
	 *            the Id of a commit which is reverted into the current head
	 * @return {@code this}
	 */
	public virtual RevertCommand Include(string name, AnyObjectId commit) {
		return Include(new ObjectIdRef.Unpeeled(Ref.Storage.LOOSE, name, commit.Copy()));
	}

	/*
	 * Set the name to be used in the "OURS" place for conflict markers
	 *
	 * @param ourCommitName
	 *            the name that should be used in the "OURS" place for conflict
	 *            markers
	 * @return {@code this}
	 */
	public virtual RevertCommand SetOurCommitName(string ourCommitName) {
		this.ourCommitName = ourCommitName;
		return this;
	}

	private string CalculateOurName(Ref headRef) {
		if (ourCommitName != null) {
			return ourCommitName;
		}
		string targetRefName = headRef.GetTarget().GetName();
		string headName = Repository.ShortenRefName(targetRefName);
		return headName;
	}

	/*
	 * Get the list of successfully reverted {@link org.eclipse.jgit.lib.Ref}'s.
	 *
	 * @return the list of successfully reverted
	 *         {@link org.eclipse.jgit.lib.Ref}'s. Never <code>null</code> but
	 *         maybe an empty list if no commit was successfully cherry-picked
	 */
	public virtual List<Ref> GetRevertedRefs() {
		return revertedRefs;
	}

	/*
	 * Get the result of a merge failure
	 *
	 * @return the result of a merge failure, <code>null</code> if no merge
	 *         failure occurred during the revert
	 */
	public virtual MergeResult GetFailingResult() {
		return failingResult;
	}

	/*
	 * Get unmerged paths
	 *
	 * @return the unmerged paths, will be null if no merge conflicts
	 */
	public virtual List<string> GetUnmergedPaths() {
		return unmergedPaths;
	}

	/*
	 * Set the merge strategy to use for this revert command
	 *
	 * @param strategy
	 *            The merge strategy to use for this revert command.
	 * @return {@code this}
	 * @since 3.4
	 */
	public virtual RevertCommand SetStrategy(MergeStrategy strategy) {
		this.strategy = strategy;
		return this;
	}

	/*
	 * The progress monitor associated with the revert operation. By default,
	 * this is set to <code>NullProgressMonitor</code>
	 *
	 * @see NullProgressMonitor
	 * @param monitor
	 *            a {@link org.eclipse.jgit.lib.ProgressMonitor}
	 * @return {@code this}
	 * @since 4.11
	 */
	public virtual RevertCommand SetProgressMonitor(ProgressMonitor monitor) {
		if (monitor == null) {
			monitor = NullProgressMonitor.INSTANCE;
		}
		this.monitor = monitor;
		return this;
	}

	/*
	 * Defines whether to add a Gerrit change ID to each revert commit message.
	 *
	 * @param insertChangeId
	 *            whether to insert a change ID
	 * @return {@code this}
	 * @since 6.8
	 */
	public virtual RevertCommand SetInsertChangeId(bool insertChangeId) {
		this.insertChangeId = insertChangeId;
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
	public virtual RevertCommand SetConflictStyle(MergeCommand.ConflictStyle conflictStyle) {
		this.conflictStyle = conflictStyle;
		return this;
	}

	private MergeCommand.ConflictStyle GetConflictStyle() {
		return conflictStyle != null ? conflictStyle : repo.GetConfig().GetEnum<MergeCommand.ConflictStyle>(ConfigConstants.CONFIG_MERGE_SECTION, null, ConfigConstants.CONFIG_KEY_CONFLICTSTYLE, MergeCommand.ConflictStyle.MERGE);
	}
}
