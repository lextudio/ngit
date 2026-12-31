/*
 * Copyright (C) 2010, 2021 Christian Halstrick <christian.halstrick@sap.com> and others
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
using ContentMergeStrategy = NGit.Merge.ContentMergeStrategy;
using DirCacheCheckout = NGit.Dircache.DirCacheCheckout;
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using IWorkingTreeModifiedListener = NGit.Events.IWorkingTreeModifiedListener;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using MergeMessageFormatter = NGit.Merge.MergeMessageFormatter;
using MergeStrategy = NGit.Merge.MergeStrategy;
using Merger = NGit.Merge.Merger;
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
/// A class used to execute a <c>cherry-pick</c> command. It has setters for all
/// supported options and arguments of this command and a <c>call()</c> method
/// to finally execute the command. Each instance of this class should only be
/// used for one invocation of the command (means: one call to <c>call()</c>)
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-cherry-pick.html"/>
public class CherryPickCommand : GitCommand<CherryPickResult> {
	private string reflogPrefix = "cherry-pick:";

	//$NON-NLS-1$
	private List<IRef> commits = new ArrayList<IRef>();

	private string ourCommitName = null;

	private ICherryPickCommitMessageProvider messageProvider = ICherryPickCommitMessageProvider.Original;

	private MergeStrategy strategy = MergeStrategy.Recursive;

	private ContentMergeStrategy contentStrategy;

	private MergeCommand.ConflictStyle conflictStyle;

	private int? mainlineParentNumber;

	private bool noCommit = false;

	private IProgressMonitor monitor = NullProgressMonitor.Instance;

	/// <summary>Constructor for CherryPickCommand</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal CherryPickCommand(global::NGit.Repository repo) : base(repo) {
	}

	/// <summary>
	/// Executes the <c>Cherry-Pick</c> command with all the options and
	/// parameters collected by the setter methods (e.g. <see cref="CherryPickCommand.Include"/> of
	/// this class. Each instance of this class should only be used for one
	/// invocation of the command. Don't call this method twice on an instance.
	/// </summary>
	public override CherryPickResult Call() {
		RevCommit newHead = null;
		List<IRef> cherryPickedRefs = new ArrayList<IRef>();
		CheckCallable();
		try {
			using (RevWalk revWalk = new RevWalk(repo))
			{
				// get the head commit
				IRef headRef = repo.ExactRef(Constants.Head);
				if (headRef == null) {
					throw new NoHeadException(JGitText.Get().commitOnRepoWithoutHEADCurrentlyNotSupported);
				}
				newHead = revWalk.ParseCommit(headRef.ObjectId);
				// loop through all refs to be cherry-picked
				foreach (IRef src in commits) {
					// get the commit to be cherry-picked
					// handle annotated tags
					ObjectId srcObjectId = src.PeeledObjectId;
					if (srcObjectId == null) {
						srcObjectId = src.ObjectId;
					}
					RevCommit srcCommit = revWalk.ParseCommit(srcObjectId);
					// get the parent of the commit to cherry-pick
					RevCommit srcParent = GetParentCommit(srcCommit, revWalk);
					string ourName = CalculateOurName(headRef);
					string cherryPickName = srcCommit.Id.Abbreviate(Constants.ObjectIdAbbrevStringLength).Name() + " " + srcCommit.ShortMessage;
					//$NON-NLS-1$
					Merger merger = strategy.NewMerger(repo);
					merger.SetProgressMonitor(monitor);
					bool noProblems;
					Map<string, ResolveMerger.MergeFailureReason> failingPaths = null;
					List<string> unmergedPaths = null;
					if (merger is ResolveMerger resolveMerger) {
						resolveMerger.ContentMergeStrategy = contentStrategy;
						resolveMerger.SetConflictStyle(GetConflictStyle());
						resolveMerger.CommitNames = new string[] { "BASE", ourName, cherryPickName };
						//$NON-NLS-1$
						resolveMerger.SetWorkingTreeIterator(new FileTreeIterator(repo));
						if (srcParent != null) {
							resolveMerger.SetBase(srcParent.Tree);
						}
						noProblems = merger.Merge(newHead, srcCommit);
						failingPaths = resolveMerger.GetFailingPaths();
						unmergedPaths = resolveMerger.UnmergedPaths;
						if (!resolveMerger.ModifiedFiles.IsEmpty()) {
							repo.FireEvent<IWorkingTreeModifiedListener>(new WorkingTreeModifiedEvent(resolveMerger.ModifiedFiles, null));
						}
					}
					else {
						noProblems = merger.Merge(newHead, srcCommit);
					}
					if (noProblems) {
						if (AnyObjectId.IsEqual(newHead.Tree.Id, merger.ResultTreeId)) {
							continue;
						}
						DirCacheCheckout dco = new DirCacheCheckout(repo, newHead.Tree, repo.LockDirCache(), merger.ResultTreeId);
						dco.SetFailOnConflict(true);
						dco.SetProgressMonitor(monitor);
						dco.Checkout();
						if (!noCommit) {
							using (Git git = new Git(Repository))
							{
								string commitMessage = messageProvider.GetCherryPickedCommitMessage(srcCommit);
								newHead = git.Commit().SetMessage(commitMessage).SetReflogComment(reflogPrefix + " " + srcCommit.ShortMessage).SetAuthor(srcCommit.AuthorIdent).SetNoVerify(true).SkipPrepareCommitMsgHook().Call();
							}
						}
						cherryPickedRefs.Add(src);
					}
					else {
						if (failingPaths != null && !failingPaths.IsEmpty()) {
							return new CherryPickResult(failingPaths);
						}
						// there are merge conflicts
						string message;
						if (unmergedPaths != null) {
							CommitConfig cfg = repo.GetConfig().Get<CommitConfig>(CommitConfig.Key);
							message = srcCommit.FullMessage;
							char commentChar = cfg.GetCommentChar(message);
							message = (new MergeMessageFormatter()).FormatWithConflicts(message, unmergedPaths, commentChar);
						}
						else {
							message = srcCommit.FullMessage;
						}
						if (!noCommit) {
							repo.WriteCherryPickHead(srcCommit.Id);
						}
						repo.WriteMergeCommitMsg(message);
						return CherryPickResult.Conflict;
					}
				}
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().exceptionCaughtDuringExecutionOfCherryPickCommand, e), e);
		}
		return new CherryPickResult(newHead, cherryPickedRefs);
	}

	private RevCommit GetParentCommit(RevCommit srcCommit, RevWalk revWalk) {
		RevCommit srcParent;
		if (mainlineParentNumber == null) {
			int nOfParents = srcCommit.ParentCount;
			if (nOfParents == 0) {
				return null;
			}
			else if (nOfParents != 1) {
				throw new MultipleParentsNotAllowedException(MessageFormat.Format(JGitText.Get().canOnlyCherryPickCommitsWithOneParent, srcCommit.Name(), Integer.ValueOf(srcCommit.ParentCount)));
			}
			srcParent = srcCommit.GetParent(0);
		}
		else {
			if (mainlineParentNumber.IntValue() > srcCommit.ParentCount) {
				throw new JGitInternalException(MessageFormat.Format(JGitText.Get().commitDoesNotHaveGivenParent, srcCommit, mainlineParentNumber));
			}
			srcParent = srcCommit.GetParent(mainlineParentNumber.IntValue() - 1);
		}
		revWalk.ParseHeaders(srcParent);
		return srcParent;
	}

	/// <summary>Include a reference to a commit</summary>
	/// <param name="commit">
	/// a reference to a commit which is cherry-picked to the current
	///            head
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual CherryPickCommand Include(IRef commit) {
		CheckCallable();
		commits.Add(commit);
		return this;
	}

	/// <summary>Include a commit</summary>
	/// <param name="commit">the Id of a commit which is cherry-picked to the current head</param>
	/// <returns><c>this</c></returns>
	public virtual CherryPickCommand Include(AnyObjectId commit) {
		return Include(commit.GetName(), commit);
	}

	/// <summary>Include a commit</summary>
	/// <param name="name">a name given to the commit</param>
	/// <param name="commit">the Id of a commit which is cherry-picked to the current head</param>
	/// <returns><c>this</c></returns>
	public virtual CherryPickCommand Include(string name, AnyObjectId commit) {
		return Include(new ObjectIdRef.Unpeeled(IRef.Storage.Loose, name, commit.Copy()));
	}

	/// <summary>Set the name that should be used in the "OURS" place for conflict markers</summary>
	/// <param name="ourCommitName">
	/// the name that should be used in the "OURS" place for conflict
	///            markers
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual CherryPickCommand SetOurCommitName(string ourCommitName) {
		this.ourCommitName = ourCommitName;
		return this;
	}

	/// <summary>
	/// Set a message provider for a target cherry-picked commit
	/// By default original commit message is used (see
	/// <see cref="ICherryPickCommitMessageProvider.Original"/>)
	/// </summary>
	/// <param name="messageProvider">the commit message provider</param>
	/// <returns><c>this</c></returns>
	public virtual CherryPickCommand SetCherryPickCommitMessageProvider(ICherryPickCommitMessageProvider messageProvider) {
		this.messageProvider = messageProvider;
		return this;
	}

	/// <summary>Set the prefix to use in the reflog.</summary>
	/// <param name="prefix">including ":"</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// This is primarily needed for implementing rebase in terms of
	/// cherry-picking
	/// </remarks>
	public virtual CherryPickCommand SetReflogPrefix(string prefix) {
		this.reflogPrefix = prefix;
		return this;
	}

	/// <summary>Set the <c>MergeStrategy</c></summary>
	/// <param name="strategy">The merge strategy to use during this Cherry-pick.</param>
	/// <returns><c>this</c></returns>
	public virtual CherryPickCommand SetStrategy(MergeStrategy strategy) {
		this.strategy = strategy;
		return this;
	}

	/// <summary>
	/// Sets the content merge strategy to use if the
	/// <see cref="CherryPickCommand.SetStrategy">merge strategy</see> is "resolve" or
	/// "recursive".
	/// </summary>
	/// <param name="strategy">the <see cref="ContentMergeStrategy"/> to be used</param>
	/// <returns><c>this</c></returns>
	public virtual CherryPickCommand SetContentMergeStrategy(ContentMergeStrategy strategy) {
		this.contentStrategy = strategy;
		return this;
	}

	/// <summary>Sets the conflict style to be used when formatting merge conflicts.</summary>
	/// <param name="conflictStyle">a <see cref="MergeCommand.ConflictStyle"/></param>
	/// <returns><c>this</c></returns>
	public virtual CherryPickCommand SetConflictStyle(MergeCommand.ConflictStyle conflictStyle) {
		this.conflictStyle = conflictStyle;
		return this;
	}

	private MergeCommand.ConflictStyle GetConflictStyle() {
		return conflictStyle != null ? conflictStyle : repo.GetConfig().GetEnum<MergeCommand.ConflictStyle>(ConfigConstants.ConfigMergeSection, null, ConfigConstants.ConfigKeyConflictstyle, MergeCommand.ConflictStyle.Merge);
	}

	/// <summary>Set the (1-based) parent number to diff against</summary>
	/// <param name="mainlineParentNumber">
	/// the (1-based) parent number to diff against. This allows
	///            cherry-picking of merges.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual CherryPickCommand SetMainlineParentNumber(int mainlineParentNumber) {
		this.mainlineParentNumber = Integer.ValueOf(mainlineParentNumber);
		return this;
	}

	/// <summary>Allows cherry-picking changes without committing them.</summary>
	/// <param name="noCommit">
	/// true to cherry-pick without committing, false to commit after
	///            each pick (default)
	/// </param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// NOTE: The behavior of cherry-pick is undefined if you pick multiple
	/// commits or if HEAD does not match the index state before cherry-picking.
	/// </remarks>
	public virtual CherryPickCommand SetNoCommit(bool noCommit) {
		this.noCommit = noCommit;
		return this;
	}

	/// <summary>
	/// The progress monitor associated with the cherry-pick operation. By
	/// default, this is set to <c>NullProgressMonitor</c>
	/// </summary>
	/// <seealso cref="NullProgressMonitor"/>
	/// <param name="monitor">a <see cref="IProgressMonitor"/></param>
	/// <returns><c>this</c></returns>
	public virtual CherryPickCommand SetProgressMonitor(IProgressMonitor monitor) {
		if (monitor == null) {
			monitor = NullProgressMonitor.Instance;
		}
		this.monitor = monitor;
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

	public override string ToString() {
		return "CherryPickCommand [repo=" + repo + ",\ncommits=" + commits + ",\nmainlineParentNumber=" + Strings.Of(mainlineParentNumber) + ", noCommit=" + Strings.Of(noCommit) + ", ourCommitName=" + ourCommitName + ", reflogPrefix=" + reflogPrefix + ", strategy=" + strategy + "]";
	}
}
