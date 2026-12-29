/*
 * Copyright (C) 2010, Google Inc.
 * Copyright (C) 2010, Marc Strapetz <marc.strapetz@syntevo.com> and others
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
 * To be used in combination with a DirCacheIterator: includes only tree entries
 * for which 'skipWorkTree' flag is not set.
 */
public class SkipWorkTreeFilter : TreeFilter {
	/* Index of DirCacheIterator to work on. */
	private readonly int treeIdx;

	/*
	 * Create a filter to work on the specified DirCacheIterator.
	 *
	 * @param treeIdx
	 *            index of DirCacheIterator to work on. If the index does not
	 *            refer to a DirCacheIterator, the filter will include all
	 *            entries.
	 */
	public SkipWorkTreeFilter(int treeIdx) {
		this.treeIdx = treeIdx;
	}

	public override bool Include(TreeWalk walker) {
		DirCacheIterator i = walker.GetTree<DirCacheIterator>(treeIdx, typeof(DirCacheIterator));
		if (i == null) {
			return true;
		}
		DirCacheEntry e = i.GetDirCacheEntry();
		return e == null || !e.IsSkipWorkTree();
	}

	public override bool ShouldBeRecursive() {
		return false;
	}

	public override TreeFilter Clone() {
		return this;
	}

	public override string ToString() {
		return "SkipWorkTree(" + treeIdx + ")";
	}
}
