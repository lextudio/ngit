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

/*
 * A hierarchical cache of {@link FileMode}s per git path.
 *
 * @since 6.6.1
 */
public class FileModeCache {
	private readonly FileModeCache.CacheItem root = new FileModeCache.CacheItem(FileMode.TREE);

	private readonly Repository repo;

	/*
	 * Creates a new {@link FileModeCache} for a {@link Repository}.
	 *
	 * @param repo
	 *            {@link Repository} this cache is for
	 */
	public FileModeCache(Repository repo) {
		this.repo = repo;
	}

	/*
	 * Retrieves the {@link Repository}.
	 *
	 * @return the {@link Repository} this {@link FileModeCache} was created for
	 */
	public virtual Repository GetRepository() {
		return repo;
	}

	/*
	 * Obtains the {@link CacheItem} for the working tree root.
	 *
	 * @return the {@link CacheItem}
	 */
	public virtual FileModeCache.CacheItem GetRoot() {
		return root;
	}

	/*
	 * Ensure that the given parent directory exists, and cache the information
	 * that gitPath refers to a file.
	 *
	 * @param gitPath
	 *            of the file to be written
	 * @param parentDir
	 *            directory in which the file shall be placed, assumed to be the
	 *            parent of the {@code gitPath}
	 * @param makeSpace
	 *            whether to delete a possibly existing file at
	 *            {@code parentDir}
	 * @throws IOException
	 *             if the directory cannot be created, if necessary
	 */
	public virtual void SafeCreateParentDirectory(string gitPath, File parentDir, bool makeSpace) {
		FileModeCache.CacheItem cachedParent = SafeCreateDirectory(gitPath, parentDir, makeSpace);
		cachedParent.Remove(gitPath.Substring(gitPath.LastIndexOfOrdinal('/') + 1));
	}

	/*
	 * Ensures the given directory {@code dir} with the given git path exists.
	 *
	 * @param gitPath
	 *            of a file to be written
	 * @param dir
	 *            directory in which the file shall be placed, assumed to be the
	 *            parent of the {@code gitPath}
	 * @param makeSpace
	 *            whether to remove a file that already at that name
	 * @return A {@link CacheItem} describing the directory, which is guaranteed
	 *         to exist
	 * @throws IOException
	 *             if the directory cannot be made to exist at the given
	 *             location
	 */
	public virtual FileModeCache.CacheItem SafeCreateDirectory(string gitPath, File dir, bool makeSpace) {
		FS fs = repo.GetFS();
		int i = gitPath.LastIndexOfOrdinal('/');
		string parentPath = null;
		if (i >= 0) {
			if ((makeSpace && dir.IsFile()) || fs.IsSymLink(dir)) {
				FileUtils.Delete(dir);
			}
			parentPath = gitPath.SubstringTo(0, i);
			DeleteSymlinkParent(fs, parentPath, repo.GetWorkTree());
		}
		FileUtils.Mkdirs(dir, true);
		FileModeCache.CacheItem cachedParent = GetRoot();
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
		FileModeCache.CacheItem cached = GetRoot();
		File p = workingTree;
		for (int i = 0; i < n; i++) {
			p = new File(p, parts[i]);
			FileModeCache.CacheItem cachedChild = cached != null ? cached.Child(parts[i]) : null;
			bool delete = false;
			if (cachedChild != null) {
				if (FileMode.SYMLINK.Equals(cachedChild.GetMode())) {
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

	/*
	 * Records the given {@link FileMode} for the given git path in the cache.
	 * If an entry already exists for the given path, the previously cached file
	 * mode is overwritten.
	 *
	 * @param gitPath
	 *            to cache the {@link FileMode} for
	 * @param finalMode
	 *            {@link FileMode} to cache
	 * @return the {@link CacheItem} for the path
	 */
	private FileModeCache.CacheItem Add(string gitPath, FileMode finalMode) {
		if (gitPath.IsEmpty()) {
			throw new System.ArgumentException();
		}
		string[] parts = gitPath.SplitRegex("/");
		//$NON-NLS-1$
		int n = parts.Length;
		int i = 0;
		FileModeCache.CacheItem curr = GetRoot();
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

	/*
	 * An item from a {@link FileModeCache}, recording information about a git
	 * path (known from context).
	 */
	public class CacheItem {
		internal FileMode mode;

		internal Map<string, FileModeCache.CacheItem> children;

		/*
		 * Creates a new {@link CacheItem}.
		 *
		 * @param mode
		 *            {@link FileMode} to cache
		 */
		public CacheItem(FileMode mode) {
			this.mode = mode;
		}

		/*
		 * Retrieves the cached {@link FileMode}.
		 *
		 * @return the {@link FileMode}
		 */
		public virtual FileMode GetMode() {
			return mode;
		}

		/*
		 * Retrieves an immediate child of this {@link CacheItem} by name.
		 *
		 * @param childName
		 *            name of the child to get
		 * @return the {@link CacheItem}, or {@code null} if no such child is
		 *         known
		 */
		public virtual FileModeCache.CacheItem Child(string childName) {
			if (children == null) {
				return null;
			}
			return children.Get(childName);
		}

		/*
		 * Inserts a new cached {@link FileMode} as an immediate child of this
		 * {@link CacheItem}. If there is already a child with the same name, it
		 * is overwritten.
		 *
		 * @param childName
		 *            name of the child to create
		 * @param childMode
		 *            {@link FileMode} to cache
		 * @return the new {@link CacheItem} created for the child
		 */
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

		/*
		 * Removes the immediate child with the given name.
		 *
		 * @param childName
		 *            name of the child to remove
		 * @return the previously cached {@link CacheItem}, if any
		 */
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
