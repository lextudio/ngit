/*
 * Copyright (C) 2010, Christian Halstrick <christian.halstrick@sap.com>
 * Copyright (C) 2010, 2014, Stefan Lay <stefan.lay@sap.com>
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
using AnyObjectId = NGit.AnyObjectId;
using CheckoutConflictException = NGit.Errors.CheckoutConflictException;
using CommitConfig = NGit.CommitConfig;
using ConcurrentRefUpdateException = NGit.Api.Errors.ConcurrentRefUpdateException;
using Config = NGit.Config;
using Constants = NGit.Constants;
using ContentMergeStrategy = NGit.Merge.ContentMergeStrategy;
using DirCacheCheckout = NGit.Dircache.DirCacheCheckout;
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using InvalidMergeHeadsException = NGit.Api.Errors.InvalidMergeHeadsException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using MergeConfig = NGit.Merge.MergeConfig;
using MergeMessageFormatter = NGit.Merge.MergeMessageFormatter;
using MergeStrategy = NGit.Merge.MergeStrategy;
using Merger = NGit.Merge.Merger;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using RefUpdate = NGit.RefUpdate;
using Repository = NGit.Repository;
using ResolveMerger = NGit.Merge.ResolveMerger;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using RevWalkUtils = NGit.Revwalk.RevWalkUtils;
using SquashMessageFormatter = NGit.Merge.SquashMessageFormatter;
using StringUtils = NGit.Util.StringUtils;
using WorkingTreeModifiedEvent = NGit.Events.WorkingTreeModifiedEvent;
using WorkingTreeModifiedListener = NGit.Events.WorkingTreeModifiedListener;

/*
 * A class used to execute a {@code Merge} command. It has setters for all
 * supported options and arguments of this command and a {@link #call()} method
 * to finally execute the command. Each instance of this class should only be
 * used for one invocation of the command (means: one call to {@link #call()})
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-merge.html"
 *      >Git documentation about Merge</a>
 */
public class MergeCommand : GitCommand<MergeResult> {
	private MergeStrategy mergeStrategy = MergeStrategy.RECURSIVE;

	private ContentMergeStrategy contentStrategy;

	private MergeCommand.ConflictStyle conflictStyle;

	private List<Ref> commits = new ArrayList<Ref>();

	private bool? squash;

	private MergeCommand.FastForwardMode fastForwardMode;

	private string message;

	private bool insertChangeId;

	private ProgressMonitor monitor = NullProgressMonitor.INSTANCE;

	/*
	 * Values for the "merge.conflictStyle" git config.
	 *
	 * @since 5.12
	 */
	public class ConflictStyle : Sharpen.Enum {
		/* "merge" style: only ours/theirs. This is the default. */
		public static readonly ConflictStyle MERGE = (ConflictStyle)new ConflictStyle().Init("MERGE", 0);

		/* "diff3" style: ours/base/theirs. */
		public static readonly ConflictStyle DIFF3 = (ConflictStyle)new ConflictStyle().Init("DIFF3", 1);

		private static readonly ConflictStyle[] values_ = { MERGE, DIFF3 };

		public static ConflictStyle[] Values() {
			return (ConflictStyle[])values_.Clone();
		}

		public static ConflictStyle ValueOf(string name) {
			return (ConflictStyle)Sharpen.Enum.ValueOf(typeof(ConflictStyle), name);
		}
	}

	/*
	 * The modes available for fast forward merges corresponding to the
	 * <code>--ff</code>, <code>--no-ff</code> and <code>--ff-only</code>
	 * options under <code>branch.&lt;name&gt;.mergeoptions</code>.
	 */
	public class FastForwardMode : Sharpen.Enum, Config.ConfigEnum {
		/*
		 * Corresponds to the default --ff option (for a fast forward update the
		 * branch pointer only).
		 */
		public static readonly FastForwardMode FF = (FastForwardMode)new FastForwardMode().Init("FF", 0);

		/*
		 * Corresponds to the --no-ff option (create a merge commit even for a
		 * fast forward).
		 */
		public static readonly FastForwardMode NO_FF = (FastForwardMode)new FastForwardMode().Init("NO_FF", 1);

		/*
		 * Corresponds to the --ff-only option (abort unless the merge is a fast
		 * forward).
		 */
		public static readonly FastForwardMode FF_ONLY = (FastForwardMode)new FastForwardMode().Init("FF_ONLY", 2);

		private static readonly FastForwardMode[] values_ = { FF, NO_FF, FF_ONLY };

		public static FastForwardMode[] Values() {
			return (FastForwardMode[])values_.Clone();
		}

		public static FastForwardMode ValueOf(string name) {
			return (FastForwardMode)Sharpen.Enum.ValueOf(typeof(FastForwardMode), name);
		}

		public virtual string ToConfigValue() {
			return "--" + Name().ToLowerCase(Locale.ROOT).Replace('_', '-');
			//$NON-NLS-1$
		}

		public virtual bool MatchConfigValue(string @in) {
			if (StringUtils.IsEmptyOrNull(@in)) {
				return false;
			}
			if (!@in.StartsWithOrdinal("--")) {
				return false;
			}
			return Name().EqualsIgnoreCase(@in.Substring(2).Replace('-', '_'));
		}

		/*
		 * The modes available for fast forward merges corresponding to the
		 * options under <code>merge.ff</code>.
		 */
		public class Merge : Sharpen.Enum {
			/*
			 * {@link FastForwardMode#FF}.
			 */
			public static readonly Merge TRUE = (Merge)new Merge().Init("TRUE", 0);

			/*
			 * {@link FastForwardMode#NO_FF}.
			 */
			public static readonly Merge FALSE = (Merge)new Merge().Init("FALSE", 1);

			/*
			 * {@link FastForwardMode#FF_ONLY}.
			 */
			public static readonly Merge ONLY = (Merge)new Merge().Init("ONLY", 2);

			private static readonly Merge[] values_ = { TRUE, FALSE, ONLY };

			public static Merge[] Values() {
				return (Merge[])values_.Clone();
			}

			public static Merge ValueOf(string name) {
				return (Merge)Sharpen.Enum.ValueOf(typeof(Merge), name);
			}

			/*
			 * Map from <code>FastForwardMode</code> to
			 * <code>FastForwardMode.Merge</code>.
			 *
			 * @param ffMode
			 *            the <code>FastForwardMode</code> value to be mapped
			 * @return the mapped <code>FastForwardMode.Merge</code> value
			 */
			public static MergeCommand.FastForwardMode.Merge ValueOf(MergeCommand.FastForwardMode ffMode) {
				switch (ffMode.Ordinal()) {
				case 1 /* NO_FF */:
					return FALSE;
				case 2 /* FF_ONLY */:
					return ONLY;
				default:
					return TRUE;
				}
			}
		}

		/*
		 * Map from <code>FastForwardMode.Merge</code> to
		 * <code>FastForwardMode</code>.
		 *
		 * @param ffMode
		 *            the <code>FastForwardMode.Merge</code> value to be mapped
		 * @return the mapped <code>FastForwardMode</code> value
		 */
		public static MergeCommand.FastForwardMode ValueOf(MergeCommand.FastForwardMode.Merge ffMode) {
			switch (ffMode.Ordinal()) {
			case 1 /* FALSE */:
				return NO_FF;
			case 2 /* ONLY */:
				return FF_ONLY;
			default:
				return FF;
			}
		}
	}

	private bool? commit;

	/*
	 * Constructor for MergeCommand.
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	protected internal MergeCommand(Repository repo) : base(repo) {
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Execute the {@code Merge} command with all the options and parameters
	 * collected by the setter methods (e.g. {@link #include(Ref)}) of this
	 * class. Each instance of this class should only be used for one invocation
	 * of the command. Don't call this method twice on an instance.
	 */
	public override MergeResult Call() {
		CheckCallable();
		FallBackToConfiguration();
		CheckParameters();
		DirCacheCheckout dco = null;
		try {
			using (RevWalk revWalk = new RevWalk(repo))
			{
				Ref head = repo.ExactRef(Constants.HEAD);
				if (head == null) {
					throw new NoHeadException(JGitText.Get().commitOnRepoWithoutHEADCurrentlyNotSupported);
				}
				StringBuilder refLogMessage = new StringBuilder("merge ");
				//$NON-NLS-1$
				// Check for FAST_FORWARD, ALREADY_UP_TO_DATE
				// we know for now there is only one commit
				Ref @ref = commits.Get(0);
				refLogMessage.Append(@ref.GetName());
				// handle annotated tags
				@ref = repo.GetRefDatabase().Peel(@ref);
				ObjectId objectId = @ref.GetPeeledObjectId();
				if (objectId == null) {
					objectId = @ref.GetObjectId();
				}
				RevCommit srcCommit = revWalk.LookupCommit(objectId);
				ObjectId headId = head.GetObjectId();
				if (headId == null) {
					revWalk.ParseHeaders(srcCommit);
					dco = new DirCacheCheckout(repo, repo.LockDirCache(), srcCommit.GetTree());
					dco.SetFailOnConflict(true);
					dco.SetProgressMonitor(monitor);
					dco.Checkout();
					RefUpdate refUpdate = repo.UpdateRef(head.GetTarget().GetName());
					refUpdate.SetNewObjectId(objectId);
					refUpdate.SetExpectedOldObjectId(null);
					refUpdate.SetRefLogMessage("initial pull", false);
					//$NON-NLS-1$
					if (refUpdate.Update() != RefUpdate.Result.NEW) {
						throw new NoHeadException(JGitText.Get().commitOnRepoWithoutHEADCurrentlyNotSupported);
					}
					SetCallable(false);
					return new MergeResult(srcCommit, srcCommit, new ObjectId[] { null, srcCommit }, MergeResult.MergeStatus.FAST_FORWARD, mergeStrategy, null, null);
				}
				RevCommit headCommit = revWalk.LookupCommit(headId);
				if (revWalk.IsMergedInto(srcCommit, headCommit)) {
					SetCallable(false);
					return new MergeResult(headCommit, srcCommit, new ObjectId[] { headCommit, srcCommit }, MergeResult.MergeStatus.ALREADY_UP_TO_DATE, mergeStrategy, null, null);
				}
				else if (revWalk.IsMergedInto(headCommit, srcCommit) && fastForwardMode != MergeCommand.FastForwardMode.NO_FF) {
					// FAST_FORWARD detected: skip doing a real merge but only
					// update HEAD
					refLogMessage.Append(": " + MergeResult.MergeStatus.FAST_FORWARD);
					//$NON-NLS-1$
					dco = new DirCacheCheckout(repo, headCommit.GetTree(), repo.LockDirCache(), srcCommit.GetTree());
					dco.SetProgressMonitor(monitor);
					dco.SetFailOnConflict(true);
					dco.Checkout();
					string msg = null;
					ObjectId newHead;
					ObjectId @base = null;
					MergeResult.MergeStatus mergeStatus = null;
					if (!squash.Value) {
						UpdateHead(refLogMessage, srcCommit, headId);
						newHead = @base = srcCommit;
						mergeStatus = MergeResult.MergeStatus.FAST_FORWARD;
					}
					else {
						msg = JGitText.Get().squashCommitNotUpdatingHEAD;
						newHead = @base = headId;
						mergeStatus = MergeResult.MergeStatus.FAST_FORWARD_SQUASHED;
						List<RevCommit> squashedCommits = RevWalkUtils.Find(revWalk, srcCommit, headCommit);
						string squashMessage = (new SquashMessageFormatter()).Format(squashedCommits, head);
						repo.WriteSquashCommitMsg(squashMessage);
					}
					SetCallable(false);
					return new MergeResult(newHead, @base, new ObjectId[] { headCommit, srcCommit }, mergeStatus, mergeStrategy, null, msg);
				}
				else {
					if (fastForwardMode == MergeCommand.FastForwardMode.FF_ONLY) {
						return new MergeResult(headCommit, srcCommit, new ObjectId[] { headCommit, srcCommit }, MergeResult.MergeStatus.ABORTED, mergeStrategy, null, null);
					}
					string mergeMessage = "";
					//$NON-NLS-1$
					if (!squash.Value) {
						if (message != null) {
							mergeMessage = message;
						}
						else {
							mergeMessage = (new MergeMessageFormatter()).Format(commits, head);
						}
						repo.WriteMergeCommitMsg(mergeMessage);
						repo.WriteMergeHeads(Arrays.AsList<ObjectId>(@ref.GetObjectId()));
					}
					else {
						List<RevCommit> squashedCommits = RevWalkUtils.Find(revWalk, srcCommit, headCommit);
						string squashMessage = (new SquashMessageFormatter()).Format(squashedCommits, head);
						repo.WriteSquashCommitMsg(squashMessage);
					}
					Merger merger = mergeStrategy.NewMerger(repo);
					merger.SetProgressMonitor(monitor);
					bool noProblems;
					Map<string, global::NGit.Merge.MergeResult> lowLevelResults = null;
					Map<string, ResolveMerger.MergeFailureReason> failingPaths = null;
					List<string> unmergedPaths = null;
					if (merger is ResolveMerger resolveMerger) {
						resolveMerger.SetContentMergeStrategy(contentStrategy);
						resolveMerger.SetConflictStyle(conflictStyle);
						resolveMerger.SetCommitNames(new string[] { "BASE", "HEAD", @ref.GetName() });
						//$NON-NLS-1$ //$NON-NLS-2$
						resolveMerger.SetWorkingTreeIterator(new FileTreeIterator(repo));
						noProblems = merger.Merge(headCommit, srcCommit);
						lowLevelResults = resolveMerger.GetMergeResults();
						failingPaths = resolveMerger.GetFailingPaths();
						unmergedPaths = resolveMerger.GetUnmergedPaths();
						if (!resolveMerger.GetModifiedFiles().IsEmpty()) {
							repo.FireEvent<WorkingTreeModifiedListener>(new WorkingTreeModifiedEvent(resolveMerger.GetModifiedFiles(), null));
						}
					}
					else {
						noProblems = merger.Merge(headCommit, srcCommit);
					}
					refLogMessage.Append(": Merge made by ");
					//$NON-NLS-1$
					if (!revWalk.IsMergedInto(headCommit, srcCommit)) {
						refLogMessage.Append(mergeStrategy.GetName());
					}
					else {
						refLogMessage.Append("recursive");
					}
					//$NON-NLS-1$
					refLogMessage.Append('.');
					if (noProblems) {
						dco = new DirCacheCheckout(repo, headCommit.GetTree(), repo.LockDirCache(), merger.GetResultTreeId());
						dco.SetFailOnConflict(true);
						dco.SetProgressMonitor(monitor);
						dco.Checkout();
						string msg = null;
						ObjectId newHeadId = null;
						MergeResult.MergeStatus mergeStatus = null;
						if (!commit.Value && squash.Value) {
							mergeStatus = MergeResult.MergeStatus.MERGED_SQUASHED_NOT_COMMITTED;
						}
						if (!commit.Value && !squash.Value) {
							mergeStatus = MergeResult.MergeStatus.MERGED_NOT_COMMITTED;
						}
						if (commit.Value && !squash.Value) {
							using (Git git = new Git(GetRepository()))
							{
								newHeadId = git.Commit().SetReflogComment(refLogMessage.ToString()).SetInsertChangeId(insertChangeId).Call().GetId();
							}
							mergeStatus = MergeResult.MergeStatus.MERGED;
							GetRepository().AutoGC(monitor);
						}
						if (commit.Value && squash.Value) {
							msg = JGitText.Get().squashCommitNotUpdatingHEAD;
							newHeadId = headCommit.GetId();
							mergeStatus = MergeResult.MergeStatus.MERGED_SQUASHED;
						}
						return new MergeResult(newHeadId, null, new ObjectId[] { headCommit.GetId(), srcCommit.GetId() }, mergeStatus, mergeStrategy, null, msg);
					}
					if (failingPaths != null) {
						repo.WriteMergeCommitMsg(null);
						repo.WriteMergeHeads((List<ObjectId>)null);
						return new MergeResult(null, merger.GetBaseCommitId(), new ObjectId[] { headCommit.GetId(), srcCommit.GetId() }, MergeResult.MergeStatus.FAILED, mergeStrategy, lowLevelResults, failingPaths, null);
					}
					CommitConfig cfg = repo.GetConfig().Get<CommitConfig>(CommitConfig.KEY);
					char commentChar = cfg.GetCommentChar(message);
					string mergeMessageWithConflicts = (new MergeMessageFormatter()).FormatWithConflicts(mergeMessage, unmergedPaths, commentChar);
					repo.WriteMergeCommitMsg(mergeMessageWithConflicts);
					return new MergeResult(null, merger.GetBaseCommitId(), new ObjectId[] { headCommit.GetId(), srcCommit.GetId() }, MergeResult.MergeStatus.CONFLICTING, mergeStrategy, lowLevelResults, null);
				}
			}
		}
		catch (CheckoutConflictException e) {
			List<string> conflicts = (dco == null) ? Collections.EmptyList<string>() : dco.GetConflicts();
			throw new global::NGit.Api.Errors.CheckoutConflictException(conflicts, e);
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().exceptionCaughtDuringExecutionOfMergeCommand, e), e);
		}
	}

	private void CheckParameters() {
		if (squash.BooleanValue() && fastForwardMode == MergeCommand.FastForwardMode.NO_FF) {
			throw new JGitInternalException(JGitText.Get().cannotCombineSquashWithNoff);
		}
		if (commits.Size() != 1) {
			throw new InvalidMergeHeadsException(commits.IsEmpty() ? JGitText.Get().noMergeHeadSpecified : MessageFormat.Format(JGitText.Get().mergeStrategyDoesNotSupportHeads, mergeStrategy.GetName(), Integer.ValueOf(commits.Size())));
		}
	}

	/*
	 * Use values from the configuration if they have not been explicitly
	 * defined via the setters
	 */
	private void FallBackToConfiguration() {
		MergeConfig config = MergeConfig.GetConfigForCurrentBranch(repo);
		if (squash == null) {
			squash = Boolean.ValueOf(config.IsSquash());
		}
		if (commit == null) {
			commit = Boolean.ValueOf(config.IsCommit());
		}
		if (fastForwardMode == null) {
			fastForwardMode = config.GetFastForwardMode();
		}
		if (conflictStyle == null) {
			conflictStyle = config.GetConflictStyle();
		}
	}

	private void UpdateHead(StringBuilder refLogMessage, ObjectId newHeadId, ObjectId oldHeadID) {
		RefUpdate refUpdate = repo.UpdateRef(Constants.HEAD);
		refUpdate.SetNewObjectId(newHeadId);
		refUpdate.SetRefLogMessage(refLogMessage.ToString(), false);
		refUpdate.SetExpectedOldObjectId(oldHeadID);
		RefUpdate.Result rc = refUpdate.Update();
		switch (rc.Ordinal()) {
		case 3 /* NEW */:
		case 5 /* FAST_FORWARD */:
			return;
		case 6 /* REJECTED */:
		case 1 /* LOCK_FAILURE */:
			throw new ConcurrentRefUpdateException(JGitText.Get().couldNotLockHEAD, refUpdate.GetRef(), rc);
		default:
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().updatingRefFailed, Constants.HEAD, newHeadId.ToString(), rc));
		}
	}

	/*
	 * Set merge strategy
	 *
	 * @param mergeStrategy
	 *            the {@link org.eclipse.jgit.merge.MergeStrategy} to be used
	 * @return {@code this}
	 */
	public virtual MergeCommand SetStrategy(MergeStrategy mergeStrategy) {
		CheckCallable();
		this.mergeStrategy = mergeStrategy;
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
	public virtual MergeCommand SetContentMergeStrategy(ContentMergeStrategy strategy) {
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
	public virtual MergeCommand SetConflictStyle(MergeCommand.ConflictStyle conflictStyle) {
		this.conflictStyle = conflictStyle;
		return this;
	}

	/*
	 * Reference to a commit to be merged with the current head
	 *
	 * @param aCommit
	 *            a reference to a commit which is merged with the current head
	 * @return {@code this}
	 */
	public virtual MergeCommand Include(Ref aCommit) {
		CheckCallable();
		commits.Add(aCommit);
		return this;
	}

	/*
	 * Id of a commit which is to be merged with the current head
	 *
	 * @param aCommit
	 *            the Id of a commit which is merged with the current head
	 * @return {@code this}
	 */
	public virtual MergeCommand Include(AnyObjectId aCommit) {
		return Include(aCommit.GetName(), aCommit);
	}

	/*
	 * Include a commit
	 *
	 * @param name
	 *            a name of a {@code Ref} pointing to the commit
	 * @param aCommit
	 *            the Id of a commit which is merged with the current head
	 * @return {@code this}
	 */
	public virtual MergeCommand Include(string name, AnyObjectId aCommit) {
		return Include(new ObjectIdRef.Unpeeled(Ref.Storage.LOOSE, name, aCommit.Copy()));
	}

	/*
	 * If <code>true</code>, will prepare the next commit in working tree and
	 * index as if a real merge happened, but do not make the commit or move the
	 * HEAD. Otherwise, perform the merge and commit the result.
	 * <p>
	 * In case the merge was successful but this flag was set to
	 * <code>true</code> a {@link org.eclipse.jgit.api.MergeResult} with status
	 * {@link org.eclipse.jgit.api.MergeResult.MergeStatus#MERGED_SQUASHED} or
	 * {@link org.eclipse.jgit.api.MergeResult.MergeStatus#FAST_FORWARD_SQUASHED}
	 * is returned.
	 *
	 * @param squash
	 *            whether to squash commits or not
	 * @return {@code this}
	 * @since 2.0
	 */
	public virtual MergeCommand SetSquash(bool squash) {
		CheckCallable();
		this.squash = Boolean.ValueOf(squash);
		return this;
	}

	/*
	 * Sets the fast forward mode.
	 *
	 * @param fastForwardMode
	 *            corresponds to the --ff/--no-ff/--ff-only options. If
	 *            {@code null} use the value of the {@code merge.ff} option
	 *            configured in git config. If this option is not configured
	 *            --ff is the built-in default.
	 * @return {@code this}
	 * @since 2.2
	 */
	public virtual MergeCommand SetFastForward(MergeCommand.FastForwardMode fastForwardMode) {
		CheckCallable();
		this.fastForwardMode = fastForwardMode;
		return this;
	}

	/*
	 * Controls whether the merge command should automatically commit after a
	 * successful merge
	 *
	 * @param commit
	 *            <code>true</code> if this command should commit (this is the
	 *            default behavior). <code>false</code> if this command should
	 *            not commit. In case the merge was successful but this flag was
	 *            set to <code>false</code> a
	 *            {@link org.eclipse.jgit.api.MergeResult} with type
	 *            {@link org.eclipse.jgit.api.MergeResult} with status
	 *            {@link org.eclipse.jgit.api.MergeResult.MergeStatus#MERGED_NOT_COMMITTED}
	 *            is returned
	 * @return {@code this}
	 * @since 3.0
	 */
	public virtual MergeCommand SetCommit(bool commit) {
		this.commit = Boolean.ValueOf(commit);
		return this;
	}

	/*
	 * Set the commit message to be used for the merge commit (in case one is
	 * created)
	 *
	 * @param message
	 *            the message to be used for the merge commit
	 * @return {@code this}
	 * @since 3.5
	 */
	public virtual MergeCommand SetMessage(string message) {
		this.message = message;
		return this;
	}

	/*
	 * If set to true a change id will be inserted into the commit message
	 *
	 * An existing change id is not replaced. An initial change id (I000...)
	 * will be replaced by the change id.
	 *
	 * @param insertChangeId
	 *            whether to insert a change id
	 * @return {@code this}
	 * @since 5.0
	 */
	public virtual MergeCommand SetInsertChangeId(bool insertChangeId) {
		CheckCallable();
		this.insertChangeId = insertChangeId;
		return this;
	}

	/*
	 * The progress monitor associated with the diff operation. By default, this
	 * is set to <code>NullProgressMonitor</code>
	 *
	 * @see NullProgressMonitor
	 * @param monitor
	 *            A progress monitor
	 * @return this instance
	 * @since 4.2
	 */
	public virtual MergeCommand SetProgressMonitor(ProgressMonitor monitor) {
		if (monitor == null) {
			monitor = NullProgressMonitor.INSTANCE;
		}
		this.monitor = monitor;
		return this;
	}
}
