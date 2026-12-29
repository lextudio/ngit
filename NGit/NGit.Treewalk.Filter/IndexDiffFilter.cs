/*
 * Copyright (C) 2010, Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Treewalk.Filter;

using Sharpen;
using DirCacheEntry = NGit.Dircache.DirCacheEntry;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using FileMode = NGit.FileMode;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;

/*
 * A performance optimized variant of
 * {@link org.eclipse.jgit.treewalk.filter.TreeFilter#ANY_DIFF} which should be
 * used when among the walked trees there is a
 * {@link org.eclipse.jgit.dircache.DirCacheIterator} and a
 * {@link org.eclipse.jgit.treewalk.WorkingTreeIterator}. Please see the
 * documentation of {@link org.eclipse.jgit.treewalk.filter.TreeFilter#ANY_DIFF}
 * for a basic description of the semantics.
 * <p>
 * This filter tries to avoid computing content ids of the files in the
 * working-tree. In contrast to
 * {@link org.eclipse.jgit.treewalk.filter.TreeFilter#ANY_DIFF} this filter
 * takes care to first compare the entry from the
 * {@link org.eclipse.jgit.dircache.DirCacheIterator} with the entries from all
 * other iterators besides the
 * {@link org.eclipse.jgit.treewalk.WorkingTreeIterator}. Since all those
 * entries have fast access to content ids that is very fast. If a difference is
 * detected in this step this filter decides to include that path before even
 * looking at the working-tree entry.
 * <p>
 * If no difference is found then we have to compare index and working-tree as
 * the last step. By making use of
 * {@link org.eclipse.jgit.treewalk.WorkingTreeIterator#isModified(org.eclipse.jgit.dircache.DirCacheEntry, boolean, ObjectReader)}
 * we can avoid the computation of the content id if the file is not dirty.
 * <p>
 * Instances of this filter should not be used for multiple
 * {@link org.eclipse.jgit.treewalk.TreeWalk}s. Always construct a new instance
 * of this filter for each TreeWalk.
 */
public class IndexDiffFilter : TreeFilter {
	private readonly int dirCache;

	private readonly int workingTree;

	private readonly bool honorIgnores;

	private readonly Set<string> ignoredPaths = new HashSet<string>();

	private readonly ArrayDeque<string> untrackedParentFolders = new ArrayDeque<string>();

	private readonly ArrayDeque<string> untrackedFolders = new ArrayDeque<string>();

	/*
	 * Creates a new instance of this filter. Do not use an instance of this
	 * filter in multiple treewalks.
	 *
	 * @param dirCacheIndex
	 *            the index of the
	 *            {@link org.eclipse.jgit.dircache.DirCacheIterator} in the
	 *            associated treewalk
	 * @param workingTreeIndex
	 *            the index of the
	 *            {@link org.eclipse.jgit.treewalk.WorkingTreeIterator} in the
	 *            associated treewalk
	 */
	public IndexDiffFilter(int dirCacheIndex, int workingTreeIndex) : this(dirCacheIndex, workingTreeIndex, true) {
		/* honor ignores */
	}

	/*
	 * Creates a new instance of this filter. Do not use an instance of this
	 * filter in multiple treewalks.
	 *
	 * @param dirCacheIndex
	 *            the index of the
	 *            {@link org.eclipse.jgit.dircache.DirCacheIterator} in the
	 *            associated treewalk
	 * @param workingTreeIndex
	 *            the index of the
	 *            {@link org.eclipse.jgit.treewalk.WorkingTreeIterator} in the
	 *            associated treewalk
	 * @param honorIgnores
	 *            true if the filter should skip working tree files that are
	 *            declared as ignored by the standard exclude mechanisms.
	 */
	public IndexDiffFilter(int dirCacheIndex, int workingTreeIndex, bool honorIgnores) {
		this.dirCache = dirCacheIndex;
		this.workingTree = workingTreeIndex;
		this.honorIgnores = honorIgnores;
	}

	public override bool Include(TreeWalk tw) {
		int cnt = tw.GetTreeCount();
		int wm = tw.GetRawMode(workingTree);
		WorkingTreeIterator wi = WorkingTree(tw);
		string path = tw.GetPathString();
		DirCacheIterator di = tw.GetTree<DirCacheIterator>(dirCache, typeof(DirCacheIterator));
		if (di != null) {
			DirCacheEntry dce = di.GetDirCacheEntry();
			if (dce != null) {
				if (dce.IsAssumeValid()) {
					return false;
				}
				// Never filter index entries with a stage different from 0
				if (dce.GetStage() != 0) {
					return true;
				}
			}
		}
		if (!tw.IsPostOrderTraversal()) {
			// detect untracked Folders
			// Whenever we enter a folder in the workingtree assume it will
			// contain only untracked files and add it to
			// untrackedParentFolders. If we later find tracked files we will
			// remove it from this list
			if (FileMode.TREE.Equals(wm) && !(honorIgnores && wi.IsEntryIgnored())) {
				// Clean untrackedParentFolders. This potentially moves entries
				// from untrackedParentFolders to untrackedFolders
				CopyUntrackedFolders(path);
				// add the folder we just entered to untrackedParentFolders
				untrackedParentFolders.AddFirst(path);
			}
			// detect untracked Folders
			// Whenever we see a tracked file we know that all of its parent
			// folders do not belong into untrackedParentFolders anymore. Clean
			// it.
			for (int i = 0; i < cnt; i++) {
				int rmode = tw.GetRawMode(i);
				if (i != workingTree && rmode != FileMode.TYPE_MISSING && FileMode.TREE.Equals(rmode)) {
					// Only entries that are actual ancestors of the current
					// path are known to be tracked here. Unrelated folders
					// elsewhere in the walk -- e.g. a sibling subtree that is
					// still a TREE in another comparison tree, such as an
					// uncommitted staged deletion -- must stay in
					// untrackedParentFolders (gh-279). Mirror the scoping
					// copyUntrackedFolders() already uses.
					RemoveAncestorsOf(path);
					break;
				}
			}
		}
		// If the working tree file doesn't exist, it does exist for at least
		// one other so include this difference.
		if (wm == 0) {
			return true;
		}
		// If the path does not appear in the DirCache and its ignored
		// we can avoid returning a result here, but only if its not in any
		// other tree.
		int dm = tw.GetRawMode(dirCache);
		if (dm == FileMode.TYPE_MISSING) {
			if (honorIgnores && wi.IsEntryIgnored()) {
				ignoredPaths.Add(wi.GetEntryPathString());
				int i = 0;
				for (; i < cnt; i++) {
					if (i == dirCache || i == workingTree) {
						continue;
					}
					if (tw.GetRawMode(i) != FileMode.TYPE_MISSING) {
						break;
					}
				}
				// If i is cnt then the path does not appear in any other tree,
				// and this working tree entry can be safely ignored.
				return i != cnt;
			}
			// In working tree and not ignored, and not in DirCache.
			return true;
		}
		// Always include subtrees as WorkingTreeIterator cannot provide
		// efficient elimination of unmodified subtrees.
		if (tw.IsSubtree()) {
			return true;
		}
		// Try the inexpensive comparisons between index and all real trees
		// first. Only if we don't find a diff here we have to bother with
		// the working tree
		for (int i = 0; i < cnt; i++) {
			if (i == dirCache || i == workingTree) {
				continue;
			}
			if (tw.GetRawMode(i) != dm || !tw.IdEqual(i, dirCache)) {
				return true;
			}
		}
		// Only one chance left to detect a diff: between index and working
		// tree. Make use of the WorkingTreeIterator#isModified() method to
		// avoid computing SHA1 on filesystem content if not really needed.
		return wi.IsModified(di == null ? null : di.GetDirCacheEntry(), true, tw.GetObjectReader());
	}

	/*
	 * Copy all entries which are still in untrackedParentFolders and which
	 * belong to a path this treewalk has left into untrackedFolders. It is sure
	 * that we will not find any tracked files underneath these paths. Therefore
	 * these paths definitely belong to untracked folders.
	 *
	 * @param currentPath
	 *            the current path of the treewalk
	 */
	private void CopyUntrackedFolders(string currentPath) {
		string pathToBeSaved = null;
		while (!untrackedParentFolders.IsEmpty() && !currentPath.StartsWithOrdinal(untrackedParentFolders.GetFirst() + '/')) {
			pathToBeSaved = untrackedParentFolders.RemoveFirst();
		}
		if (pathToBeSaved != null) {
			while (!untrackedFolders.IsEmpty() && untrackedFolders.GetLast().StartsWithOrdinal(pathToBeSaved + '/')) {
				untrackedFolders.RemoveLast();
			}
			untrackedFolders.AddLast(pathToBeSaved);
		}
	}

	/*
	 * Remove all entries from untrackedParentFolders which are equal to, or
	 * ancestors of, currentPath. currentPath was just found to be tracked, so
	 * these -- and only these -- stacked folders are no longer candidates for
	 * untrackedParentFolders; entries unrelated to currentPath are left
	 * untouched.
	 *
	 * @param currentPath
	 *            the current path of the treewalk
	 */
	private void RemoveAncestorsOf(string currentPath) {
		Iterator<string> it = untrackedParentFolders.Iterator();
		while (it.HasNext()) {
			string folder = it.Next();
			if (currentPath.Equals(folder) || currentPath.StartsWithOrdinal(folder + '/')) {
				it.Remove();
			}
		}
	}

	private WorkingTreeIterator WorkingTree(TreeWalk tw) {
		return tw.GetTree<WorkingTreeIterator>(workingTree, typeof(WorkingTreeIterator));
	}

	public override bool ShouldBeRecursive() {
		// We cannot compare subtrees in the working tree, so encourage
		// use of recursive walks where the subtrees are always dived into.
		return true;
	}

	public override TreeFilter Clone() {
		return this;
	}

	public override string ToString() {
		return "INDEX_DIFF_FILTER";
		//$NON-NLS-1$
	}

	/*
	 * The method returns the list of ignored files and folders. Only the root
	 * folder of an ignored folder hierarchy is reported. If a/b/c is listed in
	 * the .gitignore then you should not expect a/b/c/d/e/f to be reported
	 * here. Only a/b/c will be reported. Furthermore only ignored files /
	 * folders are returned that are NOT in the index.
	 *
	 * @return ignored paths
	 */
	public virtual Set<string> GetIgnoredPaths() {
		return ignoredPaths;
	}

	/*
	 * <p>Getter for the field <code>untrackedFolders</code>.</p>
	 *
	 * @return all paths of folders which contain only untracked files/folders.
	 *         If on the associated treewalk postorder traversal was turned on
	 *         (see {@link org.eclipse.jgit.treewalk.TreeWalk#setPostOrderTraversal(boolean)}) then an
	 *         empty list will be returned.
	 */
	public virtual List<string> GetUntrackedFolders() {
		ArrayList<string> ret = new ArrayList<string>(untrackedFolders);
		if (!untrackedParentFolders.IsEmpty()) {
			string toBeAdded = untrackedParentFolders.GetLast();
			while (!ret.IsEmpty() && ret.Get(ret.Size() - 1).StartsWithOrdinal(toBeAdded)) {
				ret.Remove(ret.Size() - 1);
			}
			ret.Add(toBeAdded);
		}
		return ret;
	}
}
