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
using IIMatcher = NGit.Ignore.IIMatcher;
using InvalidPatternException = NGit.Errors.InvalidPatternException;

/// <summary>Matcher built by patterns consists of multiple path segments.</summary>
/// <remarks>This class is immutable and thread safe.</remarks>
public class PathMatcher : AbstractMatcher {
	[Sharpen.JavaName("WILD_NO_DIRECTORY")] private static readonly WildMatcher WildNoDirectory = new WildMatcher(false);

	[Sharpen.JavaName("WILD_ONLY_DIRECTORY")] private static readonly WildMatcher WildOnlyDirectory = new WildMatcher(true);

	private readonly List<IIMatcher> matchers;

	private readonly char slash;

	private readonly bool beginning;

	private PathMatcher(string pattern, char? pathSeparator, bool dirOnly) : base(pattern, dirOnly) {
		slash = Strings.GetPathSeparator(pathSeparator);
		beginning = pattern.IndexOfOrdinal(slash) == 0;
		if (IsSimplePathWithSegments(pattern)) {
			matchers = null;
		}
		else {
			matchers = CreateMatchers(Strings.Split(pattern, slash), pathSeparator, dirOnly);
		}
	}

	private bool IsSimplePathWithSegments(string path) {
		return !Strings.IsWildCard(path) && path.IndexOfOrdinal('\\') < 0 && Strings.Count(path, slash, true) > 0;
	}

	private static List<IIMatcher> CreateMatchers(List<string> segments, char? pathSeparator, bool dirOnly) {
		List<IIMatcher> matchers = new ArrayList<IIMatcher>(segments.Size());
		for (int i = 0; i < segments.Size(); i++) {
			string segment = segments.Get(i);
			IIMatcher matcher = CreateNameMatcher0(segment, pathSeparator, dirOnly, i == segments.Size() - 1);
			if (i > 0) {
				IIMatcher last = matchers.Get(matchers.Size() - 1);
				if (IsWild(matcher) && IsWild(last)) {
					matchers.Remove(matchers.Size() - 1);
				}
			}
			matchers.Add(matcher);
		}
		return matchers;
	}

	/// <summary>Create path matcher</summary>
	/// <param name="pattern">a pattern</param>
	/// <param name="pathSeparator">
	/// if this parameter isn't null then this character will not
	///            match at wildcards(* and ? are wildcards).
	/// </param>
	/// <param name="dirOnly">a boolean.</param>
	/// <returns>never null</returns>
	/// <exception cref="InvalidPatternException">if pattern is invalid</exception>
	public static IIMatcher CreatePathMatcher(string pattern, char? pathSeparator, bool dirOnly) {
		pattern = Trim(pattern);
		if (IsEscape(pattern, pattern.Length - 1) && !dirOnly) {
			// Last character is a backslash that is an escape: never matches or
			// produces an error.
			return IIMatcher.NoMatch;
			// Or throw an exception?
		}
		char slash = Strings.GetPathSeparator(pathSeparator);
		// ignore possible leading and trailing slash
		int slashIdx = pattern.IndexOfOrdinal(slash, 1);
		if (slashIdx > 0 && slashIdx < pattern.Length - 1) {
			return new PathMatcher(pattern, pathSeparator, dirOnly);
		}
		return CreateNameMatcher0(pattern, pathSeparator, dirOnly, true);
	}

	/// <summary>
	/// Trim trailing spaces, unless they are escaped with backslash, see
	/// https://www.kernel.org/pub/software/scm/git/docs/gitignore.html
	/// </summary>
	/// <param name="pattern">non null</param>
	/// <returns>trimmed pattern</returns>
	private static string Trim(string pattern) {
		int i = pattern.Length - 1;
		while (i >= 0 && pattern[i] == ' ') {
			i--;
		}
		if (i < 0) {
			return "";
			//$NON-NLS-1$
		}
		else if (i == pattern.Length - 1) {
			// Last character was not a space.
			return pattern;
		}
		// i is on the last non-space
		if (IsEscape(pattern, i)) {
			// Last space was escaped by backslash: remove backslash and
			// keep space
			return pattern.SubstringTo(0, i) + ' ';
		}
		return pattern.SubstringTo(0, i + 1);
	}

	private static bool IsEscape(string pattern, int from) {
		// Count backslashes, if odd the last one is an escape
		int i = from;
		while (i >= 0 && pattern[i] == '\\') {
			i--;
		}
		return ((from - i) & 1) != 0;
	}

	private static IIMatcher CreateNameMatcher0(string segment, char? pathSeparator, bool dirOnly, bool lastSegment) {
		// check if we see /** or ** segments => double star pattern
		if (WildMatcher.Wildmatch.Equals(segment) || WildMatcher.Wildmatch2.Equals(segment)) {
			return dirOnly && lastSegment ? WildOnlyDirectory : WildNoDirectory;
		}
		Strings.PatternState state = Strings.CheckWildCards(segment);
		switch (state.Ordinal()) {
		case 0 /* LEADING_ASTERISK_ONLY */:
			return new LeadingAsteriskMatcher(segment, pathSeparator, dirOnly);
		case 1 /* TRAILING_ASTERISK_ONLY */:
			return new TrailingAsteriskMatcher(segment, pathSeparator, dirOnly);
		case 2 /* COMPLEX */:
			return new WildCardMatcher(segment, pathSeparator, dirOnly);
		default:
			return new NameMatcher(segment, pathSeparator, dirOnly, true);
		}
	}

	public override bool Matches(string path, bool assumeDirectory, bool pathMatch) {
		if (matchers == null) {
			return SimpleMatch(path, assumeDirectory, pathMatch);
		}
		return Iterate(path, 0, path.Length, assumeDirectory, pathMatch);
	}

	/*
	 * Stupid but fast string comparison: the case where we don't have to match
	 * wildcards or single segments (mean: this is multi-segment path which must
	 * be at the beginning of the another string)
	 */
	private bool SimpleMatch(string path, bool assumeDirectory, bool pathMatch) {
		bool hasSlash = path.IndexOfOrdinal(slash) == 0;
		if (beginning && !hasSlash) {
			path = slash + path;
		}
		if (!beginning && hasSlash) {
			path = path.Substring(1);
		}
		if (path.Equals(pattern)) {
			// Exact match: must meet directory expectations
			return !dirOnly || assumeDirectory;
		}
		/*
		 * Add slashes for startsWith check. This avoids matching e.g.
		 * "/src/new" to /src/newfile" but allows "/src/new" to match
		 * "/src/new/newfile", as is the git standard
		 */
		string prefix = pattern + slash;
		if (pathMatch) {
			return path.Equals(prefix) && (!dirOnly || assumeDirectory);
		}
		if (path.StartsWithOrdinal(prefix)) {
			return true;
		}
		return false;
	}

	public override bool Matches(string segment, int startIncl, int endExcl) {
		throw new System.NotSupportedException("Path matcher works only on entire paths");
		//$NON-NLS-1$
	}

	private bool Iterate(string path, int startIncl, int endExcl, bool assumeDirectory, bool pathMatch) {
		int matcher = 0;
		int right = startIncl;
		bool match = false;
		int lastWildmatch = -1;
		// ** matches may get extended if a later match fails. When that
		// happens, we must extend the ** by exactly one segment.
		// wildmatchBacktrackPos records the end of the segment after a **
		// match, so that we can reset correctly.
		int wildmatchBacktrackPos = -1;
		while (true) {
			int left = right;
			right = path.IndexOfOrdinal(slash, right);
			if (right == -1) {
				if (left < endExcl) {
					match = Matches(matcher, path, left, endExcl, assumeDirectory, pathMatch);
				}
				else {
					// a/** should not match a/ or a
					match = match && !IsWild(matchers.Get(matcher));
				}
				if (match) {
					if (matcher < matchers.Size() - 1 && IsWild(matchers.Get(matcher))) {
						// ** can match *nothing*: a/**/b match also a/b
						matcher++;
						match = Matches(matcher, path, left, endExcl, assumeDirectory, pathMatch);
					}
					else if (dirOnly && !assumeDirectory) {
						// Directory expectations not met
						return false;
					}
				}
				return match && matcher + 1 == matchers.Size();
			}
			if (wildmatchBacktrackPos < 0) {
				wildmatchBacktrackPos = right;
			}
			if (right - left > 0) {
				match = Matches(matcher, path, left, right, assumeDirectory, pathMatch);
			}
			else {
				// path starts with slash???
				right++;
				continue;
			}
			if (match) {
				bool wasWild = IsWild(matchers.Get(matcher));
				if (wasWild) {
					lastWildmatch = matcher;
					wildmatchBacktrackPos = -1;
					// ** can match *nothing*: a/**/b match also a/b
					right = left - 1;
				}
				matcher++;
				if (matcher == matchers.Size()) {
					// We had a prefix match here.
					if (!pathMatch) {
						return true;
					}
					if (right == endExcl - 1) {
						// Extra slash at the end: actually a full match.
						// Must meet directory expectations
						return !dirOnly || assumeDirectory;
					}
					// Prefix matches only if pattern ended with /**
					if (wasWild) {
						return true;
					}
					if (lastWildmatch >= 0) {
						// Consider pattern **/x and input x/x.
						// We've matched the prefix x/ so far: we
						// must try to extend the **!
						matcher = lastWildmatch + 1;
						right = wildmatchBacktrackPos;
						wildmatchBacktrackPos = -1;
					}
					else {
						return false;
					}
				}
			}
			else if (lastWildmatch != -1) {
				matcher = lastWildmatch + 1;
				right = wildmatchBacktrackPos;
				wildmatchBacktrackPos = -1;
			}
			else {
				return false;
			}
			right++;
		}
	}

	private bool Matches(int matcherIdx, string path, int startIncl, int endExcl, bool assumeDirectory, bool pathMatch) {
		IIMatcher matcher = matchers.Get(matcherIdx);
		bool matches = matcher.Matches(path, startIncl, endExcl);
		if (!matches || !pathMatch || matcherIdx < matchers.Size() - 1 || !(matcher is AbstractMatcher)) {
			return matches;
		}
		return assumeDirectory || !((AbstractMatcher)matcher).dirOnly;
	}

	private static bool IsWild(IIMatcher matcher) {
		return (object)matcher == (object)WildNoDirectory || (object)matcher == (object)WildOnlyDirectory;
	}
}
