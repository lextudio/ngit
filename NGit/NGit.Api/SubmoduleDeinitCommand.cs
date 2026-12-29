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
using InvalidConfigurationException = NGit.Api.Errors.InvalidConfigurationException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using ObjectId = NGit.ObjectId;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using Ref = NGit.Ref;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevTree = NGit.Revwalk.RevTree;
using RevWalk = NGit.Revwalk.RevWalk;
using StoredConfig = NGit.StoredConfig;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;

/*
 * A class used to execute a submodule deinit command.
 * <p>
 * This will remove the module(s) from the working tree, but won't affect
 * .git/modules.
 *
 * @since 4.10
 * @see <a href=
 *      "http://www.kernel.org/pub/software/scm/git/docs/git-submodule.html"
 *      >Git documentation about submodules</a>
 */
public class SubmoduleDeinitCommand : GitCommand<Collection<SubmoduleDeinitResult>> {
	private readonly Collection<string> paths;

	private bool force;

	/*
	 * Constructor of SubmoduleDeinitCommand
	 *
	 * @param repo
	 *            repository this command works on
	 */
	public SubmoduleDeinitCommand(Repository repo) : base(repo) {
		paths = new ArrayList<string>();
	}

	/*
	 * {@inheritDoc}
	 *
	 * @return the set of repositories successfully deinitialized.
	 * @throws NoSuchSubmoduleException
	 *             if any of the submodules which we might want to deinitialize
	 *             don't exist
	 */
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
					string path = generator.GetPath();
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
							status = SubmoduleDeinitCommand.SubmoduleDeinitStatus.FORCED;
						}
						break;
					default:
						throw new JGitInternalException(MessageFormat.Format(JGitText.Get().unexpectedSubmoduleStatus, status));
					}
					config.UnsetSection(ConfigConstants.CONFIG_SUBMODULE_SECTION, name);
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

	/*
	 * Recursively delete the *contents* of path, but leave path as an empty
	 * directory
	 *
	 * @param path
	 *            the path to clean
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private void Deinit(string path) {
		File dir = new File(repo.GetWorkTree(), path);
		if (!dir.IsDirectory()) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().expectedDirectoryNotSubmodule, path));
		}
		File[] ls = dir.ListFiles();
		if (ls != null) {
			foreach (File f in ls) {
				FileUtils.Delete(f, FileUtils.RECURSIVE);
			}
		}
	}

	/*
	 * Check if a submodule is dirty. A submodule is dirty if there are local
	 * changes to the submodule relative to its HEAD, including untracked files.
	 * It is also dirty if the HEAD of the submodule does not match the value in
	 * the parent repo's index or HEAD.
	 *
	 * @param revWalk
	 *            used to walk commit graph
	 * @param path
	 *            path of the submodule
	 * @return status of the command
	 * @throws GitAPIException
	 *             if JGit API failed
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private SubmoduleDeinitCommand.SubmoduleDeinitStatus CheckDirty(RevWalk revWalk, string path) {
		Ref head = repo.ExactRef("HEAD");
		//$NON-NLS-1$
		if (head == null) {
			throw new NoHeadException(JGitText.Get().invalidRepositoryStateNoHead);
		}
		RevCommit headCommit = revWalk.ParseCommit(head.GetObjectId());
		RevTree tree = headCommit.GetTree();
		ObjectId submoduleHead;
		using (SubmoduleWalk w = SubmoduleWalk.ForPath(repo, tree, path))
		{
			submoduleHead = w.GetHead();
			if (submoduleHead == null) {
				// The submodule is not checked out.
				return SubmoduleDeinitCommand.SubmoduleDeinitStatus.ALREADY_DEINITIALIZED;
			}
			if (!submoduleHead.Equals(w.GetObjectId())) {
				// The submodule's current HEAD doesn't match the value in the
				// outer repo's HEAD.
				return SubmoduleDeinitCommand.SubmoduleDeinitStatus.DIRTY;
			}
		}
		using (SubmoduleWalk w = SubmoduleWalk.ForIndex(repo))
		{
			if (!w.Next()) {
				// The submodule does not exist in the index (shouldn't happen
				// since we check this earlier)
				return SubmoduleDeinitCommand.SubmoduleDeinitStatus.DIRTY;
			}
			if (!submoduleHead.Equals(w.GetObjectId())) {
				// The submodule's current HEAD doesn't match the value in the
				// outer repo's index.
				return SubmoduleDeinitCommand.SubmoduleDeinitStatus.DIRTY;
			}
			using (Repository submoduleRepo = w.GetRepository())
			{
				Status status = Git.Wrap(submoduleRepo).Status().Call();
				return status.IsClean() ? SubmoduleDeinitCommand.SubmoduleDeinitStatus.SUCCESS : SubmoduleDeinitCommand.SubmoduleDeinitStatus.DIRTY;
			}
		}
	}

	/*
	 * Check if this path is a submodule by checking the index, which is what
	 * git submodule deinit checks.
	 *
	 * @param path
	 *            path of the submodule
	 *
	 * @return {@code true} if path exists and is a submodule in index,
	 *         {@code false} otherwise
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private bool SubmoduleExists(string path) {
		TreeFilter filter = PathFilter.Create(path);
		using (SubmoduleWalk w = SubmoduleWalk.ForIndex(repo))
		{
			return w.SetFilter(filter).Next();
		}
	}

	/*
	 * Add repository-relative submodule path to deinitialize
	 *
	 * @param path
	 *            (with <code>/</code> as separator)
	 * @return this command
	 */
	public virtual SubmoduleDeinitCommand AddPath(string path) {
		paths.Add(path);
		return this;
	}

	/*
	 * If {@code true}, call() will deinitialize modules with local changes;
	 * else it will refuse to do so.
	 *
	 * @param force
	 *            execute the command forcefully if there are local modifications
	 * @return {@code this}
	 */
	public virtual SubmoduleDeinitCommand SetForce(bool force) {
		this.force = force;
		return this;
	}

	/*
	 * The user tried to deinitialize a submodule that doesn't exist in the
	 * index.
	 */
	public class NoSuchSubmoduleException : GitAPIException {
		/*
		 * Constructor of NoSuchSubmoduleException
		 *
		 * @param path
		 *            path of non-existing submodule
		 */
		public NoSuchSubmoduleException(string path) : base(MessageFormat.Format(JGitText.Get().noSuchSubmodule, path)) {
		}
	}

	/*
	 * The effect of a submodule deinit command for a given path
	 */
	public class SubmoduleDeinitStatus : Sharpen.Enum {
		/*
		 * The submodule was not initialized in the first place
		 */
		public static readonly SubmoduleDeinitStatus ALREADY_DEINITIALIZED = (SubmoduleDeinitStatus)new SubmoduleDeinitStatus().Init("ALREADY_DEINITIALIZED", 0);

		/*
		 * The submodule was deinitialized
		 */
		public static readonly SubmoduleDeinitStatus SUCCESS = (SubmoduleDeinitStatus)new SubmoduleDeinitStatus().Init("SUCCESS", 1);

		/*
		 * The submodule had local changes, but was deinitialized successfully
		 */
		public static readonly SubmoduleDeinitStatus FORCED = (SubmoduleDeinitStatus)new SubmoduleDeinitStatus().Init("FORCED", 2);

		/*
		 * The submodule had local changes and force was false
		 */
		public static readonly SubmoduleDeinitStatus DIRTY = (SubmoduleDeinitStatus)new SubmoduleDeinitStatus().Init("DIRTY", 3);

		private static readonly SubmoduleDeinitStatus[] values_ = { ALREADY_DEINITIALIZED, SUCCESS, FORCED, DIRTY };

		public static SubmoduleDeinitStatus[] Values() {
			return (SubmoduleDeinitStatus[])values_.Clone();
		}

		public static SubmoduleDeinitStatus ValueOf(string name) {
			return (SubmoduleDeinitStatus)Sharpen.Enum.ValueOf(typeof(SubmoduleDeinitStatus), name);
		}
	}
}
