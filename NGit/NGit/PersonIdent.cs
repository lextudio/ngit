/*
 * Copyright (C) 2007, Dave Watson <dwatson@mimvista.com>
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006-2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using ProposedTimestamp = NGit.Util.Time.ProposedTimestamp;
using SystemReader = NGit.Util.SystemReader;

/*
 * A combination of a person identity and time in Git.
 *
 * Git combines Name + email + time + time zone to specify who wrote or
 * committed something.
 */
public class PersonIdent {
	/*
	 * Get timezone object for the given offset.
	 *
	 * @param tzOffset
	 *            timezone offset as in {@link #getTimeZoneOffset()}.
	 * @return time zone object for the given offset.
	 * @since 4.1
	 * @deprecated use {@link #getZoneId(int)} instead
	 */
	public static TimeZone GetTimeZone(int tzOffset) {
		StringBuilder tzId = new StringBuilder(8);
		tzId.Append("GMT");
		//$NON-NLS-1$
		AppendTimezone(tzId, tzOffset);
		return TimeZone.GetTimeZone(tzId.ToString());
	}

	/*
	 * Translate a minutes offset into a ZoneId
	 *
	 * @param tzOffset as minutes east of UTC
	 * @return a ZoneId for this offset (UTC if invalid)
	 * @since 7.1
	 */
	public static ZoneId GetZoneId(int tzOffset) {
		try {
			return ZoneOffset.OfHoursMinutes(tzOffset / 60, tzOffset % 60);
		}
		catch (DateTimeException e) {
			return ZoneOffset.UTC;
		}
	}

	/*
	 * Format a timezone offset.
	 *
	 * @param r
	 *            string builder to append to.
	 * @param offset
	 *            timezone offset as in {@link #getTimeZoneOffset()}.
	 * @since 4.1
	 */
	public static void AppendTimezone(StringBuilder r, int offset) {
		char sign;
		int offsetHours;
		int offsetMins;
		if (offset < 0) {
			sign = '-';
			offset = -offset;
		}
		else {
			sign = '+';
		}
		offsetHours = offset / 60;
		offsetMins = offset % 60;
		r.Append(sign);
		if (offsetHours < 10) {
			r.Append('0');
		}
		r.Append(offsetHours);
		if (offsetMins < 10) {
			r.Append('0');
		}
		r.Append(offsetMins);
	}

	/*
	 * Sanitize the given string for use in an identity and append to output.
	 * <p>
	 * Trims whitespace from both ends and special characters
	 * {@code \n \0 < >} that interfere with parsing; appends all other
	 * characters to the output.
	 * Analogous to the C git function {@code strbuf_addstr_without_crud}.
	 *
	 * @param r
	 *            string builder to append to.
	 * @param str
	 *            input string.
	 * @since 4.4
	 */
	public static void AppendSanitized(StringBuilder r, string str) {
		// Trim any whitespace less than \u0020 as in String#trim().
		int i = 0;
		while (i < str.Length && str[i] <= ' ') {
			i++;
		}
		int end = str.Length;
		while (end > i && str[end - 1] <= ' ') {
			end--;
		}
		for (; i < end; i++) {
			char c = str[i];
			switch (c) {
			case '\n':
			case '\u0000':
			case '<':
			case '>':
				continue;
			default:
				r.Append(c);
				break;
			}
		}
	}

	// Write offsets as [+-]HHMM
	private static readonly DateTimeFormatter OFFSET_FORMATTER = DateTimeFormatter.OfPattern("Z", Locale.US);

	//$NON-NLS-1$
	private readonly string name;

	private readonly string emailAddress;

	private readonly Instant when;

	private readonly ZoneId tzOffset;

	/*
	 * Creates new PersonIdent from config info in repository, with current time.
	 * This new PersonIdent gets the info from the default committer as available
	 * from the configuration.
	 *
	 * @param repo a {@link org.eclipse.jgit.lib.Repository} object.
	 */
	public PersonIdent(Repository repo) : this(repo.GetConfig().Get<UserConfig>(UserConfig.KEY)) {
	}

	/*
	 * Copy a {@link org.eclipse.jgit.lib.PersonIdent}.
	 *
	 * @param pi
	 *            Original {@link org.eclipse.jgit.lib.PersonIdent}
	 */
	public PersonIdent(PersonIdent pi) : this(pi.GetName(), pi.GetEmailAddress()) {
	}

	/*
	 * Construct a new {@link org.eclipse.jgit.lib.PersonIdent} with current
	 * time.
	 *
	 * @param aName
	 *            a {@link java.lang.String} object.
	 * @param aEmailAddress
	 *            a {@link java.lang.String} object.
	 */
	public PersonIdent(string aName, string aEmailAddress) : this(aName, aEmailAddress, SystemReader.GetInstance().Now()) {
	}

	/*
	 * Construct a new {@link org.eclipse.jgit.lib.PersonIdent} with current
	 * time.
	 *
	 * @param aName
	 *            a {@link java.lang.String} object.
	 * @param aEmailAddress
	 *            a {@link java.lang.String} object.
	 * @param when
	 *            a {@link org.eclipse.jgit.util.time.ProposedTimestamp} object.
	 * @since 4.6
	 */
	public PersonIdent(string aName, string aEmailAddress, ProposedTimestamp when) : this(aName, aEmailAddress, when.Instant()) {
	}

	/*
	 * Copy a PersonIdent, but alter the clone's time stamp
	 *
	 * @param pi
	 *            original {@link org.eclipse.jgit.lib.PersonIdent}
	 * @param when
	 *            local time
	 * @param tz
	 *            time zone
	 * @deprecated Use {@link #PersonIdent(PersonIdent, Instant, ZoneId)} instead.
	 */
	public PersonIdent(PersonIdent pi, Date when, TimeZone tz) : this(pi.GetName(), pi.GetEmailAddress(), when.ToInstant(), tz.ToZoneId()) {
	}

	/*
	 * Copy a PersonIdent, but alter the clone's time stamp
	 *
	 * @param pi
	 *            original {@link org.eclipse.jgit.lib.PersonIdent}
	 * @param when
	 *            local time
	 * @param tz
	 *            time zone offset
	 * @since 7.1
	 */
	public PersonIdent(PersonIdent pi, Instant when, ZoneId tz) : this(pi.GetName(), pi.GetEmailAddress(), when, tz) {
	}

	/*
	 * Copy a {@link org.eclipse.jgit.lib.PersonIdent}, but alter the clone's
	 * time stamp
	 *
	 * @param pi
	 *            original {@link org.eclipse.jgit.lib.PersonIdent}
	 * @param aWhen
	 *            local time
	 * @deprecated Use the variant with an Instant instead
	 */
	public PersonIdent(PersonIdent pi, Date aWhen) : this(pi.GetName(), pi.GetEmailAddress(), aWhen.ToInstant(), pi.tzOffset) {
	}

	/*
	 * Copy a {@link org.eclipse.jgit.lib.PersonIdent}, but alter the clone's
	 * time stamp
	 *
	 * @param pi
	 *            original {@link org.eclipse.jgit.lib.PersonIdent}
	 * @param aWhen
	 *            local time as Instant
	 * @since 6.1
	 */
	public PersonIdent(PersonIdent pi, Instant aWhen) : this(pi.GetName(), pi.GetEmailAddress(), aWhen, pi.tzOffset) {
	}

	/*
	 * Construct a PersonIdent from simple data
	 *
	 * @param aName a {@link java.lang.String} object.
	 * @param aEmailAddress a {@link java.lang.String} object.
	 * @param aWhen
	 *            local time stamp
	 * @param aTZ
	 *            time zone
	 * @deprecated Use the variant with Instant and ZoneId instead
	 */
	public PersonIdent(string aName, string aEmailAddress, Date aWhen, TimeZone aTZ) : this(aName, aEmailAddress, aWhen.ToInstant(), aTZ.ToZoneId()) {
	}

	/*
	 * Construct a PersonIdent from simple data
	 *
	 * @param aName
	 *            a {@link java.lang.String} object.
	 * @param aEmailAddress
	 *            a {@link java.lang.String} object.
	 * @param aWhen
	 *            local time stamp
	 * @param zoneId
	 *            time zone id
	 * @since 6.1
	 */
	public PersonIdent(string aName, string aEmailAddress, Instant aWhen, ZoneId zoneId) {
		if (aName == null) {
			throw new System.ArgumentException(JGitText.Get().personIdentNameNonNull);
		}
		if (aEmailAddress == null) {
			throw new System.ArgumentException(JGitText.Get().personIdentEmailNonNull);
		}
		name = aName;
		emailAddress = aEmailAddress;
		when = aWhen;
		tzOffset = zoneId;
	}

	/*
	 * Copy a PersonIdent, but alter the clone's time stamp
	 *
	 * @param pi
	 *            original {@link org.eclipse.jgit.lib.PersonIdent}
	 * @param aWhen
	 *            local time stamp
	 * @param aTZ
	 *            time zone
	 * @deprecated Use the variant with Instant and ZoneId instead
	 */
	public PersonIdent(PersonIdent pi, long aWhen, int aTZ) : this(pi.GetName(), pi.GetEmailAddress(), Instant.OfEpochMilli(aWhen), GetZoneId(aTZ)) {
	}

	private PersonIdent(string aName, string aEmailAddress, Instant when) : this(aName, aEmailAddress, when, SystemReader.GetInstance().GetTimeZoneAt(when)) {
	}

	private PersonIdent(UserConfig config) : this(config.GetCommitterName(), config.GetCommitterEmail()) {
	}

	/*
	 * Construct a {@link org.eclipse.jgit.lib.PersonIdent}.
	 * <p>
	 * Whitespace in the name and email is preserved for the lifetime of this
	 * object, but are trimmed by {@link #toExternalString()}. This means that
	 * parsing the result of {@link #toExternalString()} may not return an
	 * equivalent instance.
	 *
	 * @param aName
	 *            a {@link java.lang.String} object.
	 * @param aEmailAddress
	 *            a {@link java.lang.String} object.
	 * @param aWhen
	 *            local time stamp
	 * @param aTZ
	 *            time zone
	 * @deprecated Use  the variant with Instant and ZoneId instead
	 */
	public PersonIdent(string aName, string aEmailAddress, long aWhen, int aTZ) : this(aName, aEmailAddress, Instant.OfEpochMilli(aWhen), GetZoneId(aTZ)) {
	}

	/*
	 * Get name of person
	 *
	 * @return Name of person
	 */
	public virtual string GetName() {
		return name;
	}

	/*
	 * Get email address of person
	 *
	 * @return email address of person
	 */
	public virtual string GetEmailAddress() {
		return emailAddress;
	}

	/*
	 * Get timestamp
	 *
	 * @return timestamp
	 *
	 * @deprecated Use getWhenAsInstant instead
	 */
	public virtual Date GetWhen() {
		return Date.From(when);
	}

	/*
	 * Get when attribute as instant
	 *
	 * @return timestamp
	 * @since 6.1
	 */
	public virtual Instant GetWhenAsInstant() {
		return when;
	}

	/*
	 * Get this person's declared time zone
	 *
	 * @return this person's declared time zone; null if time zone is unknown.
	 *
	 * @deprecated Use getZoneId instead
	 */
	public virtual TimeZone GetTimeZone() {
		return TimeZone.GetTimeZone(tzOffset);
	}

	/*
	 * Get the time zone id
	 *
	 * @return the time zone id
	 * @since 6.1
	 */
	public virtual ZoneId GetZoneId() {
		return tzOffset;
	}

	/*
	 * Return the offset in this timezone at the specific time
	 *
	 * @return the offset
	 * @since 7.1
	 */
	public virtual ZoneOffset GetZoneOffset() {
		return tzOffset.GetRules().GetOffset(when);
	}

	/*
	 * Get this person's declared time zone as minutes east of UTC.
	 *
	 * @return this person's declared time zone as minutes east of UTC. If the
	 *         timezone is to the west of UTC it is negative.
	 * @deprecated Use {@link #getZoneOffset()} and read minutes from there
	 */
	public virtual int GetTimeZoneOffset() {
		return GetZoneOffset().GetTotalSeconds() / 60;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Hashcode is based only on the email address and timestamp.
	 */
	public override int GetHashCode() {
		int hc = GetEmailAddress().GetHashCode();
		hc *= 31;
		hc += when.GetHashCode();
		return hc;
	}

	public override bool Equals(object o) {
		if (o is PersonIdent) {
			PersonIdent p = (PersonIdent)o;
			return GetName().Equals(p.GetName()) && GetEmailAddress().Equals(p.GetEmailAddress()) && when.TruncatedTo(ChronoUnit.SECONDS).Equals(p.when.TruncatedTo(ChronoUnit.SECONDS));
		}
		return false;
	}

	/*
	 * Format for Git storage.
	 *
	 * @return a string in the git author format
	 */
	public virtual string ToExternalString() {
		StringBuilder r = new StringBuilder();
		AppendSanitized(r, GetName());
		r.Append(" <");
		//$NON-NLS-1$
		AppendSanitized(r, GetEmailAddress());
		r.Append("> ");
		//$NON-NLS-1$
		r.Append(when.ToEpochMilli() / 1000);
		r.Append(' ');
		r.Append(OFFSET_FORMATTER.Format(GetZoneOffset()));
		return r.ToString();
	}

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		DateTimeFormatter dtfmt = DateTimeFormatter.OfPattern("EEE MMM d HH:mm:ss yyyy Z", Locale.US).WithZone(tzOffset);
		r.Append("PersonIdent[");
		r.Append(GetName());
		r.Append(", ");
		r.Append(GetEmailAddress());
		r.Append(", ");
		r.Append(dtfmt.Format(when));
		r.Append("]");
		return r.ToString();
	}
}
