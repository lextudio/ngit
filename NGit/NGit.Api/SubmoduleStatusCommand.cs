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
using SubmoduleStatus = NGit.Submodule.SubmoduleStatus;
using SubmoduleStatusType = NGit.Submodule.SubmoduleStatusType;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;

/// <summary>A class used to execute a submodule status command.</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-submodule.html"/>
public class SubmoduleStatusCommand : GitCommand<Map<string, SubmoduleStatus>> {
	private readonly Collection<string> paths;

	/// <summary>Constructor for SubmoduleStatusCommand.</summary>
	/// <param name="repo">a <see cref="global::NGit.Repository"/> object.</param>
	public SubmoduleStatusCommand(global::NGit.Repository repo) : base(repo) {
		paths = new ArrayList<string>();
	}

	/// <summary>Add repository-relative submodule path to limit status reporting to</summary>
	/// <param name="path">(with <c>/</c> as separator)</param>
	/// <returns>this command</returns>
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
					statuses.Put(status.Path, status);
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
		ObjectId id = generator.ObjectId;
		string path = generator.Path;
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
		using (global::NGit.Repository subRepo = generator.Repository)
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
