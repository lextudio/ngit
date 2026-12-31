/*
 * Copyright (C) 2010, Christian Halstrick <christian.halstrick@sap.com>
 * Copyright (C) 2010, Mathias Kinzler <mathias.kinzler@sap.com>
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
using BranchConfig = NGit.BranchConfig;
using CanceledException = NGit.Api.Errors.CanceledException;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using ContentMergeStrategy = NGit.Merge.ContentMergeStrategy;
using DirCacheCheckout = NGit.Dircache.DirCacheCheckout;
using FetchResult = NGit.Transport.FetchResult;
using InvalidConfigurationException = NGit.Api.Errors.InvalidConfigurationException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using MergeStrategy = NGit.Merge.MergeStrategy;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using RefNotAdvertisedException = NGit.Api.Errors.RefNotAdvertisedException;
using RefNotFoundException = NGit.Api.Errors.RefNotFoundException;
using RefUpdate = NGit.RefUpdate;
using RepositoryState = NGit.RepositoryState;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using SubmoduleConfig = NGit.SubmoduleConfig;
using TagOpt = NGit.Transport.TagOpt;
using WrongRepositoryStateException = NGit.Api.Errors.WrongRepositoryStateException;

/// <summary>The Pull command</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-pull.html"/>
public class PullCommand : TransportCommand<PullCommand, PullResult> {
	private const string DOT = ".";

	//$NON-NLS-1$
	private ProgressMonitor monitor = NullProgressMonitor.INSTANCE;

	private BranchConfig.BranchRebaseMode pullRebaseMode = null;

	private string remote;

	private string remoteBranchName;

	private MergeStrategy strategy = MergeStrategy.RECURSIVE;

	private ContentMergeStrategy contentStrategy;

	private MergeCommand.ConflictStyle conflictStyle;

	private TagOpt tagOption;

	private MergeCommand.FastForwardMode fastForwardMode;

	private SubmoduleConfig.FetchRecurseSubmodulesMode submoduleRecurseMode = null;

	/// <summary>Constructor for PullCommand.</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal PullCommand(global::NGit.Repository repo) : base(repo) {
	}

	/// <summary>Set progress monitor</summary>
	/// <param name="monitor">a progress monitor</param>
	/// <returns>this instance</returns>
	public virtual PullCommand SetProgressMonitor(ProgressMonitor monitor) {
		if (monitor == null) {
			monitor = NullProgressMonitor.INSTANCE;
		}
		this.monitor = monitor;
		return this;
	}

	/// <summary>
	/// Set if rebase should be used after fetching. If set to true, rebase is
	/// used instead of merge. This is equivalent to --rebase on the command
	/// line.
	/// </summary>
	/// <param name="useRebase">whether to use rebase after fetching</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// <para>
	/// If set to false, merge is used after fetching, overriding the
	/// configuration file. This is equivalent to --no-rebase on the command
	/// line.
	/// </para><para>
	/// This setting overrides the settings in the configuration file. By
	/// default, the setting in the repository configuration file is used.
	/// </para><para>
	/// A branch can be configured to use rebase by default. See
	/// branch.[name].rebase and branch.autosetuprebase.</para>
	/// </remarks>
	public virtual PullCommand SetRebase(bool useRebase) {
		CheckCallable();
		pullRebaseMode = useRebase ? BranchConfig.BranchRebaseMode.REBASE : BranchConfig.BranchRebaseMode.NONE;
		return this;
	}

	/// <summary>
	/// Sets the <see cref="BranchConfig.BranchRebaseMode"/> to
	/// use after fetching.
	/// </summary>
	/// <param name="rebaseMode">
	/// the <see cref="BranchConfig.BranchRebaseMode"/>
	///            to use
	/// </param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// BranchRebaseMode.REBASE
	/// Equivalent to <c>--rebase</c> on the command line: use rebase
	/// instead of merge after fetching.
	/// BranchRebaseMode.MERGES
	/// Equivalent to <c>--rebase-merges</c> on the command line: rebase
	/// preserving local merge commits.
	/// BranchRebaseMode.INTERACTIVE
	/// Equivalent to <c>--interactive</c> on the command line: use
	/// interactive rebase.
	/// BranchRebaseMode.NONE
	/// Equivalent to <c>--no-rebase</c>: merge instead of rebasing.
	/// <c>null</c>
	/// Use the setting defined in the git configuration, either <c>branch.[name].rebase</c> or, if not set, <c>pull.rebase</c>
	///
	/// This setting overrides the settings in the configuration file. By
	/// default, the setting in the repository configuration file is used.
	/// <para>
	/// A branch can be configured to use rebase by default. See
	/// <c>branch.[name].rebase</c>, <c>branch.autosetuprebase</c>, and
	/// <c>pull.rebase</c>.</para>
	/// </remarks>
	public virtual PullCommand SetRebase(BranchConfig.BranchRebaseMode rebaseMode) {
		CheckCallable();
		pullRebaseMode = rebaseMode;
		return this;
	}

	/// <summary>
	/// Execute the <c>Pull</c> command with all the options and parameters
	/// collected by the setter methods (e.g.
	/// <see cref="PullCommand.SetProgressMonitor"/>) of this class. Each
	/// instance of this class should only be used for one invocation of the
	/// command. Don't call this method twice on an instance.
	/// </summary>
	public override PullResult Call() {
		CheckCallable();
		monitor.BeginTask(JGitText.Get().pullTaskName, 2);
		Config repoConfig = repo.GetConfig();
		string branchName = null;
		try {
			string fullBranch = repo.FullBranch;
			if (fullBranch != null && fullBranch.StartsWithOrdinal(Constants.R_HEADS)) {
				branchName = fullBranch.Substring(Constants.R_HEADS.Length);
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(JGitText.Get().exceptionCaughtDuringExecutionOfPullCommand, e);
		}
		if (remoteBranchName == null && branchName != null) {
			// get the name of the branch in the remote repository
			// stored in configuration key branch.<branch name>.merge
			remoteBranchName = repoConfig.GetString(ConfigConstants.CONFIG_BRANCH_SECTION, branchName, ConfigConstants.CONFIG_KEY_MERGE);
		}
		if (remoteBranchName == null) {
			remoteBranchName = branchName;
		}
		if (remoteBranchName == null) {
			throw new NoHeadException(JGitText.Get().cannotCheckoutFromUnbornBranch);
		}
		if (!repo.RepositoryState.Equals(RepositoryState.SAFE)) {
			throw new WrongRepositoryStateException(MessageFormat.Format(JGitText.Get().cannotPullOnARepoWithState, repo.RepositoryState.Name()));
		}
		if (remote == null && branchName != null) {
			// get the configured remote for the currently checked out branch
			// stored in configuration key branch.<branch name>.remote
			remote = repoConfig.GetString(ConfigConstants.CONFIG_BRANCH_SECTION, branchName, ConfigConstants.CONFIG_KEY_REMOTE);
		}
		if (remote == null) {
			// fall back to default remote
			remote = Constants.DEFAULT_REMOTE_NAME;
		}
		// determines whether rebase should be used after fetching
		if (pullRebaseMode == null && branchName != null) {
			pullRebaseMode = GetRebaseMode(branchName, repoConfig);
		}
		bool isRemote = !remote.Equals(".");
		//$NON-NLS-1$
		string remoteUri;
		FetchResult fetchRes;
		if (isRemote) {
			remoteUri = repoConfig.GetString(ConfigConstants.CONFIG_REMOTE_SECTION, remote, ConfigConstants.CONFIG_KEY_URL);
			if (remoteUri == null) {
				string missingKey = ConfigConstants.CONFIG_REMOTE_SECTION + DOT + remote + DOT + ConfigConstants.CONFIG_KEY_URL;
				throw new InvalidConfigurationException(MessageFormat.Format(JGitText.Get().missingConfigurationForKey, missingKey));
			}
			if (monitor.IsCancelled) {
				throw new CanceledException(MessageFormat.Format(JGitText.Get().operationCanceled, JGitText.Get().pullTaskName));
			}
			FetchCommand fetch = (new FetchCommand(repo)).SetRemote(remote).SetProgressMonitor(monitor).SetTagOpt(tagOption).SetRecurseSubmodules(submoduleRecurseMode);
			Configure<FetchCommand, FetchResult>(fetch);
			fetchRes = fetch.Call();
		}
		else {
			// we can skip the fetch altogether
			remoteUri = JGitText.Get().localRepository;
			fetchRes = null;
		}
		monitor.Update(1);
		if (monitor.IsCancelled) {
			throw new CanceledException(MessageFormat.Format(JGitText.Get().operationCanceled, JGitText.Get().pullTaskName));
		}
		// we check the updates to see which of the updated branches
		// corresponds to the remote branch name
		AnyObjectId commitToMerge;
		if (isRemote) {
			Ref r = null;
			if (fetchRes != null) {
				r = fetchRes.GetAdvertisedRef(remoteBranchName);
				if (r == null) {
					r = fetchRes.GetAdvertisedRef(Constants.R_HEADS + remoteBranchName);
				}
			}
			if (r == null) {
				throw new RefNotAdvertisedException(MessageFormat.Format(JGitText.Get().couldNotGetAdvertisedRef, remote, remoteBranchName));
			}
			commitToMerge = r.ObjectId;
		}
		else {
			try {
				commitToMerge = repo.Resolve(remoteBranchName);
				if (commitToMerge == null) {
					throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().refNotResolved, remoteBranchName));
				}
			}
			catch (System.IO.IOException e) {
				throw new JGitInternalException(JGitText.Get().exceptionCaughtDuringExecutionOfPullCommand, e);
			}
		}
		string upstreamName = MessageFormat.Format(JGitText.Get().upstreamBranchName, global::NGit.Repository.ShortenRefName(remoteBranchName), remoteUri);
		PullResult result;
		if (pullRebaseMode != BranchConfig.BranchRebaseMode.NONE) {
			try {
				Ref head = repo.ExactRef(Constants.HEAD);
				if (head == null) {
					throw new NoHeadException(JGitText.Get().commitOnRepoWithoutHEADCurrentlyNotSupported);
				}
				ObjectId headId = head.ObjectId;
				if (headId == null) {
					// Pull on an unborn branch: checkout
					using (RevWalk revWalk = new RevWalk(repo))
					{
						RevCommit srcCommit = revWalk.ParseCommit(commitToMerge);
						DirCacheCheckout dco = new DirCacheCheckout(repo, repo.LockDirCache(), srcCommit.Tree);
						dco.SetFailOnConflict(true);
						dco.SetProgressMonitor(monitor);
						dco.Checkout();
						RefUpdate refUpdate = repo.UpdateRef(head.Target.Name);
						refUpdate.SetNewObjectId(commitToMerge);
						refUpdate.SetExpectedOldObjectId(null);
						refUpdate.SetRefLogMessage("initial pull", false);
						//$NON-NLS-1$
						if (refUpdate.Update() != RefUpdate.Result.NEW) {
							throw new NoHeadException(JGitText.Get().commitOnRepoWithoutHEADCurrentlyNotSupported);
						}
						monitor.EndTask();
						return new PullResult(fetchRes, remote, RebaseResult.Result(RebaseResult.Status.FAST_FORWARD, srcCommit));
					}
				}
			}
			catch (NoHeadException e) {
				throw e;
			}
			catch (System.IO.IOException e) {
				throw new JGitInternalException(JGitText.Get().exceptionCaughtDuringExecutionOfPullCommand, e);
			}
			RebaseCommand rebase = new RebaseCommand(repo);
			RebaseResult rebaseRes = rebase.SetUpstream(commitToMerge).SetProgressMonitor(monitor).SetUpstreamName(upstreamName).SetOperation(RebaseCommand.Operation.BEGIN).SetStrategy(strategy).SetContentMergeStrategy(contentStrategy).SetConflictStyle(GetConflictStyle()).SetPreserveMerges(pullRebaseMode == BranchConfig.BranchRebaseMode.MERGES).Call();
			result = new PullResult(fetchRes, remote, rebaseRes);
		}
		else {
			MergeCommand merge = new MergeCommand(repo);
			MergeResult mergeRes = merge.Include(upstreamName, commitToMerge).SetProgressMonitor(monitor).SetStrategy(strategy).SetContentMergeStrategy(contentStrategy).SetConflictStyle(GetConflictStyle()).SetFastForward(GetFastForwardMode()).Call();
			monitor.Update(1);
			result = new PullResult(fetchRes, remote, mergeRes);
		}
		monitor.EndTask();
		return result;
	}

	/// <summary>
	/// The remote (uri or name) to be used for the pull operation. If no remote
	/// is set, the branch's configuration will be used. If the branch
	/// configuration is missing the default value of
	/// <c>Constants.DEFAULT_REMOTE_NAME</c> will be used.
	/// </summary>
	/// <seealso cref="Constants.DEFAULT_REMOTE_NAME"/>
	/// <param name="remote">name of the remote to pull from</param>
	/// <returns><c>this</c></returns>
	public virtual PullCommand SetRemote(string remote) {
		CheckCallable();
		this.remote = remote;
		return this;
	}

	/// <summary>
	/// The remote branch name to be used for the pull operation. If no
	/// remoteBranchName is set, the branch's configuration will be used. If the
	/// branch configuration is missing the remote branch with the same name as
	/// the current branch is used.
	/// </summary>
	/// <param name="remoteBranchName">remote branch name to be used for pull operation</param>
	/// <returns><c>this</c></returns>
	public virtual PullCommand SetRemoteBranchName(string remoteBranchName) {
		CheckCallable();
		this.remoteBranchName = remoteBranchName;
		return this;
	}

	/// <summary>Get the remote name used for pull operation</summary>
	/// <value>the remote used for the pull operation if it was set explicitly</value>
	public virtual string Remote => remote;

	/// <summary>Get the remote branch name for the pull operation</summary>
	/// <value>
	/// the remote branch name used for the pull operation if it was set
	///         explicitly
	/// </value>
	public virtual string RemoteBranchName => remoteBranchName;

	/// <summary>Set the @{code MergeStrategy}</summary>
	/// <param name="strategy">The merge strategy to use during this pull operation.</param>
	/// <returns><c>this</c></returns>
	public virtual PullCommand SetStrategy(MergeStrategy strategy) {
		this.strategy = strategy;
		return this;
	}

	/// <summary>
	/// Sets the content merge strategy to use if the
	/// <see cref="PullCommand.SetStrategy">merge strategy</see> is "resolve" or
	/// "recursive".
	/// </summary>
	/// <param name="strategy">the <see cref="ContentMergeStrategy"/> to be used</param>
	/// <returns><c>this</c></returns>
	public virtual PullCommand SetContentMergeStrategy(ContentMergeStrategy strategy) {
		this.contentStrategy = strategy;
		return this;
	}

	/// <summary>Sets the conflict style to be used when formatting merge conflicts.</summary>
	/// <param name="conflictStyle">a <see cref="MergeCommand.ConflictStyle"/></param>
	/// <returns><c>this</c></returns>
	public virtual PullCommand SetConflictStyle(MergeCommand.ConflictStyle conflictStyle) {
		this.conflictStyle = conflictStyle;
		return this;
	}

	private MergeCommand.ConflictStyle GetConflictStyle() {
		return conflictStyle != null ? conflictStyle : repo.GetConfig().GetEnum<MergeCommand.ConflictStyle>(ConfigConstants.CONFIG_MERGE_SECTION, null, ConfigConstants.CONFIG_KEY_CONFLICTSTYLE, MergeCommand.ConflictStyle.MERGE);
	}

	/// <summary>Set the specification of annotated tag behavior during fetch</summary>
	/// <param name="tagOpt">the <see cref="TagOpt"/></param>
	/// <returns><c>this</c></returns>
	public virtual PullCommand SetTagOpt(TagOpt tagOpt) {
		CheckCallable();
		this.tagOption = tagOpt;
		return this;
	}

	/// <summary>
	/// Set the fast forward mode. It is used if pull is configured to do a merge
	/// as opposed to rebase. If non-<c>null</c> takes precedence over the
	/// fast-forward mode configured in git config.
	/// </summary>
	/// <param name="fastForwardMode">
	/// corresponds to the --ff/--no-ff/--ff-only options. If
	///            <c>null</c> use the value of <c>pull.ff</c> configured in
	///            git config. If <c>pull.ff</c> is not configured fall back to
	///            the value of <c>merge.ff</c>. If <c>merge.ff</c> is not
	///            configured --ff is the built-in default.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual PullCommand SetFastForward(MergeCommand.FastForwardMode fastForwardMode) {
		CheckCallable();
		this.fastForwardMode = fastForwardMode;
		return this;
	}

	/// <summary>Set the mode to be used for recursing into submodules.</summary>
	/// <param name="recurse">
	/// the
	///            <see cref="SubmoduleConfig.FetchRecurseSubmodulesMode"/>
	///            to be used for recursing into submodules
	/// </param>
	/// <returns><c>this</c></returns>
	/// <seealso cref="FetchCommand.SetRecurseSubmodules"/>
	public virtual PullCommand SetRecurseSubmodules(SubmoduleConfig.FetchRecurseSubmodulesMode recurse) {
		this.submoduleRecurseMode = recurse;
		return this;
	}

	/// <summary>
	/// Reads the rebase mode to use for a pull command from the repository
	/// configuration. This is the value defined for the configurations
	/// <c>branch.[branchName].rebase</c>, or,if not set, <c>pull.rebase</c>.
	/// If neither is set, yields
	/// <see cref="BranchConfig.BranchRebaseMode.NONE"/>.
	/// </summary>
	/// <param name="branchName">name of the local branch</param>
	/// <param name="config">the <see cref="Config"/> to read the value from</param>
	/// <returns>the <see cref="BranchConfig.BranchRebaseMode"/></returns>
	public static BranchConfig.BranchRebaseMode GetRebaseMode(string branchName, Config config) {
		BranchConfig.BranchRebaseMode mode = config.GetEnum<BranchConfig.BranchRebaseMode>(BranchConfig.BranchRebaseMode.Values(), ConfigConstants.CONFIG_BRANCH_SECTION, branchName, ConfigConstants.CONFIG_KEY_REBASE);
		if (mode == null) {
			mode = config.GetEnum<BranchConfig.BranchRebaseMode>(ConfigConstants.CONFIG_PULL_SECTION, null, ConfigConstants.CONFIG_KEY_REBASE, BranchConfig.BranchRebaseMode.NONE);
		}
		return mode;
	}

	private MergeCommand.FastForwardMode GetFastForwardMode() {
		if (fastForwardMode != null) {
			return fastForwardMode;
		}
		Config config = repo.GetConfig();
		MergeCommand.FastForwardMode.Merge ffMode = config.GetEnum<MergeCommand.FastForwardMode.Merge>(MergeCommand.FastForwardMode.Merge.Values(), ConfigConstants.CONFIG_PULL_SECTION, null, ConfigConstants.CONFIG_KEY_FF);
		return ffMode != null ? MergeCommand.FastForwardMode.ValueOf(ffMode) : null;
	}
}
