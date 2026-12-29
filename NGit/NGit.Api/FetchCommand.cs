/*
 * Copyright (C) 2010, 2022 Chris Aniszczyk <caniszczyk@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using ConfigConstants = NGit.ConfigConstants;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using Constants = NGit.Constants;
using FetchResult = NGit.Transport.FetchResult;
using InvalidConfigurationException = NGit.Api.Errors.InvalidConfigurationException;
using InvalidRemoteException = NGit.Api.Errors.InvalidRemoteException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NoRemoteRepositoryException = NGit.Errors.NoRemoteRepositoryException;
using NotSupportedException = NGit.Errors.NotSupportedException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ProgressMonitor = NGit.ProgressMonitor;
using RefSpec = NGit.Transport.RefSpec;
using Repository = NGit.Repository;
using RevWalk = NGit.Revwalk.RevWalk;
using StoredConfig = NGit.StoredConfig;
using SubmoduleConfig = NGit.SubmoduleConfig;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;
using TagOpt = NGit.Transport.TagOpt;
using Transport = NGit.Transport.Transport;
using TransportException = NGit.Errors.TransportException;

/*
 * A class used to execute a {@code Fetch} command. It has setters for all
 * supported options and arguments of this command and a {@link #call()} method
 * to finally execute the command.
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-fetch.html"
 *      >Git documentation about Fetch</a>
 */
public class FetchCommand : TransportCommand<FetchCommand, FetchResult> {
	private string remote = Constants.DEFAULT_REMOTE_NAME;

	private List<RefSpec> refSpecs;

	private ProgressMonitor monitor = NullProgressMonitor.INSTANCE;

	private bool checkFetchedObjects;

	private bool? removeDeletedRefs;

	private bool dryRun;

	private bool thin = Transport.DEFAULT_FETCH_THIN;

	private TagOpt tagOption;

	private SubmoduleConfig.FetchRecurseSubmodulesMode submoduleRecurseMode = null;

	private FetchCommand.Callback callback;

	private bool isForceUpdate;

	private string initialBranch;

	private int? depth;

	private Instant deepenSince;

	private List<string> shallowExcludes = new ArrayList<string>();

	private bool unshallow;

	/*
	 * Callback for status of fetch operation.
	 *
	 * @since 4.8
	 *
	 */
	public interface Callback {
		/*
		 * Notify fetching a submodule.
		 *
		 * @param name
		 *            the submodule name.
		 */
		void FetchingSubmodule(string name);
	}

	public sealed class CallbackLambda(System.Action<string> body) : Callback {
		public void FetchingSubmodule(string a0) {
			body(a0);
		}
	}

	/*
	 * Constructor for FetchCommand.
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 */
	protected internal FetchCommand(Repository repo) : base(repo) {
		refSpecs = new ArrayList<RefSpec>(3);
	}

	private SubmoduleConfig.FetchRecurseSubmodulesMode GetRecurseMode(string path) {
		// Use the caller-specified mode, if set
		if (submoduleRecurseMode != null) {
			return submoduleRecurseMode;
		}
		// Fall back to submodule.name.fetchRecurseSubmodules, if set
		SubmoduleConfig.FetchRecurseSubmodulesMode mode = repo.GetConfig().GetEnum<SubmoduleConfig.FetchRecurseSubmodulesMode>(SubmoduleConfig.FetchRecurseSubmodulesMode.Values(), ConfigConstants.CONFIG_SUBMODULE_SECTION, path, ConfigConstants.CONFIG_KEY_FETCH_RECURSE_SUBMODULES);
		if (mode != null) {
			return mode;
		}
		// Fall back to fetch.recurseSubmodules, if set
		mode = repo.GetConfig().GetEnum<SubmoduleConfig.FetchRecurseSubmodulesMode>(SubmoduleConfig.FetchRecurseSubmodulesMode.Values(), ConfigConstants.CONFIG_FETCH_SECTION, null, ConfigConstants.CONFIG_KEY_RECURSE_SUBMODULES);
		if (mode != null) {
			return mode;
		}
		// Default to on-demand mode
		return SubmoduleConfig.FetchRecurseSubmodulesMode.ON_DEMAND;
	}

	private void FetchSubmodules(FetchResult results) {
		try {
			using (SubmoduleWalk walk = new SubmoduleWalk(repo))
			using (RevWalk revWalk = new RevWalk(repo))
			{
				// Walk over submodules in the parent repository's FETCH_HEAD.
				ObjectId fetchHead = repo.Resolve(Constants.FETCH_HEAD);
				if (fetchHead == null) {
					return;
				}
				if (revWalk.ParseAny(fetchHead).GetType() == Constants.OBJ_BLOB) {
					return;
				}
				walk.SetTree(revWalk.ParseTree(fetchHead));
				while (walk.Next()) {
					using (Repository submoduleRepo = walk.GetRepository())
					{
						// Skip submodules that don't exist locally (have not been
						// cloned), are not registered in the .gitmodules file, or
						// not registered in the parent repository's config.
						if (submoduleRepo == null || walk.GetModulesPath() == null || walk.GetConfigUrl() == null) {
							continue;
						}
						SubmoduleConfig.FetchRecurseSubmodulesMode recurseMode = GetRecurseMode(walk.GetPath());
						// When the fetch mode is "yes" we always fetch. When the
						// mode is "on demand", we only fetch if the submodule's
						// revision was updated to an object that is not currently
						// present in the submodule.
						if ((recurseMode == SubmoduleConfig.FetchRecurseSubmodulesMode.ON_DEMAND && !submoduleRepo.GetObjectDatabase().Has(walk.GetObjectId())) || recurseMode == SubmoduleConfig.FetchRecurseSubmodulesMode.YES) {
							FetchCommand f = (new FetchCommand(submoduleRepo)).SetProgressMonitor(monitor).SetTagOpt(tagOption).SetCheckFetchedObjects(checkFetchedObjects).SetRemoveDeletedRefs(IsRemoveDeletedRefs()).SetThin(thin).SetRefSpecs(ApplyOptions(refSpecs)).SetDryRun(dryRun).SetRecurseSubmodules(recurseMode);
							Configure<FetchCommand, FetchResult>(f);
							if (callback != null) {
								callback.FetchingSubmodule(walk.GetPath());
							}
							results.AddSubmodule(walk.GetPath(), f.Call());
						}
					}
				}
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		catch (ConfigInvalidException e) {
			throw new InvalidConfigurationException(e.Message, e);
		}
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Execute the {@code fetch} command with all the options and parameters
	 * collected by the setter methods of this class. Each instance of this
	 * class should only be used for one invocation of the command (means: one
	 * call to {@link #call()})
	 */
	public override FetchResult Call() {
		CheckCallable();
		try {
			using (Transport transport = Transport.Open(repo, remote))
			{
				transport.SetCheckFetchedObjects(checkFetchedObjects);
				transport.SetRemoveDeletedRefs(IsRemoveDeletedRefs());
				transport.SetDryRun(dryRun);
				if (tagOption != null) {
					transport.SetTagOpt(tagOption);
				}
				transport.SetFetchThin(thin);
				if (depth != null) {
					transport.SetDepth(depth);
				}
				if (unshallow) {
					if (depth != null) {
						throw new System.InvalidOperationException(JGitText.Get().depthWithUnshallow);
					}
					transport.SetDepth(Constants.INFINITE_DEPTH);
				}
				if (deepenSince != null) {
					transport.SetDeepenSince(deepenSince);
				}
				transport.SetDeepenNots(shallowExcludes);
				Configure(transport);
				FetchResult result = transport.Fetch(monitor, ApplyOptions(refSpecs), initialBranch);
				if (!repo.IsBare()) {
					FetchSubmodules(result);
				}
				return result;
			}
		}
		catch (NoRemoteRepositoryException e) {
			throw new InvalidRemoteException(MessageFormat.Format(JGitText.Get().invalidRemote, remote), e);
		}
		catch (TransportException e) {
			throw new global::NGit.Api.Errors.TransportException(e.Message, e);
		}
		catch (URISyntaxException e) {
			throw new InvalidRemoteException(MessageFormat.Format(JGitText.Get().invalidRemote, remote), e);
		}
		catch (NotSupportedException e) {
			throw new JGitInternalException(JGitText.Get().exceptionCaughtDuringExecutionOfFetchCommand, e);
		}
	}

	private List<RefSpec> ApplyOptions(List<RefSpec> refSpecs2) {
		if (!IsForceUpdate()) {
			return refSpecs2;
		}
		List<RefSpec> updated = new ArrayList<RefSpec>(3);
		foreach (RefSpec refSpec in refSpecs2) {
			updated.Add(refSpec.SetForceUpdate(true));
		}
		return updated;
	}

	/*
	 * Set the mode to be used for recursing into submodules.
	 *
	 * @param recurse
	 *            corresponds to the
	 *            --recurse-submodules/--no-recurse-submodules options. If
	 *            {@code null} use the value of the
	 *            {@code submodule.name.fetchRecurseSubmodules} option
	 *            configured per submodule. If not specified there, use the
	 *            value of the {@code fetch.recurseSubmodules} option configured
	 *            in git config. If not configured in either, "on-demand" is the
	 *            built-in default.
	 * @return {@code this}
	 * @since 4.7
	 */
	public virtual FetchCommand SetRecurseSubmodules(SubmoduleConfig.FetchRecurseSubmodulesMode recurse) {
		CheckCallable();
		submoduleRecurseMode = recurse;
		return this;
	}

	/*
	 * The remote (uri or name) used for the fetch operation. If no remote is
	 * set, the default value of <code>Constants.DEFAULT_REMOTE_NAME</code> will
	 * be used.
	 *
	 * @see Constants#DEFAULT_REMOTE_NAME
	 * @param remote
	 *            name of a remote
	 * @return {@code this}
	 */
	public virtual FetchCommand SetRemote(string remote) {
		CheckCallable();
		this.remote = remote;
		return this;
	}

	/*
	 * Get the remote
	 *
	 * @return the remote used for the remote operation
	 */
	public virtual string GetRemote() {
		return remote;
	}

	/*
	 * Get timeout
	 *
	 * @return the timeout used for the fetch operation
	 */
	public virtual int GetTimeout() {
		return timeout;
	}

	/*
	 * Whether to check received objects for validity
	 *
	 * @return whether to check received objects for validity
	 */
	public virtual bool IsCheckFetchedObjects() {
		return checkFetchedObjects;
	}

	/*
	 * If set to {@code true}, objects received will be checked for validity
	 *
	 * @param checkFetchedObjects
	 *            whether to check objects for validity
	 * @return {@code this}
	 */
	public virtual FetchCommand SetCheckFetchedObjects(bool checkFetchedObjects) {
		CheckCallable();
		this.checkFetchedObjects = checkFetchedObjects;
		return this;
	}

	/*
	 * Whether to remove refs which no longer exist in the source
	 *
	 * @return whether to remove refs which no longer exist in the source
	 */
	public virtual bool IsRemoveDeletedRefs() {
		if (removeDeletedRefs != null) {
			return removeDeletedRefs.BooleanValue();
		}
		// fall back to configuration
		bool result = false;
		StoredConfig config = repo.GetConfig();
		result = config.GetBoolean(ConfigConstants.CONFIG_FETCH_SECTION, null, ConfigConstants.CONFIG_KEY_PRUNE, result);
		result = config.GetBoolean(ConfigConstants.CONFIG_REMOTE_SECTION, remote, ConfigConstants.CONFIG_KEY_PRUNE, result);
		return result;
	}

	/*
	 * If set to {@code true}, refs are removed which no longer exist in the
	 * source
	 *
	 * @param removeDeletedRefs
	 *            whether to remove deleted {@code Ref}s
	 * @return {@code this}
	 */
	public virtual FetchCommand SetRemoveDeletedRefs(bool removeDeletedRefs) {
		CheckCallable();
		this.removeDeletedRefs = Boolean.ValueOf(removeDeletedRefs);
		return this;
	}

	/*
	 * Get progress monitor
	 *
	 * @return the progress monitor for the fetch operation
	 */
	public virtual ProgressMonitor GetProgressMonitor() {
		return monitor;
	}

	/*
	 * The progress monitor associated with the fetch operation. By default,
	 * this is set to <code>NullProgressMonitor</code>
	 *
	 * @see NullProgressMonitor
	 * @param monitor
	 *            a {@link org.eclipse.jgit.lib.ProgressMonitor}
	 * @return {@code this}
	 */
	public virtual FetchCommand SetProgressMonitor(ProgressMonitor monitor) {
		CheckCallable();
		if (monitor == null) {
			monitor = NullProgressMonitor.INSTANCE;
		}
		this.monitor = monitor;
		return this;
	}

	/*
	 * Get list of {@code RefSpec}s
	 *
	 * @return the ref specs
	 */
	public virtual List<RefSpec> GetRefSpecs() {
		return refSpecs;
	}

	/*
	 * The ref specs to be used in the fetch operation
	 *
	 * @param specs
	 *            String representation of {@code RefSpec}s
	 * @return {@code this}
	 * @since 4.9
	 */
	public virtual FetchCommand SetRefSpecs(params string[] specs) {
		return SetRefSpecs(Arrays.Stream<string>(specs).Map<RefSpec>(new FunctionLambda<string, RefSpec>((a0_) => new RefSpec(a0_))).Collect<List<RefSpec>, object>(Collectors.ToList<RefSpec>()));
	}

	/*
	 * The ref specs to be used in the fetch operation
	 *
	 * @param specs
	 *            one or multiple {@link org.eclipse.jgit.transport.RefSpec}s
	 * @return {@code this}
	 */
	public virtual FetchCommand SetRefSpecs(params RefSpec[] specs) {
		return SetRefSpecs(Arrays.AsList<RefSpec>(specs));
	}

	/*
	 * The ref specs to be used in the fetch operation
	 *
	 * @param specs
	 *            list of {@link org.eclipse.jgit.transport.RefSpec}s
	 * @return {@code this}
	 */
	public virtual FetchCommand SetRefSpecs(List<RefSpec> specs) {
		CheckCallable();
		this.refSpecs.Clear();
		this.refSpecs.AddAll(specs);
		return this;
	}

	/*
	 * Whether to do a dry run
	 *
	 * @return the dry run preference for the fetch operation
	 */
	public virtual bool IsDryRun() {
		return dryRun;
	}

	/*
	 * Sets whether the fetch operation should be a dry run
	 *
	 * @param dryRun
	 *            whether to do a dry run
	 * @return {@code this}
	 */
	public virtual FetchCommand SetDryRun(bool dryRun) {
		CheckCallable();
		this.dryRun = dryRun;
		return this;
	}

	/*
	 * Get thin-pack preference
	 *
	 * @return the thin-pack preference for fetch operation
	 */
	public virtual bool IsThin() {
		return thin;
	}

	/*
	 * Sets the thin-pack preference for fetch operation.
	 *
	 * Default setting is Transport.DEFAULT_FETCH_THIN
	 *
	 * @param thinPack
	 *            the thin-pack preference
	 * @return {@code this}
	 */
	public virtual FetchCommand SetThin(bool thinPack) {
		CheckCallable();
		this.thin = thinPack;
		return this;
	}

	/*
	 * Sets the specification of annotated tag behavior during fetch
	 *
	 * @param tagOpt
	 *            the {@link org.eclipse.jgit.transport.TagOpt}
	 * @return {@code this}
	 */
	public virtual FetchCommand SetTagOpt(TagOpt tagOpt) {
		CheckCallable();
		this.tagOption = tagOpt;
		return this;
	}

	/*
	 * Set the initial branch
	 *
	 * @param branch
	 *            the initial branch to check out when cloning the repository.
	 *            Can be specified as ref name (<code>refs/heads/master</code>),
	 *            branch name (<code>master</code>) or tag name
	 *            (<code>v1.2.3</code>). The default is to use the branch
	 *            pointed to by the cloned repository's HEAD and can be
	 *            requested by passing {@code null} or <code>HEAD</code>.
	 * @return {@code this}
	 * @since 5.11
	 */
	public virtual FetchCommand SetInitialBranch(string branch) {
		this.initialBranch = branch;
		return this;
	}

	/*
	 * Register a progress callback.
	 *
	 * @param callback
	 *            the callback
	 * @return {@code this}
	 * @since 4.8
	 */
	public virtual FetchCommand SetCallback(FetchCommand.Callback callback) {
		this.callback = callback;
		return this;
	}

	/*
	 * Whether fetch --force option is enabled
	 *
	 * @return whether refs affected by the fetch are updated forcefully
	 * @since 5.0
	 */
	public virtual bool IsForceUpdate() {
		return this.isForceUpdate;
	}

	/*
	 * Set fetch --force option
	 *
	 * @param force
	 *            whether to update refs affected by the fetch forcefully
	 * @return this command
	 * @since 5.0
	 */
	public virtual FetchCommand SetForceUpdate(bool force) {
		this.isForceUpdate = force;
		return this;
	}

	/*
	 * Limits fetching to the specified number of commits from the tip of each
	 * remote branch history.
	 *
	 * @param depth
	 *            the depth
	 * @return {@code this}
	 *
	 * @since 6.3
	 */
	public virtual FetchCommand SetDepth(int depth) {
		if (depth < 1) {
			throw new System.ArgumentException(JGitText.Get().depthMustBeAt1);
		}
		this.depth = Integer.ValueOf(depth);
		return this;
	}

	/*
	 * Deepens or shortens the history of a shallow repository to include all
	 * reachable commits after a specified time.
	 *
	 * @param shallowSince
	 *            the timestammp; must not be {@code null}
	 * @return {@code this}
	 *
	 * @since 6.3
	 */
	public virtual FetchCommand SetShallowSince(OffsetDateTime shallowSince) {
		this.deepenSince = shallowSince.ToInstant();
		return this;
	}

	/*
	 * Deepens or shortens the history of a shallow repository to include all
	 * reachable commits after a specified time.
	 *
	 * @param shallowSince
	 *            the timestammp; must not be {@code null}
	 * @return {@code this}
	 *
	 * @since 6.3
	 */
	public virtual FetchCommand SetShallowSince(Instant shallowSince) {
		this.deepenSince = shallowSince;
		return this;
	}

	/*
	 * Deepens or shortens the history of a shallow repository to exclude
	 * commits reachable from a specified remote branch or tag.
	 *
	 * @param shallowExclude
	 *            the ref or commit; must not be {@code null}
	 * @return {@code this}
	 *
	 * @since 6.3
	 */
	public virtual FetchCommand AddShallowExclude(string shallowExclude) {
		shallowExcludes.Add(shallowExclude);
		return this;
	}

	/*
	 * Creates a shallow clone with a history, excluding commits reachable from
	 * a specified remote branch or tag.
	 *
	 * @param shallowExclude
	 *            the commit; must not be {@code null}
	 * @return {@code this}
	 *
	 * @since 6.3
	 */
	public virtual FetchCommand AddShallowExclude(ObjectId shallowExclude) {
		shallowExcludes.Add(shallowExclude.Name());
		return this;
	}

	/*
	 * If the source repository is complete, converts a shallow repository to a
	 * complete one, removing all the limitations imposed by shallow
	 * repositories.
	 *
	 * If the source repository is shallow, fetches as much as possible so that
	 * the current repository has the same history as the source repository.
	 *
	 * @param unshallow
	 *            whether to unshallow or not
	 * @return {@code this}
	 *
	 * @since 6.3
	 */
	public virtual FetchCommand SetUnshallow(bool unshallow) {
		this.unshallow = unshallow;
		return this;
	}

	internal virtual void SetShallowExcludes(List<string> shallowExcludes) {
		this.shallowExcludes = shallowExcludes;
	}
}
