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
using BranchConfig = NGit.BranchConfig;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using DirCache = NGit.Dircache.DirCache;
using DirCacheCheckout = NGit.Dircache.DirCacheCheckout;
using FS = NGit.Util.FS;
using FetchResult = NGit.Transport.FetchResult;
using FileUtils = NGit.Util.FileUtils;
using GitAPIException = NGit.Api.Errors.GitAPIException;
using InvalidRemoteException = NGit.Api.Errors.InvalidRemoteException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using RefSpec = NGit.Transport.RefSpec;
using RefUpdate = NGit.RefUpdate;
using RemoteConfig = NGit.Transport.RemoteConfig;
using Repository = NGit.Repository;
using RepositoryBuilderFactory = NGit.RepositoryBuilderFactory;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using ShutdownHook = NGit.Internal.Util.ShutdownHook;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;
using TagOpt = NGit.Transport.TagOpt;
using URIish = NGit.Transport.URIish;

/*
 * Clone a repository into a new working directory
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-clone.html"
 *      >Git documentation about Clone</a>
 */
public class CloneCommand : TransportCommand<CloneCommand, Git> {
	private string uri;

	private File directory;

	private File gitDir;

	private bool bare;

	private bool relativePaths;

	private FS fs;

	private RepositoryBuilderFactory repositoryBuilderFactory;

	private string remote = Constants.DEFAULT_REMOTE_NAME;

	private string branch = Constants.HEAD;

	private ProgressMonitor monitor = NullProgressMonitor.INSTANCE;

	private bool cloneAllBranches;

	private bool mirror;

	private bool cloneSubmodules;

	private bool noCheckout;

	private Collection<string> branchesToClone;

	private CloneCommand.Callback callback;

	private bool directoryExistsInitially;

	private bool gitDirExistsInitially;

	private CloneCommand.FETCH_TYPE fetchType;

	private TagOpt tagOption;

	private int? depth;

	private Instant shallowSince;

	private List<string> shallowExcludes = new ArrayList<string>();

	private ShutdownHook.Listener shutdownListener;

	internal class FETCH_TYPE : Sharpen.Enum {
		public static readonly FETCH_TYPE MULTIPLE_BRANCHES = (FETCH_TYPE)new FETCH_TYPE().Init("MULTIPLE_BRANCHES", 0);

		public static readonly FETCH_TYPE ALL_BRANCHES = (FETCH_TYPE)new FETCH_TYPE().Init("ALL_BRANCHES", 1);

		public static readonly FETCH_TYPE MIRROR = (FETCH_TYPE)new FETCH_TYPE().Init("MIRROR", 2);

		private static readonly FETCH_TYPE[] values_ = { MULTIPLE_BRANCHES, ALL_BRANCHES, MIRROR };

		public static FETCH_TYPE[] Values() {
			return (FETCH_TYPE[])values_.Clone();
		}

		public static FETCH_TYPE ValueOf(string name) {
			return (FETCH_TYPE)Sharpen.Enum.ValueOf(typeof(FETCH_TYPE), name);
		}
	}

	/*
	 * Callback for status of clone operation.
	 *
	 * @since 4.8
	 */
	public interface Callback {
		/*
		 * Notify initialized submodules.
		 *
		 * @param submodules
		 *            the submodules
		 *
		 */
		void InitializedSubmodules(Collection<string> submodules);

		/*
		 * Notify starting to clone a submodule.
		 *
		 * @param path
		 *            the submodule path
		 */
		void CloningSubmodule(string path);

		/*
		 * Notify checkout of commit
		 *
		 * @param commit
		 *            the id of the commit being checked out
		 * @param path
		 *            the submodule path
		 */
		void CheckingOut(AnyObjectId commit, string path);
	}

	/*
	 * Create clone command with no repository set
	 */
	public CloneCommand() : base(null) {
		Init_();
	}

	/*
	 * Get the git directory. This is primarily used for tests.
	 *
	 * @return the git directory
	 */
	internal virtual File GetDirectory() {
		return directory;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Executes the {@code Clone} command.
	 *
	 * The Git instance returned by this command needs to be closed by the
	 * caller to free resources held by the underlying {@link Repository}
	 * instance. It is recommended to call this method as soon as you don't need
	 * a reference to this {@link Git} instance and the underlying
	 * {@link Repository} instance anymore.
	 */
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
		Repository repository = Init();
		FetchResult fetchResult = null;
		ShutdownHook.INSTANCE.Register(shutdownListener);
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
			ShutdownHook.INSTANCE.Unregister(shutdownListener);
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
			fetchType = CloneCommand.FETCH_TYPE.MIRROR;
			SetBare(true);
		}
		else if (cloneAllBranches) {
			fetchType = CloneCommand.FETCH_TYPE.ALL_BRANCHES;
		}
		else if (branchesToClone != null && !branchesToClone.IsEmpty()) {
			fetchType = CloneCommand.FETCH_TYPE.MULTIPLE_BRANCHES;
		}
		else {
			// Default: neither mirror nor all nor specific refs given
			fetchType = CloneCommand.FETCH_TYPE.ALL_BRANCHES;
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
			directory = new File(u.GetHumanishName() + (bare ? Constants.DOT_GIT_EXT : ""));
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

	private Repository Init() {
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
		return command.Call().GetRepository();
	}

	private FetchResult Fetch(Repository clonedRepo, URIish u) {
		// create the remote config and save it
		RemoteConfig config = new RemoteConfig(clonedRepo.GetConfig(), remote);
		config.AddURI(u);
		bool fetchAll = fetchType == CloneCommand.FETCH_TYPE.ALL_BRANCHES || fetchType == CloneCommand.FETCH_TYPE.MIRROR;
		config.SetFetchRefSpecs(CalculateRefSpecs(fetchType, config.GetName()));
		config.SetMirror(fetchType == CloneCommand.FETCH_TYPE.MIRROR);
		if (tagOption != null) {
			config.SetTagOpt(tagOption);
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
			command.SetTagOpt(fetchAll ? TagOpt.FETCH_TAGS : TagOpt.AUTO_FOLLOW);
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
		if (type == CloneCommand.FETCH_TYPE.MIRROR) {
			specs.Add((new RefSpec()).SetForceUpdate(true).SetSourceDestination(Constants.R_REFS + '*', Constants.R_REFS + '*'));
		}
		else {
			RefSpec heads = new RefSpec();
			heads = heads.SetForceUpdate(true);
			string dst = (bare ? Constants.R_HEADS : Constants.R_REMOTES + remoteName + '/') + '*';
			heads = heads.SetSourceDestination(Constants.R_HEADS + '*', dst);
			if (type == CloneCommand.FETCH_TYPE.MULTIPLE_BRANCHES) {
				RefSpec tags = (new RefSpec()).SetForceUpdate(true).SetSourceDestination(Constants.R_TAGS + '*', Constants.R_TAGS + '*');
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

	private void Checkout(Repository clonedRepo, FetchResult result) {
		Ref head = null;
		if (branch.Equals(Constants.HEAD)) {
			Ref foundBranch = FindBranchToCheckout(result);
			if (foundBranch != null) {
				head = foundBranch;
			}
		}
		if (head == null) {
			head = result.GetAdvertisedRef(branch);
			if (head == null) {
				head = result.GetAdvertisedRef(Constants.R_HEADS + branch);
			}
			if (head == null) {
				head = result.GetAdvertisedRef(Constants.R_TAGS + branch);
			}
		}
		if (head == null || head.GetObjectId() == null) {
			return;
		}
		// TODO throw exception?
		if (head.GetName().StartsWithOrdinal(Constants.R_HEADS)) {
			RefUpdate newHead = clonedRepo.UpdateRef(Constants.HEAD);
			newHead.DisableRefLog();
			newHead.Link(head.GetName());
			AddMergeConfig(clonedRepo, head);
		}
		RevCommit commit = ParseCommit(clonedRepo, head);
		bool detached = !head.GetName().StartsWithOrdinal(Constants.R_HEADS);
		RefUpdate u = clonedRepo.UpdateRef(Constants.HEAD, detached);
		u.SetNewObjectId(commit.GetId());
		u.ForceUpdate();
		if (!bare && !noCheckout) {
			DirCache dc = clonedRepo.LockDirCache();
			DirCacheCheckout co = new DirCacheCheckout(clonedRepo, dc, commit.GetTree());
			co.SetProgressMonitor(monitor);
			co.Checkout();
			if (cloneSubmodules) {
				CloneSubmodules(clonedRepo);
			}
		}
	}

	private void CloneSubmodules(Repository clonedRepo) {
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
				using (Repository subRepo = walk.GetRepository())
				{
					if (subRepo != null) {
						CloneSubmodules(subRepo);
					}
				}
			}
		}
	}

	private Ref FindBranchToCheckout(FetchResult result) {
		Ref idHEAD = result.GetAdvertisedRef(Constants.HEAD);
		ObjectId headId = idHEAD != null ? idHEAD.GetObjectId() : null;
		if (headId == null) {
			return null;
		}
		if (idHEAD != null && idHEAD.IsSymbolic()) {
			return idHEAD.GetTarget();
		}
		Ref master = result.GetAdvertisedRef(Constants.R_HEADS + Constants.MASTER);
		ObjectId objectId = master != null ? master.GetObjectId() : null;
		if (headId.Equals(objectId)) {
			return master;
		}
		Ref foundBranch = null;
		foreach (Ref r in result.GetAdvertisedRefs()) {
			string n = r.GetName();
			if (!n.StartsWithOrdinal(Constants.R_HEADS)) {
				continue;
			}
			if (headId.Equals(r.GetObjectId())) {
				foundBranch = r;
				break;
			}
		}
		return foundBranch;
	}

	private void AddMergeConfig(Repository clonedRepo, Ref head) {
		string branchName = Repository.ShortenRefName(head.GetName());
		clonedRepo.GetConfig().SetString(ConfigConstants.CONFIG_BRANCH_SECTION, branchName, ConfigConstants.CONFIG_KEY_REMOTE, remote);
		clonedRepo.GetConfig().SetString(ConfigConstants.CONFIG_BRANCH_SECTION, branchName, ConfigConstants.CONFIG_KEY_MERGE, head.GetName());
		string autosetupRebase = clonedRepo.GetConfig().GetString(ConfigConstants.CONFIG_BRANCH_SECTION, null, ConfigConstants.CONFIG_KEY_AUTOSETUPREBASE);
		if (ConfigConstants.CONFIG_KEY_ALWAYS.Equals(autosetupRebase) || ConfigConstants.CONFIG_KEY_REMOTE.Equals(autosetupRebase)) {
			clonedRepo.GetConfig().SetEnum<BranchConfig.BranchRebaseMode>(ConfigConstants.CONFIG_BRANCH_SECTION, branchName, ConfigConstants.CONFIG_KEY_REBASE, BranchConfig.BranchRebaseMode.REBASE);
		}
		clonedRepo.GetConfig().Save();
	}

	private RevCommit ParseCommit(Repository clonedRepo, Ref @ref) {
		RevCommit commit;
		using (RevWalk rw = new RevWalk(clonedRepo))
		{
			commit = rw.ParseCommit(@ref.GetObjectId());
		}
		return commit;
	}

	/*
	 * Set the URI to clone from
	 *
	 * @param uri
	 *            the URI to clone from, or {@code null} to unset the URI. The
	 *            URI must be set before {@link #call} is called.
	 * @return this instance
	 */
	public virtual CloneCommand SetURI(string uri) {
		this.uri = uri;
		return this;
	}

	/*
	 * The optional directory associated with the clone operation. If the
	 * directory isn't set, a name associated with the source uri will be used.
	 *
	 * @see URIish#getHumanishName()
	 * @param directory
	 *            the directory to clone to, or {@code null} if the directory
	 *            name should be taken from the source uri
	 * @return this instance
	 * @throws java.lang.IllegalStateException
	 *             if the combination of directory, gitDir and bare is illegal.
	 *             E.g. if for a non-bare repository directory and gitDir point
	 *             to the same directory of if for a bare repository both
	 *             directory and gitDir are specified
	 */
	public virtual CloneCommand SetDirectory(File directory) {
		ValidateDirs(directory, gitDir, bare);
		this.directory = directory;
		return this;
	}

	/*
	 * Set the repository meta directory (.git)
	 *
	 * @param gitDir
	 *            the repository meta directory, or {@code null} to choose one
	 *            automatically at clone time
	 * @return this instance
	 * @throws java.lang.IllegalStateException
	 *             if the combination of directory, gitDir and bare is illegal.
	 *             E.g. if for a non-bare repository directory and gitDir point
	 *             to the same directory of if for a bare repository both
	 *             directory and gitDir are specified
	 * @since 3.6
	 */
	public virtual CloneCommand SetGitDir(File gitDir) {
		ValidateDirs(directory, gitDir, bare);
		this.gitDir = gitDir;
		return this;
	}

	/*
	 * Set whether the cloned repository shall be bare
	 *
	 * @param bare
	 *            whether the cloned repository is bare or not
	 * @return this instance
	 * @throws java.lang.IllegalStateException
	 *             if the combination of directory, gitDir and bare is illegal.
	 *             E.g. if for a non-bare repository directory and gitDir point
	 *             to the same directory of if for a bare repository both
	 *             directory and gitDir are specified
	 */
	public virtual CloneCommand SetBare(bool bare) {
		ValidateDirs(directory, gitDir, bare);
		this.bare = bare;
		return this;
	}

	/*
	 * Set whether the cloned repository shall use relative paths for GIT_DIR
	 * and GIT_WORK_TREE
	 *
	 * @param relativePaths
	 *            if true, use relative paths for GIT_DIR and GIT_WORK_TREE
	 * @return this instance
	 * @since 7.2
	 */
	public virtual CloneCommand SetRelativePaths(bool relativePaths) {
		this.relativePaths = relativePaths;
		return this;
	}

	/*
	 * Set the file system abstraction to be used for repositories created by
	 * this command.
	 *
	 * @param fs
	 *            the abstraction.
	 * @return {@code this} (for chaining calls).
	 * @since 4.10
	 */
	public virtual CloneCommand SetFs(FS fs) {
		this.fs = fs;
		return this;
	}

	/*
	 * Set the {@link RepositoryBuilderFactory} used to create the
	 * {@link org.eclipse.jgit.lib.BaseRepositoryBuilder} for the cloned
	 * repository.
	 * <p>
	 * Applies only to the cloned repository itself and not to submodules cloned
	 * via {@link #setCloneSubmodules(boolean)}.
	 *
	 * @param factory
	 *            the factory to use, or {@code null} to use the default
	 *            {@link org.eclipse.jgit.lib.RepositoryBuilder}
	 * @return {@code this} (for chaining calls).
	 * @since 8.1
	 */
	public virtual CloneCommand SetRepositoryBuilderFactory(RepositoryBuilderFactory factory) {
		this.repositoryBuilderFactory = factory;
		return this;
	}

	/*
	 * The remote name used to keep track of the upstream repository for the
	 * clone operation. If no remote name is set, the default value of
	 * <code>Constants.DEFAULT_REMOTE_NAME</code> will be used.
	 *
	 * @see Constants#DEFAULT_REMOTE_NAME
	 * @param remote
	 *            name that keeps track of the upstream repository.
	 *            {@code null} means to use DEFAULT_REMOTE_NAME.
	 * @return this instance
	 */
	public virtual CloneCommand SetRemote(string remote) {
		if (remote == null) {
			remote = Constants.DEFAULT_REMOTE_NAME;
		}
		this.remote = remote;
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
	 * @return this instance
	 */
	public virtual CloneCommand SetBranch(string branch) {
		if (branch == null) {
			branch = Constants.HEAD;
		}
		this.branch = branch;
		return this;
	}

	/*
	 * The progress monitor associated with the clone operation. By default,
	 * this is set to <code>NullProgressMonitor</code>
	 *
	 * @see NullProgressMonitor
	 * @param monitor
	 *            a {@link org.eclipse.jgit.lib.ProgressMonitor}
	 * @return {@code this}
	 */
	public virtual CloneCommand SetProgressMonitor(ProgressMonitor monitor) {
		if (monitor == null) {
			monitor = NullProgressMonitor.INSTANCE;
		}
		this.monitor = monitor;
		return this;
	}

	/*
	 * Set whether all branches have to be fetched.
	 * <p>
	 * If {@code false}, use {@link #setBranchesToClone(Collection)} to define
	 * what will be cloned. If neither are set, all branches will be cloned.
	 * </p>
	 *
	 * @param cloneAllBranches
	 *            {@code true} when all branches have to be fetched (indicates
	 *            wildcard in created fetch refspec), {@code false} otherwise.
	 * @return {@code this}
	 */
	public virtual CloneCommand SetCloneAllBranches(bool cloneAllBranches) {
		this.cloneAllBranches = cloneAllBranches;
		return this;
	}

	/*
	 * Set up a mirror of the source repository. This implies that a bare
	 * repository will be created. Compared to {@link #setBare},
	 * {@code #setMirror} not only maps local branches of the source to local
	 * branches of the target, it maps all refs (including remote-tracking
	 * branches, notes etc.) and sets up a refspec configuration such that all
	 * these refs are overwritten by a git remote update in the target
	 * repository.
	 *
	 * @param mirror
	 *            whether to mirror all refs from the source repository
	 *
	 * @return {@code this}
	 * @since 5.6
	 */
	public virtual CloneCommand SetMirror(bool mirror) {
		this.mirror = mirror;
		return this;
	}

	/*
	 * Set whether to clone submodules
	 *
	 * @param cloneSubmodules
	 *            true to initialize and update submodules. Ignored when
	 *            {@link #setBare(boolean)} is set to true.
	 * @return {@code this}
	 */
	public virtual CloneCommand SetCloneSubmodules(bool cloneSubmodules) {
		this.cloneSubmodules = cloneSubmodules;
		return this;
	}

	/*
	 * Set the branches or tags to clone.
	 * <p>
	 * This is ignored if {@link #setCloneAllBranches(boolean)
	 * setCloneAllBranches(true)} or {@link #setMirror(boolean) setMirror(true)}
	 * is used. If {@code branchesToClone} is {@code null} or empty, it's also
	 * ignored.
	 * </p>
	 *
	 * @param branchesToClone
	 *            collection of branches to clone. Must be specified as full ref
	 *            names (e.g. {@code refs/heads/master} or
	 *            {@code refs/tags/v1.0.0}).
	 * @return {@code this}
	 */
	public virtual CloneCommand SetBranchesToClone(Collection<string> branchesToClone) {
		this.branchesToClone = branchesToClone;
		return this;
	}

	/*
	 * Set the tag option used for the remote configuration explicitly.
	 *
	 * @param tagOption
	 *            tag option to be used for the remote config
	 * @return {@code this}
	 * @since 5.8
	 */
	public virtual CloneCommand SetTagOption(TagOpt tagOption) {
		this.tagOption = tagOption;
		return this;
	}

	/*
	 * Set the --no-tags option. Tags are not cloned now and the remote
	 * configuration is initialized with the --no-tags option as well.
	 *
	 * @return {@code this}
	 * @since 5.8
	 */
	public virtual CloneCommand SetNoTags() {
		return SetTagOption(TagOpt.NO_TAGS);
	}

	/*
	 * Set whether to skip checking out a branch
	 *
	 * @param noCheckout
	 *            if set to <code>true</code> no branch will be checked out
	 *            after the clone. This enhances performance of the clone
	 *            command when there is no need for a checked out branch.
	 * @return {@code this}
	 */
	public virtual CloneCommand SetNoCheckout(bool noCheckout) {
		this.noCheckout = noCheckout;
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
	public virtual CloneCommand SetCallback(CloneCommand.Callback callback) {
		this.callback = callback;
		return this;
	}

	/*
	 * Creates a shallow clone with a history truncated to the specified number
	 * of commits.
	 *
	 * @param depth
	 *            the depth
	 * @return {@code this}
	 *
	 * @since 6.3
	 */
	public virtual CloneCommand SetDepth(int depth) {
		if (depth < 1) {
			throw new System.ArgumentException(JGitText.Get().depthMustBeAt1);
		}
		this.depth = Integer.ValueOf(depth);
		return this;
	}

	/*
	 * Creates a shallow clone with a history after the specified time.
	 *
	 * @param shallowSince
	 *            the timestammp; must not be {@code null}
	 * @return {@code this}
	 *
	 * @since 6.3
	 */
	public virtual CloneCommand SetShallowSince(OffsetDateTime shallowSince) {
		this.shallowSince = shallowSince.ToInstant();
		return this;
	}

	/*
	 * Creates a shallow clone with a history after the specified time.
	 *
	 * @param shallowSince
	 *            the timestammp; must not be {@code null}
	 * @return {@code this}
	 *
	 * @since 6.3
	 */
	public virtual CloneCommand SetShallowSince(Instant shallowSince) {
		this.shallowSince = shallowSince;
		return this;
	}

	/*
	 * Creates a shallow clone with a history, excluding commits reachable from
	 * a specified remote branch or tag.
	 *
	 * @param shallowExclude
	 *            the ref or commit; must not be {@code null}
	 * @return {@code this}
	 *
	 * @since 6.3
	 */
	public virtual CloneCommand AddShallowExclude(string shallowExclude) {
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
					FileUtils.Delete(directory, FileUtils.RECURSIVE | FileUtils.SKIP_MISSING | FileUtils.IGNORE_ERRORS);
				}
				else {
					DeleteChildren(directory);
				}
			}
			if (gitDir != null) {
				if (!gitDirExistsInitially) {
					FileUtils.Delete(gitDir, FileUtils.RECURSIVE | FileUtils.SKIP_MISSING | FileUtils.IGNORE_ERRORS);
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
			FileUtils.Delete(child, FileUtils.RECURSIVE | FileUtils.SKIP_MISSING | FileUtils.IGNORE_ERRORS);
		}
	}

	private void Init_() {
		shutdownListener = new ShutdownHook.ListenerLambda(() => this.Cleanup());
	}
}
