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
using Repository = NGit.Repository;
using RepositoryState = NGit.RepositoryState;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using SubmoduleConfig = NGit.SubmoduleConfig;
using TagOpt = NGit.Transport.TagOpt;
using WrongRepositoryStateException = NGit.Api.Errors.WrongRepositoryStateException;

/*
 * The Pull command
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-pull.html"
 *      >Git documentation about Pull</a>
 */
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

	/*
	 * Constructor for PullCommand.
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	protected internal PullCommand(Repository repo) : base(repo) {
	}

	/*
	 * Set progress monitor
	 *
	 * @param monitor
	 *            a progress monitor
	 * @return this instance
	 */
	public virtual PullCommand SetProgressMonitor(ProgressMonitor monitor) {
		if (monitor == null) {
			monitor = NullProgressMonitor.INSTANCE;
		}
		this.monitor = monitor;
		return this;
	}

	/*
	 * Set if rebase should be used after fetching. If set to true, rebase is
	 * used instead of merge. This is equivalent to --rebase on the command
	 * line.
	 * <p>
	 * If set to false, merge is used after fetching, overriding the
	 * configuration file. This is equivalent to --no-rebase on the command
	 * line.
	 * <p>
	 * This setting overrides the settings in the configuration file. By
	 * default, the setting in the repository configuration file is used.
	 * <p>
	 * A branch can be configured to use rebase by default. See
	 * branch.[name].rebase and branch.autosetuprebase.
	 *
	 * @param useRebase
	 *            whether to use rebase after fetching
	 * @return {@code this}
	 */
	public virtual PullCommand SetRebase(bool useRebase) {
		CheckCallable();
		pullRebaseMode = useRebase ? BranchConfig.BranchRebaseMode.REBASE : BranchConfig.BranchRebaseMode.NONE;
		return this;
	}

	/*
	 * Sets the {@link org.eclipse.jgit.lib.BranchConfig.BranchRebaseMode} to
	 * use after fetching.
	 *
	 * <dl>
	 * <dt>BranchRebaseMode.REBASE</dt>
	 * <dd>Equivalent to {@code --rebase} on the command line: use rebase
	 * instead of merge after fetching.</dd>
	 * <dt>BranchRebaseMode.MERGES</dt>
	 * <dd>Equivalent to {@code --rebase-merges} on the command line: rebase
	 * preserving local merge commits.</dd>
	 * <dt>BranchRebaseMode.INTERACTIVE</dt>
	 * <dd>Equivalent to {@code --interactive} on the command line: use
	 * interactive rebase.</dd>
	 * <dt>BranchRebaseMode.NONE</dt>
	 * <dd>Equivalent to {@code --no-rebase}: merge instead of rebasing.
	 * <dt>{@code null}</dt>
	 * <dd>Use the setting defined in the git configuration, either {@code
	 * branch.[name].rebase} or, if not set, {@code pull.rebase}</dd>
	 * </dl>
	 *
	 * This setting overrides the settings in the configuration file. By
	 * default, the setting in the repository configuration file is used.
	 * <p>
	 * A branch can be configured to use rebase by default. See
	 * {@code branch.[name].rebase}, {@code branch.autosetuprebase}, and
	 * {@code pull.rebase}.
	 *
	 * @param rebaseMode
	 *            the {@link org.eclipse.jgit.lib.BranchConfig.BranchRebaseMode}
	 *            to use
	 * @return {@code this}
	 * @since 4.5
	 */
	public virtual PullCommand SetRebase(BranchConfig.BranchRebaseMode rebaseMode) {
		CheckCallable();
		pullRebaseMode = rebaseMode;
		return this;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Execute the {@code Pull} command with all the options and parameters
	 * collected by the setter methods (e.g.
	 * {@link #setProgressMonitor(ProgressMonitor)}) of this class. Each
	 * instance of this class should only be used for one invocation of the
	 * command. Don't call this method twice on an instance.
	 */
	public override PullResult Call() {
		CheckCallable();
		monitor.BeginTask(JGitText.Get().pullTaskName, 2);
		Config repoConfig = repo.GetConfig();
		string branchName = null;
		try {
			string fullBranch = repo.GetFullBranch();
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
		if (!repo.GetRepositoryState().Equals(RepositoryState.SAFE)) {
			throw new WrongRepositoryStateException(MessageFormat.Format(JGitText.Get().cannotPullOnARepoWithState, repo.GetRepositoryState().Name()));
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
			if (monitor.IsCancelled()) {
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
		if (monitor.IsCancelled()) {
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
			commitToMerge = r.GetObjectId();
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
		string upstreamName = MessageFormat.Format(JGitText.Get().upstreamBranchName, Repository.ShortenRefName(remoteBranchName), remoteUri);
		PullResult result;
		if (pullRebaseMode != BranchConfig.BranchRebaseMode.NONE) {
			try {
				Ref head = repo.ExactRef(Constants.HEAD);
				if (head == null) {
					throw new NoHeadException(JGitText.Get().commitOnRepoWithoutHEADCurrentlyNotSupported);
				}
				ObjectId headId = head.GetObjectId();
				if (headId == null) {
					// Pull on an unborn branch: checkout
					using (RevWalk revWalk = new RevWalk(repo))
					{
						RevCommit srcCommit = revWalk.ParseCommit(commitToMerge);
						DirCacheCheckout dco = new DirCacheCheckout(repo, repo.LockDirCache(), srcCommit.GetTree());
						dco.SetFailOnConflict(true);
						dco.SetProgressMonitor(monitor);
						dco.Checkout();
						RefUpdate refUpdate = repo.UpdateRef(head.GetTarget().GetName());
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

	/*
	 * The remote (uri or name) to be used for the pull operation. If no remote
	 * is set, the branch's configuration will be used. If the branch
	 * configuration is missing the default value of
	 * <code>Constants.DEFAULT_REMOTE_NAME</code> will be used.
	 *
	 * @see Constants#DEFAULT_REMOTE_NAME
	 * @param remote
	 *            name of the remote to pull from
	 * @return {@code this}
	 * @since 3.3
	 */
	public virtual PullCommand SetRemote(string remote) {
		CheckCallable();
		this.remote = remote;
		return this;
	}

	/*
	 * The remote branch name to be used for the pull operation. If no
	 * remoteBranchName is set, the branch's configuration will be used. If the
	 * branch configuration is missing the remote branch with the same name as
	 * the current branch is used.
	 *
	 * @param remoteBranchName
	 *            remote branch name to be used for pull operation
	 * @return {@code this}
	 * @since 3.3
	 */
	public virtual PullCommand SetRemoteBranchName(string remoteBranchName) {
		CheckCallable();
		this.remoteBranchName = remoteBranchName;
		return this;
	}

	/*
	 * Get the remote name used for pull operation
	 *
	 * @return the remote used for the pull operation if it was set explicitly
	 * @since 3.3
	 */
	public virtual string GetRemote() {
		return remote;
	}

	/*
	 * Get the remote branch name for the pull operation
	 *
	 * @return the remote branch name used for the pull operation if it was set
	 *         explicitly
	 * @since 3.3
	 */
	public virtual string GetRemoteBranchName() {
		return remoteBranchName;
	}

	/*
	 * Set the @{code MergeStrategy}
	 *
	 * @param strategy
	 *            The merge strategy to use during this pull operation.
	 * @return {@code this}
	 * @since 3.4
	 */
	public virtual PullCommand SetStrategy(MergeStrategy strategy) {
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
	public virtual PullCommand SetContentMergeStrategy(ContentMergeStrategy strategy) {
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
	public virtual PullCommand SetConflictStyle(MergeCommand.ConflictStyle conflictStyle) {
		this.conflictStyle = conflictStyle;
		return this;
	}

	private MergeCommand.ConflictStyle GetConflictStyle() {
		return conflictStyle != null ? conflictStyle : repo.GetConfig().GetEnum<MergeCommand.ConflictStyle>(ConfigConstants.CONFIG_MERGE_SECTION, null, ConfigConstants.CONFIG_KEY_CONFLICTSTYLE, MergeCommand.ConflictStyle.MERGE);
	}

	/*
	 * Set the specification of annotated tag behavior during fetch
	 *
	 * @param tagOpt
	 *            the {@link org.eclipse.jgit.transport.TagOpt}
	 * @return {@code this}
	 * @since 4.7
	 */
	public virtual PullCommand SetTagOpt(TagOpt tagOpt) {
		CheckCallable();
		this.tagOption = tagOpt;
		return this;
	}

	/*
	 * Set the fast forward mode. It is used if pull is configured to do a merge
	 * as opposed to rebase. If non-{@code null} takes precedence over the
	 * fast-forward mode configured in git config.
	 *
	 * @param fastForwardMode
	 *            corresponds to the --ff/--no-ff/--ff-only options. If
	 *            {@code null} use the value of {@code pull.ff} configured in
	 *            git config. If {@code pull.ff} is not configured fall back to
	 *            the value of {@code merge.ff}. If {@code merge.ff} is not
	 *            configured --ff is the built-in default.
	 * @return {@code this}
	 * @since 4.9
	 */
	public virtual PullCommand SetFastForward(MergeCommand.FastForwardMode fastForwardMode) {
		CheckCallable();
		this.fastForwardMode = fastForwardMode;
		return this;
	}

	/*
	 * Set the mode to be used for recursing into submodules.
	 *
	 * @param recurse
	 *            the
	 *            {@link org.eclipse.jgit.lib.SubmoduleConfig.FetchRecurseSubmodulesMode}
	 *            to be used for recursing into submodules
	 * @return {@code this}
	 * @since 4.7
	 * @see FetchCommand#setRecurseSubmodules(FetchRecurseSubmodulesMode)
	 */
	public virtual PullCommand SetRecurseSubmodules(SubmoduleConfig.FetchRecurseSubmodulesMode recurse) {
		this.submoduleRecurseMode = recurse;
		return this;
	}

	/*
	 * Reads the rebase mode to use for a pull command from the repository
	 * configuration. This is the value defined for the configurations
	 * {@code branch.[branchName].rebase}, or,if not set, {@code pull.rebase}.
	 * If neither is set, yields
	 * {@link org.eclipse.jgit.lib.BranchConfig.BranchRebaseMode#NONE}.
	 *
	 * @param branchName
	 *            name of the local branch
	 * @param config
	 *            the {@link org.eclipse.jgit.lib.Config} to read the value from
	 * @return the {@link org.eclipse.jgit.lib.BranchConfig.BranchRebaseMode}
	 * @since 4.5
	 */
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
