/*
 * Copyright (C) 2010, Jens Baumgart <jens.baumgart@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Treewalk.Filter;

using Sharpen;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;

/// <summary>
/// Skip <see cref="WorkingTreeIterator"/> entries that
/// appear in gitignore files.
/// </summary>
public class NotIgnoredFilter : TreeFilter {
	private readonly int index;

	/// <summary>Construct a filter to ignore paths known to a particular iterator.</summary>
	/// <param name="workdirTreeIndex">index of the workdir tree in the tree walk</param>
	public NotIgnoredFilter(int workdirTreeIndex) {
		this.index = workdirTreeIndex;
	}

	public override bool Include(TreeWalk tw) {
		WorkingTreeIterator i = tw.GetTree<WorkingTreeIterator>(index, typeof(WorkingTreeIterator));
		return i == null || !i.IsEntryIgnored();
	}

	public override bool ShouldBeRecursive() {
		return false;
	}

	public override TreeFilter Clone() {
		// immutable
		return this;
	}

	public override string ToString() {
		return "NotIgnored(" + index + ")";
	}
}
