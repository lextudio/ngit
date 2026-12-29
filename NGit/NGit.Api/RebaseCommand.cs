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
using IO = NGit.Util.IO;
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
using ProgressMonitor = NGit.ProgressMonitor;
using RawParseUtils = NGit.Util.RawParseUtils;
using RebaseTodoLine = NGit.RebaseTodoLine;
using Ref = NGit.Ref;
using RefAlreadyExistsException = NGit.Api.Errors.RefAlreadyExistsException;
using RefNotFoundException = NGit.Api.Errors.RefNotFoundException;
using RefUpdate = NGit.RefUpdate;
using Repository = NGit.Repository;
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

/*
 * A class used to execute a {@code Rebase} command. It has setters for all
 * supported options and arguments of this command and a {@link #call()} method
 * to finally execute the command. Each instance of this class should only be
 * used for one invocation of the command (means: one call to {@link #call()})
 *
 * @see <a
 *      href="http://www.kernel.org/pub/software/scm/git/docs/git-rebase.html"
 *      >Git documentation about Rebase</a>
 */
public class RebaseCommand : GitCommand<RebaseResult> {
	/*
	 * The name of the "rebase-merge" folder for interactive rebases.
	 */
	public const string REBASE_MERGE = "rebase-merge";

	//$NON-NLS-1$
	/*
	 * The name of the "rebase-apply" folder for non-interactive rebases.
	 */
	private const string REBASE_APPLY = "rebase-apply";

	//$NON-NLS-1$
	/*
	 * The name of the "stopped-sha" file
	 */
	public const string STOPPED_SHA = "stopped-sha";

	//$NON-NLS-1$
	private const string AUTHOR_SCRIPT = "author-script";

	//$NON-NLS-1$
	private const string DONE = "done";

	//$NON-NLS-1$
	private const string GIT_AUTHOR_DATE = "GIT_AUTHOR_DATE";

	//$NON-NLS-1$
	private const string GIT_AUTHOR_EMAIL = "GIT_AUTHOR_EMAIL";

	//$NON-NLS-1$
	private const string GIT_AUTHOR_NAME = "GIT_AUTHOR_NAME";

	//$NON-NLS-1$
	private const string GIT_REBASE_TODO = "git-rebase-todo";

	//$NON-NLS-1$
	private const string HEAD_NAME = "head-name";

	//$NON-NLS-1$
	private const string INTERACTIVE = "interactive";

	//$NON-NLS-1$
	private const string QUIET = "quiet";

	//$NON-NLS-1$
	private const string MESSAGE = "message";

	//$NON-NLS-1$
	private const string ONTO = "onto";

	//$NON-NLS-1$
	private const string ONTO_NAME = "onto_name";

	//$NON-NLS-1$
	private const string PATCH = "patch";

	//$NON-NLS-1$
	private const string REBASE_HEAD = "orig-head";

	//$NON-NLS-1$
	/* Pre git 1.7.6 file name for {@link #REBASE_HEAD}. */
	private const string REBASE_HEAD_LEGACY = "head";

	//$NON-NLS-1$
	private const string AMEND = "amend";

	//$NON-NLS-1$
	private const string MESSAGE_FIXUP = "message-fixup";

	//$NON-NLS-1$
	private const string MESSAGE_SQUASH = "message-squash";

	//$NON-NLS-1$
	private const string AUTOSTASH = "autostash";

	//$NON-NLS-1$
	private const string AUTOSTASH_MSG = "On {0}: autostash";

	//$NON-NLS-1$
	/*
	 * The folder containing the hashes of (potentially) rewritten commits when
	 * --rebase-merges is used.
	 * <p>
	 * Native git rebase --merge uses a <em>file</em> of that name to record
	 * commits to copy notes at the end of the whole rebase.
	 * </p>
	 */
	private const string REWRITTEN = "rewritten";

	//$NON-NLS-1$
	/*
	 * File containing the current commit(s) to cherry pick when --rebase-merges
	 * is used.
	 */
	private const string CURRENT_COMMIT = "current-commit";

	//$NON-NLS-1$
	private const string REFLOG_PREFIX = "rebase:";

	//$NON-NLS-1$
	/*
	 * The available operations
	 */
	public class Operation : Sharpen.Enum {
		/*
		 * Initiates rebase
		 */
		public static readonly Operation BEGIN = (Operation)new Operation().Init("BEGIN", 0);

		/*
		 * Continues after a conflict resolution
		 */
		public static readonly Operation CONTINUE = (Operation)new Operation().Init("CONTINUE", 1);

		/*
		 * Skips the "current" commit
		 */
		public static readonly Operation SKIP = (Operation)new Operation().Init("SKIP", 2);

		/*
		 * Aborts and resets the current rebase
		 */
		public static readonly Operation ABORT = (Operation)new Operation().Init("ABORT", 3);

		/*
		 * Starts processing steps
		 * @since 3.2
		 */
		public static readonly Operation PROCESS_STEPS = (Operation)new Operation().Init("PROCESS_STEPS", 4);

		private static readonly Operation[] values_ = { BEGIN, CONTINUE, SKIP, ABORT, PROCESS_STEPS };

		public static Operation[] Values() {
			return (Operation[])values_.Clone();
		}

		public static Operation ValueOf(string name) {
			return (Operation)Sharpen.Enum.ValueOf(typeof(Operation), name);
		}
	}

	private RebaseCommand.Operation operation = RebaseCommand.Operation.BEGIN;

	private RevCommit upstreamCommit;

	private string upstreamCommitName;

	private ProgressMonitor monitor = NullProgressMonitor.INSTANCE;

	private readonly RevWalk walk;

	private readonly RebaseCommand.RebaseState rebaseState;

	private RebaseCommand.InteractiveHandler interactiveHandler;

	private CommitConfig commitConfig;

	private bool stopAfterInitialization = false;

	private RevCommit newHead;

	private bool lastStepWasForward;

	private MergeStrategy strategy = MergeStrategy.RECURSIVE;

	private ContentMergeStrategy contentStrategy;

	private MergeCommand.ConflictStyle conflictStyle;

	private bool preserveMerges = false;

	/*
	 * <p>
	 * Constructor for RebaseCommand.
	 * </p>
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	protected internal RebaseCommand(Repository repo) : base(repo) {
		walk = new RevWalk(repo);
		rebaseState = new RebaseCommand.RebaseState(repo.GetDirectory());
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Executes the {@code Rebase} command with all the options and parameters
	 * collected by the setter methods of this class. Each instance of this
	 * class should only be used for one invocation of the command. Don't call
	 * this method twice on an instance.
	 */
	public override RebaseResult Call() {
		newHead = null;
		lastStepWasForward = false;
		CheckCallable();
		CheckParameters();
		commitConfig = repo.GetConfig().Get<CommitConfig>(CommitConfig.KEY);
		try {
			switch (operation.Ordinal()) {
			case 3 /* ABORT */:
				try {
					return Abort(RebaseResult.ABORTED_RESULT);
				}
				catch (System.IO.IOException ioe) {
					throw new JGitInternalException(ioe.Message, ioe);
				}
			case 4 /* PROCESS_STEPS */:
			case 2 /* SKIP */:
			case 1 /* CONTINUE */:
				string upstreamCommitId = rebaseState.ReadFile(ONTO);
				try {
					upstreamCommitName = rebaseState.ReadFile(ONTO_NAME);
				}
				catch (System.IO.FileNotFoundException e) {
					// Fall back to commit ID if file doesn't exist (e.g. rebase
					// was started by C Git)
					upstreamCommitName = upstreamCommitId;
				}
				this.upstreamCommit = walk.ParseCommit(repo.Resolve(upstreamCommitId));
				preserveMerges = rebaseState.GetRewrittenDir().IsDirectory();
				break;
			case 0 /* BEGIN */:
				AutoStash();
				if (stopAfterInitialization || !walk.IsMergedInto(walk.ParseCommit(repo.Resolve(Constants.HEAD)), upstreamCommit)) {
					Status status = Git.Wrap(repo).Status().SetIgnoreSubmodules(SubmoduleWalk.IgnoreSubmoduleMode.ALL).Call();
					if (status.HasUncommittedChanges()) {
						List<string> list = new ArrayList<string>();
						list.AddAll(status.GetUncommittedChanges());
						return RebaseResult.UncommittedChanges(list);
					}
				}
				RebaseResult res = InitFilesAndRewind();
				if (stopAfterInitialization) {
					return RebaseResult.INTERACTIVE_PREPARED_RESULT;
				}
				if (res != null) {
					if (!AutoStashApply()) {
						res = RebaseResult.STASH_APPLY_CONFLICTS_RESULT;
					}
					if (rebaseState.GetDir().Exists()) {
						FileUtils.Delete(rebaseState.GetDir(), FileUtils.RECURSIVE);
					}
					return res;
				}
				break;
			}
			if (monitor.IsCancelled()) {
				return Abort(RebaseResult.ABORTED_RESULT);
			}
			if (operation == RebaseCommand.Operation.CONTINUE) {
				newHead = ContinueRebase();
				List<RebaseTodoLine> doneLines = repo.ReadRebaseTodo(rebaseState.GetPath(DONE), true);
				RebaseTodoLine step = doneLines.Get(doneLines.Size() - 1);
				if (newHead != null && step.GetAction() != RebaseTodoLine.Action.PICK) {
					RebaseTodoLine newStep = new RebaseTodoLine(step.GetAction(), AbbreviatedObjectId.FromObjectId(newHead), step.GetShortMessage());
					RebaseResult result = ProcessStep(newStep, false);
					if (result != null) {
						return result;
					}
				}
				File amendFile = rebaseState.GetFile(AMEND);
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
					return RebaseResult.NOTHING_TO_COMMIT_RESULT;
				}
			}
			if (operation == RebaseCommand.Operation.SKIP) {
				newHead = CheckoutCurrentHead();
			}
			List<RebaseTodoLine> steps = repo.ReadRebaseTodo(rebaseState.GetPath(GIT_REBASE_TODO), false);
			if (steps.IsEmpty()) {
				return FinishRebase(walk.ParseCommit(repo.Resolve(Constants.HEAD)), false);
			}
			if (IsInteractive()) {
				interactiveHandler.PrepareSteps(steps);
				repo.WriteRebaseTodoFile(rebaseState.GetPath(GIT_REBASE_TODO), steps, false);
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
			return RebaseResult.Conflicts(cce.GetConflictingPaths());
		}
		catch (System.IO.IOException ioe) {
			throw new JGitInternalException(ioe.Message, ioe);
		}
	}

	private void AutoStash() {
		if (repo.GetConfig().GetBoolean(ConfigConstants.CONFIG_REBASE_SECTION, ConfigConstants.CONFIG_KEY_AUTOSTASH, false)) {
			string message = MessageFormat.Format(AUTOSTASH_MSG, Repository.ShortenRefName(GetHeadName(GetHead())));
			RevCommit stashCommit = Git.Wrap(repo).StashCreate().SetRef(null).SetWorkingDirectoryMessage(message).Call();
			if (stashCommit != null) {
				FileUtils.Mkdir(rebaseState.GetDir());
				rebaseState.CreateFile(AUTOSTASH, stashCommit.GetName());
			}
		}
	}

	private bool AutoStashApply() {
		bool success = true;
		if (rebaseState.GetFile(AUTOSTASH).Exists()) {
			string stash = rebaseState.ReadFile(AUTOSTASH);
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
					UpdateStashRef(commit, commit.GetAuthorIdent(), commit.GetShortMessage());
				}
			}
		}
		return success;
	}

	private void UpdateStashRef(ObjectId commitId, PersonIdent refLogIdent, string refLogMessage) {
		Ref currentRef = repo.ExactRef(Constants.R_STASH);
		RefUpdate refUpdate = repo.UpdateRef(Constants.R_STASH);
		refUpdate.SetNewObjectId(commitId);
		refUpdate.SetRefLogIdent(refLogIdent);
		refUpdate.SetRefLogMessage(refLogMessage, false);
		refUpdate.SetForceRefLog(true);
		if (currentRef != null) {
			refUpdate.SetExpectedOldObjectId(currentRef.GetObjectId());
		}
		else {
			refUpdate.SetExpectedOldObjectId(ObjectId.ZeroId());
		}
		refUpdate.ForceUpdate();
	}

	private RebaseResult ProcessStep(RebaseTodoLine step, bool shouldPick) {
		if (RebaseTodoLine.Action.COMMENT.Equals(step.GetAction())) {
			return null;
		}
		if (preserveMerges && shouldPick && (RebaseTodoLine.Action.EDIT.Equals(step.GetAction()) || RebaseTodoLine.Action.PICK.Equals(step.GetAction()))) {
			WriteRewrittenHashes();
		}
		ObjectReader or = repo.NewObjectReader();
		Collection<ObjectId> ids = or.Resolve(step.GetCommit());
		if (ids.Size() != 1) {
			throw new JGitInternalException(JGitText.Get().cannotResolveUniquelyAbbrevObjectId);
		}
		RevCommit commitToPick = walk.ParseCommit(ids.Iterator().Next());
		if (shouldPick) {
			if (monitor.IsCancelled()) {
				return RebaseResult.Result(RebaseResult.Status.STOPPED, commitToPick);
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
			string oldMessage = commitToPick.GetFullMessage();
			CommitConfig.CleanupMode mode = commitConfig.Resolve(CommitConfig.CleanupMode.DEFAULT, true);
			bool[] doChangeId = new bool[] { false };
			string newMessage = EditCommitMessage(doChangeId, oldMessage, mode, commitConfig.GetCommentChar(oldMessage));
			using (Git git = new Git(repo))
			{
				newHead = git.Commit().SetMessage(newMessage).SetAmend(true).SetNoVerify(true).SkipPrepareCommitMsgHook().SetInsertChangeId(doChangeId[0]).Call();
			}
			return null;
		case 2 /* EDIT */:
			rebaseState.CreateFile(AMEND, commitToPick.Name());
			return Stop(commitToPick, RebaseResult.Status.EDIT);
		case 5 /* COMMENT */:
			break;
		case 3 /* SQUASH */:
			isSquash = true;
			goto case 4 /* FIXUP */;
		//$FALL-THROUGH$
		case 4 /* FIXUP */:
			ResetSoftToParent();
			List<RebaseTodoLine> steps = repo.ReadRebaseTodo(rebaseState.GetPath(GIT_REBASE_TODO), false);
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
			File messageFixupFile = rebaseState.GetFile(MESSAGE_FIXUP);
			File messageSquashFile = rebaseState.GetFile(MESSAGE_SQUASH);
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
		if (interactiveHandler is RebaseCommand.InteractiveHandler2) {
			RebaseCommand.InteractiveHandler2.ModifyResult modification = ((RebaseCommand.InteractiveHandler2)interactiveHandler).EditCommitMessage(message, mode, commentChar);
			newMessage = modification.GetMessage();
			cleanup = modification.GetCleanupMode();
			if (CommitConfig.CleanupMode.DEFAULT.Equals(cleanup)) {
				cleanup = mode;
			}
			doChangeId[0] = modification.ShouldAddChangeId();
		}
		else {
			newMessage = interactiveHandler.ModifyCommitMessage(message);
			cleanup = CommitConfig.CleanupMode.STRIP;
			doChangeId[0] = false;
		}
		return CommitConfig.CleanText(newMessage, cleanup, commentChar);
	}

	private RebaseResult CherryPickCommit(RevCommit commitToPick) {
		try {
			monitor.BeginTask(MessageFormat.Format(JGitText.Get().applyingCommit, commitToPick.GetShortMessage()), ProgressMonitor.UNKNOWN);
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
			string ourCommitName = GetOurCommitName();
			using (Git git = new Git(repo))
			{
				CherryPickResult cherryPickResult = git.CherryPick().Include(commitToPick).SetOurCommitName(ourCommitName).SetReflogPrefix(REFLOG_PREFIX).SetStrategy(strategy).SetContentMergeStrategy(contentStrategy).SetConflictStyle(GetConflictStyle()).Call();
				switch (cherryPickResult.GetStatus().Ordinal()) {
				case 1 /* FAILED */:
					if (operation == RebaseCommand.Operation.BEGIN) {
						return Abort(RebaseResult.Failed(cherryPickResult.GetFailingPaths()));
					}
					return Stop(commitToPick, RebaseResult.Status.STOPPED);
				case 2 /* CONFLICTING */:
					return Stop(commitToPick, RebaseResult.Status.STOPPED);
				case 0 /* OK */:
					newHead = cherryPickResult.GetNewHead();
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
		for (int i = 1; i < commitToPick.GetParentCount(); i++) {
			otherParentsUnchanged &= newParents.Get(i).Equals(commitToPick.GetParent(i));
		}
		// If the first parent of commitToPick is the current HEAD,
		// we do a fast-forward instead of cherry-pick to avoid
		// unnecessary object rewriting
		newHead = otherParentsUnchanged ? TryFastForward(commitToPick) : null;
		lastStepWasForward = newHead != null;
		if (!lastStepWasForward) {
			ObjectId headId = GetHead().GetObjectId();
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
					bool isMerge = commitToPick.GetParentCount() > 1;
					string ourCommitName = GetOurCommitName();
					CherryPickCommand pickCommand = git.CherryPick().Include(commitToPick).SetOurCommitName(ourCommitName).SetReflogPrefix(REFLOG_PREFIX).SetStrategy(strategy).SetContentMergeStrategy(contentStrategy).SetConflictStyle(GetConflictStyle());
					if (isMerge) {
						pickCommand.SetMainlineParentNumber(1);
						// We write a MERGE_HEAD and later commit explicitly
						pickCommand.SetNoCommit(true);
						WriteMergeInfo(commitToPick, newParents);
					}
					CherryPickResult cherryPickResult = pickCommand.Call();
					switch (cherryPickResult.GetStatus().Ordinal()) {
					case 1 /* FAILED */:
						if (operation == RebaseCommand.Operation.BEGIN) {
							return Abort(RebaseResult.Failed(cherryPickResult.GetFailingPaths()));
						}
						return Stop(commitToPick, RebaseResult.Status.STOPPED);
					case 2 /* CONFLICTING */:
						return Stop(commitToPick, RebaseResult.Status.STOPPED);
					case 0 /* OK */:
						if (isMerge) {
							// Commit the merge (setup above using
							// writeMergeInfo())
							CommitCommand commit = git.Commit();
							commit.SetAuthor(commitToPick.GetAuthorIdent());
							commit.SetReflogComment(REFLOG_PREFIX + " " + commitToPick.GetShortMessage());
							newHead = commit.Call();
						}
						else {
							newHead = cherryPickResult.GetNewHead();
						}
						break;
					}
				}
				else {
					// Use the merge strategy to redo merges, which had some of
					// their non-first parents rewritten
					MergeCommand merge = git.Merge().SetFastForward(MergeCommand.FastForwardMode.NO_FF).SetProgressMonitor(monitor).SetStrategy(strategy).SetContentMergeStrategy(contentStrategy).SetConflictStyle(GetConflictStyle()).SetCommit(false);
					for (int i = 1; i < commitToPick.GetParentCount(); i++) {
						merge.Include(newParents.Get(i));
					}
					MergeResult mergeResult = merge.Call();
					if (mergeResult.GetMergeStatus().IsSuccessful()) {
						CommitCommand commit = git.Commit();
						commit.SetAuthor(commitToPick.GetAuthorIdent());
						commit.SetMessage(commitToPick.GetFullMessage());
						commit.SetReflogComment(REFLOG_PREFIX + " " + commitToPick.GetShortMessage());
						newHead = commit.Call();
					}
					else {
						if (operation == RebaseCommand.Operation.BEGIN && mergeResult.GetMergeStatus() == MergeResult.MergeStatus.FAILED) {
							return Abort(RebaseResult.Failed(mergeResult.GetFailingPaths()));
						}
						return Stop(commitToPick, RebaseResult.Status.STOPPED);
					}
				}
			}
		}
		return null;
	}

	// Prepare MERGE_HEAD and message for the next commit
	private void WriteMergeInfo(RevCommit commitToPick, List<RevCommit> newParents) {
		repo.WriteMergeHeads(newParents.SubList(1, newParents.Size()));
		repo.WriteMergeCommitMsg(commitToPick.GetFullMessage());
	}

	// Get the rewritten equivalents for the parents of the given commit
	private List<RevCommit> GetNewParents(RevCommit commitToPick) {
		List<RevCommit> newParents = new ArrayList<RevCommit>();
		for (int p = 0; p < commitToPick.GetParentCount(); p++) {
			string parentHash = commitToPick.GetParent(p).GetName();
			if (!(new File(rebaseState.GetRewrittenDir(), parentHash)).Exists()) {
				newParents.Add(commitToPick.GetParent(p));
			}
			else {
				string newParent = RebaseCommand.RebaseState.ReadFile(rebaseState.GetRewrittenDir(), parentHash);
				if (newParent.Length == 0) {
					newParents.Add(walk.ParseCommit(repo.Resolve(Constants.HEAD)));
				}
				else {
					newParents.Add(walk.ParseCommit(ObjectId.FromString(newParent)));
				}
			}
		}
		return newParents;
	}

	private void WriteCurrentCommit(RevCommit commit) {
		RebaseCommand.RebaseState.AppendToFile(rebaseState.GetFile(CURRENT_COMMIT), commit.Name());
	}

	private void WriteRewrittenHashes() {
		File currentCommitFile = rebaseState.GetFile(CURRENT_COMMIT);
		if (!currentCommitFile.Exists()) {
			return;
		}
		ObjectId headId = GetHead().GetObjectId();
		// getHead() checks for null
		System.Diagnostics.Debug.Assert(headId != null);
		string head = headId.GetName();
		string currentCommits = rebaseState.ReadFile(CURRENT_COMMIT);
		foreach (string current in currentCommits.SplitRegex("\n")) {
			RebaseCommand.RebaseState.CreateFile(rebaseState.GetRewrittenDir(), current, head);
		}
		FileUtils.Delete(currentCommitFile);
	}

	private RebaseResult FinishRebase(RevCommit finalHead, bool lastStepIsForward) {
		string headName = rebaseState.ReadFile(HEAD_NAME);
		UpdateHead(headName, finalHead, upstreamCommit);
		bool unstashSuccessful = AutoStashApply();
		GetRepository().AutoGC(monitor);
		FileUtils.Delete(rebaseState.GetDir(), FileUtils.RECURSIVE);
		if (!unstashSuccessful) {
			return RebaseResult.STASH_APPLY_CONFLICTS_RESULT;
		}
		if (lastStepIsForward || finalHead == null) {
			return RebaseResult.FAST_FORWARD_RESULT;
		}
		return RebaseResult.OK_RESULT;
	}

	private void CheckSteps(List<RebaseTodoLine> steps) {
		if (steps.IsEmpty()) {
			return;
		}
		if (RebaseTodoLine.Action.SQUASH.Equals(steps.Get(0).GetAction()) || RebaseTodoLine.Action.FIXUP.Equals(steps.Get(0).GetAction())) {
			if (!rebaseState.GetFile(DONE).Exists() || rebaseState.ReadFile(DONE).TrimAscii().Length == 0) {
				throw new InvalidRebaseStepException(MessageFormat.Format(JGitText.Get().cannotSquashFixupWithoutPreviousCommit, steps.Get(0).GetAction().Name()));
			}
		}
	}

	private RevCommit DoSquashFixup(bool isSquash, RevCommit commitToPick, bool isLast, File messageFixup, File messageSquash) {
		if (!messageSquash.Exists()) {
			// init squash/fixup sequence
			ObjectId headId = repo.Resolve(Constants.HEAD);
			RevCommit previousCommit = walk.ParseCommit(headId);
			InitializeSquashFixupFile(MESSAGE_SQUASH, previousCommit.GetFullMessage());
			if (!isSquash) {
				rebaseState.CreateFile(MESSAGE_FIXUP, previousCommit.GetFullMessage());
			}
		}
		string currSquashMessage = rebaseState.ReadFile(MESSAGE_SQUASH);
		int count = ParseSquashFixupSequenceCount(currSquashMessage) + 1;
		string content = ComposeSquashMessage(isSquash, commitToPick, currSquashMessage, count);
		rebaseState.CreateFile(MESSAGE_SQUASH, content);
		return SquashIntoPrevious(!messageFixup.Exists(), isLast);
	}

	private void ResetSoftToParent() {
		Ref @ref = repo.ExactRef(Constants.ORIG_HEAD);
		ObjectId orig_head = @ref == null ? null : @ref.GetObjectId();
		try {
			using (Git git = Git.Wrap(repo))
			{
				// we have already committed the cherry-picked commit.
				// what we need is to have changes introduced by this
				// commit to be on the index
				// resetting is a workaround
				git.Reset().SetMode(ResetCommand.ResetType.SOFT).SetRef("HEAD~1").Call();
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
			commitMessage = rebaseState.ReadFile(MESSAGE_SQUASH);
		}
		else {
			commitMessage = rebaseState.ReadFile(MESSAGE_FIXUP);
		}
		using (Git git = new Git(repo))
		{
			if (isLast) {
				bool[] doChangeId = new bool[] { false };
				if (sequenceContainsSquash) {
					char commentChar = commitMessage[0];
					commitMessage = EditCommitMessage(doChangeId, commitMessage, CommitConfig.CleanupMode.STRIP, commentChar);
				}
				retNewHead = git.Commit().SetMessage(commitMessage).SetAmend(true).SetNoVerify(true).SkipPrepareCommitMsgHook().SetInsertChangeId(doChangeId[0]).Call();
				rebaseState.GetFile(MESSAGE_SQUASH).Delete();
				rebaseState.GetFile(MESSAGE_FIXUP).Delete();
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
		string newMessage = commitToPick.GetFullMessage();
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
			if (commitConfig.IsAutoCommentChar()) {
				// Figure out a new comment character taking into account the
				// new message
				string cleaned = CommitConfig.CleanText(currentMessage, CommitConfig.CleanupMode.STRIP, commentChar) + '\n' + newMessage;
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

	/*
	 * Parse the count from squashed commit messages
	 *
	 * @param currSquashMessage
	 *            the squashed commit message to be parsed
	 * @return the count of squashed messages in the given string
	 */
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

	private string GetOurCommitName() {
		// If onto is different from upstream, this should say "onto", but
		// RebaseCommand doesn't support a different "onto" at the moment.
		string ourCommitName = "Upstream, based on " + Repository.ShortenRefName(upstreamCommitName);
		return ourCommitName;
	}

	private void UpdateHead(string headName, RevCommit aNewHead, RevCommit onto) {
		// point the previous head (if any) to the new commit
		if (headName.StartsWithOrdinal(Constants.R_REFS)) {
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
			rup = repo.UpdateRef(Constants.HEAD);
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
		ObjectId headTree = repo.Resolve(Constants.HEAD + "^{tree}");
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
				List<string> fileList = dco.GetToBeDeleted();
				foreach (string filePath in fileList) {
					File fileToDelete = new File(repo.GetWorkTree(), filePath);
					if (repo.GetFS().Exists(fileToDelete)) {
						FileUtils.Delete(fileToDelete, FileUtils.RECURSIVE | FileUtils.RETRY);
					}
				}
			}
		}
		finally {
			dc.Unlock();
		}
		using (RevWalk rw = new RevWalk(repo))
		{
			RevCommit commit = rw.ParseCommit(repo.Resolve(Constants.HEAD));
			return commit;
		}
	}

	/*
	 * @return the commit if we had to do a commit, otherwise null
	 * @throws GitAPIException
	 *             if JGit API failed
	 * @throws IOException
	 *             if an IO error occurred
	 */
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
			treeWalk.SetRecursive(true);
			treeWalk.AddTree(new DirCacheIterator(dc));
			ObjectId id = repo.Resolve(Constants.HEAD + "^{tree}");
			//$NON-NLS-1$
			if (id == null) {
				throw new NoHeadException(JGitText.Get().cannotRebaseWithoutCurrentHead);
			}
			treeWalk.AddTree(id);
			treeWalk.SetFilter(TreeFilter.ANY_DIFF);
			needsCommit = treeWalk.Next();
		}
		if (needsCommit) {
			using (Git git = new Git(repo))
			{
				CommitCommand commit = git.Commit();
				commit.SetMessage(rebaseState.ReadFile(MESSAGE));
				commit.SetAuthor(ParseAuthor());
				commit.SetCleanupMode(commitConfig.Resolve(CommitConfig.CleanupMode.DEFAULT, false));
				return commit.Call();
			}
		}
		return null;
	}

	private PersonIdent ParseAuthor() {
		File authorScriptFile = rebaseState.GetFile(AUTHOR_SCRIPT);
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
		PersonIdent author = commitToPick.GetAuthorIdent();
		string authorScript = ToAuthorScript(author);
		rebaseState.CreateFile(AUTHOR_SCRIPT, authorScript);
		rebaseState.CreateFile(MESSAGE, commitToPick.GetFullMessage());
		if (commitToPick.GetParentCount() > 0) {
			ByteArrayOutputStream bos = new ByteArrayOutputStream();
			using (DiffFormatter df = new DiffFormatter(bos))
			{
				df.SetRepository(repo);
				df.Format(commitToPick.GetParent(0), commitToPick);
			}
			rebaseState.CreateFile(PATCH, Strings.New(bos.ToByteArray(), StandardCharsets.UTF_8));
		}
		else {
			rebaseState.CreateFile(PATCH, "");
			//$NON-NLS-1$
		}
		rebaseState.CreateFile(STOPPED_SHA, repo.NewObjectReader().Abbreviate(commitToPick).Name());
		// Remove cherry pick state file created by CherryPickCommand, it's not
		// needed for rebase
		repo.WriteCherryPickHead(null);
		return RebaseResult.Result(status, commitToPick);
	}

	internal virtual string ToAuthorScript(PersonIdent author) {
		StringBuilder sb = new StringBuilder(100);
		sb.Append(GIT_AUTHOR_NAME);
		sb.Append("='");
		//$NON-NLS-1$
		sb.Append(author.GetName());
		sb.Append("'\n");
		//$NON-NLS-1$
		sb.Append(GIT_AUTHOR_EMAIL);
		sb.Append("='");
		//$NON-NLS-1$
		sb.Append(author.GetEmailAddress());
		sb.Append("'\n");
		//$NON-NLS-1$
		// the command line uses the "external String"
		// representation for date and timezone
		sb.Append(GIT_AUTHOR_DATE);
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

	/*
	 * Removes the number of lines given in the parameter from the
	 * <code>git-rebase-todo</code> file but preserves comments and other lines
	 * that can not be parsed as steps
	 *
	 * @param numSteps
	 *            number of steps to remove
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private void PopSteps(int numSteps) {
		if (numSteps == 0) {
			return;
		}
		List<RebaseTodoLine> todoLines = new ArrayList<RebaseTodoLine>();
		List<RebaseTodoLine> poppedLines = new ArrayList<RebaseTodoLine>();
		foreach (RebaseTodoLine line in repo.ReadRebaseTodo(rebaseState.GetPath(GIT_REBASE_TODO), true)) {
			if (poppedLines.Size() >= numSteps || RebaseTodoLine.Action.COMMENT.Equals(line.GetAction())) {
				todoLines.Add(line);
			}
			else {
				poppedLines.Add(line);
			}
		}
		repo.WriteRebaseTodoFile(rebaseState.GetPath(GIT_REBASE_TODO), todoLines, false);
		if (!poppedLines.IsEmpty()) {
			repo.WriteRebaseTodoFile(rebaseState.GetPath(DONE), poppedLines, true);
		}
	}

	private RebaseResult InitFilesAndRewind() {
		// we need to store everything into files so that we can implement
		// --skip, --continue, and --abort
		Ref head = GetHead();
		ObjectId headId = head.GetObjectId();
		if (headId == null) {
			throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().refNotResolved, Constants.HEAD));
		}
		string headName = GetHeadName(head);
		RevCommit headCommit = walk.LookupCommit(headId);
		RevCommit upstream = walk.LookupCommit(upstreamCommit.GetId());
		if (!IsInteractive() && walk.IsMergedInto(upstream, headCommit)) {
			return RebaseResult.UP_TO_DATE_RESULT;
		}
		else if (!IsInteractive() && walk.IsMergedInto(headCommit, upstream)) {
			// head is already merged into upstream, fast-forward
			monitor.BeginTask(MessageFormat.Format(JGitText.Get().resettingHead, upstreamCommit.GetShortMessage()), ProgressMonitor.UNKNOWN);
			CheckoutCommit(headName, upstreamCommit);
			monitor.EndTask();
			UpdateHead(headName, upstreamCommit, upstream);
			return RebaseResult.FAST_FORWARD_RESULT;
		}
		monitor.BeginTask(JGitText.Get().obtainingCommitsForCherryPick, ProgressMonitor.UNKNOWN);
		// create the folder for the meta information
		FileUtils.Mkdir(rebaseState.GetDir(), true);
		repo.WriteOrigHead(headId);
		rebaseState.CreateFile(REBASE_HEAD, headId.Name());
		rebaseState.CreateFile(REBASE_HEAD_LEGACY, headId.Name());
		rebaseState.CreateFile(HEAD_NAME, headName);
		rebaseState.CreateFile(ONTO, upstreamCommit.Name());
		rebaseState.CreateFile(ONTO_NAME, upstreamCommitName);
		if (IsInteractive() || preserveMerges) {
			// --preserve-merges is an interactive mode for native git. Without
			// this, native git rebase --continue after a conflict would fall
			// into merge mode.
			rebaseState.CreateFile(INTERACTIVE, "");
			//$NON-NLS-1$
		}
		rebaseState.CreateFile(QUIET, "");
		//$NON-NLS-1$
		ArrayList<RebaseTodoLine> toDoSteps = new ArrayList<RebaseTodoLine>();
		toDoSteps.Add(new RebaseTodoLine("# Created by EGit: rebasing " + headId.Name() + " onto " + upstreamCommit.Name()));
		//$NON-NLS-1$
		// determine the commits to be applied
		List<RevCommit> cherryPickList = CalculatePickList(headCommit);
		ObjectReader reader = walk.GetObjectReader();
		foreach (RevCommit commit in cherryPickList) {
			toDoSteps.Add(new RebaseTodoLine(RebaseTodoLine.Action.PICK, reader.Abbreviate(commit), commit.GetShortMessage()));
		}
		repo.WriteRebaseTodoFile(rebaseState.GetPath(GIT_REBASE_TODO), toDoSteps, false);
		monitor.EndTask();
		// we rewind to the upstream commit
		monitor.BeginTask(MessageFormat.Format(JGitText.Get().rewinding, upstreamCommit.GetShortMessage()), ProgressMonitor.UNKNOWN);
		bool checkoutOk = false;
		try {
			checkoutOk = CheckoutCommit(headName, upstreamCommit);
		}
		finally {
			if (!checkoutOk) {
				FileUtils.Delete(rebaseState.GetDir(), FileUtils.RECURSIVE);
			}
		}
		monitor.EndTask();
		return null;
	}

	private List<RevCommit> CalculatePickList(RevCommit headCommit) {
		List<RevCommit> cherryPickList = new ArrayList<RevCommit>();
		using (RevWalk r = new RevWalk(repo))
		{
			r.Sort(RevSort.TOPO_KEEP_BRANCH_TOGETHER, true);
			r.Sort(RevSort.COMMIT_TIME_DESC, true);
			r.MarkUninteresting(r.LookupCommit(upstreamCommit));
			r.MarkStart(r.LookupCommit(headCommit));
			Iterator<RevCommit> commitsToUse = r.Iterator();
			while (commitsToUse.HasNext()) {
				RevCommit commit = commitsToUse.Next();
				if (preserveMerges || commit.GetParentCount() <= 1) {
					cherryPickList.Add(commit);
				}
			}
		}
		Collections.Reverse(cherryPickList);
		if (preserveMerges) {
			// When preserving merges we only rewrite commits which have at
			// least one parent that is itself rewritten (or a merge base)
			File rewrittenDir = rebaseState.GetRewrittenDir();
			FileUtils.Mkdir(rewrittenDir, false);
			walk.Reset();
			walk.SetRevFilter(RevFilter.MERGE_BASE);
			walk.MarkStart(upstreamCommit);
			walk.MarkStart(headCommit);
			RevCommit @base;
			while ((@base = walk.Next()) != null) {
				RebaseCommand.RebaseState.CreateFile(rewrittenDir, @base.GetName(), upstreamCommit.GetName());
			}
			Iterator<RevCommit> iterator = cherryPickList.Iterator();
			while (iterator.HasNext()) {
				RevCommit commit = iterator.Next();
				int nOfParents = commit.GetParentCount();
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

	private static string GetHeadName(Ref head) {
		string headName;
		if (head.IsSymbolic()) {
			headName = head.GetTarget().GetName();
		}
		else {
			ObjectId headId = head.GetObjectId();
			// the callers are checking this already
			System.Diagnostics.Debug.Assert(headId != null);
			headName = headId.GetName();
		}
		return headName;
	}

	private Ref GetHead() {
		Ref head = repo.ExactRef(Constants.HEAD);
		if (head == null || head.GetObjectId() == null) {
			throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().refNotResolved, Constants.HEAD));
		}
		return head;
	}

	private bool IsInteractive() {
		return interactiveHandler != null;
	}

	/*
	 * Check if we can fast-forward and returns the new head if it is possible
	 *
	 * @param newCommit
	 *            a {@link org.eclipse.jgit.revwalk.RevCommit} object to check
	 *            if we can fast-forward to.
	 * @return the new head, or null
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @throws org.eclipse.jgit.api.errors.GitAPIException
	 *             if a JGit API exception occurred
	 */
	public virtual RevCommit TryFastForward(RevCommit newCommit) {
		Ref head = GetHead();
		ObjectId headId = head.GetObjectId();
		if (headId == null) {
			throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().refNotResolved, Constants.HEAD));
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
		foreach (RevCommit parentCommit in newCommit.GetParents()) {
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
			if (headName.StartsWithOrdinal(Constants.R_HEADS)) {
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
		if (this.operation == RebaseCommand.Operation.PROCESS_STEPS) {
			if (rebaseState.GetFile(DONE).Exists()) {
				throw new WrongRepositoryStateException(MessageFormat.Format(JGitText.Get().wrongRepositoryState, repo.GetRepositoryState().Name()));
			}
		}
		if (this.operation != RebaseCommand.Operation.BEGIN) {
			// these operations are only possible while in a rebasing state
			switch (repo.GetRepositoryState().Ordinal()) {
			case 12 /* REBASING_INTERACTIVE */:
			case 8 /* REBASING */:
			case 9 /* REBASING_REBASING */:
			case 11 /* REBASING_MERGE */:
				break;
			default:
				throw new WrongRepositoryStateException(MessageFormat.Format(JGitText.Get().wrongRepositoryState, repo.GetRepositoryState().Name()));
			}
		}
		else {
			switch (repo.GetRepositoryState().Ordinal()) {
			case 1 /* SAFE */:
				if (this.upstreamCommit == null) {
					throw new JGitInternalException(MessageFormat.Format(JGitText.Get().missingRequiredParameter, "upstream"));
				}
				//$NON-NLS-1$
				return;
			default:
				throw new WrongRepositoryStateException(MessageFormat.Format(JGitText.Get().wrongRepositoryState, repo.GetRepositoryState().Name()));
			}
		}
	}

	private RebaseResult Abort(RebaseResult result) {
		ObjectId origHead = GetOriginalHead();
		try {
			string commitId = origHead != null ? origHead.Name() : null;
			monitor.BeginTask(MessageFormat.Format(JGitText.Get().abortingRebase, commitId), ProgressMonitor.UNKNOWN);
			DirCacheCheckout dco;
			if (commitId == null) {
				throw new JGitInternalException(JGitText.Get().abortingRebaseFailedNoOrigHead);
			}
			ObjectId id = repo.Resolve(commitId);
			RevCommit commit = walk.ParseCommit(id);
			if (result.GetStatus().Equals(RebaseResult.Status.FAILED)) {
				RevCommit head = walk.ParseCommit(repo.Resolve(Constants.HEAD));
				dco = new DirCacheCheckout(repo, head.GetTree(), repo.LockDirCache(), commit.GetTree());
			}
			else {
				dco = new DirCacheCheckout(repo, repo.LockDirCache(), commit.GetTree());
			}
			dco.SetFailOnConflict(false);
			dco.Checkout();
			walk.Close();
		}
		finally {
			monitor.EndTask();
		}
		try {
			string headName = rebaseState.ReadFile(HEAD_NAME);
			monitor.BeginTask(MessageFormat.Format(JGitText.Get().resettingHead, headName), ProgressMonitor.UNKNOWN);
			RefUpdate.Result res = null;
			RefUpdate refUpdate = repo.UpdateRef(Constants.HEAD, false);
			refUpdate.SetRefLogMessage("rebase: aborting", false);
			//$NON-NLS-1$
			if (headName.StartsWithOrdinal(Constants.R_REFS)) {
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
			FileUtils.Delete(rebaseState.GetDir(), FileUtils.RECURSIVE);
			repo.WriteCherryPickHead(null);
			repo.WriteMergeHeads((List<ObjectId>)null);
			if (!unstashSuccessful) {
				return RebaseResult.STASH_APPLY_CONFLICTS_RESULT;
			}
			return result;
		}
		finally {
			monitor.EndTask();
		}
	}

	private ObjectId GetOriginalHead() {
		try {
			return ObjectId.FromString(rebaseState.ReadFile(REBASE_HEAD));
		}
		catch (System.IO.FileNotFoundException e) {
			try {
				return ObjectId.FromString(rebaseState.ReadFile(REBASE_HEAD_LEGACY));
			}
			catch (System.IO.FileNotFoundException ex) {
				return repo.ReadOrigHead();
			}
		}
	}

	private bool CheckoutCommit(string headName, RevCommit commit) {
		try {
			RevCommit head = walk.ParseCommit(repo.Resolve(Constants.HEAD));
			DirCacheCheckout dco = new DirCacheCheckout(repo, head.GetTree(), repo.LockDirCache(), commit.GetTree());
			dco.SetFailOnConflict(true);
			dco.SetProgressMonitor(monitor);
			try {
				dco.Checkout();
			}
			catch (global::NGit.Errors.CheckoutConflictException cce) {
				throw new CheckoutConflictException(dco.GetConflicts(), cce);
			}
			// update the HEAD
			RefUpdate refUpdate = repo.UpdateRef(Constants.HEAD, true);
			refUpdate.SetExpectedOldObjectId(head);
			refUpdate.SetNewObjectId(commit);
			refUpdate.SetRefLogMessage("checkout: moving from " + Repository.ShortenRefName(headName) + " to " + commit.GetName(), false);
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

	/*
	 * Set upstream {@code RevCommit}
	 *
	 * @param upstream
	 *            the upstream commit
	 * @return {@code this}
	 */
	public virtual RebaseCommand SetUpstream(RevCommit upstream) {
		this.upstreamCommit = upstream;
		this.upstreamCommitName = upstream.Name();
		return this;
	}

	/*
	 * Set the upstream commit
	 *
	 * @param upstream
	 *            id of the upstream commit
	 * @return {@code this}
	 */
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

	/*
	 * Set the upstream branch
	 *
	 * @param upstream
	 *            the name of the upstream branch
	 * @return {@code this}
	 * @throws org.eclipse.jgit.api.errors.RefNotFoundException
	 *             if {@code upstream} Ref couldn't be resolved
	 */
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

	/*
	 * Optionally override the name of the upstream. If this is used, it has to
	 * come after any {@link #setUpstream} call.
	 *
	 * @param upstreamName
	 *            the name which will be used to refer to upstream in conflicts
	 * @return {@code this}
	 */
	public virtual RebaseCommand SetUpstreamName(string upstreamName) {
		if (upstreamCommit == null) {
			throw new System.InvalidOperationException("setUpstreamName must be called after setUpstream.");
			//$NON-NLS-1$
		}
		this.upstreamCommitName = upstreamName;
		return this;
	}

	/*
	 * Set the operation to execute during rebase
	 *
	 * @param operation
	 *            the operation to perform
	 * @return {@code this}
	 */
	public virtual RebaseCommand SetOperation(RebaseCommand.Operation operation) {
		this.operation = operation;
		return this;
	}

	/*
	 * Set progress monitor
	 *
	 * @param monitor
	 *            a progress monitor
	 * @return this instance
	 */
	public virtual RebaseCommand SetProgressMonitor(ProgressMonitor monitor) {
		if (monitor == null) {
			monitor = NullProgressMonitor.INSTANCE;
		}
		this.monitor = monitor;
		return this;
	}

	/*
	 * Enable interactive rebase
	 * <p>
	 * Does not stop after initialization of interactive rebase. This is
	 * equivalent to
	 * {@link org.eclipse.jgit.api.RebaseCommand#runInteractively(InteractiveHandler, boolean)
	 * runInteractively(handler, false)};
	 * </p>
	 *
	 * @param handler
	 *            the
	 *            {@link org.eclipse.jgit.api.RebaseCommand.InteractiveHandler}
	 *            to use
	 * @return this
	 */
	public virtual RebaseCommand RunInteractively(RebaseCommand.InteractiveHandler handler) {
		return RunInteractively(handler, false);
	}

	/*
	 * Enable interactive rebase
	 * <p>
	 * If stopAfterRebaseInteractiveInitialization is {@code true} the rebase
	 * stops after initialization of interactive rebase returning
	 * {@link org.eclipse.jgit.api.RebaseResult#INTERACTIVE_PREPARED_RESULT}
	 * </p>
	 *
	 * @param handler
	 *            the
	 *            {@link org.eclipse.jgit.api.RebaseCommand.InteractiveHandler}
	 *            to use
	 * @param stopAfterRebaseInteractiveInitialization
	 *            if {@code true} the rebase stops after initialization
	 * @return this instance
	 * @since 3.2
	 */
	public virtual RebaseCommand RunInteractively(RebaseCommand.InteractiveHandler handler, bool stopAfterRebaseInteractiveInitialization) {
		this.stopAfterInitialization = stopAfterRebaseInteractiveInitialization;
		this.interactiveHandler = handler;
		return this;
	}

	/*
	 * Set the <code>MergeStrategy</code>.
	 *
	 * @param strategy
	 *            The merge strategy to use during this rebase operation.
	 * @return {@code this}
	 * @since 3.4
	 */
	public virtual RebaseCommand SetStrategy(MergeStrategy strategy) {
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
	public virtual RebaseCommand SetContentMergeStrategy(ContentMergeStrategy strategy) {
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
	public virtual RebaseCommand SetConflictStyle(MergeCommand.ConflictStyle conflictStyle) {
		this.conflictStyle = conflictStyle;
		return this;
	}

	private MergeCommand.ConflictStyle GetConflictStyle() {
		return conflictStyle != null ? conflictStyle : repo.GetConfig().GetEnum<MergeCommand.ConflictStyle>(ConfigConstants.CONFIG_MERGE_SECTION, null, ConfigConstants.CONFIG_KEY_CONFLICTSTYLE, MergeCommand.ConflictStyle.MERGE);
	}

	/*
	 * Whether to preserve merges during rebase
	 *
	 * @param preserve
	 *            {@code true} to re-create merges during rebase. Defaults to
	 *            {@code false}, a flattening rebase.
	 * @return {@code this}
	 * @since 3.5
	 */
	public virtual RebaseCommand SetPreserveMerges(bool preserve) {
		this.preserveMerges = preserve;
		return this;
	}

	/*
	 * Allows to configure the interactive rebase process steps and to modify
	 * commit messages.
	 */
	public interface InteractiveHandler {
		/*
		 * Callback API to modify the initial list of interactive rebase steps.
		 *
		 * @param steps
		 *            initial configuration of interactive rebase
		 */
		void PrepareSteps(List<RebaseTodoLine> steps);

		/*
		 * Used for editing commit message on REWORD or SQUASH.
		 *
		 * @param message
		 *            existing commit message
		 * @return new commit message
		 */
		string ModifyCommitMessage(string message);
	}

	/*
	 * Extends {@link InteractiveHandler} with an enhanced callback for editing
	 * commit messages.
	 *
	 * @since 6.1
	 */
	public interface InteractiveHandler2 : RebaseCommand.InteractiveHandler {
		/*
		 * Callback API for editing a commit message on REWORD or SQUASH.
		 * <p>
		 * The callback gets the comment character currently set, and the
		 * clean-up mode. It can use this information when presenting the
		 * message to the user, and it also has the possibility to clean the
		 * message itself (in which case the returned {@link ModifyResult}
		 * should have {@link CleanupMode#VERBATIM} set lest JGit cleans the
		 * message again). It can also override the initial clean-up mode by
		 * returning clean-up mode other than {@link CleanupMode#DEFAULT}. If it
		 * does return {@code DEFAULT}, the passed-in {@code mode} will be
		 * applied.
		 * </p>
		 *
		 * @param message
		 *            existing commit message
		 * @param mode
		 *            {@link CleanupMode} currently set
		 * @param commentChar
		 *            comment character used
		 * @return a {@link ModifyResult}
		 */
		RebaseCommand.InteractiveHandler2.ModifyResult EditCommitMessage(string message, CommitConfig.CleanupMode mode, char commentChar);

		string ModifyCommitMessage(string message) {
			// Should actually not be called; but do something reasonable anyway
			RebaseCommand.InteractiveHandler2.ModifyResult result = EditCommitMessage(message == null ? "" : message, CommitConfig.CleanupMode.STRIP, '#');
			return result.GetMessage();
		}

		/*
		 * Describes the result of editing a commit message: the new message,
		 * and how it should be cleaned.
		 */
		public interface ModifyResult {
			/*
			 * Retrieves the new commit message.
			 *
			 * @return the message
			 */
			string GetMessage();

			/*
			 * Tells how the message returned by {@link #getMessage()} should be
			 * cleaned.
			 *
			 * @return the {@link CleanupMode}
			 */
			CommitConfig.CleanupMode GetCleanupMode();

			/*
			 * Tells whether a Gerrit Change-Id should be computed and added to
			 * the commit message, as with
			 * {@link CommitCommand#setInsertChangeId(boolean)}.
			 *
			 * @return {@code true} if a Change-Id should be handled,
			 *         {@code false} otherwise
			 */
			bool ShouldAddChangeId();
		}

		string RebaseCommand.InteractiveHandler.ModifyCommitMessage(string a0) {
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
		string name = keyValueMap.Get(GIT_AUTHOR_NAME);
		string email = keyValueMap.Get(GIT_AUTHOR_EMAIL);
		string time = keyValueMap.Get(GIT_AUTHOR_DATE);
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

		public virtual File GetDir() {
			if (dir == null) {
				File rebaseApply = new File(repoDirectory, REBASE_APPLY);
				if (rebaseApply.Exists()) {
					dir = rebaseApply;
				}
				else {
					File rebaseMerge = new File(repoDirectory, REBASE_MERGE);
					dir = rebaseMerge;
				}
			}
			return dir;
		}

		/*
		 * @return Directory with rewritten commit hashes, usually exists if
		 *         {@link RebaseCommand#preserveMerges} is true
		 **/
		public virtual File GetRewrittenDir() {
			return new File(GetDir(), REWRITTEN);
		}

		public virtual string ReadFile(string name) {
			try {
				return ReadFile(GetDir(), name);
			}
			catch (System.IO.FileNotFoundException e) {
				if (ONTO_NAME.Equals(name)) {
					// Older JGit mistakenly wrote a file "onto-name" instead of
					// "onto_name". Try that wrong name just in case somebody
					// upgraded while a rebase started by JGit was in progress.
					File oldFile = GetFile(ONTO_NAME.Replace('_', '-'));
					if (oldFile.Exists()) {
						return ReadFile(oldFile);
					}
				}
				throw e;
			}
		}

		public virtual void CreateFile(string name, string content) {
			CreateFile(GetDir(), name, content);
		}

		public virtual File GetFile(string name) {
			return new File(GetDir(), name);
		}

		public virtual string GetPath(string name) {
			return (GetDir().GetName() + "/" + name);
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
