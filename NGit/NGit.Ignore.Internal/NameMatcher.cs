/*
 * Copyright (C) 2014, 2025 Andrey Loskutov <loskutov@gmx.de> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Ignore.Internal;

using Sharpen;

/// <summary>
/// Matcher built from patterns for file names (single path segments). This class
/// is immutable and thread safe.
/// </summary>
public class NameMatcher : AbstractMatcher {
	internal readonly bool beginning;

	internal readonly char slash;

	internal readonly string subPattern;

	internal NameMatcher(string pattern, char? pathSeparator, bool dirOnly, bool deleteBackslash) : base(pattern, dirOnly) {
		slash = Strings.GetPathSeparator(pathSeparator);
		if (deleteBackslash) {
			pattern = Strings.Unescape(pattern);
		}
		beginning = pattern.Length == 0 ? false : pattern[0] == slash;
		if (!beginning) {
			this.subPattern = pattern;
		}
		else {
			this.subPattern = pattern.Substring(1);
		}
	}

	public override bool Matches(string path, bool assumeDirectory, bool pathMatch) {
		// A NameMatcher's pattern does not contain a slash.
		int start = 0;
		int stop = path.Length;
		if (stop > 0 && path[0] == slash) {
			start++;
		}
		if (pathMatch) {
			// Can match only after the last slash
			int lastSlash = path.LastIndexOfOrdinal(slash, stop - 1);
			if (lastSlash == stop - 1) {
				// Skip trailing slash
				lastSlash = path.LastIndexOfOrdinal(slash, lastSlash - 1);
				stop--;
			}
			bool match;
			if (lastSlash < start) {
				match = Matches(path, start, stop);
			}
			else {
				// Can't match if the path contains a slash if the pattern is
				// anchored at the beginning
				match = !beginning && Matches(path, lastSlash + 1, stop);
			}
			if (match && dirOnly) {
				match = assumeDirectory;
			}
			return match;
		}
		while (start < stop) {
			int end = path.IndexOfOrdinal(slash, start);
			if (end < 0) {
				end = stop;
			}
			if (end > start && Matches(path, start, end)) {
				// make sure the directory matches: either if we are done with
				// segment and there is next one, or if the directory is assumed
				return !dirOnly || assumeDirectory || end < stop;
			}
			if (beginning) {
				break;
			}
			start = end + 1;
		}
		return false;
	}

	public override bool Matches(string segment, int startIncl, int endExcl) {
		// faster local access, same as in string.indexOf()
		string s = subPattern;
		int length = s.Length;
		if (length != (endExcl - startIncl)) {
			return false;
		}
		for (int i = 0; i < length; i++) {
			char c1 = s[i];
			char c2 = segment[i + startIncl];
			if (c1 != c2) {
				return false;
			}
		}
		return true;
	}
}
