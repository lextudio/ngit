/*
 * Copyright (C) 2024 Christian Halstrick and others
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
/// Parses strings with time and date specifications into
/// <c>java.time.Instant</c>.
///
/// When git needs to parse strings specified by the user this parser can be
/// used. One example is the parsing of the config parameter gc.pruneexpire. The
/// parser can handle only subset of what native gits approxidate parser
/// understands.
/// </summary>
public class GitTimeParser {
	private static readonly Map<GitTimeParser.ParseableSimpleDateFormat, DateTimeFormatter> formatCache = new EnumMap<GitTimeParser.ParseableSimpleDateFormat, DateTimeFormatter>(typeof(GitTimeParser.ParseableSimpleDateFormat));

	// An enum of all those formats which this parser can parse with the help of
	// a DateTimeFormatter. There are other formats (e.g. the relative formats
	// like "yesterday" or "1 week ago") which this parser can parse but which
	// are not listed here because they are parsed without the help of a
	// DateTimeFormatter.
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

	private GitTimeParser() {
		// This class is not supposed to be instantiated
	}

	/// <summary>
	/// Parses a string into a <c>java.time.LocalDateTime</c> using the default
	/// locale. Since this parser also supports relative formats (e.g.
	/// "yesterday") the caller can specify the reference date. These types of
	/// strings can be parsed:
	/// </summary>
	/// <param name="dateStr">the string to be parsed</param>
	/// <returns>the parsed <c>java.time.LocalDateTime</c></returns>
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
	public static LocalDateTime Parse(string dateStr) {
		return Parse(dateStr, SystemReader.GetInstance().CivilNow());
	}

	/// <summary>
	/// Parses a string into a <c>java.time.Instant</c> using the default
	/// locale. Since this parser also supports relative formats (e.g.
	/// "yesterday") the caller can specify the reference date. These types of
	/// strings can be parsed:
	/// </summary>
	/// <param name="dateStr">the string to be parsed</param>
	/// <returns>the parsed <c>java.time.Instant</c></returns>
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
	public static Instant ParseInstant(string dateStr) {
		return ((ChronoZonedDateTime<LocalDate>)Parse(dateStr).AtZone(SystemReader.GetInstance().TimeZoneId)).ToInstant();
	}

	// Only tests seem to use this method
	internal static LocalDateTime Parse(string dateStr, LocalDateTime now) {
		dateStr = dateStr.TrimAscii();
		if (dateStr.EqualsIgnoreCase("never")) {
			//$NON-NLS-1$
			return LocalDateTime.MAX;
		}
		LocalDateTime ret = ParseRelative(dateStr, now);
		if (ret != null) {
			return ret;
		}
		foreach (GitTimeParser.ParseableSimpleDateFormat f in GitTimeParser.ParseableSimpleDateFormat.Values()) {
			try {
				return ParseSimple(dateStr, f);
			}
			catch (DateTimeParseException e) {
				// simply proceed with the next parser
			}
		}
		GitTimeParser.ParseableSimpleDateFormat[] values = GitTimeParser.ParseableSimpleDateFormat.Values();
		StringBuilder allFormats = (new StringBuilder("\"")).Append(values[0].formatStr);
		for (int i = 1; i < values.Length; i++) {
			allFormats.Append("\", \"").Append(values[i].formatStr);
			//$NON-NLS-1$
		}
		allFormats.Append("\"");
		//$NON-NLS-1$
		throw new ParseException(MessageFormat.Format(JGitText.Get().cannotParseDate, dateStr, allFormats.ToString()), 0);
	}

	// tries to parse a string with the formats supported by DateTimeFormatter
	private static LocalDateTime ParseSimple(string dateStr, GitTimeParser.ParseableSimpleDateFormat f) {
		DateTimeFormatter dateFormat = formatCache.ComputeIfAbsent(f, new FunctionLambda<GitTimeParser.ParseableSimpleDateFormat, DateTimeFormatter>((format) => DateTimeFormatter.OfPattern(f.formatStr).WithLocale(SystemReader.GetInstance().Locale)));
		TemporalAccessor parsed = dateFormat.Parse(Strings.Chars(dateStr));
		return parsed.IsSupported(ChronoField.HOUR_OF_DAY) ? LocalDateTime.From(parsed) : LocalDate.From(parsed).AtStartOfDay();
	}

	// tries to parse a string with a relative time specification
	private static LocalDateTime ParseRelative(string dateStr, LocalDateTime now) {
		// check for the static words "yesterday" or "now"
		if (dateStr.Equals("now")) {
			return now;
		}
		if (dateStr.Equals("yesterday")) {
			return now.MinusDays(1);
		}
		// parse constructs like "3 days ago", "5.week.2.day.ago"
		string[] parts = dateStr.SplitRegex("\\.| ", -1);
		int partsLength = parts.Length;
		// check we have an odd number of parts (at least 3) and that the last
		// part is "ago"
		if (partsLength < 3 || (partsLength & 1) == 0 || !parts[parts.Length - 1].Equals("ago")) {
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
				now = now.MinusYears(number);
				break;
			case "month":
			case "months":
				now = now.MinusMonths(number);
				break;
			case "week":
			case "weeks":
				now = now.MinusWeeks(number);
				break;
			case "day":
			case "days":
				now = now.MinusDays(number);
				break;
			case "hour":
			case "hours":
				now = now.MinusHours(number);
				break;
			case "minute":
			case "minutes":
				now = now.MinusMinutes(number);
				break;
			case "second":
			case "seconds":
				now = now.MinusSeconds(number);
				break;
			default:
				return null;
			}
		}
		return now;
	}
}
