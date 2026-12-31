/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk.Filter;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using RawCharSequence = NGit.Util.RawCharSequence;
using RawParseUtils = NGit.Util.RawParseUtils;
using RevCommit = NGit.Revwalk.RevCommit;

/// <summary>Matches only commits whose committer name matches the pattern.</summary>
public class CommitterRevFilter {
	/// <summary>Create a new committer filter.</summary>
	/// <param name="pattern">regular expression pattern to match.</param>
	/// <returns>
	/// a new filter that matches the given expression against the author
	///         name and address of a commit.
	/// </returns>
	/// <remarks>
	/// <para>
	/// An optimized substring search may be automatically selected if the
	/// pattern does not contain any regular expression meta-characters.
	/// </para><para>
	/// The search is performed using a case-insensitive comparison. The
	/// character encoding of the commit message itself is not respected. The
	/// filter matches on raw UTF-8 byte sequences.</para>
	/// </remarks>
	public static RevFilter Create(string pattern) {
		if (pattern.Length == 0) {
			throw new System.ArgumentException(JGitText.Get().cannotMatchOnEmptyString);
		}
		if (SubStringRevFilter.Safe(pattern)) {
			return new CommitterRevFilter.SubStringSearch(pattern);
		}
		return new CommitterRevFilter.PatternSearch(pattern);
	}

	private CommitterRevFilter() {
		// Don't permit us to be created.
	}

	internal static RawCharSequence TextFor(RevCommit cmit) {
		byte[] raw = cmit.RawBuffer;
		int b = RawParseUtils.Committer(raw, 0);
		if (b < 0) {
			return RawCharSequence.Empty;
		}
		int e = RawParseUtils.NextLF(raw, b, '>');
		return new RawCharSequence(raw, b, e);
	}

	internal class PatternSearch : PatternMatchRevFilter {
		internal PatternSearch(string patternText) : base(patternText, true, true, global::Sharpen.Pattern.CASE_INSENSITIVE) {
		}

		protected internal override CharSequence Text(RevCommit cmit) {
			return CommitterRevFilter.TextFor(cmit);
		}

		public override RevFilter Clone() {
			return new CommitterRevFilter.PatternSearch(Pattern());
		}
	}

	internal class SubStringSearch : SubStringRevFilter {
		internal SubStringSearch(string patternText) : base(patternText) {
		}

		protected internal override RawCharSequence Text(RevCommit cmit) {
			return CommitterRevFilter.TextFor(cmit);
		}
	}
}
