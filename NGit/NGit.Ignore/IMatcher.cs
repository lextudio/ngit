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
using InvalidPatternException = NGit.Errors.InvalidPatternException;
using PathMatcher = NGit.Ignore.Internal.PathMatcher;

/// <summary>Generic path matcher.</summary>
[Sharpen.JavaName("IMatcher")]
public interface IIMatcher {
	internal sealed class IMatcher_1 : IIMatcher {
		internal IMatcher_1() {
		}

		public bool Matches(string path, bool assumeDirectory, bool pathMatch) {
			return false;
		}

		public bool Matches(string segment, int startIncl, int endExcl) {
			return false;
		}
	}

	/// <summary>Matcher that does not match any pattern.</summary>
	[Sharpen.JavaName("NO_MATCH")] public static readonly IIMatcher NoMatch = new IMatcher_1();

	/// <summary>
	/// Creates a path matcher for the given pattern. A pattern may contain the
	/// wildcards "?", "*", and "**". The directory separator is '/'.
	/// </summary>
	/// <param name="pattern">to match</param>
	/// <param name="dirOnly">whether to match only directories</param>
	/// <returns>a matcher for the given pattern</returns>
	/// <exception cref="InvalidPatternException">if the pattern is invalid</exception>
	public static IIMatcher CreatePathMatcher(string pattern, bool dirOnly) {
		return PathMatcher.CreatePathMatcher(pattern, Character.ValueOf(FastIgnoreRule.PathSeparator), dirOnly);
	}

	/// <summary>Matches entire given string</summary>
	/// <param name="path">string which is not null, but might be empty</param>
	/// <param name="assumeDirectory">
	/// true to assume this path as directory (even if it doesn't end
	///            with a slash)
	/// </param>
	/// <param name="pathMatch">
	/// <c>true</c> if the match is for the full path: prefix-only
	///            matches are not allowed
	/// </param>
	/// <returns>true if this matcher pattern matches given string</returns>
	bool Matches(string path, bool assumeDirectory, bool pathMatch);

	/// <summary>Matches only part of given string</summary>
	/// <param name="segment">string which is not null, but might be empty</param>
	/// <param name="startIncl">start index, inclusive</param>
	/// <param name="endExcl">end index, exclusive</param>
	/// <returns>true if this matcher pattern matches given string</returns>
	bool Matches(string segment, int startIncl, int endExcl);
}
