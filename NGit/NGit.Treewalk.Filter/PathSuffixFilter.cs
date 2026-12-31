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

/// <summary>
/// Includes tree entries only if they end with the configured path (suffix
/// match).
/// </summary>
/// <remarks>
/// <para>
/// For example, <c>PathSuffixFilter.create(".txt")</c> will match all
/// paths ending in <c>.txt</c>.
/// </para><para>
/// Using this filter is recommended instead of filtering the entries using
/// <see cref="TreeWalk.PathString"/> and
/// <c>endsWith</c> or some other type of string match function.</para>
/// </remarks>
public class PathSuffixFilter : TreeFilter {
	/// <summary>Create a new tree filter for a user supplied path suffix.</summary>
	/// <param name="path">the path suffix to filter on. Must not be the empty string.</param>
	/// <returns>a new filter for the requested path.</returns>
	/// <exception cref="System.ArgumentException">the path supplied was the empty string.</exception>
	/// <remarks>Path strings use '/' to delimit directories on all platforms.</remarks>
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
		if (walker.IsSubtree) {
			return true;
		}
		return walker.IsPathSuffix(pathRaw, pathRaw.Length);
	}

	public override int MatchFilter(TreeWalk walker) {
		if (walker.IsSubtree) {
			return -1;
		}
		return base.MatchFilter(walker);
	}

	public override bool ShouldBeRecursive() {
		return true;
	}
}
