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
using Repository = NGit.Repository;
using WorkingTreeModifiedEvent = NGit.Events.WorkingTreeModifiedEvent;
using WorkingTreeModifiedListener = NGit.Events.WorkingTreeModifiedListener;

/*
 * Remove untracked files from the working tree
 *
 * @see <a
 *      href="http://www.kernel.org/pub/software/scm/git/docs/git-clean.html"
 *      >Git documentation about Clean</a>
 */
public class CleanCommand : GitCommand<Set<string>> {
	private Set<string> paths = Collections.EmptySet<string>();

	private bool dryRun;

	private bool directories;

	private bool ignore = true;

	private bool force = false;

	/*
	 * Constructor for CleanCommand
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	protected internal CleanCommand(Repository repo) : base(repo) {
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Executes the {@code clean} command with all the options and parameters
	 * collected by the setter methods of this class. Each instance of this
	 * class should only be used for one invocation of the command (means: one
	 * call to {@link #call()})
	 */
	public override Set<string> Call() {
		Set<string> files = new TreeSet<string>();
		try {
			StatusCommand command = new StatusCommand(repo);
			Status status = command.Call();
			Set<string> untrackedFiles = new TreeSet<string>(status.GetUntracked());
			Set<string> untrackedDirs = new TreeSet<string>(status.GetUntrackedFolders());
			FS fs = GetRepository().GetFS();
			foreach (string p in status.GetIgnoredNotInIndex()) {
				File f = new File(repo.GetWorkTree(), p);
				if (fs.IsFile(f) || fs.IsSymLink(f)) {
					untrackedFiles.Add(p);
				}
				else if (fs.IsDirectory(f)) {
					untrackedDirs.Add(p);
				}
			}
			Set<string> filtered = FilterFolders(untrackedFiles, untrackedDirs);
			Set<string> notIgnoredFiles = FilterIgnorePaths(filtered, status.GetIgnoredNotInIndex(), true);
			Set<string> notIgnoredDirs = FilterIgnorePaths(untrackedDirs, status.GetIgnoredNotInIndex(), false);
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

	/*
	 * When dryRun is false, deletes the specified path from disk. If dryRun is
	 * true, no paths are actually deleted. In both cases, the paths that would
	 * have been deleted are added to inFiles and returned.
	 *
	 * Paths that are directories are recursively deleted when
	 * {@link #directories} is true. Paths that are git repositories are
	 * recursively deleted when {@link #directories} and {@link #force} are both
	 * true.
	 *
	 * @param path
	 *            The path to be cleaned
	 * @param inFiles
	 *            A set of strings representing the files that have been cleaned
	 *            already, the path to be cleaned will be added to this set
	 *            before being returned.
	 *
	 * @return a set of strings with the cleaned path added to it
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private Set<string> CleanPath(string path, Set<string> inFiles) {
		File curFile = new File(repo.GetWorkTree(), path);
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

	/*
	 * If paths are set, only these paths are affected by the cleaning.
	 *
	 * @param paths
	 *            the paths to set (with <code>/</code> as separator)
	 * @return {@code this}
	 */
	public virtual CleanCommand SetPaths(Set<string> paths) {
		this.paths = paths;
		return this;
	}

	/*
	 * If dryRun is set, the paths in question will not actually be deleted.
	 *
	 * @param dryRun
	 *            whether to do a dry run or not
	 * @return {@code this}
	 */
	public virtual CleanCommand SetDryRun(bool dryRun) {
		this.dryRun = dryRun;
		return this;
	}

	/*
	 * If force is set, directories that are git repositories will also be
	 * deleted.
	 *
	 * @param force
	 *            whether or not to delete git repositories
	 * @return {@code this}
	 * @since 4.5
	 */
	public virtual CleanCommand SetForce(bool force) {
		this.force = force;
		return this;
	}

	/*
	 * If dirs is set, in addition to files, also clean directories.
	 *
	 * @param dirs
	 *            whether to clean directories too, or only files.
	 * @return {@code this}
	 */
	public virtual CleanCommand SetCleanDirectories(bool dirs) {
		directories = dirs;
		return this;
	}

	/*
	 * If ignore is set, don't report/clean files/directories that are ignored
	 * by a .gitignore. otherwise do handle them.
	 *
	 * @param ignore
	 *            whether to respect .gitignore or not.
	 * @return {@code this}
	 */
	public virtual CleanCommand SetIgnore(bool ignore) {
		this.ignore = ignore;
		return this;
	}
}
