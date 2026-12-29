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
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using Repository = NGit.Repository;
using RepositoryBuilder = NGit.RepositoryBuilder;
using RepositoryBuilderFactory = NGit.RepositoryBuilderFactory;
using StringUtils = NGit.Util.StringUtils;
using SystemReader = NGit.Util.SystemReader;

/*
 * Create an empty git repository or reinitalize an existing one
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-init.html"
 *      >Git documentation about init</a>
 */
public class InitCommand : Callable<Git> {
	private File directory;

	private File gitDir;

	private bool bare;

	private FS fs;

	private RepositoryBuilderFactory repositoryBuilderFactory;

	private string initialBranch;

	private bool relativePaths;

	/*
	 * {@inheritDoc}
	 * <p>
	 * Executes the {@code Init} command.
	 *
	 * @return a {@code Git} instance that owns the {@code Repository} that it
	 *         wraps.
	 */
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
				gitDir = builder.GetGitDir();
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
			else if (builder.GetGitDir() == null) {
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
			builder.SetInitialBranch(StringUtils.IsEmptyOrNull(initialBranch) ? SystemReader.GetInstance().GetUserConfig().GetString(ConfigConstants.CONFIG_INIT_SECTION, null, ConfigConstants.CONFIG_KEY_DEFAULT_BRANCH) : initialBranch);
			Repository repository = builder.Build();
			if (!repository.GetObjectDatabase().Exists()) {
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

	/*
	 * The optional directory associated with the init operation. If no
	 * directory is set, we'll use the current directory
	 *
	 * @param directory
	 *            the directory to init to
	 * @return this instance
	 * @throws java.lang.IllegalStateException
	 *             if the combination of directory, gitDir and bare is illegal.
	 *             E.g. if for a non-bare repository directory and gitDir point
	 *             to the same directory of if for a bare repository both
	 *             directory and gitDir are specified
	 */
	public virtual InitCommand SetDirectory(File directory) {
		ValidateDirs(directory, gitDir, bare);
		this.directory = directory;
		return this;
	}

	/*
	 * Set the repository meta directory (.git)
	 *
	 * @param gitDir
	 *            the repository meta directory
	 * @return this instance
	 * @throws java.lang.IllegalStateException
	 *             if the combination of directory, gitDir and bare is illegal.
	 *             E.g. if for a non-bare repository directory and gitDir point
	 *             to the same directory of if for a bare repository both
	 *             directory and gitDir are specified
	 * @since 3.6
	 */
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

	/*
	 * Set whether the repository is bare or not
	 *
	 * @param bare
	 *            whether the repository is bare or not
	 * @throws java.lang.IllegalStateException
	 *             if the combination of directory, gitDir and bare is illegal.
	 *             E.g. if for a non-bare repository directory and gitDir point
	 *             to the same directory of if for a bare repository both
	 *             directory and gitDir are specified
	 * @return this instance
	 */
	public virtual InitCommand SetBare(bool bare) {
		ValidateDirs(directory, gitDir, bare);
		this.bare = bare;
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
	public virtual InitCommand SetFs(FS fs) {
		this.fs = fs;
		return this;
	}

	/*
	 * Set the {@link RepositoryBuilderFactory} used to create the
	 * {@link BaseRepositoryBuilder} for the initialized repository.
	 *
	 * @param factory
	 *            the factory to use, or {@code null} to use the default
	 *            {@link RepositoryBuilder}
	 * @return {@code this} (for chaining calls).
	 * @since 8.1
	 */
	public virtual InitCommand SetRepositoryBuilderFactory(RepositoryBuilderFactory factory) {
		this.repositoryBuilderFactory = factory;
		return this;
	}

	/*
	 * Set the initial branch of the new repository. If not specified
	 * ({@code null} or empty), fall back to the default name (currently
	 * master).
	 *
	 * @param branch
	 *            initial branch name of the new repository
	 * @return {@code this}
	 * @throws InvalidRefNameException
	 *             if the branch name is not valid
	 *
	 * @since 5.11
	 */
	public virtual InitCommand SetInitialBranch(string branch) {
		this.initialBranch = branch;
		return this;
	}

	/*
	 * * Set whether the repository shall use relative paths for GIT_DIR and
	 * GIT_WORK_TREE
	 *
	 * @param relativePaths
	 *            if true, use relative paths for GIT_DIR and GIT_WORK_TREE
	 * @return {@code this}
	 * @since 7.2
	 */
	public virtual InitCommand SetRelativeDirs(bool relativePaths) {
		this.relativePaths = relativePaths;
		return this;
	}
}
