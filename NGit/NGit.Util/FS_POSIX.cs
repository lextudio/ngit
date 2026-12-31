/*
 * Copyright (C) 2010, 2024, Robin Rosenberg and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using CommandFailedException = NGit.Errors.CommandFailedException;
using ConfigConstants = NGit.ConfigConstants;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using JGitText = NGit.Internal.JGitText;
using Repository = NGit.Repository;
using StoredConfig = NGit.StoredConfig;

/// <summary>Base FS for POSIX based systems</summary>
public class FS_POSIX : FS {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(FS_POSIX));

	[Sharpen.JavaName("DEFAULT_GIT_LOCATION")] private const string DefaultGitLocation = "/usr/bin/git";

	//$NON-NLS-1$
	[Sharpen.JavaName("DEFAULT_UMASK")] private const int DefaultUmask = 18;

	private volatile int umask = -1;

	[Sharpen.JavaName("CAN_HARD_LINK")] private static readonly Map<FileStore, bool?> CanHardLink = new ConcurrentHashMap<FileStore, bool?>();

	private volatile FS_POSIX.AtomicFileCreation supportsAtomicFileCreation = FS_POSIX.AtomicFileCreation.Undefined;

	internal class AtomicFileCreation : Sharpen.Enum {
		[Sharpen.JavaName("SUPPORTED")] public static readonly AtomicFileCreation Supported = (AtomicFileCreation)new AtomicFileCreation().Init("SUPPORTED", 0);

		[Sharpen.JavaName("NOT_SUPPORTED")] public static readonly AtomicFileCreation NotSupported = (AtomicFileCreation)new AtomicFileCreation().Init("NOT_SUPPORTED", 1);

		[Sharpen.JavaName("UNDEFINED")] public static readonly AtomicFileCreation Undefined = (AtomicFileCreation)new AtomicFileCreation().Init("UNDEFINED", 2);

		private static readonly AtomicFileCreation[] values_ = { Supported, NotSupported, Undefined };

		public static AtomicFileCreation[] Values() {
			return (AtomicFileCreation[])values_.Clone();
		}

		public static AtomicFileCreation ValueOf(string name) {
			return (AtomicFileCreation)Sharpen.Enum.ValueOf(typeof(AtomicFileCreation), name);
		}
	}

	/// <summary>Default constructor.</summary>
	protected internal FS_POSIX() {
	}

	/// <summary>Constructor</summary>
	/// <param name="src">FS to copy some settings from</param>
	protected internal FS_POSIX(FS src) : base(src) {
		if (src is FS_POSIX) {
			umask = ((FS_POSIX)src).umask;
		}
	}

	/// <inheritdoc/>
	public override FS NewInstance() {
		return new FS_POSIX(this);
	}

	/// <summary>Set the umask, overriding any value observed from the shell.</summary>
	/// <param name="umask">mask to apply when creating files.</param>
	public virtual void SetUmask(int umask) {
		this.umask = umask;
	}

	private int Umask() {
		int u = umask;
		if (u == -1) {
			u = ReadUmask();
			umask = u;
		}
		return u;
	}

	/// <returns>mask returned from running <c>umask</c> command in shell.</returns>
	private static int ReadUmask() {
		try {
			Process p = Runtime.GetRuntime().Exec(new string[] { "sh", "-c", "umask" }, null, null);
			using (BufferedReader lineRead = new BufferedReader(new InputStreamReader(p.GetInputStream(), SystemReader.GetInstance().DefaultCharset)))
			{
				if (p.WaitFor() == 0) {
					string s = lineRead.ReadLine();
					if (s != null && s.Matches("0?\\d{3}")) {
						//$NON-NLS-1$
						return Integer.ParseInt(s, 8);
					}
				}
				return DefaultUmask;
			}
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			return DefaultUmask;
		}
	}

	/// <inheritdoc/>
	protected internal override File DiscoverGitExe() {
		string path = SystemReader.GetInstance().Getenv("PATH");
		//$NON-NLS-1$
		File gitExe = FS.SearchPath(path, "git");
		//$NON-NLS-1$
		if (SystemReader.GetInstance().IsMacOS) {
			if (gitExe == null || DefaultGitLocation.Equals(gitExe.GetPath())) {
				if (FS.SearchPath(path, "bash") != null) {
					//$NON-NLS-1$
					// On MacOSX, PATH is shorter when Eclipse is launched from the
					// Finder than from a terminal. Therefore try to launch bash as a
					// login shell and search using that.
					try {
						string w = FS.ReadPipe(UserHome(), new string[] { "bash", "--login", "-c", "which git" }, SystemReader.GetInstance().DefaultCharset.Name());
						if (!StringUtils.IsEmptyOrNull(w)) {
							gitExe = new File(w);
						}
					}
					catch (CommandFailedException e) {
						LOG.Warn(e.Message);
					}
				}
			}
			if (gitExe != null && DefaultGitLocation.Equals(gitExe.GetPath())) {
				// If we still have the default git exe, it's an XCode wrapper
				// that may prompt the user to install the XCode command line
				// tools if not already present. Avoid the prompt by returning
				// null if no XCode git is there.
				try {
					string w = FS.ReadPipe(UserHome(), new string[] { "xcode-select", "-p" }, SystemReader.GetInstance().DefaultCharset.Name());
					if (StringUtils.IsEmptyOrNull(w)) {
						gitExe = null;
					}
					else {
						File realGitExe = new File(new File(w), DefaultGitLocation.Substring(1));
						if (!realGitExe.Exists()) {
							gitExe = null;
						}
					}
				}
				catch (CommandFailedException e) {
					gitExe = null;
				}
			}
		}
		return gitExe;
	}

	/// <inheritdoc/>
	public override bool IsCaseSensitive => !SystemReader.GetInstance().IsMacOS;

	/// <inheritdoc/>
	public override bool SupportsExecute() {
		return true;
	}

	/// <inheritdoc/>
	public override bool CanExecute(File f) {
		if (!IsFile(f)) {
			return false;
		}
		try {
			Path path = FileUtils.ToPath(f);
			Set<PosixFilePermission> pset = Files.GetPosixFilePermissions(path);
			return pset.Contains(PosixFilePermission.OWNER_EXECUTE);
		}
		catch (System.IO.IOException ex) {
			return false;
		}
	}

	/// <inheritdoc/>
	public override bool SetExecute(File f, bool canExecute) {
		if (!IsFile(f)) {
			return false;
		}
		if (!canExecute) {
			return f.SetExecutable(false, false);
		}
		try {
			Path path = FileUtils.ToPath(f);
			Set<PosixFilePermission> pset = Files.GetPosixFilePermissions(path);
			// owner (user) is always allowed to execute.
			pset.Add(PosixFilePermission.OWNER_EXECUTE);
			int mask = Umask();
			Apply(pset, mask, PosixFilePermission.GROUP_EXECUTE, 1 << 3);
			Apply(pset, mask, PosixFilePermission.OTHERS_EXECUTE, 1);
			Files.SetPosixFilePermissions(path, pset);
			return true;
		}
		catch (System.IO.IOException e) {
			// The interface doesn't allow to throw IOException
			bool debug = Boolean.ParseBoolean(SystemReader.GetInstance().GetProperty("jgit.fs.debug"));
			//$NON-NLS-1$
			if (debug) {
				JavaSystem.err.Println(e);
			}
			return false;
		}
	}

	private static void Apply(Set<PosixFilePermission> set, int umask, PosixFilePermission perm, int test) {
		if ((umask & test) == 0) {
			// If bit is clear in umask, permission is allowed.
			set.Add(perm);
		}
		else {
			// If bit is set in umask, permission is denied.
			set.Remove(perm);
		}
	}

	/// <inheritdoc/>
	public override ProcessBuilder RunInShell(string cmd, string[] args) {
		global::Sharpen.List<string> argv = new ArrayList<string>(5 + args.Length);
		argv.Add("sh");
		//$NON-NLS-1$
		if (SystemReader.GetInstance().IsMacOS) {
			// Use a login shell to get the full normal $PATH
			argv.Add("-l");
			//$NON-NLS-1$
		}
		argv.Add("-c");
		//$NON-NLS-1$
		argv.Add(cmd + " \"$@\"");
		//$NON-NLS-1$
		argv.Add(cmd);
		argv.AddAll(Arrays.AsList<string>(args));
		ProcessBuilder proc = new ProcessBuilder();
		proc.Command(argv);
		return proc;
	}

	internal override string ShellQuote(string cmd) {
		return QuotedString.Bourne.Quote(cmd);
	}

	/// <inheritdoc/>
	public override ProcessResult RunHookIfPresent(Repository repository, string hookName, string[] args, OutputStream outRedirect, OutputStream errRedirect, string stdinArgs) {
		return InternalRunHookIfPresent(repository, hookName, args, outRedirect, errRedirect, stdinArgs);
	}

	/// <inheritdoc/>
	public override bool RetryFailedLockFileCommit() {
		return false;
	}

	/// <inheritdoc/>
	public override void SetHidden(File path, bool hidden) {
		// no action on POSIX
	}

	/// <inheritdoc/>
	public override FS.Attributes GetAttributes(File path) {
		return FileUtils.GetFileAttributesPosix(this, path);
	}

	/// <inheritdoc/>
	public override File Normalize(File file) {
		return FileUtils.Normalize(file);
	}

	/// <inheritdoc/>
	public override string Normalize(string name) {
		return FileUtils.Normalize(name);
	}

	/// <inheritdoc/>
	public override bool SupportsAtomicCreateNewFile() {
		if (supportsAtomicFileCreation == FS_POSIX.AtomicFileCreation.Undefined) {
			try {
				StoredConfig config = SystemReader.GetInstance().UserConfig;
				string value = config.GetString(ConfigConstants.ConfigCoreSection, null, ConfigConstants.ConfigKeySupportsatomicfilecreation);
				if (value != null) {
					supportsAtomicFileCreation = StringUtils.ToBoolean(value) ? FS_POSIX.AtomicFileCreation.Supported : FS_POSIX.AtomicFileCreation.NotSupported;
				}
				else {
					supportsAtomicFileCreation = FS_POSIX.AtomicFileCreation.Supported;
				}
			}
			catch (System.IO.IOException e) {
				LOG.Warn(JGitText.Get().assumeAtomicCreateNewFile, e);
				supportsAtomicFileCreation = FS_POSIX.AtomicFileCreation.Supported;
			}
			catch (ConfigInvalidException e) {
				LOG.Warn(JGitText.Get().assumeAtomicCreateNewFile, e);
				supportsAtomicFileCreation = FS_POSIX.AtomicFileCreation.Supported;
			}
		}
		return supportsAtomicFileCreation == FS_POSIX.AtomicFileCreation.Supported;
	}

	/// <summary>
	/// An implementation of the File#createNewFile() semantics which can create
	/// a unique file atomically also on NFS. If the config option
	/// <c>core.supportsAtomicCreateNewFile = true</c> (which is the default)
	/// then simply Files#createFile() is called.
	///
	/// But if <c>core.supportsAtomicCreateNewFile = false</c> then after
	/// successful creation of the lock file a hard link to that lock file is
	/// created and the attribute nlink of the lock file is checked to be 2. If
	/// multiple clients manage to create the same lock file nlink would be
	/// greater than 2 showing the error. The hard link needs to be retained
	/// until the corresponding file is no longer needed in order to prevent that
	/// another process can create the same file concurrently using another NFS
	/// client which might not yet see the file due to caching.
	/// </summary>
	/// <param name="file">the unique file to be created atomically</param>
	/// <returns>
	/// LockToken this lock token must be held until the file is no
	///         longer needed
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public override FS.LockToken CreateNewFileAtomic(File file) {
		Path path;
		try {
			path = file.ToPath();
			Files.CreateFile(path);
		}
		catch (FileAlreadyExistsException e) {
			return Token(false, null);
		}
		catch (InvalidPathException e) {
			return Token(false, null);
		}
		if (SupportsAtomicCreateNewFile()) {
			return Token(true, null);
		}
		Path link = null;
		FileStore store = null;
		try {
			store = Files.GetFileStore(path);
		}
		catch (System.Security.SecurityException e) {
			return Token(true, null);
		}
		try {
			bool? canLink = CanHardLink.ComputeIfAbsent(store, new FunctionLambda<FileStore, bool?>((s) => Boolean.TRUE));
			if (Boolean.FALSE.Equals(canLink)) {
				return Token(true, null);
			}
			link = Files.CreateLink(global::Sharpen.Paths.Get(UniqueLinkPath(file)), path);
			int? nlink = (int?)Files.GetAttribute(path, "unix:nlink");
			//$NON-NLS-1$
			if (nlink.IntValue() > 2) {
				LOG.Warn(MessageFormat.Format(JGitText.Get().failedAtomicFileCreation, path, nlink));
				return Token(false, link);
			}
			else if (nlink.IntValue() < 2) {
				CanHardLink.Put(store, Boolean.FALSE);
			}
			return Token(true, link);
		}
		catch (System.NotSupportedException e) {
			CanHardLink.Put(store, Boolean.FALSE);
			return Token(true, link);
		}
		catch (System.ArgumentException e) {
			CanHardLink.Put(store, Boolean.FALSE);
			return Token(true, link);
		}
		catch (FileSystemException e) {
			CanHardLink.Put(store, Boolean.FALSE);
			return Token(true, link);
		}
		catch (System.Security.SecurityException e) {
			CanHardLink.Put(store, Boolean.FALSE);
			return Token(true, link);
		}
	}

	private static FS.LockToken Token(bool created, Path p) {
		return ((p != null) && Files.Exists(p)) ? new FS.LockToken(created, Optional.Of<Path>(p)) : new FS.LockToken(created, Optional.Empty<Path>());
	}

	private static string UniqueLinkPath(File file) {
		UUID id = UUID.RandomUUID();
		return file.GetAbsolutePath() + "." + Long.ToHexString(id.GetMostSignificantBits()) + Long.ToHexString(id.GetLeastSignificantBits());
	}
}
