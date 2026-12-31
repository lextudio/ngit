/*
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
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
using JGitText = NGit.Internal.JGitText;
using RawParseUtils = NGit.Util.RawParseUtils;
using StopWalkException = NGit.Errors.StopWalkException;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>Includes tree entries only if they match one or more configured paths.</summary>
/// <remarks>
/// <para>
/// Operates like <see cref="PathFilter"/> but causes
/// the walk to abort as soon as the tree can no longer match any of the paths
/// within the group. This may bypass the boolean logic of a higher level AND or
/// OR group, but does improve performance for the common case of examining one
/// or more modified paths.
/// </para><para>
/// This filter is effectively an OR group around paths, with the early abort
/// feature described above.</para>
/// </remarks>
public class PathFilterGroup {
	/// <summary>Create a collection of path filters from Java strings.</summary>
	/// <param name="paths">the paths to test against. Must have at least one entry.</param>
	/// <returns>a new filter for the list of paths supplied.</returns>
	/// <remarks>
	/// <para>
	/// Path strings are relative to the root of the repository. If the user's
	/// input should be assumed relative to a subdirectory of the repository the
	/// caller must prepend the subdirectory's path prior to creating the filter.
	/// </para><para>
	/// Path strings use '/' to delimit directories on all platforms.
	/// </para><para>
	/// Paths may appear in any order within the collection. Sorting may be done
	/// internally when the group is constructed if doing so will improve path
	/// matching performance.</para>
	/// </remarks>
	public static TreeFilter CreateFromStrings(Collection<string> paths) {
		if (paths.IsEmpty()) {
			throw new System.ArgumentException(JGitText.Get().atLeastOnePathIsRequired);
		}
		PathFilter[] p = new PathFilter[paths.Size()];
		int i = 0;
		foreach (string s in paths) {
			p[i++] = PathFilter.Create(s);
		}
		return Create(p);
	}

	/// <summary>Create a collection of path filters from Java strings.</summary>
	/// <param name="paths">the paths to test against. Must have at least one entry.</param>
	/// <returns>a new filter for the paths supplied.</returns>
	/// <remarks>
	/// <para>
	/// Path strings are relative to the root of the repository. If the user's
	/// input should be assumed relative to a subdirectory of the repository the
	/// caller must prepend the subdirectory's path prior to creating the filter.
	/// </para><para>
	/// Path strings use '/' to delimit directories on all platforms.
	/// </para><para>
	/// Paths may appear in any order. Sorting may be done internally when the
	/// group is constructed if doing so will improve path matching performance.</para>
	/// </remarks>
	public static TreeFilter CreateFromStrings(params string[] paths) {
		if (paths.Length == 0) {
			throw new System.ArgumentException(JGitText.Get().atLeastOnePathIsRequired);
		}
		int length = paths.Length;
		PathFilter[] p = new PathFilter[length];
		for (int i = 0; i < length; i++) {
			p[i] = PathFilter.Create(paths[i]);
		}
		return Create(p);
	}

	/// <summary>Create a collection of path filters.</summary>
	/// <param name="paths">the paths to test against. Must have at least one entry.</param>
	/// <returns>a new filter for the list of paths supplied.</returns>
	/// <remarks>
	/// Paths may appear in any order within the collection. Sorting may be done
	/// internally when the group is constructed if doing so will improve path
	/// matching performance.
	/// </remarks>
	public static TreeFilter Create(Collection<PathFilter> paths) {
		if (paths.IsEmpty()) {
			throw new System.ArgumentException(JGitText.Get().atLeastOnePathIsRequired);
		}
		PathFilter[] p = new PathFilter[paths.Size()];
		paths.ToArray<PathFilter>(p);
		return Create(p);
	}

	private static TreeFilter Create(PathFilter[] p) {
		if (p.Length == 1) {
			return new PathFilterGroup.Single(p[0]);
		}
		return new PathFilterGroup.Group(p);
	}

	internal class Single : TreeFilter {
		internal readonly PathFilter path;

		internal readonly byte[] raw;

		internal Single(PathFilter p) {
			path = p;
			raw = path.pathRaw;
		}

		public override bool Include(TreeWalk walker) {
			int cmp = walker.IsPathPrefix(raw, raw.Length);
			if (cmp > 0) {
				throw StopWalkException.Instance;
			}
			return cmp == 0;
		}

		public override bool ShouldBeRecursive() {
			return path.ShouldBeRecursive();
		}

		public override TreeFilter Clone() {
			return this;
		}

		public override string ToString() {
			return "FAST_" + path.ToString();
			//$NON-NLS-1$
		}
	}

	internal class Group : TreeFilter {
		internal ByteArraySet fullpaths;

		internal ByteArraySet prefixes;

		internal byte[] max;

		internal Group(PathFilter[] pathFilters) {
			fullpaths = new ByteArraySet(pathFilters.Length);
			prefixes = new ByteArraySet(pathFilters.Length / 5);
			// 5 is an empirically derived ratio of #paths/#prefixes from:
			// egit/jgit: 8
			// git: 5
			// linux kernel: 13
			// eclipse.platform.ui: 7
			max = pathFilters[0].pathRaw;
			ByteArraySet.Hasher hasher = new ByteArraySet.Hasher(null, 0);
			foreach (PathFilter pf in pathFilters) {
				hasher.Init(pf.pathRaw, pf.pathRaw.Length);
				while (hasher.HasNext()) {
					int hash = hasher.NextHash();
					if (hasher.HasNext()) {
						prefixes.AddIfAbsent(pf.pathRaw, hasher.Length(), hash);
					}
				}
				fullpaths.AddIfAbsent(pf.pathRaw, pf.pathRaw.Length, hasher.GetHash());
				if (Compare(max, pf.pathRaw) < 0) {
					max = pf.pathRaw;
				}
			}
			// Adjust max for the git sort order. A path we compare
			// with may end with a slash at any position (but the
			// first, but we ignore that here since it's not relevant).
			// Such paths must be included in the processing
			// before we can give up and throw a StopWalkException.
			byte[] newMax = new byte[max.Length + 1];
			for (int i = 0; i < max.Length; ++i) {
				if ((max[i] & 0xFF) < '/') {
					newMax[i] = unchecked((byte)('/'));
				}
				else {
					newMax[i] = max[i];
				}
			}
			newMax[newMax.Length - 1] = unchecked((byte)('/'));
			max = newMax;
		}

		internal static int Compare(byte[] a, byte[] b) {
			int i = 0;
			while (i < a.Length && i < b.Length) {
				int ba = a[i] & 0xFF;
				int bb = b[i] & 0xFF;
				int cmp = ba - bb;
				if (cmp != 0) {
					return cmp;
				}
				++i;
			}
			return a.Length - b.Length;
		}

		public override bool Include(TreeWalk walker) {
			byte[] rp = walker.RawPath;
			ByteArraySet.Hasher hasher = new ByteArraySet.Hasher(rp, walker.PathLength);
			while (hasher.HasNext()) {
				int hash = hasher.NextHash();
				if (fullpaths.Contains(rp, hasher.Length(), hash)) {
					return true;
				}
				if (!hasher.HasNext() && walker.IsSubtree && prefixes.Contains(rp, hasher.Length(), hash)) {
					return true;
				}
			}
			int cmp = walker.IsPathPrefix(max, max.Length);
			if (cmp > 0) {
				throw StopWalkException.Instance;
			}
			return false;
		}

		public override bool ShouldBeRecursive() {
			return !prefixes.IsEmpty;
		}

		public override Optional<Set<byte[]>> PathsBestEffort {
			get {
				Set<byte[]> result = fullpaths.ToSet();
				if (result.IsEmpty()) {
					return Optional.Empty<Set<byte[]>>();
				}
				return Optional.Of<Set<byte[]>>(result);
			}
		}

		public override TreeFilter Clone() {
			return this;
		}

		public override string ToString() {
			StringBuilder r = new StringBuilder();
			r.Append("FAST(");
			//$NON-NLS-1$
			bool first = true;
			foreach (byte[] p in fullpaths.ToArray()) {
				if (!first) {
					r.Append(" OR ");
					//$NON-NLS-1$
				}
				r.Append(RawParseUtils.Decode(p));
				first = false;
			}
			r.Append(")");
			//$NON-NLS-1$
			return r.ToString();
		}
	}
}
