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

/// <summary>
/// Wildmatch matcher for "double star" (<c>**</c>) pattern only. This
/// matcher matches any path.
/// </summary>
/// <remarks>This class is immutable and thread safe.</remarks>
public sealed class WildMatcher : AbstractMatcher {
	internal const string WILDMATCH = "**";

	//$NON-NLS-1$
	// double star for the beginning of pattern
	internal const string WILDMATCH2 = "/**";

	//$NON-NLS-1$
	internal WildMatcher(bool dirOnly) : base(WILDMATCH, dirOnly) {
	}

	public sealed override bool Matches(string path, bool assumeDirectory, bool pathMatch) {
		return !dirOnly || assumeDirectory || (!pathMatch && IsSubdirectory(path));
	}

	public sealed override bool Matches(string segment, int startIncl, int endExcl) {
		return true;
	}

	private static bool IsSubdirectory(string path) {
		int slashIndex = path.IndexOfOrdinal('/');
		return slashIndex >= 0 && slashIndex < path.Length - 1;
	}
}
