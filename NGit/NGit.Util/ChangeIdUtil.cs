/*
 * Copyright (C) 2010, Robin Rosenberg and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using Constants = NGit.Constants;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using PersonIdent = NGit.PersonIdent;

/// <summary>
/// Utilities for creating and working with Change-Id's, like the one used by
/// Gerrit Code Review.
/// </summary>
/// <remarks>
/// A Change-Id is a SHA-1 computed from the content of a commit, in a similar
/// fashion to how the commit id is computed. Unlike the commit id a Change-Id is
/// retained in the commit and subsequent revised commits in the footer of the
/// commit text.
/// </remarks>
public class ChangeIdUtil {
	[Sharpen.JavaName("CHANGE_ID")] internal const string ChangeId = "Change-Id:";

	//$NON-NLS-1$
	// package-private so the unit test can test this part only
	internal static string Clean(string msg) {
		return msg.ReplaceAll("(?i)(?m)^Signed-off-by:.*$\n?", "").ReplaceAll("(?m)^#.*$\n?", "").ReplaceAll("(?m)\n\n\n+", "\\\n").ReplaceAll("\\n*$", "").ReplaceAll("(?s)\ndiff --git.*", "").TrimAscii();
	}

	/// <summary>Compute a Change-Id.</summary>
	/// <param name="treeId">The id of the tree that would be committed</param>
	/// <param name="firstParentId">parent id of previous commit or null</param>
	/// <param name="author">
	/// the <see cref="PersonIdent"/> for the presumed
	///            author and time
	/// </param>
	/// <param name="committer">
	/// the <see cref="PersonIdent"/> for the presumed
	///            committer and time
	/// </param>
	/// <param name="message">The commit message</param>
	/// <returns>
	/// the change id SHA1 string (without the 'I') or null if the
	///         message is not complete enough
	/// </returns>
	public static ObjectId ComputeChangeId(ObjectId treeId, ObjectId firstParentId, PersonIdent author, PersonIdent committer, string message) {
		string cleanMessage = Clean(message);
		if (cleanMessage.Length == 0) {
			return null;
		}
		StringBuilder b = new StringBuilder();
		b.Append("tree ");
		//$NON-NLS-1$
		b.Append(ObjectId.ToString(treeId));
		b.Append("\n");
		//$NON-NLS-1$
		if (firstParentId != null) {
			b.Append("parent ");
			//$NON-NLS-1$
			b.Append(ObjectId.ToString(firstParentId));
			b.Append("\n");
			//$NON-NLS-1$
		}
		b.Append("author ");
		//$NON-NLS-1$
		b.Append(author.ToExternalString());
		b.Append("\n");
		//$NON-NLS-1$
		b.Append("committer ");
		//$NON-NLS-1$
		b.Append(committer.ToExternalString());
		b.Append("\n\n");
		//$NON-NLS-1$
		b.Append(cleanMessage);
		using (ObjectInserter f = new ObjectInserter.Formatter())
		{
			return f.IdFor(Constants.ObjCommit, Constants.Encode(b.ToString()));
		}
	}

	private static readonly Pattern signedOffByPattern = Pattern.Compile("^Signed-off-by:.*$");

	//$NON-NLS-1$
	private static readonly Pattern footerPattern = Pattern.Compile("(^[a-zA-Z0-9-]+:(?!//).*$)");

	//$NON-NLS-1$
	private static readonly Pattern changeIdPattern = Pattern.Compile("(^" + ChangeId + " *I[a-f0-9]{40}$)");

	//$NON-NLS-1$ //$NON-NLS-2$
	private static readonly Pattern includeInFooterPattern = Pattern.Compile("^[ \\[].*$");

	//$NON-NLS-1$
	private static readonly Pattern trailingWhitespace = Pattern.Compile("\\s+$");

	//$NON-NLS-1$
	/// <summary>Find the right place to insert a Change-Id and return it.</summary>
	/// <param name="message">a message.</param>
	/// <param name="changeId">a Change-Id.</param>
	/// <returns>a commit message with an inserted Change-Id line</returns>
	/// <remarks>
	/// The Change-Id is inserted before the first footer line but after a Bug
	/// line.
	/// </remarks>
	public static string InsertId(string message, ObjectId changeId) {
		return InsertId(message, changeId, false);
	}

	/// <summary>Find the right place to insert a Change-Id and return it.</summary>
	/// <param name="message">a message.</param>
	/// <param name="changeId">a Change-Id.</param>
	/// <param name="replaceExisting">a boolean.</param>
	/// <returns>a commit message with an inserted Change-Id line</returns>
	/// <remarks>
	/// If no Change-Id is found the Change-Id is inserted before the first
	/// footer line but after a Bug line.
	///
	/// If Change-Id is found and replaceExisting is set to false, the message is
	/// unchanged.
	///
	/// If Change-Id is found and replaceExisting is set to true, the Change-Id
	/// is replaced with <c>changeId</c>.
	/// </remarks>
	public static string InsertId(string message, ObjectId changeId, bool replaceExisting) {
		int indexOfChangeId = IndexOfChangeId(message, "\n");
		//$NON-NLS-1$
		if (indexOfChangeId > 0) {
			if (!replaceExisting) {
				return message;
			}
			StringBuilder ret = new StringBuilder(message.SubstringTo(0, indexOfChangeId));
			ret.Append(ChangeId);
			ret.Append(" I");
			//$NON-NLS-1$
			ret.Append(ObjectId.ToString(changeId));
			int indexOfNextLineBreak = message.IndexOfOrdinal('\n', indexOfChangeId);
			if (indexOfNextLineBreak > 0) {
				ret.Append(message.Substring(indexOfNextLineBreak));
			}
			return ret.ToString();
		}
		string[] lines = message.SplitRegex("\n");
		//$NON-NLS-1$
		int footerFirstLine = IndexOfFirstFooterLine(lines);
		int insertAfter = footerFirstLine;
		for (int i = footerFirstLine; i < lines.Length; ++i) {
			if (!signedOffByPattern.Matcher(Strings.Chars(lines[i])).Matches()) {
				insertAfter = i + 1;
				continue;
			}
			break;
		}
		StringBuilder ret_1 = new StringBuilder();
		int i_1 = 0;
		for (; i_1 < insertAfter; ++i_1) {
			ret_1.Append(lines[i_1]);
			ret_1.Append("\n");
			//$NON-NLS-1$
		}
		if (insertAfter == lines.Length && insertAfter == footerFirstLine) {
			ret_1.Append("\n");
		}
		//$NON-NLS-1$
		ret_1.Append(ChangeId);
		ret_1.Append(" I");
		//$NON-NLS-1$
		ret_1.Append(ObjectId.ToString(changeId));
		ret_1.Append("\n");
		//$NON-NLS-1$
		for (; i_1 < lines.Length; ++i_1) {
			ret_1.Append(lines[i_1]);
			ret_1.Append("\n");
			//$NON-NLS-1$
		}
		return ret_1.ToString();
	}

	/// <summary>
	/// Return the index in the String <c>message</c> where the Change-Id entry
	/// in the footer begins. If there are more than one entries matching the
	/// pattern, return the index of the last one in the last section. Because of
	/// Bug: 400818 we release the constraint here that a footer must contain
	/// only lines matching <c>footerPattern</c>.
	/// </summary>
	/// <param name="message">a message.</param>
	/// <param name="delimiter">
	/// the line delimiter, like "\n" or "\r\n", needed to find the
	///            footer
	/// </param>
	/// <returns>
	/// the index of the ChangeId footer in the message, or -1 if no
	///         ChangeId footer available
	/// </returns>
	public static int IndexOfChangeId(string message, string delimiter) {
		string[] lines = message.SplitRegex(delimiter);
		if (lines.Length == 0) {
			return -1;
		}
		int indexOfChangeIdLine = 0;
		bool inFooter = false;
		for (int i = lines.Length - 1; i >= 0; --i) {
			if (!inFooter && IsEmptyLine(lines[i])) {
				continue;
			}
			inFooter = true;
			if (changeIdPattern.Matcher(Strings.Chars(TrimRight(lines[i]))).Matches()) {
				indexOfChangeIdLine = i;
				break;
			}
			else if (IsEmptyLine(lines[i]) || i == 0) {
				return -1;
			}
		}
		int indexOfChangeIdLineinString = 0;
		for (int i = 0; i < indexOfChangeIdLine; ++i) {
			indexOfChangeIdLineinString += lines[i].Length + delimiter.Length;
		}
		return indexOfChangeIdLineinString + lines[indexOfChangeIdLine].IndexOfOrdinal(ChangeId);
	}

	private static bool IsEmptyLine(string line) {
		return line.TrimAscii().Length == 0;
	}

	private static string TrimRight(string s) {
		return trailingWhitespace.Matcher(Strings.Chars(s)).ReplaceAll("");
		//$NON-NLS-1$
	}

	/// <summary>
	/// Find the index of the first line of the footer paragraph in an array of
	/// the lines, or lines.length if no footer is available
	/// </summary>
	/// <param name="lines">
	/// the commit message split into lines and the line delimiters
	///            stripped off
	/// </param>
	/// <returns>
	/// the index of the first line of the footer paragraph, or
	///         lines.length if no footer is available
	/// </returns>
	public static int IndexOfFirstFooterLine(string[] lines) {
		int footerFirstLine = lines.Length;
		for (int i = lines.Length - 1; i > 1; --i) {
			if (footerPattern.Matcher(Strings.Chars(lines[i])).Matches()) {
				footerFirstLine = i;
				continue;
			}
			if (footerFirstLine != lines.Length && lines[i].Length == 0) {
				break;
			}
			if (footerFirstLine != lines.Length && includeInFooterPattern.Matcher(Strings.Chars(lines[i])).Matches()) {
				footerFirstLine = i + 1;
				continue;
			}
			footerFirstLine = lines.Length;
			break;
		}
		return footerFirstLine;
	}
}
