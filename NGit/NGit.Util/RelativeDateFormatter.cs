/*
 * Copyright (C) 2011, Matthias Sohn <matthias.sohn@sap.com> and others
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
/// Formatter to format timestamps relative to the current time using time units
/// in the format defined by <c>git log --relative-date</c>.
/// </summary>
public class RelativeDateFormatter {
	[Sharpen.JavaName("SECOND_IN_MILLIS")] internal const long SecondInMillis = 1000;

	[Sharpen.JavaName("MINUTE_IN_MILLIS")] internal const long MinuteInMillis = 60 * SecondInMillis;

	[Sharpen.JavaName("HOUR_IN_MILLIS")] internal const long HourInMillis = 60 * MinuteInMillis;

	[Sharpen.JavaName("DAY_IN_MILLIS")] internal const long DayInMillis = 24 * HourInMillis;

	[Sharpen.JavaName("WEEK_IN_MILLIS")] internal const long WeekInMillis = 7 * DayInMillis;

	[Sharpen.JavaName("MONTH_IN_MILLIS")] internal const long MonthInMillis = 30 * DayInMillis;

	[Sharpen.JavaName("YEAR_IN_MILLIS")] internal const long YearInMillis = 365 * DayInMillis;

	/// <summary>
	/// Get age of given <c>java.util.Date</c> compared to now formatted in the
	/// same relative format as returned by <c>git log --relative-date</c>
	/// </summary>
	/// <param name="when"><c>java.util.Date</c> to format</param>
	/// <returns>
	/// age of given <c>java.util.Date</c> compared to now formatted in
	///         the same relative format as returned by
	///         <c>git log --relative-date</c>
	/// </returns>
	/// <remarks>Deprecated. Use <see cref="RelativeDateFormatter.Format"/> instead.</remarks>
	public static string Format(Date when) {
		return Format(when.ToInstant());
	}

	/// <summary>
	/// Get age of given <c>java.time.Instant</c> compared to now formatted in the
	/// same relative format as returned by <c>git log --relative-date</c>
	/// </summary>
	/// <param name="when">an instant to format</param>
	/// <returns>
	/// age of given instant compared to now formatted in
	///         the same relative format as returned by
	///         <c>git log --relative-date</c>
	/// </returns>
	public static string Format(Instant when) {
		long ageMillis = Duration.Between(when, SystemReader.GetInstance().Now()).ToMillis();
		// shouldn't happen in a perfect world
		if (ageMillis < 0) {
			return JGitText.Get().inTheFuture;
		}
		// seconds
		if (ageMillis < UpperLimit(MinuteInMillis)) {
			return MessageFormat.Format(JGitText.Get().secondsAgo, Round(ageMillis, SecondInMillis));
		}
		// minutes
		if (ageMillis < UpperLimit(HourInMillis)) {
			return MessageFormat.Format(JGitText.Get().minutesAgo, Round(ageMillis, MinuteInMillis));
		}
		// hours
		if (ageMillis < UpperLimit(DayInMillis)) {
			return MessageFormat.Format(JGitText.Get().hoursAgo, Round(ageMillis, HourInMillis));
		}
		// up to 14 days use days
		if (ageMillis < 14 * DayInMillis) {
			return MessageFormat.Format(JGitText.Get().daysAgo, Round(ageMillis, DayInMillis));
		}
		// up to 10 weeks use weeks
		if (ageMillis < 10 * WeekInMillis) {
			return MessageFormat.Format(JGitText.Get().weeksAgo, Round(ageMillis, WeekInMillis));
		}
		// months
		if (ageMillis < YearInMillis) {
			return MessageFormat.Format(JGitText.Get().monthsAgo, Round(ageMillis, MonthInMillis));
		}
		// up to 5 years use "year, months" rounded to months
		if (ageMillis < 5 * YearInMillis) {
			long years = Round(ageMillis, MonthInMillis) / 12;
			string yearLabel = (years > 1) ? JGitText.Get().years : JGitText.Get().year;
			long months = Round(ageMillis - years * YearInMillis, MonthInMillis);
			string monthLabel = (months > 1) ? JGitText.Get().months : (months == 1 ? JGitText.Get().month : "");
			//$NON-NLS-1$
			return MessageFormat.Format(months == 0 ? JGitText.Get().years0MonthsAgo : JGitText.Get().yearsMonthsAgo, new object[] { years, yearLabel, months, monthLabel });
		}
		// years
		return MessageFormat.Format(JGitText.Get().yearsAgo, Round(ageMillis, YearInMillis));
	}

	private static long UpperLimit(long unit) {
		long limit = unit + unit / 2;
		return limit;
	}

	private static long Round(long n, long unit) {
		long rounded = (n + unit / 2) / unit;
		return rounded;
	}
}
