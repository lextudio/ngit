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

/*
 * Matcher built from path segments containing wildcards. This matcher converts
 * glob wildcards to Java {@link java.util.regex.Pattern}'s.
 * <p>
 * This class is immutable and thread safe.
 */
public class WildCardMatcher : NameMatcher {
	internal readonly Pattern p;

	internal WildCardMatcher(string pattern, char? pathSeparator, bool dirOnly) : base(pattern, pathSeparator, dirOnly, false) {
		p = Strings.ConvertGlob(subPattern);
	}

	public override bool Matches(string segment, int startIncl, int endExcl) {
		return p.Matcher(global::Sharpen.Strings.Chars(segment.SubstringTo(startIncl, endExcl))).Matches();
	}
}
