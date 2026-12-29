/*
 * Copyright (C) 2008, Google Inc.
 * Copyright (C) 2007-2010, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2009, Tor Arne Vestbø <torarnv@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Treewalk;

using Sharpen;
using Constants = NGit.Constants;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using FS = NGit.Util.FS;
using FileMode = NGit.FileMode;
using ObjectReader = NGit.ObjectReader;
using Repository = NGit.Repository;

/*
 * Working directory iterator for standard Java IO.
 * <p>
 * This iterator uses the standard <code>java.io</code> package to read the
 * specified working directory as part of a
 * {@link org.eclipse.jgit.treewalk.TreeWalk}.
 */
public class FileTreeIterator : WorkingTreeIterator {
	/*
	 * the starting directory of this Iterator. All entries are located directly
	 * in this directory.
	 */
	protected internal readonly File directory;

	/*
	 * the file system abstraction which will be necessary to perform certain
	 * file system operations.
	 */
	protected internal readonly FS fs;

	/*
	 * the strategy used to compute the FileMode for a FileEntry. Can be used to
	 * control things such as whether to recurse into a directory or create a
	 * gitlink.
	 *
	 * @since 4.3
	 */
	protected internal readonly FileTreeIterator.FileModeStrategy fileModeStrategy;

	/*
	 * Create a new iterator to traverse the work tree and its children.
	 *
	 * @param repo
	 *            the repository whose working tree will be scanned.
	 */
	public FileTreeIterator(Repository repo) : this(repo, repo.GetConfig().Get<WorkingTreeOptions>(WorkingTreeOptions.KEY).IsDirNoGitLinks() ? FileTreeIterator.NoGitlinksStrategy.INSTANCE : FileTreeIterator.DefaultFileModeStrategy.INSTANCE) {
	}

	/*
	 * Create a new iterator to traverse the work tree and its children.
	 *
	 * @param repo
	 *            the repository whose working tree will be scanned.
	 * @param fileModeStrategy
	 *            the strategy to use to determine the FileMode for a FileEntry;
	 *            controls gitlinks etc.
	 * @since 4.3
	 */
	public FileTreeIterator(Repository repo, FileTreeIterator.FileModeStrategy fileModeStrategy) : this(repo.GetWorkTree(), repo.GetFS(), repo.GetConfig().Get<WorkingTreeOptions>(WorkingTreeOptions.KEY), fileModeStrategy) {
		InitRootIterator(repo);
	}

	/*
	 * Create a new iterator to traverse the given directory and its children.
	 *
	 * @param root
	 *            the starting directory. This directory should correspond to
	 *            the root of the repository.
	 * @param fs
	 *            the file system abstraction which will be necessary to perform
	 *            certain file system operations.
	 * @param options
	 *            working tree options to be used
	 */
	public FileTreeIterator(File root, FS fs, WorkingTreeOptions options) : this(root, fs, options, FileTreeIterator.DefaultFileModeStrategy.INSTANCE) {
	}

	/*
	 * Create a new iterator to traverse the given directory and its children.
	 *
	 * @param root
	 *            the starting directory. This directory should correspond to
	 *            the root of the repository.
	 * @param fs
	 *            the file system abstraction which will be necessary to perform
	 *            certain file system operations.
	 * @param options
	 *            working tree options to be used
	 * @param fileModeStrategy
	 *            the strategy to use to determine the FileMode for a FileEntry;
	 *            controls gitlinks etc.
	 * @since 4.3
	 */
	public FileTreeIterator(File root, FS fs, WorkingTreeOptions options, FileTreeIterator.FileModeStrategy fileModeStrategy) : base(options) {
		directory = root;
		this.fs = fs;
		this.fileModeStrategy = fileModeStrategy;
		Init(Entries());
	}

	/*
	 * Create a new iterator to traverse a subdirectory.
	 *
	 * @param p
	 *            the parent iterator we were created from.
	 * @param root
	 *            the subdirectory. This should be a directory contained within
	 *            the parent directory.
	 * @param fs
	 *            the file system abstraction which will be necessary to perform
	 *            certain file system operations.
	 * @since 4.3
	 */
	protected internal FileTreeIterator(FileTreeIterator p, File root, FS fs) : this(p, root, fs, p.fileModeStrategy) {
	}

	/*
	 * Create a new iterator to traverse a subdirectory, given the specified
	 * FileModeStrategy.
	 *
	 * @param p
	 *            the parent iterator we were created from.
	 * @param root
	 *            the subdirectory. This should be a directory contained within
	 *            the parent directory
	 * @param fs
	 *            the file system abstraction which will be necessary to perform
	 *            certain file system operations.
	 * @param fileModeStrategy
	 *            the strategy to use to determine the FileMode for a given
	 *            FileEntry.
	 * @since 4.3
	 */
	protected internal FileTreeIterator(WorkingTreeIterator p, File root, FS fs, FileTreeIterator.FileModeStrategy fileModeStrategy) : base(p) {
		directory = root;
		this.fs = fs;
		this.fileModeStrategy = fileModeStrategy;
		Init(Entries());
	}

	public override AbstractTreeIterator CreateSubtreeIterator(ObjectReader reader) {
		if (!WalksIgnoredDirectories() && IsEntryIgnored()) {
			DirCacheIterator iterator = GetDirCacheIterator();
			if (iterator == null) {
				return new EmptyTreeIterator(this);
			}
			// Only enter if we have an associated DirCacheIterator that is
			// at the same entry (which indicates there is some already
			// tracked file underneath this directory). Otherwise the
			// directory is indeed ignored and can be skipped entirely.
		}
		return EnterSubtree();
	}

	/*
	 * Create a new iterator for the current entry's subtree.
	 * <p>
	 * The parent reference of the iterator must be <code>this</code>, otherwise
	 * the caller would not be able to exit out of the subtree iterator
	 * correctly and return to continue walking <code>this</code>.
	 *
	 * @return a new iterator that walks over the current subtree.
	 * @since 5.0
	 */
	protected internal virtual AbstractTreeIterator EnterSubtree() {
		return new FileTreeIterator(this, ((FileTreeIterator.FileEntry)Current()).GetFile(), fs, fileModeStrategy);
	}

	private WorkingTreeIterator.Entry[] Entries() {
		return fs.List(directory, fileModeStrategy);
	}

	/*
	 * An interface representing the methods used to determine the FileMode for
	 * a FileEntry.
	 *
	 * @since 4.3
	 */
	public interface FileModeStrategy {
		/*
		 * Compute the FileMode for a given File, based on its attributes.
		 *
		 * @param f
		 *            the file to return a FileMode for
		 * @param attributes
		 *            the attributes of a file
		 * @return a FileMode indicating whether the file is a regular file, a
		 *         directory, a gitlink, etc.
		 */
		FileMode GetMode(File f, FS.Attributes attributes);
	}

	public sealed class FileModeStrategyLambda(System.Func<File, FS.Attributes, FileMode> body) : FileModeStrategy {
		public FileMode GetMode(File a0, FS.Attributes a1) {
			return body(a0, a1);
		}
	}

	/*
	 * A default implementation of a FileModeStrategy; defaults to treating
	 * nested .git directories as gitlinks, etc.
	 *
	 * @since 4.3
	 */
	public class DefaultFileModeStrategy : FileTreeIterator.FileModeStrategy {
		/*
		 * a singleton instance of the default FileModeStrategy
		 */
		public static readonly FileTreeIterator.DefaultFileModeStrategy INSTANCE = new FileTreeIterator.DefaultFileModeStrategy();

		public virtual FileMode GetMode(File f, FS.Attributes attributes) {
			if (attributes.IsSymbolicLink()) {
				return FileMode.SYMLINK;
			}
			else if (attributes.IsDirectory()) {
				if ((new File(f, Constants.DOT_GIT)).Exists()) {
					return FileMode.GITLINK;
				}
				return FileMode.TREE;
			}
			else if (attributes.IsExecutable()) {
				return FileMode.EXECUTABLE_FILE;
			}
			else {
				return FileMode.REGULAR_FILE;
			}
		}
	}

	/*
	 * A FileModeStrategy that implements native git's DIR_NO_GITLINKS
	 * behavior. This is the same as the default FileModeStrategy, except
	 * all directories will be treated as directories regardless of whether
	 * or not they contain a .git directory or file.
	 *
	 * @since 4.3
	 */
	public class NoGitlinksStrategy : FileTreeIterator.FileModeStrategy {
		/*
		 * a singleton instance of the default FileModeStrategy
		 */
		public static readonly FileTreeIterator.NoGitlinksStrategy INSTANCE = new FileTreeIterator.NoGitlinksStrategy();

		public virtual FileMode GetMode(File f, FS.Attributes attributes) {
			if (attributes.IsSymbolicLink()) {
				return FileMode.SYMLINK;
			}
			else if (attributes.IsDirectory()) {
				return FileMode.TREE;
			}
			else if (attributes.IsExecutable()) {
				return FileMode.EXECUTABLE_FILE;
			}
			else {
				return FileMode.REGULAR_FILE;
			}
		}
	}

	/*
	 * Wrapper for a standard Java IO file
	 */
	public class FileEntry : WorkingTreeIterator.Entry {
		internal readonly FileMode mode;

		internal FS.Attributes attributes;

		internal FS fs;

		/*
		 * Create a new file entry.
		 *
		 * @param f
		 *            file
		 * @param fs
		 *            file system
		 */
		public FileEntry(File f, FS fs) : this(f, fs, FileTreeIterator.DefaultFileModeStrategy.INSTANCE) {
		}

		/*
		 * Create a new file entry given the specified FileModeStrategy
		 *
		 * @param f
		 *            file
		 * @param fs
		 *            file system
		 * @param fileModeStrategy
		 *            the strategy to use when determining the FileMode of a
		 *            file; controls gitlinks etc.
		 *
		 * @since 4.3
		 */
		public FileEntry(File f, FS fs, FileTreeIterator.FileModeStrategy fileModeStrategy) {
			this.fs = fs;
			f = fs.Normalize(f);
			attributes = fs.GetAttributes(f);
			mode = fileModeStrategy.GetMode(f, attributes);
		}

		/*
		 * Create a new file entry given the specified FileModeStrategy
		 *
		 * @param f
		 *            file
		 * @param fs
		 *            file system
		 * @param attributes
		 *            of the file
		 * @param fileModeStrategy
		 *            the strategy to use when determining the FileMode of a
		 *            file; controls gitlinks etc.
		 *
		 * @since 5.0
		 */
		public FileEntry(File f, FS fs, FS.Attributes attributes, FileTreeIterator.FileModeStrategy fileModeStrategy) {
			this.fs = fs;
			this.attributes = attributes;
			f = fs.Normalize(f);
			mode = fileModeStrategy.GetMode(f, attributes);
		}

		public override FileMode GetMode() {
			return mode;
		}

		public override string GetName() {
			return attributes.GetName();
		}

		public override long GetLength() {
			return attributes.GetLength();
		}

		/*
		 * @since 5.1.9
		 */
		public override Instant GetLastModifiedInstant() {
			return attributes.GetLastModifiedInstant();
		}

		public override InputStream OpenInputStream() {
			if (attributes.IsSymbolicLink()) {
				return new ByteArrayInputStream(fs.ReadSymLink(GetFile()).GetBytes(StandardCharsets.UTF_8));
			}
			return new FileInputStream(GetFile());
		}

		/*
		 * Get the underlying file of this entry.
		 *
		 * @return the underlying file of this entry
		 */
		public virtual File GetFile() {
			return attributes.GetFile();
		}
	}

	/*
	 * <p>Getter for the field <code>directory</code>.</p>
	 *
	 * @return The root directory of this iterator
	 */
	public virtual File GetDirectory() {
		return directory;
	}

	/*
	 * Get the location of the working file.
	 *
	 * @return The location of the working file. This is the same as {@code new
	 *         File(getDirectory(), getEntryPath())} but may be faster by
	 *         reusing an internal File instance.
	 */
	public virtual File GetEntryFile() {
		return ((FileTreeIterator.FileEntry)Current()).GetFile();
	}

	protected internal override byte[] IdSubmodule(WorkingTreeIterator.Entry e) {
		return IdSubmodule(GetDirectory(), e);
	}

	protected internal override string ReadSymlinkTarget(WorkingTreeIterator.Entry entry) {
		return fs.ReadSymLink(GetEntryFile());
	}
}
