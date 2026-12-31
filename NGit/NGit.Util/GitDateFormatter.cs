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

/// <summary>
/// A utility for formatting dates according to the Git log.date formats plus
/// extensions.
/// </summary>
/// <remarks>
/// The enum <see cref="GitDateFormatter.Format"/> defines the
/// available types.
/// </remarks>
public class GitDateFormatter {
	private DateTimeFormatter dateTimeFormat;

	private DateTimeFormatter dateTimeFormat2;

	private readonly GitDateFormatter.Format format;

	/// <summary>Git and JGit formats</summary>
	public class Format : Sharpen.Enum {
		/// <summary>Git format: Time and original time zone</summary>
		[Sharpen.JavaName("DEFAULT")] public static readonly Format Default = (Format)new Format().Init("DEFAULT", 0);

		/// <summary>Git format: Relative time stamp</summary>
		[Sharpen.JavaName("RELATIVE")] public static readonly Format Relative = (Format)new Format().Init("RELATIVE", 1);

		/// <summary>Git format: Date and time in local time zone</summary>
		[Sharpen.JavaName("LOCAL")] public static readonly Format Local = (Format)new Format().Init("LOCAL", 2);

		/// <summary>Git format: ISO 8601 plus time zone</summary>
		[Sharpen.JavaName("ISO")] public static readonly Format Iso = (Format)new Format().Init("ISO", 3);

		/// <summary>Git formt: RFC 2822 plus time zone</summary>
		[Sharpen.JavaName("RFC")] public static readonly Format Rfc = (Format)new Format().Init("RFC", 4);

		/// <summary>Git format: YYYY-MM-DD</summary>
		[Sharpen.JavaName("SHORT")] public static readonly Format Short = (Format)new Format().Init("SHORT", 5);

		/// <summary>Git format: Seconds size 1970 in UTC plus time zone</summary>
		[Sharpen.JavaName("RAW")] public static readonly Format Raw = (Format)new Format().Init("RAW", 6);

		/// <summary>Locale dependent formatting with original time zone</summary>
		[Sharpen.JavaName("LOCALE")] public static readonly Format Locale = (Format)new Format().Init("LOCALE", 7);

		/// <summary>Locale dependent formatting in local time zone</summary>
		[Sharpen.JavaName("LOCALELOCAL")] public static readonly Format Localelocal = (Format)new Format().Init("LOCALELOCAL", 8);

		private static readonly Format[] values_ = { Default, Relative, Local, Iso, Rfc, Short, Raw, Locale, Localelocal };

		public static Format[] Values() {
			return (Format[])values_.Clone();
		}

		public static Format ValueOf(string name) {
			return (Format)Sharpen.Enum.ValueOf(typeof(Format), name);
		}
	}

	/// <summary>Create a new Git oriented date formatter</summary>
	/// <param name="format">
	/// a <see cref="GitDateFormatter.Format"/>
	///            object.
	/// </param>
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

	/// <summary>
	/// Format committer, author or tagger ident according to this formatter's
	/// specification.
	/// </summary>
	/// <param name="ident">a <see cref="PersonIdent"/> object.</param>
	/// <returns>formatted version of date, time and time zone</returns>
	public virtual string FormatDate(PersonIdent ident) {
		switch (format.Ordinal()) {
		case 6 /* RAW */:
			{
				int offset = ident.ZoneOffset.GetTotalSeconds();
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
				return Strings.Format("%d %s%02d%02d", ident.WhenAsInstant.GetEpochSecond(), sign, hours, minutes);
			}
		case 1 /* RELATIVE */:
			return RelativeDateFormatter.Format(ident.WhenAsInstant);
		case 8 /* LOCALELOCAL */:
		case 2 /* LOCAL */:
			return dateTimeFormat.WithZone(SystemReader.GetInstance().TimeZoneId).Format(ident.WhenAsInstant);
		case 7 /* LOCALE */:
			{
				ZoneId tz = ident.ZoneId;
				if (tz == null) {
					tz = SystemReader.GetInstance().TimeZoneId;
				}
				return dateTimeFormat.WithZone(tz).Format(ident.WhenAsInstant) + " " + dateTimeFormat2.WithZone(tz).Format(ident.WhenAsInstant);
			}
		default:
			{
				ZoneId tz = ident.ZoneId;
				if (tz == null) {
					tz = SystemReader.GetInstance().TimeZoneId;
				}
				return dateTimeFormat.WithZone(tz).Format(ident.WhenAsInstant);
			}
		}
	}
}
