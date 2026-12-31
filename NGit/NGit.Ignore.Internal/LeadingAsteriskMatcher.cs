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

/// <summary>Matcher for simple regex patterns starting with an asterisk, e.g. "*.tmp"</summary>
public class LeadingAsteriskMatcher : NameMatcher {
	internal LeadingAsteriskMatcher(string pattern, char? pathSeparator, bool dirOnly) : base(pattern, pathSeparator, dirOnly, true) {
		if (subPattern[0] != '*') {
			throw new System.ArgumentException("Pattern must have leading asterisk: " + pattern);
		}
		//$NON-NLS-1$
	}

	public override bool Matches(string segment, int startIncl, int endExcl) {
		// faster local access, same as in string.indexOf()
		string s = subPattern;
		// we don't need to count '*' character itself
		int subLength = s.Length - 1;
		// simple /*/ pattern
		if (subLength == 0) {
			return true;
		}
		if (subLength > (endExcl - startIncl)) {
			return false;
		}
		for (int i = subLength, j = endExcl - 1; i > 0; i--, j--) {
			char c1 = s[i];
			char c2 = segment[j];
			if (c1 != c2) {
				return false;
			}
		}
		return true;
	}
}
