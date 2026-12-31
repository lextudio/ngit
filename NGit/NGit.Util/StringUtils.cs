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

/// <summary>Miscellaneous string comparison utility methods.</summary>
public sealed class StringUtils {
	[Sharpen.JavaName("EMPTY")] private const string Empty = "";

	//$NON-NLS-1$
	private const long KiB = 1024;

	private const long MiB = 1024 * KiB;

	private const long GiB = 1024 * MiB;

	[Sharpen.JavaName("LC")] private static readonly char[] Lc;

	private StringUtils() {
		// Do not create instances
	}

	/// <summary>Convert the input to lowercase.</summary>
	/// <param name="c">the input character.</param>
	/// <returns>lowercase version of the input.</returns>
	/// <remarks>
	/// This method does not honor the JVM locale, but instead always behaves as
	/// though it is in the US-ASCII locale. Only characters in the range 'A'
	/// through 'Z' are converted. All other characters are left as-is, even if
	/// they otherwise would have a lowercase character equivalent.
	/// </remarks>
	public static char ToLowerCase(char c) {
		return c <= 'Z' ? Lc[c] : c;
	}

	/// <summary>Convert the input string to lower case, according to the "C" locale.</summary>
	/// <param name="in">the input string. Must not be null.</param>
	/// <returns>
	/// a copy of the input string, after converting characters in the
	///         range 'A'..'Z' to 'a'..'z'.
	/// </returns>
	/// <remarks>
	/// This method does not honor the JVM locale, but instead always behaves as
	/// though it is in the US-ASCII locale. Only characters in the range 'A'
	/// through 'Z' are converted, all other characters are left as-is, even if
	/// they otherwise would have a lowercase character equivalent.
	/// </remarks>
	public static string ToLowerCase(string @in) {
		StringBuilder r = new StringBuilder(@in.Length);
		for (int i = 0; i < @in.Length; i++) {
			r.Append(ToLowerCase(@in[i]));
		}
		return r.ToString();
	}

	/// <summary>Borrowed from commons-lang <c>StringUtils.capitalize()</c> method.</summary>
	/// <param name="str">the String to capitalize, may be null</param>
	/// <returns>the capitalized String, <c>null</c> if null String input</returns>
	/// <remarks>
	/// <para>
	/// Capitalizes a String changing the first letter to title case as per
	/// <c>java.lang.Character.toTitleCase(char)</c>. No other letters are
	/// changed.
	/// </para>
	/// <para>
	/// A <c>null</c> input String returns <c>null</c>.
	/// </para>
	/// </remarks>
	public static string Capitalize(string str) {
		int strLen;
		if (str == null || (strLen = str.Length) == 0) {
			return str;
		}
		return (new StringBuilder(strLen)).Append(Character.ToTitleCase(str[0])).Append(str.Substring(1)).ToString();
	}

	/// <summary>Test if two strings are equal, ignoring case.</summary>
	/// <param name="a">first string to compare.</param>
	/// <param name="b">second string to compare.</param>
	/// <returns>true if a equals b</returns>
	/// <remarks>
	/// This method does not honor the JVM locale, but instead always behaves as
	/// though it is in the US-ASCII locale.
	/// </remarks>
	public static bool EqualsIgnoreCase(string a, string b) {
		if (IReferences.IsSameObject<string>(a, b)) {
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

	/// <summary>Compare two strings, ignoring case.</summary>
	/// <param name="a">first string to compare.</param>
	/// <param name="b">second string to compare.</param>
	/// <returns>an int.</returns>
	/// <remarks>
	/// This method does not honor the JVM locale, but instead always behaves as
	/// though it is in the US-ASCII locale.
	/// </remarks>
	public static int CompareIgnoreCase(string a, string b) {
		for (int i = 0; i < a.Length && i < b.Length; i++) {
			int d = ToLowerCase(a[i]) - ToLowerCase(b[i]);
			if (d != 0) {
				return d;
			}
		}
		return a.Length - b.Length;
	}

	/// <summary>Compare two strings, honoring case.</summary>
	/// <param name="a">first string to compare.</param>
	/// <param name="b">second string to compare.</param>
	/// <returns>an int.</returns>
	/// <remarks>
	/// This method does not honor the JVM locale, but instead always behaves as
	/// though it is in the US-ASCII locale.
	/// </remarks>
	public static int CompareWithCase(string a, string b) {
		for (int i = 0; i < a.Length && i < b.Length; i++) {
			int d = a[i] - b[i];
			if (d != 0) {
				return d;
			}
		}
		return a.Length - b.Length;
	}

	/// <summary>
	/// Parse a string as a standard Git boolean value. See
	/// <see cref="StringUtils.ToBooleanOrNull"/>.
	/// </summary>
	/// <param name="stringValue">the string to parse.</param>
	/// <returns>the boolean interpretation of <c>stringValue</c>.</returns>
	/// <exception cref="System.ArgumentException">
	/// if <c>stringValue</c> is not recognized as one of the standard
	///             boolean names.
	/// </exception>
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

	/// <summary>Parse a string as a standard Git boolean value.</summary>
	/// <param name="stringValue">the string to parse.</param>
	/// <returns>
	/// the boolean interpretation of <c>value</c> or null in case the
	///         string does not represent a boolean value
	/// </returns>
	/// <remarks>
	/// <para>
	/// The terms <c>yes</c>, <c>true</c>, <c>1</c>, <c>on</c> can all be
	/// used to mean <c>true</c>.
	/// </para><para>
	/// The terms <c>no</c>, <c>false</c>, <c>0</c>, <c>off</c> can all be
	/// used to mean <c>false</c>.
	/// </para><para>
	/// Comparisons ignore case, via <see cref="StringUtils.EqualsIgnoreCase"/>.</para>
	/// </remarks>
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

	/// <summary>Join a collection of Strings together using the specified separator.</summary>
	/// <param name="parts">Strings to join</param>
	/// <param name="separator">used to join</param>
	/// <returns>a String with all the joined parts</returns>
	public static string Join(Collection<string> parts, string separator) {
		return Join(parts, separator, separator);
	}

	/// <summary>
	/// Join a collection of Strings together using the specified separator and a
	/// lastSeparator which is used for joining the second last and the last
	/// part.
	/// </summary>
	/// <param name="parts">Strings to join</param>
	/// <param name="separator">separator used to join all but the two last elements</param>
	/// <param name="lastSeparator">separator to use for joining the last two elements</param>
	/// <returns>a String with all the joined parts</returns>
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

	/// <summary>Remove the specified character from beginning and end of a string</summary>
	/// <param name="str">input string</param>
	/// <param name="c">character to remove</param>
	/// <returns>the input string with c</returns>
	/// <remarks>If the character repeats, all copies</remarks>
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
			return Empty;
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

	/// <summary>
	/// Appends <see cref="Constants.DotGitExt"/> unless the given name already ends
	/// with that suffix.
	/// </summary>
	/// <param name="name">to complete</param>
	/// <returns>the name ending with <see cref="Constants.DotGitExt"/></returns>
	public static string NameWithDotGit(string name) {
		if (name.EndsWithOrdinal(Constants.DotGitExt)) {
			return name;
		}
		return name + Constants.DotGitExt;
	}

	/// <summary>Test if a string is empty or null.</summary>
	/// <param name="stringValue">the string to check</param>
	/// <returns><c>true</c> if the string is <c>null</c> or empty</returns>
	public static bool IsEmptyOrNull(string stringValue) {
		return stringValue == null || stringValue.Length == 0;
	}

	/// <summary>Replace CRLF, CR or LF with a single space.</summary>
	/// <param name="in">A string with line breaks</param>
	/// <returns>in without line breaks</returns>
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

	/// <summary>
	/// Parses a number with optional case-insensitive suffix 'k', 'm', or 'g'
	/// indicating KiB, MiB, and GiB, respectively. The suffix may follow the
	/// number with optional separation by one or more blanks.
	/// </summary>
	/// <param name="value">
	/// <c>String</c> to parse; with leading and trailing whitespace
	///            ignored
	/// </param>
	/// <param name="positiveOnly">
	/// <c>true</c> to only accept positive numbers, <c>false</c> to
	///            allow negative numbers, too
	/// </param>
	/// <returns>the value parsed</returns>
	/// <remarks>
	/// <para>Throws <c>NumberFormatException</c> if the <c>value</c> is not parseable, or beyond the range of
	///             <c>Long</c></para><para>Throws <c>StringIndexOutOfBoundsException</c> if the string is empty or contains only whitespace, or
	///             contains only the letter 'k', 'm', or 'g'</para>
	/// </remarks>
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

	/// <summary>
	/// Parses a number with optional case-insensitive suffix 'k', 'm', or 'g'
	/// indicating KiB, MiB, and GiB, respectively. The suffix may follow the
	/// number with optional separation by blanks.
	/// </summary>
	/// <param name="value">
	/// <c>String</c> to parse; with leading and trailing whitespace
	///            ignored
	/// </param>
	/// <param name="positiveOnly">
	/// <c>true</c> to only accept positive numbers, <c>false</c> to
	///            allow negative numbers, too
	/// </param>
	/// <returns>the value parsed</returns>
	/// <remarks>
	/// <para>Throws <c>NumberFormatException</c> if the <c>value</c> is not parseable or beyond the range of
	///             <c>Integer</c></para><para>Throws <c>StringIndexOutOfBoundsException</c> if the string is empty or contains only whitespace, or
	///             contains only the letter 'k', 'm', or 'g'</para>
	/// </remarks>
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

	/// <summary>
	/// Formats an integral value as a decimal number with 'k', 'm', or 'g'
	/// suffix if it is an exact multiple of 1024, otherwise returns the value
	/// representation as a decimal number without suffix.
	/// </summary>
	/// <param name="value">Value to format</param>
	/// <returns>the value's String representation</returns>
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

	/// <summary>
	/// Compares Strings and returns the initial sequence of characters that is
	/// common to all of them.
	/// </summary>
	/// <param name="strings">Strings to consider</param>
	/// <returns>common prefix of all Strings</returns>
	public static string CommonPrefix(params string[] strings) {
		if (strings == null || strings.Length == 0) {
			return Empty;
		}
		string first = strings[0];
		if (first == null) {
			return Empty;
		}
		if (strings.Length == 1) {
			return first;
		}
		for (int i = 0; i < first.Length; i++) {
			char currentChar = first[i];
			for (int j = 1; j < strings.Length; j++) {
				string str = strings[j];
				if (str == null) {
					return Empty;
				}
				if (str.Length == i || currentChar != str[i]) {
					return str.SubstringTo(0, i);
				}
			}
		}
		return first;
	}

	/// <summary>
	/// Escapes all ISO control characters in <c>text</c> by their Unicode
	/// string representation. TAB, CR, and LF are preserved.
	/// </summary>
	/// <param name="text">to escape</param>
	/// <returns>
	/// the text with all ISO control characters except TAB, CR, and LF
	///         replaced by their Unicode representation
	/// </returns>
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
			Lc = new char['Z' + 1];
			for (char c = unchecked((char)(0)); c < Lc.Length; c++) {
				Lc[c] = c;
			}
			for (char c = 'A'; c <= 'Z'; c++) {
				Lc[c] = (char)('a' + (c - 'A'));
			}
		}
	}
}
