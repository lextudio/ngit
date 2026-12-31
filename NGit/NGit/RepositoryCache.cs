/*
 * Copyright (C) 2009, Google Inc. and others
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
using FileRepository = NGit.Internal.Storage.File.FileRepository;
using IO = NGit.Util.IO;
using RawParseUtils = NGit.Util.RawParseUtils;
using RepositoryNotFoundException = NGit.Errors.RepositoryNotFoundException;
using WorkQueue = NGit.Internal.WorkQueue;

/// <summary>Cache of active <see cref="Repository"/> instances.</summary>
public class RepositoryCache {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(RepositoryCache));

	private static readonly RepositoryCache cache = new RepositoryCache();

	/// <summary>Open an existing repository, reusing a cached instance if possible.</summary>
	/// <param name="location">
	/// where the local repository is. Typically a
	///            <see cref="RepositoryCache.FileKey"/>.
	/// </param>
	/// <returns>the repository instance requested; caller must close when done.</returns>
	/// <exception cref="System.IO.IOException">
	/// the repository could not be read (likely its core.version
	///             property is not supported).
	/// </exception>
	/// <exception cref="RepositoryNotFoundException">there is no repository at the given location.</exception>
	/// <remarks>
	/// When done with the repository, the caller must call
	/// <c>org.eclipse.jgit.lib.Repository.close()</c> to decrement the
	/// repository's usage counter.
	/// </remarks>
	public static Repository Open(RepositoryCache.IKey location) {
		return Open(location, true);
	}

	/// <summary>Open a repository, reusing a cached instance if possible.</summary>
	/// <param name="location">
	/// where the local repository is. Typically a
	///            <see cref="RepositoryCache.FileKey"/>.
	/// </param>
	/// <param name="mustExist">
	/// If true, and the repository is not found, throws <c>RepositoryNotFoundException</c>. If false, a repository instance
	///            is created and registered anyway.
	/// </param>
	/// <returns>the repository instance requested; caller must close when done.</returns>
	/// <exception cref="System.IO.IOException">
	/// the repository could not be read (likely its core.version
	///             property is not supported).
	/// </exception>
	/// <exception cref="RepositoryNotFoundException">
	/// There is no repository at the given location, only thrown if
	///             <c>mustExist</c> is true.
	/// </exception>
	/// <remarks>
	/// When done with the repository, the caller must call
	/// <c>org.eclipse.jgit.lib.Repository.close()</c> to decrement the
	/// repository's usage counter.
	/// </remarks>
	public static Repository Open(RepositoryCache.IKey location, bool mustExist) {
		return cache.OpenRepository(location, mustExist);
	}

	/// <summary>Register one repository into the cache.</summary>
	/// <param name="db">repository to register.</param>
	/// <remarks>
	/// <para>
	/// During registration the cache automatically increments the usage counter,
	/// permitting it to retain the reference. A
	/// <see cref="RepositoryCache.FileKey"/> for the repository's
	/// <see cref="Repository.Directory"/> is used to index
	/// the repository in the cache.
	/// </para><para>
	/// If another repository already is registered in the cache at this
	/// location, the other instance is closed.</para>
	/// </remarks>
	public static void Register(Repository db) {
		if (db.Directory != null) {
			RepositoryCache.FileKey key = RepositoryCache.FileKey.Exact(db.Directory, db.FS);
			cache.RegisterRepository(key, db);
		}
	}

	/// <summary>Close and remove a repository from the cache.</summary>
	/// <param name="db">repository to unregister.</param>
	/// <remarks>
	/// Removes a repository from the cache, if it is still registered here, and
	/// close it.
	/// </remarks>
	public static void Close(Repository db) {
		if (db.Directory != null) {
			RepositoryCache.FileKey key = RepositoryCache.FileKey.Exact(db.Directory, db.FS);
			cache.UnregisterAndCloseRepository(key);
		}
	}

	/// <summary>Remove a repository from the cache.</summary>
	/// <param name="db">repository to unregister.</param>
	/// <remarks>
	/// Removes a repository from the cache, if it is still registered here. This
	/// method will not close the repository, only remove it from the cache. See
	/// <see cref="RepositoryCache.Close"/> to remove
	/// and close the repository.
	/// </remarks>
	public static void Unregister(Repository db) {
		if (db.Directory != null) {
			Unregister(RepositoryCache.FileKey.Exact(db.Directory, db.FS));
		}
	}

	/// <summary>Remove a repository from the cache.</summary>
	/// <param name="location">location of the repository to remove.</param>
	/// <remarks>
	/// Removes a repository from the cache, if it is still registered here. This
	/// method will not close the repository, only remove it from the cache. See
	/// <see cref="RepositoryCache.Close"/> to remove
	/// and close the repository.
	/// </remarks>
	public static void Unregister(RepositoryCache.IKey location) {
		cache.UnregisterRepository(location);
	}

	/// <summary>Get the locations of all repositories registered in the cache.</summary>
	/// <returns>the locations of all repositories registered in the cache.</returns>
	public static Collection<RepositoryCache.IKey> GetRegisteredKeys() {
		return cache.Keys;
	}

	internal static bool IsCached(Repository repo) {
		File gitDir = repo.Directory;
		if (gitDir == null) {
			return false;
		}
		RepositoryCache.FileKey key = new RepositoryCache.FileKey(gitDir, repo.FS);
		return cache.cacheMap.Get(key) == repo;
	}

	/// <summary>Unregister all repositories from the cache.</summary>
	public static void Clear() {
		cache.ClearAll();
	}

	internal static void ClearExpired() {
		cache.ClearAllExpired();
	}

	internal static void Reconfigure(RepositoryCacheConfig repositoryCacheConfig) {
		cache.ConfigureEviction(repositoryCacheConfig);
	}

	private readonly Map<RepositoryCache.IKey, Repository> cacheMap;

	private readonly RepositoryCache.Lock[] openLocks;

	private ScheduledFuture<object> cleanupTask;

	private long expireAfter;

	private readonly object schedulerLock = new RepositoryCache.Lock();

	private RepositoryCache() {
		cacheMap = new ConcurrentHashMap<RepositoryCache.IKey, Repository>();
		openLocks = new RepositoryCache.Lock[4];
		for (int i = 0; i < openLocks.Length; i++) {
			openLocks[i] = new RepositoryCache.Lock();
		}
		ConfigureEviction(new RepositoryCacheConfig());
	}

	private void ConfigureEviction(RepositoryCacheConfig repositoryCacheConfig) {
		expireAfter = repositoryCacheConfig.ExpireAfter;
		ScheduledThreadPoolExecutor scheduler = WorkQueue.GetExecutor();
		lock (schedulerLock) {
			if (cleanupTask != null) {
				cleanupTask.Cancel(false);
			}
			long delay = repositoryCacheConfig.CleanupDelay;
			if (delay == RepositoryCacheConfig.NoCleanup) {
				return;
			}
			cleanupTask = scheduler.ScheduleWithFixedDelay(new RunnableLambda(() => {
				try {
					cache.ClearAllExpired();
				}
				catch (System.Exception e) {
					Log.Error(e.Message, e);
				}
			}), delay, delay, TimeUnit.MILLISECONDS);
		}
	}

	private Repository OpenRepository(RepositoryCache.IKey location, bool mustExist) {
		Repository db = cacheMap.Get(location);
		if (db == null) {
			lock (LockFor(location)) {
				db = cacheMap.Get(location);
				if (db == null) {
					db = location.Open(mustExist);
					cacheMap.Put(location, db);
				}
				else {
					db.IncrementOpen();
				}
			}
		}
		else {
			db.IncrementOpen();
		}
		return db;
	}

	private void RegisterRepository(RepositoryCache.IKey location, Repository db) {
		using (Repository _ = cacheMap.Put(location, db))
		{
			// old repository is auto-closed
		}
	}

	private Repository UnregisterRepository(RepositoryCache.IKey location) {
		return cacheMap.Remove(location);
	}

	private bool IsExpired(Repository db) {
		return db != null && db.useCnt.Get() <= 0 && (JavaSystem.CurrentTimeMillis() - db.closedAt.Get() > expireAfter);
	}

	private void UnregisterAndCloseRepository(RepositoryCache.IKey location) {
		lock (LockFor(location)) {
			Repository oldDb = UnregisterRepository(location);
			if (oldDb != null) {
				oldDb.DoClose();
			}
		}
	}

	private Collection<RepositoryCache.IKey> Keys => new ArrayList<RepositoryCache.IKey>(cacheMap.KeySet());

	private void ClearAllExpired() {
		foreach (Repository db in cacheMap.Values()) {
			if (IsExpired(db)) {
				Close(db);
			}
		}
	}

	private void ClearAll() {
		foreach (RepositoryCache.IKey k in cacheMap.KeySet()) {
			UnregisterAndCloseRepository(k);
		}
	}

	private RepositoryCache.Lock LockFor(RepositoryCache.IKey location) {
		return openLocks[(location.GetHashCode() >>> 1) % openLocks.Length];
	}

	internal class Lock {
	}

	/// <summary>Abstract hash key for <see cref="RepositoryCache"/> entries.</summary>
	/// <remarks>
	/// A Key instance should be lightweight, and implement hashCode() and
	/// equals() such that two Key instances are equal if they represent the same
	/// Repository location.
	/// </remarks>
	[Sharpen.JavaName("Key")]
	public interface IKey {
		/// <summary>Called by <see cref="RepositoryCache.Open"/> if it doesn't exist yet.</summary>
		/// <param name="mustExist">
		/// true if the repository must exist in order to be opened;
		///            false if a new non-existent repository is permitted to be
		///            created (the caller is responsible for calling create).
		/// </param>
		/// <returns>the new repository instance.</returns>
		/// <exception cref="System.IO.IOException">
		/// the repository could not be read (likely its core.version
		///             property is not supported).
		/// </exception>
		/// <exception cref="RepositoryNotFoundException">
		/// There is no repository at the given location, only thrown
		///             if <c>mustExist</c> is true.
		/// </exception>
		/// <remarks>
		/// If a repository does not exist yet in the cache, the cache will call
		/// this method to acquire a handle to it.
		/// </remarks>
		Repository Open(bool mustExist);
	}

	public sealed class KeyLambda(System.Func<bool, Repository> body) : IKey {
		public Repository Open(bool a0) {
			return body(a0);
		}
	}

	/// <summary>Location of a Repository, using the standard java.io.File API.</summary>
	public class FileKey : RepositoryCache.IKey {
		/// <summary>Obtain a pointer to an exact location on disk.</summary>
		/// <param name="directory">location where the repository database is.</param>
		/// <param name="fs">
		/// the file system abstraction which will be necessary to
		///            perform certain file system operations.
		/// </param>
		/// <returns>a key for the given directory.</returns>
		/// <seealso cref="RepositoryCache.FileKey.Lenient"/>
		/// <remarks>
		/// No guessing is performed, the given location is exactly the GIT_DIR
		/// directory of the repository.
		/// </remarks>
		public static RepositoryCache.FileKey Exact(global::Sharpen.File directory, FS fs) {
			return new RepositoryCache.FileKey(directory, fs);
		}

		/// <summary>Obtain a pointer to a location on disk.</summary>
		/// <param name="directory">location where the repository database might be.</param>
		/// <param name="fs">
		/// the file system abstraction which will be necessary to
		///            perform certain file system operations.
		/// </param>
		/// <returns>a key for the given directory.</returns>
		/// <seealso cref="RepositoryCache.FileKey.Exact"/>
		/// <remarks>
		/// <para>
		/// The method performs some basic guessing to locate the repository.
		/// Searched paths are:
		/// </para><list type="number">
		/// <item><description><c>directory</c> // assume exact match</description></item>
		/// <item><description><c>directory</c> + "/.git" // assume working directory</description></item>
		/// <item><description><c>directory</c> + ".git" // assume bare</description></item>
		/// </list>
		/// </remarks>
		public static RepositoryCache.FileKey Lenient(global::Sharpen.File directory, FS fs) {
			global::Sharpen.File gitdir = Resolve(directory, fs);
			return new RepositoryCache.FileKey(gitdir != null ? gitdir : directory, fs);
		}

		internal readonly global::Sharpen.File path;

		internal readonly FS fs;

		/// <summary>Create a pointer to a location on disk.</summary>
		/// <param name="directory">exact location of the repository.</param>
		/// <param name="fs">
		/// the file system abstraction which will be necessary to
		///            perform certain file system operations.
		/// </param>
		protected internal FileKey(global::Sharpen.File directory, FS fs) {
			path = Canonical(directory);
			this.fs = fs;
		}

		internal static global::Sharpen.File Canonical(global::Sharpen.File path) {
			try {
				return path.GetCanonicalFile();
			}
			catch (System.IO.IOException e) {
				return path.GetAbsoluteFile();
			}
		}

		/// <summary>Get directory containing the repository database</summary>
		/// <value>directory containing the repository database.</value>
		public global::Sharpen.File File => path;

		public virtual Repository Open(bool mustExist) {
			if (mustExist && !IsGitRepository(path, fs)) {
				throw new RepositoryNotFoundException(path);
			}
			return new FileRepository(path);
		}

		public override int GetHashCode() {
			return path.GetHashCode();
		}

		public override bool Equals(object o) {
			return o is RepositoryCache.FileKey && path.Equals(((RepositoryCache.FileKey)o).path);
		}

		public override string ToString() {
			return path.ToString();
		}

		/// <summary>Guess if a directory contains a Git repository.</summary>
		/// <param name="dir">the location of the directory to examine.</param>
		/// <param name="fs">
		/// the file system abstraction which will be necessary to
		///            perform certain file system operations.
		/// </param>
		/// <returns>
		/// true if the directory "looks like" a Git repository; false if
		///         it doesn't look enough like a Git directory to really be a
		///         Git directory.
		/// </returns>
		/// <remarks>
		/// This method guesses by looking for the existence of some key files
		/// and directories.
		/// </remarks>
		public static bool IsGitRepository(global::Sharpen.File dir, FS fs) {
			// check if common-dir available or fallback to git-dir
			global::Sharpen.File commonDir;
			try {
				commonDir = fs.GetCommonDir(dir);
			}
			catch (System.IO.IOException e) {
				commonDir = null;
			}
			if (commonDir == null) {
				commonDir = dir;
			}
			return fs.Resolve(commonDir, Constants.Objects).Exists() && fs.Resolve(commonDir, "refs").Exists() && (fs.Resolve(commonDir, Constants.Reftable).Exists() || IsValidHead(new global::Sharpen.File(commonDir, Constants.Head)));
		}

		internal static bool IsValidHead(global::Sharpen.File head) {
			string @ref = ReadFirstLine(head);
			return @ref != null && (@ref.StartsWithOrdinal("ref: refs/") || ObjectId.IsId(@ref));
			//$NON-NLS-1$
		}

		internal static string ReadFirstLine(global::Sharpen.File head) {
			try {
				byte[] buf = IO.ReadFully(head, 4096);
				int n = buf.Length;
				if (n == 0) {
					return null;
				}
				if (buf[n - 1] == '\n') {
					n--;
				}
				return RawParseUtils.Decode(buf, 0, n);
			}
			catch (System.IO.IOException e) {
				return null;
			}
		}

		/// <summary>Guess the proper path for a Git repository.</summary>
		/// <param name="directory">location to guess from. Several permutations are tried.</param>
		/// <param name="fs">
		/// the file system abstraction which will be necessary to
		///            perform certain file system operations.
		/// </param>
		/// <returns>
		/// the actual directory location if a better match is found;
		///         null if there is no suitable match.
		/// </returns>
		/// <remarks>
		/// <para>
		/// The method performs some basic guessing to locate the repository.
		/// Searched paths are:
		/// </para><list type="number">
		/// <item><description><c>directory</c> // assume exact match</description></item>
		/// <item><description><c>directory</c> + "/.git" // assume working directory</description></item>
		/// <item><description><c>directory</c> + ".git" // assume bare</description></item>
		/// </list>
		/// </remarks>
		public static global::Sharpen.File Resolve(global::Sharpen.File directory, FS fs) {
			// the folder itself
			if (IsGitRepository(directory, fs)) {
				return directory;
			}
			// the .git subfolder or file (reference)
			global::Sharpen.File dotDir = new global::Sharpen.File(directory, Constants.DotGit);
			if (dotDir.IsFile()) {
				try {
					global::Sharpen.File refDir = BaseRepositoryBuilder.GetSymRef(directory, dotDir, fs);
					if (refDir != null && IsGitRepository(refDir, fs)) {
						return refDir;
					}
				}
				catch (System.IO.IOException ignored) {
					// Continue searching if gitdir ref isn't found
				}
			}
			else if (IsGitRepository(dotDir, fs)) {
				return dotDir;
			}
			// the folder extended with .git (bare)
			global::Sharpen.File bareDir = new global::Sharpen.File(directory.GetParentFile(), directory.GetName() + Constants.DotGitExt);
			if (IsGitRepository(bareDir, fs)) {
				return bareDir;
			}
			return null;
		}
	}
}
