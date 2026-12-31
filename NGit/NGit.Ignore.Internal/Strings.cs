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
using FastIgnoreRule = NGit.Ignore.FastIgnoreRule;
using InvalidPatternException = NGit.Errors.InvalidPatternException;
using JGitText = NGit.Internal.JGitText;

/// <summary>
/// Various <c>java.lang.String</c> related utility methods, written mostly to
/// avoid generation of new String objects (e.g. via splitting Strings etc).
/// </summary>
public class Strings {
	internal static char GetPathSeparator(char? pathSeparator) {
		return pathSeparator == null ? FastIgnoreRule.PathSeparator : pathSeparator.CharValue();
	}

	/// <summary>Strip trailing characters</summary>
	/// <param name="pattern">non null</param>
	/// <param name="c">character to remove</param>
	/// <returns>new string with all trailing characters removed</returns>
	public static string StripTrailing(string pattern, char c) {
		for (int i = pattern.Length - 1; i >= 0; i--) {
			char charAt = pattern[i];
			if (charAt != c) {
				if (i == pattern.Length - 1) {
					return pattern;
				}
				return pattern.SubstringTo(0, i + 1);
			}
		}
		return "";
		//$NON-NLS-1$
	}

	/// <summary>Check if pattern is a directory pattern ending with a path separator</summary>
	/// <param name="pattern">non null</param>
	/// <returns>
	/// <c>true</c> if the last character, which is not whitespace, is a
	///         path separator
	/// </returns>
	public static bool IsDirectoryPattern(string pattern) {
		for (int i = pattern.Length - 1; i >= 0; i--) {
			char charAt = pattern[i];
			if (!Character.IsWhitespace(charAt)) {
				return charAt == FastIgnoreRule.PathSeparator;
			}
		}
		return false;
	}

	internal static int Count(string s, char c, bool ignoreFirstLast) {
		int start = 0;
		int count = 0;
		int length = s.Length;
		while (start < length) {
			start = s.IndexOfOrdinal(c, start);
			if (start == -1) {
				break;
			}
			if (!ignoreFirstLast || (start != 0 && start != length - 1)) {
				count++;
			}
			start++;
		}
		return count;
	}

	/// <summary>Splits given string to substrings by given separator</summary>
	/// <param name="pattern">non null</param>
	/// <param name="slash">separator char</param>
	/// <returns>list of substrings</returns>
	public static List<string> Split(string pattern, char slash) {
		int count = Count(pattern, slash, true);
		if (count < 1) {
			throw new System.InvalidOperationException("Pattern must have at least two segments: " + pattern);
		}
		//$NON-NLS-1$
		List<string> segments = new ArrayList<string>(count);
		int right = 0;
		while (true) {
			int left = right;
			right = pattern.IndexOfOrdinal(slash, right);
			if (right == -1) {
				if (left < pattern.Length) {
					segments.Add(pattern.Substring(left));
				}
				break;
			}
			if (right - left > 0) {
				if (left == 1) {
					segments.Add(pattern.SubstringTo(left - 1, right));
				}
				else if (right == pattern.Length - 1) {
					segments.Add(pattern.SubstringTo(left, right + 1));
				}
				else {
					segments.Add(pattern.SubstringTo(left, right));
				}
			}
			right++;
		}
		return segments;
	}

	internal static bool IsWildCard(string pattern) {
		return pattern.IndexOfOrdinal('*') != -1 || IsComplexWildcard(pattern);
	}

	private static bool IsComplexWildcard(string pattern) {
		if (pattern.IndexOfOrdinal('[') != -1) {
			return true;
		}
		if (pattern.IndexOfOrdinal('?') != -1) {
			return true;
		}
		// check if the backslash escapes one of the glob special characters
		// if not, backslash is not part of a regex and treated literally
		int backSlash = pattern.IndexOfOrdinal('\\');
		if (backSlash >= 0) {
			int nextIdx = backSlash + 1;
			if (pattern.Length == nextIdx) {
				return false;
			}
			char nextChar = pattern[nextIdx];
			// If the backslash _might_ escape a metacharacter, we have
			// something complex
			return nextChar == '?' || nextChar == '*' || nextChar == '[';
		}
		return false;
	}

	internal static Strings.PatternState CheckWildCards(string pattern) {
		if (IsComplexWildcard(pattern)) {
			return Strings.PatternState.Complex;
		}
		int startIdx = pattern.IndexOfOrdinal('*');
		if (startIdx < 0) {
			return Strings.PatternState.None;
		}
		if (startIdx == pattern.Length - 1) {
			return Strings.PatternState.TrailingAsteriskOnly;
		}
		if (pattern.LastIndexOfOrdinal('*') == 0) {
			return Strings.PatternState.LeadingAsteriskOnly;
		}
		return Strings.PatternState.Complex;
	}

	internal class PatternState : Sharpen.Enum {
		[Sharpen.JavaName("LEADING_ASTERISK_ONLY")] public static readonly PatternState LeadingAsteriskOnly = (PatternState)new PatternState().Init("LEADING_ASTERISK_ONLY", 0);

		[Sharpen.JavaName("TRAILING_ASTERISK_ONLY")] public static readonly PatternState TrailingAsteriskOnly = (PatternState)new PatternState().Init("TRAILING_ASTERISK_ONLY", 1);

		[Sharpen.JavaName("COMPLEX")] public static readonly PatternState Complex = (PatternState)new PatternState().Init("COMPLEX", 2);

		[Sharpen.JavaName("NONE")] public static readonly PatternState None = (PatternState)new PatternState().Init("NONE", 3);

		private static readonly PatternState[] values_ = { LeadingAsteriskOnly, TrailingAsteriskOnly, Complex, None };

		public static PatternState[] Values() {
			return (PatternState[])values_.Clone();
		}

		public static PatternState ValueOf(string name) {
			return (PatternState)Sharpen.Enum.ValueOf(typeof(PatternState), name);
		}
	}

	[Sharpen.JavaName("POSIX_CHAR_CLASSES")] internal static readonly List<string> PosixCharClasses = Arrays.AsList<string>("alnum", "alpha", "blank", "cntrl", "digit", "graph", "lower", "print", "punct", "space", "upper", "xdigit", "word");

	[Sharpen.JavaName("DL")] private const string Dl = "\\p{javaDigit}\\p{javaLetter}";

	//$NON-NLS-1$
	[Sharpen.JavaName("JAVA_CHAR_CLASSES")] internal static readonly List<string> JavaCharClasses = Arrays.AsList<string>("\\p{Alnum}", "\\p{javaLetter}", "\\p{Blank}", "\\p{Cntrl}", "\\p{javaDigit}", "[\\p{Graph}" + Dl + "]", "\\p{Ll}", "[\\p{Print}" + Dl + "]", "\\p{Punct}", "\\p{Space}", "\\p{Lu}", "\\p{XDigit}", "[" + Dl + "_]");

	// Collating symbols [[.a.]] or equivalence class expressions [[=a=]] are
	// not supported by CLI git (at least not by 1.9.1)
	[Sharpen.JavaName("UNSUPPORTED")] internal static readonly Pattern Unsupported = Pattern.Compile("\\[\\[[.=]\\w+[.=]\\]\\]");

	//$NON-NLS-1$
	/// <summary>Conversion from glob to Java regex following two sources:</summary>
	/// <param name="pattern">non null pattern</param>
	/// <returns>Java regex pattern corresponding to given glob pattern</returns>
	/// <exception cref="InvalidPatternException">if pattern is invalid</exception>
	/// <remarks>
	/// <list type="bullet">
	/// <item><description>http://man7.org/linux/man-pages/man7/glob.7.html
	/// </description></item><item><description>org.eclipse.jgit.fnmatch.FileNameMatcher.java Seems that there are
	/// various ways to define what "glob" can be.
	/// </description></item></list>
	/// </remarks>
	internal static Pattern ConvertGlob(string pattern) {
		if (Unsupported.Matcher(global::Sharpen.Strings.Chars(pattern)).Find()) {
			throw new InvalidPatternException("Collating symbols [[.a.]] or equivalence class expressions [[=a=]] are not supported", pattern);
		}
		StringBuilder sb = new StringBuilder(pattern.Length);
		int in_brackets = 0;
		bool seenEscape = false;
		bool ignoreLastBracket = false;
		bool in_char_class = false;
		// 6 is the length of the longest posix char class "xdigit"
		char[] charClass = new char[6];
		for (int i = 0; i < pattern.Length; i++) {
			char c = pattern[i];
			switch (c) {
			case '*':
				if (seenEscape || in_brackets > 0) {
					sb.Append(c);
				}
				else {
					sb.Append('.').Append(c);
				}
				break;
			case '(':
			// fall-through
			case ')':
			// fall-through
			case '{':
			// fall-through
			case '}':
			// fall-through
			case '+':
			// fall-through
			case '$':
			// fall-through
			case '^':
			// fall-through
			case '|':
				if (seenEscape || in_brackets > 0) {
					sb.Append(c);
				}
				else {
					sb.Append('\\').Append(c);
				}
				break;
			case '.':
				if (seenEscape || in_brackets > 0) {
					sb.Append(c);
				}
				else {
					sb.Append('\\').Append('.');
				}
				break;
			case '?':
				if (seenEscape || in_brackets > 0) {
					sb.Append(c);
				}
				else {
					sb.Append('.');
				}
				break;
			case ':':
				if (in_brackets > 0) {
					if (LookBehind(sb) == '[' && Character.IsLetter(LookAhead(pattern, i))) {
						in_char_class = true;
					}
				}
				sb.Append(c);
				break;
			case '-':
				if (in_brackets > 0) {
					if (LookAhead(pattern, i) == ']') {
						sb.Append('\\').Append(c);
					}
					else {
						sb.Append(c);
					}
				}
				else {
					sb.Append(c);
				}
				break;
			case '\\':
				if (seenEscape) {
					sb.Append(c);
					seenEscape = false;
					continue;
				}
				if (i + 1 == pattern.Length) {
					// Lone backslash at end of pattern is dropped.
					break;
				}
				char lookAhead = LookAhead(pattern, i);
				if (in_brackets > 0 && (lookAhead == ']' || lookAhead == '[')) {
					ignoreLastBracket = true;
				}
				if (lookAhead == '0' || (lookAhead >= 'a' && lookAhead <= 'z') || (lookAhead >= 'A' && lookAhead <= 'Z')) {
					// Can be escaped in a glob pattern, but don't need to.
					// Escaping these is invalid in a Java regexp. Glob patterns
					// do not have the escaped constructs a Java regexp has
					// (like \d, \Q, \x, or also \0).
					break;
				}
				sb.Append(c);
				break;
			case '[':
				if (in_brackets > 0) {
					if (!seenEscape) {
						sb.Append('\\');
					}
					sb.Append('[');
					ignoreLastBracket = true;
				}
				else {
					if (!seenEscape) {
						in_brackets++;
						ignoreLastBracket = false;
					}
					sb.Append('[');
				}
				break;
			case ']':
				if (seenEscape) {
					sb.Append(']');
					ignoreLastBracket = true;
					break;
				}
				if (in_brackets <= 0) {
					sb.Append('\\').Append(']');
					ignoreLastBracket = true;
					break;
				}
				char lookBehind = LookBehind(sb);
				if ((lookBehind == '[' && !ignoreLastBracket) || lookBehind == '^') {
					sb.Append('\\');
					sb.Append(']');
					ignoreLastBracket = true;
				}
				else {
					ignoreLastBracket = false;
					if (!in_char_class) {
						in_brackets--;
						sb.Append(']');
					}
					else {
						in_char_class = false;
						string charCl = CheckPosixCharClass(charClass);
						// delete last \[:: chars and set the pattern
						if (charCl != null) {
							sb.SetLength(sb.Length() - 4);
							sb.Append(charCl);
						}
						Reset(charClass);
					}
				}
				break;
			case '!':
				if (in_brackets > 0) {
					if (LookBehind(sb) == '[') {
						sb.Append('^');
					}
					else {
						sb.Append(c);
					}
				}
				else {
					sb.Append(c);
				}
				break;
			default:
				if (in_char_class) {
					SetNext(charClass, c);
				}
				else {
					sb.Append(c);
				}
				break;
			}
			// end switch
			seenEscape = c == '\\';
		}
		// end for
		if (in_brackets > 0) {
			throw new InvalidPatternException("Not closed bracket?", pattern);
		}
		//$NON-NLS-1$
		try {
			return Pattern.Compile(sb.ToString(), Pattern.DOTALL);
		}
		catch (PatternSyntaxException e) {
			throw new InvalidPatternException(MessageFormat.Format(JGitText.Get().invalidIgnoreRule, pattern), pattern, e);
		}
	}

	/// <param name="buffer">buffer</param>
	/// <returns>
	/// zero of the buffer is empty, otherwise the last character from
	///         buffer
	/// </returns>
	private static char LookBehind(StringBuilder buffer) {
		return buffer.Length() > 0 ? buffer.CharAt(buffer.Length() - 1) : unchecked((char)(0));
	}

	/// <summary>Lookahead next character after given index in pattern</summary>
	/// <param name="pattern">the pattern</param>
	/// <param name="i">current pointer in the pattern</param>
	/// <returns>
	/// zero if the index is out of range, otherwise the next character
	///         from given position
	/// </returns>
	private static char LookAhead(string pattern, int i) {
		int idx = i + 1;
		return idx >= pattern.Length ? unchecked((char)(0)) : pattern[idx];
	}

	private static void SetNext(char[] buffer, char c) {
		for (int i = 0; i < buffer.Length; i++) {
			if (buffer[i] == 0) {
				buffer[i] = c;
				break;
			}
		}
	}

	private static void Reset(char[] buffer) {
		for (int i = 0; i < buffer.Length; i++) {
			buffer[i] = unchecked((char)(0));
		}
	}

	private static string CheckPosixCharClass(char[] buffer) {
		for (int i = 0; i < PosixCharClasses.Size(); i++) {
			string clazz = PosixCharClasses.Get(i);
			bool match = true;
			for (int j = 0; j < clazz.Length; j++) {
				if (buffer[j] != clazz[j]) {
					match = false;
					break;
				}
			}
			if (match) {
				return JavaCharClasses.Get(i);
			}
		}
		return null;
	}

	internal static string Unescape(string s) {
		if (s.IndexOfOrdinal('\\') < 0) {
			return s;
		}
		int len = s.Length;
		StringBuilder sb = new StringBuilder(len);
		for (int i = 0; i < len; i++) {
			char ch = s[i];
			if (ch == '\\') {
				if (i + 1 < len) {
					char next = s[i + 1];
					if (next == '\\') {
						sb.Append(ch);
						i++;
					}
				}
			}
			else {
				sb.Append(ch);
			}
		}
		return sb.ToString();
	}
}
