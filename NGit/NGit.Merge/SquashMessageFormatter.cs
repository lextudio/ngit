/*
 * Copyright (C) 2012, IBM Corporation and others. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Merge;

using Sharpen;
using GitDateFormatter = NGit.Util.GitDateFormatter;
using PersonIdent = NGit.PersonIdent;
using Ref = NGit.Ref;
using RevCommit = NGit.Revwalk.RevCommit;

/*
 * Formatter for constructing the commit message for a squashed commit.
 * <p>
 * The format should be the same as C Git does it, for compatibility.
 */
public class SquashMessageFormatter {
	private GitDateFormatter dateFormatter;

	/*
	 * Create a new squash message formatter.
	 */
	public SquashMessageFormatter() {
		dateFormatter = new GitDateFormatter(GitDateFormatter.Format.DEFAULT);
	}

	/*
	 * Construct the squashed commit message.
	 *
	 * @param squashedCommits
	 *            the squashed commits
	 * @param target
	 *            the target branch
	 * @return squashed commit message
	 */
	public virtual string Format(List<RevCommit> squashedCommits, Ref target) {
		StringBuilder sb = new StringBuilder();
		sb.Append("Squashed commit of the following:\n");
		//$NON-NLS-1$
		foreach (RevCommit c in squashedCommits) {
			sb.Append("\ncommit ");
			//$NON-NLS-1$
			sb.Append(c.GetName());
			sb.Append("\n");
			//$NON-NLS-1$
			sb.Append(ToString(c.GetAuthorIdent()));
			sb.Append("\n\t");
			//$NON-NLS-1$
			sb.Append(c.GetShortMessage());
			sb.Append("\n");
			//$NON-NLS-1$
		}
		return sb.ToString();
	}

	private string ToString(PersonIdent author) {
		StringBuilder a = new StringBuilder();
		a.Append("Author: ");
		//$NON-NLS-1$
		a.Append(author.GetName());
		a.Append(" <");
		//$NON-NLS-1$
		a.Append(author.GetEmailAddress());
		a.Append(">\n");
		//$NON-NLS-1$
		a.Append("Date:   ");
		//$NON-NLS-1$
		a.Append(dateFormatter.FormatDate(author));
		a.Append("\n");
		//$NON-NLS-1$
		return a.ToString();
	}
}
