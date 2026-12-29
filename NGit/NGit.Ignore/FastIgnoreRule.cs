/*
 * Copyright (C) 2014, 2025 Andrey Loskutov <loskutov@gmx.de> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Ignore;

using Sharpen;
using InvalidPatternException = NGit.Errors.InvalidPatternException;
using JGitText = NGit.Internal.JGitText;
using PathMatcher = NGit.Ignore.Internal.PathMatcher;
using Strings = NGit.Ignore.Internal.Strings;

/*
 * "Fast" (compared with IgnoreRule) git ignore rule implementation supporting
 * also double star {@code **} pattern.
 * <p>
 * This class is immutable and thread safe.
 *
 * @since 3.6
 */
public class FastIgnoreRule {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(FastIgnoreRule));

	/*
	 * Character used as default path separator for ignore entries
	 */
	public const char PATH_SEPARATOR = '/';

	private IMatcher matcher;

	private bool inverse;

	private bool dirOnly;

	/*
	 * Constructor for FastIgnoreRule
	 *
	 * @param pattern
	 *            ignore pattern as described in <a href=
	 *            "https://www.kernel.org/pub/software/scm/git/docs/gitignore.html"
	 *            >git manual</a>. If pattern is invalid or is not a pattern
	 *            (comment), this rule doesn't match anything.
	 */
	public FastIgnoreRule(string pattern) : this() {
		try {
			Parse(pattern);
		}
		catch (InvalidPatternException e) {
			LOG.Error(MessageFormat.Format(JGitText.Get().badIgnorePattern, e.GetPattern()), e);
		}
	}

	internal FastIgnoreRule() {
		matcher = IMatcher.NO_MATCH;
	}

	internal virtual void Parse(string pattern) {
		if (pattern == null) {
			throw new System.ArgumentException("Pattern must not be null!");
			//$NON-NLS-1$
		}
		if (pattern.IsEmpty() || pattern[0] == '#') {
			dirOnly = false;
			inverse = false;
			this.matcher = IMatcher.NO_MATCH;
			return;
		}
		inverse = pattern[0] == '!';
		if (inverse) {
			pattern = pattern.Substring(1);
			if (pattern.IsEmpty() || (pattern.Length == 1 && pattern[0] == '\\')) {
				dirOnly = false;
				this.matcher = IMatcher.NO_MATCH;
				return;
			}
		}
		dirOnly = Strings.IsDirectoryPattern(pattern);
		if (dirOnly) {
			pattern = pattern.StripTrailing();
			pattern = Strings.StripTrailing(pattern, PATH_SEPARATOR);
			if (pattern.IsEmpty() || (pattern.Length == 1 && pattern[0] == '\\')) {
				this.matcher = IMatcher.NO_MATCH;
				return;
			}
		}
		this.matcher = PathMatcher.CreatePathMatcher(pattern, Character.ValueOf(PATH_SEPARATOR), dirOnly);
	}

	/*
	 * Returns true if a match was made. <br>
	 * This function does NOT return the actual ignore status of the target!
	 * Please consult {@link #getResult()} for the negation status. The actual
	 * ignore status may be true or false depending on whether this rule is an
	 * ignore rule or a negation rule.
	 *
	 * @param path
	 *            Name pattern of the file, relative to the base directory of
	 *            this rule
	 * @param directory
	 *            Whether the target file is a directory or not
	 * @return True if a match was made. This does not necessarily mean that the
	 *         target is ignored. Call {@link #getResult() getResult()} for the
	 *         result.
	 */
	public virtual bool IsMatch(string path, bool directory) {
		return IsMatch(path, directory, false);
	}

	/*
	 * Returns true if a match was made. <br>
	 * This function does NOT return the actual ignore status of the target!
	 * Please consult {@link #getResult()} for the negation status. The actual
	 * ignore status may be true or false depending on whether this rule is an
	 * ignore rule or a negation rule.
	 *
	 * @param path
	 *            Name pattern of the file, relative to the base directory of
	 *            this rule
	 * @param directory
	 *            Whether the target file is a directory or not
	 * @param pathMatch
	 *            {@code true} if the match is for the full path: see
	 *            {@link IMatcher#matches(String, int, int)}
	 * @return True if a match was made. This does not necessarily mean that the
	 *         target is ignored. Call {@link #getResult() getResult()} for the
	 *         result.
	 * @since 4.11
	 */
	public virtual bool IsMatch(string path, bool directory, bool pathMatch) {
		if (path == null) {
			return false;
		}
		if (path.Length == 0) {
			return false;
		}
		bool match = matcher.Matches(path, directory, pathMatch);
		return match;
	}

	/*
	 * Whether the pattern is just a file name and not a path
	 *
	 * @return {@code true} if the pattern is just a file name and not a path
	 */
	public virtual bool GetNameOnly() {
		return !(matcher is PathMatcher);
	}

	/*
	 * Whether the pattern should match directories only
	 *
	 * @return {@code true} if the pattern should match directories only
	 */
	public virtual bool DirOnly() {
		return dirOnly;
	}

	/*
	 * Indicates whether the rule is non-negation or negation.
	 *
	 * @return True if the pattern had a "!" in front of it
	 */
	public virtual bool GetNegation() {
		return inverse;
	}

	/*
	 * Indicates whether the rule is non-negation or negation.
	 *
	 * @return True if the target is to be ignored, false otherwise.
	 */
	public virtual bool GetResult() {
		return !inverse;
	}

	/*
	 * Whether the rule never matches
	 *
	 * @return {@code true} if the rule never matches (comment line or broken
	 *         pattern)
	 * @since 4.1
	 */
	public virtual bool IsEmpty() {
		return matcher == IMatcher.NO_MATCH;
	}

	public override string ToString() {
		StringBuilder sb = new StringBuilder();
		if (inverse) {
			sb.Append('!');
		}
		sb.Append(matcher);
		if (dirOnly) {
			sb.Append(PATH_SEPARATOR);
		}
		return sb.ToString();
	}

	public override int GetHashCode() {
		int prime = 31;
		int result = 1;
		result = prime * result + (inverse ? 1231 : 1237);
		result = prime * result + (dirOnly ? 1231 : 1237);
		result = prime * result + ((matcher == null) ? 0 : matcher.GetHashCode());
		return result;
	}

	public override bool Equals(object obj) {
		if ((object)this == (object)obj) {
			return true;
		}
		if (!(obj is FastIgnoreRule)) {
			return false;
		}
		FastIgnoreRule other = (FastIgnoreRule)obj;
		if (inverse != other.inverse) {
			return false;
		}
		if (dirOnly != other.dirOnly) {
			return false;
		}
		return matcher.Equals(other.matcher);
	}
}
