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

/// <summary>
/// Provides rename detection in special cases such as blame, where only a subset
/// of the renames detected by <see cref="RenameDetector"/> is of interest.
/// </summary>
public class FilteredRenameDetector {
	private readonly RenameDetector renameDetector;

	/// <param name="repository">The repository in which to check for renames.</param>
	public FilteredRenameDetector(Repository repository) : this(new RenameDetector(repository)) {
	}

	/// <param name="renameDetector">The <see cref="RenameDetector"/> to use when checking for renames.</param>
	public FilteredRenameDetector(RenameDetector renameDetector) {
		this.renameDetector = renameDetector;
	}

	/// <summary>Compute diff entries</summary>
	/// <param name="diffs">The set of changes to check.</param>
	/// <param name="pathFilter">Filter out changes that didn't affect this path.</param>
	/// <returns>The subset of changes that affect only the filtered path.</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual List<DiffEntry> Compute(List<DiffEntry> diffs, PathFilter pathFilter) {
		return Compute(diffs, Arrays.AsList<PathFilter>(pathFilter));
	}

	/// <summary>
	/// Tries to avoid computation overhead in <see cref="RenameDetector.Compute"/>
	/// by filtering diffs related to the path filters only.
	/// </summary>
	/// <param name="changes">The set of changes to check.</param>
	/// <param name="pathFilters">Filter out changes that didn't affect these paths.</param>
	/// <returns>The subset of changes that affect only the filtered paths.</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <seealso cref="RenameDetector.Compute"/>
	/// <remarks>
	/// Note: current implementation only optimizes added or removed diffs,
	/// further optimization is possible.
	/// </remarks>
	public virtual List<DiffEntry> Compute(List<DiffEntry> changes, List<PathFilter> pathFilters) {
		if (pathFilters == null) {
			throw new System.ArgumentException("Must specify path filters");
			//$NON-NLS-1$
		}
		Set<string> paths = new HashSet<string>(pathFilters.Size());
		foreach (PathFilter pathFilter in pathFilters) {
			paths.Add(pathFilter.Path);
		}
		List<DiffEntry> filtered = new ArrayList<DiffEntry>();
		// For new path: skip ADD's that don't match given paths
		foreach (DiffEntry diff in changes) {
			DiffEntry.ChangeType changeType = diff.GetChangeType();
			if (changeType != DiffEntry.ChangeType.Add || paths.Contains(diff.NewPath)) {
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
			if (changeType != DiffEntry.ChangeType.Delete || paths.Contains(diff.OldPath)) {
				filtered.Add(diff);
			}
		}
		renameDetector.Reset();
		renameDetector.AddAll(filtered);
		List<DiffEntry> targetChanges = renameDetector.Compute();
		List<DiffEntry> result = new ArrayList<DiffEntry>();
		foreach (DiffEntry sourceChange in sourceChanges) {
			if (paths.Contains(sourceChange.NewPath)) {
				result.Add(sourceChange);
			}
		}
		foreach (DiffEntry targetChange in targetChanges) {
			if (paths.Contains(targetChange.OldPath)) {
				result.Add(targetChange);
			}
		}
		renameDetector.Reset();
		return result;
	}
}
