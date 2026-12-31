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
using IRef = NGit.IRef;
using ObjectId = NGit.ObjectId;
using Repository = NGit.Repository;
using StringUtils = NGit.Util.StringUtils;

/// <summary>Formatter for constructing the commit message for a merge commit.</summary>
/// <remarks>The format should be the same as C Git does it, for compatibility.</remarks>
public class MergeMessageFormatter {
	/// <summary>Construct the merge commit message.</summary>
	/// <param name="refsToMerge">the refs which will be merged</param>
	/// <param name="target">the branch ref which will be merged into</param>
	/// <returns>merge commit message</returns>
	public virtual string Format(List<IRef> refsToMerge, IRef target) {
		StringBuilder sb = new StringBuilder();
		sb.Append("Merge ");
		//$NON-NLS-1$
		List<string> branches = new ArrayList<string>();
		List<string> remoteBranches = new ArrayList<string>();
		List<string> tags = new ArrayList<string>();
		List<string> commits = new ArrayList<string>();
		List<string> others = new ArrayList<string>();
		foreach (IRef @ref in refsToMerge) {
			if (@ref.Name.StartsWithOrdinal(Constants.RHeads)) {
				branches.Add("'" + Repository.ShortenRefName(@ref.Name) + "'");
				//$NON-NLS-1$
			}
			else if (@ref.Name.StartsWithOrdinal(Constants.RRemotes)) {
				remoteBranches.Add("'" + Repository.ShortenRefName(@ref.Name) + "'");
				//$NON-NLS-1$
			}
			else if (@ref.Name.StartsWithOrdinal(Constants.RTags)) {
				tags.Add("'" + Repository.ShortenRefName(@ref.Name) + "'");
				//$NON-NLS-1$ //$NON-NLS-2$
			}
			else {
				ObjectId objectId = @ref.ObjectId;
				if (objectId != null && @ref.Name.Equals(objectId.GetName())) {
					commits.Add("'" + @ref.Name + "'");
					//$NON-NLS-1$ //$NON-NLS-2$
				}
				else {
					others.Add(@ref.Name);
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
		string targetName = target.Leaf.Name;
		if (!targetName.Equals(Constants.RHeads + Constants.Master)) {
			string targetShortName = Repository.ShortenRefName(targetName);
			sb.Append(" into " + targetShortName);
			//$NON-NLS-1$
		}
		return sb.ToString();
	}

	/// <summary>Add section with conflicting paths to merge message.</summary>
	/// <param name="message">the original merge message</param>
	/// <param name="conflictingPaths">the paths with conflicts</param>
	/// <param name="commentChar">comment character to use for prefixing the conflict lines</param>
	/// <returns>merge message with conflicting paths added</returns>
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
