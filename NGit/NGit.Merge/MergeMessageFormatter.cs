/*
 * Copyright (C) 2010-2012, Robin Stocker <robin@nibor.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Merge;

using Sharpen;
using ChangeIdUtil = NGit.Util.ChangeIdUtil;
using Constants = NGit.Constants;
using ObjectId = NGit.ObjectId;
using Ref = NGit.Ref;
using Repository = NGit.Repository;
using StringUtils = NGit.Util.StringUtils;

/*
 * Formatter for constructing the commit message for a merge commit.
 * <p>
 * The format should be the same as C Git does it, for compatibility.
 */
public class MergeMessageFormatter {
	/*
	 * Construct the merge commit message.
	 *
	 * @param refsToMerge
	 *            the refs which will be merged
	 * @param target
	 *            the branch ref which will be merged into
	 * @return merge commit message
	 */
	public virtual string Format(List<Ref> refsToMerge, Ref target) {
		StringBuilder sb = new StringBuilder();
		sb.Append("Merge ");
		//$NON-NLS-1$
		List<string> branches = new ArrayList<string>();
		List<string> remoteBranches = new ArrayList<string>();
		List<string> tags = new ArrayList<string>();
		List<string> commits = new ArrayList<string>();
		List<string> others = new ArrayList<string>();
		foreach (Ref @ref in refsToMerge) {
			if (@ref.GetName().StartsWithOrdinal(Constants.R_HEADS)) {
				branches.Add("'" + Repository.ShortenRefName(@ref.GetName()) + "'");
				//$NON-NLS-1$
			}
			else if (@ref.GetName().StartsWithOrdinal(Constants.R_REMOTES)) {
				remoteBranches.Add("'" + Repository.ShortenRefName(@ref.GetName()) + "'");
				//$NON-NLS-1$
			}
			else if (@ref.GetName().StartsWithOrdinal(Constants.R_TAGS)) {
				tags.Add("'" + Repository.ShortenRefName(@ref.GetName()) + "'");
				//$NON-NLS-1$ //$NON-NLS-2$
			}
			else {
				ObjectId objectId = @ref.GetObjectId();
				if (objectId != null && @ref.GetName().Equals(objectId.GetName())) {
					commits.Add("'" + @ref.GetName() + "'");
					//$NON-NLS-1$ //$NON-NLS-2$
				}
				else {
					others.Add(@ref.GetName());
				}
			}
		}
		List<string> listings = new ArrayList<string>();
		if (!branches.IsEmpty()) {
			listings.Add(JoinNames(branches, "branch", "branches"));
		}
		//$NON-NLS-1$//$NON-NLS-2$
		if (!remoteBranches.IsEmpty()) {
			listings.Add(JoinNames(remoteBranches, "remote-tracking branch", "remote-tracking branches"));
		}
		//$NON-NLS-1$
		if (!tags.IsEmpty()) {
			listings.Add(JoinNames(tags, "tag", "tags"));
		}
		//$NON-NLS-1$ //$NON-NLS-2$
		if (!commits.IsEmpty()) {
			listings.Add(JoinNames(commits, "commit", "commits"));
		}
		//$NON-NLS-1$ //$NON-NLS-2$
		if (!others.IsEmpty()) {
			listings.Add(StringUtils.Join(others, ", ", " and "));
		}
		//$NON-NLS-1$ //$NON-NLS-2$
		sb.Append(StringUtils.Join(listings, ", "));
		//$NON-NLS-1$
		string targetName = target.GetLeaf().GetName();
		if (!targetName.Equals(Constants.R_HEADS + Constants.MASTER)) {
			string targetShortName = Repository.ShortenRefName(targetName);
			sb.Append(" into " + targetShortName);
			//$NON-NLS-1$
		}
		return sb.ToString();
	}

	/*
	 * Add section with conflicting paths to merge message.
	 *
	 * @param message
	 *            the original merge message
	 * @param conflictingPaths
	 *            the paths with conflicts
	 * @param commentChar
	 *            comment character to use for prefixing the conflict lines
	 * @return merge message with conflicting paths added
	 * @since 6.1
	 */
	public virtual string FormatWithConflicts(string message, Iterable<string> conflictingPaths, char commentChar) {
		StringBuilder sb = new StringBuilder();
		string[] lines = message.SplitRegex("\n");
		//$NON-NLS-1$
		int firstFooterLine = ChangeIdUtil.IndexOfFirstFooterLine(lines);
		for (int i = 0; i < firstFooterLine; i++) {
			sb.Append(lines[i]).Append('\n');
		}
		if (firstFooterLine == lines.Length && message.Length != 0) {
			sb.Append('\n');
		}
		AddConflictsMessage(conflictingPaths, sb, commentChar);
		if (firstFooterLine < lines.Length) {
			sb.Append('\n');
		}
		for (int i = firstFooterLine; i < lines.Length; i++) {
			sb.Append(lines[i]).Append('\n');
		}
		return sb.ToString();
	}

	private static void AddConflictsMessage(Iterable<string> conflictingPaths, StringBuilder sb, char commentChar) {
		sb.Append(commentChar).Append(" Conflicts:\n");
		//$NON-NLS-1$
		foreach (string conflictingPath in conflictingPaths) {
			sb.Append(commentChar).Append('\t').Append(conflictingPath).Append('\n');
		}
	}

	private static string JoinNames(List<string> names, string singular, string plural) {
		if (names.Size() == 1) {
			return singular + " " + names.Get(0);
			//$NON-NLS-1$
		}
		return plural + " " + StringUtils.Join(names, ", ", " and ");
		//$NON-NLS-1$ //$NON-NLS-2$ //$NON-NLS-3$
	}
}
