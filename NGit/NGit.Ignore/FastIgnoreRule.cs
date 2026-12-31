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

/// <summary>
/// "Fast" (compared with IgnoreRule) git ignore rule implementation supporting
/// also double star <c>**</c> pattern.
/// </summary>
/// <remarks>This class is immutable and thread safe.</remarks>
public class FastIgnoreRule {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(FastIgnoreRule));

	/// <summary>Character used as default path separator for ignore entries</summary>
	[Sharpen.JavaName("PATH_SEPARATOR")] public const char PathSeparator = '/';

	private IIMatcher matcher;

	private bool inverse;

	private bool dirOnly;

	/// <summary>Constructor for FastIgnoreRule</summary>
	/// <param name="pattern">
	/// ignore pattern as described in <see href="https://www.kernel.org/pub/software/scm/git/docs/gitignore.html">git manual</see>. If pattern is invalid or is not a pattern
	///            (comment), this rule doesn't match anything.
	/// </param>
	public FastIgnoreRule(string pattern) : this() {
		try {
			Parse(pattern);
		}
		catch (InvalidPatternException e) {
			Log.Error(MessageFormat.Format(JGitText.Get().badIgnorePattern, e.Pattern), e);
		}
	}

	internal FastIgnoreRule() {
		matcher = IIMatcher.NoMatch;
	}

	internal virtual void Parse(string pattern) {
		if (pattern == null) {
			throw new System.ArgumentException("Pattern must not be null!");
			//$NON-NLS-1$
		}
		if (pattern.IsEmpty() || pattern[0] == '#') {
			dirOnly = false;
			inverse = false;
			this.matcher = IIMatcher.NoMatch;
			return;
		}
		inverse = pattern[0] == '!';
		if (inverse) {
			pattern = pattern.Substring(1);
			if (pattern.IsEmpty() || (pattern.Length == 1 && pattern[0] == '\\')) {
				dirOnly = false;
				this.matcher = IIMatcher.NoMatch;
				return;
			}
		}
		dirOnly = Strings.IsDirectoryPattern(pattern);
		if (dirOnly) {
			pattern = pattern.StripTrailing();
			pattern = Strings.StripTrailing(pattern, PathSeparator);
			if (pattern.IsEmpty() || (pattern.Length == 1 && pattern[0] == '\\')) {
				this.matcher = IIMatcher.NoMatch;
				return;
			}
		}
		this.matcher = PathMatcher.CreatePathMatcher(pattern, Character.ValueOf(PathSeparator), dirOnly);
	}

	/// <summary>
	/// Returns true if a match was made.
	/// This function does NOT return the actual ignore status of the target!
	/// Please consult <see cref="FastIgnoreRule.Result"/> for the negation status. The actual
	/// ignore status may be true or false depending on whether this rule is an
	/// ignore rule or a negation rule.
	/// </summary>
	/// <param name="path">
	/// Name pattern of the file, relative to the base directory of
	///            this rule
	/// </param>
	/// <param name="directory">Whether the target file is a directory or not</param>
	/// <returns>
	/// True if a match was made. This does not necessarily mean that the
	///         target is ignored. Call <see cref="FastIgnoreRule.Result">getResult()</see> for the
	///         result.
	/// </returns>
	public virtual bool IsMatch(string path, bool directory) {
		return IsMatch(path, directory, false);
	}

	/// <summary>
	/// Returns true if a match was made.
	/// This function does NOT return the actual ignore status of the target!
	/// Please consult <see cref="FastIgnoreRule.Result"/> for the negation status. The actual
	/// ignore status may be true or false depending on whether this rule is an
	/// ignore rule or a negation rule.
	/// </summary>
	/// <param name="path">
	/// Name pattern of the file, relative to the base directory of
	///            this rule
	/// </param>
	/// <param name="directory">Whether the target file is a directory or not</param>
	/// <param name="pathMatch">
	/// <c>true</c> if the match is for the full path: see
	///            <see cref="IIMatcher.Matches"/>
	/// </param>
	/// <returns>
	/// True if a match was made. This does not necessarily mean that the
	///         target is ignored. Call <see cref="FastIgnoreRule.Result">getResult()</see> for the
	///         result.
	/// </returns>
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

	/// <summary>Whether the pattern is just a file name and not a path</summary>
	/// <value><c>true</c> if the pattern is just a file name and not a path</value>
	public virtual bool NameOnly => !(matcher is PathMatcher);

	/// <summary>Whether the pattern should match directories only</summary>
	/// <returns><c>true</c> if the pattern should match directories only</returns>
	public virtual bool DirOnly() {
		return dirOnly;
	}

	/// <summary>Indicates whether the rule is non-negation or negation.</summary>
	/// <value>True if the pattern had a "!" in front of it</value>
	public virtual bool Negation => inverse;

	/// <summary>Indicates whether the rule is non-negation or negation.</summary>
	/// <value>True if the target is to be ignored, false otherwise.</value>
	public virtual bool Result => !inverse;

	/// <summary>Whether the rule never matches</summary>
	/// <value>
	/// <c>true</c> if the rule never matches (comment line or broken
	///         pattern)
	/// </value>
	public virtual bool IsEmpty => matcher == IIMatcher.NoMatch;

	public override string ToString() {
		StringBuilder sb = new StringBuilder();
		if (inverse) {
			sb.Append('!');
		}
		sb.Append(matcher);
		if (dirOnly) {
			sb.Append(PathSeparator);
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
