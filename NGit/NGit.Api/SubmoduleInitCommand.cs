/*
 * Copyright (C) 2011, GitHub Inc. and others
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
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using Repository = NGit.Repository;
using StoredConfig = NGit.StoredConfig;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;

/*
 * A class used to execute a submodule init command.
 *
 * This will copy the 'url' and 'update' fields from the working tree
 * .gitmodules file to a repository's config file for each submodule not
 * currently present in the repository's config file.
 *
 * @see <a href=
 *      "http://www.kernel.org/pub/software/scm/git/docs/git-submodule.html"
 *      >Git documentation about submodules</a>
 */
public class SubmoduleInitCommand : GitCommand<Collection<string>> {
	private readonly Collection<string> paths;

	/*
	 * Constructor for SubmoduleInitCommand.
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 */
	public SubmoduleInitCommand(Repository repo) : base(repo) {
		paths = new ArrayList<string>();
	}

	/*
	 * Add repository-relative submodule path to initialize
	 *
	 * @param path
	 *            (with <code>/</code> as separator)
	 * @return this command
	 */
	public virtual SubmoduleInitCommand AddPath(string path) {
		paths.Add(path);
		return this;
	}

	public override Collection<string> Call() {
		CheckCallable();
		try {
			using (SubmoduleWalk generator = SubmoduleWalk.ForIndex(repo))
			{
				if (!paths.IsEmpty()) {
					generator.SetFilter(PathFilterGroup.CreateFromStrings(paths));
				}
				StoredConfig config = repo.GetConfig();
				List<string> initialized = new ArrayList<string>();
				while (generator.Next()) {
					// Ignore entry if URL is already present in config file
					if (generator.GetConfigUrl() != null) {
						continue;
					}
					string path = generator.GetPath();
					string name = generator.GetModuleName();
					// Copy 'url' and 'update' fields from .gitmodules to config
					// file
					string url = generator.GetRemoteUrl();
					string update = generator.GetModulesUpdate();
					if (url != null) {
						config.SetString(ConfigConstants.CONFIG_SUBMODULE_SECTION, name, ConfigConstants.CONFIG_KEY_URL, url);
					}
					if (update != null) {
						config.SetString(ConfigConstants.CONFIG_SUBMODULE_SECTION, name, ConfigConstants.CONFIG_KEY_UPDATE, update);
					}
					if (url != null || update != null) {
						initialized.Add(path);
					}
				}
				// Save repository config if any values were updated
				if (!initialized.IsEmpty()) {
					config.Save();
				}
				return initialized;
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		catch (ConfigInvalidException e) {
			throw new JGitInternalException(e.Message, e);
		}
	}
}
