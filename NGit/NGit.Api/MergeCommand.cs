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
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using IWorkingTreeModifiedListener = NGit.Events.IWorkingTreeModifiedListener;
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
using RefUpdate = NGit.RefUpdate;
using ResolveMerger = NGit.Merge.ResolveMerger;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using RevWalkUtils = NGit.Revwalk.RevWalkUtils;
using SquashMessageFormatter = NGit.Merge.SquashMessageFormatter;
using StringUtils = NGit.Util.StringUtils;
using WorkingTreeModifiedEvent = NGit.Events.WorkingTreeModifiedEvent;

/// <summary>
/// A class used to execute a <c>Merge</c> command. It has setters for all
/// supported options and arguments of this command and a <c>call()</c> method
/// to finally execute the command. Each instance of this class should only be
/// used for one invocation of the command (means: one call to <c>call()</c>)
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-merge.html"/>
public class MergeCommand : GitCommand<MergeResult> {
	private MergeStrategy mergeStrategy = MergeStrategy.Recursive;

	private ContentMergeStrategy contentStrategy;

	private MergeCommand.ConflictStyle conflictStyle;

	private List<IRef> commits = new ArrayList<IRef>();

	private bool? squash;

	private MergeCommand.FastForwardMode fastForwardMode;

	private string message;

	private bool insertChangeId;

	private IProgressMonitor monitor = NullProgressMonitor.Instance;

	/// <summary>Values for the "merge.conflictStyle" git config.</summary>
	public class ConflictStyle : Sharpen.Enum {
		/// <summary>"merge" style: only ours/theirs. This is the default.</summary>
		[Sharpen.JavaName("MERGE")] public static readonly ConflictStyle Merge = (ConflictStyle)new ConflictStyle().Init("MERGE", 0);

		/// <summary>"diff3" style: ours/base/theirs.</summary>
		[Sharpen.JavaName("DIFF3")] public static readonly ConflictStyle Diff3 = (ConflictStyle)new ConflictStyle().Init("DIFF3", 1);

		private static readonly ConflictStyle[] values_ = { Merge, Diff3 };

		public static ConflictStyle[] Values() {
			return (ConflictStyle[])values_.Clone();
		}

		public static ConflictStyle ValueOf(string name) {
			return (ConflictStyle)Sharpen.Enum.ValueOf(typeof(ConflictStyle), name);
		}
	}

	/// <summary>
	/// The modes available for fast forward merges corresponding to the
	/// <c>--ff</c>, <c>--no-ff</c> and <c>--ff-only</c>
	/// options under <c>branch.&lt;name&gt;.mergeoptions</c>.
	/// </summary>
	public class FastForwardMode : Sharpen.Enum, Config.IConfigEnum {
		/// <summary>
		/// Corresponds to the default --ff option (for a fast forward update the
		/// branch pointer only).
		/// </summary>
		[Sharpen.JavaName("FF")] public static readonly FastForwardMode Ff = (FastForwardMode)new FastForwardMode().Init("FF", 0);

		/// <summary>
		/// Corresponds to the --no-ff option (create a merge commit even for a
		/// fast forward).
		/// </summary>
		[Sharpen.JavaName("NO_FF")] public static readonly FastForwardMode NoFf = (FastForwardMode)new FastForwardMode().Init("NO_FF", 1);

		/// <summary>
		/// Corresponds to the --ff-only option (abort unless the merge is a fast
		/// forward).
		/// </summary>
		[Sharpen.JavaName("FF_ONLY")] public static readonly FastForwardMode FfOnly = (FastForwardMode)new FastForwardMode().Init("FF_ONLY", 2);

		private static readonly FastForwardMode[] values_ = { Ff, NoFf, FfOnly };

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

		/// <summary>
		/// The modes available for fast forward merges corresponding to the
		/// options under <c>merge.ff</c>.
		/// </summary>
		public class Merge : Sharpen.Enum {
			/// <summary><see cref="MergeCommand.FastForwardMode.Ff"/>.</summary>
			[Sharpen.JavaName("TRUE")] public static readonly Merge True = (Merge)new Merge().Init("TRUE", 0);

			/// <summary><see cref="MergeCommand.FastForwardMode.NoFf"/>.</summary>
			[Sharpen.JavaName("FALSE")] public static readonly Merge False = (Merge)new Merge().Init("FALSE", 1);

			/// <summary><see cref="MergeCommand.FastForwardMode.FfOnly"/>.</summary>
			[Sharpen.JavaName("ONLY")] public static readonly Merge Only = (Merge)new Merge().Init("ONLY", 2);

			private static readonly Merge[] values_ = { True, False, Only };

			public static Merge[] Values() {
				return (Merge[])values_.Clone();
			}

			public static Merge ValueOf(string name) {
				return (Merge)Sharpen.Enum.ValueOf(typeof(Merge), name);
			}

			/// <summary>
			/// Map from <c>FastForwardMode</c> to
			/// <c>FastForwardMode.Merge</c>.
			/// </summary>
			/// <param name="ffMode">the <c>FastForwardMode</c> value to be mapped</param>
			/// <returns>the mapped <c>FastForwardMode.Merge</c> value</returns>
			public static MergeCommand.FastForwardMode.Merge ValueOf(MergeCommand.FastForwardMode ffMode) {
				switch (ffMode.Ordinal()) {
				case 1 /* NO_FF */:
					return False;
				case 2 /* FF_ONLY */:
					return Only;
				default:
					return True;
				}
			}
		}

		/// <summary>
		/// Map from <c>FastForwardMode.Merge</c> to
		/// <c>FastForwardMode</c>.
		/// </summary>
		/// <param name="ffMode">the <c>FastForwardMode.Merge</c> value to be mapped</param>
		/// <returns>the mapped <c>FastForwardMode</c> value</returns>
		public static MergeCommand.FastForwardMode ValueOf(MergeCommand.FastForwardMode.Merge ffMode) {
			switch (ffMode.Ordinal()) {
			case 1 /* FALSE */:
				return NoFf;
			case 2 /* ONLY */:
				return FfOnly;
			default:
				return Ff;
			}
		}
	}

	private bool? commit;

	/// <summary>Constructor for MergeCommand.</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal MergeCommand(global::NGit.Repository repo) : base(repo) {
	}

	/// <summary>
	/// Execute the <c>Merge</c> command with all the options and parameters
	/// collected by the setter methods (e.g. <see cref="MergeCommand.Include"/>) of this
	/// class. Each instance of this class should only be used for one invocation
	/// of the command. Don't call this method twice on an instance.
	/// </summary>
	public override MergeResult Call() {
		CheckCallable();
		FallBackToConfiguration();
		CheckParameters();
		DirCacheCheckout dco = null;
		try {
			using (RevWalk revWalk = new RevWalk(repo))
			{
				IRef head = repo.ExactRef(Constants.Head);
				if (head == null) {
					throw new NoHeadException(JGitText.Get().commitOnRepoWithoutHEADCurrentlyNotSupported);
				}
				StringBuilder refLogMessage = new StringBuilder("merge ");
				//$NON-NLS-1$
				// Check for FAST_FORWARD, ALREADY_UP_TO_DATE
				// we know for now there is only one commit
				IRef @ref = commits.Get(0);
				refLogMessage.Append(@ref.Name);
				// handle annotated tags
				@ref = repo.RefDatabase.Peel(@ref);
				ObjectId objectId = @ref.PeeledObjectId;
				if (objectId == null) {
					objectId = @ref.ObjectId;
				}
				RevCommit srcCommit = revWalk.LookupCommit(objectId);
				ObjectId headId = head.ObjectId;
				if (headId == null) {
					revWalk.ParseHeaders(srcCommit);
					dco = new DirCacheCheckout(repo, repo.LockDirCache(), srcCommit.Tree);
					dco.SetFailOnConflict(true);
					dco.SetProgressMonitor(monitor);
					dco.Checkout();
					RefUpdate refUpdate = repo.UpdateRef(head.Target.Name);
					refUpdate.SetNewObjectId(objectId);
					refUpdate.SetExpectedOldObjectId(null);
					refUpdate.SetRefLogMessage("initial pull", false);
					//$NON-NLS-1$
					if (refUpdate.Update() != RefUpdate.Result.New) {
						throw new NoHeadException(JGitText.Get().commitOnRepoWithoutHEADCurrentlyNotSupported);
					}
					SetCallable(false);
					return new MergeResult(srcCommit, srcCommit, new ObjectId[] { null, srcCommit }, MergeResult.MergeStatus.FastForward, mergeStrategy, null, null);
				}
				RevCommit headCommit = revWalk.LookupCommit(headId);
				if (revWalk.IsMergedInto(srcCommit, headCommit)) {
					SetCallable(false);
					return new MergeResult(headCommit, srcCommit, new ObjectId[] { headCommit, srcCommit }, MergeResult.MergeStatus.AlreadyUpToDate, mergeStrategy, null, null);
				}
				else if (revWalk.IsMergedInto(headCommit, srcCommit) && fastForwardMode != MergeCommand.FastForwardMode.NoFf) {
					// FAST_FORWARD detected: skip doing a real merge but only
					// update HEAD
					refLogMessage.Append(": " + MergeResult.MergeStatus.FastForward);
					//$NON-NLS-1$
					dco = new DirCacheCheckout(repo, headCommit.Tree, repo.LockDirCache(), srcCommit.Tree);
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
						mergeStatus = MergeResult.MergeStatus.FastForward;
					}
					else {
						msg = JGitText.Get().squashCommitNotUpdatingHEAD;
						newHead = @base = headId;
						mergeStatus = MergeResult.MergeStatus.FastForwardSquashed;
						List<RevCommit> squashedCommits = RevWalkUtils.Find(revWalk, srcCommit, headCommit);
						string squashMessage = (new SquashMessageFormatter()).Format(squashedCommits, head);
						repo.WriteSquashCommitMsg(squashMessage);
					}
					SetCallable(false);
					return new MergeResult(newHead, @base, new ObjectId[] { headCommit, srcCommit }, mergeStatus, mergeStrategy, null, msg);
				}
				else {
					if (fastForwardMode == MergeCommand.FastForwardMode.FfOnly) {
						return new MergeResult(headCommit, srcCommit, new ObjectId[] { headCommit, srcCommit }, MergeResult.MergeStatus.Aborted, mergeStrategy, null, null);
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
						repo.WriteMergeHeads(Arrays.AsList<ObjectId>(@ref.ObjectId));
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
						resolveMerger.ContentMergeStrategy = contentStrategy;
						resolveMerger.SetConflictStyle(conflictStyle);
						resolveMerger.CommitNames = new string[] { "BASE", "HEAD", @ref.Name };
						//$NON-NLS-1$ //$NON-NLS-2$
						resolveMerger.SetWorkingTreeIterator(new FileTreeIterator(repo));
						noProblems = merger.Merge(headCommit, srcCommit);
						lowLevelResults = resolveMerger.MergeResults;
						failingPaths = resolveMerger.GetFailingPaths();
						unmergedPaths = resolveMerger.UnmergedPaths;
						if (!resolveMerger.ModifiedFiles.IsEmpty()) {
							repo.FireEvent<IWorkingTreeModifiedListener>(new WorkingTreeModifiedEvent(resolveMerger.ModifiedFiles, null));
						}
					}
					else {
						noProblems = merger.Merge(headCommit, srcCommit);
					}
					refLogMessage.Append(": Merge made by ");
					//$NON-NLS-1$
					if (!revWalk.IsMergedInto(headCommit, srcCommit)) {
						refLogMessage.Append(mergeStrategy.Name);
					}
					else {
						refLogMessage.Append("recursive");
					}
					//$NON-NLS-1$
					refLogMessage.Append('.');
					if (noProblems) {
						dco = new DirCacheCheckout(repo, headCommit.Tree, repo.LockDirCache(), merger.ResultTreeId);
						dco.SetFailOnConflict(true);
						dco.SetProgressMonitor(monitor);
						dco.Checkout();
						string msg = null;
						ObjectId newHeadId = null;
						MergeResult.MergeStatus mergeStatus = null;
						if (!commit.Value && squash.Value) {
							mergeStatus = MergeResult.MergeStatus.MergedSquashedNotCommitted;
						}
						if (!commit.Value && !squash.Value) {
							mergeStatus = MergeResult.MergeStatus.MergedNotCommitted;
						}
						if (commit.Value && !squash.Value) {
							using (Git git = new Git(Repository))
							{
								newHeadId = git.Commit().SetReflogComment(refLogMessage.ToString()).SetInsertChangeId(insertChangeId).Call().Id;
							}
							mergeStatus = MergeResult.MergeStatus.Merged;
							Repository.AutoGC(monitor);
						}
						if (commit.Value && squash.Value) {
							msg = JGitText.Get().squashCommitNotUpdatingHEAD;
							newHeadId = headCommit.Id;
							mergeStatus = MergeResult.MergeStatus.MergedSquashed;
						}
						return new MergeResult(newHeadId, null, new ObjectId[] { headCommit.Id, srcCommit.Id }, mergeStatus, mergeStrategy, null, msg);
					}
					if (failingPaths != null) {
						repo.WriteMergeCommitMsg(null);
						repo.WriteMergeHeads((List<ObjectId>)null);
						return new MergeResult(null, merger.BaseCommitId, new ObjectId[] { headCommit.Id, srcCommit.Id }, MergeResult.MergeStatus.Failed, mergeStrategy, lowLevelResults, failingPaths, null);
					}
					CommitConfig cfg = repo.GetConfig().Get<CommitConfig>(CommitConfig.Key);
					char commentChar = cfg.GetCommentChar(message);
					string mergeMessageWithConflicts = (new MergeMessageFormatter()).FormatWithConflicts(mergeMessage, unmergedPaths, commentChar);
					repo.WriteMergeCommitMsg(mergeMessageWithConflicts);
					return new MergeResult(null, merger.BaseCommitId, new ObjectId[] { headCommit.Id, srcCommit.Id }, MergeResult.MergeStatus.Conflicting, mergeStrategy, lowLevelResults, null);
				}
			}
		}
		catch (CheckoutConflictException e) {
			List<string> conflicts = (dco == null) ? Collections.EmptyList<string>() : dco.Conflicts;
			throw new global::NGit.Api.Errors.CheckoutConflictException(conflicts, e);
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().exceptionCaughtDuringExecutionOfMergeCommand, e), e);
		}
	}

	private void CheckParameters() {
		if (squash.BooleanValue() && fastForwardMode == MergeCommand.FastForwardMode.NoFf) {
			throw new JGitInternalException(JGitText.Get().cannotCombineSquashWithNoff);
		}
		if (commits.Size() != 1) {
			throw new InvalidMergeHeadsException(commits.IsEmpty() ? JGitText.Get().noMergeHeadSpecified : MessageFormat.Format(JGitText.Get().mergeStrategyDoesNotSupportHeads, mergeStrategy.Name, Integer.ValueOf(commits.Size())));
		}
	}

	/// <summary>
	/// Use values from the configuration if they have not been explicitly
	/// defined via the setters
	/// </summary>
	private void FallBackToConfiguration() {
		MergeConfig config = MergeConfig.GetConfigForCurrentBranch(repo);
		if (squash == null) {
			squash = Boolean.ValueOf(config.IsSquash);
		}
		if (commit == null) {
			commit = Boolean.ValueOf(config.IsCommit);
		}
		if (fastForwardMode == null) {
			fastForwardMode = config.FastForwardMode;
		}
		if (conflictStyle == null) {
			conflictStyle = config.ConflictStyle;
		}
	}

	private void UpdateHead(StringBuilder refLogMessage, ObjectId newHeadId, ObjectId oldHeadID) {
		RefUpdate refUpdate = repo.UpdateRef(Constants.Head);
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
			throw new ConcurrentRefUpdateException(JGitText.Get().couldNotLockHEAD, refUpdate.Ref, rc);
		default:
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().updatingRefFailed, Constants.Head, newHeadId.ToString(), rc));
		}
	}

	/// <summary>Set merge strategy</summary>
	/// <param name="mergeStrategy">the <see cref="MergeStrategy"/> to be used</param>
	/// <returns><c>this</c></returns>
	public virtual MergeCommand SetStrategy(MergeStrategy mergeStrategy) {
		CheckCallable();
		this.mergeStrategy = mergeStrategy;
		return this;
	}

	/// <summary>
	/// Sets the content merge strategy to use if the
	/// <see cref="MergeCommand.SetStrategy">merge strategy</see> is "resolve" or
	/// "recursive".
	/// </summary>
	/// <param name="strategy">the <see cref="ContentMergeStrategy"/> to be used</param>
	/// <returns><c>this</c></returns>
	public virtual MergeCommand SetContentMergeStrategy(ContentMergeStrategy strategy) {
		CheckCallable();
		this.contentStrategy = strategy;
		return this;
	}

	/// <summary>Sets the conflict style to be used when formatting merge conflicts.</summary>
	/// <param name="conflictStyle">a <see cref="MergeCommand.ConflictStyle"/></param>
	/// <returns><c>this</c></returns>
	public virtual MergeCommand SetConflictStyle(MergeCommand.ConflictStyle conflictStyle) {
		this.conflictStyle = conflictStyle;
		return this;
	}

	/// <summary>Reference to a commit to be merged with the current head</summary>
	/// <param name="aCommit">a reference to a commit which is merged with the current head</param>
	/// <returns><c>this</c></returns>
	public virtual MergeCommand Include(IRef aCommit) {
		CheckCallable();
		commits.Add(aCommit);
		return this;
	}

	/// <summary>Id of a commit which is to be merged with the current head</summary>
	/// <param name="aCommit">the Id of a commit which is merged with the current head</param>
	/// <returns><c>this</c></returns>
	public virtual MergeCommand Include(AnyObjectId aCommit) {
		return Include(aCommit.GetName(), aCommit);
	}

	/// <summary>Include a commit</summary>
	/// <param name="name">a name of a <c>Ref</c> pointing to the commit</param>
	/// <param name="aCommit">the Id of a commit which is merged with the current head</param>
	/// <returns><c>this</c></returns>
	public virtual MergeCommand Include(string name, AnyObjectId aCommit) {
		return Include(new ObjectIdRef.Unpeeled(IRef.Storage.Loose, name, aCommit.Copy()));
	}

	/// <summary>
	/// If <c>true</c>, will prepare the next commit in working tree and
	/// index as if a real merge happened, but do not make the commit or move the
	/// HEAD. Otherwise, perform the merge and commit the result.
	/// </summary>
	/// <param name="squash">whether to squash commits or not</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// In case the merge was successful but this flag was set to
	/// <c>true</c> a <see cref="MergeResult"/> with status
	/// <see cref="MergeResult.MergeStatus.MergedSquashed"/> or
	/// <see cref="MergeResult.MergeStatus.FastForwardSquashed"/>
	/// is returned.
	/// </remarks>
	public virtual MergeCommand SetSquash(bool squash) {
		CheckCallable();
		this.squash = Boolean.ValueOf(squash);
		return this;
	}

	/// <summary>Sets the fast forward mode.</summary>
	/// <param name="fastForwardMode">
	/// corresponds to the --ff/--no-ff/--ff-only options. If
	///            <c>null</c> use the value of the <c>merge.ff</c> option
	///            configured in git config. If this option is not configured
	///            --ff is the built-in default.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual MergeCommand SetFastForward(MergeCommand.FastForwardMode fastForwardMode) {
		CheckCallable();
		this.fastForwardMode = fastForwardMode;
		return this;
	}

	/// <summary>
	/// Controls whether the merge command should automatically commit after a
	/// successful merge
	/// </summary>
	/// <param name="commit">
	/// <c>true</c> if this command should commit (this is the
	///            default behavior). <c>false</c> if this command should
	///            not commit. In case the merge was successful but this flag was
	///            set to <c>false</c> a
	///            <see cref="MergeResult"/> with type
	///            <see cref="MergeResult"/> with status
	///            <see cref="MergeResult.MergeStatus.MergedNotCommitted"/>
	///            is returned
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual MergeCommand SetCommit(bool commit) {
		this.commit = Boolean.ValueOf(commit);
		return this;
	}

	/// <summary>
	/// Set the commit message to be used for the merge commit (in case one is
	/// created)
	/// </summary>
	/// <param name="message">the message to be used for the merge commit</param>
	/// <returns><c>this</c></returns>
	public virtual MergeCommand SetMessage(string message) {
		this.message = message;
		return this;
	}

	/// <summary>
	/// If set to true a change id will be inserted into the commit message
	///
	/// An existing change id is not replaced. An initial change id (I000...)
	/// will be replaced by the change id.
	/// </summary>
	/// <param name="insertChangeId">whether to insert a change id</param>
	/// <returns><c>this</c></returns>
	public virtual MergeCommand SetInsertChangeId(bool insertChangeId) {
		CheckCallable();
		this.insertChangeId = insertChangeId;
		return this;
	}

	/// <summary>
	/// The progress monitor associated with the diff operation. By default, this
	/// is set to <c>NullProgressMonitor</c>
	/// </summary>
	/// <seealso cref="NullProgressMonitor"/>
	/// <param name="monitor">A progress monitor</param>
	/// <returns>this instance</returns>
	public virtual MergeCommand SetProgressMonitor(IProgressMonitor monitor) {
		if (monitor == null) {
			monitor = NullProgressMonitor.Instance;
		}
		this.monitor = monitor;
		return this;
	}
}
