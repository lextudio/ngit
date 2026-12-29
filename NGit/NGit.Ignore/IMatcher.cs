/*
 * Copyright (C) 2014, 2020 Andrey Loskutov <loskutov@gmx.de> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Ignore;

using Sharpen;
using PathMatcher = NGit.Ignore.Internal.PathMatcher;

/*
 * Generic path matcher.
 *
 * @since 5.7
 */
public interface IMatcher {
	internal sealed class IMatcher_1 : IMatcher {
		internal IMatcher_1() {
		}

		public bool Matches(string path, bool assumeDirectory, bool pathMatch) {
			return false;
		}

		public bool Matches(string segment, int startIncl, int endExcl) {
			return false;
		}
	}

	/*
	 * Matcher that does not match any pattern.
	 */
	public static readonly IMatcher NO_MATCH = new IMatcher_1();

	/*
	 * Creates a path matcher for the given pattern. A pattern may contain the
	 * wildcards "?", "*", and "**". The directory separator is '/'.
	 *
	 * @param pattern
	 *            to match
	 * @param dirOnly
	 *            whether to match only directories
	 * @return a matcher for the given pattern
	 * @throws InvalidPatternException
	 *             if the pattern is invalid
	 */
	public static IMatcher CreatePathMatcher(string pattern, bool dirOnly) {
		return PathMatcher.CreatePathMatcher(pattern, Character.ValueOf(FastIgnoreRule.PATH_SEPARATOR), dirOnly);
	}

	/*
	 * Matches entire given string
	 *
	 * @param path
	 *            string which is not null, but might be empty
	 * @param assumeDirectory
	 *            true to assume this path as directory (even if it doesn't end
	 *            with a slash)
	 * @param pathMatch
	 *            {@code true} if the match is for the full path: prefix-only
	 *            matches are not allowed
	 * @return true if this matcher pattern matches given string
	 */
	bool Matches(string path, bool assumeDirectory, bool pathMatch);

	/*
	 * Matches only part of given string
	 *
	 * @param segment
	 *            string which is not null, but might be empty
	 * @param startIncl
	 *            start index, inclusive
	 * @param endExcl
	 *            end index, exclusive
	 * @return true if this matcher pattern matches given string
	 */
	bool Matches(string segment, int startIncl, int endExcl);
}
