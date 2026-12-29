/*
 * Copyright (C) 2009, Google Inc.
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
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * Abstract filter that searches text using extended regular expressions.
 */
public abstract class PatternMatchRevFilter : RevFilter {
	/*
	 * Encode a string pattern for faster matching on byte arrays.
	 * <p>
	 * Force the characters to our funny UTF-8 only convention that we use on
	 * raw buffers. This avoids needing to perform character set decodes on the
	 * individual commit buffers.
	 *
	 * @param patternText
	 *            original pattern string supplied by the user or the
	 *            application.
	 * @return same pattern, but re-encoded to match our funny raw UTF-8
	 *         character sequence {@link org.eclipse.jgit.util.RawCharSequence}.
	 */
	protected internal static string ForceToRaw(string patternText) {
		byte[] b = Constants.Encode(patternText);
		StringBuilder needle = new StringBuilder(b.Length);
		foreach (byte element in b) {
			needle.Append((char)(element & 0xff));
		}
		return needle.ToString();
	}

	private readonly string patternText;

	private readonly Matcher compiledPattern;

	/*
	 * Construct a new pattern matching filter.
	 *
	 * @param pattern
	 *            text of the pattern. Callers may want to surround their
	 *            pattern with ".*" on either end to allow matching in the
	 *            middle of the string.
	 * @param innerString
	 *            should .* be wrapped around the pattern of ^ and $ are
	 *            missing? Most users will want this set.
	 * @param rawEncoding
	 *            should {@link #forceToRaw(String)} be applied to the pattern
	 *            before compiling it?
	 * @param flags
	 *            flags from {@link java.util.regex.Pattern} to control how
	 *            matching performs.
	 */
	protected internal PatternMatchRevFilter(string pattern, bool innerString, bool rawEncoding, int flags) {
		if (pattern.Length == 0) {
			throw new System.ArgumentException(JGitText.Get().cannotMatchOnEmptyString);
		}
		patternText = pattern;
		if (innerString) {
			if (!pattern.StartsWithOrdinal("^") && !pattern.StartsWithOrdinal(".*")) {
				pattern = ".*" + pattern;
			}
			//$NON-NLS-1$
			if (!pattern.EndsWithOrdinal("$") && !pattern.EndsWithOrdinal(".*")) {
				pattern = pattern + ".*";
			}
			//$NON-NLS-1$
		}
		string p = rawEncoding ? ForceToRaw(pattern) : pattern;
		compiledPattern = global::Sharpen.Pattern.Compile(p, flags).Matcher(Strings.Chars(""));
		//$NON-NLS-1$
	}

	/*
	 * Get the pattern this filter uses.
	 *
	 * @return the pattern this filter is applying to candidate strings.
	 */
	public virtual string Pattern() {
		return patternText;
	}

	/* {@inheritDoc} */
	public override bool Include(RevWalk walker, RevCommit cmit) {
		return compiledPattern.Reset(Text(cmit)).Matches();
	}

	/* {@inheritDoc} */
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
	protected internal abstract CharSequence Text(RevCommit cmit);

	/* {@inheritDoc} */
	public override string ToString() {
		return base.ToString() + "(\"" + patternText + "\")";
	}
}
