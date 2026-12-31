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
using IProgressMonitor = NGit.IProgressMonitor;
using InvalidConfigurationException = NGit.Api.Errors.InvalidConfigurationException;
using InvalidRemoteException = NGit.Api.Errors.InvalidRemoteException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NoRemoteRepositoryException = NGit.Errors.NoRemoteRepositoryException;
using NotSupportedException = NGit.Errors.NotSupportedException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using RefSpec = NGit.Transport.RefSpec;
using RevWalk = NGit.Revwalk.RevWalk;
using StoredConfig = NGit.StoredConfig;
using SubmoduleConfig = NGit.SubmoduleConfig;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;
using TagOpt = NGit.Transport.TagOpt;
using Transport = NGit.Transport.Transport;
using TransportException = NGit.Errors.TransportException;

/// <summary>
/// A class used to execute a <c>Fetch</c> command. It has setters for all
/// supported options and arguments of this command and a <c>call()</c> method
/// to finally execute the command.
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-fetch.html"/>
public class FetchCommand : TransportCommand<FetchCommand, FetchResult> {
	private string remote = Constants.DefaultRemoteName;

	private List<RefSpec> refSpecs;

	private IProgressMonitor monitor = NullProgressMonitor.Instance;

	private bool checkFetchedObjects;

	private bool? removeDeletedRefs;

	private bool dryRun;

	private bool thin = Transport.DefaultFetchThin;

	private TagOpt tagOption;

	private SubmoduleConfig.FetchRecurseSubmodulesMode submoduleRecurseMode = null;

	private FetchCommand.ICallback callback;

	private bool isForceUpdate;

	private string initialBranch;

	private int? depth;

	private Instant deepenSince;

	private List<string> shallowExcludes = new ArrayList<string>();

	private bool unshallow;

	/// <summary>Callback for status of fetch operation.</summary>
	[Sharpen.JavaName("Callback")]
	public interface ICallback {
		/// <summary>Notify fetching a submodule.</summary>
		/// <param name="name">the submodule name.</param>
		void FetchingSubmodule(string name);
	}

	public sealed class CallbackLambda(System.Action<string> body) : ICallback {
		public void FetchingSubmodule(string a0) {
			body(a0);
		}
	}

	/// <summary>Constructor for FetchCommand.</summary>
	/// <param name="repo">a <see cref="global::NGit.Repository"/> object.</param>
	protected internal FetchCommand(global::NGit.Repository repo) : base(repo) {
		refSpecs = new ArrayList<RefSpec>(3);
	}

	private SubmoduleConfig.FetchRecurseSubmodulesMode GetRecurseMode(string path) {
		// Use the caller-specified mode, if set
		if (submoduleRecurseMode != null) {
			return submoduleRecurseMode;
		}
		// Fall back to submodule.name.fetchRecurseSubmodules, if set
		SubmoduleConfig.FetchRecurseSubmodulesMode mode = repo.GetConfig().GetEnum<SubmoduleConfig.FetchRecurseSubmodulesMode>(SubmoduleConfig.FetchRecurseSubmodulesMode.Values(), ConfigConstants.ConfigSubmoduleSection, path, ConfigConstants.ConfigKeyFetchRecurseSubmodules);
		if (mode != null) {
			return mode;
		}
		// Fall back to fetch.recurseSubmodules, if set
		mode = repo.GetConfig().GetEnum<SubmoduleConfig.FetchRecurseSubmodulesMode>(SubmoduleConfig.FetchRecurseSubmodulesMode.Values(), ConfigConstants.ConfigFetchSection, null, ConfigConstants.ConfigKeyRecurseSubmodules);
		if (mode != null) {
			return mode;
		}
		// Default to on-demand mode
		return SubmoduleConfig.FetchRecurseSubmodulesMode.OnDemand;
	}

	private void FetchSubmodules(FetchResult results) {
		try {
			using (SubmoduleWalk walk = new SubmoduleWalk(repo))
			using (RevWalk revWalk = new RevWalk(repo))
			{
				// Walk over submodules in the parent repository's FETCH_HEAD.
				ObjectId fetchHead = repo.Resolve(Constants.FetchHead);
				if (fetchHead == null) {
					return;
				}
				if (revWalk.ParseAny(fetchHead).Type == Constants.ObjBlob) {
					return;
				}
				walk.SetTree(revWalk.ParseTree(fetchHead));
				while (walk.Next()) {
					using (global::NGit.Repository submoduleRepo = walk.Repository)
					{
						// Skip submodules that don't exist locally (have not been
						// cloned), are not registered in the .gitmodules file, or
						// not registered in the parent repository's config.
						if (submoduleRepo == null || walk.GetModulesPath() == null || walk.GetConfigUrl() == null) {
							continue;
						}
						SubmoduleConfig.FetchRecurseSubmodulesMode recurseMode = GetRecurseMode(walk.Path);
						// When the fetch mode is "yes" we always fetch. When the
						// mode is "on demand", we only fetch if the submodule's
						// revision was updated to an object that is not currently
						// present in the submodule.
						if ((recurseMode == SubmoduleConfig.FetchRecurseSubmodulesMode.OnDemand && !submoduleRepo.ObjectDatabase.Has(walk.ObjectId)) || recurseMode == SubmoduleConfig.FetchRecurseSubmodulesMode.Yes) {
							FetchCommand f = (new FetchCommand(submoduleRepo)).SetProgressMonitor(monitor).SetTagOpt(tagOption).SetCheckFetchedObjects(checkFetchedObjects).SetRemoveDeletedRefs(IsRemoveDeletedRefs()).SetThin(thin).SetRefSpecs(ApplyOptions(refSpecs)).SetDryRun(dryRun).SetRecurseSubmodules(recurseMode);
							Configure<FetchCommand, FetchResult>(f);
							if (callback != null) {
								callback.FetchingSubmodule(walk.Path);
							}
							results.AddSubmodule(walk.Path, f.Call());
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

	/// <summary>
	/// Execute the <c>fetch</c> command with all the options and parameters
	/// collected by the setter methods of this class. Each instance of this
	/// class should only be used for one invocation of the command (means: one
	/// call to <c>call()</c>)
	/// </summary>
	public override FetchResult Call() {
		CheckCallable();
		try {
			using (Transport transport = Transport.Open(repo, remote))
			{
				transport.CheckFetchedObjects = checkFetchedObjects;
				transport.RemoveDeletedRefs = IsRemoveDeletedRefs();
				transport.IsDryRun = dryRun;
				if (tagOption != null) {
					transport.TagOpt = tagOption;
				}
				transport.FetchThin = thin;
				if (depth != null) {
					transport.Depth = depth;
				}
				if (unshallow) {
					if (depth != null) {
						throw new System.InvalidOperationException(JGitText.Get().depthWithUnshallow);
					}
					transport.SetDepth(Constants.InfiniteDepth);
				}
				if (deepenSince != null) {
					transport.DeepenSince = deepenSince;
				}
				transport.DeepenNots = shallowExcludes;
				Configure(transport);
				FetchResult result = transport.Fetch(monitor, ApplyOptions(refSpecs), initialBranch);
				if (!repo.IsBare) {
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
		if (!IsForceUpdate) {
			return refSpecs2;
		}
		List<RefSpec> updated = new ArrayList<RefSpec>(3);
		foreach (RefSpec refSpec in refSpecs2) {
			updated.Add(refSpec.SetForceUpdate(true));
		}
		return updated;
	}

	/// <summary>Set the mode to be used for recursing into submodules.</summary>
	/// <param name="recurse">
	/// corresponds to the
	///            --recurse-submodules/--no-recurse-submodules options. If
	///            <c>null</c> use the value of the
	///            <c>submodule.name.fetchRecurseSubmodules</c> option
	///            configured per submodule. If not specified there, use the
	///            value of the <c>fetch.recurseSubmodules</c> option configured
	///            in git config. If not configured in either, "on-demand" is the
	///            built-in default.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand SetRecurseSubmodules(SubmoduleConfig.FetchRecurseSubmodulesMode recurse) {
		CheckCallable();
		submoduleRecurseMode = recurse;
		return this;
	}

	/// <summary>
	/// The remote (uri or name) used for the fetch operation. If no remote is
	/// set, the default value of <c>Constants.DEFAULT_REMOTE_NAME</c> will
	/// be used.
	/// </summary>
	/// <seealso cref="Constants.DefaultRemoteName"/>
	/// <param name="remote">name of a remote</param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand SetRemote(string remote) {
		CheckCallable();
		this.remote = remote;
		return this;
	}

	/// <summary>Get the remote</summary>
	/// <value>the remote used for the remote operation</value>
	public virtual string Remote => remote;

	/// <summary>Get timeout</summary>
	/// <value>the timeout used for the fetch operation</value>
	public virtual int Timeout => timeout;

	/// <summary>Whether to check received objects for validity</summary>
	/// <value>whether to check received objects for validity</value>
	public virtual bool IsCheckFetchedObjects => checkFetchedObjects;

	/// <summary>If set to <c>true</c>, objects received will be checked for validity</summary>
	/// <param name="checkFetchedObjects">whether to check objects for validity</param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand SetCheckFetchedObjects(bool checkFetchedObjects) {
		CheckCallable();
		this.checkFetchedObjects = checkFetchedObjects;
		return this;
	}

	/// <summary>Whether to remove refs which no longer exist in the source</summary>
	/// <returns>whether to remove refs which no longer exist in the source</returns>
	public virtual bool IsRemoveDeletedRefs() {
		if (removeDeletedRefs != null) {
			return removeDeletedRefs.BooleanValue();
		}
		// fall back to configuration
		bool result = false;
		StoredConfig config = repo.GetConfig();
		result = config.GetBoolean(ConfigConstants.ConfigFetchSection, null, ConfigConstants.ConfigKeyPrune, result);
		result = config.GetBoolean(ConfigConstants.ConfigRemoteSection, remote, ConfigConstants.ConfigKeyPrune, result);
		return result;
	}

	/// <summary>
	/// If set to <c>true</c>, refs are removed which no longer exist in the
	/// source
	/// </summary>
	/// <param name="removeDeletedRefs">whether to remove deleted <c>Ref</c>s</param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand SetRemoveDeletedRefs(bool removeDeletedRefs) {
		CheckCallable();
		this.removeDeletedRefs = Boolean.ValueOf(removeDeletedRefs);
		return this;
	}

	/// <summary>Get progress monitor</summary>
	/// <value>the progress monitor for the fetch operation</value>
	public virtual IProgressMonitor ProgressMonitor => monitor;

	/// <summary>
	/// The progress monitor associated with the fetch operation. By default,
	/// this is set to <c>NullProgressMonitor</c>
	/// </summary>
	/// <seealso cref="NullProgressMonitor"/>
	/// <param name="monitor">a <see cref="IProgressMonitor"/></param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand SetProgressMonitor(IProgressMonitor monitor) {
		CheckCallable();
		if (monitor == null) {
			monitor = NullProgressMonitor.Instance;
		}
		this.monitor = monitor;
		return this;
	}

	/// <summary>Get list of <c>RefSpec</c>s</summary>
	/// <value>the ref specs</value>
	public virtual List<RefSpec> RefSpecs => refSpecs;

	/// <summary>The ref specs to be used in the fetch operation</summary>
	/// <param name="specs">String representation of <c>RefSpec</c>s</param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand SetRefSpecs(params string[] specs) {
		return SetRefSpecs(Arrays.Stream<string>(specs).Map<RefSpec>(new FunctionLambda<string, RefSpec>((a0_) => new RefSpec(a0_))).Collect<List<RefSpec>, object>(Collectors.ToList<RefSpec>()));
	}

	/// <summary>The ref specs to be used in the fetch operation</summary>
	/// <param name="specs">one or multiple <see cref="RefSpec"/>s</param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand SetRefSpecs(params RefSpec[] specs) {
		return SetRefSpecs(Arrays.AsList<RefSpec>(specs));
	}

	/// <summary>The ref specs to be used in the fetch operation</summary>
	/// <param name="specs">list of <see cref="RefSpec"/>s</param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand SetRefSpecs(List<RefSpec> specs) {
		CheckCallable();
		this.refSpecs.Clear();
		this.refSpecs.AddAll(specs);
		return this;
	}

	/// <summary>Whether to do a dry run</summary>
	/// <value>the dry run preference for the fetch operation</value>
	public virtual bool IsDryRun => dryRun;

	/// <summary>Sets whether the fetch operation should be a dry run</summary>
	/// <param name="dryRun">whether to do a dry run</param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand SetDryRun(bool dryRun) {
		CheckCallable();
		this.dryRun = dryRun;
		return this;
	}

	/// <summary>Get thin-pack preference</summary>
	/// <value>the thin-pack preference for fetch operation</value>
	public virtual bool IsThin => thin;

	/// <summary>
	/// Sets the thin-pack preference for fetch operation.
	///
	/// Default setting is Transport.DEFAULT_FETCH_THIN
	/// </summary>
	/// <param name="thinPack">the thin-pack preference</param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand SetThin(bool thinPack) {
		CheckCallable();
		this.thin = thinPack;
		return this;
	}

	/// <summary>Sets the specification of annotated tag behavior during fetch</summary>
	/// <param name="tagOpt">the <see cref="TagOpt"/></param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand SetTagOpt(TagOpt tagOpt) {
		CheckCallable();
		this.tagOption = tagOpt;
		return this;
	}

	/// <summary>Set the initial branch</summary>
	/// <param name="branch">
	/// the initial branch to check out when cloning the repository.
	///            Can be specified as ref name (<c>refs/heads/master</c>),
	///            branch name (<c>master</c>) or tag name
	///            (<c>v1.2.3</c>). The default is to use the branch
	///            pointed to by the cloned repository's HEAD and can be
	///            requested by passing <c>null</c> or <c>HEAD</c>.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand SetInitialBranch(string branch) {
		this.initialBranch = branch;
		return this;
	}

	/// <summary>Register a progress callback.</summary>
	/// <param name="callback">the callback</param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand SetCallback(FetchCommand.ICallback callback) {
		this.callback = callback;
		return this;
	}

	/// <summary>Whether fetch --force option is enabled</summary>
	/// <value>whether refs affected by the fetch are updated forcefully</value>
	public virtual bool IsForceUpdate => this.isForceUpdate;

	/// <summary>Set fetch --force option</summary>
	/// <param name="force">whether to update refs affected by the fetch forcefully</param>
	/// <returns>this command</returns>
	public virtual FetchCommand SetForceUpdate(bool force) {
		this.isForceUpdate = force;
		return this;
	}

	/// <summary>
	/// Limits fetching to the specified number of commits from the tip of each
	/// remote branch history.
	/// </summary>
	/// <param name="depth">the depth</param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand SetDepth(int depth) {
		if (depth < 1) {
			throw new System.ArgumentException(JGitText.Get().depthMustBeAt1);
		}
		this.depth = Integer.ValueOf(depth);
		return this;
	}

	/// <summary>
	/// Deepens or shortens the history of a shallow repository to include all
	/// reachable commits after a specified time.
	/// </summary>
	/// <param name="shallowSince">the timestammp; must not be <c>null</c></param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand SetShallowSince(OffsetDateTime shallowSince) {
		this.deepenSince = shallowSince.ToInstant();
		return this;
	}

	/// <summary>
	/// Deepens or shortens the history of a shallow repository to include all
	/// reachable commits after a specified time.
	/// </summary>
	/// <param name="shallowSince">the timestammp; must not be <c>null</c></param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand SetShallowSince(Instant shallowSince) {
		this.deepenSince = shallowSince;
		return this;
	}

	/// <summary>
	/// Deepens or shortens the history of a shallow repository to exclude
	/// commits reachable from a specified remote branch or tag.
	/// </summary>
	/// <param name="shallowExclude">the ref or commit; must not be <c>null</c></param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand AddShallowExclude(string shallowExclude) {
		shallowExcludes.Add(shallowExclude);
		return this;
	}

	/// <summary>
	/// Creates a shallow clone with a history, excluding commits reachable from
	/// a specified remote branch or tag.
	/// </summary>
	/// <param name="shallowExclude">the commit; must not be <c>null</c></param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand AddShallowExclude(ObjectId shallowExclude) {
		shallowExcludes.Add(shallowExclude.Name());
		return this;
	}

	/// <summary>
	/// If the source repository is complete, converts a shallow repository to a
	/// complete one, removing all the limitations imposed by shallow
	/// repositories.
	///
	/// If the source repository is shallow, fetches as much as possible so that
	/// the current repository has the same history as the source repository.
	/// </summary>
	/// <param name="unshallow">whether to unshallow or not</param>
	/// <returns><c>this</c></returns>
	public virtual FetchCommand SetUnshallow(bool unshallow) {
		this.unshallow = unshallow;
		return this;
	}

	internal virtual void SetShallowExcludes(List<string> shallowExcludes) {
		this.shallowExcludes = shallowExcludes;
	}
}
