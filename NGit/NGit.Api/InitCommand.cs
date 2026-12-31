/*
 * Copyright (C) 2010, Chris Aniszczyk <caniszczyk@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using BaseRepositoryBuilder = NGit.BaseRepositoryBuilder;
using ConfigConstants = NGit.ConfigConstants;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using Constants = NGit.Constants;
using FS = NGit.Util.FS;
using FileRepository = NGit.Internal.Storage.File.FileRepository;
using InvalidRefNameException = NGit.Api.Errors.InvalidRefNameException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using Repository = NGit.Repository;
using RepositoryBuilder = NGit.RepositoryBuilder;
using RepositoryBuilderFactory = NGit.RepositoryBuilderFactory;
using StringUtils = NGit.Util.StringUtils;
using SystemReader = NGit.Util.SystemReader;

/// <summary>Create an empty git repository or reinitalize an existing one</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-init.html"/>
public class InitCommand : Callable<Git> {
	private File directory;

	private File gitDir;

	private bool bare;

	private FS fs;

	private RepositoryBuilderFactory repositoryBuilderFactory;

	private string initialBranch;

	private bool relativePaths;

	/// <summary>Executes the <c>Init</c> command.</summary>
	/// <returns>
	/// a <c>Git</c> instance that owns the <c>Repository</c> that it
	///         wraps.
	/// </returns>
	public virtual Git Call() {
		try {
			BaseRepositoryBuilder builder = repositoryBuilderFactory != null ? Objects.RequireNonNull<BaseRepositoryBuilder>(repositoryBuilderFactory.Get()) : new RepositoryBuilder();
			if (bare) {
				builder.SetBare();
			}
			if (fs != null) {
				builder.SetFS(fs);
			}
			builder.ReadEnvironment();
			if (gitDir != null) {
				builder.SetGitDir(gitDir);
			}
			else {
				gitDir = builder.GitDir;
			}
			if (directory != null) {
				if (bare) {
					builder.SetGitDir(directory);
				}
				else {
					builder.SetWorkTree(directory);
					if (gitDir == null) {
						builder.SetGitDir(new File(directory, Constants.DOT_GIT));
					}
				}
			}
			else if (builder.GitDir == null) {
				string dStr = SystemReader.GetInstance().GetProperty("user.dir");
				//$NON-NLS-1$
				if (dStr == null) {
					dStr = ".";
				}
				//$NON-NLS-1$
				File d = new File(dStr);
				if (!bare) {
					d = new File(d, Constants.DOT_GIT);
				}
				builder.SetGitDir(d);
			}
			else {
				// directory was not set but gitDir was set
				if (!bare) {
					string dStr = SystemReader.GetInstance().GetProperty("user.dir");
					//$NON-NLS-1$
					if (dStr == null) {
						dStr = ".";
					}
					//$NON-NLS-1$
					builder.SetWorkTree(new File(dStr));
				}
			}
			builder.SetInitialBranch(StringUtils.IsEmptyOrNull(initialBranch) ? SystemReader.GetInstance().UserConfig.GetString(ConfigConstants.CONFIG_INIT_SECTION, null, ConfigConstants.CONFIG_KEY_DEFAULT_BRANCH) : initialBranch);
			Repository repository = builder.Build();
			if (!repository.ObjectDatabase.Exists()) {
				if (repository is FileRepository) {
					((FileRepository)repository).Create(bare, relativePaths);
				}
				else {
					repository.Create(bare);
				}
			}
			return new Git(repository, true);
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		catch (ConfigInvalidException e) {
			throw new JGitInternalException(e.Message, e);
		}
	}

	/// <summary>
	/// The optional directory associated with the init operation. If no
	/// directory is set, we'll use the current directory
	/// </summary>
	/// <param name="directory">the directory to init to</param>
	/// <returns>this instance</returns>
	/// <exception cref="System.InvalidOperationException">
	/// if the combination of directory, gitDir and bare is illegal.
	///             E.g. if for a non-bare repository directory and gitDir point
	///             to the same directory of if for a bare repository both
	///             directory and gitDir are specified
	/// </exception>
	public virtual InitCommand SetDirectory(File directory) {
		ValidateDirs(directory, gitDir, bare);
		this.directory = directory;
		return this;
	}

	/// <summary>Set the repository meta directory (.git)</summary>
	/// <param name="gitDir">the repository meta directory</param>
	/// <returns>this instance</returns>
	/// <exception cref="System.InvalidOperationException">
	/// if the combination of directory, gitDir and bare is illegal.
	///             E.g. if for a non-bare repository directory and gitDir point
	///             to the same directory of if for a bare repository both
	///             directory and gitDir are specified
	/// </exception>
	public virtual InitCommand SetGitDir(File gitDir) {
		ValidateDirs(directory, gitDir, bare);
		this.gitDir = gitDir;
		return this;
	}

	private static void ValidateDirs(File directory, File gitDir, bool bare) {
		if (directory != null) {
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

	/// <summary>Set whether the repository is bare or not</summary>
	/// <param name="bare">whether the repository is bare or not</param>
	/// <exception cref="System.InvalidOperationException">
	/// if the combination of directory, gitDir and bare is illegal.
	///             E.g. if for a non-bare repository directory and gitDir point
	///             to the same directory of if for a bare repository both
	///             directory and gitDir are specified
	/// </exception>
	/// <returns>this instance</returns>
	public virtual InitCommand SetBare(bool bare) {
		ValidateDirs(directory, gitDir, bare);
		this.bare = bare;
		return this;
	}

	/// <summary>
	/// Set the file system abstraction to be used for repositories created by
	/// this command.
	/// </summary>
	/// <param name="fs">the abstraction.</param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	public virtual InitCommand SetFs(FS fs) {
		this.fs = fs;
		return this;
	}

	/// <summary>
	/// Set the <see cref="RepositoryBuilderFactory"/> used to create the
	/// <see cref="BaseRepositoryBuilder"/> for the initialized repository.
	/// </summary>
	/// <param name="factory">
	/// the factory to use, or <c>null</c> to use the default
	///            <see cref="RepositoryBuilder"/>
	/// </param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	public virtual InitCommand SetRepositoryBuilderFactory(RepositoryBuilderFactory factory) {
		this.repositoryBuilderFactory = factory;
		return this;
	}

	/// <summary>
	/// Set the initial branch of the new repository. If not specified
	/// (<c>null</c> or empty), fall back to the default name (currently
	/// master).
	/// </summary>
	/// <param name="branch">initial branch name of the new repository</param>
	/// <returns><c>this</c></returns>
	/// <exception cref="InvalidRefNameException">if the branch name is not valid</exception>
	public virtual InitCommand SetInitialBranch(string branch) {
		this.initialBranch = branch;
		return this;
	}

	/// <summary>
	/// * Set whether the repository shall use relative paths for GIT_DIR and
	/// GIT_WORK_TREE
	/// </summary>
	/// <param name="relativePaths">if true, use relative paths for GIT_DIR and GIT_WORK_TREE</param>
	/// <returns><c>this</c></returns>
	public virtual InitCommand SetRelativeDirs(bool relativePaths) {
		this.relativePaths = relativePaths;
		return this;
	}
}
