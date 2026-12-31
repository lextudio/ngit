/*
 * Copyright (C) 2025, Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Treewalk.Filter;

using Sharpen;
using ChangedPathFilter = NGit.Internal.Storage.Commitgraph.ChangedPathFilter;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFlag = NGit.Revwalk.RevFlag;
using RevWalk = NGit.Revwalk.RevWalk;
using StringUtils = NGit.Util.StringUtils;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>Filter tree entries that modified the contents of particular file paths.</summary>
/// <remarks>
/// Equivalent to AndTreeFilter(PathFilter, AnyDiffFilter). This filter uses
/// <see cref="ChangedPathFilter"/>
/// (bloom filters) when available to discard commits without diffing their
/// trees.
/// </remarks>
public class ChangedPathTreeFilter : TreeFilter {
	private TreeFilter pathFilter;

	private List<string> paths;

	private List<byte[]> rawPaths;

	/// <summary>Create a TreeFilter for trees modifying one or more user supplied paths.</summary>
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
	public static ChangedPathTreeFilter Create(params string[] paths) {
		return new ChangedPathTreeFilter(paths);
	}

	private ChangedPathTreeFilter(params string[] paths) {
		SetPaths(paths);
	}

	public override bool ShouldTreeWalk(RevCommit c, RevWalk rw, TreeFilter.MutableBoolean cpfUsed) {
		// don't apply cpf to root commits
		// other logic might have overwritten the parentList
		// to shortcut the walk.
		if (c.ParentCount == 0) {
			return true;
		}
		ChangedPathFilter cpf = c.GetChangedPathFilter(rw);
		if (cpf == null) {
			return true;
		}
		if (cpfUsed != null) {
			cpfUsed.OrValue(true);
		}
		// return true if at least one path might exist in cpf
		if (rawPaths.Stream().AnyMatch(new PredicateLambda<byte[]>((arg0) => cpf.MaybeContains(arg0)))) {
			return true;
		}
		if (c.ParentCount == 1) {
			return false;
		}
		// only for merge commits
		RevCommit baseParent = c.GetParent(0);
		if (baseParent.Has(RevFlag.UNINTERESTING)) {
			// merge commit CPF can only redirect to the base parent
			return true;
		}
		return false;
	}

	public override bool Include(TreeWalk walker) {
		return pathFilter.Include(walker) && TreeFilter.ANY_DIFF.Include(walker);
	}

	public override bool ShouldBeRecursive() {
		return pathFilter.ShouldBeRecursive() || TreeFilter.ANY_DIFF.ShouldBeRecursive();
	}

	public override ChangedPathTreeFilter Clone() {
		return this;
	}

	/// <summary>Get the paths this filter matches.</summary>
	/// <value>the paths this filter matches.</value>
	public virtual List<string> Paths => paths;

	/// <summary>Reset the paths this filter matches to a new array of paths.</summary>
	/// <param name="paths">new paths that this filter matches with.</param>
	public virtual void SetPaths(params string[] paths) {
		List<string> filtered = Arrays.Stream<string>(paths).Map<string>(new FunctionLambda<string, string>((s) => StringUtils.Trim(s, '/'))).Collect<List<string>, object>(Collectors.ToList<string>());
		if (filtered.Size() == 0) {
			throw new System.ArgumentException(JGitText.Get().atLeastOnePathIsRequired);
		}
		if (filtered.Stream().AnyMatch(new PredicateLambda<string>((s) => s.IsEmpty() || s.IsBlank()))) {
			throw new System.ArgumentException(JGitText.Get().emptyPathNotPermitted);
		}
		this.paths = filtered;
		this.rawPaths = this.paths.Stream().Map<byte[]>(new FunctionLambda<string, byte[]>((a0_) => Constants.Encode(a0_))).Collect<List<byte[]>, object>(Collectors.ToList<byte[]>());
		if (filtered.Size() == 1) {
			this.pathFilter = PathFilter.Create(paths[0]);
		}
		else {
			this.pathFilter = OrTreeFilter.Create(Arrays.Stream<string>(paths).Map<PathFilter>(new FunctionLambda<string, PathFilter>((a0_) => PathFilter.Create(a0_))).Collect<List<TreeFilter>, object>(Collectors.ToList<TreeFilter>()));
		}
	}

	public override string ToString() {
		return "(CHANGED_PATH(" + pathFilter.ToString() + ")" + " AND " + TreeFilter.ANY_DIFF.ToString() + ")";
	}
}
