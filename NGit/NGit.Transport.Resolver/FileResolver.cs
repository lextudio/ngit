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

/// <summary>Default resolver serving from the local filesystem.</summary>
/// <typeparam name="C">type of connection</typeparam>
public class FileResolver<C> : IRepositoryResolver<C> {
	internal volatile bool exportAll;

	internal readonly Map<string, Repository> exports;

	internal readonly Collection<File> exportBase;

	/// <summary>Initialize an empty file based resolver.</summary>
	public FileResolver() {
		exports = new ConcurrentHashMap<string, Repository>();
		exportBase = new CopyOnWriteArrayList<File>();
	}

	/// <summary>Create a new resolver for the given path.</summary>
	/// <param name="basePath">the base path all repositories are rooted under.</param>
	/// <param name="exportAll">
	/// if true, exports all repositories, ignoring the check for the
	///            <c>git-daemon-export-ok</c> files.
	/// </param>
	public FileResolver(File basePath, bool exportAll) : this() {
		ExportDirectory(basePath);
		ExportAll = exportAll;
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
			File dir = RepositoryCache.FileKey.Resolve(new File(@base, name), FS.Detected);
			if (dir == null) {
				continue;
			}
			try {
				RepositoryCache.FileKey key = RepositoryCache.FileKey.Exact(dir, FS.Detected);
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

	/// <summary>
	/// Whether <c>git-daemon-export-ok</c> is required to export a
	/// repository
	/// </summary>
	/// <value>
	/// false if <c>git-daemon-export-ok</c> is required to export
	///         a repository; true if <c>git-daemon-export-ok</c> is
	///         ignored.
	/// </value>
	/// <seealso cref="FileResolver{C}.ExportAll"/>
	public virtual bool ExportAll {
		get {
			return exportAll;
		}
		set {
			exportAll = value;
		}
	}

	/// <summary>Add a single repository to the set that is exported by this daemon.</summary>
	/// <param name="name">name the repository will be published under.</param>
	/// <param name="db">the repository instance.</param>
	/// <remarks>
	/// The existence (or lack-thereof) of <c>git-daemon-export-ok</c> is
	/// ignored by this method. The repository is always published.
	/// </remarks>
	public virtual void ExportRepository(string name, Repository db) {
		exports.Put(StringUtils.NameWithDotGit(name), db);
	}

	/// <summary>Recursively export all Git repositories within a directory.</summary>
	/// <param name="dir">
	/// the directory to export. This directory must not itself be a
	///            git repository, but any directory below it which has a file
	///            named <c>git-daemon-export-ok</c> will be published.
	/// </param>
	public virtual void ExportDirectory(File dir) {
		exportBase.Add(dir);
	}

	/// <summary>Check if this repository can be served.</summary>
	/// <param name="req">the current HTTP request.</param>
	/// <param name="repositoryName">name of the repository, as present in the URL.</param>
	/// <param name="db">the opened repository instance.</param>
	/// <returns>true if the repository is accessible; false if not.</returns>
	/// <exception cref="System.IO.IOException">
	/// the repository could not be accessed, the caller will claim
	///             the repository does not exist.
	/// </exception>
	/// <remarks>
	/// The default implementation of this method returns true only if either
	/// <see cref="FileResolver{C}.ExportAll"/> is true, or the <c>git-daemon-export-ok</c> file
	/// is present in the repository's directory.
	/// </remarks>
	protected internal virtual bool IsExportOk(C req, string repositoryName, Repository db) {
		if (ExportAll) {
			return true;
		}
		else if (db.Directory != null) {
			return (new File(db.Directory, "git-daemon-export-ok")).Exists();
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
