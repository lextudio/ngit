/*
 * Copyright (C) 2007, Dave Watson <dwatson@mimvista.com>
 * Copyright (C) 2007-2008, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2010, Jens Baumgart <jens.baumgart@sap.com>
 * Copyright (C) 2013, Robin Stocker <robin@nibor.org>
 * Copyright (C) 2014, Axel Richard <axel.richard@obeo.fr> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using AbstractTreeIterator = NGit.Treewalk.AbstractTreeIterator;
using AndTreeFilter = NGit.Treewalk.Filter.AndTreeFilter;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using DirCache = NGit.Dircache.DirCache;
using DirCacheEntry = NGit.Dircache.DirCacheEntry;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using EmptyTreeIterator = NGit.Treewalk.EmptyTreeIterator;
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using IndexDiffFilter = NGit.Treewalk.Filter.IndexDiffFilter;
using JGitText = NGit.Internal.JGitText;
using RevWalk = NGit.Revwalk.RevWalk;
using SkipWorkTreeFilter = NGit.Treewalk.Filter.SkipWorkTreeFilter;
using StopWalkException = NGit.Errors.StopWalkException;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;

/*
 * Compares the index, a tree, and the working directory Ignored files are not
 * taken into account. The following information is retrieved:
 * <ul>
 * <li>added files</li>
 * <li>changed files</li>
 * <li>removed files</li>
 * <li>missing files</li>
 * <li>modified files</li>
 * <li>conflicting files</li>
 * <li>untracked files</li>
 * <li>files with assume-unchanged flag</li>
 * </ul>
 */
public class IndexDiff {
	/*
	 * Represents the state of the index for a certain path regarding the stages
	 * - which stages exist for a path and which not (base, ours, theirs).
	 * <p>
	 * This is used for figuring out what kind of conflict occurred.
	 *
	 * @see IndexDiff#getConflictingStageStates()
	 * @since 3.0
	 */
	public class StageState : Sharpen.Enum {
		/*
		 * Exists in base, but neither in ours nor in theirs.
		 */
		public static readonly StageState BOTH_DELETED = (StageState)new StageState(1).Init("BOTH_DELETED", 0);

		/*
		 * Only exists in ours.
		 */
		public static readonly StageState ADDED_BY_US = (StageState)new StageState(2).Init("ADDED_BY_US", 1);

		/*
		 * Exists in base and ours, but no in theirs.
		 */
		public static readonly StageState DELETED_BY_THEM = (StageState)new StageState(3).Init("DELETED_BY_THEM", 2);

		/*
		 * Only exists in theirs.
		 */
		public static readonly StageState ADDED_BY_THEM = (StageState)new StageState(4).Init("ADDED_BY_THEM", 3);

		/*
		 * Exists in base and theirs, but not in ours.
		 */
		public static readonly StageState DELETED_BY_US = (StageState)new StageState(5).Init("DELETED_BY_US", 4);

		/*
		 * Exists in ours and theirs, but not in base.
		 */
		public static readonly StageState BOTH_ADDED = (StageState)new StageState(6).Init("BOTH_ADDED", 5);

		/*
		 * Exists in all stages, content conflict.
		 */
		public static readonly StageState BOTH_MODIFIED = (StageState)new StageState(7).Init("BOTH_MODIFIED", 6);

		private static readonly StageState[] values_ = { BOTH_DELETED, ADDED_BY_US, DELETED_BY_THEM, ADDED_BY_THEM, DELETED_BY_US, BOTH_ADDED, BOTH_MODIFIED };

		public static StageState[] Values() {
			return (StageState[])values_.Clone();
		}

		public static StageState ValueOf(string name) {
			return (StageState)Sharpen.Enum.ValueOf(typeof(StageState), name);
		}

		internal readonly int stageMask;

		internal StageState(int stageMask) {
			this.stageMask = stageMask;
		}

		internal virtual int GetStageMask() {
			return stageMask;
		}

		/*
		 * Whether there is a "base" stage entry
		 *
		 * @return whether there is a "base" stage entry
		 */
		public virtual bool HasBase() {
			return (stageMask & 1) != 0;
		}

		/*
		 * Whether there is an "ours" stage entry
		 *
		 * @return whether there is an "ours" stage entry
		 */
		public virtual bool HasOurs() {
			return (stageMask & 2) != 0;
		}

		/*
		 * Whether there is a "theirs" stage entry
		 *
		 * @return whether there is a "theirs" stage entry
		 */
		public virtual bool HasTheirs() {
			return (stageMask & 4) != 0;
		}

		internal static IndexDiff.StageState FromMask(int stageMask) {
			// bits represent: theirs, ours, base
			switch (stageMask) {
			case 1:
				// 0b001
				return BOTH_DELETED;
			case 2:
				// 0b010
				return ADDED_BY_US;
			case 3:
				// 0b011
				return DELETED_BY_THEM;
			case 4:
				// 0b100
				return ADDED_BY_THEM;
			case 5:
				// 0b101
				return DELETED_BY_US;
			case 6:
				// 0b110
				return BOTH_ADDED;
			case 7:
				// 0b111
				return BOTH_MODIFIED;
			default:
				return null;
			}
		}
	}

	internal sealed class ProgressReportingFilter : TreeFilter {
		internal readonly ProgressMonitor monitor;

		internal int count = 0;

		internal int stepSize;

		internal readonly int total;

		internal ProgressReportingFilter(ProgressMonitor monitor, int total) {
			this.monitor = monitor;
			this.total = total;
			stepSize = total / 100;
			if (stepSize == 0) {
				stepSize = 1000;
			}
		}

		public override bool ShouldBeRecursive() {
			return false;
		}

		public override bool Include(TreeWalk walker) {
			count++;
			if (count % stepSize == 0) {
				if (count <= total) {
					monitor.Update(stepSize);
				}
				if (monitor.IsCancelled()) {
					throw StopWalkException.INSTANCE;
				}
			}
			return true;
		}

		public override TreeFilter Clone() {
			throw new System.InvalidOperationException("Do not clone this kind of filter: " + this.GetType().GetName());
		}
	}

	private const int TREE = 0;

	private const int INDEX = 1;

	private const int WORKDIR = 2;

	private readonly Repository repository;

	private readonly AnyObjectId tree;

	private TreeFilter filter = null;

	private readonly WorkingTreeIterator initialWorkingTreeIterator;

	private Set<string> added = new HashSet<string>();

	private Set<string> changed = new HashSet<string>();

	private Set<string> removed = new HashSet<string>();

	private Set<string> missing = new HashSet<string>();

	private Set<string> missingSubmodules = new HashSet<string>();

	private Set<string> modified = new HashSet<string>();

	private Set<string> untracked = new HashSet<string>();

	private Map<string, IndexDiff.StageState> conflicts = new HashMap<string, IndexDiff.StageState>();

	private Set<string> ignored;

	private Set<string> assumeUnchanged;

	private DirCache dirCache;

	private IndexDiffFilter indexDiffFilter;

	private Map<string, IndexDiff> submoduleIndexDiffs = new HashMap<string, IndexDiff>();

	private SubmoduleWalk.IgnoreSubmoduleMode ignoreSubmoduleMode = null;

	private Map<FileMode, Set<string>> fileModes = new HashMap<FileMode, Set<string>>();

	/*
	 * Construct an IndexDiff
	 *
	 * @param repository
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 * @param revstr
	 *            symbolic name e.g. HEAD An EmptyTreeIterator is used if
	 *            <code>revstr</code> cannot be resolved.
	 * @param workingTreeIterator
	 *            iterator for working directory
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public IndexDiff(Repository repository, string revstr, WorkingTreeIterator workingTreeIterator) : this(repository, repository.Resolve(revstr), workingTreeIterator) {
	}

	/*
	 * Construct an Indexdiff
	 *
	 * @param repository
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 * @param objectId
	 *            tree id. If null, an EmptyTreeIterator is used.
	 * @param workingTreeIterator
	 *            iterator for working directory
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public IndexDiff(Repository repository, ObjectId objectId, WorkingTreeIterator workingTreeIterator) {
		this.repository = repository;
		if (objectId != null) {
			using (RevWalk rw = new RevWalk(repository))
			{
				tree = rw.ParseTree(objectId);
			}
		}
		else {
			tree = null;
		}
		this.initialWorkingTreeIterator = workingTreeIterator;
	}

	/*
	 * Defines how modifications in submodules are treated
	 *
	 * @param mode
	 *            defines how modifications in submodules are treated
	 * @since 3.6
	 */
	public virtual void SetIgnoreSubmoduleMode(SubmoduleWalk.IgnoreSubmoduleMode mode) {
		this.ignoreSubmoduleMode = mode;
	}

	/*
	 * A factory to producing WorkingTreeIterators
	 * @since 3.6
	 */
	public interface WorkingTreeIteratorFactory {
		/*
		 * Get working tree iterator
		 *
		 * @param repo
		 *            the repository
		 * @return working tree iterator
		 */
		WorkingTreeIterator GetWorkingTreeIterator(Repository repo);
	}

	public sealed class WorkingTreeIteratorFactoryLambda(System.Func<Repository, WorkingTreeIterator> body) : WorkingTreeIteratorFactory {
		public WorkingTreeIterator GetWorkingTreeIterator(Repository a0) {
			return body(a0);
		}
	}

	private IndexDiff.WorkingTreeIteratorFactory wTreeIt = new IndexDiff.WorkingTreeIteratorFactoryLambda((a0_) => new FileTreeIterator(a0_));

	/*
	 * Allows higher layers to set the factory for WorkingTreeIterators.
	 *
	 * @param wTreeIt
	 *            working tree iterator factory
	 * @since 3.6
	 */
	public virtual void SetWorkingTreeItFactory(IndexDiff.WorkingTreeIteratorFactory wTreeIt) {
		this.wTreeIt = wTreeIt;
	}

	/*
	 * Sets a filter. Can be used e.g. for restricting the tree walk to a set of
	 * files.
	 *
	 * @param filter
	 *            a {@link org.eclipse.jgit.treewalk.filter.TreeFilter} object.
	 */
	public virtual void SetFilter(TreeFilter filter) {
		this.filter = filter;
	}

	/*
	 * Run the diff operation. Until this is called, all lists will be empty.
	 * Use {@link #diff(ProgressMonitor, int, int, String)} if a progress
	 * monitor is required.
	 *
	 * @return if anything is different between index, tree, and workdir
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual bool Diff() {
		return Diff(null);
	}

	/*
	 * Run the diff operation. Until this is called, all lists will be empty.
	 * Use
	 * {@link #diff(ProgressMonitor, int, int, String, RepositoryBuilderFactory)}
	 * if a progress monitor is required.
	 * <p>
	 * The operation may create repositories for submodules using builders
	 * provided by the given {@code factory}, if any, and will also close these
	 * submodule repositories again.
	 * </p>
	 *
	 * @param factory
	 *            the {@link RepositoryBuilderFactory} to use to create builders
	 *            to create submodule repositories, if needed; if {@code null},
	 *            submodule repositories will be built using a plain
	 *            {@link RepositoryBuilder}.
	 * @return if anything is different between index, tree, and workdir
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 5.6
	 */
	public virtual bool Diff(RepositoryBuilderFactory factory) {
		return Diff(null, 0, 0, "", factory);
		//$NON-NLS-1$
	}

	/*
	 * Run the diff operation. Until this is called, all lists will be empty.
	 * <p>
	 * The operation may be aborted by the progress monitor. In that event it
	 * will report what was found before the cancel operation was detected.
	 * Callers should ignore the result if monitor.isCancelled() is true. If a
	 * progress monitor is not needed, callers should use {@link #diff()}
	 * instead. Progress reporting is crude and approximate and only intended
	 * for informing the user.
	 *
	 * @param monitor
	 *            for reporting progress, may be null
	 * @param estWorkTreeSize
	 *            number or estimated files in the working tree
	 * @param estIndexSize
	 *            number of estimated entries in the cache
	 * @param title
	 *            a {@link java.lang.String} object.
	 * @return if anything is different between index, tree, and workdir
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual bool Diff(ProgressMonitor monitor, int estWorkTreeSize, int estIndexSize, string title) {
		return Diff(monitor, estWorkTreeSize, estIndexSize, title, null);
	}

	/*
	 * Run the diff operation. Until this is called, all lists will be empty.
	 * <p>
	 * The operation may be aborted by the progress monitor. In that event it
	 * will report what was found before the cancel operation was detected.
	 * Callers should ignore the result if monitor.isCancelled() is true. If a
	 * progress monitor is not needed, callers should use {@link #diff()}
	 * instead. Progress reporting is crude and approximate and only intended
	 * for informing the user.
	 * </p>
	 * <p>
	 * The operation may create repositories for submodules using builders
	 * provided by the given {@code factory}, if any, and will also close these
	 * submodule repositories again.
	 * </p>
	 *
	 * @param monitor
	 *            for reporting progress, may be null
	 * @param estWorkTreeSize
	 *            number or estimated files in the working tree
	 * @param estIndexSize
	 *            number of estimated entries in the cache
	 * @param title
	 *            a {@link java.lang.String} object.
	 * @param factory
	 *            the {@link RepositoryBuilderFactory} to use to create builders
	 *            to create submodule repositories, if needed; if {@code null},
	 *            submodule repositories will be built using a plain
	 *            {@link RepositoryBuilder}.
	 * @return if anything is different between index, tree, and workdir
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 5.6
	 */
	public virtual bool Diff(ProgressMonitor monitor, int estWorkTreeSize, int estIndexSize, string title, RepositoryBuilderFactory factory) {
		dirCache = repository.ReadDirCache();
		using (TreeWalk treeWalk = new TreeWalk(repository))
		{
			treeWalk.SetOperationType(TreeWalk.OperationType.CHECKIN_OP);
			treeWalk.SetRecursive(true);
			// add the trees (tree, dirchache, workdir)
			if (tree != null) {
				treeWalk.AddTree(tree);
			}
			else {
				treeWalk.AddTree(new EmptyTreeIterator());
			}
			treeWalk.AddTree(new DirCacheIterator(dirCache));
			treeWalk.AddTree(initialWorkingTreeIterator);
			initialWorkingTreeIterator.SetDirCacheIterator(treeWalk, 1);
			Collection<TreeFilter> filters = new ArrayList<TreeFilter>(4);
			if (monitor != null) {
				// Get the maximum size of the work tree and index
				// and add some (quite arbitrary)
				if (estIndexSize == 0) {
					estIndexSize = dirCache.GetEntryCount();
				}
				int total = JavaMath.Max(estIndexSize * 10 / 9, estWorkTreeSize * 10 / 9);
				monitor.BeginTask(title, total);
				filters.Add(new IndexDiff.ProgressReportingFilter(monitor, total));
			}
			if (filter != null) {
				filters.Add(filter);
			}
			filters.Add(new SkipWorkTreeFilter(INDEX));
			indexDiffFilter = new IndexDiffFilter(INDEX, WORKDIR);
			filters.Add(indexDiffFilter);
			treeWalk.SetFilter(AndTreeFilter.Create(filters));
			fileModes.Clear();
			while (treeWalk.Next()) {
				AbstractTreeIterator treeIterator = treeWalk.GetTree<AbstractTreeIterator>(TREE, typeof(AbstractTreeIterator));
				DirCacheIterator dirCacheIterator = treeWalk.GetTree<DirCacheIterator>(INDEX, typeof(DirCacheIterator));
				WorkingTreeIterator workingTreeIterator = treeWalk.GetTree<WorkingTreeIterator>(WORKDIR, typeof(WorkingTreeIterator));
				if (dirCacheIterator != null) {
					DirCacheEntry dirCacheEntry = dirCacheIterator.GetDirCacheEntry();
					if (dirCacheEntry != null) {
						int stage = dirCacheEntry.GetStage();
						if (stage > 0) {
							string path = treeWalk.GetPathString();
							AddConflict(path, stage);
							continue;
						}
					}
				}
				if (treeIterator != null) {
					if (dirCacheIterator != null) {
						if (!treeIterator.IdEqual(dirCacheIterator) || treeIterator.GetEntryRawMode() != dirCacheIterator.GetEntryRawMode()) {
							// in repo, in index, content diff => changed
							if (!IsEntryGitLink(treeIterator) || !IsEntryGitLink(dirCacheIterator) || ignoreSubmoduleMode != SubmoduleWalk.IgnoreSubmoduleMode.ALL) {
								changed.Add(treeWalk.GetPathString());
							}
						}
					}
					else {
						// in repo, not in index => removed
						if (!IsEntryGitLink(treeIterator) || ignoreSubmoduleMode != SubmoduleWalk.IgnoreSubmoduleMode.ALL) {
							removed.Add(treeWalk.GetPathString());
						}
						if (workingTreeIterator != null) {
							untracked.Add(treeWalk.GetPathString());
						}
					}
				}
				else {
					if (dirCacheIterator != null) {
						// not in repo, in index => added
						if (!IsEntryGitLink(dirCacheIterator) || ignoreSubmoduleMode != SubmoduleWalk.IgnoreSubmoduleMode.ALL) {
							added.Add(treeWalk.GetPathString());
						}
					}
					else {
						// not in repo, not in index => untracked
						if (workingTreeIterator != null && !workingTreeIterator.IsEntryIgnored()) {
							untracked.Add(treeWalk.GetPathString());
						}
					}
				}
				if (dirCacheIterator != null) {
					if (workingTreeIterator == null) {
						// in index, not in workdir => missing
						bool isGitLink = IsEntryGitLink(dirCacheIterator);
						if (!isGitLink || ignoreSubmoduleMode != SubmoduleWalk.IgnoreSubmoduleMode.ALL) {
							string path = treeWalk.GetPathString();
							missing.Add(path);
							if (isGitLink) {
								missingSubmodules.Add(path);
							}
						}
					}
					else {
						if (workingTreeIterator.IsModified(dirCacheIterator.GetDirCacheEntry(), true, treeWalk.GetObjectReader())) {
							// in index, in workdir, content differs => modified
							if (!IsEntryGitLink(dirCacheIterator) || !IsEntryGitLink(workingTreeIterator) || (ignoreSubmoduleMode != SubmoduleWalk.IgnoreSubmoduleMode.ALL && ignoreSubmoduleMode != SubmoduleWalk.IgnoreSubmoduleMode.DIRTY)) {
								modified.Add(treeWalk.GetPathString());
							}
						}
					}
				}
				string path_1 = treeWalk.GetPathString();
				if (path_1 != null) {
					for (int i = 0; i < treeWalk.GetTreeCount(); i++) {
						RecordFileMode(path_1, treeWalk.GetFileMode(i));
					}
				}
			}
		}
		if (ignoreSubmoduleMode != SubmoduleWalk.IgnoreSubmoduleMode.ALL) {
			using (SubmoduleWalk smw = new SubmoduleWalk(repository))
			{
				smw.SetTree(new DirCacheIterator(dirCache));
				if (filter != null) {
					smw.SetFilter(filter);
				}
				smw.SetBuilderFactory(factory);
				while (smw.Next()) {
					SubmoduleWalk.IgnoreSubmoduleMode localIgnoreSubmoduleMode = ignoreSubmoduleMode;
					try {
						if (localIgnoreSubmoduleMode == null) {
							localIgnoreSubmoduleMode = smw.GetModulesIgnore();
						}
						if (SubmoduleWalk.IgnoreSubmoduleMode.ALL.Equals(localIgnoreSubmoduleMode)) {
							continue;
						}
					}
					catch (ConfigInvalidException e) {
						throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().invalidIgnoreParamSubmodule, smw.GetPath()), e);
					}
					using (Repository subRepo = smw.GetRepository())
					{
						string subRepoPath = smw.GetPath();
						if (subRepo != null) {
							ObjectId subHead = subRepo.Resolve("HEAD");
							//$NON-NLS-1$
							if (subHead != null && !subHead.Equals(smw.GetObjectId())) {
								modified.Add(subRepoPath);
								RecordFileMode(subRepoPath, FileMode.GITLINK);
							}
							else if (localIgnoreSubmoduleMode != SubmoduleWalk.IgnoreSubmoduleMode.DIRTY) {
								IndexDiff smid = submoduleIndexDiffs.Get(smw.GetPath());
								if (smid == null) {
									smid = new IndexDiff(subRepo, smw.GetObjectId(), wTreeIt.GetWorkingTreeIterator(subRepo));
									submoduleIndexDiffs.Put(subRepoPath, smid);
								}
								if (smid.Diff(factory)) {
									if (localIgnoreSubmoduleMode == SubmoduleWalk.IgnoreSubmoduleMode.UNTRACKED && smid.GetAdded().IsEmpty() && smid.GetChanged().IsEmpty() && smid.GetConflicting().IsEmpty() && smid.GetMissing().IsEmpty() && smid.GetModified().IsEmpty() && smid.GetRemoved().IsEmpty()) {
										continue;
									}
									modified.Add(subRepoPath);
									RecordFileMode(subRepoPath, FileMode.GITLINK);
								}
							}
						}
						else if (missingSubmodules.Remove(subRepoPath)) {
							// If the directory is there and empty but the
							// submodule repository in .git/modules doesn't
							// exist yet it isn't "missing".
							File gitDir = new File(new File(repository.GetCommonDirectory(), Constants.MODULES), subRepoPath);
							if (!gitDir.IsDirectory()) {
								File dir = SubmoduleWalk.GetSubmoduleDirectory(repository, subRepoPath);
								if (dir.IsDirectory() && !HasFiles(dir)) {
									missing.Remove(subRepoPath);
								}
							}
						}
					}
				}
			}
		}
		// consume the remaining work
		if (monitor != null) {
			monitor.EndTask();
		}
		ignored = indexDiffFilter.GetIgnoredPaths();
		if (added.IsEmpty() && changed.IsEmpty() && removed.IsEmpty() && missing.IsEmpty() && modified.IsEmpty() && untracked.IsEmpty()) {
			return false;
		}
		return true;
	}

	private bool HasFiles(File directory) {
		try {
			using (DirectoryStream<Path> dir = Files.NewDirectoryStream(directory.ToPath()))
			{
				return dir.Iterator().HasNext();
			}
		}
		catch (DirectoryIteratorException e) {
			return false;
		}
		catch (System.IO.IOException e) {
			return false;
		}
	}

	private void RecordFileMode(string path, FileMode mode) {
		Set<string> values = fileModes.Get(mode);
		if (path != null) {
			if (values == null) {
				values = new HashSet<string>();
				fileModes.Put(mode, values);
			}
			values.Add(path);
		}
	}

	private bool IsEntryGitLink(AbstractTreeIterator ti) {
		return ((ti != null) && (ti.GetEntryRawMode() == FileMode.GITLINK.GetBits()));
	}

	private void AddConflict(string path, int stage) {
		IndexDiff.StageState existingStageStates = conflicts.Get(path);
		byte stageMask = 0;
		if (existingStageStates != null) {
			stageMask |= (byte)existingStageStates.GetStageMask();
		}
		// stage 1 (base) should be shifted 0 times
		int shifts = stage - 1;
		stageMask |= (byte)(1 << shifts);
		IndexDiff.StageState stageState = IndexDiff.StageState.FromMask((sbyte)stageMask);
		conflicts.Put(path, stageState);
	}

	/*
	 * Get list of files added to the index, not in the tree
	 *
	 * @return list of files added to the index, not in the tree
	 */
	public virtual Set<string> GetAdded() {
		return added;
	}

	/*
	 * Get list of files changed from tree to index
	 *
	 * @return list of files changed from tree to index
	 */
	public virtual Set<string> GetChanged() {
		return changed;
	}

	/*
	 * Get list of files removed from index, but in tree
	 *
	 * @return list of files removed from index, but in tree
	 */
	public virtual Set<string> GetRemoved() {
		return removed;
	}

	/*
	 * Get list of files in index, but not filesystem
	 *
	 * @return list of files in index, but not filesystem
	 */
	public virtual Set<string> GetMissing() {
		return missing;
	}

	/*
	 * Get list of files modified on disk relative to the index
	 *
	 * @return list of files modified on disk relative to the index
	 */
	public virtual Set<string> GetModified() {
		return modified;
	}

	/*
	 * Get list of files that are not ignored, and not in the index.
	 *
	 * @return list of files that are not ignored, and not in the index.
	 */
	public virtual Set<string> GetUntracked() {
		return untracked;
	}

	/*
	 * Get list of files that are in conflict, corresponds to the keys of
	 * {@link #getConflictingStageStates()}
	 *
	 * @return list of files that are in conflict, corresponds to the keys of
	 *         {@link #getConflictingStageStates()}
	 */
	public virtual Set<string> GetConflicting() {
		return conflicts.KeySet();
	}

	/*
	 * Get the map from each path of {@link #getConflicting()} to its
	 * corresponding {@link org.eclipse.jgit.lib.IndexDiff.StageState}
	 *
	 * @return the map from each path of {@link #getConflicting()} to its
	 *         corresponding {@link org.eclipse.jgit.lib.IndexDiff.StageState}
	 * @since 3.0
	 */
	public virtual Map<string, IndexDiff.StageState> GetConflictingStageStates() {
		return conflicts;
	}

	/*
	 * The method returns the list of ignored files and folders. Only the root
	 * folder of an ignored folder hierarchy is reported. If a/b/c is listed in
	 * the .gitignore then you should not expect a/b/c/d/e/f to be reported
	 * here. Only a/b/c will be reported. Furthermore only ignored files /
	 * folders are returned that are NOT in the index.
	 *
	 * @return list of files / folders that are ignored
	 */
	public virtual Set<string> GetIgnoredNotInIndex() {
		return ignored;
	}

	/*
	 * Get list of files with the flag assume-unchanged
	 *
	 * @return list of files with the flag assume-unchanged
	 */
	public virtual Set<string> GetAssumeUnchanged() {
		if (assumeUnchanged == null) {
			HashSet<string> unchanged = new HashSet<string>();
			for (int i = 0; i < dirCache.GetEntryCount(); i++) {
				if (dirCache.GetEntry(i).IsAssumeValid()) {
					unchanged.Add(dirCache.GetEntry(i).GetPathString());
				}
			}
			assumeUnchanged = unchanged;
		}
		return assumeUnchanged;
	}

	/*
	 * Get list of folders containing only untracked files/folders
	 *
	 * @return list of folders containing only untracked files/folders
	 */
	public virtual Set<string> GetUntrackedFolders() {
		return ((indexDiffFilter == null) ? Collections.EmptySet<string>() : new HashSet<string>(indexDiffFilter.GetUntrackedFolders()));
	}

	/*
	 * Get the file mode of the given path in the index
	 *
	 * @param path a {@link java.lang.String} object.
	 * @return file mode
	 */
	public virtual FileMode GetIndexMode(string path) {
		DirCacheEntry entry = dirCache.GetEntry(path);
		return entry != null ? entry.GetFileMode() : FileMode.MISSING;
	}

	/*
	 * Get the list of paths that IndexDiff has detected to differ and have the
	 * given file mode
	 *
	 * @param mode a {@link org.eclipse.jgit.lib.FileMode} object.
	 * @return the list of paths that IndexDiff has detected to differ and have
	 *         the given file mode
	 * @since 3.6
	 */
	public virtual Set<string> GetPathsWithIndexMode(FileMode mode) {
		Set<string> paths = fileModes.Get(mode);
		if (paths == null) {
			paths = new HashSet<string>();
		}
		return paths;
	}
}
