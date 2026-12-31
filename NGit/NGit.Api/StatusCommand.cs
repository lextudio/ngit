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
using IProgressMonitor = NGit.IProgressMonitor;
using IndexDiff = NGit.IndexDiff;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;

/// <summary>
/// A class used to execute a <c>Status</c> command. It has setters for all
/// supported options and arguments of this command and a <c>call()</c> method
/// to finally execute the command. Each instance of this class should only be
/// used for one invocation of the command (means: one call to <c>call()</c>)
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-status.html"/>
public class StatusCommand : GitCommand<Status> {
	private WorkingTreeIterator workingTreeIt;

	private List<string> paths = null;

	private IProgressMonitor progressMonitor = null;

	private SubmoduleWalk.IgnoreSubmoduleMode ignoreSubmoduleMode = null;

	/// <summary>Constructor for StatusCommand.</summary>
	/// <param name="repo">a <see cref="global::NGit.Repository"/> object.</param>
	protected internal StatusCommand(global::NGit.Repository repo) : base(repo) {
	}

	/// <summary>Whether to ignore submodules</summary>
	/// <param name="mode">
	/// the
	///            <see cref="SubmoduleWalk.IgnoreSubmoduleMode"/>
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual StatusCommand SetIgnoreSubmodules(SubmoduleWalk.IgnoreSubmoduleMode mode) {
		ignoreSubmoduleMode = mode;
		return this;
	}

	/// <summary>
	/// Show only the status of files which match the given paths. The path must
	/// either name a file or a directory exactly. All paths are always relative
	/// to the repository root. If a directory is specified all files recursively
	/// underneath that directory are matched. If this method is called multiple
	/// times then the status of those files is reported which match at least one
	/// of the given paths. Note that regex expressions or wildcards are not
	/// supported.
	/// </summary>
	/// <param name="path">
	/// repository-relative path of file/directory to show status for
	///            (with <c>/</c> as separator)
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual StatusCommand AddPath(string path) {
		if (paths == null) {
			paths = new ArrayList<string>();
		}
		paths.Add(path);
		return this;
	}

	/// <summary>Returns the paths filtering this status.</summary>
	/// <value>
	/// the paths for which the status is shown or <c>null</c> if
	///         the complete status for the whole repo is shown.
	/// </value>
	public virtual List<string> Paths => paths;

	/// <summary>
	/// Executes the <c>Status</c> command with all the options and parameters
	/// collected by the setter methods of this class. Each instance of this
	/// class should only be used for one invocation of the command. Don't call
	/// this method twice on an instance.
	/// </summary>
	public override Status Call() {
		if (workingTreeIt == null) {
			workingTreeIt = new FileTreeIterator(repo);
		}
		try {
			IndexDiff diff = new IndexDiff(repo, Constants.Head, workingTreeIt);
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
				diff.Diff(progressMonitor, IProgressMonitor.Unknown, IProgressMonitor.Unknown, "");
			}
			//$NON-NLS-1$
			return new Status(diff);
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
	}

	/// <summary>
	/// To set the <see cref="WorkingTreeIterator"/> which
	/// should be used. If this method is not called a standard
	/// <see cref="FileTreeIterator"/> is used.
	/// </summary>
	/// <param name="workingTreeIt">a working tree iterator</param>
	/// <returns><c>this</c></returns>
	public virtual StatusCommand SetWorkingTreeIt(WorkingTreeIterator workingTreeIt) {
		this.workingTreeIt = workingTreeIt;
		return this;
	}

	/// <summary>
	/// To set the <see cref="IProgressMonitor"/> which contains
	/// callback methods to inform you about the progress of this command.
	/// </summary>
	/// <param name="progressMonitor">a <see cref="IProgressMonitor"/> object.</param>
	/// <returns><c>this</c></returns>
	public virtual StatusCommand SetProgressMonitor(IProgressMonitor progressMonitor) {
		this.progressMonitor = progressMonitor;
		return this;
	}
}
