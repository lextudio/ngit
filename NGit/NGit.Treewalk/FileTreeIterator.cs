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
using FS = NGit.Util.FS;
using FileMode = NGit.FileMode;
using ObjectReader = NGit.ObjectReader;

/// <summary>Working directory iterator for standard Java IO.</summary>
/// <remarks>
/// This iterator uses the standard <c>java.io</c> package to read the
/// specified working directory as part of a
/// <see cref="TreeWalk"/>.
/// </remarks>
public class FileTreeIterator : WorkingTreeIterator {
	/// <summary>
	/// the starting directory of this Iterator. All entries are located directly
	/// in this directory.
	/// </summary>
	protected internal readonly File directory;

	/// <summary>
	/// the file system abstraction which will be necessary to perform certain
	/// file system operations.
	/// </summary>
	protected internal readonly FS fs;

	/// <summary>
	/// the strategy used to compute the FileMode for a FileEntry. Can be used to
	/// control things such as whether to recurse into a directory or create a
	/// gitlink.
	/// </summary>
	protected internal readonly FileTreeIterator.IFileModeStrategy fileModeStrategy;

	/// <summary>Create a new iterator to traverse the work tree and its children.</summary>
	/// <param name="repo">the repository whose working tree will be scanned.</param>
	public FileTreeIterator(global::NGit.Repository repo) : this(repo, repo.GetConfig().Get<WorkingTreeOptions>(WorkingTreeOptions.Key).IsDirNoGitLinks ? FileTreeIterator.NoGitlinksStrategy.Instance : FileTreeIterator.DefaultFileModeStrategy.Instance) {
	}

	/// <summary>Create a new iterator to traverse the work tree and its children.</summary>
	/// <param name="repo">the repository whose working tree will be scanned.</param>
	/// <param name="fileModeStrategy">
	/// the strategy to use to determine the FileMode for a FileEntry;
	///            controls gitlinks etc.
	/// </param>
	public FileTreeIterator(global::NGit.Repository repo, FileTreeIterator.IFileModeStrategy fileModeStrategy) : this(repo.WorkTree, repo.FS, repo.GetConfig().Get<WorkingTreeOptions>(WorkingTreeOptions.Key), fileModeStrategy) {
		InitRootIterator(repo);
	}

	/// <summary>Create a new iterator to traverse the given directory and its children.</summary>
	/// <param name="root">
	/// the starting directory. This directory should correspond to
	///            the root of the repository.
	/// </param>
	/// <param name="fs">
	/// the file system abstraction which will be necessary to perform
	///            certain file system operations.
	/// </param>
	/// <param name="options">working tree options to be used</param>
	public FileTreeIterator(File root, FS fs, WorkingTreeOptions options) : this(root, fs, options, FileTreeIterator.DefaultFileModeStrategy.Instance) {
	}

	/// <summary>Create a new iterator to traverse the given directory and its children.</summary>
	/// <param name="root">
	/// the starting directory. This directory should correspond to
	///            the root of the repository.
	/// </param>
	/// <param name="fs">
	/// the file system abstraction which will be necessary to perform
	///            certain file system operations.
	/// </param>
	/// <param name="options">working tree options to be used</param>
	/// <param name="fileModeStrategy">
	/// the strategy to use to determine the FileMode for a FileEntry;
	///            controls gitlinks etc.
	/// </param>
	public FileTreeIterator(File root, FS fs, WorkingTreeOptions options, FileTreeIterator.IFileModeStrategy fileModeStrategy) : base(options) {
		directory = root;
		this.fs = fs;
		this.fileModeStrategy = fileModeStrategy;
		Init(Entries());
	}

	/// <summary>Create a new iterator to traverse a subdirectory.</summary>
	/// <param name="p">the parent iterator we were created from.</param>
	/// <param name="root">
	/// the subdirectory. This should be a directory contained within
	///            the parent directory.
	/// </param>
	/// <param name="fs">
	/// the file system abstraction which will be necessary to perform
	///            certain file system operations.
	/// </param>
	protected internal FileTreeIterator(FileTreeIterator p, File root, FS fs) : this(p, root, fs, p.fileModeStrategy) {
	}

	/// <summary>
	/// Create a new iterator to traverse a subdirectory, given the specified
	/// FileModeStrategy.
	/// </summary>
	/// <param name="p">the parent iterator we were created from.</param>
	/// <param name="root">
	/// the subdirectory. This should be a directory contained within
	///            the parent directory
	/// </param>
	/// <param name="fs">
	/// the file system abstraction which will be necessary to perform
	///            certain file system operations.
	/// </param>
	/// <param name="fileModeStrategy">
	/// the strategy to use to determine the FileMode for a given
	///            FileEntry.
	/// </param>
	protected internal FileTreeIterator(WorkingTreeIterator p, File root, FS fs, FileTreeIterator.IFileModeStrategy fileModeStrategy) : base(p) {
		directory = root;
		this.fs = fs;
		this.fileModeStrategy = fileModeStrategy;
		Init(Entries());
	}

	public override AbstractTreeIterator CreateSubtreeIterator(ObjectReader reader) {
		if (!WalksIgnoredDirectories() && IsEntryIgnored()) {
			global::NGit.Dircache.DirCacheIterator iterator = DirCacheIterator;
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

	/// <summary>Create a new iterator for the current entry's subtree.</summary>
	/// <returns>a new iterator that walks over the current subtree.</returns>
	/// <remarks>
	/// The parent reference of the iterator must be <c>this</c>, otherwise
	/// the caller would not be able to exit out of the subtree iterator
	/// correctly and return to continue walking <c>this</c>.
	/// </remarks>
	protected internal virtual AbstractTreeIterator EnterSubtree() {
		return new FileTreeIterator(this, ((FileTreeIterator.FileEntry)Current()).File, fs, fileModeStrategy);
	}

	private WorkingTreeIterator.Entry[] Entries() {
		return fs.List(directory, fileModeStrategy);
	}

	/// <summary>
	/// An interface representing the methods used to determine the FileMode for
	/// a FileEntry.
	/// </summary>
	[Sharpen.JavaName("FileModeStrategy")]
	public interface IFileModeStrategy {
		/// <summary>Compute the FileMode for a given File, based on its attributes.</summary>
		/// <param name="f">the file to return a FileMode for</param>
		/// <param name="attributes">the attributes of a file</param>
		/// <returns>
		/// a FileMode indicating whether the file is a regular file, a
		///         directory, a gitlink, etc.
		/// </returns>
		FileMode GetMode(File f, FS.Attributes attributes);
	}

	public sealed class FileModeStrategyLambda(System.Func<File, FS.Attributes, FileMode> body) : IFileModeStrategy {
		public FileMode GetMode(File a0, FS.Attributes a1) {
			return body(a0, a1);
		}
	}

	/// <summary>
	/// A default implementation of a FileModeStrategy; defaults to treating
	/// nested .git directories as gitlinks, etc.
	/// </summary>
	public class DefaultFileModeStrategy : FileTreeIterator.IFileModeStrategy {
		/// <summary>a singleton instance of the default FileModeStrategy</summary>
		[Sharpen.JavaName("INSTANCE")] public static readonly FileTreeIterator.DefaultFileModeStrategy Instance = new FileTreeIterator.DefaultFileModeStrategy();

		public virtual FileMode GetMode(File f, FS.Attributes attributes) {
			if (attributes.IsSymbolicLink) {
				return FileMode.Symlink;
			}
			else if (attributes.IsDirectory) {
				if ((new File(f, Constants.DotGit)).Exists()) {
					return FileMode.Gitlink;
				}
				return FileMode.Tree;
			}
			else if (attributes.IsExecutable) {
				return FileMode.ExecutableFile;
			}
			else {
				return FileMode.RegularFile;
			}
		}
	}

	/// <summary>
	/// A FileModeStrategy that implements native git's DIR_NO_GITLINKS
	/// behavior. This is the same as the default FileModeStrategy, except
	/// all directories will be treated as directories regardless of whether
	/// or not they contain a .git directory or file.
	/// </summary>
	public class NoGitlinksStrategy : FileTreeIterator.IFileModeStrategy {
		/// <summary>a singleton instance of the default FileModeStrategy</summary>
		[Sharpen.JavaName("INSTANCE")] public static readonly FileTreeIterator.NoGitlinksStrategy Instance = new FileTreeIterator.NoGitlinksStrategy();

		public virtual FileMode GetMode(File f, FS.Attributes attributes) {
			if (attributes.IsSymbolicLink) {
				return FileMode.Symlink;
			}
			else if (attributes.IsDirectory) {
				return FileMode.Tree;
			}
			else if (attributes.IsExecutable) {
				return FileMode.ExecutableFile;
			}
			else {
				return FileMode.RegularFile;
			}
		}
	}

	/// <summary>Wrapper for a standard Java IO file</summary>
	public class FileEntry : WorkingTreeIterator.Entry {
		internal readonly FileMode mode;

		internal FS.Attributes attributes;

		internal FS fs;

		/// <summary>Create a new file entry.</summary>
		/// <param name="f">file</param>
		/// <param name="fs">file system</param>
		public FileEntry(global::Sharpen.File f, FS fs) : this(f, fs, FileTreeIterator.DefaultFileModeStrategy.Instance) {
		}

		/// <summary>Create a new file entry given the specified FileModeStrategy</summary>
		/// <param name="f">file</param>
		/// <param name="fs">file system</param>
		/// <param name="fileModeStrategy">
		/// the strategy to use when determining the FileMode of a
		///            file; controls gitlinks etc.
		/// </param>
		public FileEntry(global::Sharpen.File f, FS fs, FileTreeIterator.IFileModeStrategy fileModeStrategy) {
			this.fs = fs;
			f = fs.Normalize(f);
			attributes = fs.GetAttributes(f);
			mode = fileModeStrategy.GetMode(f, attributes);
		}

		/// <summary>Create a new file entry given the specified FileModeStrategy</summary>
		/// <param name="f">file</param>
		/// <param name="fs">file system</param>
		/// <param name="attributes">of the file</param>
		/// <param name="fileModeStrategy">
		/// the strategy to use when determining the FileMode of a
		///            file; controls gitlinks etc.
		/// </param>
		public FileEntry(global::Sharpen.File f, FS fs, FS.Attributes attributes, FileTreeIterator.IFileModeStrategy fileModeStrategy) {
			this.fs = fs;
			this.attributes = attributes;
			f = fs.Normalize(f);
			mode = fileModeStrategy.GetMode(f, attributes);
		}

		public override FileMode Mode => mode;

		public override string Name => attributes.Name;

		public override long Length => attributes.Length;

		public override Instant LastModifiedInstant => attributes.LastModifiedInstant;

		public override InputStream OpenInputStream() {
			if (attributes.IsSymbolicLink) {
				return new ByteArrayInputStream(fs.ReadSymLink(File).GetBytes(StandardCharsets.UTF_8));
			}
			return new FileInputStream(File);
		}

		/// <summary>Get the underlying file of this entry.</summary>
		/// <value>the underlying file of this entry</value>
		public virtual global::Sharpen.File File => attributes.File;
	}

	/// <summary>Getter for the field <c>directory</c>.</summary>
	/// <value>The root directory of this iterator</value>
	public virtual File Directory => directory;

	/// <summary>Get the location of the working file.</summary>
	/// <value>
	/// The location of the working file. This is the same as <c>new
	///         File(getDirectory(), getEntryPath())</c> but may be faster by
	///         reusing an internal File instance.
	/// </value>
	public virtual File EntryFile => ((FileTreeIterator.FileEntry)Current()).File;

	protected internal override byte[] IdSubmodule(WorkingTreeIterator.Entry e) {
		return IdSubmodule(Directory, e);
	}

	protected internal override string ReadSymlinkTarget(WorkingTreeIterator.Entry entry) {
		return fs.ReadSymLink(EntryFile);
	}
}
