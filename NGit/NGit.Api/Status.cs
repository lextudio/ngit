/*
 * Copyright (C) 2011, 2013 Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using IndexDiff = NGit.IndexDiff;

/*
 * A class telling where the working-tree, the index and the current HEAD differ
 * from each other. Collections are exposed containing the paths of the modified
 * files. E.g. to find out which files are dirty in the working tree (modified
 * but not added) you would inspect the collection returned by
 * {@link #getModified()}.
 * <p>
 * The same path can be returned by multiple getters. E.g. if a modification has
 * been added to the index and afterwards the corresponding working tree file is
 * again modified this path will be returned by {@link #getModified()} and
 * {@link #getChanged()}
 */
public class Status {
	private readonly IndexDiff diff;

	private readonly bool clean;

	private readonly bool hasUncommittedChanges;

	/*
	 * Constructor for Status.
	 *
	 * @param diff
	 *            the {@link org.eclipse.jgit.lib.IndexDiff} having the status
	 */
	public Status(IndexDiff diff) {
		this.diff = diff;
		hasUncommittedChanges = !diff.Added.IsEmpty() || !diff.Changed.IsEmpty() || !diff.Removed.IsEmpty() || !diff.Missing.IsEmpty() || !diff.Modified.IsEmpty() || !diff.Conflicting.IsEmpty();
		clean = !hasUncommittedChanges && diff.Untracked.IsEmpty();
	}

	/*
	 * Whether the status is clean
	 *
	 * @return {@code true} if no differences exist between the working-tree,
	 *         the index, and the current HEAD, {@code false} if differences do
	 *         exist
	 */
	public virtual bool IsClean => clean;

	/*
	 * Whether there are uncommitted changes
	 *
	 * @return {@code true} if any tracked file is changed
	 * @since 3.2
	 */
	public virtual bool HasUncommittedChanges() {
		return hasUncommittedChanges;
	}

	/*
	 * Get files added to the index
	 *
	 * @return list of files added to the index, not in HEAD (e.g. what you get
	 *         if you call {@code git add ...} on a newly created file)
	 */
	public virtual Set<string> Added => Collections.UnmodifiableSet<string>(diff.Added);

	/*
	 * Get changed files from HEAD to index
	 *
	 * @return list of files changed from HEAD to index (e.g. what you get if
	 *         you modify an existing file and call 'git add ...' on it)
	 */
	public virtual Set<string> Changed => Collections.UnmodifiableSet<string>(diff.Changed);

	/*
	 * Get removed files
	 *
	 * @return list of files removed from index, but in HEAD (e.g. what you get
	 *         if you call 'git rm ...' on a existing file)
	 */
	public virtual Set<string> Removed => Collections.UnmodifiableSet<string>(diff.Removed);

	/*
	 * Get missing files
	 *
	 * @return list of files in index, but not filesystem (e.g. what you get if
	 *         you call 'rm ...' on a existing file)
	 */
	public virtual Set<string> Missing => Collections.UnmodifiableSet<string>(diff.Missing);

	/*
	 * Get modified files relative to the index
	 *
	 * @return list of files modified on disk relative to the index (e.g. what
	 *         you get if you modify an existing file without adding it to the
	 *         index)
	 */
	public virtual Set<string> Modified => Collections.UnmodifiableSet<string>(diff.Modified);

	/*
	 * Get untracked files
	 *
	 * @return list of files that are not ignored, and not in the index. (e.g.
	 *         what you get if you create a new file without adding it to the
	 *         index)
	 */
	public virtual Set<string> Untracked => Collections.UnmodifiableSet<string>(diff.Untracked);

	/*
	 * Get untracked folders
	 *
	 * @return set of directories that are not ignored, and not in the index.
	 */
	public virtual Set<string> UntrackedFolders => Collections.UnmodifiableSet<string>(diff.UntrackedFolders);

	/*
	 * Get conflicting files
	 *
	 * @return list of files that are in conflict. (e.g what you get if you
	 *         modify file that was modified by someone else in the meantime)
	 */
	public virtual Set<string> Conflicting => Collections.UnmodifiableSet<string>(diff.Conflicting);

	/*
	 * Get StageState of conflicting files
	 *
	 * @return a map from conflicting path to its
	 *         {@link org.eclipse.jgit.lib.IndexDiff.StageState}.
	 * @since 3.0
	 */
	public virtual Map<string, IndexDiff.StageState> ConflictingStageState => Collections.UnmodifiableMap<string, IndexDiff.StageState>(diff.ConflictingStageStates);

	/*
	 * Get ignored files which are not in the index
	 *
	 * @return set of files and folders that are ignored and not in the index.
	 */
	public virtual Set<string> IgnoredNotInIndex => Collections.UnmodifiableSet<string>(diff.IgnoredNotInIndex);

	/*
	 * Get uncommitted changes, i.e. all files changed in the index or working
	 * tree
	 *
	 * @return set of files and folders that are known to the repo and changed
	 *         either in the index or in the working tree.
	 * @since 3.2
	 */
	public virtual Set<string> UncommittedChanges {
		get {
			Set<string> uncommittedChanges = new HashSet<string>();
			uncommittedChanges.AddAll(diff.Added);
			uncommittedChanges.AddAll(diff.Changed);
			uncommittedChanges.AddAll(diff.Removed);
			uncommittedChanges.AddAll(diff.Missing);
			uncommittedChanges.AddAll(diff.Modified);
			uncommittedChanges.AddAll(diff.Conflicting);
			return uncommittedChanges;
		}
	}

	public override string ToString() {
		if (IsClean) {
			return "Working tree is clean";
		}
		StringBuilder sb = new StringBuilder("Git Status [\n");
		AppendSection(sb, "Added", diff.Added);
		AppendSection(sb, "Modified", diff.Modified);
		AppendSection(sb, "Removed", diff.Removed);
		AppendSection(sb, "Changed", diff.Changed);
		AppendSection(sb, "Missing", diff.Missing);
		AppendSection(sb, "Conflicting", diff.Conflicting);
		AppendSection(sb, "Untracked", diff.Untracked);
		sb.Append("]");
		return sb.ToString().TrimAscii();
	}

	private void AppendSection(StringBuilder sb, string sectionName, Set<string> sectionCollection) {
		if (!sectionCollection.IsEmpty()) {
			sb.Append(sectionName);
			sb.Append(" : ");
			sb.Append(sectionCollection.Size());
			sb.Append("\n");
		}
	}
}
