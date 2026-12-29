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

/*
 * Updates the internal path filter to follow copy/renames.
 * <p>
 * This is a special filter that performs {@code AND(path, ANY_DIFF)}, but also
 * triggers rename detection so that the path node is updated to include a prior
 * file name as the RevWalk traverses history.
 *
 * The renames found will be reported to a
 * {@link org.eclipse.jgit.revwalk.RenameCallback} if one is set.
 * <p>
 * Results with this filter are unpredictable if the path being followed is a
 * subdirectory.
 */
public class FollowFilter : TreeFilter {
	/*
	 * Create a new tree filter for a user supplied path.
	 * <p>
	 * Path strings are relative to the root of the repository. If the user's
	 * input should be assumed relative to a subdirectory of the repository the
	 * caller must prepend the subdirectory's path prior to creating the filter.
	 * <p>
	 * Path strings use '/' to delimit directories on all platforms.
	 *
	 * @param path
	 *            the path to filter on. Must not be the empty string. All
	 *            trailing '/' characters will be trimmed before string's length
	 *            is checked or is used as part of the constructed filter.
	 * @param cfg
	 *            diff config specifying rename detection options.
	 * @return a new filter for the requested path.
	 * @throws java.lang.IllegalArgumentException
	 *             the path supplied was the empty string.
	 * @since 3.0
	 */
	public static FollowFilter Create(string path, DiffConfig cfg) {
		return new FollowFilter(ChangedPathTreeFilter.Create(path), cfg);
	}

	private readonly ChangedPathTreeFilter path;

	internal readonly DiffConfig cfg;

	private RenameCallback renameCallback;

	internal FollowFilter(ChangedPathTreeFilter path, DiffConfig cfg) {
		this.path = path;
		this.cfg = cfg;
	}

	/*
	 * Get the path this filter matches.
	 *
	 * @return the path this filter matches.
	 */
	public virtual string GetPath() {
		return path.GetPaths().Get(0);
	}

	public override bool Include(TreeWalk walker) {
		return path.Include(walker);
	}

	public override bool ShouldTreeWalk(RevCommit c, RevWalk rw, TreeFilter.MutableBoolean cpfUsed) {
		return path.ShouldTreeWalk(c, rw, cpfUsed);
	}

	public override bool ShouldBeRecursive() {
		return path.ShouldBeRecursive();
	}

	public override Optional<Set<byte[]>> GetPathsBestEffort() {
		return path.GetPathsBestEffort();
	}

	/* {@inheritDoc} */
	public override TreeFilter Clone() {
		return new FollowFilter(path.Clone(), cfg);
	}

	public override string ToString() {
		return "(FOLLOW(" + path.ToString() + "))";
	}

	/*
	 * Get the callback to which renames are reported.
	 *
	 * @return the callback to which renames are reported, or <code>null</code>
	 *         if none
	 */
	public virtual RenameCallback GetRenameCallback() {
		return renameCallback;
	}

	/*
	 * Sets the callback to which renames shall be reported.
	 *
	 * @param callback
	 *            the callback to use
	 */
	public virtual void SetRenameCallback(RenameCallback callback) {
		renameCallback = callback;
	}
}
