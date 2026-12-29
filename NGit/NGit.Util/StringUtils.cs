/*
 * Copyright (C) 2009-2022, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;

/*
 * Miscellaneous string comparison utility methods.
 */
public sealed class StringUtils {
	private const string EMPTY = "";

	//$NON-NLS-1$
	private const long KiB = 1024;

	private const long MiB = 1024 * KiB;

	private const long GiB = 1024 * MiB;

	private static readonly char[] LC;

	private StringUtils() {
		// Do not create instances
	}

	/*
	 * Convert the input to lowercase.
	 * <p>
	 * This method does not honor the JVM locale, but instead always behaves as
	 * though it is in the US-ASCII locale. Only characters in the range 'A'
	 * through 'Z' are converted. All other characters are left as-is, even if
	 * they otherwise would have a lowercase character equivalent.
	 *
	 * @param c
	 *            the input character.
	 * @return lowercase version of the input.
	 */
	public static char ToLowerCase(char c) {
		return c <= 'Z' ? LC[c] : c;
	}

	/*
	 * Convert the input string to lower case, according to the "C" locale.
	 * <p>
	 * This method does not honor the JVM locale, but instead always behaves as
	 * though it is in the US-ASCII locale. Only characters in the range 'A'
	 * through 'Z' are converted, all other characters are left as-is, even if
	 * they otherwise would have a lowercase character equivalent.
	 *
	 * @param in
	 *            the input string. Must not be null.
	 * @return a copy of the input string, after converting characters in the
	 *         range 'A'..'Z' to 'a'..'z'.
	 */
	public static string ToLowerCase(string @in) {
		StringBuilder r = new StringBuilder(@in.Length);
		for (int i = 0; i < @in.Length; i++) {
			r.Append(ToLowerCase(@in[i]));
		}
		return r.ToString();
	}

	/*
	 * Borrowed from commons-lang <code>StringUtils.capitalize()</code> method.
	 *
	 * <p>
	 * Capitalizes a String changing the first letter to title case as per
	 * {@link java.lang.Character#toTitleCase(char)}. No other letters are
	 * changed.
	 * </p>
	 * <p>
	 * A <code>null</code> input String returns <code>null</code>.
	 * </p>
	 *
	 * @param str
	 *            the String to capitalize, may be null
	 * @return the capitalized String, <code>null</code> if null String input
	 * @since 4.0
	 */
	public static string Capitalize(string str) {
		int strLen;
		if (str == null || (strLen = str.Length) == 0) {
			return str;
		}
		return (new StringBuilder(strLen)).Append(Character.ToTitleCase(str[0])).Append(str.Substring(1)).ToString();
	}

	/*
	 * Test if two strings are equal, ignoring case.
	 * <p>
	 * This method does not honor the JVM locale, but instead always behaves as
	 * though it is in the US-ASCII locale.
	 *
	 * @param a
	 *            first string to compare.
	 * @param b
	 *            second string to compare.
	 * @return true if a equals b
	 */
	public static bool EqualsIgnoreCase(string a, string b) {
		if (References.IsSameObject<string>(a, b)) {
			return true;
		}
		if (a.Length != b.Length) {
			return false;
		}
		for (int i = 0; i < a.Length; i++) {
			if (ToLowerCase(a[i]) != ToLowerCase(b[i])) {
				return false;
			}
		}
		return true;
	}

	/*
	 * Compare two strings, ignoring case.
	 * <p>
	 * This method does not honor the JVM locale, but instead always behaves as
	 * though it is in the US-ASCII locale.
	 *
	 * @param a
	 *            first string to compare.
	 * @param b
	 *            second string to compare.
	 * @since 2.0
	 * @return an int.
	 */
	public static int CompareIgnoreCase(string a, string b) {
		for (int i = 0; i < a.Length && i < b.Length; i++) {
			int d = ToLowerCase(a[i]) - ToLowerCase(b[i]);
			if (d != 0) {
				return d;
			}
		}
		return a.Length - b.Length;
	}

	/*
	 * Compare two strings, honoring case.
	 * <p>
	 * This method does not honor the JVM locale, but instead always behaves as
	 * though it is in the US-ASCII locale.
	 *
	 * @param a
	 *            first string to compare.
	 * @param b
	 *            second string to compare.
	 * @since 2.0
	 * @return an int.
	 */
	public static int CompareWithCase(string a, string b) {
		for (int i = 0; i < a.Length && i < b.Length; i++) {
			int d = a[i] - b[i];
			if (d != 0) {
				return d;
			}
		}
		return a.Length - b.Length;
	}

	/*
	 * Parse a string as a standard Git boolean value. See
	 * {@link #toBooleanOrNull(String)}.
	 *
	 * @param stringValue
	 *            the string to parse.
	 * @return the boolean interpretation of {@code stringValue}.
	 * @throws java.lang.IllegalArgumentException
	 *             if {@code stringValue} is not recognized as one of the standard
	 *             boolean names.
	 */
	public static bool ToBoolean(string stringValue) {
		if (stringValue == null) {
			throw new System.NullReferenceException(JGitText.Get().expectedBooleanStringValue);
		}
		bool? @bool = ToBooleanOrNull(stringValue);
		if (@bool == null) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().notABoolean, stringValue));
		}
		return @bool.BooleanValue();
	}

	/*
	 * Parse a string as a standard Git boolean value.
	 * <p>
	 * The terms {@code yes}, {@code true}, {@code 1}, {@code on} can all be
	 * used to mean {@code true}.
	 * <p>
	 * The terms {@code no}, {@code false}, {@code 0}, {@code off} can all be
	 * used to mean {@code false}.
	 * <p>
	 * Comparisons ignore case, via {@link #equalsIgnoreCase(String, String)}.
	 *
	 * @param stringValue
	 *            the string to parse.
	 * @return the boolean interpretation of {@code value} or null in case the
	 *         string does not represent a boolean value
	 */
	public static bool? ToBooleanOrNull(string stringValue) {
		if (stringValue == null) {
			return null;
		}
		if (EqualsIgnoreCase("yes", stringValue) || EqualsIgnoreCase("true", stringValue) || EqualsIgnoreCase("1", stringValue) || EqualsIgnoreCase("on", stringValue)) {
			return Boolean.TRUE;
		}
		else if (EqualsIgnoreCase("no", stringValue) || EqualsIgnoreCase("false", stringValue) || EqualsIgnoreCase("0", stringValue) || EqualsIgnoreCase("off", stringValue)) {
			return Boolean.FALSE;
		}
		else {
			return null;
		}
	}

	/*
	 * Join a collection of Strings together using the specified separator.
	 *
	 * @param parts
	 *            Strings to join
	 * @param separator
	 *            used to join
	 * @return a String with all the joined parts
	 */
	public static string Join(Collection<string> parts, string separator) {
		return Join(parts, separator, separator);
	}

	/*
	 * Join a collection of Strings together using the specified separator and a
	 * lastSeparator which is used for joining the second last and the last
	 * part.
	 *
	 * @param parts
	 *            Strings to join
	 * @param separator
	 *            separator used to join all but the two last elements
	 * @param lastSeparator
	 *            separator to use for joining the last two elements
	 * @return a String with all the joined parts
	 */
	public static string Join(Collection<string> parts, string separator, string lastSeparator) {
		StringBuilder sb = new StringBuilder();
		int i = 0;
		int lastIndex = parts.Size() - 1;
		foreach (string part in parts) {
			sb.Append(part);
			if (i == lastIndex - 1) {
				sb.Append(lastSeparator);
			}
			else if (i != lastIndex) {
				sb.Append(separator);
			}
			i++;
		}
		return sb.ToString();
	}

	/*
	 * Remove the specified character from beginning and end of a string
	 * <p>
	 * If the character repeats, all copies
	 *
	 * @param str input string
	 * @param c character to remove
	 * @return the input string with c
	 * @since 7.2
	 */
	public static string Trim(string str, char c) {
		if (str == null || str.Length == 0) {
			return str;
		}
		int endPos = str.Length - 1;
		while (endPos >= 0 && str[endPos] == c) {
			endPos--;
		}
		// Whole string is c
		if (endPos == -1) {
			return EMPTY;
		}
		int startPos = 0;
		while (startPos < endPos && str[startPos] == c) {
			startPos++;
		}
		if (startPos == 0 && endPos == str.Length - 1) {
			// No need to copy
			return str;
		}
		return str.SubstringTo(startPos, endPos + 1);
	}

	/*
	 * Appends {@link Constants#DOT_GIT_EXT} unless the given name already ends
	 * with that suffix.
	 *
	 * @param name
	 *            to complete
	 * @return the name ending with {@link Constants#DOT_GIT_EXT}
	 * @since 6.1
	 */
	public static string NameWithDotGit(string name) {
		if (name.EndsWithOrdinal(Constants.DOT_GIT_EXT)) {
			return name;
		}
		return name + Constants.DOT_GIT_EXT;
	}

	/*
	 * Test if a string is empty or null.
	 *
	 * @param stringValue
	 *            the string to check
	 * @return <code>true</code> if the string is <code>null</code> or empty
	 */
	public static bool IsEmptyOrNull(string stringValue) {
		return stringValue == null || stringValue.Length == 0;
	}

	/*
	 * Replace CRLF, CR or LF with a single space.
	 *
	 * @param in
	 *            A string with line breaks
	 * @return in without line breaks
	 * @since 3.1
	 */
	public static string ReplaceLineBreaksWithSpace(string @in) {
		char[] buf = new char[@in.Length];
		int o = 0;
		for (int i = 0; i < buf.Length; ++i) {
			char ch = @in[i];
			switch (ch) {
			case '\r':
				if (i + 1 < buf.Length && @in[i + 1] == '\n') {
					buf[o++] = ' ';
					++i;
				}
				else {
					buf[o++] = ' ';
				}
				break;
			case '\n':
				buf[o++] = ' ';
				break;
			default:
				buf[o++] = ch;
				break;
			}
		}
		return Strings.New(buf, 0, o);
	}

	/*
	 * Parses a number with optional case-insensitive suffix 'k', 'm', or 'g'
	 * indicating KiB, MiB, and GiB, respectively. The suffix may follow the
	 * number with optional separation by one or more blanks.
	 *
	 * @param value
	 *            {@link String} to parse; with leading and trailing whitespace
	 *            ignored
	 * @param positiveOnly
	 *            {@code true} to only accept positive numbers, {@code false} to
	 *            allow negative numbers, too
	 * @return the value parsed
	 * @throws NumberFormatException
	 *             if the {@code value} is not parseable, or beyond the range of
	 *             {@link Long}
	 * @throws StringIndexOutOfBoundsException
	 *             if the string is empty or contains only whitespace, or
	 *             contains only the letter 'k', 'm', or 'g'
	 * @since 6.0
	 */
	public static long ParseLongWithSuffix(string value, bool positiveOnly) {
		string n = value.Strip();
		if (n.IsEmpty()) {
			throw new System.IndexOutOfRangeException();
		}
		long mul = 1;
		switch (n[n.Length - 1]) {
		case 'g':
		case 'G':
			mul = GiB;
			break;
		case 'm':
		case 'M':
			mul = MiB;
			break;
		case 'k':
		case 'K':
			mul = KiB;
			break;
		default:
			break;
		}
		if (mul > 1) {
			n = n.SubstringTo(0, n.Length - 1).TrimAscii();
		}
		if (n.IsEmpty()) {
			throw new System.IndexOutOfRangeException();
		}
		long number;
		if (positiveOnly) {
			number = Long.ParseUnsignedLong(n);
			if (number < 0) {
				throw new NumberFormatException(MessageFormat.Format(JGitText.Get().valueExceedsRange, value, (typeof(long)).GetSimpleName()));
			}
		}
		else {
			number = Long.ParseLong(n);
		}
		if (mul == 1) {
			return number;
		}
		try {
			return JavaMath.MultiplyExact(mul, number);
		}
		catch (System.ArithmeticException e) {
			NumberFormatException nfe = new NumberFormatException(e.Message);
			nfe.InitCause(e);
			throw nfe;
		}
	}

	/*
	 * Parses a number with optional case-insensitive suffix 'k', 'm', or 'g'
	 * indicating KiB, MiB, and GiB, respectively. The suffix may follow the
	 * number with optional separation by blanks.
	 *
	 * @param value
	 *            {@link String} to parse; with leading and trailing whitespace
	 *            ignored
	 * @param positiveOnly
	 *            {@code true} to only accept positive numbers, {@code false} to
	 *            allow negative numbers, too
	 * @return the value parsed
	 * @throws NumberFormatException
	 *             if the {@code value} is not parseable or beyond the range of
	 *             {@link Integer}
	 * @throws StringIndexOutOfBoundsException
	 *             if the string is empty or contains only whitespace, or
	 *             contains only the letter 'k', 'm', or 'g'
	 * @since 6.0
	 */
	public static int ParseIntWithSuffix(string value, bool positiveOnly) {
		try {
			return JavaMath.ToIntExact(ParseLongWithSuffix(value, positiveOnly));
		}
		catch (System.ArithmeticException e) {
			NumberFormatException nfe = new NumberFormatException(MessageFormat.Format(JGitText.Get().valueExceedsRange, value, (typeof(int)).GetSimpleName()));
			nfe.InitCause(e);
			throw nfe;
		}
	}

	/*
	 * Formats an integral value as a decimal number with 'k', 'm', or 'g'
	 * suffix if it is an exact multiple of 1024, otherwise returns the value
	 * representation as a decimal number without suffix.
	 *
	 * @param value
	 *            Value to format
	 * @return the value's String representation
	 * @since 6.0
	 */
	public static string FormatWithSuffix(long value) {
		if (value >= GiB && (value % GiB) == 0) {
			return Strings.ValueOf(value / GiB) + 'g';
		}
		if (value >= MiB && (value % MiB) == 0) {
			return Strings.ValueOf(value / MiB) + 'm';
		}
		if (value >= KiB && (value % KiB) == 0) {
			return Strings.ValueOf(value / KiB) + 'k';
		}
		return Strings.ValueOf(value);
	}

	/*
	 * Compares Strings and returns the initial sequence of characters that is
	 * common to all of them.
	 *
	 * @param strings
	 *            Strings to consider
	 * @return common prefix of all Strings
	 * @since 6.8
	 */
	public static string CommonPrefix(params string[] strings) {
		if (strings == null || strings.Length == 0) {
			return EMPTY;
		}
		string first = strings[0];
		if (first == null) {
			return EMPTY;
		}
		if (strings.Length == 1) {
			return first;
		}
		for (int i = 0; i < first.Length; i++) {
			char currentChar = first[i];
			for (int j = 1; j < strings.Length; j++) {
				string str = strings[j];
				if (str == null) {
					return EMPTY;
				}
				if (str.Length == i || currentChar != str[i]) {
					return str.SubstringTo(0, i);
				}
			}
		}
		return first;
	}

	/*
	 * Escapes all ISO control characters in {@code text} by their Unicode
	 * string representation. TAB, CR, and LF are preserved.
	 *
	 * @param text
	 *            to escape
	 * @return the text with all ISO control characters except TAB, CR, and LF
	 *         replaced by their Unicode representation
	 * @since 7.5
	 */
	public static string EscapeControls(string text) {
		if (text == null) {
			return "";
			//$NON-NLS-1$
		}
		StringBuilder b = new StringBuilder();
		int l = text.Length;
		for (int i = 0; i < l; i++) {
			char ch = text[i];
			if (Character.IsISOControl(ch) && !(ch == '\t' || ch == '\r' || ch == '\n')) {
				b.Append(ch <= 0xF ? "\\u000" : "\\u00").Append(Integer.ToHexString(ch));
			}
			else {
				b.Append(ch);
			}
		}
		return b.ToString();
	}

	static StringUtils() {
		{
			LC = new char['Z' + 1];
			for (char c = unchecked((char)(0)); c < LC.Length; c++) {
				LC[c] = c;
			}
			for (char c = 'A'; c <= 'Z'; c++) {
				LC[c] = (char)('a' + (c - 'A'));
			}
		}
	}
}
