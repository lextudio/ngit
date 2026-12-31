/*
 * Copyright (C) 2011, 2022 Chris Aniszczyk <caniszczyk@gmail.com> and others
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
using BaseRepositoryBuilder = NGit.BaseRepositoryBuilder;
using BranchConfig = NGit.BranchConfig;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using DirCache = NGit.Dircache.DirCache;
using DirCacheCheckout = NGit.Dircache.DirCacheCheckout;
using FS = NGit.Util.FS;
using FetchResult = NGit.Transport.FetchResult;
using FileUtils = NGit.Util.FileUtils;
using GitAPIException = NGit.Api.Errors.GitAPIException;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using IRepositoryBuilderFactory = NGit.IRepositoryBuilderFactory;
using InvalidRemoteException = NGit.Api.Errors.InvalidRemoteException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using RefSpec = NGit.Transport.RefSpec;
using RefUpdate = NGit.RefUpdate;
using RemoteConfig = NGit.Transport.RemoteConfig;
using RepositoryBuilder = NGit.RepositoryBuilder;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using ShutdownHook = NGit.Internal.Util.ShutdownHook;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;
using TagOpt = NGit.Transport.TagOpt;
using URIish = NGit.Transport.URIish;

/// <summary>Clone a repository into a new working directory</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-clone.html"/>
public class CloneCommand : TransportCommand<CloneCommand, Git> {
	private string uri;

	private File directory;

	private File gitDir;

	private bool bare;

	private bool relativePaths;

	private FS fs;

	private IRepositoryBuilderFactory repositoryBuilderFactory;

	private string remote = Constants.DefaultRemoteName;

	private string branch = Constants.Head;

	private IProgressMonitor monitor = NullProgressMonitor.Instance;

	private bool cloneAllBranches;

	private bool mirror;

	private bool cloneSubmodules;

	private bool noCheckout;

	private Collection<string> branchesToClone;

	private CloneCommand.ICallback callback;

	private bool directoryExistsInitially;

	private bool gitDirExistsInitially;

	private CloneCommand.FETCH_TYPE fetchType;

	private TagOpt tagOption;

	private int? depth;

	private Instant shallowSince;

	private List<string> shallowExcludes = new ArrayList<string>();

	private ShutdownHook.IListener shutdownListener;

	internal class FETCH_TYPE : Sharpen.Enum {
		[Sharpen.JavaName("MULTIPLE_BRANCHES")] public static readonly FETCH_TYPE MultipleBranches = (FETCH_TYPE)new FETCH_TYPE().Init("MULTIPLE_BRANCHES", 0);

		[Sharpen.JavaName("ALL_BRANCHES")] public static readonly FETCH_TYPE AllBranches = (FETCH_TYPE)new FETCH_TYPE().Init("ALL_BRANCHES", 1);

		[Sharpen.JavaName("MIRROR")] public static readonly FETCH_TYPE Mirror = (FETCH_TYPE)new FETCH_TYPE().Init("MIRROR", 2);

		private static readonly FETCH_TYPE[] values_ = { MultipleBranches, AllBranches, Mirror };

		public static FETCH_TYPE[] Values() {
			return (FETCH_TYPE[])values_.Clone();
		}

		public static FETCH_TYPE ValueOf(string name) {
			return (FETCH_TYPE)Sharpen.Enum.ValueOf(typeof(FETCH_TYPE), name);
		}
	}

	/// <summary>Callback for status of clone operation.</summary>
	[Sharpen.JavaName("Callback")]
	public interface ICallback {
		/// <summary>Notify initialized submodules.</summary>
		/// <param name="submodules">the submodules</param>
		void InitializedSubmodules(Collection<string> submodules);

		/// <summary>Notify starting to clone a submodule.</summary>
		/// <param name="path">the submodule path</param>
		void CloningSubmodule(string path);

		/// <summary>Notify checkout of commit</summary>
		/// <param name="commit">the id of the commit being checked out</param>
		/// <param name="path">the submodule path</param>
		void CheckingOut(AnyObjectId commit, string path);
	}

	/// <summary>Create clone command with no repository set</summary>
	public CloneCommand() : base(null) {
		Init_();
	}

	/// <summary>Get the git directory. This is primarily used for tests.</summary>
	/// <value>the git directory</value>
	internal virtual File Directory => directory;

	/// <summary>
	/// Executes the <c>Clone</c> command.
	///
	/// The Git instance returned by this command needs to be closed by the
	/// caller to free resources held by the underlying <see cref="global::NGit.Repository"/>
	/// instance. It is recommended to call this method as soon as you don't need
	/// a reference to this <see cref="Git"/> instance and the underlying
	/// <see cref="global::NGit.Repository"/> instance anymore.
	/// </summary>
	public override Git Call() {
		URIish u = null;
		try {
			u = new URIish(uri);
			VerifyDirectories(u);
		}
		catch (URISyntaxException e) {
			throw new InvalidRemoteException(MessageFormat.Format(JGitText.Get().invalidURL, uri), e);
		}
		SetFetchType();
		global::NGit.Repository repository = Init();
		FetchResult fetchResult = null;
		ShutdownHook.Instance.Register(shutdownListener);
		try {
			fetchResult = Fetch(repository, u);
		}
		catch (System.IO.IOException ioe) {
			if (repository != null) {
				repository.Close();
			}
			Cleanup();
			throw new JGitInternalException(ioe.Message, ioe);
		}
		catch (URISyntaxException e) {
			if (repository != null) {
				repository.Close();
			}
			Cleanup();
			throw new InvalidRemoteException(MessageFormat.Format(JGitText.Get().invalidRemote, remote), e);
		}
		catch (GitAPIException e) {
			if (repository != null) {
				repository.Close();
			}
			Cleanup();
			throw e;
		}
		catch (System.Exception e) when (Sharpen.Throwables.IsRuntime(e)) {
			if (repository != null) {
				repository.Close();
			}
			Cleanup();
			throw e;
		}
		finally {
			ShutdownHook.Instance.Unregister(shutdownListener);
		}
		try {
			Checkout(repository, fetchResult);
		}
		catch (System.IO.IOException ioe) {
			repository.Close();
			throw new JGitInternalException(ioe.Message, ioe);
		}
		catch (GitAPIException e) {
			repository.Close();
			throw e;
		}
		catch (System.Exception e) when (Sharpen.Throwables.IsRuntime(e)) {
			repository.Close();
			throw e;
		}
		return new Git(repository, true);
	}

	private void SetFetchType() {
		if (mirror) {
			fetchType = CloneCommand.FETCH_TYPE.Mirror;
			SetBare(true);
		}
		else if (cloneAllBranches) {
			fetchType = CloneCommand.FETCH_TYPE.AllBranches;
		}
		else if (branchesToClone != null && !branchesToClone.IsEmpty()) {
			fetchType = CloneCommand.FETCH_TYPE.MultipleBranches;
		}
		else {
			// Default: neither mirror nor all nor specific refs given
			fetchType = CloneCommand.FETCH_TYPE.AllBranches;
		}
	}

	private static bool IsNonEmptyDirectory(File dir) {
		if (dir != null && dir.Exists()) {
			File[] files = dir.ListFiles();
			return files != null && files.Length != 0;
		}
		return false;
	}

	internal virtual void VerifyDirectories(URIish u) {
		if (directory == null && gitDir == null) {
			directory = new File(u.HumanishName + (bare ? Constants.DotGitExt : ""));
			//$NON-NLS-1$
		}
		directoryExistsInitially = directory != null && directory.Exists();
		gitDirExistsInitially = gitDir != null && gitDir.Exists();
		ValidateDirs(directory, gitDir, bare);
		if (IsNonEmptyDirectory(directory)) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().cloneNonEmptyDirectory, directory.GetName()));
		}
		if (IsNonEmptyDirectory(gitDir)) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().cloneNonEmptyDirectory, gitDir.GetName()));
		}
	}

	private global::NGit.Repository Init() {
		InitCommand command = Git.Init();
		command.SetBare(bare);
		command.SetRelativeDirs(relativePaths);
		if (fs != null) {
			command.SetFs(fs);
		}
		if (repositoryBuilderFactory != null) {
			command.SetRepositoryBuilderFactory(repositoryBuilderFactory);
		}
		if (directory != null) {
			command.SetDirectory(directory);
		}
		if (gitDir != null) {
			command.SetGitDir(gitDir);
		}
		return command.Call().Repository;
	}

	private FetchResult Fetch(global::NGit.Repository clonedRepo, URIish u) {
		// create the remote config and save it
		RemoteConfig config = new RemoteConfig(clonedRepo.GetConfig(), remote);
		config.AddURI(u);
		bool fetchAll = fetchType == CloneCommand.FETCH_TYPE.AllBranches || fetchType == CloneCommand.FETCH_TYPE.Mirror;
		config.FetchRefSpecs = CalculateRefSpecs(fetchType, config.Name);
		config.IsMirror = fetchType == CloneCommand.FETCH_TYPE.Mirror;
		if (tagOption != null) {
			config.TagOpt = tagOption;
		}
		config.Update(clonedRepo.GetConfig());
		clonedRepo.GetConfig().Save();
		// run the fetch command
		FetchCommand command = new FetchCommand(clonedRepo);
		command.SetRemote(remote);
		command.SetProgressMonitor(monitor);
		if (tagOption != null) {
			command.SetTagOpt(tagOption);
		}
		else {
			command.SetTagOpt(fetchAll ? TagOpt.FetchTags : TagOpt.AutoFollow);
		}
		command.SetInitialBranch(branch);
		if (depth != null) {
			command.SetDepth(depth.IntValue());
		}
		if (shallowSince != null) {
			command.SetShallowSince(shallowSince);
		}
		command.SetShallowExcludes(shallowExcludes);
		Configure<FetchCommand, FetchResult>(command);
		return command.Call();
	}

	private List<RefSpec> CalculateRefSpecs(CloneCommand.FETCH_TYPE type, string remoteName) {
		List<RefSpec> specs = new ArrayList<RefSpec>();
		if (type == CloneCommand.FETCH_TYPE.Mirror) {
			specs.Add((new RefSpec()).SetForceUpdate(true).SetSourceDestination(Constants.RRefs + '*', Constants.RRefs + '*'));
		}
		else {
			RefSpec heads = new RefSpec();
			heads = heads.SetForceUpdate(true);
			string dst = (bare ? Constants.RHeads : Constants.RRemotes + remoteName + '/') + '*';
			heads = heads.SetSourceDestination(Constants.RHeads + '*', dst);
			if (type == CloneCommand.FETCH_TYPE.MultipleBranches) {
				RefSpec tags = (new RefSpec()).SetForceUpdate(true).SetSourceDestination(Constants.RTags + '*', Constants.RTags + '*');
				foreach (string selectedRef in branchesToClone) {
					if (heads.MatchSource(selectedRef)) {
						specs.Add(heads.ExpandFromSource(selectedRef));
					}
					else if (tags.MatchSource(selectedRef)) {
						specs.Add(tags.ExpandFromSource(selectedRef));
					}
				}
			}
			else {
				// We'll fetch the tags anyway.
				specs.Add(heads);
			}
		}
		return specs;
	}

	private void Checkout(global::NGit.Repository clonedRepo, FetchResult result) {
		IRef head = null;
		if (branch.Equals(Constants.Head)) {
			IRef foundBranch = FindBranchToCheckout(result);
			if (foundBranch != null) {
				head = foundBranch;
			}
		}
		if (head == null) {
			head = result.GetAdvertisedRef(branch);
			if (head == null) {
				head = result.GetAdvertisedRef(Constants.RHeads + branch);
			}
			if (head == null) {
				head = result.GetAdvertisedRef(Constants.RTags + branch);
			}
		}
		if (head == null || head.ObjectId == null) {
			return;
		}
		// TODO throw exception?
		if (head.Name.StartsWithOrdinal(Constants.RHeads)) {
			RefUpdate newHead = clonedRepo.UpdateRef(Constants.Head);
			newHead.DisableRefLog();
			newHead.Link(head.Name);
			AddMergeConfig(clonedRepo, head);
		}
		RevCommit commit = ParseCommit(clonedRepo, head);
		bool detached = !head.Name.StartsWithOrdinal(Constants.RHeads);
		RefUpdate u = clonedRepo.UpdateRef(Constants.Head, detached);
		u.SetNewObjectId(commit.Id);
		u.ForceUpdate();
		if (!bare && !noCheckout) {
			DirCache dc = clonedRepo.LockDirCache();
			DirCacheCheckout co = new DirCacheCheckout(clonedRepo, dc, commit.Tree);
			co.SetProgressMonitor(monitor);
			co.Checkout();
			if (cloneSubmodules) {
				CloneSubmodules(clonedRepo);
			}
		}
	}

	private void CloneSubmodules(global::NGit.Repository clonedRepo) {
		SubmoduleInitCommand init = new SubmoduleInitCommand(clonedRepo);
		Collection<string> submodules = init.Call();
		if (submodules.IsEmpty()) {
			return;
		}
		if (callback != null) {
			callback.InitializedSubmodules(submodules);
		}
		SubmoduleUpdateCommand update = new SubmoduleUpdateCommand(clonedRepo);
		Configure<SubmoduleUpdateCommand, Collection<string>>(update);
		update.SetProgressMonitor(monitor);
		update.SetCallback(callback);
		if (!update.Call().IsEmpty()) {
			SubmoduleWalk walk = SubmoduleWalk.ForIndex(clonedRepo);
			while (walk.Next()) {
				using (global::NGit.Repository subRepo = walk.Repository)
				{
					if (subRepo != null) {
						CloneSubmodules(subRepo);
					}
				}
			}
		}
	}

	private IRef FindBranchToCheckout(FetchResult result) {
		IRef idHEAD = result.GetAdvertisedRef(Constants.Head);
		ObjectId headId = idHEAD != null ? idHEAD.ObjectId : null;
		if (headId == null) {
			return null;
		}
		if (idHEAD != null && idHEAD.IsSymbolic) {
			return idHEAD.Target;
		}
		IRef master = result.GetAdvertisedRef(Constants.RHeads + Constants.Master);
		ObjectId objectId = master != null ? master.ObjectId : null;
		if (headId.Equals(objectId)) {
			return master;
		}
		IRef foundBranch = null;
		foreach (IRef r in result.AdvertisedRefs) {
			string n = r.Name;
			if (!n.StartsWithOrdinal(Constants.RHeads)) {
				continue;
			}
			if (headId.Equals(r.ObjectId)) {
				foundBranch = r;
				break;
			}
		}
		return foundBranch;
	}

	private void AddMergeConfig(global::NGit.Repository clonedRepo, IRef head) {
		string branchName = global::NGit.Repository.ShortenRefName(head.Name);
		clonedRepo.GetConfig().SetString(ConfigConstants.ConfigBranchSection, branchName, ConfigConstants.ConfigKeyRemote, remote);
		clonedRepo.GetConfig().SetString(ConfigConstants.ConfigBranchSection, branchName, ConfigConstants.ConfigKeyMerge, head.Name);
		string autosetupRebase = clonedRepo.GetConfig().GetString(ConfigConstants.ConfigBranchSection, null, ConfigConstants.ConfigKeyAutosetuprebase);
		if (ConfigConstants.ConfigKeyAlways.Equals(autosetupRebase) || ConfigConstants.ConfigKeyRemote.Equals(autosetupRebase)) {
			clonedRepo.GetConfig().SetEnum<BranchConfig.BranchRebaseMode>(ConfigConstants.ConfigBranchSection, branchName, ConfigConstants.ConfigKeyRebase, BranchConfig.BranchRebaseMode.Rebase);
		}
		clonedRepo.GetConfig().Save();
	}

	private RevCommit ParseCommit(global::NGit.Repository clonedRepo, IRef @ref) {
		RevCommit commit;
		using (RevWalk rw = new RevWalk(clonedRepo))
		{
			commit = rw.ParseCommit(@ref.ObjectId);
		}
		return commit;
	}

	/// <summary>Set the URI to clone from</summary>
	/// <param name="uri">
	/// the URI to clone from, or <c>null</c> to unset the URI. The
	///            URI must be set before <c>call</c> is called.
	/// </param>
	/// <returns>this instance</returns>
	public virtual CloneCommand SetURI(string uri) {
		this.uri = uri;
		return this;
	}

	/// <summary>
	/// The optional directory associated with the clone operation. If the
	/// directory isn't set, a name associated with the source uri will be used.
	/// </summary>
	/// <seealso cref="URIish.HumanishName"/>
	/// <param name="directory">
	/// the directory to clone to, or <c>null</c> if the directory
	///            name should be taken from the source uri
	/// </param>
	/// <returns>this instance</returns>
	/// <exception cref="System.InvalidOperationException">
	/// if the combination of directory, gitDir and bare is illegal.
	///             E.g. if for a non-bare repository directory and gitDir point
	///             to the same directory of if for a bare repository both
	///             directory and gitDir are specified
	/// </exception>
	public virtual CloneCommand SetDirectory(File directory) {
		ValidateDirs(directory, gitDir, bare);
		this.directory = directory;
		return this;
	}

	/// <summary>Set the repository meta directory (.git)</summary>
	/// <param name="gitDir">
	/// the repository meta directory, or <c>null</c> to choose one
	///            automatically at clone time
	/// </param>
	/// <returns>this instance</returns>
	/// <exception cref="System.InvalidOperationException">
	/// if the combination of directory, gitDir and bare is illegal.
	///             E.g. if for a non-bare repository directory and gitDir point
	///             to the same directory of if for a bare repository both
	///             directory and gitDir are specified
	/// </exception>
	public virtual CloneCommand SetGitDir(File gitDir) {
		ValidateDirs(directory, gitDir, bare);
		this.gitDir = gitDir;
		return this;
	}

	/// <summary>Set whether the cloned repository shall be bare</summary>
	/// <param name="bare">whether the cloned repository is bare or not</param>
	/// <returns>this instance</returns>
	/// <exception cref="System.InvalidOperationException">
	/// if the combination of directory, gitDir and bare is illegal.
	///             E.g. if for a non-bare repository directory and gitDir point
	///             to the same directory of if for a bare repository both
	///             directory and gitDir are specified
	/// </exception>
	public virtual CloneCommand SetBare(bool bare) {
		ValidateDirs(directory, gitDir, bare);
		this.bare = bare;
		return this;
	}

	/// <summary>
	/// Set whether the cloned repository shall use relative paths for GIT_DIR
	/// and GIT_WORK_TREE
	/// </summary>
	/// <param name="relativePaths">if true, use relative paths for GIT_DIR and GIT_WORK_TREE</param>
	/// <returns>this instance</returns>
	public virtual CloneCommand SetRelativePaths(bool relativePaths) {
		this.relativePaths = relativePaths;
		return this;
	}

	/// <summary>
	/// Set the file system abstraction to be used for repositories created by
	/// this command.
	/// </summary>
	/// <param name="fs">the abstraction.</param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	public virtual CloneCommand SetFs(FS fs) {
		this.fs = fs;
		return this;
	}

	/// <summary>
	/// Set the <see cref="IRepositoryBuilderFactory"/> used to create the
	/// <see cref="BaseRepositoryBuilder"/> for the cloned
	/// repository.
	/// </summary>
	/// <param name="factory">
	/// the factory to use, or <c>null</c> to use the default
	///            <see cref="RepositoryBuilder"/>
	/// </param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	/// <remarks>
	/// Applies only to the cloned repository itself and not to submodules cloned
	/// via <see cref="CloneCommand.SetCloneSubmodules"/>.
	/// </remarks>
	public virtual CloneCommand SetRepositoryBuilderFactory(IRepositoryBuilderFactory factory) {
		this.repositoryBuilderFactory = factory;
		return this;
	}

	/// <summary>
	/// The remote name used to keep track of the upstream repository for the
	/// clone operation. If no remote name is set, the default value of
	/// <c>Constants.DEFAULT_REMOTE_NAME</c> will be used.
	/// </summary>
	/// <seealso cref="Constants.DefaultRemoteName"/>
	/// <param name="remote">
	/// name that keeps track of the upstream repository.
	///            <c>null</c> means to use DEFAULT_REMOTE_NAME.
	/// </param>
	/// <returns>this instance</returns>
	public virtual CloneCommand SetRemote(string remote) {
		if (remote == null) {
			remote = Constants.DefaultRemoteName;
		}
		this.remote = remote;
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
	/// <returns>this instance</returns>
	public virtual CloneCommand SetBranch(string branch) {
		if (branch == null) {
			branch = Constants.Head;
		}
		this.branch = branch;
		return this;
	}

	/// <summary>
	/// The progress monitor associated with the clone operation. By default,
	/// this is set to <c>NullProgressMonitor</c>
	/// </summary>
	/// <seealso cref="NullProgressMonitor"/>
	/// <param name="monitor">a <see cref="IProgressMonitor"/></param>
	/// <returns><c>this</c></returns>
	public virtual CloneCommand SetProgressMonitor(IProgressMonitor monitor) {
		if (monitor == null) {
			monitor = NullProgressMonitor.Instance;
		}
		this.monitor = monitor;
		return this;
	}

	/// <summary>Set whether all branches have to be fetched.</summary>
	/// <param name="cloneAllBranches">
	/// <c>true</c> when all branches have to be fetched (indicates
	///            wildcard in created fetch refspec), <c>false</c> otherwise.
	/// </param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// If <c>false</c>, use <see cref="CloneCommand.SetBranchesToClone"/> to define
	/// what will be cloned. If neither are set, all branches will be cloned.
	/// </remarks>
	public virtual CloneCommand SetCloneAllBranches(bool cloneAllBranches) {
		this.cloneAllBranches = cloneAllBranches;
		return this;
	}

	/// <summary>
	/// Set up a mirror of the source repository. This implies that a bare
	/// repository will be created. Compared to <see cref="CloneCommand.SetBare"/>,
	/// <c>#setMirror</c> not only maps local branches of the source to local
	/// branches of the target, it maps all refs (including remote-tracking
	/// branches, notes etc.) and sets up a refspec configuration such that all
	/// these refs are overwritten by a git remote update in the target
	/// repository.
	/// </summary>
	/// <param name="mirror">whether to mirror all refs from the source repository</param>
	/// <returns><c>this</c></returns>
	public virtual CloneCommand SetMirror(bool mirror) {
		this.mirror = mirror;
		return this;
	}

	/// <summary>Set whether to clone submodules</summary>
	/// <param name="cloneSubmodules">
	/// true to initialize and update submodules. Ignored when
	///            <see cref="CloneCommand.SetBare"/> is set to true.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual CloneCommand SetCloneSubmodules(bool cloneSubmodules) {
		this.cloneSubmodules = cloneSubmodules;
		return this;
	}

	/// <summary>Set the branches or tags to clone.</summary>
	/// <param name="branchesToClone">
	/// collection of branches to clone. Must be specified as full ref
	///            names (e.g. <c>refs/heads/master</c> or
	///            <c>refs/tags/v1.0.0</c>).
	/// </param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// This is ignored if <see cref="CloneCommand.SetCloneAllBranches">setCloneAllBranches(true)</see> or <see cref="CloneCommand.SetMirror">setMirror(true)</see>
	/// is used. If <c>branchesToClone</c> is <c>null</c> or empty, it's also
	/// ignored.
	/// </remarks>
	public virtual CloneCommand SetBranchesToClone(Collection<string> branchesToClone) {
		this.branchesToClone = branchesToClone;
		return this;
	}

	/// <summary>Set the tag option used for the remote configuration explicitly.</summary>
	/// <param name="tagOption">tag option to be used for the remote config</param>
	/// <returns><c>this</c></returns>
	public virtual CloneCommand SetTagOption(TagOpt tagOption) {
		this.tagOption = tagOption;
		return this;
	}

	/// <summary>
	/// Set the --no-tags option. Tags are not cloned now and the remote
	/// configuration is initialized with the --no-tags option as well.
	/// </summary>
	/// <returns><c>this</c></returns>
	public virtual CloneCommand SetNoTags() {
		return SetTagOption(TagOpt.NoTags);
	}

	/// <summary>Set whether to skip checking out a branch</summary>
	/// <param name="noCheckout">
	/// if set to <c>true</c> no branch will be checked out
	///            after the clone. This enhances performance of the clone
	///            command when there is no need for a checked out branch.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual CloneCommand SetNoCheckout(bool noCheckout) {
		this.noCheckout = noCheckout;
		return this;
	}

	/// <summary>Register a progress callback.</summary>
	/// <param name="callback">the callback</param>
	/// <returns><c>this</c></returns>
	public virtual CloneCommand SetCallback(CloneCommand.ICallback callback) {
		this.callback = callback;
		return this;
	}

	/// <summary>
	/// Creates a shallow clone with a history truncated to the specified number
	/// of commits.
	/// </summary>
	/// <param name="depth">the depth</param>
	/// <returns><c>this</c></returns>
	public virtual CloneCommand SetDepth(int depth) {
		if (depth < 1) {
			throw new System.ArgumentException(JGitText.Get().depthMustBeAt1);
		}
		this.depth = Integer.ValueOf(depth);
		return this;
	}

	/// <summary>Creates a shallow clone with a history after the specified time.</summary>
	/// <param name="shallowSince">the timestammp; must not be <c>null</c></param>
	/// <returns><c>this</c></returns>
	public virtual CloneCommand SetShallowSince(OffsetDateTime shallowSince) {
		this.shallowSince = shallowSince.ToInstant();
		return this;
	}

	/// <summary>Creates a shallow clone with a history after the specified time.</summary>
	/// <param name="shallowSince">the timestammp; must not be <c>null</c></param>
	/// <returns><c>this</c></returns>
	public virtual CloneCommand SetShallowSince(Instant shallowSince) {
		this.shallowSince = shallowSince;
		return this;
	}

	/// <summary>
	/// Creates a shallow clone with a history, excluding commits reachable from
	/// a specified remote branch or tag.
	/// </summary>
	/// <param name="shallowExclude">the ref or commit; must not be <c>null</c></param>
	/// <returns><c>this</c></returns>
	public virtual CloneCommand AddShallowExclude(string shallowExclude) {
		shallowExcludes.Add(shallowExclude);
		return this;
	}

	/// <summary>
	/// Creates a shallow clone with a history, excluding commits reachable from
	/// a specified remote branch or tag.
	/// </summary>
	/// <param name="shallowExclude">the commit; must not be <c>null</c></param>
	/// <returns><c>this</c></returns>
	public virtual CloneCommand AddShallowExclude(ObjectId shallowExclude) {
		shallowExcludes.Add(shallowExclude.Name());
		return this;
	}

	private static void ValidateDirs(File directory, File gitDir, bool bare) {
		if (directory != null) {
			if (directory.Exists() && !directory.IsDirectory()) {
				throw new System.InvalidOperationException(MessageFormat.Format(JGitText.Get().initFailedDirIsNoDirectory, directory));
			}
			if (gitDir != null && gitDir.Exists() && !gitDir.IsDirectory()) {
				throw new System.InvalidOperationException(MessageFormat.Format(JGitText.Get().initFailedGitDirIsNoDirectory, gitDir));
			}
			if (bare) {
				if (gitDir != null && !gitDir.Equals(directory)) {
					throw new System.InvalidOperationException(MessageFormat.Format(JGitText.Get().initFailedBareRepoDifferentDirs, gitDir, directory));
				}
			}
			else {
				if (gitDir != null && gitDir.Equals(directory)) {
					throw new System.InvalidOperationException(MessageFormat.Format(JGitText.Get().initFailedNonBareRepoSameDirs, gitDir, directory));
				}
			}
		}
	}

	private void Cleanup() {
		try {
			if (directory != null) {
				if (!directoryExistsInitially) {
					FileUtils.Delete(directory, FileUtils.Recursive | FileUtils.SkipMissing | FileUtils.IgnoreErrors);
				}
				else {
					DeleteChildren(directory);
				}
			}
			if (gitDir != null) {
				if (!gitDirExistsInitially) {
					FileUtils.Delete(gitDir, FileUtils.Recursive | FileUtils.SkipMissing | FileUtils.IgnoreErrors);
				}
				else {
					DeleteChildren(gitDir);
				}
			}
		}
		catch (System.IO.IOException e) {
			// Ignore; this is a best-effort cleanup in error cases, and
			// IOException should not be raised anyway
		}
	}

	private void DeleteChildren(File file) {
		File[] files = file.ListFiles();
		if (files == null) {
			return;
		}
		foreach (File child in files) {
			FileUtils.Delete(child, FileUtils.Recursive | FileUtils.SkipMissing | FileUtils.IgnoreErrors);
		}
	}

	private void Init_() {
		shutdownListener = new ShutdownHook.ListenerLambda(() => this.Cleanup());
	}
}
