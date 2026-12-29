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

/*
 * Abstract filter that searches text using only substring search.
 */
public abstract class SubStringRevFilter : RevFilter {
	/*
	 * Can this string be safely handled by a substring filter?
	 *
	 * @param pattern
	 *            the pattern text proposed by the user.
	 * @return true if a substring filter can perform this pattern match; false
	 *         if {@link org.eclipse.jgit.revwalk.filter.PatternMatchRevFilter}
	 *         must be used instead.
	 */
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

	/*
	 * Construct a new matching filter.
	 *
	 * @param patternText
	 *            text to locate. This should be a safe string as described by
	 *            the {@link #safe(String)} as regular expression meta
	 *            characters are treated as literals.
	 */
	protected internal SubStringRevFilter(string patternText) {
		pattern = new RawSubStringPattern(patternText);
	}

	public override bool Include(RevWalk walker, RevCommit cmit) {
		return pattern.Match(Text(cmit)) >= 0;
	}

	public override bool RequiresCommitBody() {
		return true;
	}

	/*
	 * Obtain the raw text to match against.
	 *
	 * @param cmit
	 *            current commit being evaluated.
	 * @return sequence for the commit's content that we need to match on.
	 */
	protected internal abstract RawCharSequence Text(RevCommit cmit);

	public override RevFilter Clone() {
		return this;
		// Typically we are actually thread-safe.
	}

	public override string ToString() {
		return base.ToString() + "(\"" + pattern.Pattern() + "\")";
	}
}
