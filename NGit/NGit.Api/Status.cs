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

/// <summary>
/// A class telling where the working-tree, the index and the current HEAD differ
/// from each other. Collections are exposed containing the paths of the modified
/// files. E.g. to find out which files are dirty in the working tree (modified
/// but not added) you would inspect the collection returned by
/// <see cref="Status.Modified"/>.
/// </summary>
/// <remarks>
/// The same path can be returned by multiple getters. E.g. if a modification has
/// been added to the index and afterwards the corresponding working tree file is
/// again modified this path will be returned by <see cref="Status.Modified"/> and
/// <see cref="Status.Changed"/>
/// </remarks>
public class Status {
	private readonly IndexDiff diff;

	private readonly bool clean;

	private readonly bool hasUncommittedChanges;

	/// <summary>Constructor for Status.</summary>
	/// <param name="diff">the <see cref="IndexDiff"/> having the status</param>
	public Status(IndexDiff diff) {
		this.diff = diff;
		hasUncommittedChanges = !diff.Added.IsEmpty() || !diff.Changed.IsEmpty() || !diff.Removed.IsEmpty() || !diff.Missing.IsEmpty() || !diff.Modified.IsEmpty() || !diff.Conflicting.IsEmpty();
		clean = !hasUncommittedChanges && diff.Untracked.IsEmpty();
	}

	/// <summary>Whether the status is clean</summary>
	/// <value>
	/// <c>true</c> if no differences exist between the working-tree,
	///         the index, and the current HEAD, <c>false</c> if differences do
	///         exist
	/// </value>
	public virtual bool IsClean => clean;

	/// <summary>Whether there are uncommitted changes</summary>
	/// <returns><c>true</c> if any tracked file is changed</returns>
	public virtual bool HasUncommittedChanges() {
		return hasUncommittedChanges;
	}

	/// <summary>Get files added to the index</summary>
	/// <value>
	/// list of files added to the index, not in HEAD (e.g. what you get
	///         if you call <c>git add ...</c> on a newly created file)
	/// </value>
	public virtual Set<string> Added => Collections.UnmodifiableSet<string>(diff.Added);

	/// <summary>Get changed files from HEAD to index</summary>
	/// <value>
	/// list of files changed from HEAD to index (e.g. what you get if
	///         you modify an existing file and call 'git add ...' on it)
	/// </value>
	public virtual Set<string> Changed => Collections.UnmodifiableSet<string>(diff.Changed);

	/// <summary>Get removed files</summary>
	/// <value>
	/// list of files removed from index, but in HEAD (e.g. what you get
	///         if you call 'git rm ...' on a existing file)
	/// </value>
	public virtual Set<string> Removed => Collections.UnmodifiableSet<string>(diff.Removed);

	/// <summary>Get missing files</summary>
	/// <value>
	/// list of files in index, but not filesystem (e.g. what you get if
	///         you call 'rm ...' on a existing file)
	/// </value>
	public virtual Set<string> Missing => Collections.UnmodifiableSet<string>(diff.Missing);

	/// <summary>Get modified files relative to the index</summary>
	/// <value>
	/// list of files modified on disk relative to the index (e.g. what
	///         you get if you modify an existing file without adding it to the
	///         index)
	/// </value>
	public virtual Set<string> Modified => Collections.UnmodifiableSet<string>(diff.Modified);

	/// <summary>Get untracked files</summary>
	/// <value>
	/// list of files that are not ignored, and not in the index. (e.g.
	///         what you get if you create a new file without adding it to the
	///         index)
	/// </value>
	public virtual Set<string> Untracked => Collections.UnmodifiableSet<string>(diff.Untracked);

	/// <summary>Get untracked folders</summary>
	/// <value>set of directories that are not ignored, and not in the index.</value>
	public virtual Set<string> UntrackedFolders => Collections.UnmodifiableSet<string>(diff.UntrackedFolders);

	/// <summary>Get conflicting files</summary>
	/// <value>
	/// list of files that are in conflict. (e.g what you get if you
	///         modify file that was modified by someone else in the meantime)
	/// </value>
	public virtual Set<string> Conflicting => Collections.UnmodifiableSet<string>(diff.Conflicting);

	/// <summary>Get StageState of conflicting files</summary>
	/// <value>
	/// a map from conflicting path to its
	///         <see cref="IndexDiff.StageState"/>.
	/// </value>
	public virtual Map<string, IndexDiff.StageState> ConflictingStageState => Collections.UnmodifiableMap<string, IndexDiff.StageState>(diff.ConflictingStageStates);

	/// <summary>Get ignored files which are not in the index</summary>
	/// <value>set of files and folders that are ignored and not in the index.</value>
	public virtual Set<string> IgnoredNotInIndex => Collections.UnmodifiableSet<string>(diff.IgnoredNotInIndex);

	/// <summary>
	/// Get uncommitted changes, i.e. all files changed in the index or working
	/// tree
	/// </summary>
	/// <value>
	/// set of files and folders that are known to the repo and changed
	///         either in the index or in the working tree.
	/// </value>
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
