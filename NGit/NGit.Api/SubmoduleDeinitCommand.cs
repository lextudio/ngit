/*
 * Copyright (C) 2017, Two Sigma Open Source and others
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
using FileUtils = NGit.Util.FileUtils;
using GitAPIException = NGit.Api.Errors.GitAPIException;
using IRef = NGit.IRef;
using InvalidConfigurationException = NGit.Api.Errors.InvalidConfigurationException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using ObjectId = NGit.ObjectId;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using RevCommit = NGit.Revwalk.RevCommit;
using RevTree = NGit.Revwalk.RevTree;
using RevWalk = NGit.Revwalk.RevWalk;
using StoredConfig = NGit.StoredConfig;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;

/// <summary>A class used to execute a submodule deinit command.</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-submodule.html"/>
/// <remarks>
/// This will remove the module(s) from the working tree, but won't affect
/// .git/modules.
/// </remarks>
public class SubmoduleDeinitCommand : GitCommand<Collection<SubmoduleDeinitResult>> {
	private readonly Collection<string> paths;

	private bool force;

	/// <summary>Constructor of SubmoduleDeinitCommand</summary>
	/// <param name="repo">repository this command works on</param>
	public SubmoduleDeinitCommand(global::NGit.Repository repo) : base(repo) {
		paths = new ArrayList<string>();
	}

	/// <returns>the set of repositories successfully deinitialized.</returns>
	/// <exception cref="SubmoduleDeinitCommand.NoSuchSubmoduleException">
	/// if any of the submodules which we might want to deinitialize
	///             don't exist
	/// </exception>
	public override Collection<SubmoduleDeinitResult> Call() {
		CheckCallable();
		try {
			if (paths.IsEmpty()) {
				return Collections.EmptyList<SubmoduleDeinitResult>();
			}
			foreach (string path in paths) {
				if (!SubmoduleExists(path)) {
					throw new SubmoduleDeinitCommand.NoSuchSubmoduleException(path);
				}
			}
			List<SubmoduleDeinitResult> results = new ArrayList<SubmoduleDeinitResult>(paths.Size());
			using (RevWalk revWalk = new RevWalk(repo))
			using (SubmoduleWalk generator = SubmoduleWalk.ForIndex(repo))
			{
				generator.SetFilter(PathFilterGroup.CreateFromStrings(paths));
				StoredConfig config = repo.GetConfig();
				while (generator.Next()) {
					string path = generator.Path;
					string name = generator.GetModuleName();
					SubmoduleDeinitCommand.SubmoduleDeinitStatus status = CheckDirty(revWalk, path);
					switch (status.Ordinal()) {
					case 1 /* SUCCESS */:
						Deinit(path);
						break;
					case 0 /* ALREADY_DEINITIALIZED */:
						break;
					case 3 /* DIRTY */:
						if (force) {
							Deinit(path);
							status = SubmoduleDeinitCommand.SubmoduleDeinitStatus.Forced;
						}
						break;
					default:
						throw new JGitInternalException(MessageFormat.Format(JGitText.Get().unexpectedSubmoduleStatus, status));
					}
					config.UnsetSection(ConfigConstants.ConfigSubmoduleSection, name);
					results.Add(new SubmoduleDeinitResult(path, status));
				}
			}
			return results;
		}
		catch (ConfigInvalidException e) {
			throw new InvalidConfigurationException(e.Message, e);
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
	}

	/// <summary>
	/// Recursively delete the *contents* of path, but leave path as an empty
	/// directory
	/// </summary>
	/// <param name="path">the path to clean</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private void Deinit(string path) {
		File dir = new File(repo.WorkTree, path);
		if (!dir.IsDirectory()) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().expectedDirectoryNotSubmodule, path));
		}
		File[] ls = dir.ListFiles();
		if (ls != null) {
			foreach (File f in ls) {
				FileUtils.Delete(f, FileUtils.Recursive);
			}
		}
	}

	/// <summary>
	/// Check if a submodule is dirty. A submodule is dirty if there are local
	/// changes to the submodule relative to its HEAD, including untracked files.
	/// It is also dirty if the HEAD of the submodule does not match the value in
	/// the parent repo's index or HEAD.
	/// </summary>
	/// <param name="revWalk">used to walk commit graph</param>
	/// <param name="path">path of the submodule</param>
	/// <returns>status of the command</returns>
	/// <exception cref="GitAPIException">if JGit API failed</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private SubmoduleDeinitCommand.SubmoduleDeinitStatus CheckDirty(RevWalk revWalk, string path) {
		IRef head = repo.ExactRef("HEAD");
		//$NON-NLS-1$
		if (head == null) {
			throw new NoHeadException(JGitText.Get().invalidRepositoryStateNoHead);
		}
		RevCommit headCommit = revWalk.ParseCommit(head.ObjectId);
		RevTree tree = headCommit.Tree;
		ObjectId submoduleHead;
		using (SubmoduleWalk w = SubmoduleWalk.ForPath(repo, tree, path))
		{
			submoduleHead = w.Head;
			if (submoduleHead == null) {
				// The submodule is not checked out.
				return SubmoduleDeinitCommand.SubmoduleDeinitStatus.AlreadyDeinitialized;
			}
			if (!submoduleHead.Equals(w.ObjectId)) {
				// The submodule's current HEAD doesn't match the value in the
				// outer repo's HEAD.
				return SubmoduleDeinitCommand.SubmoduleDeinitStatus.Dirty;
			}
		}
		using (SubmoduleWalk w = SubmoduleWalk.ForIndex(repo))
		{
			if (!w.Next()) {
				// The submodule does not exist in the index (shouldn't happen
				// since we check this earlier)
				return SubmoduleDeinitCommand.SubmoduleDeinitStatus.Dirty;
			}
			if (!submoduleHead.Equals(w.ObjectId)) {
				// The submodule's current HEAD doesn't match the value in the
				// outer repo's index.
				return SubmoduleDeinitCommand.SubmoduleDeinitStatus.Dirty;
			}
			using (global::NGit.Repository submoduleRepo = w.Repository)
			{
				Status status = Git.Wrap(submoduleRepo).Status().Call();
				return status.IsClean ? SubmoduleDeinitCommand.SubmoduleDeinitStatus.Success : SubmoduleDeinitCommand.SubmoduleDeinitStatus.Dirty;
			}
		}
	}

	/// <summary>
	/// Check if this path is a submodule by checking the index, which is what
	/// git submodule deinit checks.
	/// </summary>
	/// <param name="path">path of the submodule</param>
	/// <returns>
	/// <c>true</c> if path exists and is a submodule in index,
	///         <c>false</c> otherwise
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private bool SubmoduleExists(string path) {
		TreeFilter filter = PathFilter.Create(path);
		using (SubmoduleWalk w = SubmoduleWalk.ForIndex(repo))
		{
			return w.SetFilter(filter).Next();
		}
	}

	/// <summary>Add repository-relative submodule path to deinitialize</summary>
	/// <param name="path">(with <c>/</c> as separator)</param>
	/// <returns>this command</returns>
	public virtual SubmoduleDeinitCommand AddPath(string path) {
		paths.Add(path);
		return this;
	}

	/// <summary>
	/// If <c>true</c>, call() will deinitialize modules with local changes;
	/// else it will refuse to do so.
	/// </summary>
	/// <param name="force">execute the command forcefully if there are local modifications</param>
	/// <returns><c>this</c></returns>
	public virtual SubmoduleDeinitCommand SetForce(bool force) {
		this.force = force;
		return this;
	}

	/// <summary>
	/// The user tried to deinitialize a submodule that doesn't exist in the
	/// index.
	/// </summary>
	public class NoSuchSubmoduleException : GitAPIException {
		/// <summary>Constructor of NoSuchSubmoduleException</summary>
		/// <param name="path">path of non-existing submodule</param>
		public NoSuchSubmoduleException(string path) : base(MessageFormat.Format(JGitText.Get().noSuchSubmodule, path)) {
		}
	}

	/// <summary>The effect of a submodule deinit command for a given path</summary>
	public class SubmoduleDeinitStatus : Sharpen.Enum {
		/// <summary>The submodule was not initialized in the first place</summary>
		[Sharpen.JavaName("ALREADY_DEINITIALIZED")] public static readonly SubmoduleDeinitStatus AlreadyDeinitialized = (SubmoduleDeinitStatus)new SubmoduleDeinitStatus().Init("ALREADY_DEINITIALIZED", 0);

		/// <summary>The submodule was deinitialized</summary>
		[Sharpen.JavaName("SUCCESS")] public static readonly SubmoduleDeinitStatus Success = (SubmoduleDeinitStatus)new SubmoduleDeinitStatus().Init("SUCCESS", 1);

		/// <summary>The submodule had local changes, but was deinitialized successfully</summary>
		[Sharpen.JavaName("FORCED")] public static readonly SubmoduleDeinitStatus Forced = (SubmoduleDeinitStatus)new SubmoduleDeinitStatus().Init("FORCED", 2);

		/// <summary>The submodule had local changes and force was false</summary>
		[Sharpen.JavaName("DIRTY")] public static readonly SubmoduleDeinitStatus Dirty = (SubmoduleDeinitStatus)new SubmoduleDeinitStatus().Init("DIRTY", 3);

		private static readonly SubmoduleDeinitStatus[] values_ = { AlreadyDeinitialized, Success, Forced, Dirty };

		public static SubmoduleDeinitStatus[] Values() {
			return (SubmoduleDeinitStatus[])values_.Clone();
		}

		public static SubmoduleDeinitStatus ValueOf(string name) {
			return (SubmoduleDeinitStatus)Sharpen.Enum.ValueOf(typeof(SubmoduleDeinitStatus), name);
		}
	}
}
