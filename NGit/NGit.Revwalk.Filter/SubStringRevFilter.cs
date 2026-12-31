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
using RawCharSequence = NGit.Util.RawCharSequence;
using RawSubStringPattern = NGit.Util.RawSubStringPattern;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>Abstract filter that searches text using only substring search.</summary>
public abstract class SubStringRevFilter : RevFilter {
	/// <summary>Can this string be safely handled by a substring filter?</summary>
	/// <param name="pattern">the pattern text proposed by the user.</param>
	/// <returns>
	/// true if a substring filter can perform this pattern match; false
	///         if <see cref="PatternMatchRevFilter"/>
	///         must be used instead.
	/// </returns>
	public static bool Safe(string pattern) {
		for (int i = 0; i < pattern.Length; i++) {
			char c = pattern[i];
			switch (c) {
			case '.':
			case '?':
			case '*':
			case '+':
			case '{':
			case '}':
			case '(':
			case ')':
			case '[':
			case ']':
			case '\\':
				return false;
			}
		}
		return true;
	}

	private readonly RawSubStringPattern pattern;

	/// <summary>Construct a new matching filter.</summary>
	/// <param name="patternText">
	/// text to locate. This should be a safe string as described by
	///            the <see cref="SubStringRevFilter.Safe"/> as regular expression meta
	///            characters are treated as literals.
	/// </param>
	protected internal SubStringRevFilter(string patternText) {
		pattern = new RawSubStringPattern(patternText);
	}

	public override bool Include(RevWalk walker, RevCommit cmit) {
		return pattern.Match(Text(cmit)) >= 0;
	}

	public override bool RequiresCommitBody() {
		return true;
	}

	/// <summary>Obtain the raw text to match against.</summary>
	/// <param name="cmit">current commit being evaluated.</param>
	/// <returns>sequence for the commit's content that we need to match on.</returns>
	protected internal abstract RawCharSequence Text(RevCommit cmit);

	public override RevFilter Clone() {
		return this;
		// Typically we are actually thread-safe.
	}

	public override string ToString() {
		return base.ToString() + "(\"" + pattern.Pattern() + "\")";
	}
}
