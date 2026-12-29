/*
 * Copyright (C) 2011, 2012 Robin Rosenberg and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using PersonIdent = NGit.PersonIdent;

/*
 * A utility for formatting dates according to the Git log.date formats plus
 * extensions.
 * <p>
 * The enum {@link org.eclipse.jgit.util.GitDateFormatter.Format} defines the
 * available types.
 */
public class GitDateFormatter {
	private DateTimeFormatter dateTimeFormat;

	private DateTimeFormatter dateTimeFormat2;

	private readonly GitDateFormatter.Format format;

	/*
	 * Git and JGit formats
	 */
	public class Format : Sharpen.Enum {
		/*
		 * Git format: Time and original time zone
		 */
		public static readonly Format DEFAULT = (Format)new Format().Init("DEFAULT", 0);

		/*
		 * Git format: Relative time stamp
		 */
		public static readonly Format RELATIVE = (Format)new Format().Init("RELATIVE", 1);

		/*
		 * Git format: Date and time in local time zone
		 */
		public static readonly Format LOCAL = (Format)new Format().Init("LOCAL", 2);

		/*
		 * Git format: ISO 8601 plus time zone
		 */
		public static readonly Format ISO = (Format)new Format().Init("ISO", 3);

		/*
		 * Git formt: RFC 2822 plus time zone
		 */
		public static readonly Format RFC = (Format)new Format().Init("RFC", 4);

		/*
		 * Git format: YYYY-MM-DD
		 */
		public static readonly Format SHORT = (Format)new Format().Init("SHORT", 5);

		/*
		 * Git format: Seconds size 1970 in UTC plus time zone
		 */
		public static readonly Format RAW = (Format)new Format().Init("RAW", 6);

		/*
		 * Locale dependent formatting with original time zone
		 */
		public static readonly Format LOCALE = (Format)new Format().Init("LOCALE", 7);

		/*
		 * Locale dependent formatting in local time zone
		 */
		public static readonly Format LOCALELOCAL = (Format)new Format().Init("LOCALELOCAL", 8);

		private static readonly Format[] values_ = { DEFAULT, RELATIVE, LOCAL, ISO, RFC, SHORT, RAW, LOCALE, LOCALELOCAL };

		public static Format[] Values() {
			return (Format[])values_.Clone();
		}

		public static Format ValueOf(string name) {
			return (Format)Sharpen.Enum.ValueOf(typeof(Format), name);
		}
	}

	/*
	 * Create a new Git oriented date formatter
	 *
	 * @param format
	 *            a {@link org.eclipse.jgit.util.GitDateFormatter.Format}
	 *            object.
	 */
	public GitDateFormatter(GitDateFormatter.Format format) {
		this.format = format;
		switch (format.Ordinal()) {
		default:
			break;
		case 0 /* DEFAULT */:
			// Not default:
			dateTimeFormat = DateTimeFormatter.OfPattern("EEE MMM dd HH:mm:ss yyyy Z", Locale.US);
			//$NON-NLS-1$
			break;
		case 3 /* ISO */:
			dateTimeFormat = DateTimeFormatter.OfPattern("yyyy-MM-dd HH:mm:ss Z", Locale.US);
			break;
		case 2 /* LOCAL */:
			dateTimeFormat = DateTimeFormatter.OfPattern("EEE MMM dd HH:mm:ss yyyy", Locale.US);
			break;
		case 4 /* RFC */:
			dateTimeFormat = DateTimeFormatter.OfPattern("EEE, dd MMM yyyy HH:mm:ss Z", Locale.US);
			//$NON-NLS-1$
			break;
		case 5 /* SHORT */:
			dateTimeFormat = DateTimeFormatter.OfPattern("yyyy-MM-dd", Locale.US);
			break;
		case 7 /* LOCALE */:
		case 8 /* LOCALELOCAL */:
			dateTimeFormat = DateTimeFormatter.OfLocalizedDateTime(FormatStyle.MEDIUM).WithLocale(Locale.US);
			dateTimeFormat2 = DateTimeFormatter.OfPattern("Z", Locale.US);
			break;
		}
	}

	/*
	 * Format committer, author or tagger ident according to this formatter's
	 * specification.
	 *
	 * @param ident
	 *            a {@link org.eclipse.jgit.lib.PersonIdent} object.
	 * @return formatted version of date, time and time zone
	 */
	public virtual string FormatDate(PersonIdent ident) {
		switch (format.Ordinal()) {
		case 6 /* RAW */:
			{
				int offset = ident.GetZoneOffset().GetTotalSeconds();
				string sign = offset < 0 ? "-" : "+";
				//$NON-NLS-1$ //$NON-NLS-2$
				int offset2;
				if (offset < 0) {
					offset2 = -offset;
				}
				else {
					offset2 = offset;
				}
				int minutes = (offset2 / 60) % 60;
				int hours = offset2 / 60 / 60;
				return Strings.Format("%d %s%02d%02d", ident.GetWhenAsInstant().GetEpochSecond(), sign, hours, minutes);
			}
		case 1 /* RELATIVE */:
			return RelativeDateFormatter.Format(ident.GetWhenAsInstant());
		case 8 /* LOCALELOCAL */:
		case 2 /* LOCAL */:
			return dateTimeFormat.WithZone(SystemReader.GetInstance().GetTimeZoneId()).Format(ident.GetWhenAsInstant());
		case 7 /* LOCALE */:
			{
				ZoneId tz = ident.GetZoneId();
				if (tz == null) {
					tz = SystemReader.GetInstance().GetTimeZoneId();
				}
				return dateTimeFormat.WithZone(tz).Format(ident.GetWhenAsInstant()) + " " + dateTimeFormat2.WithZone(tz).Format(ident.GetWhenAsInstant());
			}
		default:
			{
				ZoneId tz = ident.GetZoneId();
				if (tz == null) {
					tz = SystemReader.GetInstance().GetTimeZoneId();
				}
				return dateTimeFormat.WithZone(tz).Format(ident.GetWhenAsInstant());
			}
		}
	}
}
