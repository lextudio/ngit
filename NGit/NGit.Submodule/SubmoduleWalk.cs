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
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using DirCache = NGit.Dircache.DirCache;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using FS = NGit.Util.FS;
using FileBasedConfig = NGit.Storage.File.FileBasedConfig;
using FileMode = NGit.FileMode;
using IRef = NGit.IRef;
using IRepositoryBuilderFactory = NGit.IRepositoryBuilderFactory;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using RepositoryBuilder = NGit.RepositoryBuilder;
using RepositoryNotFoundException = NGit.Errors.RepositoryNotFoundException;
using StoredConfig = NGit.StoredConfig;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>Walker that visits all submodule entries found in a tree</summary>
public class SubmoduleWalk : AutoCloseable {
	/// <summary>The values for the config parameter submodule.&lt;name&gt;.ignore</summary>
	public class IgnoreSubmoduleMode : Sharpen.Enum {
		/// <summary>Ignore all modifications to submodules</summary>
		public static readonly IgnoreSubmoduleMode ALL = (IgnoreSubmoduleMode)new IgnoreSubmoduleMode().Init("ALL", 0);

		/// <summary>Ignore changes to the working tree of a submodule</summary>
		[Sharpen.JavaName("DIRTY")] public static readonly IgnoreSubmoduleMode Dirty = (IgnoreSubmoduleMode)new IgnoreSubmoduleMode().Init("DIRTY", 1);

		/// <summary>Ignore changes to untracked files in the working tree of a submodule</summary>
		[Sharpen.JavaName("UNTRACKED")] public static readonly IgnoreSubmoduleMode Untracked = (IgnoreSubmoduleMode)new IgnoreSubmoduleMode().Init("UNTRACKED", 2);

		/// <summary>Ignore nothing. That's the default</summary>
		[Sharpen.JavaName("NONE")] public static readonly IgnoreSubmoduleMode None = (IgnoreSubmoduleMode)new IgnoreSubmoduleMode().Init("NONE", 3);

		private static readonly IgnoreSubmoduleMode[] values_ = { ALL, Dirty, Untracked, None };

		public static IgnoreSubmoduleMode[] Values() {
			return (IgnoreSubmoduleMode[])values_.Clone();
		}

		public static IgnoreSubmoduleMode ValueOf(string name) {
			return (IgnoreSubmoduleMode)Sharpen.Enum.ValueOf(typeof(IgnoreSubmoduleMode), name);
		}
	}

	/// <summary>
	/// Create a generator to walk over the submodule entries currently in the
	/// index
	///
	/// The <c>.gitmodules</c> file is read from the index.
	/// </summary>
	/// <param name="repository">a <see cref="global::NGit.Repository"/> object.</param>
	/// <returns>
	/// generator over submodule index entries. The caller is responsible
	///         for calling <c>close()</c>.
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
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

	/// <summary>
	/// Create a generator and advance it to the submodule entry at the given
	/// path
	/// </summary>
	/// <param name="repository">a <see cref="global::NGit.Repository"/> object.</param>
	/// <param name="treeId">
	/// the root of a tree containing both a submodule at the given
	///            path and .gitmodules at the root.
	/// </param>
	/// <param name="path">a <c>java.lang.String</c> object.</param>
	/// <returns>
	/// generator at given path. The caller is responsible for calling
	///         <c>close()</c>. Null if no submodule at given path.
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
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

	/// <summary>
	/// Create a generator and advance it to the submodule entry at the given
	/// path
	/// </summary>
	/// <param name="repository">a <see cref="global::NGit.Repository"/> object.</param>
	/// <param name="iterator">
	/// the root of a tree containing both a submodule at the given
	///            path and .gitmodules at the root.
	/// </param>
	/// <param name="path">a <c>java.lang.String</c> object.</param>
	/// <returns>
	/// generator at given path. The caller is responsible for calling
	///         <c>close()</c>. Null if no submodule at given path.
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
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

	/// <summary>Get submodule directory</summary>
	/// <param name="parent">the <see cref="global::NGit.Repository"/>.</param>
	/// <param name="path">submodule path</param>
	/// <returns>directory</returns>
	public static File GetSubmoduleDirectory(global::NGit.Repository parent, string path) {
		return new File(parent.WorkTree, path);
	}

	/// <summary>Get submodule repository</summary>
	/// <param name="parent">the <see cref="global::NGit.Repository"/>.</param>
	/// <param name="path">submodule path</param>
	/// <returns>repository or null if repository doesn't exist</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static global::NGit.Repository GetSubmoduleRepository(global::NGit.Repository parent, string path) {
		return GetSubmoduleRepository(parent.WorkTree, path, parent.FS);
	}

	/// <summary>Get submodule repository at path</summary>
	/// <param name="parent">the parent</param>
	/// <param name="path">submodule path</param>
	/// <returns>repository or null if repository doesn't exist</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static global::NGit.Repository GetSubmoduleRepository(File parent, string path) {
		return GetSubmoduleRepository(parent, path, FS.Detected);
	}

	/// <summary>
	/// Get submodule repository at path, using the specified file system
	/// abstraction
	/// </summary>
	/// <param name="parent"><see cref="global::NGit.Repository"/> that contains the submodule</param>
	/// <param name="path">of the working tree of the submodule</param>
	/// <param name="fs">the file system abstraction to be used</param>
	/// <returns>repository or null if repository doesn't exist</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static global::NGit.Repository GetSubmoduleRepository(File parent, string path, FS fs) {
		return GetSubmoduleRepository(parent, path, fs, new RepositoryBuilder());
	}

	/// <summary>
	/// Get submodule repository at path, using the specified file system
	/// abstraction and the specified builder
	/// </summary>
	/// <param name="parent"><see cref="global::NGit.Repository"/> that contains the submodule</param>
	/// <param name="path">of the working tree of the submodule</param>
	/// <param name="fs"><see cref="FS"/> to use</param>
	/// <param name="builder">
	/// <see cref="BaseRepositoryBuilder"/> to use to build the submodule
	///            repository
	/// </param>
	/// <returns>
	/// the <see cref="global::NGit.Repository"/> of the submodule, or <c>null</c> if it
	///         doesn't exist
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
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

	/// <summary>Resolve submodule repository URL.</summary>
	/// <param name="parent">parent repository</param>
	/// <param name="url">absolute or relative URL of the submodule repository</param>
	/// <returns>resolved URL</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// <para>
	/// This handles relative URLs that are typically specified in the
	/// '.gitmodules' file by resolving them against the remote URL of the parent
	/// repository.
	/// </para><para>
	/// Relative URLs will be resolved against the parent repository's working
	/// directory if the parent repository has no configured remote URL.</para>
	/// </remarks>
	public static string GetSubmoduleRemoteUrl(global::NGit.Repository parent, string url) {
		if (!url.StartsWithOrdinal("./") && !url.StartsWithOrdinal("../")) {
			return url;
		}
		string remoteName = null;
		// Look up remote URL associated wit HEAD ref
		IRef @ref = parent.ExactRef(Constants.Head);
		if (@ref != null) {
			if (@ref.IsSymbolic) {
				@ref = @ref.Leaf;
			}
			remoteName = parent.GetConfig().GetString(ConfigConstants.ConfigBranchSection, global::NGit.Repository.ShortenRefName(@ref.Name), ConfigConstants.ConfigKeyRemote);
		}
		// Fall back to 'origin' if current HEAD ref has no remote URL
		if (remoteName == null) {
			remoteName = Constants.DefaultRemoteName;
		}
		string remoteUrl = parent.GetConfig().GetString(ConfigConstants.ConfigRemoteSection, remoteName, ConfigConstants.ConfigKeyUrl);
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

	private IRepositoryBuilderFactory factory;

	/// <summary>Create submodule generator</summary>
	/// <param name="repository">the <see cref="global::NGit.Repository"/>.</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public SubmoduleWalk(global::NGit.Repository repository) {
		this.repository = repository;
		repoConfig = repository.GetConfig();
		walk = new TreeWalk(repository);
		walk.IsRecursive = true;
	}

	/// <summary>
	/// Set the config used by this walk.
	///
	/// This method need only be called if constructing a walk manually instead of
	/// with one of the static factory methods above.
	/// </summary>
	/// <param name="config">.gitmodules config object</param>
	/// <returns>this generator</returns>
	public virtual SubmoduleWalk SetModulesConfig(Config config) {
		modulesConfig = config;
		LoadPathNames();
		return this;
	}

	/// <summary>Set the tree used by this walk for finding <c>.gitmodules</c>.</summary>
	/// <param name="tree">tree containing .gitmodules</param>
	/// <returns>this generator</returns>
	/// <remarks>
	/// <para>
	/// The root tree is not read until the first submodule is encountered by the
	/// walk.
	/// </para><para>
	/// This method need only be called if constructing a walk manually instead of
	/// with one of the static factory methods above.</para>
	/// </remarks>
	public virtual SubmoduleWalk SetRootTree(AbstractTreeIterator tree) {
		rootTree = tree;
		modulesConfig = null;
		pathToName = null;
		return this;
	}

	/// <summary>Set the tree used by this walk for finding <c>.gitmodules</c>.</summary>
	/// <param name="id">ID of a tree containing .gitmodules</param>
	/// <returns>this generator</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// <para>
	/// The root tree is not read until the first submodule is encountered by the
	/// walk.
	/// </para><para>
	/// This method need only be called if constructing a walk manually instead
	/// of with one of the static factory methods above.</para>
	/// </remarks>
	public virtual SubmoduleWalk SetRootTree(AnyObjectId id) {
		CanonicalTreeParser p = new CanonicalTreeParser();
		p.Reset(walk.ObjectReader, id);
		rootTree = p;
		modulesConfig = null;
		pathToName = null;
		return this;
	}

	/// <summary>Load the config for this walk from <c>.gitmodules</c>.</summary>
	/// <returns>this generator</returns>
	/// <exception cref="System.IO.IOException">if an error occurred, or if the repository is bare</exception>
	/// <exception cref="ConfigInvalidException">if .gitmodules config is invalid</exception>
	/// <remarks>
	/// <para>
	/// Uses the root tree if <see cref="SubmoduleWalk.SetRootTree"/> was
	/// previously called, otherwise uses the working tree.
	/// </para><para>
	/// If no submodule config is found, loads an empty config.</para>
	/// </remarks>
	public virtual SubmoduleWalk LoadModulesConfig() {
		if (rootTree == null) {
			File modulesFile = new File(repository.WorkTree, Constants.DotGitModules);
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
					PathFilter filter = PathFilter.Create(Constants.DotGitModules);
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
			foreach (string name in modulesConfig.GetSubsections(ConfigConstants.ConfigSubmoduleSection)) {
				pathNames.Put(modulesConfig.GetString(ConfigConstants.ConfigSubmoduleSection, name, ConfigConstants.ConfigKeyPath), name);
			}
			pathToName = pathNames;
		}
	}

	/// <summary>
	/// Checks whether the working tree contains a .gitmodules file. That's a
	/// hint that the repo contains submodules.
	/// </summary>
	/// <param name="repository">the repository to check</param>
	/// <returns>
	/// <c>true</c> if the working tree contains a .gitmodules
	///         file, <c>false</c> otherwise. Always returns
	///         <c>false</c> for bare repositories.
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <exception cref="CorruptObjectException">if a corrupt object was found</exception>
	public static bool ContainsGitModulesFile(global::NGit.Repository repository) {
		if (repository.IsBare) {
			return false;
		}
		File modulesFile = new File(repository.WorkTree, Constants.DotGitModules);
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

	/// <summary>Set tree filter</summary>
	/// <param name="filter">a <see cref="TreeFilter"/> object.</param>
	/// <returns>this generator</returns>
	public virtual SubmoduleWalk SetFilter(TreeFilter filter) {
		walk.Filter = filter;
		return this;
	}

	/// <summary>Set the tree iterator used for finding submodule entries</summary>
	/// <param name="iterator">
	/// an <see cref="AbstractTreeIterator"/>
	///            object.
	/// </param>
	/// <returns>this generator</returns>
	/// <exception cref="CorruptObjectException">if a corrupt object was found</exception>
	public virtual SubmoduleWalk SetTree(AbstractTreeIterator iterator) {
		walk.AddTree(iterator);
		return this;
	}

	/// <summary>Set the tree used for finding submodule entries</summary>
	/// <param name="treeId">an <see cref="AnyObjectId"/> object.</param>
	/// <returns>this generator</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <exception cref="IncorrectObjectTypeException">if object has unexpected type</exception>
	/// <exception cref="MissingObjectException">if object is missing</exception>
	public virtual SubmoduleWalk SetTree(AnyObjectId treeId) {
		walk.AddTree(treeId);
		return this;
	}

	/// <summary>Reset generator and start new submodule walk</summary>
	/// <returns>this generator</returns>
	public virtual SubmoduleWalk Reset() {
		repoConfig = repository.GetConfig();
		modulesConfig = null;
		pathToName = null;
		walk.Reset();
		return this;
	}

	/// <summary>Get directory that will be the root of the submodule's local repository</summary>
	/// <value>submodule repository directory</value>
	public virtual File Directory => GetSubmoduleDirectory(repository, path);

	/// <summary>
	/// Advance to next submodule in the index tree.
	///
	/// The object id and path of the next entry can be obtained by calling
	/// <see cref="SubmoduleWalk.ObjectId"/> and <see cref="SubmoduleWalk.Path"/>.
	/// </summary>
	/// <returns>true if entry found, false otherwise</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual bool Next() {
		while (walk.Next()) {
			if (FileMode.Gitlink != walk.GetFileMode(0)) {
				continue;
			}
			path = walk.PathString;
			return true;
		}
		path = null;
		return false;
	}

	/// <summary>Get path of current submodule entry</summary>
	/// <value>path</value>
	public virtual string Path => path;

	/// <summary>
	/// Sets the <see cref="IRepositoryBuilderFactory"/> to use for creating submodule
	/// repositories. If none is set, a plain <see cref="RepositoryBuilder"/> is used.
	/// </summary>
	/// <param name="factory">to set</param>
	public virtual void SetBuilderFactory(IRepositoryBuilderFactory factory) {
		this.factory = factory;
	}

	private BaseRepositoryBuilder Builder => factory != null ? factory.Get() : new RepositoryBuilder();

	/// <summary>
	/// The module name for the current submodule entry (used for the section
	/// name of .git/config)
	/// </summary>
	/// <returns>name of the submodule</returns>
	/// <exception cref="ConfigInvalidException">if the .gitmodules config is invalid</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual string GetModuleName() {
		LazyLoadModulesConfig();
		return GetModuleName(path);
	}

	/// <summary>Get object id of current submodule entry</summary>
	/// <value>object id</value>
	public virtual global::NGit.ObjectId ObjectId => walk.GetObjectId(0);

	/// <summary>
	/// Get the configured path for current entry. This will be the value from
	/// the .gitmodules file in the current repository's working tree.
	/// </summary>
	/// <returns>configured path</returns>
	/// <exception cref="ConfigInvalidException">if .gitmodules config is invalid</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual string GetModulesPath() {
		LazyLoadModulesConfig();
		return modulesConfig.GetString(ConfigConstants.ConfigSubmoduleSection, GetModuleName(), ConfigConstants.ConfigKeyPath);
	}

	/// <summary>
	/// Get the configured remote URL for current entry. This will be the value
	/// from the repository's config.
	/// </summary>
	/// <returns>configured URL</returns>
	/// <exception cref="ConfigInvalidException">if .gitmodules config is invalid</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual string GetConfigUrl() {
		return repoConfig.GetString(ConfigConstants.ConfigSubmoduleSection, GetModuleName(), ConfigConstants.ConfigKeyUrl);
	}

	/// <summary>
	/// Get the configured remote URL for current entry. This will be the value
	/// from the .gitmodules file in the current repository's working tree.
	/// </summary>
	/// <returns>configured URL</returns>
	/// <exception cref="ConfigInvalidException">if .gitmodules config is invalid</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual string GetModulesUrl() {
		LazyLoadModulesConfig();
		return modulesConfig.GetString(ConfigConstants.ConfigSubmoduleSection, GetModuleName(), ConfigConstants.ConfigKeyUrl);
	}

	/// <summary>
	/// Get the configured update field for current entry. This will be the value
	/// from the repository's config.
	/// </summary>
	/// <returns>update value</returns>
	/// <exception cref="ConfigInvalidException">if .gitmodules config is invalid</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual string GetConfigUpdate() {
		return repoConfig.GetString(ConfigConstants.ConfigSubmoduleSection, GetModuleName(), ConfigConstants.ConfigKeyUpdate);
	}

	/// <summary>
	/// Get the configured update field for current entry. This will be the value
	/// from the .gitmodules file in the current repository's working tree.
	/// </summary>
	/// <returns>update value</returns>
	/// <exception cref="ConfigInvalidException">if .gitmodules config is invalid</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual string GetModulesUpdate() {
		LazyLoadModulesConfig();
		return modulesConfig.GetString(ConfigConstants.ConfigSubmoduleSection, GetModuleName(), ConfigConstants.ConfigKeyUpdate);
	}

	/// <summary>
	/// Get the configured ignore field for the current entry. This will be the
	/// value from the .gitmodules file in the current repository's working tree.
	/// </summary>
	/// <returns>ignore value</returns>
	/// <exception cref="ConfigInvalidException">if .gitmodules config is invalid</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual SubmoduleWalk.IgnoreSubmoduleMode GetModulesIgnore() {
		SubmoduleWalk.IgnoreSubmoduleMode mode = repoConfig.GetEnum<SubmoduleWalk.IgnoreSubmoduleMode>(SubmoduleWalk.IgnoreSubmoduleMode.Values(), ConfigConstants.ConfigSubmoduleSection, GetModuleName(), ConfigConstants.ConfigKeyIgnore);
		if (mode != null) {
			return mode;
		}
		LazyLoadModulesConfig();
		return modulesConfig.GetEnum<SubmoduleWalk.IgnoreSubmoduleMode>(ConfigConstants.ConfigSubmoduleSection, GetModuleName(), ConfigConstants.ConfigKeyIgnore, SubmoduleWalk.IgnoreSubmoduleMode.None);
	}

	/// <summary>Get repository for current submodule entry</summary>
	/// <value>repository or null if non-existent</value>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual global::NGit.Repository Repository => GetSubmoduleRepository(repository.WorkTree, path, repository.FS, Builder);

	/// <summary>Get commit id that HEAD points to in the current submodule's repository</summary>
	/// <value>object id of HEAD reference</value>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual global::NGit.ObjectId Head {
		get {
			using (global::NGit.Repository subRepo = Repository)
			{
				if (subRepo == null) {
					return null;
				}
				return subRepo.Resolve(Constants.Head);
			}
		}
	}

	/// <summary>Get ref that HEAD points to in the current submodule's repository</summary>
	/// <value>ref name, null on failures</value>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual string HeadRef {
		get {
			using (global::NGit.Repository subRepo = Repository)
			{
				if (subRepo == null) {
					return null;
				}
				IRef head = subRepo.ExactRef(Constants.Head);
				return head != null ? head.Leaf.Name : null;
			}
		}
	}

	/// <summary>Get the resolved remote URL for the current submodule.</summary>
	/// <returns>resolved remote URL</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <exception cref="ConfigInvalidException">if .gitmodules config is invalid</exception>
	/// <remarks>
	/// This method resolves the value of <see cref="SubmoduleWalk.GetModulesUrl"/> to an absolute
	/// URL
	/// </remarks>
	public virtual string GetRemoteUrl() {
		string url = GetModulesUrl();
		return url != null ? GetSubmoduleRemoteUrl(repository, url) : null;
	}

	/// <summary>Release any resources used by this walker's reader.</summary>
	public virtual void Close() {
		walk.Close();
	}
}
