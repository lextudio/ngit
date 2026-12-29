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
using InvalidConfigurationException = NGit.Api.Errors.InvalidConfigurationException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using LockFile = NGit.Internal.Storage.File.LockFile;
using MergeStrategy = NGit.Merge.MergeStrategy;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using ProgressMonitor = NGit.ProgressMonitor;
using RefUpdate = NGit.RefUpdate;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using SubmoduleValidator = NGit.Internal.Submodule.SubmoduleValidator;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;

/*
 * A class used to execute a submodule update command.
 *
 * @see <a
 *      href="http://www.kernel.org/pub/software/scm/git/docs/git-submodule.html"
 *      >Git documentation about submodules</a>
 */
public class SubmoduleUpdateCommand : TransportCommand<SubmoduleUpdateCommand, Collection<string>> {
	private ProgressMonitor monitor;

	private readonly Collection<string> paths;

	private MergeStrategy strategy = MergeStrategy.RECURSIVE;

	private CloneCommand.Callback callback;

	private FetchCommand.Callback fetchCallback;

	private bool fetch = false;

	private bool clonedRestored;

	/*
	 * <p>
	 * Constructor for SubmoduleUpdateCommand.
	 * </p>
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 */
	public SubmoduleUpdateCommand(Repository repo) : base(repo) {
		paths = new ArrayList<string>();
	}

	/*
	 * The progress monitor associated with the clone operation. By default,
	 * this is set to <code>NullProgressMonitor</code>
	 *
	 * @see NullProgressMonitor
	 * @param monitor
	 *            a {@link org.eclipse.jgit.lib.ProgressMonitor} object.
	 * @return this command
	 */
	public virtual SubmoduleUpdateCommand SetProgressMonitor(ProgressMonitor monitor) {
		this.monitor = monitor;
		return this;
	}

	/*
	 * Whether to fetch the submodules before we update them. By default, this
	 * is set to <code>false</code>
	 *
	 * @param fetch
	 *            whether to fetch the submodules before we update them
	 * @return this command
	 * @since 4.9
	 */
	public virtual SubmoduleUpdateCommand SetFetch(bool fetch) {
		this.fetch = fetch;
		return this;
	}

	/*
	 * Add repository-relative submodule path to initialize
	 *
	 * @param path
	 *            (with <code>/</code> as separator)
	 * @return this command
	 */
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
		LockFile dotGitLock = new LockFile(new File(workingTree, Constants.DOT_GIT));
		if (dotGitLock.Lock()) {
			string content = Constants.GITDIR + GetRelativePath(gitDir, workingTree);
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
			return ConfigConstants.CONFIG_KEY_CHECKOUT;
		}
		return mode;
	}

	private Repository GetOrCloneSubmodule(SubmoduleWalk generator, string url) {
		Repository repository = generator.GetRepository();
		bool restored = false;
		bool cloned = false;
		if (repository == null) {
			File gitDir = new File(new File(repo.GetCommonDirectory(), Constants.MODULES), generator.GetPath());
			if (SubmoduleExists(gitDir)) {
				RestoreSubmodule(gitDir, generator.GetDirectory());
				restored = true;
				clonedRestored = true;
				repository = generator.GetRepository();
			}
			else {
				if (callback != null) {
					callback.CloningSubmodule(generator.GetPath());
				}
				CloneCommand clone = Git.CloneRepository();
				Configure<CloneCommand, Git>(clone);
				clone.SetURI(url);
				clone.SetDirectory(generator.GetDirectory());
				clone.SetGitDir(gitDir);
				clone.SetRelativePaths(true);
				if (monitor != null) {
					clone.SetProgressMonitor(monitor);
				}
				repository = clone.Call().GetRepository();
				cloned = true;
				clonedRestored = true;
			}
		}
		if ((this.fetch || restored) && !cloned) {
			if (fetchCallback != null) {
				fetchCallback.FetchingSubmodule(generator.GetPath());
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

	/*
	 * {@inheritDoc}
	 *
	 * Execute the SubmoduleUpdateCommand command.
	 */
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
						SubmoduleValidator.AssertPathInTree(repo.GetWorkTree(), generator.GetPath());
					}
					catch (SubmoduleValidator.SubmoduleValidationException e) {
						throw new JGitInternalException(e.Message, e);
					}
					clonedRestored = false;
					using (Repository submoduleRepo = GetOrCloneSubmodule(generator, url))
					using (RevWalk walk = new RevWalk(submoduleRepo))
					{
						RevCommit commit = walk.ParseCommit(generator.GetObjectId());
						string update = DetermineUpdateMode(generator.GetConfigUpdate());
						if (ConfigConstants.CONFIG_KEY_MERGE.Equals(update)) {
							MergeCommand merge = new MergeCommand(submoduleRepo);
							merge.Include(commit);
							merge.SetProgressMonitor(monitor);
							merge.SetStrategy(strategy);
							merge.Call();
						}
						else if (ConfigConstants.CONFIG_KEY_REBASE.Equals(update)) {
							RebaseCommand rebase = new RebaseCommand(submoduleRepo);
							rebase.SetUpstream(commit);
							rebase.SetProgressMonitor(monitor);
							rebase.SetStrategy(strategy);
							rebase.Call();
						}
						else {
							// Checkout commit referenced in parent repository's
							// index as a detached HEAD
							DirCacheCheckout co = new DirCacheCheckout(submoduleRepo, submoduleRepo.LockDirCache(), commit.GetTree());
							co.SetFailOnConflict(true);
							co.SetProgressMonitor(monitor);
							co.Checkout();
							RefUpdate refUpdate = submoduleRepo.UpdateRef(Constants.HEAD, true);
							refUpdate.SetNewObjectId(commit);
							refUpdate.ForceUpdate();
							if (callback != null) {
								callback.CheckingOut(commit, generator.GetPath());
							}
						}
					}
					updated.Add(generator.GetPath());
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

	/*
	 * Setter for the field <code>strategy</code>.
	 *
	 * @param strategy
	 *            The merge strategy to use during this update operation.
	 * @return {@code this}
	 * @since 3.4
	 */
	public virtual SubmoduleUpdateCommand SetStrategy(MergeStrategy strategy) {
		this.strategy = strategy;
		return this;
	}

	/*
	 * Set status callback for submodule clone operation.
	 *
	 * @param callback
	 *            the callback
	 * @return {@code this}
	 * @since 4.8
	 */
	public virtual SubmoduleUpdateCommand SetCallback(CloneCommand.Callback callback) {
		this.callback = callback;
		return this;
	}

	/*
	 * Set status callback for submodule fetch operation.
	 *
	 * @param callback
	 *            the callback
	 * @return {@code this}
	 * @since 4.9
	 */
	public virtual SubmoduleUpdateCommand SetFetchCallback(FetchCommand.Callback callback) {
		this.fetchCallback = callback;
		return this;
	}
}
