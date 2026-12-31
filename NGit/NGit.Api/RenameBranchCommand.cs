/*
 * Copyright (C) 2010, Mathias Kinzler <mathias.kinzler@sap.com>
 * Copyright (C) 2010, Chris Aniszczyk <caniszczyk@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using DetachedHeadException = NGit.Api.Errors.DetachedHeadException;
using InvalidRefNameException = NGit.Api.Errors.InvalidRefNameException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using ObjectId = NGit.ObjectId;
using Ref = NGit.Ref;
using RefAlreadyExistsException = NGit.Api.Errors.RefAlreadyExistsException;
using RefNotFoundException = NGit.Api.Errors.RefNotFoundException;
using RefRename = NGit.RefRename;
using RefUpdate = NGit.RefUpdate;
using StoredConfig = NGit.StoredConfig;

/// <summary>Used to rename branches.</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-branch.html"/>
public class RenameBranchCommand : GitCommand<Ref> {
	private string oldName;

	private string newName;

	/// <summary>Constructor for RenameBranchCommand.</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal RenameBranchCommand(global::NGit.Repository repo) : base(repo) {
	}

	public override Ref Call() {
		CheckCallable();
		if (newName == null) {
			throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().branchNameInvalid, "<null>"));
			//$NON-NLS-1$
		}
		try {
			string fullOldName;
			string fullNewName;
			if (oldName != null) {
				// Don't just rely on findRef -- if there are local and remote
				// branches with the same name, and oldName is a short name, it
				// does not uniquely identify the ref and we might end up
				// renaming the wrong branch or finding a tag instead even
				// if a unique branch for the name exists!
				//
				// OldName may be a either a short or a full name.
				Ref @ref = repo.ExactRef(oldName);
				if (@ref == null) {
					@ref = repo.ExactRef(Constants.R_HEADS + oldName);
					Ref ref2 = repo.ExactRef(Constants.R_REMOTES + oldName);
					if (@ref != null && ref2 != null) {
						throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().renameBranchFailedAmbiguous, oldName, @ref.Name, ref2.Name));
					}
					else if (@ref == null) {
						if (ref2 != null) {
							@ref = ref2;
						}
						else {
							throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().refNotResolved, oldName));
						}
					}
				}
				fullOldName = @ref.Name;
			}
			else {
				fullOldName = repo.FullBranch;
				if (fullOldName == null) {
					throw new NoHeadException(JGitText.Get().invalidRepositoryStateNoHead);
				}
				if (ObjectId.IsId(fullOldName)) {
					throw new DetachedHeadException();
				}
			}
			if (fullOldName.StartsWithOrdinal(Constants.R_REMOTES)) {
				fullNewName = Constants.R_REMOTES + newName;
			}
			else if (fullOldName.StartsWithOrdinal(Constants.R_HEADS)) {
				fullNewName = Constants.R_HEADS + newName;
			}
			else {
				throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().renameBranchFailedNotABranch, fullOldName));
			}
			if (!global::NGit.Repository.IsValidRefName(fullNewName)) {
				throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().branchNameInvalid, fullNewName));
			}
			if (repo.ExactRef(fullNewName) != null) {
				throw new RefAlreadyExistsException(MessageFormat.Format(JGitText.Get().refAlreadyExists1, fullNewName));
			}
			RefRename rename = repo.RenameRef(fullOldName, fullNewName);
			RefUpdate.Result renameResult = rename.Rename();
			SetCallable(false);
			if (RefUpdate.Result.RENAMED != renameResult) {
				throw new JGitInternalException(MessageFormat.Format(JGitText.Get().renameBranchUnexpectedResult, renameResult.Name()));
			}
			if (fullNewName.StartsWithOrdinal(Constants.R_HEADS)) {
				string shortOldName = fullOldName.Substring(Constants.R_HEADS.Length);
				StoredConfig repoConfig = repo.GetConfig();
				// Copy all configuration values over to the new branch
				foreach (string name in repoConfig.GetNames(ConfigConstants.CONFIG_BRANCH_SECTION, shortOldName)) {
					string[] values = repoConfig.GetStringList(ConfigConstants.CONFIG_BRANCH_SECTION, shortOldName, name);
					if (values.Length == 0) {
						continue;
					}
					// Keep any existing values already configured for the
					// new branch name
					string[] existing = repoConfig.GetStringList(ConfigConstants.CONFIG_BRANCH_SECTION, newName, name);
					if (existing.Length > 0) {
						string[] newValues = new string[values.Length + existing.Length];
						JavaSystem.Arraycopy(existing, 0, newValues, 0, existing.Length);
						JavaSystem.Arraycopy(values, 0, newValues, existing.Length, values.Length);
						values = newValues;
					}
					repoConfig.SetStringList(ConfigConstants.CONFIG_BRANCH_SECTION, newName, name, Arrays.AsList<string>(values));
				}
				repoConfig.UnsetSection(ConfigConstants.CONFIG_BRANCH_SECTION, shortOldName);
				repoConfig.Save();
			}
			Ref resultRef = repo.ExactRef(fullNewName);
			if (resultRef == null) {
				throw new JGitInternalException(JGitText.Get().renameBranchFailedUnknownReason);
			}
			return resultRef;
		}
		catch (System.IO.IOException ioe) {
			throw new JGitInternalException(ioe.Message, ioe);
		}
	}

	/// <summary>Sets the new short name of the branch.</summary>
	/// <param name="newName">the new name</param>
	/// <returns>this instance</returns>
	/// <remarks>
	/// The full name is constructed using the prefix of the branch to be renamed
	/// defined by either <see cref="RenameBranchCommand.SetOldName"/> or HEAD. If that old branch
	/// is a local branch, the renamed branch also will be, and if the old branch
	/// is a remote branch, so will be the renamed branch.
	/// </remarks>
	public virtual RenameBranchCommand SetNewName(string newName) {
		CheckCallable();
		this.newName = newName;
		return this;
	}

	/// <summary>Sets the old name of the branch.</summary>
	/// <param name="oldName">
	/// the name of the branch to rename; if not set, the currently
	///            checked out branch (if any) will be renamed
	/// </param>
	/// <returns>this instance</returns>
	/// <remarks>
	/// <c>oldName</c> may be a short or a full name. Using a full name is
	/// recommended to unambiguously identify the branch to be renamed.
	/// </remarks>
	public virtual RenameBranchCommand SetOldName(string oldName) {
		CheckCallable();
		this.oldName = oldName;
		return this;
	}
}
