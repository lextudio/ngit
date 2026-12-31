/*
 * Copyright (C) 2018, Markus Duft <markus.duft@ssi-schaefer.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs;

using Sharpen;
using ConfigConstants = NGit.ConfigConstants;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using FS = NGit.Util.FS;
using InvalidConfigurationException = NGit.Api.Errors.InvalidConfigurationException;
using LfsFactory = NGit.Util.LfsFactory;
using Repository = NGit.Repository;
using StoredConfig = NGit.StoredConfig;
using SystemReader = NGit.Util.SystemReader;

/// <summary>
/// Installs all required LFS properties for the current user, analogous to 'git
/// lfs install', but defaulting to using JGit builtin hooks.
/// </summary>
public class InstallBuiltinLfsCommand : LfsFactory.ILfsInstallCommand {
	[Sharpen.JavaName("ARGS_USER")] private static readonly string[] ArgsUser = new string[] { "lfs", "install" };

	//$NON-NLS-1$//$NON-NLS-2$
	[Sharpen.JavaName("ARGS_LOCAL")] private static readonly string[] ArgsLocal = new string[] { "lfs", "install", "--local" };

	//$NON-NLS-1$
	private Repository repository;

	/// <exception cref="System.IO.IOException">
	/// if an I/O error occurs while accessing a git config or
	///             executing <c>git lfs install</c> in an external process
	/// </exception>
	/// <exception cref="InvalidConfigurationException">if a git configuration is invalid</exception>
	/// <exception cref="System.Threading.ThreadInterruptedException">
	/// if the current thread is interrupted while waiting for the
	///             <c>git lfs install</c> executed in an external process
	/// </exception>
	public virtual object Call() {
		StoredConfig cfg = null;
		if (repository == null) {
			try {
				cfg = SystemReader.GetInstance().UserConfig;
			}
			catch (ConfigInvalidException e) {
				throw new InvalidConfigurationException(e.Message, e);
			}
		}
		else {
			cfg = repository.GetConfig();
		}
		cfg.SetBoolean(ConfigConstants.ConfigFilterSection, ConfigConstants.ConfigSectionLfs, ConfigConstants.ConfigKeyUsejgitbuiltin, true);
		cfg.SetBoolean(ConfigConstants.ConfigFilterSection, ConfigConstants.ConfigSectionLfs, ConfigConstants.ConfigKeyRequired, true);
		cfg.Save();
		// try to run git lfs install, we really don't care if it is present
		// and/or works here (yet).
		ProcessBuilder builder = FS.Detected.RunInShell("git", repository == null ? ArgsUser : ArgsLocal);
		if (repository != null) {
			builder.Directory(repository.IsBare ? repository.Directory : repository.WorkTree);
		}
		FS.Detected.RunProcess(builder, null, null, (string)(null));
		return null;
	}

	/// <summary>Set the repository to install LFS for</summary>
	/// <param name="repo">
	/// the repository to install LFS into locally instead of the user
	///            configuration
	/// </param>
	/// <returns>this command</returns>
	public virtual LfsFactory.ILfsInstallCommand SetRepository(Repository repo) {
		this.repository = repo;
		return this;
	}
}
