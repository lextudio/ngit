/*
 * Copyright (C) 2012 Christian Halstrick and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>
/// Parses strings with time and date specifications into <c>java.util.Date</c>.
///
/// When git needs to parse strings specified by the user this parser can be
/// used. One example is the parsing of the config parameter gc.pruneexpire. The
/// parser can handle only subset of what native gits approxidate parser
/// understands.
/// </summary>
/// <remarks>Deprecated. Use <see cref="GitTimeParser"/> instead.</remarks>
public class GitDateParser {
	/// <summary>
	/// The Date representing never. Though this is a concrete value, most
	/// callers are adviced to avoid depending on the actual value.
	/// </summary>
	[Sharpen.JavaName("NEVER")] public static readonly Date Never = new Date(Long.MAX_VALUE);

	internal sealed class ThreadLocal_1 : ThreadLocal<Map<Locale, Map<GitDateParser.ParseableSimpleDateFormat, SimpleDateFormat>>> {
		internal ThreadLocal_1() {
		}

		protected override Map<Locale, Map<GitDateParser.ParseableSimpleDateFormat, SimpleDateFormat>> InitialValue() {
			return new HashMap<Locale, Map<GitDateParser.ParseableSimpleDateFormat, SimpleDateFormat>>();
		}
	}

	// Since SimpleDateFormat instances are expensive to instantiate they should
	// be cached. Since they are also not threadsafe they are cached using
	// ThreadLocal.
	private static ThreadLocal<Map<Locale, Map<GitDateParser.ParseableSimpleDateFormat, SimpleDateFormat>>> formatCache = new ThreadLocal_1();

	// Gets an instance of a SimpleDateFormat for the specified locale. If there
	// is not already an appropriate instance in the (ThreadLocal) cache then
	// create one and put it into the cache.
	private static SimpleDateFormat GetDateFormat(GitDateParser.ParseableSimpleDateFormat f, Locale locale) {
		Map<Locale, Map<GitDateParser.ParseableSimpleDateFormat, SimpleDateFormat>> cache = formatCache.Get();
		Map<GitDateParser.ParseableSimpleDateFormat, SimpleDateFormat> map = cache.Get(locale);
		if (map == null) {
			map = new HashMap<GitDateParser.ParseableSimpleDateFormat, SimpleDateFormat>();
			cache.Put(locale, map);
			return GetNewSimpleDateFormat(f, locale, map);
		}
		SimpleDateFormat dateFormat = map.Get(f);
		if (dateFormat != null) {
			return dateFormat;
		}
		SimpleDateFormat df = GetNewSimpleDateFormat(f, locale, map);
		return df;
	}

	private static SimpleDateFormat GetNewSimpleDateFormat(GitDateParser.ParseableSimpleDateFormat f, Locale locale, Map<GitDateParser.ParseableSimpleDateFormat, SimpleDateFormat> map) {
		SimpleDateFormat df = SystemReader.GetInstance().GetSimpleDateFormat(f.formatStr, locale);
		map.Put(f, df);
		return df;
	}

	// An enum of all those formats which this parser can parse with the help of
	// a SimpleDateFormat. There are other formats (e.g. the relative formats
	// like "yesterday" or "1 week ago") which this parser can parse but which
	// are not listed here because they are parsed without the help of a
	// SimpleDateFormat.
	internal class ParseableSimpleDateFormat : Sharpen.Enum {
		[Sharpen.JavaName("ISO")] public static readonly ParseableSimpleDateFormat Iso = (ParseableSimpleDateFormat)new ParseableSimpleDateFormat("yyyy-MM-dd HH:mm:ss Z").Init("ISO", 0);

		// //$NON-NLS-1$
		[Sharpen.JavaName("RFC")] public static readonly ParseableSimpleDateFormat Rfc = (ParseableSimpleDateFormat)new ParseableSimpleDateFormat("EEE, dd MMM yyyy HH:mm:ss Z").Init("RFC", 1);

		// //$NON-NLS-1$
		[Sharpen.JavaName("SHORT")] public static readonly ParseableSimpleDateFormat Short = (ParseableSimpleDateFormat)new ParseableSimpleDateFormat("yyyy-MM-dd").Init("SHORT", 2);

		// //$NON-NLS-1$
		[Sharpen.JavaName("SHORT_WITH_DOTS_REVERSE")] public static readonly ParseableSimpleDateFormat ShortWithDotsReverse = (ParseableSimpleDateFormat)new ParseableSimpleDateFormat("dd.MM.yyyy").Init("SHORT_WITH_DOTS_REVERSE", 3);

		// //$NON-NLS-1$
		[Sharpen.JavaName("SHORT_WITH_DOTS")] public static readonly ParseableSimpleDateFormat ShortWithDots = (ParseableSimpleDateFormat)new ParseableSimpleDateFormat("yyyy.MM.dd").Init("SHORT_WITH_DOTS", 4);

		// //$NON-NLS-1$
		[Sharpen.JavaName("SHORT_WITH_SLASH")] public static readonly ParseableSimpleDateFormat ShortWithSlash = (ParseableSimpleDateFormat)new ParseableSimpleDateFormat("MM/dd/yyyy").Init("SHORT_WITH_SLASH", 5);

		// //$NON-NLS-1$
		[Sharpen.JavaName("DEFAULT")] public static readonly ParseableSimpleDateFormat Default = (ParseableSimpleDateFormat)new ParseableSimpleDateFormat("EEE MMM dd HH:mm:ss yyyy Z").Init("DEFAULT", 6);

		// //$NON-NLS-1$
		[Sharpen.JavaName("LOCAL")] public static readonly ParseableSimpleDateFormat Local = (ParseableSimpleDateFormat)new ParseableSimpleDateFormat("EEE MMM dd HH:mm:ss yyyy").Init("LOCAL", 7);

		private static readonly ParseableSimpleDateFormat[] values_ = { Iso, Rfc, Short, ShortWithDotsReverse, ShortWithDots, ShortWithSlash, Default, Local };

		public static ParseableSimpleDateFormat[] Values() {
			return (ParseableSimpleDateFormat[])values_.Clone();
		}

		public static ParseableSimpleDateFormat ValueOf(string name) {
			return (ParseableSimpleDateFormat)Sharpen.Enum.ValueOf(typeof(ParseableSimpleDateFormat), name);
		}

		//$NON-NLS-1$
		internal readonly string formatStr;

		internal ParseableSimpleDateFormat(string formatStr) {
			this.formatStr = formatStr;
		}
	}

	/// <summary>
	/// Parses a string into a <c>java.util.Date</c> using the default locale.
	/// Since this parser also supports relative formats (e.g. "yesterday") the
	/// caller can specify the reference date. These types of strings can be
	/// parsed:
	/// </summary>
	/// <param name="dateStr">the string to be parsed</param>
	/// <param name="now">
	/// the base date which is used for the calculation of relative
	///            formats. E.g. if baseDate is "25.8.2012" then parsing of the
	///            string "1 week ago" would result in a date corresponding to
	///            "18.8.2012". This is used when a JGit command calls this
	///            parser often but wants a consistent starting point for
	///            calls.
	///            If set to <c>null</c> then the current time will be used
	///            instead.
	/// </param>
	/// <returns>the parsed <c>java.util.Date</c></returns>
	/// <remarks>
	/// <list type="bullet">
	/// <item><description>"never"</description></item>
	/// <item><description>"now"</description></item>
	/// <item><description>"yesterday"</description></item>
	/// <item><description>"(x) years|months|weeks|days|hours|minutes|seconds ago"
	/// Multiple specs can be combined like in "2 weeks 3 days ago". Instead of '
	/// ' one can use '.' to separate the words</description></item>
	/// <item><description>"yyyy-MM-dd HH:mm:ss Z" (ISO)</description></item>
	/// <item><description>"EEE, dd MMM yyyy HH:mm:ss Z" (RFC)</description></item>
	/// <item><description>"yyyy-MM-dd"</description></item>
	/// <item><description>"yyyy.MM.dd"</description></item>
	/// <item><description>"MM/dd/yyyy",</description></item>
	/// <item><description>"dd.MM.yyyy"</description></item>
	/// <item><description>"EEE MMM dd HH:mm:ss yyyy Z" (DEFAULT)</description></item>
	/// <item><description>"EEE MMM dd HH:mm:ss yyyy" (LOCAL)</description></item>
	/// </list><para>Throws <c>java.text.ParseException</c> if the given dateStr was not recognized</para>
	/// </remarks>
	public static Date Parse(string dateStr, Calendar now) {
		return Parse(dateStr, now, Locale.GetDefault());
	}

	/// <summary>
	/// Parses a string into a <c>java.util.Date</c> using the given locale.
	/// Since this parser also supports relative formats (e.g. "yesterday") the
	/// caller can specify the reference date. These types of strings can be
	/// parsed:
	/// </summary>
	/// <param name="dateStr">the string to be parsed</param>
	/// <param name="now">
	/// the base date which is used for the calculation of relative
	///            formats. E.g. if baseDate is "25.8.2012" then parsing of the
	///            string "1 week ago" would result in a date corresponding to
	///            "18.8.2012". This is used when a JGit command calls this
	///            parser often but wants a consistent starting point for
	///            calls.
	///            If set to <c>null</c> then the current time will be used
	///            instead.
	/// </param>
	/// <param name="locale">locale to be used to parse the date string</param>
	/// <returns>the parsed <c>java.util.Date</c></returns>
	/// <remarks>
	/// <list type="bullet">
	/// <item><description>"never"</description></item>
	/// <item><description>"now"</description></item>
	/// <item><description>"yesterday"</description></item>
	/// <item><description>"(x) years|months|weeks|days|hours|minutes|seconds ago"
	/// Multiple specs can be combined like in "2 weeks 3 days ago". Instead of '
	/// ' one can use '.' to separate the words</description></item>
	/// <item><description>"yyyy-MM-dd HH:mm:ss Z" (ISO)</description></item>
	/// <item><description>"EEE, dd MMM yyyy HH:mm:ss Z" (RFC)</description></item>
	/// <item><description>"yyyy-MM-dd"</description></item>
	/// <item><description>"yyyy.MM.dd"</description></item>
	/// <item><description>"MM/dd/yyyy",</description></item>
	/// <item><description>"dd.MM.yyyy"</description></item>
	/// <item><description>"EEE MMM dd HH:mm:ss yyyy Z" (DEFAULT)</description></item>
	/// <item><description>"EEE MMM dd HH:mm:ss yyyy" (LOCAL)</description></item>
	/// </list><para>Throws <c>java.text.ParseException</c> if the given dateStr was not recognized</para>
	/// </remarks>
	public static Date Parse(string dateStr, Calendar now, Locale locale) {
		dateStr = dateStr.TrimAscii();
		Date ret;
		if ("never".EqualsIgnoreCase(dateStr)) {
			return Never;
		}
		ret = Parse_relative(dateStr, now);
		if (ret != null) {
			return ret;
		}
		foreach (GitDateParser.ParseableSimpleDateFormat f in GitDateParser.ParseableSimpleDateFormat.Values()) {
			try {
				return Parse_simple(dateStr, f, locale);
			}
			catch (ParseException e) {
				// simply proceed with the next parser
			}
		}
		GitDateParser.ParseableSimpleDateFormat[] values = GitDateParser.ParseableSimpleDateFormat.Values();
		StringBuilder allFormats = (new StringBuilder("\"")).Append(values[0].formatStr);
		for (int i = 1; i < values.Length; i++) {
			allFormats.Append("\", \"").Append(values[i].formatStr);
		}
		//$NON-NLS-1$
		allFormats.Append("\"");
		//$NON-NLS-1$
		throw new ParseException(MessageFormat.Format(JGitText.Get().cannotParseDate, dateStr, allFormats.ToString()), 0);
	}

	// tries to parse a string with the formats supported by SimpleDateFormat
	private static Date Parse_simple(string dateStr, GitDateParser.ParseableSimpleDateFormat f, Locale locale) {
		SimpleDateFormat dateFormat = GetDateFormat(f, locale);
		dateFormat.SetLenient(false);
		return dateFormat.Parse(dateStr);
	}

	// tries to parse a string with a relative time specification
	private static Date Parse_relative(string dateStr, Calendar now) {
		Calendar cal;
		SystemReader sysRead = SystemReader.GetInstance();
		// check for the static words "yesterday" or "now"
		if ("now".Equals(dateStr)) {
			return ((now == null) ? new Date(sysRead.CurrentTime) : now.GetTime());
		}
		if (now == null) {
			cal = new GregorianCalendar(sysRead.TimeZone, sysRead.Locale);
			cal.SetTimeInMillis(sysRead.CurrentTime);
		}
		else {
			cal = (Calendar)now.Clone();
		}
		if ("yesterday".Equals(dateStr)) {
			cal.Add(Calendar.DATE, -1);
			cal.Set(Calendar.HOUR_OF_DAY, 0);
			cal.Set(Calendar.MINUTE, 0);
			cal.Set(Calendar.SECOND, 0);
			cal.Set(Calendar.MILLISECOND, 0);
			cal.Set(Calendar.MILLISECOND, 0);
			return cal.GetTime();
		}
		// parse constructs like "3 days ago", "5.week.2.day.ago"
		string[] parts = dateStr.SplitRegex("\\.| ");
		int partsLength = parts.Length;
		// check we have an odd number of parts (at least 3) and that the last
		// part is "ago"
		if (partsLength < 3 || (partsLength & 1) == 0 || !"ago".Equals(parts[parts.Length - 1])) {
			return null;
		}
		int number;
		for (int i = 0; i < parts.Length - 2; i += 2) {
			try {
				number = Integer.ParseInt(parts[i]);
			}
			catch (NumberFormatException e) {
				return null;
			}
			if (parts[i + 1] == null) {
				return null;
			}
			switch (parts[i + 1]) {
			case "year":
			case "years":
				cal.Add(Calendar.YEAR, -number);
				break;
			case "month":
			case "months":
				cal.Add(Calendar.MONTH, -number);
				break;
			case "week":
			case "weeks":
				cal.Add(Calendar.WEEK_OF_YEAR, -number);
				break;
			case "day":
			case "days":
				cal.Add(Calendar.DATE, -number);
				break;
			case "hour":
			case "hours":
				cal.Add(Calendar.HOUR_OF_DAY, -number);
				break;
			case "minute":
			case "minutes":
				cal.Add(Calendar.MINUTE, -number);
				break;
			case "second":
			case "seconds":
				cal.Add(Calendar.SECOND, -number);
				break;
			default:
				return null;
			}
		}
		return cal.GetTime();
	}
}
