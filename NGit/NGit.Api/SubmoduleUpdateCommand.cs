/*
 * Copyright (C) 2011, GitHub Inc.
 * Copyright (C) 2016, Laurent Delaigue <laurent.delaigue@obeo.fr> and others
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
using DirCacheCheckout = NGit.Dircache.DirCacheCheckout;
using FetchResult = NGit.Transport.FetchResult;
using FileUtils = NGit.Util.FileUtils;
using IProgressMonitor = NGit.IProgressMonitor;
using InvalidConfigurationException = NGit.Api.Errors.InvalidConfigurationException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using LockFile = NGit.Internal.Storage.File.LockFile;
using MergeStrategy = NGit.Merge.MergeStrategy;
using NullProgressMonitor = NGit.NullProgressMonitor;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using RefUpdate = NGit.RefUpdate;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using SubmoduleValidator = NGit.Internal.Submodule.SubmoduleValidator;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;

/// <summary>A class used to execute a submodule update command.</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-submodule.html"/>
public class SubmoduleUpdateCommand : TransportCommand<SubmoduleUpdateCommand, Collection<string>> {
	private IProgressMonitor monitor;

	private readonly Collection<string> paths;

	private MergeStrategy strategy = MergeStrategy.Recursive;

	private CloneCommand.ICallback callback;

	private FetchCommand.ICallback fetchCallback;

	private bool fetch = false;

	private bool clonedRestored;

	/// <summary>Constructor for SubmoduleUpdateCommand.</summary>
	/// <param name="repo">a <see cref="global::NGit.Repository"/> object.</param>
	public SubmoduleUpdateCommand(global::NGit.Repository repo) : base(repo) {
		paths = new ArrayList<string>();
	}

	/// <summary>
	/// The progress monitor associated with the clone operation. By default,
	/// this is set to <c>NullProgressMonitor</c>
	/// </summary>
	/// <seealso cref="NullProgressMonitor"/>
	/// <param name="monitor">a <see cref="IProgressMonitor"/> object.</param>
	/// <returns>this command</returns>
	public virtual SubmoduleUpdateCommand SetProgressMonitor(IProgressMonitor monitor) {
		this.monitor = monitor;
		return this;
	}

	/// <summary>
	/// Whether to fetch the submodules before we update them. By default, this
	/// is set to <c>false</c>
	/// </summary>
	/// <param name="fetch">whether to fetch the submodules before we update them</param>
	/// <returns>this command</returns>
	public virtual SubmoduleUpdateCommand SetFetch(bool fetch) {
		this.fetch = fetch;
		return this;
	}

	/// <summary>Add repository-relative submodule path to initialize</summary>
	/// <param name="path">(with <c>/</c> as separator)</param>
	/// <returns>this command</returns>
	public virtual SubmoduleUpdateCommand AddPath(string path) {
		paths.Add(path);
		return this;
	}

	private static bool SubmoduleExists(File gitDir) {
		if (gitDir != null && gitDir.IsDirectory()) {
			File[] files = gitDir.ListFiles();
			return files != null && files.Length != 0;
		}
		return false;
	}

	private static void RestoreSubmodule(File gitDir, File workingTree) {
		LockFile dotGitLock = new LockFile(new File(workingTree, Constants.DotGit));
		if (dotGitLock.Lock()) {
			string content = Constants.Gitdir + GetRelativePath(gitDir, workingTree);
			dotGitLock.Write(Constants.Encode(content));
			dotGitLock.Commit();
		}
	}

	private static string GetRelativePath(File gitDir, File workingTree) {
		File relPath;
		try {
			relPath = workingTree.ToPath().Relativize(gitDir.ToPath()).ToFile();
		}
		catch (System.ArgumentException e) {
			relPath = gitDir;
		}
		return FileUtils.PathToString(relPath);
	}

	private string DetermineUpdateMode(string mode) {
		if (clonedRestored) {
			return ConfigConstants.ConfigKeyCheckout;
		}
		return mode;
	}

	private global::NGit.Repository GetOrCloneSubmodule(SubmoduleWalk generator, string url) {
		global::NGit.Repository repository = generator.Repository;
		bool restored = false;
		bool cloned = false;
		if (repository == null) {
			File gitDir = new File(new File(repo.CommonDirectory, Constants.Modules), generator.Path);
			if (SubmoduleExists(gitDir)) {
				RestoreSubmodule(gitDir, generator.Directory);
				restored = true;
				clonedRestored = true;
				repository = generator.Repository;
			}
			else {
				if (callback != null) {
					callback.CloningSubmodule(generator.Path);
				}
				CloneCommand clone = Git.CloneRepository();
				Configure<CloneCommand, Git>(clone);
				clone.SetURI(url);
				clone.SetDirectory(generator.Directory);
				clone.SetGitDir(gitDir);
				clone.SetRelativePaths(true);
				if (monitor != null) {
					clone.SetProgressMonitor(monitor);
				}
				repository = clone.Call().Repository;
				cloned = true;
				clonedRestored = true;
			}
		}
		if ((this.fetch || restored) && !cloned) {
			if (fetchCallback != null) {
				fetchCallback.FetchingSubmodule(generator.Path);
			}
			FetchCommand fetchCommand = Git.Wrap(repository).Fetch();
			if (monitor != null) {
				fetchCommand.SetProgressMonitor(monitor);
			}
			Configure<FetchCommand, FetchResult>(fetchCommand);
			fetchCommand.Call();
		}
		return repository;
	}

	/// <summary>Execute the SubmoduleUpdateCommand command.</summary>
	public override Collection<string> Call() {
		CheckCallable();
		try {
			using (SubmoduleWalk generator = SubmoduleWalk.ForIndex(repo))
			{
				if (!paths.IsEmpty()) {
					generator.SetFilter(PathFilterGroup.CreateFromStrings(paths));
				}
				List<string> updated = new ArrayList<string>();
				while (generator.Next()) {
					// Skip submodules not registered in .gitmodules file
					if (generator.GetModulesPath() == null) {
						continue;
					}
					// Skip submodules not registered in parent repository's config
					string url = generator.GetConfigUrl();
					if (url == null) {
						continue;
					}
					try {
						SubmoduleValidator.AssertPathInTree(repo.WorkTree, generator.Path);
					}
					catch (SubmoduleValidator.SubmoduleValidationException e) {
						throw new JGitInternalException(e.Message, e);
					}
					clonedRestored = false;
					using (global::NGit.Repository submoduleRepo = GetOrCloneSubmodule(generator, url))
					using (RevWalk walk = new RevWalk(submoduleRepo))
					{
						RevCommit commit = walk.ParseCommit(generator.ObjectId);
						string update = DetermineUpdateMode(generator.GetConfigUpdate());
						if (ConfigConstants.ConfigKeyMerge.Equals(update)) {
							MergeCommand merge = new MergeCommand(submoduleRepo);
							merge.Include(commit);
							merge.SetProgressMonitor(monitor);
							merge.SetStrategy(strategy);
							merge.Call();
						}
						else if (ConfigConstants.ConfigKeyRebase.Equals(update)) {
							RebaseCommand rebase = new RebaseCommand(submoduleRepo);
							rebase.SetUpstream(commit);
							rebase.SetProgressMonitor(monitor);
							rebase.SetStrategy(strategy);
							rebase.Call();
						}
						else {
							// Checkout commit referenced in parent repository's
							// index as a detached HEAD
							DirCacheCheckout co = new DirCacheCheckout(submoduleRepo, submoduleRepo.LockDirCache(), commit.Tree);
							co.SetFailOnConflict(true);
							co.SetProgressMonitor(monitor);
							co.Checkout();
							RefUpdate refUpdate = submoduleRepo.UpdateRef(Constants.Head, true);
							refUpdate.SetNewObjectId(commit);
							refUpdate.ForceUpdate();
							if (callback != null) {
								callback.CheckingOut(commit, generator.Path);
							}
						}
					}
					updated.Add(generator.Path);
				}
				return updated;
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		catch (ConfigInvalidException e) {
			throw new InvalidConfigurationException(e.Message, e);
		}
	}

	/// <summary>Setter for the field <c>strategy</c>.</summary>
	/// <param name="strategy">The merge strategy to use during this update operation.</param>
	/// <returns><c>this</c></returns>
	public virtual SubmoduleUpdateCommand SetStrategy(MergeStrategy strategy) {
		this.strategy = strategy;
		return this;
	}

	/// <summary>Set status callback for submodule clone operation.</summary>
	/// <param name="callback">the callback</param>
	/// <returns><c>this</c></returns>
	public virtual SubmoduleUpdateCommand SetCallback(CloneCommand.ICallback callback) {
		this.callback = callback;
		return this;
	}

	/// <summary>Set status callback for submodule fetch operation.</summary>
	/// <param name="callback">the callback</param>
	/// <returns><c>this</c></returns>
	public virtual SubmoduleUpdateCommand SetFetchCallback(FetchCommand.ICallback callback) {
		this.fetchCallback = callback;
		return this;
	}
}
