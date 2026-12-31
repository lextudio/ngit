/*
 * Copyright (C) 2011, Chris Aniszczyk <zx@redhat.com>
 * Copyright (C) 2011, Abhishek Bhatnagar <abhatnag@redhat.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using Constants = NGit.Constants;
using FS = NGit.Util.FS;
using FileUtils = NGit.Util.FileUtils;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using Paths = NGit.Util.Paths;
using WorkingTreeModifiedEvent = NGit.Events.WorkingTreeModifiedEvent;
using WorkingTreeModifiedListener = NGit.Events.WorkingTreeModifiedListener;

/// <summary>Remove untracked files from the working tree</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-clean.html"/>
public class CleanCommand : GitCommand<Set<string>> {
	private Set<string> paths = Collections.EmptySet<string>();

	private bool dryRun;

	private bool directories;

	private bool ignore = true;

	private bool force = false;

	/// <summary>Constructor for CleanCommand</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal CleanCommand(global::NGit.Repository repo) : base(repo) {
	}

	/// <summary>
	/// Executes the <c>clean</c> command with all the options and parameters
	/// collected by the setter methods of this class. Each instance of this
	/// class should only be used for one invocation of the command (means: one
	/// call to <c>call()</c>)
	/// </summary>
	public override Set<string> Call() {
		Set<string> files = new TreeSet<string>();
		try {
			StatusCommand command = new StatusCommand(repo);
			Status status = command.Call();
			Set<string> untrackedFiles = new TreeSet<string>(status.Untracked);
			Set<string> untrackedDirs = new TreeSet<string>(status.UntrackedFolders);
			FS fs = Repository.FS;
			foreach (string p in status.IgnoredNotInIndex) {
				File f = new File(repo.WorkTree, p);
				if (fs.IsFile(f) || fs.IsSymLink(f)) {
					untrackedFiles.Add(p);
				}
				else if (fs.IsDirectory(f)) {
					untrackedDirs.Add(p);
				}
			}
			Set<string> filtered = FilterFolders(untrackedFiles, untrackedDirs);
			Set<string> notIgnoredFiles = FilterIgnorePaths(filtered, status.IgnoredNotInIndex, true);
			Set<string> notIgnoredDirs = FilterIgnorePaths(untrackedDirs, status.IgnoredNotInIndex, false);
			foreach (string file in notIgnoredFiles) {
				if (paths.IsEmpty() || paths.Contains(file)) {
					files = CleanPath(file, files);
				}
			}
			foreach (string dir in notIgnoredDirs) {
				if (paths.IsEmpty() || paths.Contains(dir)) {
					files = CleanPath(dir, files);
				}
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		finally {
			if (!dryRun && !files.IsEmpty()) {
				repo.FireEvent<WorkingTreeModifiedListener>(new WorkingTreeModifiedEvent(null, files));
			}
		}
		return files;
	}

	/// <summary>
	/// When dryRun is false, deletes the specified path from disk. If dryRun is
	/// true, no paths are actually deleted. In both cases, the paths that would
	/// have been deleted are added to inFiles and returned.
	///
	/// Paths that are directories are recursively deleted when
	/// <c>directories</c> is true. Paths that are git repositories are
	/// recursively deleted when <c>directories</c> and <c>force</c> are both
	/// true.
	/// </summary>
	/// <param name="path">The path to be cleaned</param>
	/// <param name="inFiles">
	/// A set of strings representing the files that have been cleaned
	///            already, the path to be cleaned will be added to this set
	///            before being returned.
	/// </param>
	/// <returns>a set of strings with the cleaned path added to it</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private Set<string> CleanPath(string path, Set<string> inFiles) {
		File curFile = new File(repo.WorkTree, path);
		if (curFile.IsDirectory()) {
			if (directories) {
				// Is this directory a git repository?
				if ((new File(curFile, Constants.DOT_GIT)).Exists()) {
					if (force) {
						if (!dryRun) {
							FileUtils.Delete(curFile, FileUtils.RECURSIVE | FileUtils.SKIP_MISSING);
						}
						inFiles.Add(path + '/');
					}
				}
				else {
					if (!dryRun) {
						FileUtils.Delete(curFile, FileUtils.RECURSIVE | FileUtils.SKIP_MISSING);
					}
					inFiles.Add(path + '/');
				}
			}
		}
		else {
			if (!dryRun) {
				FileUtils.Delete(curFile, FileUtils.SKIP_MISSING);
			}
			inFiles.Add(path);
		}
		return inFiles;
	}

	private Set<string> FilterIgnorePaths(Set<string> inputPaths, Set<string> ignoredNotInIndex, bool exact) {
		if (ignore) {
			Set<string> filtered = new TreeSet<string>(inputPaths);
			foreach (string path in inputPaths) {
				foreach (string ignored in ignoredNotInIndex) {
					if ((exact && path.Equals(ignored)) || (!exact && Paths.IsEqualOrPrefix(ignored, path))) {
						filtered.Remove(path);
						break;
					}
				}
			}
			return filtered;
		}
		return inputPaths;
	}

	private Set<string> FilterFolders(Set<string> untracked, Set<string> untrackedFolders) {
		Set<string> filtered = new TreeSet<string>(untracked);
		foreach (string file in untracked) {
			foreach (string folder in untrackedFolders) {
				if (Paths.IsEqualOrPrefix(folder, file)) {
					filtered.Remove(file);
					break;
				}
			}
		}
		return filtered;
	}

	/// <summary>If paths are set, only these paths are affected by the cleaning.</summary>
	/// <param name="paths">the paths to set (with <c>/</c> as separator)</param>
	/// <returns><c>this</c></returns>
	public virtual CleanCommand SetPaths(Set<string> paths) {
		this.paths = paths;
		return this;
	}

	/// <summary>If dryRun is set, the paths in question will not actually be deleted.</summary>
	/// <param name="dryRun">whether to do a dry run or not</param>
	/// <returns><c>this</c></returns>
	public virtual CleanCommand SetDryRun(bool dryRun) {
		this.dryRun = dryRun;
		return this;
	}

	/// <summary>
	/// If force is set, directories that are git repositories will also be
	/// deleted.
	/// </summary>
	/// <param name="force">whether or not to delete git repositories</param>
	/// <returns><c>this</c></returns>
	public virtual CleanCommand SetForce(bool force) {
		this.force = force;
		return this;
	}

	/// <summary>If dirs is set, in addition to files, also clean directories.</summary>
	/// <param name="dirs">whether to clean directories too, or only files.</param>
	/// <returns><c>this</c></returns>
	public virtual CleanCommand SetCleanDirectories(bool dirs) {
		directories = dirs;
		return this;
	}

	/// <summary>
	/// If ignore is set, don't report/clean files/directories that are ignored
	/// by a .gitignore. otherwise do handle them.
	/// </summary>
	/// <param name="ignore">whether to respect .gitignore or not.</param>
	/// <returns><c>this</c></returns>
	public virtual CleanCommand SetIgnore(bool ignore) {
		this.ignore = ignore;
		return this;
	}
}
