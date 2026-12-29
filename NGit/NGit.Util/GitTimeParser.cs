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

/*
 * Parses strings with time and date specifications into
 * {@link java.time.Instant}.
 *
 * When git needs to parse strings specified by the user this parser can be
 * used. One example is the parsing of the config parameter gc.pruneexpire. The
 * parser can handle only subset of what native gits approxidate parser
 * understands.
 *
 * @since 7.1
 */
public class GitTimeParser {
	private static readonly Map<GitTimeParser.ParseableSimpleDateFormat, DateTimeFormatter> formatCache = new EnumMap<GitTimeParser.ParseableSimpleDateFormat, DateTimeFormatter>(typeof(GitTimeParser.ParseableSimpleDateFormat));

	// An enum of all those formats which this parser can parse with the help of
	// a DateTimeFormatter. There are other formats (e.g. the relative formats
	// like "yesterday" or "1 week ago") which this parser can parse but which
	// are not listed here because they are parsed without the help of a
	// DateTimeFormatter.
	internal class ParseableSimpleDateFormat : Sharpen.Enum {
		public static readonly ParseableSimpleDateFormat ISO = (ParseableSimpleDateFormat)new ParseableSimpleDateFormat("yyyy-MM-dd HH:mm:ss Z").Init("ISO", 0);

		// //$NON-NLS-1$
		public static readonly ParseableSimpleDateFormat RFC = (ParseableSimpleDateFormat)new ParseableSimpleDateFormat("EEE, dd MMM yyyy HH:mm:ss Z").Init("RFC", 1);

		// //$NON-NLS-1$
		public static readonly ParseableSimpleDateFormat SHORT = (ParseableSimpleDateFormat)new ParseableSimpleDateFormat("yyyy-MM-dd").Init("SHORT", 2);

		// //$NON-NLS-1$
		public static readonly ParseableSimpleDateFormat SHORT_WITH_DOTS_REVERSE = (ParseableSimpleDateFormat)new ParseableSimpleDateFormat("dd.MM.yyyy").Init("SHORT_WITH_DOTS_REVERSE", 3);

		// //$NON-NLS-1$
		public static readonly ParseableSimpleDateFormat SHORT_WITH_DOTS = (ParseableSimpleDateFormat)new ParseableSimpleDateFormat("yyyy.MM.dd").Init("SHORT_WITH_DOTS", 4);

		// //$NON-NLS-1$
		public static readonly ParseableSimpleDateFormat SHORT_WITH_SLASH = (ParseableSimpleDateFormat)new ParseableSimpleDateFormat("MM/dd/yyyy").Init("SHORT_WITH_SLASH", 5);

		// //$NON-NLS-1$
		public static readonly ParseableSimpleDateFormat DEFAULT = (ParseableSimpleDateFormat)new ParseableSimpleDateFormat("EEE MMM dd HH:mm:ss yyyy Z").Init("DEFAULT", 6);

		// //$NON-NLS-1$
		public static readonly ParseableSimpleDateFormat LOCAL = (ParseableSimpleDateFormat)new ParseableSimpleDateFormat("EEE MMM dd HH:mm:ss yyyy").Init("LOCAL", 7);

		private static readonly ParseableSimpleDateFormat[] values_ = { ISO, RFC, SHORT, SHORT_WITH_DOTS_REVERSE, SHORT_WITH_DOTS, SHORT_WITH_SLASH, DEFAULT, LOCAL };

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

	/*
	 * Parses a string into a {@link java.time.LocalDateTime} using the default
	 * locale. Since this parser also supports relative formats (e.g.
	 * "yesterday") the caller can specify the reference date. These types of
	 * strings can be parsed:
	 * <ul>
	 * <li>"never"</li>
	 * <li>"now"</li>
	 * <li>"yesterday"</li>
	 * <li>"(x) years|months|weeks|days|hours|minutes|seconds ago"<br>
	 * Multiple specs can be combined like in "2 weeks 3 days ago". Instead of '
	 * ' one can use '.' to separate the words</li>
	 * <li>"yyyy-MM-dd HH:mm:ss Z" (ISO)</li>
	 * <li>"EEE, dd MMM yyyy HH:mm:ss Z" (RFC)</li>
	 * <li>"yyyy-MM-dd"</li>
	 * <li>"yyyy.MM.dd"</li>
	 * <li>"MM/dd/yyyy",</li>
	 * <li>"dd.MM.yyyy"</li>
	 * <li>"EEE MMM dd HH:mm:ss yyyy Z" (DEFAULT)</li>
	 * <li>"EEE MMM dd HH:mm:ss yyyy" (LOCAL)</li>
	 * </ul>
	 *
	 * @param dateStr
	 *            the string to be parsed
	 * @return the parsed {@link java.time.LocalDateTime}
	 * @throws java.text.ParseException
	 *             if the given dateStr was not recognized
	 */
	public static LocalDateTime Parse(string dateStr) {
		return Parse(dateStr, SystemReader.GetInstance().CivilNow());
	}

	/*
	 * Parses a string into a {@link java.time.Instant} using the default
	 * locale. Since this parser also supports relative formats (e.g.
	 * "yesterday") the caller can specify the reference date. These types of
	 * strings can be parsed:
	 * <ul>
	 * <li>"never"</li>
	 * <li>"now"</li>
	 * <li>"yesterday"</li>
	 * <li>"(x) years|months|weeks|days|hours|minutes|seconds ago"<br>
	 * Multiple specs can be combined like in "2 weeks 3 days ago". Instead of '
	 * ' one can use '.' to separate the words</li>
	 * <li>"yyyy-MM-dd HH:mm:ss Z" (ISO)</li>
	 * <li>"EEE, dd MMM yyyy HH:mm:ss Z" (RFC)</li>
	 * <li>"yyyy-MM-dd"</li>
	 * <li>"yyyy.MM.dd"</li>
	 * <li>"MM/dd/yyyy",</li>
	 * <li>"dd.MM.yyyy"</li>
	 * <li>"EEE MMM dd HH:mm:ss yyyy Z" (DEFAULT)</li>
	 * <li>"EEE MMM dd HH:mm:ss yyyy" (LOCAL)</li>
	 * </ul>
	 *
	 * @param dateStr
	 *            the string to be parsed
	 * @return the parsed {@link java.time.Instant}
	 * @throws java.text.ParseException
	 *             if the given dateStr was not recognized
	 * @since 7.2
	 */
	public static Instant ParseInstant(string dateStr) {
		return ((ChronoZonedDateTime<LocalDate>)Parse(dateStr).AtZone(SystemReader.GetInstance().GetTimeZoneId())).ToInstant();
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
		DateTimeFormatter dateFormat = formatCache.ComputeIfAbsent(f, new FunctionLambda<GitTimeParser.ParseableSimpleDateFormat, DateTimeFormatter>((format) => DateTimeFormatter.OfPattern(f.formatStr).WithLocale(SystemReader.GetInstance().GetLocale())));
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
