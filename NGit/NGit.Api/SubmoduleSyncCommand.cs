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
using Constants = NGit.Constants;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using Ref = NGit.Ref;
using Repository = NGit.Repository;
using StoredConfig = NGit.StoredConfig;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;

/*
 * A class used to execute a submodule sync command.
 *
 * This will set the remote URL in a submodule's repository to the current value
 * in the .gitmodules file.
 *
 * @see <a href=
 *      "http://www.kernel.org/pub/software/scm/git/docs/git-submodule.html"
 *      >Git documentation about submodules</a>
 */
public class SubmoduleSyncCommand : GitCommand<Map<string, string>> {
	private readonly Collection<string> paths;

	/*
	 * Constructor for SubmoduleSyncCommand.
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 */
	public SubmoduleSyncCommand(Repository repo) : base(repo) {
		paths = new ArrayList<string>();
	}

	/*
	 * Add repository-relative submodule path to synchronize
	 *
	 * @param path
	 *            (with <code>/</code> as separator)
	 * @return this command
	 */
	public virtual SubmoduleSyncCommand AddPath(string path) {
		paths.Add(path);
		return this;
	}

	/*
	 * Get branch that HEAD currently points to
	 *
	 * @param subRepo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 * @return shortened branch name, null on failures
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	protected internal virtual string GetHeadBranch(Repository subRepo) {
		Ref head = subRepo.ExactRef(Constants.HEAD);
		if (head != null && head.IsSymbolic()) {
			return Repository.ShortenRefName(head.GetLeaf().GetName());
		}
		return null;
	}

	public override Map<string, string> Call() {
		CheckCallable();
		try {
			using (SubmoduleWalk generator = SubmoduleWalk.ForIndex(repo))
			{
				if (!paths.IsEmpty()) {
					generator.SetFilter(PathFilterGroup.CreateFromStrings(paths));
				}
				Map<string, string> synced = new HashMap<string, string>();
				StoredConfig config = repo.GetConfig();
				while (generator.Next()) {
					string remoteUrl = generator.GetRemoteUrl();
					if (remoteUrl == null) {
						continue;
					}
					string path = generator.GetPath();
					config.SetString(ConfigConstants.CONFIG_SUBMODULE_SECTION, path, ConfigConstants.CONFIG_KEY_URL, remoteUrl);
					synced.Put(path, remoteUrl);
					using (Repository subRepo = generator.GetRepository())
					{
						if (subRepo == null) {
							continue;
						}
						StoredConfig subConfig;
						string branch;
						subConfig = subRepo.GetConfig();
						// Get name of remote associated with current branch and
						// fall back to default remote name as last resort
						branch = GetHeadBranch(subRepo);
						string remote = null;
						if (branch != null) {
							remote = subConfig.GetString(ConfigConstants.CONFIG_BRANCH_SECTION, branch, ConfigConstants.CONFIG_KEY_REMOTE);
						}
						if (remote == null) {
							remote = Constants.DEFAULT_REMOTE_NAME;
						}
						subConfig.SetString(ConfigConstants.CONFIG_REMOTE_SECTION, remote, ConfigConstants.CONFIG_KEY_URL, remoteUrl);
						subConfig.Save();
					}
				}
				if (!synced.IsEmpty()) {
					config.Save();
				}
				return synced;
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
