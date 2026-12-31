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
using FileBasedConfig = NGit.Storage.File.FileBasedConfig;
using FileRepository = NGit.Internal.Storage.File.FileRepository;
using FileRepositoryBuilder = NGit.Storage.File.FileRepositoryBuilder;
using IO = NGit.Util.IO;
using InvalidRefNameException = NGit.Api.Errors.InvalidRefNameException;
using JGitText = NGit.Internal.JGitText;
using RawParseUtils = NGit.Util.RawParseUtils;
using RepositoryNotFoundException = NGit.Errors.RepositoryNotFoundException;
using StringUtils = NGit.Util.StringUtils;
using SystemReader = NGit.Util.SystemReader;

/// <summary>Base builder to customize repository construction.</summary>
/// <seealso cref="RepositoryBuilder"/>
/// <seealso cref="FileRepositoryBuilder"/>
/// <remarks>
/// Repository implementations may subclass this builder in order to add custom
/// repository detection methods.
/// </remarks>
public class BaseRepositoryBuilder {
	private static bool IsSymRef(byte[] @ref) {
		if (@ref.Length < 9) {
			return false;
		}
		return @ref[0] == 'g' && @ref[1] == 'i' && @ref[2] == 't' && @ref[3] == 'd' && @ref[4] == 'i' && @ref[5] == 'r' && @ref[6] == ':' && @ref[7] == ' ';
	}

	/// <summary>Read symbolic reference file</summary>
	/// <param name="workTree">the work tree path</param>
	/// <param name="dotGit">the .git file</param>
	/// <param name="fs">th FS util</param>
	/// <returns>the file read from symbolic reference file</returns>
	/// <exception cref="System.IO.IOException">the dotGit file is invalid reference</exception>
	internal static File GetSymRef(File workTree, File dotGit, global::NGit.Util.FS fs) {
		byte[] content = IO.ReadFully(dotGit);
		if (!IsSymRef(content)) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().invalidGitdirRef, dotGit.GetAbsolutePath()));
		}
		int pathStart = 8;
		int lineEnd = RawParseUtils.NextLF(content, pathStart);
		while (content[lineEnd - 1] == '\n' || (content[lineEnd - 1] == '\r' && SystemReader.GetInstance().IsWindows)) {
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

	private global::NGit.Util.FS fs;

	private File gitDir;

	private File gitCommonDir;

	private File objectDirectory;

	private List<File> alternateObjectDirectories;

	private File indexFile;

	private File workTree;

	private string initialBranch = Constants.MASTER;

	/// <summary>Directories limiting the search for a Git repository.</summary>
	private List<File> ceilingDirectories;

	/// <summary>True only if the caller wants to force bare behavior.</summary>
	private bool bare;

	/// <summary>Ref storage format for a repository being created, e.g. reftable.</summary>
	private string refStorageFormat;

	/// <summary>True if the caller requires the repository to exist.</summary>
	private bool mustExist;

	/// <summary>Configuration file of target repository, lazily loaded if required.</summary>
	private global::NGit.Config config;

	/// <summary>Set the file system abstraction needed by this repository.</summary>
	/// <param name="fs">the abstraction.</param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	public virtual BaseRepositoryBuilder SetFS(global::NGit.Util.FS fs) {
		this.fs = fs;
		return Self();
	}

	/// <summary>Get the file system abstraction, or null if not set.</summary>
	/// <value>the file system abstraction, or null if not set.</value>
	public virtual global::NGit.Util.FS FS => fs;

	/// <summary>Set the Git directory storing the repository metadata.</summary>
	/// <param name="gitDir"><c>GIT_DIR</c>, the repository meta directory.</param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	/// <remarks>
	/// The meta directory stores the objects, references, and meta files like
	/// <c>MERGE_HEAD</c>, or the index file. If <c>null</c> the path is
	/// assumed to be <c>workTree/.git</c>.
	/// </remarks>
	public virtual BaseRepositoryBuilder SetGitDir(File gitDir) {
		this.gitDir = gitDir;
		this.config = null;
		return Self();
	}

	/// <summary>Get the meta data directory; null if not set.</summary>
	/// <value>the meta data directory; null if not set.</value>
	public virtual File GitDir => gitDir;

	/// <summary>Set common dir.</summary>
	/// <param name="gitCommonDir"><c>GIT_COMMON_DIR</c>, the common repository meta directory.</param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	public virtual BaseRepositoryBuilder SetGitCommonDir(File gitCommonDir) {
		this.gitCommonDir = gitCommonDir;
		this.config = null;
		return Self();
	}

	/// <summary>Get common dir.</summary>
	/// <value>common dir; null if not set.</value>
	public virtual File GitCommonDir => gitCommonDir;

	/// <summary>Set the directory storing the repository's objects.</summary>
	/// <param name="objectDirectory">
	/// <c>GIT_OBJECT_DIRECTORY</c>, the directory where the
	///            repository's object files are stored.
	/// </param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	public virtual BaseRepositoryBuilder SetObjectDirectory(File objectDirectory) {
		this.objectDirectory = objectDirectory;
		return Self();
	}

	/// <summary>Get the object directory; null if not set.</summary>
	/// <value>the object directory; null if not set.</value>
	public virtual File ObjectDirectory => objectDirectory;

	/// <summary>Add an alternate object directory to the search list.</summary>
	/// <param name="other">another objects directory to search after the standard one.</param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	/// <remarks>
	/// This setting handles one alternate directory at a time, and is provided
	/// to support <c>GIT_ALTERNATE_OBJECT_DIRECTORIES</c>.
	/// </remarks>
	public virtual BaseRepositoryBuilder AddAlternateObjectDirectory(File other) {
		if (other != null) {
			if (alternateObjectDirectories == null) {
				alternateObjectDirectories = new ArrayList<File>();
			}
			alternateObjectDirectories.Add(other);
		}
		return Self();
	}

	/// <summary>Add alternate object directories to the search list.</summary>
	/// <param name="inList">
	/// other object directories to search after the standard one. The
	///            collection's contents is copied to an internal list.
	/// </param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	/// <remarks>
	/// This setting handles several alternate directories at once, and is
	/// provided to support <c>GIT_ALTERNATE_OBJECT_DIRECTORIES</c>.
	/// </remarks>
	public virtual BaseRepositoryBuilder AddAlternateObjectDirectories(Collection<File> inList) {
		if (inList != null) {
			foreach (File path in inList) {
				AddAlternateObjectDirectory(path);
			}
		}
		return Self();
	}

	/// <summary>Add alternate object directories to the search list.</summary>
	/// <param name="inList">
	/// other object directories to search after the standard one. The
	///            array's contents is copied to an internal list.
	/// </param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	/// <remarks>
	/// This setting handles several alternate directories at once, and is
	/// provided to support <c>GIT_ALTERNATE_OBJECT_DIRECTORIES</c>.
	/// </remarks>
	public virtual BaseRepositoryBuilder AddAlternateObjectDirectories(File[] inList) {
		if (inList != null) {
			foreach (File path in inList) {
				AddAlternateObjectDirectory(path);
			}
		}
		return Self();
	}

	/// <summary>Get ordered array of alternate directories; null if non were set.</summary>
	/// <value>ordered array of alternate directories; null if non were set.</value>
	public virtual File[] AlternateObjectDirectories {
		get {
			List<File> alts = alternateObjectDirectories;
			if (alts == null) {
				return null;
			}
			return alts.ToArray<File>(new File[0]);
		}
	}

	/// <summary>Force the repository to be treated as bare (have no working directory).</summary>
	/// <returns><c>this</c> (for chaining calls).</returns>
	/// <remarks>
	/// If bare the working directory aspects of the repository won't be
	/// configured, and will not be accessible.
	/// </remarks>
	public virtual BaseRepositoryBuilder SetBare() {
		SetIndexFile(null);
		SetWorkTree(null);
		bare = true;
		return Self();
	}

	/// <summary>Whether this repository was forced bare by <see cref="BaseRepositoryBuilder.SetBare"/>.</summary>
	/// <value>true if this repository was forced bare by <see cref="BaseRepositoryBuilder.SetBare"/>.</value>
	public virtual bool IsBare => bare;

	/// <summary>Require the repository to exist before it can be opened.</summary>
	/// <param name="mustExist">
	/// true if it must exist; false if it can be missing and created
	///            after being built.
	/// </param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	public virtual BaseRepositoryBuilder SetMustExist(bool mustExist) {
		this.mustExist = mustExist;
		return Self();
	}

	/// <summary>Whether the repository must exist before being opened.</summary>
	/// <value>true if the repository must exist before being opened.</value>
	public virtual bool IsMustExist => mustExist;

	/// <summary>Set the top level directory of the working files.</summary>
	/// <param name="workTree"><c>GIT_WORK_TREE</c>, the working directory of the checkout.</param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	public virtual BaseRepositoryBuilder SetWorkTree(File workTree) {
		this.workTree = workTree;
		return Self();
	}

	/// <summary>Get the work tree directory, or null if not set.</summary>
	/// <value>the work tree directory, or null if not set.</value>
	public virtual File WorkTree => workTree;

	/// <summary>Set the local index file that is caching checked out file status.</summary>
	/// <param name="indexFile"><c>GIT_INDEX_FILE</c>, the index file location.</param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	/// <remarks>
	/// The location of the index file tracking the status information for each
	/// checked out file in <c>workTree</c>. This may be null to assume the
	/// default <c>gitDiir/index</c>.
	/// </remarks>
	public virtual BaseRepositoryBuilder SetIndexFile(File indexFile) {
		this.indexFile = indexFile;
		return Self();
	}

	/// <summary>Get the index file location, or null if not set.</summary>
	/// <value>the index file location, or null if not set.</value>
	public virtual File IndexFile => indexFile;

	/// <summary>
	/// Set the initial branch of the new repository. If not specified
	/// (<c>null</c> or empty), fall back to the default name (currently
	/// master).
	/// </summary>
	/// <param name="branch">
	/// initial branch name of the new repository. If <c>null</c> or
	///            empty the configured default branch will be used.
	/// </param>
	/// <returns><c>this</c></returns>
	/// <exception cref="InvalidRefNameException">if the branch name is not valid</exception>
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

	/// <summary>Get the initial branch of the new repository.</summary>
	/// <value>the initial branch of the new repository.</value>
	public virtual string InitialBranch => initialBranch;

	/// <summary>Set the ref storage format for a repository being created.</summary>
	/// <param name="format">
	/// <c>files</c>, <c>reftable</c>, or <c>null</c> to use the
	///            default or inherited format.
	/// </param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	/// <remarks>
	/// An explicit format takes precedence over any configured default when
	/// creating a repository. When opening an existing repository, an explicit
	/// format must match its stored format. This setting never converts it.
	/// </remarks>
	public virtual BaseRepositoryBuilder SetRefStorageFormat(string format) {
		this.refStorageFormat = format;
		return Self();
	}

	/// <summary>Set the ref storage format for a repository being created.</summary>
	/// <param name="format">
	/// the ref storage format, or <c>null</c> to use the default or
	///            inherited format.
	/// </param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	/// <remarks>Type-safe variant of <see cref="BaseRepositoryBuilder.SetRefStorageFormat"/>.</remarks>
	public virtual BaseRepositoryBuilder SetRefStorageFormat(global::NGit.RefStorageFormat format) {
		return SetRefStorageFormat(format != null ? format.ToConfigValue() : null);
	}

	/// <summary>Get the ref storage format requested for a repository being created.</summary>
	/// <value>the requested ref storage format, or <c>null</c> if none.</value>
	public virtual string RefStorageFormat => refStorageFormat;

	/// <summary>Read standard Git environment variables and configure from those.</summary>
	/// <returns><c>this</c> (for chaining calls).</returns>
	/// <remarks>
	/// This method tries to read the standard Git environment variables, such as
	/// <c>GIT_DIR</c>, <c>GIT_COMMON_DIR</c>, <c>GIT_WORK_TREE</c> etc. to
	/// configure this builder instance. If an environment variable is set, it
	/// overrides the value already set in this builder.
	/// </remarks>
	public virtual BaseRepositoryBuilder ReadEnvironment() {
		return ReadEnvironment(SystemReader.GetInstance());
	}

	/// <summary>Read standard Git environment variables and configure from those.</summary>
	/// <param name="sr">the SystemReader abstraction to access the environment.</param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	/// <remarks>
	/// This method tries to read the standard Git environment variables, such as
	/// <c>GIT_DIR</c>, <c>GIT_COMMON_DIR</c>, <c>GIT_WORK_TREE</c> etc. to
	/// configure this builder instance. If a property is already set in the
	/// builder, the environment variable is not used.
	/// </remarks>
	public virtual BaseRepositoryBuilder ReadEnvironment(SystemReader sr) {
		if (GitDir == null) {
			string val = sr.Getenv(Constants.GIT_DIR_KEY);
			if (val != null) {
				SetGitDir(new File(val));
			}
		}
		if (GitCommonDir == null) {
			string val = sr.Getenv(Constants.GIT_COMMON_DIR_KEY);
			if (val != null) {
				SetGitCommonDir(new File(val));
			}
		}
		if (ObjectDirectory == null) {
			string val = sr.Getenv(Constants.GIT_OBJECT_DIRECTORY_KEY);
			if (val != null) {
				SetObjectDirectory(new File(val));
			}
		}
		if (AlternateObjectDirectories == null) {
			string val = sr.Getenv(Constants.GIT_ALTERNATE_OBJECT_DIRECTORIES_KEY);
			if (val != null) {
				foreach (string path in val.SplitRegex(File.pathSeparator, -1)) {
					AddAlternateObjectDirectory(new File(path));
				}
			}
		}
		if (WorkTree == null) {
			string val = sr.Getenv(Constants.GIT_WORK_TREE_KEY);
			if (val != null) {
				SetWorkTree(new File(val));
			}
		}
		if (IndexFile == null) {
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

	/// <summary>Add a ceiling directory to the search limit list.</summary>
	/// <param name="root">a path to stop searching at; its parent will not be searched.</param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	/// <remarks>
	/// This setting handles one ceiling directory at a time, and is provided to
	/// support <c>GIT_CEILING_DIRECTORIES</c>.
	/// </remarks>
	public virtual BaseRepositoryBuilder AddCeilingDirectory(File root) {
		if (root != null) {
			if (ceilingDirectories == null) {
				ceilingDirectories = new ArrayList<File>();
			}
			ceilingDirectories.Add(root);
		}
		return Self();
	}

	/// <summary>Add ceiling directories to the search list.</summary>
	/// <param name="inList">
	/// directory paths to stop searching at. The collection's
	///            contents is copied to an internal list.
	/// </param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	/// <remarks>
	/// This setting handles several ceiling directories at once, and is provided
	/// to support <c>GIT_CEILING_DIRECTORIES</c>.
	/// </remarks>
	public virtual BaseRepositoryBuilder AddCeilingDirectories(Collection<File> inList) {
		if (inList != null) {
			foreach (File path in inList) {
				AddCeilingDirectory(path);
			}
		}
		return Self();
	}

	/// <summary>Add ceiling directories to the search list.</summary>
	/// <param name="inList">
	/// directory paths to stop searching at. The array's contents is
	///            copied to an internal list.
	/// </param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	/// <remarks>
	/// This setting handles several ceiling directories at once, and is provided
	/// to support <c>GIT_CEILING_DIRECTORIES</c>.
	/// </remarks>
	public virtual BaseRepositoryBuilder AddCeilingDirectories(File[] inList) {
		if (inList != null) {
			foreach (File path in inList) {
				AddCeilingDirectory(path);
			}
		}
		return Self();
	}

	/// <summary>Configure <c>GIT_DIR</c> by searching up the file system.</summary>
	/// <returns><c>this</c> (for chaining calls).</returns>
	/// <remarks>
	/// <para>
	/// Starts from the current working directory of the JVM and scans up through
	/// the directory tree until a Git repository is found. Success can be
	/// determined by checking for <c>getGitDir() != null</c>.
	/// </para><para>
	/// The search can be limited to specific spaces of the local filesystem by
	/// <see cref="BaseRepositoryBuilder.AddCeilingDirectory"/>, or inheriting the list through a
	/// prior call to <see cref="BaseRepositoryBuilder.ReadEnvironment"/>.</para>
	/// </remarks>
	public virtual BaseRepositoryBuilder FindGitDir() {
		if (GitDir == null) {
			FindGitDir((new File("")).GetAbsoluteFile());
		}
		//$NON-NLS-1$
		return Self();
	}

	/// <summary>Configure <c>GIT_DIR</c> by searching up the file system.</summary>
	/// <param name="current">directory to begin searching in.</param>
	/// <returns><c>this</c> (for chaining calls).</returns>
	/// <remarks>
	/// <para>
	/// Starts from the supplied directory path and scans up through the parent
	/// directory tree until a Git repository is found. Success can be determined
	/// by checking for <c>getGitDir() != null</c>.
	/// </para><para>
	/// The search can be limited to specific spaces of the local filesystem by
	/// <see cref="BaseRepositoryBuilder.AddCeilingDirectory"/>, or inheriting the list through a
	/// prior call to <see cref="BaseRepositoryBuilder.ReadEnvironment"/>.</para>
	/// </remarks>
	public virtual BaseRepositoryBuilder FindGitDir(File current) {
		if (GitDir == null) {
			global::NGit.Util.FS tryFS = SafeFS();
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

	/// <summary>Guess and populate all parameters not already defined.</summary>
	/// <returns><c>this</c></returns>
	/// <exception cref="System.ArgumentException">
	/// insufficient parameters were set, or some parameters are
	///             incompatible with one another.
	/// </exception>
	/// <exception cref="System.IO.IOException">
	/// the repository could not be accessed to configure the rest of
	///             the builder's parameters.
	/// </exception>
	/// <remarks>
	/// If an option was not set, the setup method will try to default the option
	/// based on other options. If insufficient information is available, an
	/// exception is thrown to the caller.
	/// </remarks>
	public virtual BaseRepositoryBuilder Setup() {
		RequireGitDirOrWorkTree();
		SetupGitDir();
		SetupCommonDir();
		SetupWorkTree();
		SetupInternals();
		return Self();
	}

	/// <summary>Create a repository matching the configuration in this builder.</summary>
	/// <returns>
	/// a repository matching this configuration. The caller is
	///         responsible to close the repository instance when it is no longer
	///         needed.
	/// </returns>
	/// <exception cref="System.ArgumentException">insufficient parameters were set.</exception>
	/// <exception cref="System.IO.IOException">
	/// the repository could not be accessed to configure the rest of
	///             the builder's parameters.
	/// </exception>
	/// <remarks>
	/// If an option was not set, the build method will try to default the option
	/// based on other options. If insufficient information is available, an
	/// exception is thrown to the caller.
	/// </remarks>
	public virtual Repository Build() {
		Repository repo = new FileRepository(Setup());
		if (IsMustExist && !repo.ObjectDatabase.Exists()) {
			throw new RepositoryNotFoundException(GitDir);
		}
		return repo;
	}

	/// <summary>Require either <c>gitDir</c> or <c>workTree</c> to be set.</summary>
	protected internal virtual void RequireGitDirOrWorkTree() {
		if (GitDir == null && WorkTree == null) {
			throw new System.ArgumentException(JGitText.Get().eitherGitDirOrWorkTreeRequired);
		}
	}

	/// <summary>Perform standard gitDir initialization.</summary>
	/// <exception cref="System.IO.IOException">the repository could not be accessed</exception>
	protected internal virtual void SetupGitDir() {
		// No gitDir? Try to assume its under the workTree or a ref to another
		// location
		if (GitDir == null && WorkTree != null) {
			File dotGit = new File(WorkTree, Constants.DOT_GIT);
			if (!dotGit.IsFile()) {
				SetGitDir(dotGit);
			}
			else {
				SetGitDir(GetSymRef(WorkTree, dotGit, SafeFS()));
			}
		}
	}

	/// <summary>Perform standard common dir initialization.</summary>
	/// <exception cref="System.IO.IOException">the repository could not be accessed</exception>
	protected internal virtual void SetupCommonDir() {
		// no gitCommonDir? Try to get it from gitDir
		if (GitCommonDir == null) {
			SetGitCommonDir(SafeFS().GetCommonDir(GitDir));
		}
	}

	/// <summary>Perform standard work-tree initialization.</summary>
	/// <exception cref="System.IO.IOException">the repository configuration could not be read.</exception>
	/// <remarks>
	/// This is a method typically invoked inside of <see cref="BaseRepositoryBuilder.Setup"/>, near the
	/// end after the repository has been identified and its configuration is
	/// available for inspection.
	/// </remarks>
	protected internal virtual void SetupWorkTree() {
		if (FS == null) {
			SetFS(global::NGit.Util.FS.DETECTED);
		}
		// If we aren't bare, we should have a work tree.
		//
		if (!IsBare && WorkTree == null) {
			SetWorkTree(GuessWorkTreeOrFail());
		}
		if (!IsBare) {
			// If after guessing we're still not bare, we must have
			// a metadata directory to hold the repository. Assume
			// its at the work tree.
			//
			if (GitDir == null) {
				SetGitDir(WorkTree.GetParentFile());
			}
			if (IndexFile == null) {
				SetIndexFile(new File(GitDir, "index"));
			}
			//$NON-NLS-1$
		}
	}

	/// <summary>Configure the internal implementation details of the repository.</summary>
	/// <exception cref="System.IO.IOException">the repository could not be accessed</exception>
	protected internal virtual void SetupInternals() {
		if (ObjectDirectory == null) {
			File commonDir = GitCommonDir;
			if (commonDir != null) {
				SetObjectDirectory(SafeFS().Resolve(commonDir, Constants.OBJECTS));
			}
		}
	}

	/// <summary>Get the cached repository configuration, loading if not yet available.</summary>
	/// <value>the configuration of the repository.</value>
	/// <exception cref="System.IO.IOException">the configuration is not available, or is badly formed.</exception>
	protected internal virtual global::NGit.Config Config {
		get {
			if (config == null) {
				config = LoadConfig();
			}
			return config;
		}
	}

	/// <summary>Parse and load the repository specific configuration.</summary>
	/// <returns>the repository's configuration.</returns>
	/// <exception cref="System.IO.IOException">the configuration is not available.</exception>
	/// <remarks>
	/// The default implementation reads <c>gitDir/config</c>, or returns an
	/// empty configuration if gitDir was not set.
	/// </remarks>
	protected internal virtual global::NGit.Config LoadConfig() {
		File commonDir = GitCommonDir;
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
		return new global::NGit.Config();
	}

	private File GuessWorkTreeOrFail() {
		global::NGit.Config cfg = Config;
		// If set, core.worktree wins.
		//
		string path = cfg.GetString(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_WORKTREE);
		if (path != null) {
			return SafeFS().Resolve(GitDir, path).GetCanonicalFile();
		}
		/*
		 * We are in worktree's $GIT_DIR folder
		 * ".git/worktrees/&lt;worktree-name&gt;" and want to get the working
		 * tree (checkout) path; so here we have an opposite link in file
		 * "gitdir" showing to the ".git" file located in the working tree read
		 * it and convert it to absolute path if it's relative
		 */
		File gitDirFile = new File(GitDir, Constants.GITDIR_FILE);
		if (gitDirFile.IsFile()) {
			string workDirPath = (Strings.New(IO.ReadFully(gitDirFile))).TrimAscii();
			File workTreeDotGitFile = new File(workDirPath);
			if (!workTreeDotGitFile.IsAbsolute()) {
				workTreeDotGitFile = (new File(GitDir, workDirPath)).GetCanonicalFile();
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
			return GitDir.GetParentFile();
		}
		if (GitDir.GetName().Equals(Constants.DOT_GIT)) {
			// No value for the "bare" flag, but gitDir is named ".git",
			// use the parent of the directory
			//
			return GitDir.GetParentFile();
		}
		// We have to assume we are bare.
		//
		SetBare();
		return null;
	}

	/// <summary>Get the configured FS, or <see cref="global::NGit.Util.FS.DETECTED"/>.</summary>
	/// <returns>the configured FS, or <see cref="global::NGit.Util.FS.DETECTED"/>.</returns>
	protected internal virtual global::NGit.Util.FS SafeFS() {
		return FS != null ? FS : global::NGit.Util.FS.DETECTED;
	}

	/// <summary>Get this object</summary>
	/// <returns><c>this</c></returns>
	protected internal BaseRepositoryBuilder Self() {
		return this;
	}
}
