/*
 * Copyright (C) 2008, Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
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

/// <summary>Includes tree entries only if they match the configured path.</summary>
/// <remarks>
/// Applications should use
/// <see cref="PathFilterGroup"/> to connect these
/// into a tree filter graph, as the group supports breaking out of traversal
/// once it is known the path can never match.
/// </remarks>
public class PathFilter : TreeFilter {
	/// <summary>Create a new tree filter for a user supplied path.</summary>
	/// <param name="path">
	/// the path to filter on. Must not be the empty string. All
	///            trailing '/' characters will be trimmed before string's length
	///            is checked or is used as part of the constructed filter.
	/// </param>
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
	public static PathFilter Create(string path) {
		while (path.EndsWithOrdinal("/")) {
			path = path.SubstringTo(0, path.Length - 1);
		}
		if (path.Length == 0) {
			throw new System.ArgumentException(JGitText.Get().emptyPathNotPermitted);
		}
		return new PathFilter(path);
	}

	internal readonly string pathStr;

	internal readonly byte[] pathRaw;

	private PathFilter(string s) {
		pathStr = s;
		pathRaw = Constants.Encode(pathStr);
	}

	/// <summary>Get the path this filter matches.</summary>
	/// <value>the path this filter matches.</value>
	public virtual string Path => pathStr;

	public override bool Include(TreeWalk walker) {
		return MatchFilter(walker) <= 0;
	}

	public override int MatchFilter(TreeWalk walker) {
		return walker.IsPathMatch(pathRaw, pathRaw.Length);
	}

	public override bool ShouldBeRecursive() {
		foreach (byte b in pathRaw) {
			if (b == '/') {
				return true;
			}
		}
		return false;
	}

	public override Optional<Set<byte[]>> PathsBestEffort {
		get {
			Set<byte[]> s = Collections.Singleton<byte[]>(pathRaw);
			return Optional.Of<Set<byte[]>>(s);
		}
	}

	/// <inheritdoc/>
	public override PathFilter Clone() {
		return this;
	}

	public override string ToString() {
		return "PATH(\"" + pathStr + "\")";
	}

	/// <summary>
	/// Whether the path length of this filter matches the length of the current
	/// path of the supplied TreeWalk.
	/// </summary>
	/// <param name="walker">The walk to check against.</param>
	/// <returns>
	/// <c>true</c> if the path length of this filter matches the length
	///         of the current path of the supplied TreeWalk.
	/// </returns>
	public virtual bool IsDone(TreeWalk walker) {
		return pathRaw.Length == walker.PathLength;
	}
}
