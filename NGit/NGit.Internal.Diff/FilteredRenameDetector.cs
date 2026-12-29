/*
 * Copyright (C) 2022, Simeon Andreev and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Diff;

using Sharpen;
using DiffEntry = NGit.Diff.DiffEntry;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using RenameDetector = NGit.Diff.RenameDetector;
using Repository = NGit.Repository;

/*
 * Provides rename detection in special cases such as blame, where only a subset
 * of the renames detected by {@link RenameDetector} is of interest.
 */
public class FilteredRenameDetector {
	private readonly RenameDetector renameDetector;

	/*
	 * @param repository
	 *            The repository in which to check for renames.
	 */
	public FilteredRenameDetector(Repository repository) : this(new RenameDetector(repository)) {
	}

	/*
	 * @param renameDetector
	 *            The {@link RenameDetector} to use when checking for renames.
	 */
	public FilteredRenameDetector(RenameDetector renameDetector) {
		this.renameDetector = renameDetector;
	}

	/*
	 * Compute diff entries
	 *
	 * @param diffs
	 *            The set of changes to check.
	 * @param pathFilter
	 *            Filter out changes that didn't affect this path.
	 * @return The subset of changes that affect only the filtered path.
	 * @throws IOException
	 *             if an IO error occurred
	 */
	public virtual List<DiffEntry> Compute(List<DiffEntry> diffs, PathFilter pathFilter) {
		return Compute(diffs, Arrays.AsList<PathFilter>(pathFilter));
	}

	/*
	 * Tries to avoid computation overhead in {@link RenameDetector#compute()}
	 * by filtering diffs related to the path filters only.
	 * <p>
	 * Note: current implementation only optimizes added or removed diffs,
	 * further optimization is possible.
	 *
	 * @param changes
	 *            The set of changes to check.
	 * @param pathFilters
	 *            Filter out changes that didn't affect these paths.
	 * @return The subset of changes that affect only the filtered paths.
	 * @throws IOException
	 *             if an IO error occurred
	 * @see RenameDetector#compute()
	 */
	public virtual List<DiffEntry> Compute(List<DiffEntry> changes, List<PathFilter> pathFilters) {
		if (pathFilters == null) {
			throw new System.ArgumentException("Must specify path filters");
			//$NON-NLS-1$
		}
		Set<string> paths = new HashSet<string>(pathFilters.Size());
		foreach (PathFilter pathFilter in pathFilters) {
			paths.Add(pathFilter.GetPath());
		}
		List<DiffEntry> filtered = new ArrayList<DiffEntry>();
		// For new path: skip ADD's that don't match given paths
		foreach (DiffEntry diff in changes) {
			DiffEntry.ChangeType changeType = diff.GetChangeType();
			if (changeType != DiffEntry.ChangeType.ADD || paths.Contains(diff.GetNewPath())) {
				filtered.Add(diff);
			}
		}
		renameDetector.Reset();
		renameDetector.AddAll(filtered);
		List<DiffEntry> sourceChanges = renameDetector.Compute();
		filtered.Clear();
		// For old path: skip DELETE's that don't match given paths
		foreach (DiffEntry diff in changes) {
			DiffEntry.ChangeType changeType = diff.GetChangeType();
			if (changeType != DiffEntry.ChangeType.DELETE || paths.Contains(diff.GetOldPath())) {
				filtered.Add(diff);
			}
		}
		renameDetector.Reset();
		renameDetector.AddAll(filtered);
		List<DiffEntry> targetChanges = renameDetector.Compute();
		List<DiffEntry> result = new ArrayList<DiffEntry>();
		foreach (DiffEntry sourceChange in sourceChanges) {
			if (paths.Contains(sourceChange.GetNewPath())) {
				result.Add(sourceChange);
			}
		}
		foreach (DiffEntry targetChange in targetChanges) {
			if (paths.Contains(targetChange.GetOldPath())) {
				result.Add(targetChange);
			}
		}
		renameDetector.Reset();
		return result;
	}
}
