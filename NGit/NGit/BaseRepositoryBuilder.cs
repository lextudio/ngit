/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using FS = NGit.Util.FS;
using FileBasedConfig = NGit.Storage.File.FileBasedConfig;
using FileRepository = NGit.Internal.Storage.File.FileRepository;
using IO = NGit.Util.IO;
using InvalidRefNameException = NGit.Api.Errors.InvalidRefNameException;
using JGitText = NGit.Internal.JGitText;
using RawParseUtils = NGit.Util.RawParseUtils;
using RepositoryNotFoundException = NGit.Errors.RepositoryNotFoundException;
using StringUtils = NGit.Util.StringUtils;
using SystemReader = NGit.Util.SystemReader;

/*
 * Base builder to customize repository construction.
 * <p>
 * Repository implementations may subclass this builder in order to add custom
 * repository detection methods.
 *
 * @param <B>
 *            type of the repository builder.
 * @param <R>
 *            type of the repository that is constructed.
 * @see RepositoryBuilder
 * @see FileRepositoryBuilder
 */
public class BaseRepositoryBuilder {
	private static bool IsSymRef(byte[] @ref) {
		if (@ref.Length < 9) {
			return false;
		}
		return @ref[0] == 'g' && @ref[1] == 'i' && @ref[2] == 't' && @ref[3] == 'd' && @ref[4] == 'i' && @ref[5] == 'r' && @ref[6] == ':' && @ref[7] == ' ';
	}

	/*
	 * Read symbolic reference file
	 *
	 * @param workTree
	 *            the work tree path
	 * @param dotGit
	 *            the .git file
	 * @param fs
	 *            th FS util
	 * @return the file read from symbolic reference file
	 * @throws java.io.IOException
	 *             the dotGit file is invalid reference
	 * @since 7.0
	 */
	internal static File GetSymRef(File workTree, File dotGit, FS fs) {
		byte[] content = IO.ReadFully(dotGit);
		if (!IsSymRef(content)) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().invalidGitdirRef, dotGit.GetAbsolutePath()));
		}
		int pathStart = 8;
		int lineEnd = RawParseUtils.NextLF(content, pathStart);
		while (content[lineEnd - 1] == '\n' || (content[lineEnd - 1] == '\r' && SystemReader.GetInstance().IsWindows())) {
			lineEnd--;
		}
		if (lineEnd == pathStart) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().invalidGitdirRef, dotGit.GetAbsolutePath()));
		}
		string gitdirPath = RawParseUtils.Decode(content, pathStart, lineEnd);
		File gitdirFile = fs.Resolve(workTree, gitdirPath);
		if (gitdirFile.IsAbsolute()) {
			return gitdirFile;
		}
		return (new File(workTree, gitdirPath)).GetCanonicalFile();
	}

	private FS fs;

	private File gitDir;

	private File gitCommonDir;

	private File objectDirectory;

	private List<File> alternateObjectDirectories;

	private File indexFile;

	private File workTree;

	private string initialBranch = Constants.MASTER;

	/* Directories limiting the search for a Git repository. */
	private List<File> ceilingDirectories;

	/* True only if the caller wants to force bare behavior. */
	private bool bare;

	/* Ref storage format for a repository being created, e.g. reftable. */
	private string refStorageFormat;

	/* True if the caller requires the repository to exist. */
	private bool mustExist;

	/* Configuration file of target repository, lazily loaded if required. */
	private Config config;

	/*
	 * Set the file system abstraction needed by this repository.
	 *
	 * @param fs
	 *            the abstraction.
	 * @return {@code this} (for chaining calls).
	 */
	public virtual BaseRepositoryBuilder SetFS(FS fs) {
		this.fs = fs;
		return Self();
	}

	/*
	 * Get the file system abstraction, or null if not set.
	 *
	 * @return the file system abstraction, or null if not set.
	 */
	public virtual FS GetFS() {
		return fs;
	}

	/*
	 * Set the Git directory storing the repository metadata.
	 * <p>
	 * The meta directory stores the objects, references, and meta files like
	 * {@code MERGE_HEAD}, or the index file. If {@code null} the path is
	 * assumed to be {@code workTree/.git}.
	 *
	 * @param gitDir
	 *            {@code GIT_DIR}, the repository meta directory.
	 * @return {@code this} (for chaining calls).
	 */
	public virtual BaseRepositoryBuilder SetGitDir(File gitDir) {
		this.gitDir = gitDir;
		this.config = null;
		return Self();
	}

	/*
	 * Get the meta data directory; null if not set.
	 *
	 * @return the meta data directory; null if not set.
	 */
	public virtual File GetGitDir() {
		return gitDir;
	}

	/*
	 * Set common dir.
	 *
	 * @param gitCommonDir
	 *            {@code GIT_COMMON_DIR}, the common repository meta directory.
	 * @return {@code this} (for chaining calls).
	 * @since 7.0
	 */
	public virtual BaseRepositoryBuilder SetGitCommonDir(File gitCommonDir) {
		this.gitCommonDir = gitCommonDir;
		this.config = null;
		return Self();
	}

	/*
	 * Get common dir.
	 *
	 * @return common dir; null if not set.
	 * @since 7.0
	 */
	public virtual File GetGitCommonDir() {
		return gitCommonDir;
	}

	/*
	 * Set the directory storing the repository's objects.
	 *
	 * @param objectDirectory
	 *            {@code GIT_OBJECT_DIRECTORY}, the directory where the
	 *            repository's object files are stored.
	 * @return {@code this} (for chaining calls).
	 */
	public virtual BaseRepositoryBuilder SetObjectDirectory(File objectDirectory) {
		this.objectDirectory = objectDirectory;
		return Self();
	}

	/*
	 * Get the object directory; null if not set.
	 *
	 * @return the object directory; null if not set.
	 */
	public virtual File GetObjectDirectory() {
		return objectDirectory;
	}

	/*
	 * Add an alternate object directory to the search list.
	 * <p>
	 * This setting handles one alternate directory at a time, and is provided
	 * to support {@code GIT_ALTERNATE_OBJECT_DIRECTORIES}.
	 *
	 * @param other
	 *            another objects directory to search after the standard one.
	 * @return {@code this} (for chaining calls).
	 */
	public virtual BaseRepositoryBuilder AddAlternateObjectDirectory(File other) {
		if (other != null) {
			if (alternateObjectDirectories == null) {
				alternateObjectDirectories = new ArrayList<File>();
			}
			alternateObjectDirectories.Add(other);
		}
		return Self();
	}

	/*
	 * Add alternate object directories to the search list.
	 * <p>
	 * This setting handles several alternate directories at once, and is
	 * provided to support {@code GIT_ALTERNATE_OBJECT_DIRECTORIES}.
	 *
	 * @param inList
	 *            other object directories to search after the standard one. The
	 *            collection's contents is copied to an internal list.
	 * @return {@code this} (for chaining calls).
	 */
	public virtual BaseRepositoryBuilder AddAlternateObjectDirectories(Collection<File> inList) {
		if (inList != null) {
			foreach (File path in inList) {
				AddAlternateObjectDirectory(path);
			}
		}
		return Self();
	}

	/*
	 * Add alternate object directories to the search list.
	 * <p>
	 * This setting handles several alternate directories at once, and is
	 * provided to support {@code GIT_ALTERNATE_OBJECT_DIRECTORIES}.
	 *
	 * @param inList
	 *            other object directories to search after the standard one. The
	 *            array's contents is copied to an internal list.
	 * @return {@code this} (for chaining calls).
	 */
	public virtual BaseRepositoryBuilder AddAlternateObjectDirectories(File[] inList) {
		if (inList != null) {
			foreach (File path in inList) {
				AddAlternateObjectDirectory(path);
			}
		}
		return Self();
	}

	/*
	 * Get ordered array of alternate directories; null if non were set.
	 *
	 * @return ordered array of alternate directories; null if non were set.
	 */
	public virtual File[] GetAlternateObjectDirectories() {
		List<File> alts = alternateObjectDirectories;
		if (alts == null) {
			return null;
		}
		return alts.ToArray<File>(new File[0]);
	}

	/*
	 * Force the repository to be treated as bare (have no working directory).
	 * <p>
	 * If bare the working directory aspects of the repository won't be
	 * configured, and will not be accessible.
	 *
	 * @return {@code this} (for chaining calls).
	 */
	public virtual BaseRepositoryBuilder SetBare() {
		SetIndexFile(null);
		SetWorkTree(null);
		bare = true;
		return Self();
	}

	/*
	 * Whether this repository was forced bare by {@link #setBare()}.
	 *
	 * @return true if this repository was forced bare by {@link #setBare()}.
	 */
	public virtual bool IsBare() {
		return bare;
	}

	/*
	 * Require the repository to exist before it can be opened.
	 *
	 * @param mustExist
	 *            true if it must exist; false if it can be missing and created
	 *            after being built.
	 * @return {@code this} (for chaining calls).
	 */
	public virtual BaseRepositoryBuilder SetMustExist(bool mustExist) {
		this.mustExist = mustExist;
		return Self();
	}

	/*
	 * Whether the repository must exist before being opened.
	 *
	 * @return true if the repository must exist before being opened.
	 */
	public virtual bool IsMustExist() {
		return mustExist;
	}

	/*
	 * Set the top level directory of the working files.
	 *
	 * @param workTree
	 *            {@code GIT_WORK_TREE}, the working directory of the checkout.
	 * @return {@code this} (for chaining calls).
	 */
	public virtual BaseRepositoryBuilder SetWorkTree(File workTree) {
		this.workTree = workTree;
		return Self();
	}

	/*
	 * Get the work tree directory, or null if not set.
	 *
	 * @return the work tree directory, or null if not set.
	 */
	public virtual File GetWorkTree() {
		return workTree;
	}

	/*
	 * Set the local index file that is caching checked out file status.
	 * <p>
	 * The location of the index file tracking the status information for each
	 * checked out file in {@code workTree}. This may be null to assume the
	 * default {@code gitDiir/index}.
	 *
	 * @param indexFile
	 *            {@code GIT_INDEX_FILE}, the index file location.
	 * @return {@code this} (for chaining calls).
	 */
	public virtual BaseRepositoryBuilder SetIndexFile(File indexFile) {
		this.indexFile = indexFile;
		return Self();
	}

	/*
	 * Get the index file location, or null if not set.
	 *
	 * @return the index file location, or null if not set.
	 */
	public virtual File GetIndexFile() {
		return indexFile;
	}

	/*
	 * Set the initial branch of the new repository. If not specified
	 * ({@code null} or empty), fall back to the default name (currently
	 * master).
	 *
	 * @param branch
	 *            initial branch name of the new repository. If {@code null} or
	 *            empty the configured default branch will be used.
	 * @return {@code this}
	 * @throws InvalidRefNameException
	 *             if the branch name is not valid
	 *
	 * @since 5.11
	 */
	public virtual BaseRepositoryBuilder SetInitialBranch(string branch) {
		if (StringUtils.IsEmptyOrNull(branch)) {
			this.initialBranch = Constants.MASTER;
		}
		else {
			if (!Repository.IsValidRefName(Constants.R_HEADS + branch)) {
				throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().branchNameInvalid, branch));
			}
			this.initialBranch = branch;
		}
		return Self();
	}

	/*
	 * Get the initial branch of the new repository.
	 *
	 * @return the initial branch of the new repository.
	 * @since 5.11
	 */
	public virtual string GetInitialBranch() {
		return initialBranch;
	}

	/*
	 * Set the ref storage format for a repository being created.
	 * <p>
	 * An explicit format takes precedence over any configured default when
	 * creating a repository. When opening an existing repository, an explicit
	 * format must match its stored format. This setting never converts it.
	 *
	 * @param format
	 *            {@code files}, {@code reftable}, or {@code null} to use the
	 *            default or inherited format.
	 * @return {@code this} (for chaining calls).
	 * @since 8.0
	 */
	public virtual BaseRepositoryBuilder SetRefStorageFormat(string format) {
		this.refStorageFormat = format;
		return Self();
	}

	/*
	 * Set the ref storage format for a repository being created.
	 * <p>
	 * Type-safe variant of {@link #setRefStorageFormat(String)}.
	 *
	 * @param format
	 *            the ref storage format, or {@code null} to use the default or
	 *            inherited format.
	 * @return {@code this} (for chaining calls).
	 * @since 8.0
	 */
	public virtual BaseRepositoryBuilder SetRefStorageFormat(RefStorageFormat format) {
		return SetRefStorageFormat(format != null ? format.ToConfigValue() : null);
	}

	/*
	 * Get the ref storage format requested for a repository being created.
	 *
	 * @return the requested ref storage format, or {@code null} if none.
	 * @since 8.0
	 */
	public virtual string GetRefStorageFormat() {
		return refStorageFormat;
	}

	/*
	 * Read standard Git environment variables and configure from those.
	 * <p>
	 * This method tries to read the standard Git environment variables, such as
	 * {@code GIT_DIR}, {@code GIT_COMMON_DIR}, {@code GIT_WORK_TREE} etc. to
	 * configure this builder instance. If an environment variable is set, it
	 * overrides the value already set in this builder.
	 *
	 * @return {@code this} (for chaining calls).
	 */
	public virtual BaseRepositoryBuilder ReadEnvironment() {
		return ReadEnvironment(SystemReader.GetInstance());
	}

	/*
	 * Read standard Git environment variables and configure from those.
	 * <p>
	 * This method tries to read the standard Git environment variables, such as
	 * {@code GIT_DIR}, {@code GIT_COMMON_DIR}, {@code GIT_WORK_TREE} etc. to
	 * configure this builder instance. If a property is already set in the
	 * builder, the environment variable is not used.
	 *
	 * @param sr
	 *            the SystemReader abstraction to access the environment.
	 * @return {@code this} (for chaining calls).
	 */
	public virtual BaseRepositoryBuilder ReadEnvironment(SystemReader sr) {
		if (GetGitDir() == null) {
			string val = sr.Getenv(Constants.GIT_DIR_KEY);
			if (val != null) {
				SetGitDir(new File(val));
			}
		}
		if (GetGitCommonDir() == null) {
			string val = sr.Getenv(Constants.GIT_COMMON_DIR_KEY);
			if (val != null) {
				SetGitCommonDir(new File(val));
			}
		}
		if (GetObjectDirectory() == null) {
			string val = sr.Getenv(Constants.GIT_OBJECT_DIRECTORY_KEY);
			if (val != null) {
				SetObjectDirectory(new File(val));
			}
		}
		if (GetAlternateObjectDirectories() == null) {
			string val = sr.Getenv(Constants.GIT_ALTERNATE_OBJECT_DIRECTORIES_KEY);
			if (val != null) {
				foreach (string path in val.SplitRegex(File.pathSeparator, -1)) {
					AddAlternateObjectDirectory(new File(path));
				}
			}
		}
		if (GetWorkTree() == null) {
			string val = sr.Getenv(Constants.GIT_WORK_TREE_KEY);
			if (val != null) {
				SetWorkTree(new File(val));
			}
		}
		if (GetIndexFile() == null) {
			string val = sr.Getenv(Constants.GIT_INDEX_FILE_KEY);
			if (val != null) {
				SetIndexFile(new File(val));
			}
		}
		if (ceilingDirectories == null) {
			string val = sr.Getenv(Constants.GIT_CEILING_DIRECTORIES_KEY);
			if (val != null) {
				foreach (string path in val.SplitRegex(File.pathSeparator, -1)) {
					AddCeilingDirectory(new File(path));
				}
			}
		}
		return Self();
	}

	/*
	 * Add a ceiling directory to the search limit list.
	 * <p>
	 * This setting handles one ceiling directory at a time, and is provided to
	 * support {@code GIT_CEILING_DIRECTORIES}.
	 *
	 * @param root
	 *            a path to stop searching at; its parent will not be searched.
	 * @return {@code this} (for chaining calls).
	 */
	public virtual BaseRepositoryBuilder AddCeilingDirectory(File root) {
		if (root != null) {
			if (ceilingDirectories == null) {
				ceilingDirectories = new ArrayList<File>();
			}
			ceilingDirectories.Add(root);
		}
		return Self();
	}

	/*
	 * Add ceiling directories to the search list.
	 * <p>
	 * This setting handles several ceiling directories at once, and is provided
	 * to support {@code GIT_CEILING_DIRECTORIES}.
	 *
	 * @param inList
	 *            directory paths to stop searching at. The collection's
	 *            contents is copied to an internal list.
	 * @return {@code this} (for chaining calls).
	 */
	public virtual BaseRepositoryBuilder AddCeilingDirectories(Collection<File> inList) {
		if (inList != null) {
			foreach (File path in inList) {
				AddCeilingDirectory(path);
			}
		}
		return Self();
	}

	/*
	 * Add ceiling directories to the search list.
	 * <p>
	 * This setting handles several ceiling directories at once, and is provided
	 * to support {@code GIT_CEILING_DIRECTORIES}.
	 *
	 * @param inList
	 *            directory paths to stop searching at. The array's contents is
	 *            copied to an internal list.
	 * @return {@code this} (for chaining calls).
	 */
	public virtual BaseRepositoryBuilder AddCeilingDirectories(File[] inList) {
		if (inList != null) {
			foreach (File path in inList) {
				AddCeilingDirectory(path);
			}
		}
		return Self();
	}

	/*
	 * Configure {@code GIT_DIR} by searching up the file system.
	 * <p>
	 * Starts from the current working directory of the JVM and scans up through
	 * the directory tree until a Git repository is found. Success can be
	 * determined by checking for {@code getGitDir() != null}.
	 * <p>
	 * The search can be limited to specific spaces of the local filesystem by
	 * {@link #addCeilingDirectory(File)}, or inheriting the list through a
	 * prior call to {@link #readEnvironment()}.
	 *
	 * @return {@code this} (for chaining calls).
	 */
	public virtual BaseRepositoryBuilder FindGitDir() {
		if (GetGitDir() == null) {
			FindGitDir((new File("")).GetAbsoluteFile());
		}
		//$NON-NLS-1$
		return Self();
	}

	/*
	 * Configure {@code GIT_DIR} by searching up the file system.
	 * <p>
	 * Starts from the supplied directory path and scans up through the parent
	 * directory tree until a Git repository is found. Success can be determined
	 * by checking for {@code getGitDir() != null}.
	 * <p>
	 * The search can be limited to specific spaces of the local filesystem by
	 * {@link #addCeilingDirectory(File)}, or inheriting the list through a
	 * prior call to {@link #readEnvironment()}.
	 *
	 * @param current
	 *            directory to begin searching in.
	 * @return {@code this} (for chaining calls).
	 */
	public virtual BaseRepositoryBuilder FindGitDir(File current) {
		if (GetGitDir() == null) {
			FS tryFS = SafeFS();
			while (current != null) {
				File dir = new File(current, Constants.DOT_GIT);
				if (RepositoryCache.FileKey.IsGitRepository(dir, tryFS)) {
					SetGitDir(dir);
					break;
				}
				else if (dir.IsFile()) {
					try {
						SetGitDir(GetSymRef(current, dir, tryFS));
						break;
					}
					catch (System.IO.IOException ignored) {
						// Continue searching if gitdir ref isn't found
					}
				}
				else if (RepositoryCache.FileKey.IsGitRepository(current, tryFS)) {
					SetGitDir(current);
					break;
				}
				current = current.GetParentFile();
				if (current != null && ceilingDirectories != null && ceilingDirectories.Contains(current)) {
					break;
				}
			}
		}
		return Self();
	}

	/*
	 * Guess and populate all parameters not already defined.
	 * <p>
	 * If an option was not set, the setup method will try to default the option
	 * based on other options. If insufficient information is available, an
	 * exception is thrown to the caller.
	 *
	 * @return {@code this}
	 * @throws java.lang.IllegalArgumentException
	 *             insufficient parameters were set, or some parameters are
	 *             incompatible with one another.
	 * @throws java.io.IOException
	 *             the repository could not be accessed to configure the rest of
	 *             the builder's parameters.
	 */
	public virtual BaseRepositoryBuilder Setup() {
		RequireGitDirOrWorkTree();
		SetupGitDir();
		SetupCommonDir();
		SetupWorkTree();
		SetupInternals();
		return Self();
	}

	/*
	 * Create a repository matching the configuration in this builder.
	 * <p>
	 * If an option was not set, the build method will try to default the option
	 * based on other options. If insufficient information is available, an
	 * exception is thrown to the caller.
	 *
	 * @return a repository matching this configuration. The caller is
	 *         responsible to close the repository instance when it is no longer
	 *         needed.
	 * @throws java.lang.IllegalArgumentException
	 *             insufficient parameters were set.
	 * @throws java.io.IOException
	 *             the repository could not be accessed to configure the rest of
	 *             the builder's parameters.
	 */
	public virtual Repository Build() {
		Repository repo = new FileRepository(Setup());
		if (IsMustExist() && !repo.GetObjectDatabase().Exists()) {
			throw new RepositoryNotFoundException(GetGitDir());
		}
		return repo;
	}

	/*
	 * Require either {@code gitDir} or {@code workTree} to be set.
	 */
	protected internal virtual void RequireGitDirOrWorkTree() {
		if (GetGitDir() == null && GetWorkTree() == null) {
			throw new System.ArgumentException(JGitText.Get().eitherGitDirOrWorkTreeRequired);
		}
	}

	/*
	 * Perform standard gitDir initialization.
	 *
	 * @throws java.io.IOException
	 *             the repository could not be accessed
	 */
	protected internal virtual void SetupGitDir() {
		// No gitDir? Try to assume its under the workTree or a ref to another
		// location
		if (GetGitDir() == null && GetWorkTree() != null) {
			File dotGit = new File(GetWorkTree(), Constants.DOT_GIT);
			if (!dotGit.IsFile()) {
				SetGitDir(dotGit);
			}
			else {
				SetGitDir(GetSymRef(GetWorkTree(), dotGit, SafeFS()));
			}
		}
	}

	/*
	 * Perform standard common dir initialization.
	 *
	 * @throws java.io.IOException
	 *             the repository could not be accessed
	 * @since 7.0
	 */
	protected internal virtual void SetupCommonDir() {
		// no gitCommonDir? Try to get it from gitDir
		if (GetGitCommonDir() == null) {
			SetGitCommonDir(SafeFS().GetCommonDir(GetGitDir()));
		}
	}

	/*
	 * Perform standard work-tree initialization.
	 * <p>
	 * This is a method typically invoked inside of {@link #setup()}, near the
	 * end after the repository has been identified and its configuration is
	 * available for inspection.
	 *
	 * @throws java.io.IOException
	 *             the repository configuration could not be read.
	 */
	protected internal virtual void SetupWorkTree() {
		if (GetFS() == null) {
			SetFS(FS.DETECTED);
		}
		// If we aren't bare, we should have a work tree.
		//
		if (!IsBare() && GetWorkTree() == null) {
			SetWorkTree(GuessWorkTreeOrFail());
		}
		if (!IsBare()) {
			// If after guessing we're still not bare, we must have
			// a metadata directory to hold the repository. Assume
			// its at the work tree.
			//
			if (GetGitDir() == null) {
				SetGitDir(GetWorkTree().GetParentFile());
			}
			if (GetIndexFile() == null) {
				SetIndexFile(new File(GetGitDir(), "index"));
			}
			//$NON-NLS-1$
		}
	}

	/*
	 * Configure the internal implementation details of the repository.
	 *
	 * @throws java.io.IOException
	 *             the repository could not be accessed
	 */
	protected internal virtual void SetupInternals() {
		if (GetObjectDirectory() == null) {
			File commonDir = GetGitCommonDir();
			if (commonDir != null) {
				SetObjectDirectory(SafeFS().Resolve(commonDir, Constants.OBJECTS));
			}
		}
	}

	/*
	 * Get the cached repository configuration, loading if not yet available.
	 *
	 * @return the configuration of the repository.
	 * @throws java.io.IOException
	 *             the configuration is not available, or is badly formed.
	 */
	protected internal virtual Config GetConfig() {
		if (config == null) {
			config = LoadConfig();
		}
		return config;
	}

	/*
	 * Parse and load the repository specific configuration.
	 * <p>
	 * The default implementation reads {@code gitDir/config}, or returns an
	 * empty configuration if gitDir was not set.
	 *
	 * @return the repository's configuration.
	 * @throws java.io.IOException
	 *             the configuration is not available.
	 */
	protected internal virtual Config LoadConfig() {
		File commonDir = GetGitCommonDir();
		if (commonDir != null) {
			// We only want the repository's configuration file, and not
			// the user file, as these parameters must be unique to this
			// repository and not inherited from other files.
			//
			File path = SafeFS().Resolve(commonDir, Constants.CONFIG);
			FileBasedConfig cfg = new FileBasedConfig(path, SafeFS());
			try {
				cfg.Load();
			}
			catch (ConfigInvalidException err) {
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().repositoryConfigFileInvalid, path.GetAbsolutePath(), err.Message));
			}
			return cfg;
		}
		return new Config();
	}

	private File GuessWorkTreeOrFail() {
		Config cfg = GetConfig();
		// If set, core.worktree wins.
		//
		string path = cfg.GetString(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_WORKTREE);
		if (path != null) {
			return SafeFS().Resolve(GetGitDir(), path).GetCanonicalFile();
		}
		/*
		 * We are in worktree's $GIT_DIR folder
		 * ".git/worktrees/&lt;worktree-name&gt;" and want to get the working
		 * tree (checkout) path; so here we have an opposite link in file
		 * "gitdir" showing to the ".git" file located in the working tree read
		 * it and convert it to absolute path if it's relative
		 */
		File gitDirFile = new File(GetGitDir(), Constants.GITDIR_FILE);
		if (gitDirFile.IsFile()) {
			string workDirPath = (Strings.New(IO.ReadFully(gitDirFile))).TrimAscii();
			File workTreeDotGitFile = new File(workDirPath);
			if (!workTreeDotGitFile.IsAbsolute()) {
				workTreeDotGitFile = (new File(GetGitDir(), workDirPath)).GetCanonicalFile();
			}
			if (workTreeDotGitFile != null) {
				return workTreeDotGitFile.GetParentFile();
			}
		}
		// If core.bare is set, honor its value. Assume workTree is
		// the parent directory of the repository.
		//
		if (cfg.GetString(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_BARE) != null) {
			if (cfg.GetBoolean(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_KEY_BARE, true)) {
				SetBare();
				return null;
			}
			return GetGitDir().GetParentFile();
		}
		if (GetGitDir().GetName().Equals(Constants.DOT_GIT)) {
			// No value for the "bare" flag, but gitDir is named ".git",
			// use the parent of the directory
			//
			return GetGitDir().GetParentFile();
		}
		// We have to assume we are bare.
		//
		SetBare();
		return null;
	}

	/*
	 * Get the configured FS, or {@link FS#DETECTED}.
	 *
	 * @return the configured FS, or {@link FS#DETECTED}.
	 */
	protected internal virtual FS SafeFS() {
		return GetFS() != null ? GetFS() : FS.DETECTED;
	}

	/*
	 * Get this object
	 *
	 * @return {@code this}
	 */
	protected internal BaseRepositoryBuilder Self() {
		return this;
	}
}
