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
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using Constants = NGit.Constants;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using ObjectId = NGit.ObjectId;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using Repository = NGit.Repository;
using SubmoduleStatus = NGit.Submodule.SubmoduleStatus;
using SubmoduleStatusType = NGit.Submodule.SubmoduleStatusType;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;

/*
 * A class used to execute a submodule status command.
 *
 * @see <a href=
 *      "http://www.kernel.org/pub/software/scm/git/docs/git-submodule.html"
 *      >Git documentation about submodules</a>
 */
public class SubmoduleStatusCommand : GitCommand<Map<string, SubmoduleStatus>> {
	private readonly Collection<string> paths;

	/*
	 * Constructor for SubmoduleStatusCommand.
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 */
	public SubmoduleStatusCommand(Repository repo) : base(repo) {
		paths = new ArrayList<string>();
	}

	/*
	 * Add repository-relative submodule path to limit status reporting to
	 *
	 * @param path
	 *            (with <code>/</code> as separator)
	 * @return this command
	 */
	public virtual SubmoduleStatusCommand AddPath(string path) {
		paths.Add(path);
		return this;
	}

	public override Map<string, SubmoduleStatus> Call() {
		CheckCallable();
		try {
			using (SubmoduleWalk generator = SubmoduleWalk.ForIndex(repo))
			{
				if (!paths.IsEmpty()) {
					generator.SetFilter(PathFilterGroup.CreateFromStrings(paths));
				}
				Map<string, SubmoduleStatus> statuses = new HashMap<string, SubmoduleStatus>();
				while (generator.Next()) {
					SubmoduleStatus status = GetStatus(generator);
					statuses.Put(status.GetPath(), status);
				}
				return statuses;
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		catch (ConfigInvalidException e) {
			throw new JGitInternalException(e.Message, e);
		}
	}

	private SubmoduleStatus GetStatus(SubmoduleWalk generator) {
		ObjectId id = generator.GetObjectId();
		string path = generator.GetPath();
		// Report missing if no path in .gitmodules file
		if (generator.GetModulesPath() == null) {
			return new SubmoduleStatus(SubmoduleStatusType.MISSING, path, id);
		}
		// Report uninitialized if no URL in config file
		if (generator.GetConfigUrl() == null) {
			return new SubmoduleStatus(SubmoduleStatusType.UNINITIALIZED, path, id);
		}
		// Report uninitialized if no submodule repository
		ObjectId headId = null;
		using (Repository subRepo = generator.GetRepository())
		{
			if (subRepo == null) {
				return new SubmoduleStatus(SubmoduleStatusType.UNINITIALIZED, path, id);
			}
			headId = subRepo.Resolve(Constants.HEAD);
		}
		// Report uninitialized if no HEAD commit in submodule repository
		if (headId == null) {
			return new SubmoduleStatus(SubmoduleStatusType.UNINITIALIZED, path, id, headId);
		}
		// Report checked out if HEAD commit is different than index commit
		if (!headId.Equals(id)) {
			return new SubmoduleStatus(SubmoduleStatusType.REV_CHECKED_OUT, path, id, headId);
		}
		// Report initialized if HEAD commit is the same as the index commit
		return new SubmoduleStatus(SubmoduleStatusType.INITIALIZED, path, id, headId);
	}
}
