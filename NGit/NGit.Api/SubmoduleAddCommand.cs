/*
 * Copyright (C) 2011, GitHub Inc. and others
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
using FileBasedConfig = NGit.Storage.File.FileBasedConfig;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NoFilepatternException = NGit.Api.Errors.NoFilepatternException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using ProgressMonitor = NGit.ProgressMonitor;
using StoredConfig = NGit.StoredConfig;
using SubmoduleValidator = NGit.Internal.Submodule.SubmoduleValidator;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;

/// <summary>
/// A class used to execute a submodule add command.
///
/// This will clone the configured submodule, register the submodule in the
/// .gitmodules file and the repository config file, and also add the submodule
/// and .gitmodules file to the index.
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-submodule.html"/>
public class SubmoduleAddCommand : TransportCommand<SubmoduleAddCommand, global::NGit.Repository> {
	private string name;

	private string path;

	private string uri;

	private ProgressMonitor monitor;

	/// <summary>Constructor for SubmoduleAddCommand.</summary>
	/// <param name="repo">a <see cref="global::NGit.Repository"/> object.</param>
	public SubmoduleAddCommand(global::NGit.Repository repo) : base(repo) {
	}

	/// <summary>Set the submodule name</summary>
	/// <param name="name">name of the submodule</param>
	/// <returns>this command</returns>
	public virtual SubmoduleAddCommand SetName(string name) {
		this.name = name;
		return this;
	}

	/// <summary>Set repository-relative path of submodule</summary>
	/// <param name="path">(with <c>/</c> as separator)</param>
	/// <returns>this command</returns>
	public virtual SubmoduleAddCommand SetPath(string path) {
		this.path = path;
		return this;
	}

	/// <summary>Set URI to clone submodule from</summary>
	/// <param name="uri">a <c>java.lang.String</c> object.</param>
	/// <returns>this command</returns>
	public virtual SubmoduleAddCommand SetURI(string uri) {
		this.uri = uri;
		return this;
	}

	/// <summary>
	/// The progress monitor associated with the clone operation. By default,
	/// this is set to <c>NullProgressMonitor</c>
	/// </summary>
	/// <seealso cref="NullProgressMonitor"/>
	/// <param name="monitor">a <see cref="ProgressMonitor"/> object.</param>
	/// <returns>this command</returns>
	public virtual SubmoduleAddCommand SetProgressMonitor(ProgressMonitor monitor) {
		this.monitor = monitor;
		return this;
	}

	/// <summary>Is the configured already a submodule in the index?</summary>
	/// <returns>true if submodule exists in index, false otherwise</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	protected internal virtual bool SubmoduleExists() {
		TreeFilter filter = PathFilter.Create(path);
		using (SubmoduleWalk w = SubmoduleWalk.ForIndex(repo))
		{
			return w.SetFilter(filter).Next();
		}
	}

	/// <summary>
	/// Executes the <c>SubmoduleAddCommand</c>
	///
	/// The <c>Repository</c> instance returned by this command needs to be
	/// closed by the caller to free resources held by the <c>Repository</c>
	/// instance. It is recommended to call this method as soon as you don't need
	/// a reference to this <c>Repository</c> instance anymore.
	/// </summary>
	public override global::NGit.Repository Call() {
		CheckCallable();
		if (path == null || path.Length == 0) {
			throw new System.ArgumentException(JGitText.Get().pathNotConfigured);
		}
		if (uri == null || uri.Length == 0) {
			throw new System.ArgumentException(JGitText.Get().uriNotConfigured);
		}
		if (name == null || name.Length == 0) {
			// Use the path as the default.
			name = path;
		}
		try {
			SubmoduleValidator.AssertValidSubmoduleName(name);
			SubmoduleValidator.AssertValidSubmodulePath(path);
			SubmoduleValidator.AssertValidSubmoduleUri(uri);
		}
		catch (SubmoduleValidator.SubmoduleValidationException e) {
			throw new System.ArgumentException(e.Message);
		}
		try {
			if (SubmoduleExists()) {
				throw new JGitInternalException(MessageFormat.Format(JGitText.Get().submoduleExists, path));
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		string resolvedUri;
		try {
			resolvedUri = SubmoduleWalk.GetSubmoduleRemoteUrl(repo, uri);
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		try {
			SubmoduleValidator.AssertPathInTree(repo.WorkTree, path);
		}
		catch (SubmoduleValidator.SubmoduleValidationException e) {
			throw new System.ArgumentException(e.Message);
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		// Clone submodule repository
		File moduleDirectory = SubmoduleWalk.GetSubmoduleDirectory(repo, path);
		CloneCommand clone = Git.CloneRepository();
		Configure<CloneCommand, Git>(clone);
		clone.SetDirectory(moduleDirectory);
		clone.SetGitDir(new File(new File(repo.CommonDirectory, Constants.MODULES), path));
		clone.SetRelativePaths(true);
		clone.SetURI(resolvedUri);
		if (monitor != null) {
			clone.SetProgressMonitor(monitor);
		}
		global::NGit.Repository subRepo = null;
		using (Git git = clone.Call())
		{
			subRepo = git.Repository;
			subRepo.IncrementOpen();
		}
		// Save submodule URL to parent repository's config
		StoredConfig config = repo.GetConfig();
		config.SetString(ConfigConstants.CONFIG_SUBMODULE_SECTION, name, ConfigConstants.CONFIG_KEY_URL, resolvedUri);
		try {
			config.Save();
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		// Save path and URL to parent repository's .gitmodules file
		FileBasedConfig modulesConfig = new FileBasedConfig(new File(repo.WorkTree, Constants.DOT_GIT_MODULES), repo.FS);
		try {
			modulesConfig.Load();
			modulesConfig.SetString(ConfigConstants.CONFIG_SUBMODULE_SECTION, name, ConfigConstants.CONFIG_KEY_PATH, path);
			modulesConfig.SetString(ConfigConstants.CONFIG_SUBMODULE_SECTION, name, ConfigConstants.CONFIG_KEY_URL, uri);
			modulesConfig.Save();
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		catch (ConfigInvalidException e) {
			throw new JGitInternalException(e.Message, e);
		}
		AddCommand add = new AddCommand(repo);
		// Add .gitmodules file to parent repository's index
		add.AddFilepattern(Constants.DOT_GIT_MODULES);
		// Add submodule directory to parent repository's index
		add.AddFilepattern(path);
		try {
			add.Call();
		}
		catch (NoFilepatternException e) {
			throw new JGitInternalException(e.Message, e);
		}
		return subRepo;
	}
}
