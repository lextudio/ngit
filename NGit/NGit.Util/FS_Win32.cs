/*
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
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
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;

/*
 * FS implementation for Windows
 *
 * @since 3.0
 */
public class FS_Win32 : FS {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(FS_Win32));

	/*
	 * Constructor
	 */
	public FS_Win32() {
	}

	/*
	 * Constructor
	 *
	 * @param src
	 *            instance whose attributes to copy
	 */
	protected internal FS_Win32(FS src) : base(src) {
	}

	public override FS NewInstance() {
		return new FS_Win32(this);
	}

	public override bool SupportsExecute() {
		return false;
	}

	public override bool CanExecute(File f) {
		return false;
	}

	public override bool SetExecute(File f, bool canExec) {
		return false;
	}

	public override bool IsCaseSensitive() {
		return false;
	}

	public override bool RetryFailedLockFileCommit() {
		return true;
	}

	internal sealed class SimpleFileVisitor_1 : SimpleFileVisitor<Path> {
		internal SimpleFileVisitor_1(FS_Win32 outer_, FS val_fs, bool val_checkExecutable, global::Sharpen.List<WorkingTreeIterator.Entry> val_result, FileTreeIterator.FileModeStrategy val_fileModeStrategy) {
			this.outer_ = outer_;
			this.val_fs = val_fs;
			this.val_checkExecutable = val_checkExecutable;
			this.val_result = val_result;
			this.val_fileModeStrategy = val_fileModeStrategy;
		}

		public override FileVisitResult VisitFile(Path file, BasicFileAttributes attrs) {
			File f = file.ToFile();
			FS.Attributes attributes = new FS.Attributes(val_fs, f, true, attrs.IsDirectory(), val_checkExecutable && f.CanExecute(), attrs.IsSymbolicLink(), attrs.IsRegularFile(), attrs.CreationTime().ToMillis(), attrs.LastModifiedTime().ToInstant(), attrs.Size());
			val_result.Add(new FileTreeIterator.FileEntry(f, val_fs, attributes, val_fileModeStrategy));
			return FileVisitResult.CONTINUE;
		}

		public override FileVisitResult VisitFileFailed(Path file, System.IO.IOException exc) {
			// Just ignore it
			return FileVisitResult.CONTINUE;
		}

		internal readonly FS val_fs;

		internal readonly bool val_checkExecutable;

		internal readonly global::Sharpen.List<WorkingTreeIterator.Entry> val_result;

		internal readonly FileTreeIterator.FileModeStrategy val_fileModeStrategy;

		internal readonly FS_Win32 outer_;
	}

	public override WorkingTreeIterator.Entry[] List(File directory, FileTreeIterator.FileModeStrategy fileModeStrategy) {
		if (!Files.IsDirectory(directory.ToPath(), LinkOption.NOFOLLOW_LINKS)) {
			return FS.NO_ENTRIES;
		}
		global::Sharpen.List<WorkingTreeIterator.Entry> result = new ArrayList<WorkingTreeIterator.Entry>();
		FS fs = this;
		bool checkExecutable = fs.SupportsExecute();
		try {
			Files.WalkFileTree(directory.ToPath(), EnumSet.NoneOf<FileVisitOption>(typeof(FileVisitOption)), 1, new SimpleFileVisitor_1(this, fs, checkExecutable, result, fileModeStrategy));
		}
		catch (System.IO.IOException e) {
			// Ignore
		}
		if (result.IsEmpty()) {
			return FS.NO_ENTRIES;
		}
		return result.ToArray<WorkingTreeIterator.Entry>(new WorkingTreeIterator.Entry[0]);
	}

	protected internal override File DiscoverGitExe() {
		string path = SystemReader.GetInstance().Getenv("PATH");
		//$NON-NLS-1$
		File gitExe = FS.SearchPath(path, "git.exe", "git.cmd");
		//$NON-NLS-1$ //$NON-NLS-2$
		if (gitExe == null) {
			if (FS.SearchPath(path, "bash.exe") != null) {
				//$NON-NLS-1$
				// This isn't likely to work, but its worth trying:
				// If bash is in $PATH, git should also be in $PATH.
				string w;
				try {
					w = FS.ReadPipe(UserHome(), new string[] { "bash", "--login", "-c", "which git" }, SystemReader.GetInstance().GetDefaultCharset().Name());
				}
				catch (CommandFailedException e) {
					LOG.Warn(e.Message);
					return null;
				}
				if (!StringUtils.IsEmptyOrNull(w)) {
					// The path may be in cygwin/msys notation so resolve it right away
					gitExe = Resolve(null, w);
				}
			}
		}
		return gitExe;
	}

	protected internal override File UserHomeImpl() {
		string home = SystemReader.GetInstance().Getenv("HOME");
		//$NON-NLS-1$
		if (home != null) {
			return Resolve(null, home);
		}
		string homeDrive = SystemReader.GetInstance().Getenv("HOMEDRIVE");
		//$NON-NLS-1$
		if (homeDrive != null) {
			string homePath = SystemReader.GetInstance().Getenv("HOMEPATH");
			//$NON-NLS-1$
			if (homePath != null) {
				return new File(homeDrive, homePath);
			}
		}
		string homeShare = SystemReader.GetInstance().Getenv("HOMESHARE");
		//$NON-NLS-1$
		if (homeShare != null) {
			return new File(homeShare);
		}
		return base.UserHomeImpl();
	}

	public override ProcessBuilder RunInShell(string cmd, string[] args) {
		global::Sharpen.List<string> argv = new ArrayList<string>(3 + args.Length);
		argv.Add("cmd.exe");
		//$NON-NLS-1$
		argv.Add("/c");
		//$NON-NLS-1$
		argv.Add(cmd);
		argv.AddAll(Arrays.AsList<string>(args));
		ProcessBuilder proc = new ProcessBuilder();
		proc.Command(argv);
		return proc;
	}

	public override FS.Attributes GetAttributes(File path) {
		return FileUtils.GetFileAttributesBasic(this, path);
	}
}
