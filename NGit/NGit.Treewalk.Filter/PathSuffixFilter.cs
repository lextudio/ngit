/*
 * Copyright (C) 2009, 2021 Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Treewalk.Filter;

using Sharpen;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using TreeWalk = NGit.Treewalk.TreeWalk;

/*
 * Includes tree entries only if they end with the configured path (suffix
 * match).
 * <p>
 * For example, <code>PathSuffixFilter.create(".txt")</code> will match all
 * paths ending in <code>.txt</code>.
 * <p>
 * Using this filter is recommended instead of filtering the entries using
 * {@link org.eclipse.jgit.treewalk.TreeWalk#getPathString()} and
 * <code>endsWith</code> or some other type of string match function.
 */
public class PathSuffixFilter : TreeFilter {
	/*
	 * Create a new tree filter for a user supplied path suffix.
	 * <p>
	 * Path strings use '/' to delimit directories on all platforms.
	 *
	 * @param path
	 *            the path suffix to filter on. Must not be the empty string.
	 * @return a new filter for the requested path.
	 * @throws java.lang.IllegalArgumentException
	 *             the path supplied was the empty string.
	 */
	public static PathSuffixFilter Create(string path) {
		if (path.Length == 0) {
			throw new System.ArgumentException(JGitText.Get().emptyPathNotPermitted);
		}
		return new PathSuffixFilter(path);
	}

	internal readonly string pathStr;

	internal readonly byte[] pathRaw;

	private PathSuffixFilter(string s) {
		pathStr = s;
		pathRaw = Constants.Encode(pathStr);
	}

	public override TreeFilter Clone() {
		return this;
	}

	public override bool Include(TreeWalk walker) {
		if (walker.IsSubtree()) {
			return true;
		}
		return walker.IsPathSuffix(pathRaw, pathRaw.Length);
	}

	public override int MatchFilter(TreeWalk walker) {
		if (walker.IsSubtree()) {
			return -1;
		}
		return base.MatchFilter(walker);
	}

	public override bool ShouldBeRecursive() {
		return true;
	}
}
