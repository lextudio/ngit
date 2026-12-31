/*
 * Copyright (C) 2010, Mathias Kinzler <mathias.kinzler@sap.com>
 * Copyright (C) 2010, 2023 Chris Aniszczyk <caniszczyk@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using CannotDeleteCurrentBranchException = NGit.Api.Errors.CannotDeleteCurrentBranchException;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using GitAPIException = NGit.Api.Errors.GitAPIException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NotMergedException = NGit.Api.Errors.NotMergedException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using Ref = NGit.Ref;
using RefUpdate = NGit.RefUpdate;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using StoredConfig = NGit.StoredConfig;

/// <summary>
/// Used to delete one or several branches.
///
/// The result of <c>call()</c> is a list with the (full) names of the deleted
/// branches.
///
/// Note that we don't have a setter corresponding to the -r option; remote
/// tracking branches are simply deleted just like local branches.
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-branch.html"/>
public class DeleteBranchCommand : GitCommand<List<string>> {
	private readonly Set<string> branchNames = new HashSet<string>();

	private global::NGit.ProgressMonitor monitor = NullProgressMonitor.INSTANCE;

	private bool force;

	/// <summary>Constructor for DeleteBranchCommand</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal DeleteBranchCommand(global::NGit.Repository repo) : base(repo) {
	}

	public override List<string> Call() {
		CheckCallable();
		List<string> result = new ArrayList<string>();
		Set<string> shortNames = new HashSet<string>();
		if (branchNames.IsEmpty()) {
			return result;
		}
		System.Exception error = null;
		try {
			DeleteBranches(result, shortNames);
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			error = e;
		}
		monitor.BeginTask(JGitText.Get().updatingConfig, 1);
		try {
			UpdateConfig(shortNames, error);
		}
		finally {
			monitor.Update(1);
			monitor.EndTask();
		}
		return result;
	}

	private void DeleteBranches(List<string> result, Set<string> shortNames) {
		try {
			string currentBranch = repo.FullBranch;
			if (!force) {
				// check if the branches to be deleted
				// are all merged into the current branch
				using (RevWalk walk = new RevWalk(repo))
				{
					RevCommit tip = walk.ParseCommit(repo.Resolve(Constants.HEAD));
					foreach (string branchName in branchNames) {
						if (branchName == null) {
							continue;
						}
						Ref currentRef = repo.FindRef(branchName);
						if (currentRef == null) {
							continue;
						}
						RevCommit @base = walk.ParseCommit(repo.Resolve(branchName));
						if (!walk.IsMergedInto(@base, tip)) {
							throw new NotMergedException();
						}
					}
				}
			}
			SetCallable(false);
			monitor.Start(2);
			monitor.BeginTask(JGitText.Get().deletingBranches, branchNames.Size());
			try {
				foreach (string branchName in branchNames) {
					if (branchName == null) {
						monitor.Update(1);
						continue;
					}
					Ref currentRef = repo.FindRef(branchName);
					if (currentRef == null) {
						monitor.Update(1);
						continue;
					}
					string fullName = currentRef.Name;
					if (fullName.Equals(currentBranch)) {
						throw new CannotDeleteCurrentBranchException(MessageFormat.Format(JGitText.Get().cannotDeleteCheckedOutBranch, branchName));
					}
					RefUpdate update = repo.UpdateRef(fullName);
					update.SetRefLogMessage("branch deleted", false);
					//$NON-NLS-1$
					update.IsForceUpdate = true;
					RefUpdate.Result deleteResult = update.Delete();
					switch (deleteResult.Ordinal()) {
					case 8 /* IO_FAILURE */:
					case 1 /* LOCK_FAILURE */:
					case 6 /* REJECTED */:
						throw new JGitInternalException(MessageFormat.Format(JGitText.Get().deleteBranchUnexpectedResult, deleteResult.Name()));
					default:
						result.Add(fullName);
						if (fullName.StartsWithOrdinal(Constants.R_HEADS)) {
							shortNames.Add(fullName.Substring(Constants.R_HEADS.Length));
						}
						break;
					}
					monitor.Update(1);
					if (monitor.IsCancelled) {
						break;
					}
				}
			}
			finally {
				monitor.EndTask();
			}
		}
		catch (System.IO.IOException ioe) {
			throw new JGitInternalException(ioe.Message, ioe);
		}
	}

	private void UpdateConfig(Set<string> shortNames, System.Exception error) {
		System.IO.IOException configError = null;
		if (!shortNames.IsEmpty()) {
			try {
				// Remove upstream configurations if any
				StoredConfig cfg = repo.GetConfig();
				bool changed = false;
				foreach (string branchName in shortNames) {
					changed |= cfg.RemoveSection(ConfigConstants.CONFIG_BRANCH_SECTION, branchName);
				}
				if (changed) {
					cfg.Save();
				}
			}
			catch (System.IO.IOException e) {
				configError = e;
			}
		}
		if (error == null) {
			if (configError != null) {
				throw new JGitInternalException(configError.Message, configError);
			}
		}
		else if (error is GitAPIException) {
			if (configError != null) {
				error.AddSuppressed(configError);
			}
			throw (GitAPIException)error;
		}
		else if (Sharpen.Throwables.IsRuntime(error)) {
			if (configError != null) {
				error.AddSuppressed(configError);
			}
			throw (System.Exception)error;
		}
		else {
			JGitInternalException @internal = new JGitInternalException(error.Message, error);
			if (configError != null) {
				@internal.AddSuppressed(configError);
			}
			throw @internal;
		}
	}

	/// <summary>Set the names of the branches to delete</summary>
	/// <param name="branchnames">
	/// the names of the branches to delete; if not set, this will do
	///            nothing; invalid branch names will simply be ignored
	/// </param>
	/// <returns>this instance</returns>
	public virtual DeleteBranchCommand SetBranchNames(params string[] branchnames) {
		CheckCallable();
		this.branchNames.Clear();
		this.branchNames.AddAll(Arrays.AsList<string>(branchnames));
		return this;
	}

	/// <summary>Sets the names of the branches to delete</summary>
	/// <param name="branchNames">
	/// the names of the branches to delete; if not set, this will do
	///            nothing; invalid branch names will simply be ignored
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual DeleteBranchCommand SetBranchNames(Collection<string> branchNames) {
		CheckCallable();
		this.branchNames.Clear();
		this.branchNames.AddAll(branchNames);
		return this;
	}

	/// <summary>Set whether to forcefully delete branches</summary>
	/// <param name="force">
	/// <c>true</c> corresponds to the -D option,
	///            <c>false</c> to the -d option (default)
	///            if <c>false</c> a check will be performed whether the
	///            branch to be deleted is already merged into the current branch
	///            and deletion will be refused in this case
	/// </param>
	/// <returns>this instance</returns>
	public virtual DeleteBranchCommand SetForce(bool force) {
		CheckCallable();
		this.force = force;
		return this;
	}

	/// <summary>Retrieves the progress monitor.</summary>
	/// <value>the <see cref="global::NGit.ProgressMonitor"/> for the delete operation</value>
	public virtual global::NGit.ProgressMonitor ProgressMonitor => monitor;

	/// <summary>
	/// Sets the progress monitor associated with the delete operation. By
	/// default, this is set to <c>NullProgressMonitor</c>
	/// </summary>
	/// <seealso cref="NullProgressMonitor"/>
	/// <param name="monitor">a <see cref="global::NGit.ProgressMonitor"/></param>
	/// <returns><c>this</c></returns>
	public virtual DeleteBranchCommand SetProgressMonitor(global::NGit.ProgressMonitor monitor) {
		CheckCallable();
		if (monitor == null) {
			monitor = NullProgressMonitor.INSTANCE;
		}
		this.monitor = monitor;
		return this;
	}
}
