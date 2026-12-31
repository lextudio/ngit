/*
 * Copyright (C) 2011, GitHub Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Submodule;

using Sharpen;
using AbstractTreeIterator = NGit.Treewalk.AbstractTreeIterator;
using AnyObjectId = NGit.AnyObjectId;
using BaseRepositoryBuilder = NGit.BaseRepositoryBuilder;
using BlobBasedConfig = NGit.BlobBasedConfig;
using CanonicalTreeParser = NGit.Treewalk.CanonicalTreeParser;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using DirCache = NGit.Dircache.DirCache;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using FS = NGit.Util.FS;
using FileBasedConfig = NGit.Storage.File.FileBasedConfig;
using FileMode = NGit.FileMode;
using JGitText = NGit.Internal.JGitText;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using Ref = NGit.Ref;
using RepositoryBuilder = NGit.RepositoryBuilder;
using RepositoryBuilderFactory = NGit.RepositoryBuilderFactory;
using RepositoryNotFoundException = NGit.Errors.RepositoryNotFoundException;
using StoredConfig = NGit.StoredConfig;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;

/*
 * Walker that visits all submodule entries found in a tree
 */
public class SubmoduleWalk : AutoCloseable {
	/*
	 * The values for the config parameter submodule.&lt;name&gt;.ignore
	 *
	 * @since 3.6
	 */
	public class IgnoreSubmoduleMode : Sharpen.Enum {
		/*
		 * Ignore all modifications to submodules
		 */
		public static readonly IgnoreSubmoduleMode ALL = (IgnoreSubmoduleMode)new IgnoreSubmoduleMode().Init("ALL", 0);

		/*
		 * Ignore changes to the working tree of a submodule
		 */
		public static readonly IgnoreSubmoduleMode DIRTY = (IgnoreSubmoduleMode)new IgnoreSubmoduleMode().Init("DIRTY", 1);

		/*
		 * Ignore changes to untracked files in the working tree of a submodule
		 */
		public static readonly IgnoreSubmoduleMode UNTRACKED = (IgnoreSubmoduleMode)new IgnoreSubmoduleMode().Init("UNTRACKED", 2);

		/*
		 * Ignore nothing. That's the default
		 */
		public static readonly IgnoreSubmoduleMode NONE = (IgnoreSubmoduleMode)new IgnoreSubmoduleMode().Init("NONE", 3);

		private static readonly IgnoreSubmoduleMode[] values_ = { ALL, DIRTY, UNTRACKED, NONE };

		public static IgnoreSubmoduleMode[] Values() {
			return (IgnoreSubmoduleMode[])values_.Clone();
		}

		public static IgnoreSubmoduleMode ValueOf(string name) {
			return (IgnoreSubmoduleMode)Sharpen.Enum.ValueOf(typeof(IgnoreSubmoduleMode), name);
		}
	}

	/*
	 * Create a generator to walk over the submodule entries currently in the
	 * index
	 *
	 * The {@code .gitmodules} file is read from the index.
	 *
	 * @param repository
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 * @return generator over submodule index entries. The caller is responsible
	 *         for calling {@link #close()}.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public static SubmoduleWalk ForIndex(global::NGit.Repository repository) {
		SubmoduleWalk generator = new SubmoduleWalk(repository);
		try {
			DirCache index = repository.ReadDirCache();
			generator.SetTree(new DirCacheIterator(index));
		}
		catch (System.IO.IOException e) {
			generator.Close();
			throw e;
		}
		return generator;
	}

	/*
	 * Create a generator and advance it to the submodule entry at the given
	 * path
	 *
	 * @param repository
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 * @param treeId
	 *            the root of a tree containing both a submodule at the given
	 *            path and .gitmodules at the root.
	 * @param path
	 *            a {@link java.lang.String} object.
	 * @return generator at given path. The caller is responsible for calling
	 *         {@link #close()}. Null if no submodule at given path.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public static SubmoduleWalk ForPath(global::NGit.Repository repository, AnyObjectId treeId, string path) {
		SubmoduleWalk generator = new SubmoduleWalk(repository);
		try {
			generator.SetTree(treeId);
			PathFilter filter = PathFilter.Create(path);
			generator.SetFilter(filter);
			generator.SetRootTree(treeId);
			while (generator.Next()) {
				if (filter.IsDone(generator.walk)) {
					return generator;
				}
			}
		}
		catch (System.IO.IOException e) {
			generator.Close();
			throw e;
		}
		generator.Close();
		return null;
	}

	/*
	 * Create a generator and advance it to the submodule entry at the given
	 * path
	 *
	 * @param repository
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 * @param iterator
	 *            the root of a tree containing both a submodule at the given
	 *            path and .gitmodules at the root.
	 * @param path
	 *            a {@link java.lang.String} object.
	 * @return generator at given path. The caller is responsible for calling
	 *         {@link #close()}. Null if no submodule at given path.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public static SubmoduleWalk ForPath(global::NGit.Repository repository, AbstractTreeIterator iterator, string path) {
		SubmoduleWalk generator = new SubmoduleWalk(repository);
		try {
			generator.SetTree(iterator);
			PathFilter filter = PathFilter.Create(path);
			generator.SetFilter(filter);
			generator.SetRootTree(iterator);
			while (generator.Next()) {
				if (filter.IsDone(generator.walk)) {
					return generator;
				}
			}
		}
		catch (System.IO.IOException e) {
			generator.Close();
			throw e;
		}
		generator.Close();
		return null;
	}

	/*
	 * Get submodule directory
	 *
	 * @param parent
	 *            the {@link org.eclipse.jgit.lib.Repository}.
	 * @param path
	 *            submodule path
	 * @return directory
	 */
	public static File GetSubmoduleDirectory(global::NGit.Repository parent, string path) {
		return new File(parent.WorkTree, path);
	}

	/*
	 * Get submodule repository
	 *
	 * @param parent
	 *            the {@link org.eclipse.jgit.lib.Repository}.
	 * @param path
	 *            submodule path
	 * @return repository or null if repository doesn't exist
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public static global::NGit.Repository GetSubmoduleRepository(global::NGit.Repository parent, string path) {
		return GetSubmoduleRepository(parent.WorkTree, path, parent.FS);
	}

	/*
	 * Get submodule repository at path
	 *
	 * @param parent
	 *            the parent
	 * @param path
	 *            submodule path
	 * @return repository or null if repository doesn't exist
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public static global::NGit.Repository GetSubmoduleRepository(File parent, string path) {
		return GetSubmoduleRepository(parent, path, FS.DETECTED);
	}

	/*
	 * Get submodule repository at path, using the specified file system
	 * abstraction
	 *
	 * @param parent
	 *            {@link Repository} that contains the submodule
	 * @param path
	 *            of the working tree of the submodule
	 * @param fs
	 *            the file system abstraction to be used
	 * @return repository or null if repository doesn't exist
	 * @throws IOException
	 *             if an IO error occurred
	 * @since 4.10
	 */
	public static global::NGit.Repository GetSubmoduleRepository(File parent, string path, FS fs) {
		return GetSubmoduleRepository(parent, path, fs, new RepositoryBuilder());
	}

	/*
	 * Get submodule repository at path, using the specified file system
	 * abstraction and the specified builder
	 *
	 * @param parent
	 *            {@link Repository} that contains the submodule
	 * @param path
	 *            of the working tree of the submodule
	 * @param fs
	 *            {@link FS} to use
	 * @param builder
	 *            {@link BaseRepositoryBuilder} to use to build the submodule
	 *            repository
	 * @return the {@link Repository} of the submodule, or {@code null} if it
	 *         doesn't exist
	 * @throws IOException
	 *             if an IO error occurred
	 * @since 5.6
	 */
	public static global::NGit.Repository GetSubmoduleRepository(File parent, string path, FS fs, BaseRepositoryBuilder builder) {
		File subWorkTree = new File(parent, path);
		if (!subWorkTree.IsDirectory()) {
			return null;
		}
		try {
			return builder.SetMustExist(true).SetFS(fs).SetWorkTree(subWorkTree).Build();
		}
		catch (RepositoryNotFoundException e) {
			return null;
		}
	}

	/*
	 * Resolve submodule repository URL.
	 * <p>
	 * This handles relative URLs that are typically specified in the
	 * '.gitmodules' file by resolving them against the remote URL of the parent
	 * repository.
	 * <p>
	 * Relative URLs will be resolved against the parent repository's working
	 * directory if the parent repository has no configured remote URL.
	 *
	 * @param parent
	 *            parent repository
	 * @param url
	 *            absolute or relative URL of the submodule repository
	 * @return resolved URL
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public static string GetSubmoduleRemoteUrl(global::NGit.Repository parent, string url) {
		if (!url.StartsWithOrdinal("./") && !url.StartsWithOrdinal("../")) {
			return url;
		}
		string remoteName = null;
		// Look up remote URL associated wit HEAD ref
		Ref @ref = parent.ExactRef(Constants.HEAD);
		if (@ref != null) {
			if (@ref.IsSymbolic) {
				@ref = @ref.Leaf;
			}
			remoteName = parent.GetConfig().GetString(ConfigConstants.CONFIG_BRANCH_SECTION, global::NGit.Repository.ShortenRefName(@ref.Name), ConfigConstants.CONFIG_KEY_REMOTE);
		}
		// Fall back to 'origin' if current HEAD ref has no remote URL
		if (remoteName == null) {
			remoteName = Constants.DEFAULT_REMOTE_NAME;
		}
		string remoteUrl = parent.GetConfig().GetString(ConfigConstants.CONFIG_REMOTE_SECTION, remoteName, ConfigConstants.CONFIG_KEY_URL);
		// Fall back to parent repository's working directory if no remote URL
		if (remoteUrl == null) {
			remoteUrl = parent.WorkTree.GetAbsolutePath();
			// Normalize slashes to '/'
			if ('\\' == File.separatorChar) {
				remoteUrl = remoteUrl.Replace('\\', '/');
			}
		}
		// Remove trailing '/'
		if (remoteUrl[remoteUrl.Length - 1] == '/') {
			remoteUrl = remoteUrl.SubstringTo(0, remoteUrl.Length - 1);
		}
		char separator = '/';
		string submoduleUrl = url;
		while (submoduleUrl.Length > 0) {
			if (submoduleUrl.StartsWithOrdinal("./")) {
				submoduleUrl = submoduleUrl.Substring(2);
			}
			else if (submoduleUrl.StartsWithOrdinal("../")) {
				//$NON-NLS-1$
				int lastSeparator = remoteUrl.LastIndexOfOrdinal('/');
				if (lastSeparator < 1) {
					lastSeparator = remoteUrl.LastIndexOfOrdinal(':');
					separator = ':';
				}
				if (lastSeparator < 1) {
					throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().submoduleParentRemoteUrlInvalid, remoteUrl));
				}
				remoteUrl = remoteUrl.SubstringTo(0, lastSeparator);
				submoduleUrl = submoduleUrl.Substring(3);
			}
			else {
				break;
			}
		}
		return remoteUrl + separator + submoduleUrl;
	}

	private readonly global::NGit.Repository repository;

	private readonly TreeWalk walk;

	private StoredConfig repoConfig;

	private AbstractTreeIterator rootTree;

	private Config modulesConfig;

	private string path;

	private Map<string, string> pathToName;

	private RepositoryBuilderFactory factory;

	/*
	 * Create submodule generator
	 *
	 * @param repository
	 *            the {@link org.eclipse.jgit.lib.Repository}.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public SubmoduleWalk(global::NGit.Repository repository) {
		this.repository = repository;
		repoConfig = repository.GetConfig();
		walk = new TreeWalk(repository);
		walk.IsRecursive = true;
	}

	/*
	 * Set the config used by this walk.
	 *
	 * This method need only be called if constructing a walk manually instead of
	 * with one of the static factory methods above.
	 *
	 * @param config
	 *            .gitmodules config object
	 * @return this generator
	 */
	public virtual SubmoduleWalk SetModulesConfig(Config config) {
		modulesConfig = config;
		LoadPathNames();
		return this;
	}

	/*
	 * Set the tree used by this walk for finding {@code .gitmodules}.
	 * <p>
	 * The root tree is not read until the first submodule is encountered by the
	 * walk.
	 * <p>
	 * This method need only be called if constructing a walk manually instead of
	 * with one of the static factory methods above.
	 *
	 * @param tree
	 *            tree containing .gitmodules
	 * @return this generator
	 */
	public virtual SubmoduleWalk SetRootTree(AbstractTreeIterator tree) {
		rootTree = tree;
		modulesConfig = null;
		pathToName = null;
		return this;
	}

	/*
	 * Set the tree used by this walk for finding {@code .gitmodules}.
	 * <p>
	 * The root tree is not read until the first submodule is encountered by the
	 * walk.
	 * <p>
	 * This method need only be called if constructing a walk manually instead
	 * of with one of the static factory methods above.
	 *
	 * @param id
	 *            ID of a tree containing .gitmodules
	 * @return this generator
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual SubmoduleWalk SetRootTree(AnyObjectId id) {
		CanonicalTreeParser p = new CanonicalTreeParser();
		p.Reset(walk.ObjectReader, id);
		rootTree = p;
		modulesConfig = null;
		pathToName = null;
		return this;
	}

	/*
	 * Load the config for this walk from {@code .gitmodules}.
	 * <p>
	 * Uses the root tree if {@link #setRootTree(AbstractTreeIterator)} was
	 * previously called, otherwise uses the working tree.
	 * <p>
	 * If no submodule config is found, loads an empty config.
	 *
	 * @return this generator
	 * @throws java.io.IOException
	 *             if an error occurred, or if the repository is bare
	 * @throws org.eclipse.jgit.errors.ConfigInvalidException
	 *             if .gitmodules config is invalid
	 */
	public virtual SubmoduleWalk LoadModulesConfig() {
		if (rootTree == null) {
			File modulesFile = new File(repository.WorkTree, Constants.DOT_GIT_MODULES);
			FileBasedConfig config = new FileBasedConfig(modulesFile, repository.FS);
			config.Load();
			modulesConfig = config;
			LoadPathNames();
		}
		else {
			using (TreeWalk configWalk = new TreeWalk(repository))
			{
				configWalk.AddTree(rootTree);
				// The root tree may be part of the submodule walk, so we need to revert
				// it after this walk.
				int idx;
				for (idx = 0; !rootTree.First(); idx++) {
					rootTree.Back(1);
				}
				try {
					configWalk.IsRecursive = false;
					PathFilter filter = PathFilter.Create(Constants.DOT_GIT_MODULES);
					configWalk.Filter = filter;
					while (configWalk.Next()) {
						if (filter.IsDone(configWalk)) {
							modulesConfig = new BlobBasedConfig(null, repository, configWalk.GetObjectId(0));
							LoadPathNames();
							return this;
						}
					}
					modulesConfig = new Config();
					pathToName = null;
				}
				finally {
					if (idx > 0) {
						rootTree.Next(idx);
					}
				}
			}
		}
		return this;
	}

	private void LoadPathNames() {
		pathToName = null;
		if (modulesConfig != null) {
			HashMap<string, string> pathNames = new HashMap<string, string>();
			foreach (string name in modulesConfig.GetSubsections(ConfigConstants.CONFIG_SUBMODULE_SECTION)) {
				pathNames.Put(modulesConfig.GetString(ConfigConstants.CONFIG_SUBMODULE_SECTION, name, ConfigConstants.CONFIG_KEY_PATH), name);
			}
			pathToName = pathNames;
		}
	}

	/*
	 * Checks whether the working tree contains a .gitmodules file. That's a
	 * hint that the repo contains submodules.
	 *
	 * @param repository
	 *            the repository to check
	 * @return <code>true</code> if the working tree contains a .gitmodules
	 *         file, <code>false</code> otherwise. Always returns
	 *         <code>false</code> for bare repositories.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @throws CorruptObjectException
	 *             if a corrupt object was found
	 * @since 3.6
	 */
	public static bool ContainsGitModulesFile(global::NGit.Repository repository) {
		if (repository.IsBare) {
			return false;
		}
		File modulesFile = new File(repository.WorkTree, Constants.DOT_GIT_MODULES);
		return modulesFile.Exists();
	}

	private void LazyLoadModulesConfig() {
		if (modulesConfig == null) {
			LoadModulesConfig();
		}
	}

	private string GetModuleName(string modulePath) {
		string name = pathToName != null ? pathToName.Get(modulePath) : null;
		return name != null ? name : modulePath;
	}

	/*
	 * Set tree filter
	 *
	 * @param filter
	 *            a {@link org.eclipse.jgit.treewalk.filter.TreeFilter} object.
	 * @return this generator
	 */
	public virtual SubmoduleWalk SetFilter(TreeFilter filter) {
		walk.Filter = filter;
		return this;
	}

	/*
	 * Set the tree iterator used for finding submodule entries
	 *
	 * @param iterator
	 *            an {@link org.eclipse.jgit.treewalk.AbstractTreeIterator}
	 *            object.
	 * @return this generator
	 * @throws org.eclipse.jgit.errors.CorruptObjectException
	 *             if a corrupt object was found
	 */
	public virtual SubmoduleWalk SetTree(AbstractTreeIterator iterator) {
		walk.AddTree(iterator);
		return this;
	}

	/*
	 * Set the tree used for finding submodule entries
	 *
	 * @param treeId
	 *            an {@link org.eclipse.jgit.lib.AnyObjectId} object.
	 * @return this generator
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @throws IncorrectObjectTypeException
	 *             if object has unexpected type
	 * @throws MissingObjectException
	 *             if object is missing
	 */
	public virtual SubmoduleWalk SetTree(AnyObjectId treeId) {
		walk.AddTree(treeId);
		return this;
	}

	/*
	 * Reset generator and start new submodule walk
	 *
	 * @return this generator
	 */
	public virtual SubmoduleWalk Reset() {
		repoConfig = repository.GetConfig();
		modulesConfig = null;
		pathToName = null;
		walk.Reset();
		return this;
	}

	/*
	 * Get directory that will be the root of the submodule's local repository
	 *
	 * @return submodule repository directory
	 */
	public virtual File Directory => GetSubmoduleDirectory(repository, path);

	/*
	 * Advance to next submodule in the index tree.
	 *
	 * The object id and path of the next entry can be obtained by calling
	 * {@link #getObjectId()} and {@link #getPath()}.
	 *
	 * @return true if entry found, false otherwise
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual bool Next() {
		while (walk.Next()) {
			if (FileMode.GITLINK != walk.GetFileMode(0)) {
				continue;
			}
			path = walk.PathString;
			return true;
		}
		path = null;
		return false;
	}

	/*
	 * Get path of current submodule entry
	 *
	 * @return path
	 */
	public virtual string Path => path;

	/*
	 * Sets the {@link RepositoryBuilderFactory} to use for creating submodule
	 * repositories. If none is set, a plain {@link RepositoryBuilder} is used.
	 *
	 * @param factory
	 *            to set
	 * @since 5.6
	 */
	public virtual void SetBuilderFactory(RepositoryBuilderFactory factory) {
		this.factory = factory;
	}

	private BaseRepositoryBuilder Builder => factory != null ? factory.Get() : new RepositoryBuilder();

	/*
	 * The module name for the current submodule entry (used for the section
	 * name of .git/config)
	 *
	 * @since 4.10
	 * @return name of the submodule
	 * @throws ConfigInvalidException
	 *             if the .gitmodules config is invalid
	 * @throws IOException
	 *             if an IO error occurred
	 */
	public virtual string GetModuleName() {
		LazyLoadModulesConfig();
		return GetModuleName(path);
	}

	/*
	 * Get object id of current submodule entry
	 *
	 * @return object id
	 */
	public virtual global::NGit.ObjectId ObjectId => walk.GetObjectId(0);

	/*
	 * Get the configured path for current entry. This will be the value from
	 * the .gitmodules file in the current repository's working tree.
	 *
	 * @return configured path
	 * @throws org.eclipse.jgit.errors.ConfigInvalidException
	 *             if .gitmodules config is invalid
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual string GetModulesPath() {
		LazyLoadModulesConfig();
		return modulesConfig.GetString(ConfigConstants.CONFIG_SUBMODULE_SECTION, GetModuleName(), ConfigConstants.CONFIG_KEY_PATH);
	}

	/*
	 * Get the configured remote URL for current entry. This will be the value
	 * from the repository's config.
	 *
	 * @return configured URL
	 * @throws org.eclipse.jgit.errors.ConfigInvalidException
	 *             if .gitmodules config is invalid
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual string GetConfigUrl() {
		return repoConfig.GetString(ConfigConstants.CONFIG_SUBMODULE_SECTION, GetModuleName(), ConfigConstants.CONFIG_KEY_URL);
	}

	/*
	 * Get the configured remote URL for current entry. This will be the value
	 * from the .gitmodules file in the current repository's working tree.
	 *
	 * @return configured URL
	 * @throws org.eclipse.jgit.errors.ConfigInvalidException
	 *             if .gitmodules config is invalid
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual string GetModulesUrl() {
		LazyLoadModulesConfig();
		return modulesConfig.GetString(ConfigConstants.CONFIG_SUBMODULE_SECTION, GetModuleName(), ConfigConstants.CONFIG_KEY_URL);
	}

	/*
	 * Get the configured update field for current entry. This will be the value
	 * from the repository's config.
	 *
	 * @return update value
	 * @throws org.eclipse.jgit.errors.ConfigInvalidException
	 *             if .gitmodules config is invalid
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual string GetConfigUpdate() {
		return repoConfig.GetString(ConfigConstants.CONFIG_SUBMODULE_SECTION, GetModuleName(), ConfigConstants.CONFIG_KEY_UPDATE);
	}

	/*
	 * Get the configured update field for current entry. This will be the value
	 * from the .gitmodules file in the current repository's working tree.
	 *
	 * @return update value
	 * @throws org.eclipse.jgit.errors.ConfigInvalidException
	 *             if .gitmodules config is invalid
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual string GetModulesUpdate() {
		LazyLoadModulesConfig();
		return modulesConfig.GetString(ConfigConstants.CONFIG_SUBMODULE_SECTION, GetModuleName(), ConfigConstants.CONFIG_KEY_UPDATE);
	}

	/*
	 * Get the configured ignore field for the current entry. This will be the
	 * value from the .gitmodules file in the current repository's working tree.
	 *
	 * @return ignore value
	 * @throws org.eclipse.jgit.errors.ConfigInvalidException
	 *             if .gitmodules config is invalid
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 3.6
	 */
	public virtual SubmoduleWalk.IgnoreSubmoduleMode GetModulesIgnore() {
		SubmoduleWalk.IgnoreSubmoduleMode mode = repoConfig.GetEnum<SubmoduleWalk.IgnoreSubmoduleMode>(SubmoduleWalk.IgnoreSubmoduleMode.Values(), ConfigConstants.CONFIG_SUBMODULE_SECTION, GetModuleName(), ConfigConstants.CONFIG_KEY_IGNORE);
		if (mode != null) {
			return mode;
		}
		LazyLoadModulesConfig();
		return modulesConfig.GetEnum<SubmoduleWalk.IgnoreSubmoduleMode>(ConfigConstants.CONFIG_SUBMODULE_SECTION, GetModuleName(), ConfigConstants.CONFIG_KEY_IGNORE, SubmoduleWalk.IgnoreSubmoduleMode.NONE);
	}

	/*
	 * Get repository for current submodule entry
	 *
	 * @return repository or null if non-existent
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual global::NGit.Repository Repository => GetSubmoduleRepository(repository.WorkTree, path, repository.FS, Builder);

	/*
	 * Get commit id that HEAD points to in the current submodule's repository
	 *
	 * @return object id of HEAD reference
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual global::NGit.ObjectId Head {
		get {
			using (global::NGit.Repository subRepo = Repository)
			{
				if (subRepo == null) {
					return null;
				}
				return subRepo.Resolve(Constants.HEAD);
			}
		}
	}

	/*
	 * Get ref that HEAD points to in the current submodule's repository
	 *
	 * @return ref name, null on failures
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual string HeadRef {
		get {
			using (global::NGit.Repository subRepo = Repository)
			{
				if (subRepo == null) {
					return null;
				}
				Ref head = subRepo.ExactRef(Constants.HEAD);
				return head != null ? head.Leaf.Name : null;
			}
		}
	}

	/*
	 * Get the resolved remote URL for the current submodule.
	 * <p>
	 * This method resolves the value of {@link #getModulesUrl()} to an absolute
	 * URL
	 *
	 * @return resolved remote URL
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @throws org.eclipse.jgit.errors.ConfigInvalidException
	 *             if .gitmodules config is invalid
	 */
	public virtual string GetRemoteUrl() {
		string url = GetModulesUrl();
		return url != null ? GetSubmoduleRemoteUrl(repository, url) : null;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Release any resources used by this walker's reader.
	 *
	 * @since 4.0
	 */
	public virtual void Close() {
		walk.Close();
	}
}
