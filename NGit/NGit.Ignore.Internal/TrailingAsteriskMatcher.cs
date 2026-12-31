/*
 * Copyright (C) 2014, Andrey Loskutov <loskutov@gmx.de> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Ignore.Internal;

using Sharpen;

/// <summary>Matcher for simple patterns ending with an asterisk, e.g. "Makefile.*"</summary>
public class TrailingAsteriskMatcher : NameMatcher {
	internal TrailingAsteriskMatcher(string pattern, char? pathSeparator, bool dirOnly) : base(pattern, pathSeparator, dirOnly, true) {
		if (subPattern[subPattern.Length - 1] != '*') {
			throw new System.ArgumentException("Pattern must have trailing asterisk: " + pattern);
		}
		//$NON-NLS-1$
	}

	public override bool Matches(string segment, int startIncl, int endExcl) {
		// faster local access, same as in string.indexOf()
		string s = subPattern;
		// we don't need to count '*' character itself
		int subLenth = s.Length - 1;
		// simple /*/ pattern
		if (subLenth == 0) {
			return true;
		}
		if (subLenth > (endExcl - startIncl)) {
			return false;
		}
		for (int i = 0; i < subLenth; i++) {
			char c1 = s[i];
			char c2 = segment[i + startIncl];
			if (c1 != c2) {
				return false;
			}
		}
		return true;
	}
}
