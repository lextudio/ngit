/*
 * Copyright (C) 2011, Christian Halstrick <christian.halstrick@sap.com> and others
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
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using IndexDiff = NGit.IndexDiff;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using ProgressMonitor = NGit.ProgressMonitor;
using Repository = NGit.Repository;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;

/*
 * A class used to execute a {@code Status} command. It has setters for all
 * supported options and arguments of this command and a {@link #call()} method
 * to finally execute the command. Each instance of this class should only be
 * used for one invocation of the command (means: one call to {@link #call()})
 *
 * @see <a href=
 *      "http://www.kernel.org/pub/software/scm/git/docs/git-status.html" >Git
 *      documentation about Status</a>
 */
public class StatusCommand : GitCommand<Status> {
	private WorkingTreeIterator workingTreeIt;

	private List<string> paths = null;

	private ProgressMonitor progressMonitor = null;

	private SubmoduleWalk.IgnoreSubmoduleMode ignoreSubmoduleMode = null;

	/*
	 * Constructor for StatusCommand.
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 */
	protected internal StatusCommand(Repository repo) : base(repo) {
	}

	/*
	 * Whether to ignore submodules
	 *
	 * @param mode
	 *            the
	 *            {@link org.eclipse.jgit.submodule.SubmoduleWalk.IgnoreSubmoduleMode}
	 * @return {@code this}
	 * @since 3.6
	 */
	public virtual StatusCommand SetIgnoreSubmodules(SubmoduleWalk.IgnoreSubmoduleMode mode) {
		ignoreSubmoduleMode = mode;
		return this;
	}

	/*
	 * Show only the status of files which match the given paths. The path must
	 * either name a file or a directory exactly. All paths are always relative
	 * to the repository root. If a directory is specified all files recursively
	 * underneath that directory are matched. If this method is called multiple
	 * times then the status of those files is reported which match at least one
	 * of the given paths. Note that regex expressions or wildcards are not
	 * supported.
	 *
	 * @param path
	 *            repository-relative path of file/directory to show status for
	 *            (with <code>/</code> as separator)
	 * @return {@code this}
	 * @since 3.1
	 */
	public virtual StatusCommand AddPath(string path) {
		if (paths == null) {
			paths = new ArrayList<string>();
		}
		paths.Add(path);
		return this;
	}

	/*
	 * Returns the paths filtering this status.
	 *
	 * @return the paths for which the status is shown or <code>null</code> if
	 *         the complete status for the whole repo is shown.
	 * @since 3.1
	 */
	public virtual List<string> GetPaths() {
		return paths;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Executes the {@code Status} command with all the options and parameters
	 * collected by the setter methods of this class. Each instance of this
	 * class should only be used for one invocation of the command. Don't call
	 * this method twice on an instance.
	 */
	public override Status Call() {
		if (workingTreeIt == null) {
			workingTreeIt = new FileTreeIterator(repo);
		}
		try {
			IndexDiff diff = new IndexDiff(repo, Constants.HEAD, workingTreeIt);
			if (ignoreSubmoduleMode != null) {
				diff.SetIgnoreSubmoduleMode(ignoreSubmoduleMode);
			}
			if (paths != null) {
				diff.SetFilter(PathFilterGroup.CreateFromStrings(paths));
			}
			if (progressMonitor == null) {
				diff.Diff();
			}
			else {
				diff.Diff(progressMonitor, ProgressMonitor.UNKNOWN, ProgressMonitor.UNKNOWN, "");
			}
			//$NON-NLS-1$
			return new Status(diff);
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
	}

	/*
	 * To set the {@link org.eclipse.jgit.treewalk.WorkingTreeIterator} which
	 * should be used. If this method is not called a standard
	 * {@link org.eclipse.jgit.treewalk.FileTreeIterator} is used.
	 *
	 * @param workingTreeIt
	 *            a working tree iterator
	 * @return {@code this}
	 */
	public virtual StatusCommand SetWorkingTreeIt(WorkingTreeIterator workingTreeIt) {
		this.workingTreeIt = workingTreeIt;
		return this;
	}

	/*
	 * To set the {@link org.eclipse.jgit.lib.ProgressMonitor} which contains
	 * callback methods to inform you about the progress of this command.
	 *
	 * @param progressMonitor
	 *            a {@link org.eclipse.jgit.lib.ProgressMonitor} object.
	 * @return {@code this}
	 * @since 3.1
	 */
	public virtual StatusCommand SetProgressMonitor(ProgressMonitor progressMonitor) {
		this.progressMonitor = progressMonitor;
		return this;
	}
}
