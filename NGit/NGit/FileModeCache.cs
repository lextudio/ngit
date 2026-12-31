/*
 * Copyright (C) 2023, Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using FS = NGit.Util.FS;
using FileUtils = NGit.Util.FileUtils;

/// <summary>A hierarchical cache of <see cref="FileMode"/>s per git path.</summary>
public class FileModeCache {
	private readonly FileModeCache.CacheItem root = new FileModeCache.CacheItem(FileMode.TREE);

	private readonly global::NGit.Repository repo;

	/// <summary>Creates a new <see cref="FileModeCache"/> for a <see cref="global::NGit.Repository"/>.</summary>
	/// <param name="repo"><see cref="global::NGit.Repository"/> this cache is for</param>
	public FileModeCache(global::NGit.Repository repo) {
		this.repo = repo;
	}

	/// <summary>Retrieves the <see cref="global::NGit.Repository"/>.</summary>
	/// <value>the <see cref="global::NGit.Repository"/> this <see cref="FileModeCache"/> was created for</value>
	public virtual global::NGit.Repository Repository => repo;

	/// <summary>Obtains the <see cref="FileModeCache.CacheItem"/> for the working tree root.</summary>
	/// <value>the <see cref="FileModeCache.CacheItem"/></value>
	public virtual FileModeCache.CacheItem Root => root;

	/// <summary>
	/// Ensure that the given parent directory exists, and cache the information
	/// that gitPath refers to a file.
	/// </summary>
	/// <param name="gitPath">of the file to be written</param>
	/// <param name="parentDir">
	/// directory in which the file shall be placed, assumed to be the
	///            parent of the <c>gitPath</c>
	/// </param>
	/// <param name="makeSpace">
	/// whether to delete a possibly existing file at
	///            <c>parentDir</c>
	/// </param>
	/// <exception cref="System.IO.IOException">if the directory cannot be created, if necessary</exception>
	public virtual void SafeCreateParentDirectory(string gitPath, File parentDir, bool makeSpace) {
		FileModeCache.CacheItem cachedParent = SafeCreateDirectory(gitPath, parentDir, makeSpace);
		cachedParent.Remove(gitPath.Substring(gitPath.LastIndexOfOrdinal('/') + 1));
	}

	/// <summary>Ensures the given directory <c>dir</c> with the given git path exists.</summary>
	/// <param name="gitPath">of a file to be written</param>
	/// <param name="dir">
	/// directory in which the file shall be placed, assumed to be the
	///            parent of the <c>gitPath</c>
	/// </param>
	/// <param name="makeSpace">whether to remove a file that already at that name</param>
	/// <returns>
	/// A <see cref="FileModeCache.CacheItem"/> describing the directory, which is guaranteed
	///         to exist
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// if the directory cannot be made to exist at the given
	///             location
	/// </exception>
	public virtual FileModeCache.CacheItem SafeCreateDirectory(string gitPath, File dir, bool makeSpace) {
		FS fs = repo.FS;
		int i = gitPath.LastIndexOfOrdinal('/');
		string parentPath = null;
		if (i >= 0) {
			if ((makeSpace && dir.IsFile()) || fs.IsSymLink(dir)) {
				FileUtils.Delete(dir);
			}
			parentPath = gitPath.SubstringTo(0, i);
			DeleteSymlinkParent(fs, parentPath, repo.WorkTree);
		}
		FileUtils.Mkdirs(dir, true);
		FileModeCache.CacheItem cachedParent = Root;
		if (parentPath != null) {
			cachedParent = Add(parentPath, FileMode.TREE);
		}
		return cachedParent;
	}

	private void DeleteSymlinkParent(FS fs, string gitPath, File workingTree) {
		if (!fs.SupportsSymlinks()) {
			return;
		}
		string[] parts = gitPath.SplitRegex("/");
		//$NON-NLS-1$
		int n = parts.Length;
		FileModeCache.CacheItem cached = Root;
		File p = workingTree;
		for (int i = 0; i < n; i++) {
			p = new File(p, parts[i]);
			FileModeCache.CacheItem cachedChild = cached != null ? cached.Child(parts[i]) : null;
			bool delete = false;
			if (cachedChild != null) {
				if (FileMode.SYMLINK.Equals(cachedChild.Mode)) {
					delete = true;
				}
			}
			else {
				try {
					Path nioPath = FileUtils.ToPath(p);
					BasicFileAttributes attributes = nioPath.GetFileSystem().Provider().GetFileAttributeView<BasicFileAttributeView>(nioPath, typeof(BasicFileAttributeView), LinkOption.NOFOLLOW_LINKS).ReadAttributes();
					if (attributes.IsSymbolicLink()) {
						delete = p.IsDirectory();
					}
					else if (attributes.IsRegularFile()) {
						break;
					}
				}
				catch (InvalidPathException e) {
					// If we can't get the attributes the path does not exist,
					// or if it does a subsequent mkdirs() will also throw an
					// exception.
					break;
				}
				catch (System.IO.IOException e) {
					// If we can't get the attributes the path does not exist,
					// or if it does a subsequent mkdirs() will also throw an
					// exception.
					break;
				}
			}
			if (delete) {
				// Deletes the symlink
				FileUtils.Delete(p, FileUtils.SKIP_MISSING);
				if (cached != null) {
					cached.Remove(parts[i]);
				}
				break;
			}
			cached = cachedChild;
		}
	}

	/// <summary>
	/// Records the given <see cref="FileMode"/> for the given git path in the cache.
	/// If an entry already exists for the given path, the previously cached file
	/// mode is overwritten.
	/// </summary>
	/// <param name="gitPath">to cache the <see cref="FileMode"/> for</param>
	/// <param name="finalMode"><see cref="FileMode"/> to cache</param>
	/// <returns>the <see cref="FileModeCache.CacheItem"/> for the path</returns>
	private FileModeCache.CacheItem Add(string gitPath, FileMode finalMode) {
		if (gitPath.IsEmpty()) {
			throw new System.ArgumentException();
		}
		string[] parts = gitPath.SplitRegex("/");
		//$NON-NLS-1$
		int n = parts.Length;
		int i = 0;
		FileModeCache.CacheItem curr = Root;
		while (i < n) {
			FileModeCache.CacheItem next = curr.Child(parts[i]);
			if (next == null) {
				break;
			}
			curr = next;
			i++;
		}
		if (i == n) {
			curr.SetMode(finalMode);
		}
		else {
			while (i < n) {
				curr = curr.Insert(parts[i], i + 1 == n ? finalMode : FileMode.TREE);
				i++;
			}
		}
		return curr;
	}

	/// <summary>
	/// An item from a <see cref="FileModeCache"/>, recording information about a git
	/// path (known from context).
	/// </summary>
	public class CacheItem {
		internal FileMode mode;

		internal Map<string, FileModeCache.CacheItem> children;

		/// <summary>Creates a new <see cref="FileModeCache.CacheItem"/>.</summary>
		/// <param name="mode"><see cref="FileMode"/> to cache</param>
		public CacheItem(FileMode mode) {
			this.mode = mode;
		}

		/// <summary>Retrieves the cached <see cref="FileMode"/>.</summary>
		/// <value>the <see cref="FileMode"/></value>
		public virtual FileMode Mode => mode;

		/// <summary>Retrieves an immediate child of this <see cref="FileModeCache.CacheItem"/> by name.</summary>
		/// <param name="childName">name of the child to get</param>
		/// <returns>
		/// the <see cref="FileModeCache.CacheItem"/>, or <c>null</c> if no such child is
		///         known
		/// </returns>
		public virtual FileModeCache.CacheItem Child(string childName) {
			if (children == null) {
				return null;
			}
			return children.Get(childName);
		}

		/// <summary>
		/// Inserts a new cached <see cref="FileMode"/> as an immediate child of this
		/// <see cref="FileModeCache.CacheItem"/>. If there is already a child with the same name, it
		/// is overwritten.
		/// </summary>
		/// <param name="childName">name of the child to create</param>
		/// <param name="childMode"><see cref="FileMode"/> to cache</param>
		/// <returns>the new <see cref="FileModeCache.CacheItem"/> created for the child</returns>
		public virtual FileModeCache.CacheItem Insert(string childName, FileMode childMode) {
			if (!FileMode.TREE.Equals(mode)) {
				throw new System.ArgumentException();
			}
			if (children == null) {
				children = new HashMap<string, FileModeCache.CacheItem>();
			}
			FileModeCache.CacheItem newItem = new FileModeCache.CacheItem(childMode);
			children.Put(childName, newItem);
			return newItem;
		}

		/// <summary>Removes the immediate child with the given name.</summary>
		/// <param name="childName">name of the child to remove</param>
		/// <returns>the previously cached <see cref="FileModeCache.CacheItem"/>, if any</returns>
		public virtual FileModeCache.CacheItem Remove(string childName) {
			if (children == null) {
				return null;
			}
			return children.Remove(childName);
		}

		internal virtual void SetMode(FileMode mode) {
			this.mode = mode;
			if (!FileMode.TREE.Equals(mode)) {
				children = null;
			}
		}
	}
}
