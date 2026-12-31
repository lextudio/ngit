/*
 * Copyright (C) 2010, 2013 Mathias Kinzler <mathias.kinzler@sap.com>
 * Copyright (C) 2016, 2021 Laurent Delaigue <laurent.delaigue@obeo.fr> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using AbbreviatedObjectId = NGit.AbbreviatedObjectId;
using AnyObjectId = NGit.AnyObjectId;
using CheckoutConflictException = NGit.Api.Errors.CheckoutConflictException;
using CommitConfig = NGit.CommitConfig;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using ContentMergeStrategy = NGit.Merge.ContentMergeStrategy;
using DiffFormatter = NGit.Diff.DiffFormatter;
using DirCache = NGit.Dircache.DirCache;
using DirCacheCheckout = NGit.Dircache.DirCacheCheckout;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using FileUtils = NGit.Util.FileUtils;
using GitAPIException = NGit.Api.Errors.GitAPIException;
using IO = NGit.Util.IO;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using InvalidRebaseStepException = NGit.Api.Errors.InvalidRebaseStepException;
using InvalidRefNameException = NGit.Api.Errors.InvalidRefNameException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using MergeStrategy = NGit.Merge.MergeStrategy;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;
using PersonIdent = NGit.PersonIdent;
using RawParseUtils = NGit.Util.RawParseUtils;
using RebaseTodoLine = NGit.RebaseTodoLine;
using RefAlreadyExistsException = NGit.Api.Errors.RefAlreadyExistsException;
using RefNotFoundException = NGit.Api.Errors.RefNotFoundException;
using RefUpdate = NGit.RefUpdate;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFilter = NGit.Revwalk.Filter.RevFilter;
using RevSort = NGit.Revwalk.RevSort;
using RevWalk = NGit.Revwalk.RevWalk;
using StashApplyFailureException = NGit.Api.Errors.StashApplyFailureException;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;
using UnmergedPathsException = NGit.Api.Errors.UnmergedPathsException;
using WrongRepositoryStateException = NGit.Api.Errors.WrongRepositoryStateException;

/// <summary>
/// A class used to execute a <c>Rebase</c> command. It has setters for all
/// supported options and arguments of this command and a <c>call()</c> method
/// to finally execute the command. Each instance of this class should only be
/// used for one invocation of the command (means: one call to <c>call()</c>)
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-rebase.html"/>
public class RebaseCommand : GitCommand<RebaseResult> {
	/// <summary>The name of the "rebase-merge" folder for interactive rebases.</summary>
	[Sharpen.JavaName("REBASE_MERGE")] public const string RebaseMerge = "rebase-merge";

	//$NON-NLS-1$
	/// <summary>The name of the "rebase-apply" folder for non-interactive rebases.</summary>
	[Sharpen.JavaName("REBASE_APPLY")] private const string RebaseApply = "rebase-apply";

	//$NON-NLS-1$
	/// <summary>The name of the "stopped-sha" file</summary>
	[Sharpen.JavaName("STOPPED_SHA")] public const string StoppedSha = "stopped-sha";

	//$NON-NLS-1$
	[Sharpen.JavaName("AUTHOR_SCRIPT")] private const string AuthorScript = "author-script";

	//$NON-NLS-1$
	[Sharpen.JavaName("DONE")] private const string Done = "done";

	//$NON-NLS-1$
	[Sharpen.JavaName("GIT_AUTHOR_DATE")] private const string GitAuthorDate = "GIT_AUTHOR_DATE";

	//$NON-NLS-1$
	[Sharpen.JavaName("GIT_AUTHOR_EMAIL")] private const string GitAuthorEmail = "GIT_AUTHOR_EMAIL";

	//$NON-NLS-1$
	[Sharpen.JavaName("GIT_AUTHOR_NAME")] private const string GitAuthorName = "GIT_AUTHOR_NAME";

	//$NON-NLS-1$
	[Sharpen.JavaName("GIT_REBASE_TODO")] private const string GitRebaseTodo = "git-rebase-todo";

	//$NON-NLS-1$
	[Sharpen.JavaName("HEAD_NAME")] private const string HeadName = "head-name";

	//$NON-NLS-1$
	[Sharpen.JavaName("INTERACTIVE")] private const string Interactive = "interactive";

	//$NON-NLS-1$
	[Sharpen.JavaName("QUIET")] private const string Quiet = "quiet";

	//$NON-NLS-1$
	[Sharpen.JavaName("MESSAGE")] private const string Message = "message";

	//$NON-NLS-1$
	[Sharpen.JavaName("ONTO")] private const string Onto = "onto";

	//$NON-NLS-1$
	[Sharpen.JavaName("ONTO_NAME")] private const string OntoName = "onto_name";

	//$NON-NLS-1$
	[Sharpen.JavaName("PATCH")] private const string Patch = "patch";

	//$NON-NLS-1$
	[Sharpen.JavaName("REBASE_HEAD")] private const string RebaseHead = "orig-head";

	//$NON-NLS-1$
	/// <summary>Pre git 1.7.6 file name for <c>REBASE_HEAD</c>.</summary>
	[Sharpen.JavaName("REBASE_HEAD_LEGACY")] private const string RebaseHeadLegacy = "head";

	//$NON-NLS-1$
	[Sharpen.JavaName("AMEND")] private const string Amend = "amend";

	//$NON-NLS-1$
	[Sharpen.JavaName("MESSAGE_FIXUP")] private const string MessageFixup = "message-fixup";

	//$NON-NLS-1$
	[Sharpen.JavaName("MESSAGE_SQUASH")] private const string MessageSquash = "message-squash";

	//$NON-NLS-1$
	[Sharpen.JavaName("AUTOSTASH")] private const string Autostash = "autostash";

	//$NON-NLS-1$
	[Sharpen.JavaName("AUTOSTASH_MSG")] private const string AutostashMsg = "On {0}: autostash";

	//$NON-NLS-1$
	/// <summary>
	/// The folder containing the hashes of (potentially) rewritten commits when
	/// --rebase-merges is used.
	/// </summary>
	/// <remarks>
	/// Native git rebase --merge uses a file of that name to record
	/// commits to copy notes at the end of the whole rebase.
	/// </remarks>
	[Sharpen.JavaName("REWRITTEN")] private const string Rewritten = "rewritten";

	//$NON-NLS-1$
	/// <summary>
	/// File containing the current commit(s) to cherry pick when --rebase-merges
	/// is used.
	/// </summary>
	[Sharpen.JavaName("CURRENT_COMMIT")] private const string CurrentCommit = "current-commit";

	//$NON-NLS-1$
	[Sharpen.JavaName("REFLOG_PREFIX")] private const string ReflogPrefix = "rebase:";

	//$NON-NLS-1$
	/// <summary>The available operations</summary>
	public class Operation : Sharpen.Enum {
		/// <summary>Initiates rebase</summary>
		[Sharpen.JavaName("BEGIN")] public static readonly Operation Begin = (Operation)new Operation().Init("BEGIN", 0);

		/// <summary>Continues after a conflict resolution</summary>
		[Sharpen.JavaName("CONTINUE")] public static readonly Operation Continue = (Operation)new Operation().Init("CONTINUE", 1);

		/// <summary>Skips the "current" commit</summary>
		[Sharpen.JavaName("SKIP")] public static readonly Operation Skip = (Operation)new Operation().Init("SKIP", 2);

		/// <summary>Aborts and resets the current rebase</summary>
		[Sharpen.JavaName("ABORT")] public static readonly Operation Abort = (Operation)new Operation().Init("ABORT", 3);

		/// <summary>Starts processing steps</summary>
		[Sharpen.JavaName("PROCESS_STEPS")] public static readonly Operation ProcessSteps = (Operation)new Operation().Init("PROCESS_STEPS", 4);

		private static readonly Operation[] values_ = { Begin, Continue, Skip, Abort, ProcessSteps };

		public static Operation[] Values() {
			return (Operation[])values_.Clone();
		}

		public static Operation ValueOf(string name) {
			return (Operation)Sharpen.Enum.ValueOf(typeof(Operation), name);
		}
	}

	private RebaseCommand.Operation operation = RebaseCommand.Operation.Begin;

	private RevCommit upstreamCommit;

	private string upstreamCommitName;

	private IProgressMonitor monitor = NullProgressMonitor.Instance;

	private readonly RevWalk walk;

	private readonly RebaseCommand.RebaseState rebaseState;

	private RebaseCommand.IInteractiveHandler interactiveHandler;

	private CommitConfig commitConfig;

	private bool stopAfterInitialization = false;

	private RevCommit newHead;

	private bool lastStepWasForward;

	private MergeStrategy strategy = MergeStrategy.Recursive;

	private ContentMergeStrategy contentStrategy;

	private MergeCommand.ConflictStyle conflictStyle;

	private bool preserveMerges = false;

	/// <summary>Constructor for RebaseCommand.</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal RebaseCommand(global::NGit.Repository repo) : base(repo) {
		walk = new RevWalk(repo);
		rebaseState = new RebaseCommand.RebaseState(repo.Directory);
	}

	/// <summary>
	/// Executes the <c>Rebase</c> command with all the options and parameters
	/// collected by the setter methods of this class. Each instance of this
	/// class should only be used for one invocation of the command. Don't call
	/// this method twice on an instance.
	/// </summary>
	public override RebaseResult Call() {
		newHead = null;
		lastStepWasForward = false;
		CheckCallable();
		CheckParameters();
		commitConfig = repo.GetConfig().Get<CommitConfig>(CommitConfig.Key);
		try {
			switch (operation.Ordinal()) {
			case 3 /* ABORT */:
				try {
					return Abort(RebaseResult.AbortedResult);
				}
				catch (System.IO.IOException ioe) {
					throw new JGitInternalException(ioe.Message, ioe);
				}
			case 4 /* PROCESS_STEPS */:
			case 2 /* SKIP */:
			case 1 /* CONTINUE */:
				string upstreamCommitId = rebaseState.ReadFile(Onto);
				try {
					upstreamCommitName = rebaseState.ReadFile(OntoName);
				}
				catch (System.IO.FileNotFoundException e) {
					// Fall back to commit ID if file doesn't exist (e.g. rebase
					// was started by C Git)
					upstreamCommitName = upstreamCommitId;
				}
				this.upstreamCommit = walk.ParseCommit(repo.Resolve(upstreamCommitId));
				preserveMerges = rebaseState.RewrittenDir.IsDirectory();
				break;
			case 0 /* BEGIN */:
				AutoStash();
				if (stopAfterInitialization || !walk.IsMergedInto(walk.ParseCommit(repo.Resolve(Constants.Head)), upstreamCommit)) {
					Status status = Git.Wrap(repo).Status().SetIgnoreSubmodules(SubmoduleWalk.IgnoreSubmoduleMode.ALL).Call();
					if (status.HasUncommittedChanges()) {
						List<string> list = new ArrayList<string>();
						list.AddAll(status.UncommittedChanges);
						return RebaseResult.UncommittedChanges(list);
					}
				}
				RebaseResult res = InitFilesAndRewind();
				if (stopAfterInitialization) {
					return RebaseResult.InteractivePreparedResult;
				}
				if (res != null) {
					if (!AutoStashApply()) {
						res = RebaseResult.StashApplyConflictsResult;
					}
					if (rebaseState.Dir.Exists()) {
						FileUtils.Delete(rebaseState.Dir, FileUtils.Recursive);
					}
					return res;
				}
				break;
			}
			if (monitor.IsCancelled) {
				return Abort(RebaseResult.AbortedResult);
			}
			if (operation == RebaseCommand.Operation.Continue) {
				newHead = ContinueRebase();
				List<RebaseTodoLine> doneLines = repo.ReadRebaseTodo(rebaseState.GetPath(Done), true);
				RebaseTodoLine step = doneLines.Get(doneLines.Size() - 1);
				if (newHead != null && step.GetAction() != RebaseTodoLine.Action.Pick) {
					RebaseTodoLine newStep = new RebaseTodoLine(step.GetAction(), AbbreviatedObjectId.FromObjectId(newHead), step.ShortMessage);
					RebaseResult result = ProcessStep(newStep, false);
					if (result != null) {
						return result;
					}
				}
				File amendFile = rebaseState.GetFile(Amend);
				bool amendExists = amendFile.Exists();
				if (amendExists) {
					FileUtils.Delete(amendFile);
				}
				if (newHead == null && !amendExists) {
					// continueRebase() returns null only if no commit was
					// neccessary. This means that no changes where left over
					// after resolving all conflicts. In this case, cgit stops
					// and displays a nice message to the user, telling him to
					// either do changes or skip the commit instead of continue.
					return RebaseResult.NothingToCommitResult;
				}
			}
			if (operation == RebaseCommand.Operation.Skip) {
				newHead = CheckoutCurrentHead();
			}
			List<RebaseTodoLine> steps = repo.ReadRebaseTodo(rebaseState.GetPath(GitRebaseTodo), false);
			if (steps.IsEmpty()) {
				return FinishRebase(walk.ParseCommit(repo.Resolve(Constants.Head)), false);
			}
			if (IsInteractive) {
				interactiveHandler.PrepareSteps(steps);
				repo.WriteRebaseTodoFile(rebaseState.GetPath(GitRebaseTodo), steps, false);
			}
			CheckSteps(steps);
			foreach (RebaseTodoLine step in steps) {
				PopSteps(1);
				RebaseResult result = ProcessStep(step, true);
				if (result != null) {
					return result;
				}
			}
			return FinishRebase(newHead, lastStepWasForward);
		}
		catch (CheckoutConflictException cce) {
			return RebaseResult.Conflicts(cce.ConflictingPaths);
		}
		catch (System.IO.IOException ioe) {
			throw new JGitInternalException(ioe.Message, ioe);
		}
	}

	private void AutoStash() {
		if (repo.GetConfig().GetBoolean(ConfigConstants.ConfigRebaseSection, ConfigConstants.ConfigKeyAutostash, false)) {
			string message = MessageFormat.Format(AutostashMsg, global::NGit.Repository.ShortenRefName(GetHeadName(Head)));
			RevCommit stashCommit = Git.Wrap(repo).StashCreate().SetRef(null).SetWorkingDirectoryMessage(message).Call();
			if (stashCommit != null) {
				FileUtils.Mkdir(rebaseState.Dir);
				rebaseState.CreateFile(Autostash, stashCommit.GetName());
			}
		}
	}

	private bool AutoStashApply() {
		bool success = true;
		if (rebaseState.GetFile(Autostash).Exists()) {
			string stash = rebaseState.ReadFile(Autostash);
			try {
				using (Git git = Git.Wrap(repo))
				{
					git.StashApply().SetStashRef(stash).IgnoreRepositoryState(true).SetStrategy(strategy).Call();
				}
			}
			catch (StashApplyFailureException e) {
				success = false;
				using (RevWalk rw = new RevWalk(repo))
				{
					ObjectId stashId = repo.Resolve(stash);
					RevCommit commit = rw.ParseCommit(stashId);
					UpdateStashRef(commit, commit.AuthorIdent, commit.ShortMessage);
				}
			}
		}
		return success;
	}

	private void UpdateStashRef(ObjectId commitId, PersonIdent refLogIdent, string refLogMessage) {
		IRef currentRef = repo.ExactRef(Constants.RStash);
		RefUpdate refUpdate = repo.UpdateRef(Constants.RStash);
		refUpdate.SetNewObjectId(commitId);
		refUpdate.SetRefLogIdent(refLogIdent);
		refUpdate.SetRefLogMessage(refLogMessage, false);
		refUpdate.SetForceRefLog(true);
		if (currentRef != null) {
			refUpdate.SetExpectedOldObjectId(currentRef.ObjectId);
		}
		else {
			refUpdate.SetExpectedOldObjectId(ObjectId.ZeroId());
		}
		refUpdate.ForceUpdate();
	}

	private RebaseResult ProcessStep(RebaseTodoLine step, bool shouldPick) {
		if (RebaseTodoLine.Action.Comment.Equals(step.GetAction())) {
			return null;
		}
		if (preserveMerges && shouldPick && (RebaseTodoLine.Action.Edit.Equals(step.GetAction()) || RebaseTodoLine.Action.Pick.Equals(step.GetAction()))) {
			WriteRewrittenHashes();
		}
		ObjectReader or = repo.NewObjectReader();
		Collection<ObjectId> ids = or.Resolve(step.Commit);
		if (ids.Size() != 1) {
			throw new JGitInternalException(JGitText.Get().cannotResolveUniquelyAbbrevObjectId);
		}
		RevCommit commitToPick = walk.ParseCommit(ids.Iterator().Next());
		if (shouldPick) {
			if (monitor.IsCancelled) {
				return RebaseResult.Result(RebaseResult.Status.Stopped, commitToPick);
			}
			RebaseResult result = CherryPickCommit(commitToPick);
			if (result != null) {
				return result;
			}
		}
		bool isSquash = false;
		switch (step.GetAction().Ordinal()) {
		case 0 /* PICK */:
			return null;
		// continue rebase process on pick command
		case 1 /* REWORD */:
			string oldMessage = commitToPick.FullMessage;
			CommitConfig.CleanupMode mode = commitConfig.Resolve(CommitConfig.CleanupMode.Default, true);
			bool[] doChangeId = new bool[] { false };
			string newMessage = EditCommitMessage(doChangeId, oldMessage, mode, commitConfig.GetCommentChar(oldMessage));
			using (Git git = new Git(repo))
			{
				newHead = git.Commit().SetMessage(newMessage).SetAmend(true).SetNoVerify(true).SkipPrepareCommitMsgHook().SetInsertChangeId(doChangeId[0]).Call();
			}
			return null;
		case 2 /* EDIT */:
			rebaseState.CreateFile(Amend, commitToPick.Name());
			return Stop(commitToPick, RebaseResult.Status.Edit);
		case 5 /* COMMENT */:
			break;
		case 3 /* SQUASH */:
			isSquash = true;
			goto case 4 /* FIXUP */;
		//$FALL-THROUGH$
		case 4 /* FIXUP */:
			ResetSoftToParent();
			List<RebaseTodoLine> steps = repo.ReadRebaseTodo(rebaseState.GetPath(GitRebaseTodo), false);
			bool isLast = steps.IsEmpty();
			if (!isLast) {
				switch (steps.Get(0).GetAction().Ordinal()) {
				case 4 /* FIXUP */:
				case 3 /* SQUASH */:
					break;
				default:
					isLast = true;
					break;
				}
			}
			File messageFixupFile = rebaseState.GetFile(MessageFixup);
			File messageSquashFile = rebaseState.GetFile(MessageSquash);
			if (isSquash && messageFixupFile.Exists()) {
				messageFixupFile.Delete();
			}
			newHead = DoSquashFixup(isSquash, commitToPick, isLast, messageFixupFile, messageSquashFile);
			break;
		}
		return null;
	}

	private string EditCommitMessage(bool[] doChangeId, string message, CommitConfig.CleanupMode mode, char commentChar) {
		string newMessage;
		CommitConfig.CleanupMode cleanup;
		if (interactiveHandler is RebaseCommand.IInteractiveHandler2) {
			RebaseCommand.IInteractiveHandler2.IModifyResult modification = ((RebaseCommand.IInteractiveHandler2)interactiveHandler).EditCommitMessage(message, mode, commentChar);
			newMessage = modification.Message;
			cleanup = modification.CleanupMode;
			if (CommitConfig.CleanupMode.Default.Equals(cleanup)) {
				cleanup = mode;
			}
			doChangeId[0] = modification.ShouldAddChangeId();
		}
		else {
			newMessage = interactiveHandler.ModifyCommitMessage(message);
			cleanup = CommitConfig.CleanupMode.Strip;
			doChangeId[0] = false;
		}
		return CommitConfig.CleanText(newMessage, cleanup, commentChar);
	}

	private RebaseResult CherryPickCommit(RevCommit commitToPick) {
		try {
			monitor.BeginTask(MessageFormat.Format(JGitText.Get().applyingCommit, commitToPick.ShortMessage), IProgressMonitor.Unknown);
			if (preserveMerges) {
				return CherryPickCommitPreservingMerges(commitToPick);
			}
			return CherryPickCommitFlattening(commitToPick);
		}
		finally {
			monitor.EndTask();
		}
	}

	private RebaseResult CherryPickCommitFlattening(RevCommit commitToPick) {
		// If the first parent of commitToPick is the current HEAD,
		// we do a fast-forward instead of cherry-pick to avoid
		// unnecessary object rewriting
		newHead = TryFastForward(commitToPick);
		lastStepWasForward = newHead != null;
		if (!lastStepWasForward) {
			// TODO if the content of this commit is already merged
			// here we should skip this step in order to avoid
			// confusing pseudo-changed
			string ourCommitName = OurCommitName;
			using (Git git = new Git(repo))
			{
				CherryPickResult cherryPickResult = git.CherryPick().Include(commitToPick).SetOurCommitName(ourCommitName).SetReflogPrefix(ReflogPrefix).SetStrategy(strategy).SetContentMergeStrategy(contentStrategy).SetConflictStyle(GetConflictStyle()).Call();
				switch (cherryPickResult.Status.Ordinal()) {
				case 1 /* FAILED */:
					if (operation == RebaseCommand.Operation.Begin) {
						return Abort(RebaseResult.Failed(cherryPickResult.FailingPaths));
					}
					return Stop(commitToPick, RebaseResult.Status.Stopped);
				case 2 /* CONFLICTING */:
					return Stop(commitToPick, RebaseResult.Status.Stopped);
				case 0 /* OK */:
					newHead = cherryPickResult.NewHead;
					break;
				}
			}
		}
		return null;
	}

	private RebaseResult CherryPickCommitPreservingMerges(RevCommit commitToPick) {
		WriteCurrentCommit(commitToPick);
		List<RevCommit> newParents = GetNewParents(commitToPick);
		bool otherParentsUnchanged = true;
		for (int i = 1; i < commitToPick.ParentCount; i++) {
			otherParentsUnchanged &= newParents.Get(i).Equals(commitToPick.GetParent(i));
		}
		// If the first parent of commitToPick is the current HEAD,
		// we do a fast-forward instead of cherry-pick to avoid
		// unnecessary object rewriting
		newHead = otherParentsUnchanged ? TryFastForward(commitToPick) : null;
		lastStepWasForward = newHead != null;
		if (!lastStepWasForward) {
			ObjectId headId = Head.ObjectId;
			// getHead() checks for null
			System.Diagnostics.Debug.Assert(headId != null);
			if (!AnyObjectId.IsEqual(headId, newParents.Get(0))) {
				CheckoutCommit(headId.GetName(), newParents.Get(0));
			}
			// Use the cherry-pick strategy if all non-first parents did not
			// change. This is different from C Git, which always uses the merge
			// strategy (see below).
			using (Git git = new Git(repo))
			{
				if (otherParentsUnchanged) {
					bool isMerge = commitToPick.ParentCount > 1;
					string ourCommitName = OurCommitName;
					CherryPickCommand pickCommand = git.CherryPick().Include(commitToPick).SetOurCommitName(ourCommitName).SetReflogPrefix(ReflogPrefix).SetStrategy(strategy).SetContentMergeStrategy(contentStrategy).SetConflictStyle(GetConflictStyle());
					if (isMerge) {
						pickCommand.SetMainlineParentNumber(1);
						// We write a MERGE_HEAD and later commit explicitly
						pickCommand.SetNoCommit(true);
						WriteMergeInfo(commitToPick, newParents);
					}
					CherryPickResult cherryPickResult = pickCommand.Call();
					switch (cherryPickResult.Status.Ordinal()) {
					case 1 /* FAILED */:
						if (operation == RebaseCommand.Operation.Begin) {
							return Abort(RebaseResult.Failed(cherryPickResult.FailingPaths));
						}
						return Stop(commitToPick, RebaseResult.Status.Stopped);
					case 2 /* CONFLICTING */:
						return Stop(commitToPick, RebaseResult.Status.Stopped);
					case 0 /* OK */:
						if (isMerge) {
							// Commit the merge (setup above using
							// writeMergeInfo())
							CommitCommand commit = git.Commit();
							commit.SetAuthor(commitToPick.AuthorIdent);
							commit.SetReflogComment(ReflogPrefix + " " + commitToPick.ShortMessage);
							newHead = commit.Call();
						}
						else {
							newHead = cherryPickResult.NewHead;
						}
						break;
					}
				}
				else {
					// Use the merge strategy to redo merges, which had some of
					// their non-first parents rewritten
					MergeCommand merge = git.Merge().SetFastForward(MergeCommand.FastForwardMode.NoFf).SetProgressMonitor(monitor).SetStrategy(strategy).SetContentMergeStrategy(contentStrategy).SetConflictStyle(GetConflictStyle()).SetCommit(false);
					for (int i = 1; i < commitToPick.ParentCount; i++) {
						merge.Include(newParents.Get(i));
					}
					MergeResult mergeResult = merge.Call();
					if (mergeResult.GetMergeStatus().IsSuccessful) {
						CommitCommand commit = git.Commit();
						commit.SetAuthor(commitToPick.AuthorIdent);
						commit.SetMessage(commitToPick.FullMessage);
						commit.SetReflogComment(ReflogPrefix + " " + commitToPick.ShortMessage);
						newHead = commit.Call();
					}
					else {
						if (operation == RebaseCommand.Operation.Begin && mergeResult.GetMergeStatus() == MergeResult.MergeStatus.Failed) {
							return Abort(RebaseResult.Failed(mergeResult.FailingPaths));
						}
						return Stop(commitToPick, RebaseResult.Status.Stopped);
					}
				}
			}
		}
		return null;
	}

	// Prepare MERGE_HEAD and message for the next commit
	private void WriteMergeInfo(RevCommit commitToPick, List<RevCommit> newParents) {
		repo.WriteMergeHeads(newParents.SubList(1, newParents.Size()));
		repo.WriteMergeCommitMsg(commitToPick.FullMessage);
	}

	// Get the rewritten equivalents for the parents of the given commit
	private List<RevCommit> GetNewParents(RevCommit commitToPick) {
		List<RevCommit> newParents = new ArrayList<RevCommit>();
		for (int p = 0; p < commitToPick.ParentCount; p++) {
			string parentHash = commitToPick.GetParent(p).GetName();
			if (!(new File(rebaseState.RewrittenDir, parentHash)).Exists()) {
				newParents.Add(commitToPick.GetParent(p));
			}
			else {
				string newParent = RebaseCommand.RebaseState.ReadFile(rebaseState.RewrittenDir, parentHash);
				if (newParent.Length == 0) {
					newParents.Add(walk.ParseCommit(repo.Resolve(Constants.Head)));
				}
				else {
					newParents.Add(walk.ParseCommit(ObjectId.FromString(newParent)));
				}
			}
		}
		return newParents;
	}

	private void WriteCurrentCommit(RevCommit commit) {
		RebaseCommand.RebaseState.AppendToFile(rebaseState.GetFile(CurrentCommit), commit.Name());
	}

	private void WriteRewrittenHashes() {
		File currentCommitFile = rebaseState.GetFile(CurrentCommit);
		if (!currentCommitFile.Exists()) {
			return;
		}
		ObjectId headId = Head.ObjectId;
		// getHead() checks for null
		System.Diagnostics.Debug.Assert(headId != null);
		string head = headId.GetName();
		string currentCommits = rebaseState.ReadFile(CurrentCommit);
		foreach (string current in currentCommits.SplitRegex("\n")) {
			RebaseCommand.RebaseState.CreateFile(rebaseState.RewrittenDir, current, head);
		}
		FileUtils.Delete(currentCommitFile);
	}

	private RebaseResult FinishRebase(RevCommit finalHead, bool lastStepIsForward) {
		string headName = rebaseState.ReadFile(HeadName);
		UpdateHead(headName, finalHead, upstreamCommit);
		bool unstashSuccessful = AutoStashApply();
		Repository.AutoGC(monitor);
		FileUtils.Delete(rebaseState.Dir, FileUtils.Recursive);
		if (!unstashSuccessful) {
			return RebaseResult.StashApplyConflictsResult;
		}
		if (lastStepIsForward || finalHead == null) {
			return RebaseResult.FastForwardResult;
		}
		return RebaseResult.OkResult;
	}

	private void CheckSteps(List<RebaseTodoLine> steps) {
		if (steps.IsEmpty()) {
			return;
		}
		if (RebaseTodoLine.Action.Squash.Equals(steps.Get(0).GetAction()) || RebaseTodoLine.Action.Fixup.Equals(steps.Get(0).GetAction())) {
			if (!rebaseState.GetFile(Done).Exists() || rebaseState.ReadFile(Done).TrimAscii().Length == 0) {
				throw new InvalidRebaseStepException(MessageFormat.Format(JGitText.Get().cannotSquashFixupWithoutPreviousCommit, steps.Get(0).GetAction().Name()));
			}
		}
	}

	private RevCommit DoSquashFixup(bool isSquash, RevCommit commitToPick, bool isLast, File messageFixup, File messageSquash) {
		if (!messageSquash.Exists()) {
			// init squash/fixup sequence
			ObjectId headId = repo.Resolve(Constants.Head);
			RevCommit previousCommit = walk.ParseCommit(headId);
			InitializeSquashFixupFile(MessageSquash, previousCommit.FullMessage);
			if (!isSquash) {
				rebaseState.CreateFile(MessageFixup, previousCommit.FullMessage);
			}
		}
		string currSquashMessage = rebaseState.ReadFile(MessageSquash);
		int count = ParseSquashFixupSequenceCount(currSquashMessage) + 1;
		string content = ComposeSquashMessage(isSquash, commitToPick, currSquashMessage, count);
		rebaseState.CreateFile(MessageSquash, content);
		return SquashIntoPrevious(!messageFixup.Exists(), isLast);
	}

	private void ResetSoftToParent() {
		IRef @ref = repo.ExactRef(Constants.OrigHead);
		ObjectId orig_head = @ref == null ? null : @ref.ObjectId;
		try {
			using (Git git = Git.Wrap(repo))
			{
				// we have already committed the cherry-picked commit.
				// what we need is to have changes introduced by this
				// commit to be on the index
				// resetting is a workaround
				git.Reset().SetMode(ResetCommand.ResetType.Soft).SetRef("HEAD~1").Call();
				//$NON-NLS-1$
			}
		}
		finally {
			// set ORIG_HEAD back to where we started because soft
			// reset moved it
			repo.WriteOrigHead(orig_head);
		}
	}

	private RevCommit SquashIntoPrevious(bool sequenceContainsSquash, bool isLast) {
		RevCommit retNewHead;
		string commitMessage;
		if (!isLast || sequenceContainsSquash) {
			commitMessage = rebaseState.ReadFile(MessageSquash);
		}
		else {
			commitMessage = rebaseState.ReadFile(MessageFixup);
		}
		using (Git git = new Git(repo))
		{
			if (isLast) {
				bool[] doChangeId = new bool[] { false };
				if (sequenceContainsSquash) {
					char commentChar = commitMessage[0];
					commitMessage = EditCommitMessage(doChangeId, commitMessage, CommitConfig.CleanupMode.Strip, commentChar);
				}
				retNewHead = git.Commit().SetMessage(commitMessage).SetAmend(true).SetNoVerify(true).SkipPrepareCommitMsgHook().SetInsertChangeId(doChangeId[0]).Call();
				rebaseState.GetFile(MessageSquash).Delete();
				rebaseState.GetFile(MessageFixup).Delete();
			}
			else {
				// Next step is either Squash or Fixup
				retNewHead = git.Commit().SetMessage(commitMessage).SetAmend(true).SetNoVerify(true).SkipPrepareCommitMsgHook().Call();
			}
		}
		return retNewHead;
	}

	private string ComposeSquashMessage(bool isSquash, RevCommit commitToPick, string currSquashMessage, int count) {
		StringBuilder sb = new StringBuilder();
		string ordinal = GetOrdinal(count);
		// currSquashMessage is always non-empty here, and the first character
		// is the comment character used so far.
		char commentChar = currSquashMessage[0];
		string newMessage = commitToPick.FullMessage;
		if (!isSquash) {
			sb.Append(commentChar).Append(" This is a combination of ").Append(count).Append(" commits.\n");
			// Add the previous message without header (i.e first line)
			sb.Append(currSquashMessage.Substring(currSquashMessage.IndexOfOrdinal('\n') + 1));
			sb.Append('\n');
			sb.Append(commentChar).Append(" The ").Append(count).Append(ordinal).Append(" commit message will be skipped:\n").Append(commentChar).Append(' ');
			sb.Append(newMessage.ReplaceAll("([\n\r])", "$1" + commentChar + ' '));
		}
		else {
			string currentMessage = currSquashMessage;
			if (commitConfig.IsAutoCommentChar) {
				// Figure out a new comment character taking into account the
				// new message
				string cleaned = CommitConfig.CleanText(currentMessage, CommitConfig.CleanupMode.Strip, commentChar) + '\n' + newMessage;
				char newCommentChar = commitConfig.GetCommentChar(cleaned);
				if (newCommentChar != commentChar) {
					currentMessage = ReplaceCommentChar(currentMessage, commentChar, newCommentChar);
					commentChar = newCommentChar;
				}
			}
			sb.Append(commentChar).Append(" This is a combination of ").Append(count).Append(" commits.\n");
			// Add the previous message without header (i.e first line)
			sb.Append(currentMessage.Substring(currentMessage.IndexOfOrdinal('\n') + 1));
			sb.Append('\n');
			sb.Append(commentChar).Append(" This is the ").Append(count).Append(ordinal).Append(" commit message:\n");
			sb.Append(newMessage);
		}
		return sb.ToString();
	}

	private string ReplaceCommentChar(string message, char oldChar, char newChar) {
		// (?m) - Switch on multi-line matching; \h - horizontal whitespace
		return message.ReplaceAll("(?m)^(\\h*)" + oldChar, "$1" + newChar);
		//$NON-NLS-1$ //$NON-NLS-2$
	}

	private static string GetOrdinal(int count) {
		switch (count % 10) {
		case 1:
			return "st";
		//$NON-NLS-1$
		case 2:
			return "nd";
		//$NON-NLS-1$
		case 3:
			return "rd";
		//$NON-NLS-1$
		default:
			return "th";
			//$NON-NLS-1$
		}
	}

	/// <summary>Parse the count from squashed commit messages</summary>
	/// <param name="currSquashMessage">the squashed commit message to be parsed</param>
	/// <returns>the count of squashed messages in the given string</returns>
	internal static int ParseSquashFixupSequenceCount(string currSquashMessage) {
		string regex = "This is a combination of (.*) commits";
		//$NON-NLS-1$
		string firstLine = currSquashMessage.SubstringTo(0, currSquashMessage.IndexOfOrdinal('\n'));
		Pattern pattern = Pattern.Compile(regex);
		Matcher matcher = pattern.Matcher(Strings.Chars(firstLine));
		if (!matcher.Find()) {
			throw new System.ArgumentException();
		}
		return Integer.ParseInt(matcher.Group(1));
	}

	private void InitializeSquashFixupFile(string messageFile, string fullMessage) {
		char commentChar = commitConfig.GetCommentChar(fullMessage);
		rebaseState.CreateFile(messageFile, commentChar + " This is a combination of 1 commits.\n" + commentChar + " The first commit's message is:\n" + fullMessage);
	}

	private string OurCommitName {
		get {
			// If onto is different from upstream, this should say "onto", but
			// RebaseCommand doesn't support a different "onto" at the moment.
			string ourCommitName = "Upstream, based on " + global::NGit.Repository.ShortenRefName(upstreamCommitName);
			return ourCommitName;
		}
	}

	private void UpdateHead(string headName, RevCommit aNewHead, RevCommit onto) {
		// point the previous head (if any) to the new commit
		if (headName.StartsWithOrdinal(Constants.RRefs)) {
			RefUpdate rup = repo.UpdateRef(headName);
			rup.SetNewObjectId(aNewHead);
			rup.SetRefLogMessage("rebase finished: " + headName + " onto " + onto.GetName(), false);
			RefUpdate.Result res = rup.ForceUpdate();
			switch (res.Ordinal()) {
			case 5 /* FAST_FORWARD */:
			case 4 /* FORCED */:
			case 2 /* NO_CHANGE */:
				break;
			default:
				throw new JGitInternalException(JGitText.Get().updatingHeadFailed);
			}
			rup = repo.UpdateRef(Constants.Head);
			rup.SetRefLogMessage("rebase finished: returning to " + headName, false);
			res = rup.Link(headName);
			switch (res.Ordinal()) {
			case 5 /* FAST_FORWARD */:
			case 4 /* FORCED */:
			case 2 /* NO_CHANGE */:
				break;
			default:
				throw new JGitInternalException(JGitText.Get().updatingHeadFailed);
			}
		}
	}

	private RevCommit CheckoutCurrentHead() {
		ObjectId headTree = repo.Resolve(Constants.Head + "^{tree}");
		//$NON-NLS-1$
		if (headTree == null) {
			throw new NoHeadException(JGitText.Get().cannotRebaseWithoutCurrentHead);
		}
		DirCache dc = repo.LockDirCache();
		try {
			DirCacheCheckout dco = new DirCacheCheckout(repo, dc, headTree);
			dco.SetFailOnConflict(false);
			dco.SetProgressMonitor(monitor);
			bool needsDeleteFiles = dco.Checkout();
			if (needsDeleteFiles) {
				List<string> fileList = dco.ToBeDeleted;
				foreach (string filePath in fileList) {
					File fileToDelete = new File(repo.WorkTree, filePath);
					if (repo.FS.Exists(fileToDelete)) {
						FileUtils.Delete(fileToDelete, FileUtils.Recursive | FileUtils.Retry);
					}
				}
			}
		}
		finally {
			dc.Unlock();
		}
		using (RevWalk rw = new RevWalk(repo))
		{
			RevCommit commit = rw.ParseCommit(repo.Resolve(Constants.Head));
			return commit;
		}
	}

	/// <returns>the commit if we had to do a commit, otherwise null</returns>
	/// <exception cref="GitAPIException">if JGit API failed</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private RevCommit ContinueRebase() {
		// if there are still conflicts, we throw a specific Exception
		DirCache dc = repo.ReadDirCache();
		bool hasUnmergedPaths = dc.HasUnmergedPaths();
		if (hasUnmergedPaths) {
			throw new UnmergedPathsException();
		}
		// determine whether we need to commit
		bool needsCommit;
		using (TreeWalk treeWalk = new TreeWalk(repo))
		{
			treeWalk.Reset();
			treeWalk.IsRecursive = true;
			treeWalk.AddTree(new DirCacheIterator(dc));
			ObjectId id = repo.Resolve(Constants.Head + "^{tree}");
			//$NON-NLS-1$
			if (id == null) {
				throw new NoHeadException(JGitText.Get().cannotRebaseWithoutCurrentHead);
			}
			treeWalk.AddTree(id);
			treeWalk.Filter = TreeFilter.AnyDiff;
			needsCommit = treeWalk.Next();
		}
		if (needsCommit) {
			using (Git git = new Git(repo))
			{
				CommitCommand commit = git.Commit();
				commit.SetMessage(rebaseState.ReadFile(Message));
				commit.SetAuthor(ParseAuthor());
				commit.SetCleanupMode(commitConfig.Resolve(CommitConfig.CleanupMode.Default, false));
				return commit.Call();
			}
		}
		return null;
	}

	private PersonIdent ParseAuthor() {
		File authorScriptFile = rebaseState.GetFile(AuthorScript);
		byte[] raw;
		try {
			raw = IO.ReadFully(authorScriptFile);
		}
		catch (System.IO.FileNotFoundException notFound) {
			if (authorScriptFile.Exists()) {
				throw notFound;
			}
			return null;
		}
		return ParseAuthor(raw);
	}

	private RebaseResult Stop(RevCommit commitToPick, RebaseResult.Status status) {
		PersonIdent author = commitToPick.AuthorIdent;
		string authorScript = ToAuthorScript(author);
		rebaseState.CreateFile(AuthorScript, authorScript);
		rebaseState.CreateFile(Message, commitToPick.FullMessage);
		if (commitToPick.ParentCount > 0) {
			ByteArrayOutputStream bos = new ByteArrayOutputStream();
			using (DiffFormatter df = new DiffFormatter(bos))
			{
				df.SetRepository(repo);
				df.Format(commitToPick.GetParent(0), commitToPick);
			}
			rebaseState.CreateFile(Patch, Strings.New(bos.ToByteArray(), StandardCharsets.UTF_8));
		}
		else {
			rebaseState.CreateFile(Patch, "");
			//$NON-NLS-1$
		}
		rebaseState.CreateFile(StoppedSha, repo.NewObjectReader().Abbreviate(commitToPick).Name());
		// Remove cherry pick state file created by CherryPickCommand, it's not
		// needed for rebase
		repo.WriteCherryPickHead(null);
		return RebaseResult.Result(status, commitToPick);
	}

	internal virtual string ToAuthorScript(PersonIdent author) {
		StringBuilder sb = new StringBuilder(100);
		sb.Append(GitAuthorName);
		sb.Append("='");
		//$NON-NLS-1$
		sb.Append(author.Name);
		sb.Append("'\n");
		//$NON-NLS-1$
		sb.Append(GitAuthorEmail);
		sb.Append("='");
		//$NON-NLS-1$
		sb.Append(author.EmailAddress);
		sb.Append("'\n");
		//$NON-NLS-1$
		// the command line uses the "external String"
		// representation for date and timezone
		sb.Append(GitAuthorDate);
		sb.Append("='");
		//$NON-NLS-1$
		sb.Append("@");
		// @ for time in seconds since 1970 //$NON-NLS-1$
		string externalString = author.ToExternalString();
		sb.Append(externalString.Substring(externalString.LastIndexOfOrdinal('>') + 2));
		sb.Append("'\n");
		//$NON-NLS-1$
		return sb.ToString();
	}

	/// <summary>
	/// Removes the number of lines given in the parameter from the
	/// <c>git-rebase-todo</c> file but preserves comments and other lines
	/// that can not be parsed as steps
	/// </summary>
	/// <param name="numSteps">number of steps to remove</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private void PopSteps(int numSteps) {
		if (numSteps == 0) {
			return;
		}
		List<RebaseTodoLine> todoLines = new ArrayList<RebaseTodoLine>();
		List<RebaseTodoLine> poppedLines = new ArrayList<RebaseTodoLine>();
		foreach (RebaseTodoLine line in repo.ReadRebaseTodo(rebaseState.GetPath(GitRebaseTodo), true)) {
			if (poppedLines.Size() >= numSteps || RebaseTodoLine.Action.Comment.Equals(line.GetAction())) {
				todoLines.Add(line);
			}
			else {
				poppedLines.Add(line);
			}
		}
		repo.WriteRebaseTodoFile(rebaseState.GetPath(GitRebaseTodo), todoLines, false);
		if (!poppedLines.IsEmpty()) {
			repo.WriteRebaseTodoFile(rebaseState.GetPath(Done), poppedLines, true);
		}
	}

	private RebaseResult InitFilesAndRewind() {
		// we need to store everything into files so that we can implement
		// --skip, --continue, and --abort
		IRef head = Head;
		ObjectId headId = head.ObjectId;
		if (headId == null) {
			throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().refNotResolved, Constants.Head));
		}
		string headName = GetHeadName(head);
		RevCommit headCommit = walk.LookupCommit(headId);
		RevCommit upstream = walk.LookupCommit(upstreamCommit.Id);
		if (!IsInteractive && walk.IsMergedInto(upstream, headCommit)) {
			return RebaseResult.UpToDateResult;
		}
		else if (!IsInteractive && walk.IsMergedInto(headCommit, upstream)) {
			// head is already merged into upstream, fast-forward
			monitor.BeginTask(MessageFormat.Format(JGitText.Get().resettingHead, upstreamCommit.ShortMessage), IProgressMonitor.Unknown);
			CheckoutCommit(headName, upstreamCommit);
			monitor.EndTask();
			UpdateHead(headName, upstreamCommit, upstream);
			return RebaseResult.FastForwardResult;
		}
		monitor.BeginTask(JGitText.Get().obtainingCommitsForCherryPick, IProgressMonitor.Unknown);
		// create the folder for the meta information
		FileUtils.Mkdir(rebaseState.Dir, true);
		repo.WriteOrigHead(headId);
		rebaseState.CreateFile(RebaseHead, headId.Name());
		rebaseState.CreateFile(RebaseHeadLegacy, headId.Name());
		rebaseState.CreateFile(HeadName, headName);
		rebaseState.CreateFile(Onto, upstreamCommit.Name());
		rebaseState.CreateFile(OntoName, upstreamCommitName);
		if (IsInteractive || preserveMerges) {
			// --preserve-merges is an interactive mode for native git. Without
			// this, native git rebase --continue after a conflict would fall
			// into merge mode.
			rebaseState.CreateFile(Interactive, "");
			//$NON-NLS-1$
		}
		rebaseState.CreateFile(Quiet, "");
		//$NON-NLS-1$
		ArrayList<RebaseTodoLine> toDoSteps = new ArrayList<RebaseTodoLine>();
		toDoSteps.Add(new RebaseTodoLine("# Created by EGit: rebasing " + headId.Name() + " onto " + upstreamCommit.Name()));
		//$NON-NLS-1$
		// determine the commits to be applied
		List<RevCommit> cherryPickList = CalculatePickList(headCommit);
		ObjectReader reader = walk.ObjectReader;
		foreach (RevCommit commit in cherryPickList) {
			toDoSteps.Add(new RebaseTodoLine(RebaseTodoLine.Action.Pick, reader.Abbreviate(commit), commit.ShortMessage));
		}
		repo.WriteRebaseTodoFile(rebaseState.GetPath(GitRebaseTodo), toDoSteps, false);
		monitor.EndTask();
		// we rewind to the upstream commit
		monitor.BeginTask(MessageFormat.Format(JGitText.Get().rewinding, upstreamCommit.ShortMessage), IProgressMonitor.Unknown);
		bool checkoutOk = false;
		try {
			checkoutOk = CheckoutCommit(headName, upstreamCommit);
		}
		finally {
			if (!checkoutOk) {
				FileUtils.Delete(rebaseState.Dir, FileUtils.Recursive);
			}
		}
		monitor.EndTask();
		return null;
	}

	private List<RevCommit> CalculatePickList(RevCommit headCommit) {
		List<RevCommit> cherryPickList = new ArrayList<RevCommit>();
		using (RevWalk r = new RevWalk(repo))
		{
			r.Sort(RevSort.TopoKeepBranchTogether, true);
			r.Sort(RevSort.CommitTimeDesc, true);
			r.MarkUninteresting(r.LookupCommit(upstreamCommit));
			r.MarkStart(r.LookupCommit(headCommit));
			Iterator<RevCommit> commitsToUse = r.Iterator();
			while (commitsToUse.HasNext()) {
				RevCommit commit = commitsToUse.Next();
				if (preserveMerges || commit.ParentCount <= 1) {
					cherryPickList.Add(commit);
				}
			}
		}
		Collections.Reverse(cherryPickList);
		if (preserveMerges) {
			// When preserving merges we only rewrite commits which have at
			// least one parent that is itself rewritten (or a merge base)
			File rewrittenDir = rebaseState.RewrittenDir;
			FileUtils.Mkdir(rewrittenDir, false);
			walk.Reset();
			walk.RevFilter = RevFilter.MergeBase;
			walk.MarkStart(upstreamCommit);
			walk.MarkStart(headCommit);
			RevCommit @base;
			while ((@base = walk.Next()) != null) {
				RebaseCommand.RebaseState.CreateFile(rewrittenDir, @base.GetName(), upstreamCommit.GetName());
			}
			Iterator<RevCommit> iterator = cherryPickList.Iterator();
			while (iterator.HasNext()) {
				RevCommit commit = iterator.Next();
				int nOfParents = commit.ParentCount;
				if (nOfParents == 0) {
					// Must be the very first commit in the cherryPickList. We
					// have independent branches.
					(new File(rewrittenDir, commit.GetName())).CreateNewFile();
				}
				else {
					for (int i = 0; i < nOfParents; i++) {
						bool parentRewritten = (new File(rewrittenDir, commit.GetParent(i).GetName())).Exists();
						if (parentRewritten) {
							(new File(rewrittenDir, commit.GetName())).CreateNewFile();
							goto pickLoop_continue;
						}
					}
					// commit is only merged in, needs not be rewritten
					iterator.Remove();
				}
				pickLoop_continue: ;
			}
		}
		return cherryPickList;
	}

	private static string GetHeadName(IRef head) {
		string headName;
		if (head.IsSymbolic) {
			headName = head.Target.Name;
		}
		else {
			ObjectId headId = head.ObjectId;
			// the callers are checking this already
			System.Diagnostics.Debug.Assert(headId != null);
			headName = headId.GetName();
		}
		return headName;
	}

	private IRef Head {
		get {
			IRef head = repo.ExactRef(Constants.Head);
			if (head == null || head.ObjectId == null) {
				throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().refNotResolved, Constants.Head));
			}
			return head;
		}
	}

	private bool IsInteractive => interactiveHandler != null;

	/// <summary>Check if we can fast-forward and returns the new head if it is possible</summary>
	/// <param name="newCommit">
	/// a <see cref="RevCommit"/> object to check
	///            if we can fast-forward to.
	/// </param>
	/// <returns>the new head, or null</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <exception cref="GitAPIException">if a JGit API exception occurred</exception>
	public virtual RevCommit TryFastForward(RevCommit newCommit) {
		IRef head = Head;
		ObjectId headId = head.ObjectId;
		if (headId == null) {
			throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().refNotResolved, Constants.Head));
		}
		RevCommit headCommit = walk.LookupCommit(headId);
		if (walk.IsMergedInto(newCommit, headCommit)) {
			return newCommit;
		}
		string headName = GetHeadName(head);
		return TryFastForward(headName, headCommit, newCommit);
	}

	private RevCommit TryFastForward(string headName, RevCommit oldCommit, RevCommit newCommit) {
		bool tryRebase = false;
		foreach (RevCommit parentCommit in newCommit.Parents) {
			if (parentCommit.Equals(oldCommit)) {
				tryRebase = true;
			}
		}
		if (!tryRebase) {
			return null;
		}
		CheckoutCommand co = new CheckoutCommand(repo);
		try {
			co.SetProgressMonitor(monitor);
			co.SetName(newCommit.Name()).Call();
			if (headName.StartsWithOrdinal(Constants.RHeads)) {
				RefUpdate rup = repo.UpdateRef(headName);
				rup.SetExpectedOldObjectId(oldCommit);
				rup.SetNewObjectId(newCommit);
				rup.SetRefLogMessage("Fast-forward from " + oldCommit.Name() + " to " + newCommit.Name(), false);
				//$NON-NLS-1$
				RefUpdate.Result res = rup.Update(walk);
				switch (res.Ordinal()) {
				case 5 /* FAST_FORWARD */:
				case 2 /* NO_CHANGE */:
				case 4 /* FORCED */:
					break;
				default:
					throw new System.IO.IOException("Could not fast-forward");
					//$NON-NLS-1$
				}
			}
			return newCommit;
		}
		catch (RefAlreadyExistsException e) {
			throw new JGitInternalException(e.Message, e);
		}
		catch (RefNotFoundException e) {
			throw new JGitInternalException(e.Message, e);
		}
		catch (InvalidRefNameException e) {
			throw new JGitInternalException(e.Message, e);
		}
		catch (CheckoutConflictException e) {
			throw new JGitInternalException(e.Message, e);
		}
	}

	private void CheckParameters() {
		if (this.operation == RebaseCommand.Operation.ProcessSteps) {
			if (rebaseState.GetFile(Done).Exists()) {
				throw new WrongRepositoryStateException(MessageFormat.Format(JGitText.Get().wrongRepositoryState, repo.RepositoryState.Name()));
			}
		}
		if (this.operation != RebaseCommand.Operation.Begin) {
			// these operations are only possible while in a rebasing state
			switch (repo.RepositoryState.Ordinal()) {
			case 12 /* REBASING_INTERACTIVE */:
			case 8 /* REBASING */:
			case 9 /* REBASING_REBASING */:
			case 11 /* REBASING_MERGE */:
				break;
			default:
				throw new WrongRepositoryStateException(MessageFormat.Format(JGitText.Get().wrongRepositoryState, repo.RepositoryState.Name()));
			}
		}
		else {
			switch (repo.RepositoryState.Ordinal()) {
			case 1 /* SAFE */:
				if (this.upstreamCommit == null) {
					throw new JGitInternalException(MessageFormat.Format(JGitText.Get().missingRequiredParameter, "upstream"));
				}
				//$NON-NLS-1$
				return;
			default:
				throw new WrongRepositoryStateException(MessageFormat.Format(JGitText.Get().wrongRepositoryState, repo.RepositoryState.Name()));
			}
		}
	}

	private RebaseResult Abort(RebaseResult result) {
		ObjectId origHead = GetOriginalHead();
		try {
			string commitId = origHead != null ? origHead.Name() : null;
			monitor.BeginTask(MessageFormat.Format(JGitText.Get().abortingRebase, commitId), IProgressMonitor.Unknown);
			DirCacheCheckout dco;
			if (commitId == null) {
				throw new JGitInternalException(JGitText.Get().abortingRebaseFailedNoOrigHead);
			}
			ObjectId id = repo.Resolve(commitId);
			RevCommit commit = walk.ParseCommit(id);
			if (result.GetStatus().Equals(RebaseResult.Status.Failed)) {
				RevCommit head = walk.ParseCommit(repo.Resolve(Constants.Head));
				dco = new DirCacheCheckout(repo, head.Tree, repo.LockDirCache(), commit.Tree);
			}
			else {
				dco = new DirCacheCheckout(repo, repo.LockDirCache(), commit.Tree);
			}
			dco.SetFailOnConflict(false);
			dco.Checkout();
			walk.Close();
		}
		finally {
			monitor.EndTask();
		}
		try {
			string headName = rebaseState.ReadFile(HeadName);
			monitor.BeginTask(MessageFormat.Format(JGitText.Get().resettingHead, headName), IProgressMonitor.Unknown);
			RefUpdate.Result res = null;
			RefUpdate refUpdate = repo.UpdateRef(Constants.Head, false);
			refUpdate.SetRefLogMessage("rebase: aborting", false);
			//$NON-NLS-1$
			if (headName.StartsWithOrdinal(Constants.RRefs)) {
				// update the HEAD
				res = refUpdate.Link(headName);
			}
			else {
				refUpdate.SetNewObjectId(origHead);
				res = refUpdate.ForceUpdate();
			}
			switch (res.Ordinal()) {
			case 5 /* FAST_FORWARD */:
			case 4 /* FORCED */:
			case 2 /* NO_CHANGE */:
				break;
			default:
				throw new JGitInternalException(JGitText.Get().abortingRebaseFailed);
			}
			bool unstashSuccessful = AutoStashApply();
			// cleanup the files
			FileUtils.Delete(rebaseState.Dir, FileUtils.Recursive);
			repo.WriteCherryPickHead(null);
			repo.WriteMergeHeads((List<ObjectId>)null);
			if (!unstashSuccessful) {
				return RebaseResult.StashApplyConflictsResult;
			}
			return result;
		}
		finally {
			monitor.EndTask();
		}
	}

	private ObjectId GetOriginalHead() {
		try {
			return ObjectId.FromString(rebaseState.ReadFile(RebaseHead));
		}
		catch (System.IO.FileNotFoundException e) {
			try {
				return ObjectId.FromString(rebaseState.ReadFile(RebaseHeadLegacy));
			}
			catch (System.IO.FileNotFoundException ex) {
				return repo.ReadOrigHead();
			}
		}
	}

	private bool CheckoutCommit(string headName, RevCommit commit) {
		try {
			RevCommit head = walk.ParseCommit(repo.Resolve(Constants.Head));
			DirCacheCheckout dco = new DirCacheCheckout(repo, head.Tree, repo.LockDirCache(), commit.Tree);
			dco.SetFailOnConflict(true);
			dco.SetProgressMonitor(monitor);
			try {
				dco.Checkout();
			}
			catch (global::NGit.Errors.CheckoutConflictException cce) {
				throw new CheckoutConflictException(dco.Conflicts, cce);
			}
			// update the HEAD
			RefUpdate refUpdate = repo.UpdateRef(Constants.Head, true);
			refUpdate.SetExpectedOldObjectId(head);
			refUpdate.SetNewObjectId(commit);
			refUpdate.SetRefLogMessage("checkout: moving from " + global::NGit.Repository.ShortenRefName(headName) + " to " + commit.GetName(), false);
			//$NON-NLS-1$
			RefUpdate.Result res = refUpdate.ForceUpdate();
			switch (res.Ordinal()) {
			case 5 /* FAST_FORWARD */:
			case 2 /* NO_CHANGE */:
			case 4 /* FORCED */:
				break;
			default:
				throw new System.IO.IOException(JGitText.Get().couldNotRewindToUpstreamCommit);
			}
		}
		finally {
			walk.Close();
			monitor.EndTask();
		}
		return true;
	}

	/// <summary>Set upstream <c>RevCommit</c></summary>
	/// <param name="upstream">the upstream commit</param>
	/// <returns><c>this</c></returns>
	public virtual RebaseCommand SetUpstream(RevCommit upstream) {
		this.upstreamCommit = upstream;
		this.upstreamCommitName = upstream.Name();
		return this;
	}

	/// <summary>Set the upstream commit</summary>
	/// <param name="upstream">id of the upstream commit</param>
	/// <returns><c>this</c></returns>
	public virtual RebaseCommand SetUpstream(AnyObjectId upstream) {
		try {
			this.upstreamCommit = walk.ParseCommit(upstream);
			this.upstreamCommitName = upstream.Name();
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().couldNotReadObjectWhileParsingCommit, upstream.Name()), e);
		}
		return this;
	}

	/// <summary>Set the upstream branch</summary>
	/// <param name="upstream">the name of the upstream branch</param>
	/// <returns><c>this</c></returns>
	/// <exception cref="RefNotFoundException">if <c>upstream</c> Ref couldn't be resolved</exception>
	public virtual RebaseCommand SetUpstream(string upstream) {
		try {
			ObjectId upstreamId = repo.Resolve(upstream);
			if (upstreamId == null) {
				throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().refNotResolved, upstream));
			}
			upstreamCommit = walk.ParseCommit(repo.Resolve(upstream));
			upstreamCommitName = upstream;
			return this;
		}
		catch (System.IO.IOException ioe) {
			throw new JGitInternalException(ioe.Message, ioe);
		}
	}

	/// <summary>
	/// Optionally override the name of the upstream. If this is used, it has to
	/// come after any <see cref="RebaseCommand.SetUpstream"/> call.
	/// </summary>
	/// <param name="upstreamName">the name which will be used to refer to upstream in conflicts</param>
	/// <returns><c>this</c></returns>
	public virtual RebaseCommand SetUpstreamName(string upstreamName) {
		if (upstreamCommit == null) {
			throw new System.InvalidOperationException("setUpstreamName must be called after setUpstream.");
			//$NON-NLS-1$
		}
		this.upstreamCommitName = upstreamName;
		return this;
	}

	/// <summary>Set the operation to execute during rebase</summary>
	/// <param name="operation">the operation to perform</param>
	/// <returns><c>this</c></returns>
	public virtual RebaseCommand SetOperation(RebaseCommand.Operation operation) {
		this.operation = operation;
		return this;
	}

	/// <summary>Set progress monitor</summary>
	/// <param name="monitor">a progress monitor</param>
	/// <returns>this instance</returns>
	public virtual RebaseCommand SetProgressMonitor(IProgressMonitor monitor) {
		if (monitor == null) {
			monitor = NullProgressMonitor.Instance;
		}
		this.monitor = monitor;
		return this;
	}

	/// <summary>Enable interactive rebase</summary>
	/// <param name="handler">
	/// the
	///            <see cref="RebaseCommand.IInteractiveHandler"/>
	///            to use
	/// </param>
	/// <returns>this</returns>
	/// <remarks>
	/// Does not stop after initialization of interactive rebase. This is
	/// equivalent to
	/// <see cref="RebaseCommand.RunInteractively">runInteractively(handler, false)</see>;
	/// </remarks>
	public virtual RebaseCommand RunInteractively(RebaseCommand.IInteractiveHandler handler) {
		return RunInteractively(handler, false);
	}

	/// <summary>Enable interactive rebase</summary>
	/// <param name="handler">
	/// the
	///            <see cref="RebaseCommand.IInteractiveHandler"/>
	///            to use
	/// </param>
	/// <param name="stopAfterRebaseInteractiveInitialization">if <c>true</c> the rebase stops after initialization</param>
	/// <returns>this instance</returns>
	/// <remarks>
	/// If stopAfterRebaseInteractiveInitialization is <c>true</c> the rebase
	/// stops after initialization of interactive rebase returning
	/// <c>org.eclipse.jgit.api.RebaseResult.INTERACTIVE_PREPARED_RESULT</c>
	/// </remarks>
	public virtual RebaseCommand RunInteractively(RebaseCommand.IInteractiveHandler handler, bool stopAfterRebaseInteractiveInitialization) {
		this.stopAfterInitialization = stopAfterRebaseInteractiveInitialization;
		this.interactiveHandler = handler;
		return this;
	}

	/// <summary>Set the <c>MergeStrategy</c>.</summary>
	/// <param name="strategy">The merge strategy to use during this rebase operation.</param>
	/// <returns><c>this</c></returns>
	public virtual RebaseCommand SetStrategy(MergeStrategy strategy) {
		this.strategy = strategy;
		return this;
	}

	/// <summary>
	/// Sets the content merge strategy to use if the
	/// <see cref="RebaseCommand.SetStrategy">merge strategy</see> is "resolve" or
	/// "recursive".
	/// </summary>
	/// <param name="strategy">the <see cref="ContentMergeStrategy"/> to be used</param>
	/// <returns><c>this</c></returns>
	public virtual RebaseCommand SetContentMergeStrategy(ContentMergeStrategy strategy) {
		this.contentStrategy = strategy;
		return this;
	}

	/// <summary>Sets the conflict style to be used when formatting merge conflicts.</summary>
	/// <param name="conflictStyle">a <see cref="MergeCommand.ConflictStyle"/></param>
	/// <returns><c>this</c></returns>
	public virtual RebaseCommand SetConflictStyle(MergeCommand.ConflictStyle conflictStyle) {
		this.conflictStyle = conflictStyle;
		return this;
	}

	private MergeCommand.ConflictStyle GetConflictStyle() {
		return conflictStyle != null ? conflictStyle : repo.GetConfig().GetEnum<MergeCommand.ConflictStyle>(ConfigConstants.ConfigMergeSection, null, ConfigConstants.ConfigKeyConflictstyle, MergeCommand.ConflictStyle.Merge);
	}

	/// <summary>Whether to preserve merges during rebase</summary>
	/// <param name="preserve">
	/// <c>true</c> to re-create merges during rebase. Defaults to
	///            <c>false</c>, a flattening rebase.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual RebaseCommand SetPreserveMerges(bool preserve) {
		this.preserveMerges = preserve;
		return this;
	}

	/// <summary>
	/// Allows to configure the interactive rebase process steps and to modify
	/// commit messages.
	/// </summary>
	[Sharpen.JavaName("InteractiveHandler")]
	public interface IInteractiveHandler {
		/// <summary>Callback API to modify the initial list of interactive rebase steps.</summary>
		/// <param name="steps">initial configuration of interactive rebase</param>
		void PrepareSteps(List<RebaseTodoLine> steps);

		/// <summary>Used for editing commit message on REWORD or SQUASH.</summary>
		/// <param name="message">existing commit message</param>
		/// <returns>new commit message</returns>
		string ModifyCommitMessage(string message);
	}

	/// <summary>
	/// Extends <see cref="RebaseCommand.IInteractiveHandler"/> with an enhanced callback for editing
	/// commit messages.
	/// </summary>
	[Sharpen.JavaName("InteractiveHandler2")]
	public interface IInteractiveHandler2 : RebaseCommand.IInteractiveHandler {
		/// <summary>Callback API for editing a commit message on REWORD or SQUASH.</summary>
		/// <param name="message">existing commit message</param>
		/// <param name="mode"><see cref="CommitConfig.CleanupMode"/> currently set</param>
		/// <param name="commentChar">comment character used</param>
		/// <returns>a <see cref="RebaseCommand.IInteractiveHandler2.IModifyResult"/></returns>
		/// <remarks>
		/// The callback gets the comment character currently set, and the
		/// clean-up mode. It can use this information when presenting the
		/// message to the user, and it also has the possibility to clean the
		/// message itself (in which case the returned <see cref="RebaseCommand.IInteractiveHandler2.IModifyResult"/>
		/// should have <see cref="CommitConfig.CleanupMode.Verbatim"/> set lest JGit cleans the
		/// message again). It can also override the initial clean-up mode by
		/// returning clean-up mode other than <see cref="CommitConfig.CleanupMode.Default"/>. If it
		/// does return <c>DEFAULT</c>, the passed-in <c>mode</c> will be
		/// applied.
		/// </remarks>
		RebaseCommand.IInteractiveHandler2.IModifyResult EditCommitMessage(string message, CommitConfig.CleanupMode mode, char commentChar);

		string ModifyCommitMessage(string message) {
			// Should actually not be called; but do something reasonable anyway
			RebaseCommand.IInteractiveHandler2.IModifyResult result = EditCommitMessage(message == null ? "" : message, CommitConfig.CleanupMode.Strip, '#');
			return result.Message;
		}

		/// <summary>
		/// Describes the result of editing a commit message: the new message,
		/// and how it should be cleaned.
		/// </summary>
		[Sharpen.JavaName("ModifyResult")]
		public interface IModifyResult {
			/// <summary>Retrieves the new commit message.</summary>
			/// <value>the message</value>
			string Message { get; }

			/// <summary>
			/// Tells how the message returned by <see cref="RebaseCommand.IInteractiveHandler2.IModifyResult.Message"/> should be
			/// cleaned.
			/// </summary>
			/// <value>the <see cref="CommitConfig.CleanupMode"/></value>
			CommitConfig.CleanupMode CleanupMode { get; }

			/// <summary>
			/// Tells whether a Gerrit Change-Id should be computed and added to
			/// the commit message, as with
			/// <see cref="CommitCommand.SetInsertChangeId"/>.
			/// </summary>
			/// <returns>
			/// <c>true</c> if a Change-Id should be handled,
			///         <c>false</c> otherwise
			/// </returns>
			bool ShouldAddChangeId();
		}

		string RebaseCommand.IInteractiveHandler.ModifyCommitMessage(string a0) {
			return ModifyCommitMessage(a0);
		}
	}

	internal virtual PersonIdent ParseAuthor(byte[] raw) {
		if (raw.Length == 0) {
			return null;
		}
		Map<string, string> keyValueMap = new HashMap<string, string>();
		for (int p = 0; p < raw.Length; ) {
			int end = RawParseUtils.NextLF(raw, p);
			if (end == p) {
				break;
			}
			int equalsIndex = RawParseUtils.Next(raw, p, '=');
			if (equalsIndex == end) {
				break;
			}
			string key = RawParseUtils.Decode(raw, p, equalsIndex - 1);
			string value = RawParseUtils.Decode(raw, equalsIndex + 1, end - 2);
			p = end;
			keyValueMap.Put(key, value);
		}
		string name = keyValueMap.Get(GitAuthorName);
		string email = keyValueMap.Get(GitAuthorEmail);
		string time = keyValueMap.Get(GitAuthorDate);
		// the time is saved as <seconds since 1970> <timezone offset>
		int timeStart = 0;
		if (time.StartsWithOrdinal("@")) {
			//$NON-NLS-1$
			timeStart = 1;
		}
		else {
			timeStart = 0;
		}
		Instant when = Instant.OfEpochSecond(Long.ParseLong(time.SubstringTo(timeStart, time.IndexOfOrdinal(' '))));
		string tzOffsetString = time.Substring(time.IndexOfOrdinal(' ') + 1);
		int multiplier = -1;
		if (tzOffsetString[0] == '+') {
			multiplier = 1;
		}
		int hours = Integer.ParseInt(tzOffsetString.SubstringTo(1, 3));
		int minutes = Integer.ParseInt(tzOffsetString.SubstringTo(3, 5));
		// this is in format (+/-)HHMM (hours and minutes)
		ZoneOffset tz = ZoneOffset.OfHoursMinutes(hours * multiplier, minutes * multiplier);
		if (name != null && email != null) {
			return new PersonIdent(name, email, when, tz);
		}
		return null;
	}

	internal class RebaseState {
		internal readonly File repoDirectory;

		internal File dir;

		public RebaseState(File repoDirectory) {
			this.repoDirectory = repoDirectory;
		}

		public virtual File Dir {
			get {
				if (dir == null) {
					File rebaseApply = new File(repoDirectory, RebaseApply);
					if (rebaseApply.Exists()) {
						dir = rebaseApply;
					}
					else {
						File rebaseMerge = new File(repoDirectory, RebaseMerge);
						dir = rebaseMerge;
					}
				}
				return dir;
			}
		}

		/// <summary>
		/// Directory with rewritten commit hashes, usually exists if
		///         <c>RebaseCommand.preserveMerges</c> is true
		/// </summary>
		/// <value>
		/// Directory with rewritten commit hashes, usually exists if
		///         <c>RebaseCommand.preserveMerges</c> is true
		/// </value>
		public virtual File RewrittenDir => new File(Dir, Rewritten);

		public virtual string ReadFile(string name) {
			try {
				return ReadFile(Dir, name);
			}
			catch (System.IO.FileNotFoundException e) {
				if (OntoName.Equals(name)) {
					// Older JGit mistakenly wrote a file "onto-name" instead of
					// "onto_name". Try that wrong name just in case somebody
					// upgraded while a rebase started by JGit was in progress.
					File oldFile = GetFile(OntoName.Replace('_', '-'));
					if (oldFile.Exists()) {
						return ReadFile(oldFile);
					}
				}
				throw e;
			}
		}

		public virtual void CreateFile(string name, string content) {
			CreateFile(Dir, name, content);
		}

		public virtual File GetFile(string name) {
			return new File(Dir, name);
		}

		public virtual string GetPath(string name) {
			return (Dir.GetName() + "/" + name);
			//$NON-NLS-1$
		}

		internal static string ReadFile(File file) {
			byte[] content = IO.ReadFully(file);
			// strip off the last LF
			int end = RawParseUtils.PrevLF(content, content.Length);
			return RawParseUtils.Decode(content, 0, end + 1);
		}

		internal static string ReadFile(File directory, string fileName) {
			return ReadFile(new File(directory, fileName));
		}

		internal static void CreateFile(File parentDir, string name, string content) {
			File file = new File(parentDir, name);
			using (FileOutputStream fos = new FileOutputStream(file))
			{
				fos.Write(content.GetBytes(StandardCharsets.UTF_8));
				fos.Write('\n');
			}
		}

		internal static void AppendToFile(File file, string content) {
			using (FileOutputStream fos = new FileOutputStream(file, true))
			{
				fos.Write(content.GetBytes(StandardCharsets.UTF_8));
				fos.Write('\n');
			}
		}
	}
}
