/*
 * Copyright (C) 2009-2022, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Resolver;

using Sharpen;
using FS = NGit.Util.FS;
using Repository = NGit.Repository;
using RepositoryCache = NGit.RepositoryCache;
using RepositoryNotFoundException = NGit.Errors.RepositoryNotFoundException;
using StringUtils = NGit.Util.StringUtils;

/*
 * Default resolver serving from the local filesystem.
 *
 * @param <C>
 *            type of connection
 */
public class FileResolver<C> : RepositoryResolver<C> {
	internal volatile bool exportAll;

	internal readonly Map<string, Repository> exports;

	internal readonly Collection<File> exportBase;

	/*
	 * Initialize an empty file based resolver.
	 */
	public FileResolver() {
		exports = new ConcurrentHashMap<string, Repository>();
		exportBase = new CopyOnWriteArrayList<File>();
	}

	/*
	 * Create a new resolver for the given path.
	 *
	 * @param basePath
	 *            the base path all repositories are rooted under.
	 * @param exportAll
	 *            if true, exports all repositories, ignoring the check for the
	 *            {@code git-daemon-export-ok} files.
	 */
	public FileResolver(File basePath, bool exportAll) : this() {
		ExportDirectory(basePath);
		SetExportAll(exportAll);
	}

	public virtual Repository Open(C req, string name) {
		if (FileResolver.IsUnreasonableName(name)) {
			throw new RepositoryNotFoundException(name);
		}
		Repository db = exports.Get(StringUtils.NameWithDotGit(name));
		if (db != null) {
			db.IncrementOpen();
			return db;
		}
		foreach (File @base in exportBase) {
			File dir = RepositoryCache.FileKey.Resolve(new File(@base, name), FS.DETECTED);
			if (dir == null) {
				continue;
			}
			try {
				RepositoryCache.FileKey key = RepositoryCache.FileKey.Exact(dir, FS.DETECTED);
				db = RepositoryCache.Open(key, true);
			}
			catch (System.IO.IOException e) {
				throw new RepositoryNotFoundException(name, e);
			}
			try {
				if (IsExportOk(req, name, db)) {
					// We have to leak the open count to the caller, they
					// are responsible for closing the repository if we
					// complete successfully.
					return db;
				}
				throw new ServiceNotEnabledException();
			}
			catch (System.Exception e) when (Sharpen.Throwables.IsRuntime(e)) {
				db.Close();
				throw new RepositoryNotFoundException(name, e);
			}
			catch (System.IO.IOException e) {
				db.Close();
				throw new RepositoryNotFoundException(name, e);
			}
			catch (ServiceNotEnabledException e) {
				db.Close();
				throw e;
			}
		}
		if (exportBase.Size() == 1) {
			File dir = new File(exportBase.Iterator().Next(), name);
			throw new RepositoryNotFoundException(name, new RepositoryNotFoundException(dir));
		}
		throw new RepositoryNotFoundException(name);
	}

	/*
	 * Whether <code>git-daemon-export-ok</code> is required to export a
	 * repository
	 *
	 * @return false if <code>git-daemon-export-ok</code> is required to export
	 *         a repository; true if <code>git-daemon-export-ok</code> is
	 *         ignored.
	 * @see #setExportAll(boolean)
	 */
	public virtual bool IsExportAll() {
		return exportAll;
	}

	/*
	 * Set whether or not to export all repositories.
	 * <p>
	 * If false (the default), repositories must have a
	 * <code>git-daemon-export-ok</code> file to be accessed through this
	 * daemon.
	 * <p>
	 * If true, all repositories are available through the daemon, whether or
	 * not <code>git-daemon-export-ok</code> exists.
	 *
	 * @param export a boolean.
	 */
	public virtual void SetExportAll(bool export) {
		exportAll = export;
	}

	/*
	 * Add a single repository to the set that is exported by this daemon.
	 * <p>
	 * The existence (or lack-thereof) of <code>git-daemon-export-ok</code> is
	 * ignored by this method. The repository is always published.
	 *
	 * @param name
	 *            name the repository will be published under.
	 * @param db
	 *            the repository instance.
	 */
	public virtual void ExportRepository(string name, Repository db) {
		exports.Put(StringUtils.NameWithDotGit(name), db);
	}

	/*
	 * Recursively export all Git repositories within a directory.
	 *
	 * @param dir
	 *            the directory to export. This directory must not itself be a
	 *            git repository, but any directory below it which has a file
	 *            named <code>git-daemon-export-ok</code> will be published.
	 */
	public virtual void ExportDirectory(File dir) {
		exportBase.Add(dir);
	}

	/*
	 * Check if this repository can be served.
	 * <p>
	 * The default implementation of this method returns true only if either
	 * {@link #isExportAll()} is true, or the {@code git-daemon-export-ok} file
	 * is present in the repository's directory.
	 *
	 * @param req
	 *            the current HTTP request.
	 * @param repositoryName
	 *            name of the repository, as present in the URL.
	 * @param db
	 *            the opened repository instance.
	 * @return true if the repository is accessible; false if not.
	 * @throws java.io.IOException
	 *             the repository could not be accessed, the caller will claim
	 *             the repository does not exist.
	 */
	protected internal virtual bool IsExportOk(C req, string repositoryName, Repository db) {
		if (IsExportAll()) {
			return true;
		}
		else if (db.GetDirectory() != null) {
			return (new File(db.GetDirectory(), "git-daemon-export-ok")).Exists();
		}
		else {
			return false;
		}
	}
}

public static class FileResolver {
	internal static bool IsUnreasonableName(string name) {
		if (name.Length == 0) {
			return true;
		}
		// no empty paths
		if (name.IndexOfOrdinal('\\') >= 0) {
			return true;
		}
		// no windows/dos style paths
		if ((new File(name)).IsAbsolute()) {
			return true;
		}
		// no absolute paths
		if (name.StartsWithOrdinal("../")) {
			return true;
		}
		// no "l../etc/passwd"
		if (name.Contains("/../")) {
			return true;
		}
		// no "foo/../etc/passwd"
		if (name.Contains("/./")) {
			return true;
		}
		// "foo/./foo" is insane to ask
		if (name.Contains("//")) {
			return true;
		}
		// double slashes is sloppy, don't use it
		return false;
		// is a reasonable name
	}
}
