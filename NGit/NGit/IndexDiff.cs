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

/// <summary>
/// Compares the index, a tree, and the working directory Ignored files are not
/// taken into account. The following information is retrieved:
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>added files</description></item>
/// <item><description>changed files</description></item>
/// <item><description>removed files</description></item>
/// <item><description>missing files</description></item>
/// <item><description>modified files</description></item>
/// <item><description>conflicting files</description></item>
/// <item><description>untracked files</description></item>
/// <item><description>files with assume-unchanged flag</description></item>
/// </list>
/// </remarks>
public class IndexDiff {
	/// <summary>
	/// Represents the state of the index for a certain path regarding the stages
	/// - which stages exist for a path and which not (base, ours, theirs).
	/// </summary>
	/// <seealso cref="IndexDiff.ConflictingStageStates"/>
	/// <remarks>This is used for figuring out what kind of conflict occurred.</remarks>
	public class StageState : Sharpen.Enum {
		/// <summary>Exists in base, but neither in ours nor in theirs.</summary>
		[Sharpen.JavaName("BOTH_DELETED")] public static readonly StageState BothDeleted = (StageState)new StageState(1).Init("BOTH_DELETED", 0);

		/// <summary>Only exists in ours.</summary>
		[Sharpen.JavaName("ADDED_BY_US")] public static readonly StageState AddedByUs = (StageState)new StageState(2).Init("ADDED_BY_US", 1);

		/// <summary>Exists in base and ours, but no in theirs.</summary>
		[Sharpen.JavaName("DELETED_BY_THEM")] public static readonly StageState DeletedByThem = (StageState)new StageState(3).Init("DELETED_BY_THEM", 2);

		/// <summary>Only exists in theirs.</summary>
		[Sharpen.JavaName("ADDED_BY_THEM")] public static readonly StageState AddedByThem = (StageState)new StageState(4).Init("ADDED_BY_THEM", 3);

		/// <summary>Exists in base and theirs, but not in ours.</summary>
		[Sharpen.JavaName("DELETED_BY_US")] public static readonly StageState DeletedByUs = (StageState)new StageState(5).Init("DELETED_BY_US", 4);

		/// <summary>Exists in ours and theirs, but not in base.</summary>
		[Sharpen.JavaName("BOTH_ADDED")] public static readonly StageState BothAdded = (StageState)new StageState(6).Init("BOTH_ADDED", 5);

		/// <summary>Exists in all stages, content conflict.</summary>
		[Sharpen.JavaName("BOTH_MODIFIED")] public static readonly StageState BothModified = (StageState)new StageState(7).Init("BOTH_MODIFIED", 6);

		private static readonly StageState[] values_ = { BothDeleted, AddedByUs, DeletedByThem, AddedByThem, DeletedByUs, BothAdded, BothModified };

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

		internal virtual int StageMask => stageMask;

		/// <summary>Whether there is a "base" stage entry</summary>
		/// <returns>whether there is a "base" stage entry</returns>
		public virtual bool HasBase() {
			return (stageMask & 1) != 0;
		}

		/// <summary>Whether there is an "ours" stage entry</summary>
		/// <returns>whether there is an "ours" stage entry</returns>
		public virtual bool HasOurs() {
			return (stageMask & 2) != 0;
		}

		/// <summary>Whether there is a "theirs" stage entry</summary>
		/// <returns>whether there is a "theirs" stage entry</returns>
		public virtual bool HasTheirs() {
			return (stageMask & 4) != 0;
		}

		internal static IndexDiff.StageState FromMask(int stageMask) {
			// bits represent: theirs, ours, base
			switch (stageMask) {
			case 1:
				// 0b001
				return BothDeleted;
			case 2:
				// 0b010
				return AddedByUs;
			case 3:
				// 0b011
				return DeletedByThem;
			case 4:
				// 0b100
				return AddedByThem;
			case 5:
				// 0b101
				return DeletedByUs;
			case 6:
				// 0b110
				return BothAdded;
			case 7:
				// 0b111
				return BothModified;
			default:
				return null;
			}
		}
	}

	internal sealed class ProgressReportingFilter : TreeFilter {
		internal readonly IProgressMonitor monitor;

		internal int count = 0;

		internal int stepSize;

		internal readonly int total;

		internal ProgressReportingFilter(IProgressMonitor monitor, int total) {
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
				if (monitor.IsCancelled) {
					throw StopWalkException.Instance;
				}
			}
			return true;
		}

		public override TreeFilter Clone() {
			throw new System.InvalidOperationException("Do not clone this kind of filter: " + this.GetType().GetName());
		}
	}

	[Sharpen.JavaName("TREE")] private const int Tree = 0;

	[Sharpen.JavaName("INDEX")] private const int Index = 1;

	[Sharpen.JavaName("WORKDIR")] private const int Workdir = 2;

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

	/// <summary>Construct an IndexDiff</summary>
	/// <param name="repository">a <see cref="Repository"/> object.</param>
	/// <param name="revstr">
	/// symbolic name e.g. HEAD An EmptyTreeIterator is used if
	///            <c>revstr</c> cannot be resolved.
	/// </param>
	/// <param name="workingTreeIterator">iterator for working directory</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public IndexDiff(Repository repository, string revstr, WorkingTreeIterator workingTreeIterator) : this(repository, repository.Resolve(revstr), workingTreeIterator) {
	}

	/// <summary>Construct an Indexdiff</summary>
	/// <param name="repository">a <see cref="Repository"/> object.</param>
	/// <param name="objectId">tree id. If null, an EmptyTreeIterator is used.</param>
	/// <param name="workingTreeIterator">iterator for working directory</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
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

	/// <summary>Defines how modifications in submodules are treated</summary>
	/// <param name="mode">defines how modifications in submodules are treated</param>
	public virtual void SetIgnoreSubmoduleMode(SubmoduleWalk.IgnoreSubmoduleMode mode) {
		this.ignoreSubmoduleMode = mode;
	}

	/// <summary>A factory to producing WorkingTreeIterators</summary>
	[Sharpen.JavaName("WorkingTreeIteratorFactory")]
	public interface IWorkingTreeIteratorFactory {
		/// <summary>Get working tree iterator</summary>
		/// <param name="repo">the repository</param>
		/// <returns>working tree iterator</returns>
		WorkingTreeIterator GetWorkingTreeIterator(Repository repo);
	}

	public sealed class WorkingTreeIteratorFactoryLambda(System.Func<Repository, WorkingTreeIterator> body) : IWorkingTreeIteratorFactory {
		public WorkingTreeIterator GetWorkingTreeIterator(Repository a0) {
			return body(a0);
		}
	}

	private IndexDiff.IWorkingTreeIteratorFactory wTreeIt = new IndexDiff.WorkingTreeIteratorFactoryLambda((a0_) => new FileTreeIterator(a0_));

	/// <summary>Allows higher layers to set the factory for WorkingTreeIterators.</summary>
	/// <param name="wTreeIt">working tree iterator factory</param>
	public virtual void SetWorkingTreeItFactory(IndexDiff.IWorkingTreeIteratorFactory wTreeIt) {
		this.wTreeIt = wTreeIt;
	}

	/// <summary>
	/// Sets a filter. Can be used e.g. for restricting the tree walk to a set of
	/// files.
	/// </summary>
	/// <param name="filter">a <see cref="TreeFilter"/> object.</param>
	public virtual void SetFilter(TreeFilter filter) {
		this.filter = filter;
	}

	/// <summary>
	/// Run the diff operation. Until this is called, all lists will be empty.
	/// Use <see cref="IndexDiff.Diff"/> if a progress
	/// monitor is required.
	/// </summary>
	/// <returns>if anything is different between index, tree, and workdir</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual bool Diff() {
		return Diff(null);
	}

	/// <summary>
	/// Run the diff operation. Until this is called, all lists will be empty.
	/// Use
	/// <see cref="IndexDiff.Diff"/>
	/// if a progress monitor is required.
	/// </summary>
	/// <param name="factory">
	/// the <see cref="IRepositoryBuilderFactory"/> to use to create builders
	///            to create submodule repositories, if needed; if <c>null</c>,
	///            submodule repositories will be built using a plain
	///            <see cref="RepositoryBuilder"/>.
	/// </param>
	/// <returns>if anything is different between index, tree, and workdir</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// The operation may create repositories for submodules using builders
	/// provided by the given <c>factory</c>, if any, and will also close these
	/// submodule repositories again.
	/// </remarks>
	public virtual bool Diff(IRepositoryBuilderFactory factory) {
		return Diff(null, 0, 0, "", factory);
		//$NON-NLS-1$
	}

	/// <summary>Run the diff operation. Until this is called, all lists will be empty.</summary>
	/// <param name="monitor">for reporting progress, may be null</param>
	/// <param name="estWorkTreeSize">number or estimated files in the working tree</param>
	/// <param name="estIndexSize">number of estimated entries in the cache</param>
	/// <param name="title">a <c>java.lang.String</c> object.</param>
	/// <returns>if anything is different between index, tree, and workdir</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// The operation may be aborted by the progress monitor. In that event it
	/// will report what was found before the cancel operation was detected.
	/// Callers should ignore the result if monitor.isCancelled() is true. If a
	/// progress monitor is not needed, callers should use <see cref="IndexDiff.Diff"/>
	/// instead. Progress reporting is crude and approximate and only intended
	/// for informing the user.
	/// </remarks>
	public virtual bool Diff(IProgressMonitor monitor, int estWorkTreeSize, int estIndexSize, string title) {
		return Diff(monitor, estWorkTreeSize, estIndexSize, title, null);
	}

	/// <summary>Run the diff operation. Until this is called, all lists will be empty.</summary>
	/// <param name="monitor">for reporting progress, may be null</param>
	/// <param name="estWorkTreeSize">number or estimated files in the working tree</param>
	/// <param name="estIndexSize">number of estimated entries in the cache</param>
	/// <param name="title">a <c>java.lang.String</c> object.</param>
	/// <param name="factory">
	/// the <see cref="IRepositoryBuilderFactory"/> to use to create builders
	///            to create submodule repositories, if needed; if <c>null</c>,
	///            submodule repositories will be built using a plain
	///            <see cref="RepositoryBuilder"/>.
	/// </param>
	/// <returns>if anything is different between index, tree, and workdir</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// <para>
	/// The operation may be aborted by the progress monitor. In that event it
	/// will report what was found before the cancel operation was detected.
	/// Callers should ignore the result if monitor.isCancelled() is true. If a
	/// progress monitor is not needed, callers should use <see cref="IndexDiff.Diff"/>
	/// instead. Progress reporting is crude and approximate and only intended
	/// for informing the user.
	/// </para>
	/// <para>
	/// The operation may create repositories for submodules using builders
	/// provided by the given <c>factory</c>, if any, and will also close these
	/// submodule repositories again.
	/// </para>
	/// </remarks>
	public virtual bool Diff(IProgressMonitor monitor, int estWorkTreeSize, int estIndexSize, string title, IRepositoryBuilderFactory factory) {
		dirCache = repository.ReadDirCache();
		using (TreeWalk treeWalk = new TreeWalk(repository))
		{
			treeWalk.SetOperationType(TreeWalk.OperationType.CheckinOp);
			treeWalk.IsRecursive = true;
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
					estIndexSize = dirCache.EntryCount;
				}
				int total = JavaMath.Max(estIndexSize * 10 / 9, estWorkTreeSize * 10 / 9);
				monitor.BeginTask(title, total);
				filters.Add(new IndexDiff.ProgressReportingFilter(monitor, total));
			}
			if (filter != null) {
				filters.Add(filter);
			}
			filters.Add(new SkipWorkTreeFilter(Index));
			indexDiffFilter = new IndexDiffFilter(Index, Workdir);
			filters.Add(indexDiffFilter);
			treeWalk.Filter = AndTreeFilter.Create(filters);
			fileModes.Clear();
			while (treeWalk.Next()) {
				AbstractTreeIterator treeIterator = treeWalk.GetTree<AbstractTreeIterator>(Tree, typeof(AbstractTreeIterator));
				DirCacheIterator dirCacheIterator = treeWalk.GetTree<DirCacheIterator>(Index, typeof(DirCacheIterator));
				WorkingTreeIterator workingTreeIterator = treeWalk.GetTree<WorkingTreeIterator>(Workdir, typeof(WorkingTreeIterator));
				if (dirCacheIterator != null) {
					DirCacheEntry dirCacheEntry = dirCacheIterator.DirCacheEntry;
					if (dirCacheEntry != null) {
						int stage = dirCacheEntry.Stage;
						if (stage > 0) {
							string path = treeWalk.PathString;
							AddConflict(path, stage);
							continue;
						}
					}
				}
				if (treeIterator != null) {
					if (dirCacheIterator != null) {
						if (!treeIterator.IdEqual(dirCacheIterator) || treeIterator.EntryRawMode != dirCacheIterator.EntryRawMode) {
							// in repo, in index, content diff => changed
							if (!IsEntryGitLink(treeIterator) || !IsEntryGitLink(dirCacheIterator) || ignoreSubmoduleMode != SubmoduleWalk.IgnoreSubmoduleMode.ALL) {
								changed.Add(treeWalk.PathString);
							}
						}
					}
					else {
						// in repo, not in index => removed
						if (!IsEntryGitLink(treeIterator) || ignoreSubmoduleMode != SubmoduleWalk.IgnoreSubmoduleMode.ALL) {
							removed.Add(treeWalk.PathString);
						}
						if (workingTreeIterator != null) {
							untracked.Add(treeWalk.PathString);
						}
					}
				}
				else {
					if (dirCacheIterator != null) {
						// not in repo, in index => added
						if (!IsEntryGitLink(dirCacheIterator) || ignoreSubmoduleMode != SubmoduleWalk.IgnoreSubmoduleMode.ALL) {
							added.Add(treeWalk.PathString);
						}
					}
					else {
						// not in repo, not in index => untracked
						if (workingTreeIterator != null && !workingTreeIterator.IsEntryIgnored()) {
							untracked.Add(treeWalk.PathString);
						}
					}
				}
				if (dirCacheIterator != null) {
					if (workingTreeIterator == null) {
						// in index, not in workdir => missing
						bool isGitLink = IsEntryGitLink(dirCacheIterator);
						if (!isGitLink || ignoreSubmoduleMode != SubmoduleWalk.IgnoreSubmoduleMode.ALL) {
							string path = treeWalk.PathString;
							missing.Add(path);
							if (isGitLink) {
								missingSubmodules.Add(path);
							}
						}
					}
					else {
						if (workingTreeIterator.IsModified(dirCacheIterator.DirCacheEntry, true, treeWalk.ObjectReader)) {
							// in index, in workdir, content differs => modified
							if (!IsEntryGitLink(dirCacheIterator) || !IsEntryGitLink(workingTreeIterator) || (ignoreSubmoduleMode != SubmoduleWalk.IgnoreSubmoduleMode.ALL && ignoreSubmoduleMode != SubmoduleWalk.IgnoreSubmoduleMode.Dirty)) {
								modified.Add(treeWalk.PathString);
							}
						}
					}
				}
				string path_1 = treeWalk.PathString;
				if (path_1 != null) {
					for (int i = 0; i < treeWalk.TreeCount; i++) {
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
						throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().invalidIgnoreParamSubmodule, smw.Path), e);
					}
					using (Repository subRepo = smw.Repository)
					{
						string subRepoPath = smw.Path;
						if (subRepo != null) {
							ObjectId subHead = subRepo.Resolve("HEAD");
							//$NON-NLS-1$
							if (subHead != null && !subHead.Equals(smw.ObjectId)) {
								modified.Add(subRepoPath);
								RecordFileMode(subRepoPath, FileMode.Gitlink);
							}
							else if (localIgnoreSubmoduleMode != SubmoduleWalk.IgnoreSubmoduleMode.Dirty) {
								IndexDiff smid = submoduleIndexDiffs.Get(smw.Path);
								if (smid == null) {
									smid = new IndexDiff(subRepo, smw.ObjectId, wTreeIt.GetWorkingTreeIterator(subRepo));
									submoduleIndexDiffs.Put(subRepoPath, smid);
								}
								if (smid.Diff(factory)) {
									if (localIgnoreSubmoduleMode == SubmoduleWalk.IgnoreSubmoduleMode.Untracked && smid.Added.IsEmpty() && smid.Changed.IsEmpty() && smid.Conflicting.IsEmpty() && smid.Missing.IsEmpty() && smid.Modified.IsEmpty() && smid.Removed.IsEmpty()) {
										continue;
									}
									modified.Add(subRepoPath);
									RecordFileMode(subRepoPath, FileMode.Gitlink);
								}
							}
						}
						else if (missingSubmodules.Remove(subRepoPath)) {
							// If the directory is there and empty but the
							// submodule repository in .git/modules doesn't
							// exist yet it isn't "missing".
							File gitDir = new File(new File(repository.CommonDirectory, Constants.Modules), subRepoPath);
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
		ignored = indexDiffFilter.IgnoredPaths;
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
		return ((ti != null) && (ti.EntryRawMode == FileMode.Gitlink.Bits));
	}

	private void AddConflict(string path, int stage) {
		IndexDiff.StageState existingStageStates = conflicts.Get(path);
		byte stageMask = 0;
		if (existingStageStates != null) {
			stageMask |= (byte)existingStageStates.StageMask;
		}
		// stage 1 (base) should be shifted 0 times
		int shifts = stage - 1;
		stageMask |= (byte)(1 << shifts);
		IndexDiff.StageState stageState = IndexDiff.StageState.FromMask((sbyte)stageMask);
		conflicts.Put(path, stageState);
	}

	/// <summary>Get list of files added to the index, not in the tree</summary>
	/// <value>list of files added to the index, not in the tree</value>
	public virtual Set<string> Added => added;

	/// <summary>Get list of files changed from tree to index</summary>
	/// <value>list of files changed from tree to index</value>
	public virtual Set<string> Changed => changed;

	/// <summary>Get list of files removed from index, but in tree</summary>
	/// <value>list of files removed from index, but in tree</value>
	public virtual Set<string> Removed => removed;

	/// <summary>Get list of files in index, but not filesystem</summary>
	/// <value>list of files in index, but not filesystem</value>
	public virtual Set<string> Missing => missing;

	/// <summary>Get list of files modified on disk relative to the index</summary>
	/// <value>list of files modified on disk relative to the index</value>
	public virtual Set<string> Modified => modified;

	/// <summary>Get list of files that are not ignored, and not in the index.</summary>
	/// <value>list of files that are not ignored, and not in the index.</value>
	public virtual Set<string> Untracked => untracked;

	/// <summary>
	/// Get list of files that are in conflict, corresponds to the keys of
	/// <see cref="IndexDiff.ConflictingStageStates"/>
	/// </summary>
	/// <value>
	/// list of files that are in conflict, corresponds to the keys of
	///         <see cref="IndexDiff.ConflictingStageStates"/>
	/// </value>
	public virtual Set<string> Conflicting => conflicts.KeySet();

	/// <summary>
	/// Get the map from each path of <see cref="IndexDiff.Conflicting"/> to its
	/// corresponding <see cref="IndexDiff.StageState"/>
	/// </summary>
	/// <value>
	/// the map from each path of <see cref="IndexDiff.Conflicting"/> to its
	///         corresponding <see cref="IndexDiff.StageState"/>
	/// </value>
	public virtual Map<string, IndexDiff.StageState> ConflictingStageStates => conflicts;

	/// <summary>
	/// The method returns the list of ignored files and folders. Only the root
	/// folder of an ignored folder hierarchy is reported. If a/b/c is listed in
	/// the .gitignore then you should not expect a/b/c/d/e/f to be reported
	/// here. Only a/b/c will be reported. Furthermore only ignored files /
	/// folders are returned that are NOT in the index.
	/// </summary>
	/// <value>list of files / folders that are ignored</value>
	public virtual Set<string> IgnoredNotInIndex => ignored;

	/// <summary>Get list of files with the flag assume-unchanged</summary>
	/// <value>list of files with the flag assume-unchanged</value>
	public virtual Set<string> AssumeUnchanged {
		get {
			if (assumeUnchanged == null) {
				HashSet<string> unchanged = new HashSet<string>();
				for (int i = 0; i < dirCache.EntryCount; i++) {
					if (dirCache.GetEntry(i).IsAssumeValid) {
						unchanged.Add(dirCache.GetEntry(i).PathString);
					}
				}
				assumeUnchanged = unchanged;
			}
			return assumeUnchanged;
		}
	}

	/// <summary>Get list of folders containing only untracked files/folders</summary>
	/// <value>list of folders containing only untracked files/folders</value>
	public virtual Set<string> UntrackedFolders => ((indexDiffFilter == null) ? Collections.EmptySet<string>() : new HashSet<string>(indexDiffFilter.UntrackedFolders));

	/// <summary>Get the file mode of the given path in the index</summary>
	/// <param name="path">a <c>java.lang.String</c> object.</param>
	/// <returns>file mode</returns>
	public virtual FileMode GetIndexMode(string path) {
		DirCacheEntry entry = dirCache.GetEntry(path);
		return entry != null ? entry.FileMode : FileMode.Missing;
	}

	/// <summary>
	/// Get the list of paths that IndexDiff has detected to differ and have the
	/// given file mode
	/// </summary>
	/// <param name="mode">a <see cref="FileMode"/> object.</param>
	/// <returns>
	/// the list of paths that IndexDiff has detected to differ and have
	///         the given file mode
	/// </returns>
	public virtual Set<string> GetPathsWithIndexMode(FileMode mode) {
		Set<string> paths = fileModes.Get(mode);
		if (paths == null) {
			paths = new HashSet<string>();
		}
		return paths;
	}
}
