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

/*
 * Formatter to format timestamps relative to the current time using time units
 * in the format defined by {@code git log --relative-date}.
 */
public class RelativeDateFormatter {
	internal const long SECOND_IN_MILLIS = 1000;

	internal const long MINUTE_IN_MILLIS = 60 * SECOND_IN_MILLIS;

	internal const long HOUR_IN_MILLIS = 60 * MINUTE_IN_MILLIS;

	internal const long DAY_IN_MILLIS = 24 * HOUR_IN_MILLIS;

	internal const long WEEK_IN_MILLIS = 7 * DAY_IN_MILLIS;

	internal const long MONTH_IN_MILLIS = 30 * DAY_IN_MILLIS;

	internal const long YEAR_IN_MILLIS = 365 * DAY_IN_MILLIS;

	/*
	 * Get age of given {@link java.util.Date} compared to now formatted in the
	 * same relative format as returned by {@code git log --relative-date}
	 *
	 * @param when
	 *            {@link java.util.Date} to format
	 * @return age of given {@link java.util.Date} compared to now formatted in
	 *         the same relative format as returned by
	 *         {@code git log --relative-date}
	 * @deprecated Use {@link #format(Instant)} instead.
	 */
	public static string Format(Date when) {
		return Format(when.ToInstant());
	}

	/*
	 * Get age of given {@link java.time.Instant} compared to now formatted in the
	 * same relative format as returned by {@code git log --relative-date}
	 *
	 * @param when
	 *            an instant to format
	 * @return age of given instant compared to now formatted in
	 *         the same relative format as returned by
	 *         {@code git log --relative-date}
	 * @since 7.2
	 */
	public static string Format(Instant when) {
		long ageMillis = Duration.Between(when, SystemReader.GetInstance().Now()).ToMillis();
		// shouldn't happen in a perfect world
		if (ageMillis < 0) {
			return JGitText.Get().inTheFuture;
		}
		// seconds
		if (ageMillis < UpperLimit(MINUTE_IN_MILLIS)) {
			return MessageFormat.Format(JGitText.Get().secondsAgo, Round(ageMillis, SECOND_IN_MILLIS));
		}
		// minutes
		if (ageMillis < UpperLimit(HOUR_IN_MILLIS)) {
			return MessageFormat.Format(JGitText.Get().minutesAgo, Round(ageMillis, MINUTE_IN_MILLIS));
		}
		// hours
		if (ageMillis < UpperLimit(DAY_IN_MILLIS)) {
			return MessageFormat.Format(JGitText.Get().hoursAgo, Round(ageMillis, HOUR_IN_MILLIS));
		}
		// up to 14 days use days
		if (ageMillis < 14 * DAY_IN_MILLIS) {
			return MessageFormat.Format(JGitText.Get().daysAgo, Round(ageMillis, DAY_IN_MILLIS));
		}
		// up to 10 weeks use weeks
		if (ageMillis < 10 * WEEK_IN_MILLIS) {
			return MessageFormat.Format(JGitText.Get().weeksAgo, Round(ageMillis, WEEK_IN_MILLIS));
		}
		// months
		if (ageMillis < YEAR_IN_MILLIS) {
			return MessageFormat.Format(JGitText.Get().monthsAgo, Round(ageMillis, MONTH_IN_MILLIS));
		}
		// up to 5 years use "year, months" rounded to months
		if (ageMillis < 5 * YEAR_IN_MILLIS) {
			long years = Round(ageMillis, MONTH_IN_MILLIS) / 12;
			string yearLabel = (years > 1) ? JGitText.Get().years : JGitText.Get().year;
			long months = Round(ageMillis - years * YEAR_IN_MILLIS, MONTH_IN_MILLIS);
			string monthLabel = (months > 1) ? JGitText.Get().months : (months == 1 ? JGitText.Get().month : "");
			//$NON-NLS-1$
			return MessageFormat.Format(months == 0 ? JGitText.Get().years0MonthsAgo : JGitText.Get().yearsMonthsAgo, new object[] { years, yearLabel, months, monthLabel });
		}
		// years
		return MessageFormat.Format(JGitText.Get().yearsAgo, Round(ageMillis, YEAR_IN_MILLIS));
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
