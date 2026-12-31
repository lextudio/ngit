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
using RawCharSequence = NGit.Util.RawCharSequence;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>Abstract filter that searches text using extended regular expressions.</summary>
public abstract class PatternMatchRevFilter : RevFilter {
	/// <summary>Encode a string pattern for faster matching on byte arrays.</summary>
	/// <param name="patternText">
	/// original pattern string supplied by the user or the
	///            application.
	/// </param>
	/// <returns>
	/// same pattern, but re-encoded to match our funny raw UTF-8
	///         character sequence <see cref="RawCharSequence"/>.
	/// </returns>
	/// <remarks>
	/// Force the characters to our funny UTF-8 only convention that we use on
	/// raw buffers. This avoids needing to perform character set decodes on the
	/// individual commit buffers.
	/// </remarks>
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

	/// <summary>Construct a new pattern matching filter.</summary>
	/// <param name="pattern">
	/// text of the pattern. Callers may want to surround their
	///            pattern with ".*" on either end to allow matching in the
	///            middle of the string.
	/// </param>
	/// <param name="innerString">
	/// should .* be wrapped around the pattern of ^ and $ are
	///            missing? Most users will want this set.
	/// </param>
	/// <param name="rawEncoding">
	/// should <see cref="PatternMatchRevFilter.ForceToRaw"/> be applied to the pattern
	///            before compiling it?
	/// </param>
	/// <param name="flags">
	/// flags from <c>java.util.regex.Pattern</c> to control how
	///            matching performs.
	/// </param>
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

	/// <summary>Get the pattern this filter uses.</summary>
	/// <returns>the pattern this filter is applying to candidate strings.</returns>
	public virtual string Pattern() {
		return patternText;
	}

	/// <inheritdoc/>
	public override bool Include(RevWalk walker, RevCommit cmit) {
		return compiledPattern.Reset(Text(cmit)).Matches();
	}

	/// <inheritdoc/>
	public override bool RequiresCommitBody() {
		return true;
	}

	/// <summary>Obtain the raw text to match against.</summary>
	/// <param name="cmit">current commit being evaluated.</param>
	/// <returns>sequence for the commit's content that we need to match on.</returns>
	protected internal abstract CharSequence Text(RevCommit cmit);

	/// <inheritdoc/>
	public override string ToString() {
		return base.ToString() + "(\"" + patternText + "\")";
	}
}
