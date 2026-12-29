/*
 * Copyright (C) 2013, Robin Rosenberg <robin.rosenberg@dewire.com> and others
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
using TreeWalk = NGit.Treewalk.TreeWalk;

/*
 * A filter for extracting changes between two versions of the dircache. In
 * addition to what {@link org.eclipse.jgit.treewalk.filter.TreeFilter#ANY_DIFF}
 * would do, it also detects changes that will affect decorations and show up in
 * an attempt to commit.
 */
public sealed class InterIndexDiffFilter : TreeFilter {
	private const int baseTree = 0;

	/*
	 * Predefined InterIndexDiffFilter for finding changes between two dircaches
	 */
	public static readonly TreeFilter INSTANCE = new InterIndexDiffFilter();

	public override bool Include(TreeWalk walker) {
		int n = walker.GetTreeCount();
		if (n == 1) {
			return true;
		}
		int m = walker.GetRawMode(baseTree);
		for (int i = 1; i < n; i++) {
			DirCacheIterator baseDirCache = walker.GetTree<DirCacheIterator>(baseTree, typeof(DirCacheIterator));
			DirCacheIterator newDirCache = walker.GetTree<DirCacheIterator>(i, typeof(DirCacheIterator));
			if (baseDirCache != null && newDirCache != null) {
				DirCacheEntry baseDci = baseDirCache.GetDirCacheEntry();
				DirCacheEntry newDci = newDirCache.GetDirCacheEntry();
				if (baseDci != null && newDci != null) {
					if (baseDci.IsAssumeValid() != newDci.IsAssumeValid()) {
						return true;
					}
					if (baseDci.IsAssumeValid()) {
						return false;
					}
				}
			}
			if (walker.GetRawMode(i) != m || !walker.IdEqual(i, baseTree)) {
				return true;
			}
		}
		return false;
	}

	public override bool ShouldBeRecursive() {
		return false;
	}

	public override TreeFilter Clone() {
		return this;
	}

	public override string ToString() {
		return "INTERINDEX_DIFF";
		//$NON-NLS-1$
	}
}
