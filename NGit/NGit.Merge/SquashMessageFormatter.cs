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
using IRef = NGit.IRef;
using PersonIdent = NGit.PersonIdent;
using RevCommit = NGit.Revwalk.RevCommit;

/// <summary>Formatter for constructing the commit message for a squashed commit.</summary>
/// <remarks>The format should be the same as C Git does it, for compatibility.</remarks>
public class SquashMessageFormatter {
	private GitDateFormatter dateFormatter;

	/// <summary>Create a new squash message formatter.</summary>
	public SquashMessageFormatter() {
		dateFormatter = new GitDateFormatter(GitDateFormatter.Format.Default);
	}

	/// <summary>Construct the squashed commit message.</summary>
	/// <param name="squashedCommits">the squashed commits</param>
	/// <param name="target">the target branch</param>
	/// <returns>squashed commit message</returns>
	public virtual string Format(List<RevCommit> squashedCommits, IRef target) {
		StringBuilder sb = new StringBuilder();
		sb.Append("Squashed commit of the following:\n");
		//$NON-NLS-1$
		foreach (RevCommit c in squashedCommits) {
			sb.Append("\ncommit ");
			//$NON-NLS-1$
			sb.Append(c.GetName());
			sb.Append("\n");
			//$NON-NLS-1$
			sb.Append(ToString(c.AuthorIdent));
			sb.Append("\n\t");
			//$NON-NLS-1$
			sb.Append(c.ShortMessage);
			sb.Append("\n");
			//$NON-NLS-1$
		}
		return sb.ToString();
	}

	private string ToString(PersonIdent author) {
		StringBuilder a = new StringBuilder();
		a.Append("Author: ");
		//$NON-NLS-1$
		a.Append(author.Name);
		a.Append(" <");
		//$NON-NLS-1$
		a.Append(author.EmailAddress);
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
