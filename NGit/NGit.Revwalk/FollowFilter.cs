/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using ChangedPathTreeFilter = NGit.Treewalk.Filter.ChangedPathTreeFilter;
using DiffConfig = NGit.Diff.DiffConfig;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>Updates the internal path filter to follow copy/renames.</summary>
/// <remarks>
/// <para>
/// This is a special filter that performs <c>AND(path, ANY_DIFF)</c>, but also
/// triggers rename detection so that the path node is updated to include a prior
/// file name as the RevWalk traverses history.
///
/// The renames found will be reported to a
/// <see cref="RenameCallback"/> if one is set.
/// </para><para>
/// Results with this filter are unpredictable if the path being followed is a
/// subdirectory.</para>
/// </remarks>
public class FollowFilter : TreeFilter {
	/// <summary>Create a new tree filter for a user supplied path.</summary>
	/// <param name="path">
	/// the path to filter on. Must not be the empty string. All
	///            trailing '/' characters will be trimmed before string's length
	///            is checked or is used as part of the constructed filter.
	/// </param>
	/// <param name="cfg">diff config specifying rename detection options.</param>
	/// <returns>a new filter for the requested path.</returns>
	/// <exception cref="System.ArgumentException">the path supplied was the empty string.</exception>
	/// <remarks>
	/// <para>
	/// Path strings are relative to the root of the repository. If the user's
	/// input should be assumed relative to a subdirectory of the repository the
	/// caller must prepend the subdirectory's path prior to creating the filter.
	/// </para><para>
	/// Path strings use '/' to delimit directories on all platforms.</para>
	/// </remarks>
	public static FollowFilter Create(string path, DiffConfig cfg) {
		return new FollowFilter(ChangedPathTreeFilter.Create(path), cfg);
	}

	private readonly ChangedPathTreeFilter path;

	internal readonly DiffConfig cfg;

	private global::NGit.Revwalk.RenameCallback renameCallback;

	internal FollowFilter(ChangedPathTreeFilter path, DiffConfig cfg) {
		this.path = path;
		this.cfg = cfg;
	}

	/// <summary>Get the path this filter matches.</summary>
	/// <value>the path this filter matches.</value>
	public virtual string Path => path.Paths.Get(0);

	public override bool Include(TreeWalk walker) {
		return path.Include(walker);
	}

	public override bool ShouldTreeWalk(RevCommit c, RevWalk rw, TreeFilter.MutableBoolean cpfUsed) {
		return path.ShouldTreeWalk(c, rw, cpfUsed);
	}

	public override bool ShouldBeRecursive() {
		return path.ShouldBeRecursive();
	}

	public override Optional<Set<byte[]>> PathsBestEffort => path.PathsBestEffort;

	/// <inheritdoc/>
	public override TreeFilter Clone() {
		return new FollowFilter(path.Clone(), cfg);
	}

	public override string ToString() {
		return "(FOLLOW(" + path.ToString() + "))";
	}

	/// <summary>Get the callback to which renames are reported.</summary>
	/// <value>
	/// the callback to which renames are reported, or <c>null</c>
	///         if none
	/// </value>
	public virtual global::NGit.Revwalk.RenameCallback RenameCallback {
		get {
			return renameCallback;
		}
		set {
			renameCallback = value;
		}
	}
}
