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

/// <summary>
/// A combination of a person identity and time in Git.
///
/// Git combines Name + email + time + time zone to specify who wrote or
/// committed something.
/// </summary>
public class PersonIdent {
	/// <summary>Get timezone object for the given offset.</summary>
	/// <param name="tzOffset">timezone offset as in <see cref="PersonIdent.TimeZoneOffset"/>.</param>
	/// <returns>time zone object for the given offset.</returns>
	/// <remarks>Deprecated. use <see cref="PersonIdent.GetZoneId"/> instead</remarks>
	public static global::Sharpen.TimeZone GetTimeZone(int tzOffset) {
		StringBuilder tzId = new StringBuilder(8);
		tzId.Append("GMT");
		//$NON-NLS-1$
		AppendTimezone(tzId, tzOffset);
		return global::Sharpen.TimeZone.GetTimeZone(tzId.ToString());
	}

	/// <summary>Translate a minutes offset into a ZoneId</summary>
	/// <param name="tzOffset">as minutes east of UTC</param>
	/// <returns>a ZoneId for this offset (UTC if invalid)</returns>
	public static global::Sharpen.ZoneId GetZoneId(int tzOffset) {
		try {
			return global::Sharpen.ZoneOffset.OfHoursMinutes(tzOffset / 60, tzOffset % 60);
		}
		catch (DateTimeException e) {
			return global::Sharpen.ZoneOffset.UTC;
		}
	}

	/// <summary>Format a timezone offset.</summary>
	/// <param name="r">string builder to append to.</param>
	/// <param name="offset">timezone offset as in <see cref="PersonIdent.TimeZoneOffset"/>.</param>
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

	/// <summary>Sanitize the given string for use in an identity and append to output.</summary>
	/// <param name="r">string builder to append to.</param>
	/// <param name="str">input string.</param>
	/// <remarks>
	/// Trims whitespace from both ends and special characters
	/// <c>\n \0 &lt; &gt;</c> that interfere with parsing; appends all other
	/// characters to the output.
	/// Analogous to the C git function <c>strbuf_addstr_without_crud</c>.
	/// </remarks>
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
	[Sharpen.JavaName("OFFSET_FORMATTER")] private static readonly DateTimeFormatter OffsetFormatter = DateTimeFormatter.OfPattern("Z", Locale.US);

	//$NON-NLS-1$
	private readonly string name;

	private readonly string emailAddress;

	private readonly Instant when;

	private readonly global::Sharpen.ZoneId tzOffset;

	/// <summary>
	/// Creates new PersonIdent from config info in repository, with current time.
	/// This new PersonIdent gets the info from the default committer as available
	/// from the configuration.
	/// </summary>
	/// <param name="repo">a <see cref="Repository"/> object.</param>
	public PersonIdent(Repository repo) : this(repo.GetConfig().Get<UserConfig>(UserConfig.Key)) {
	}

	/// <summary>Copy a <see cref="PersonIdent"/>.</summary>
	/// <param name="pi">Original <see cref="PersonIdent"/></param>
	public PersonIdent(PersonIdent pi) : this(pi.Name, pi.EmailAddress) {
	}

	/// <summary>
	/// Construct a new <see cref="PersonIdent"/> with current
	/// time.
	/// </summary>
	/// <param name="aName">a <c>java.lang.String</c> object.</param>
	/// <param name="aEmailAddress">a <c>java.lang.String</c> object.</param>
	public PersonIdent(string aName, string aEmailAddress) : this(aName, aEmailAddress, SystemReader.GetInstance().Now()) {
	}

	/// <summary>
	/// Construct a new <see cref="PersonIdent"/> with current
	/// time.
	/// </summary>
	/// <param name="aName">a <c>java.lang.String</c> object.</param>
	/// <param name="aEmailAddress">a <c>java.lang.String</c> object.</param>
	/// <param name="when">a <see cref="ProposedTimestamp"/> object.</param>
	public PersonIdent(string aName, string aEmailAddress, ProposedTimestamp when) : this(aName, aEmailAddress, when.Instant()) {
	}

	/// <summary>Copy a PersonIdent, but alter the clone's time stamp</summary>
	/// <param name="pi">original <see cref="PersonIdent"/></param>
	/// <param name="when">local time</param>
	/// <param name="tz">time zone</param>
	/// <remarks>Deprecated. Use <see cref="PersonIdent"/> instead.</remarks>
	public PersonIdent(PersonIdent pi, Date when, global::Sharpen.TimeZone tz) : this(pi.Name, pi.EmailAddress, when.ToInstant(), tz.ToZoneId()) {
	}

	/// <summary>Copy a PersonIdent, but alter the clone's time stamp</summary>
	/// <param name="pi">original <see cref="PersonIdent"/></param>
	/// <param name="when">local time</param>
	/// <param name="tz">time zone offset</param>
	public PersonIdent(PersonIdent pi, Instant when, global::Sharpen.ZoneId tz) : this(pi.Name, pi.EmailAddress, when, tz) {
	}

	/// <summary>
	/// Copy a <see cref="PersonIdent"/>, but alter the clone's
	/// time stamp
	/// </summary>
	/// <param name="pi">original <see cref="PersonIdent"/></param>
	/// <param name="aWhen">local time</param>
	/// <remarks>Deprecated. Use the variant with an Instant instead</remarks>
	public PersonIdent(PersonIdent pi, Date aWhen) : this(pi.Name, pi.EmailAddress, aWhen.ToInstant(), pi.tzOffset) {
	}

	/// <summary>
	/// Copy a <see cref="PersonIdent"/>, but alter the clone's
	/// time stamp
	/// </summary>
	/// <param name="pi">original <see cref="PersonIdent"/></param>
	/// <param name="aWhen">local time as Instant</param>
	public PersonIdent(PersonIdent pi, Instant aWhen) : this(pi.Name, pi.EmailAddress, aWhen, pi.tzOffset) {
	}

	/// <summary>Construct a PersonIdent from simple data</summary>
	/// <param name="aName">a <c>java.lang.String</c> object.</param>
	/// <param name="aEmailAddress">a <c>java.lang.String</c> object.</param>
	/// <param name="aWhen">local time stamp</param>
	/// <param name="aTZ">time zone</param>
	/// <remarks>Deprecated. Use the variant with Instant and ZoneId instead</remarks>
	public PersonIdent(string aName, string aEmailAddress, Date aWhen, global::Sharpen.TimeZone aTZ) : this(aName, aEmailAddress, aWhen.ToInstant(), aTZ.ToZoneId()) {
	}

	/// <summary>Construct a PersonIdent from simple data</summary>
	/// <param name="aName">a <c>java.lang.String</c> object.</param>
	/// <param name="aEmailAddress">a <c>java.lang.String</c> object.</param>
	/// <param name="aWhen">local time stamp</param>
	/// <param name="zoneId">time zone id</param>
	public PersonIdent(string aName, string aEmailAddress, Instant aWhen, global::Sharpen.ZoneId zoneId) {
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

	/// <summary>Copy a PersonIdent, but alter the clone's time stamp</summary>
	/// <param name="pi">original <see cref="PersonIdent"/></param>
	/// <param name="aWhen">local time stamp</param>
	/// <param name="aTZ">time zone</param>
	/// <remarks>Deprecated. Use the variant with Instant and ZoneId instead</remarks>
	public PersonIdent(PersonIdent pi, long aWhen, int aTZ) : this(pi.Name, pi.EmailAddress, Instant.OfEpochMilli(aWhen), GetZoneId(aTZ)) {
	}

	private PersonIdent(string aName, string aEmailAddress, Instant when) : this(aName, aEmailAddress, when, SystemReader.GetInstance().GetTimeZoneAt(when)) {
	}

	private PersonIdent(UserConfig config) : this(config.CommitterName, config.CommitterEmail) {
	}

	/// <summary>Construct a <see cref="PersonIdent"/>.</summary>
	/// <param name="aName">a <c>java.lang.String</c> object.</param>
	/// <param name="aEmailAddress">a <c>java.lang.String</c> object.</param>
	/// <param name="aWhen">local time stamp</param>
	/// <param name="aTZ">time zone</param>
	/// <remarks>
	/// <para>
	/// Whitespace in the name and email is preserved for the lifetime of this
	/// object, but are trimmed by <see cref="PersonIdent.ToExternalString"/>. This means that
	/// parsing the result of <see cref="PersonIdent.ToExternalString"/> may not return an
	/// equivalent instance.</para><para>Deprecated. Use  the variant with Instant and ZoneId instead</para>
	/// </remarks>
	public PersonIdent(string aName, string aEmailAddress, long aWhen, int aTZ) : this(aName, aEmailAddress, Instant.OfEpochMilli(aWhen), GetZoneId(aTZ)) {
	}

	/// <summary>Get name of person</summary>
	/// <value>Name of person</value>
	public virtual string Name => name;

	/// <summary>Get email address of person</summary>
	/// <value>email address of person</value>
	public virtual string EmailAddress => emailAddress;

	/// <summary>Get timestamp</summary>
	/// <value>timestamp</value>
	/// <remarks>Deprecated. Use getWhenAsInstant instead</remarks>
	public virtual Date When => Date.From(when);

	/// <summary>Get when attribute as instant</summary>
	/// <value>timestamp</value>
	public virtual Instant WhenAsInstant => when;

	/// <summary>Get this person's declared time zone</summary>
	/// <value>this person's declared time zone; null if time zone is unknown.</value>
	/// <remarks>Deprecated. Use getZoneId instead</remarks>
	public virtual global::Sharpen.TimeZone TimeZone => global::Sharpen.TimeZone.GetTimeZone(tzOffset);

	/// <summary>Get the time zone id</summary>
	/// <value>the time zone id</value>
	public virtual global::Sharpen.ZoneId ZoneId => tzOffset;

	/// <summary>Return the offset in this timezone at the specific time</summary>
	/// <value>the offset</value>
	public virtual global::Sharpen.ZoneOffset ZoneOffset => tzOffset.GetRules().GetOffset(when);

	/// <summary>Get this person's declared time zone as minutes east of UTC.</summary>
	/// <value>
	/// this person's declared time zone as minutes east of UTC. If the
	///         timezone is to the west of UTC it is negative.
	/// </value>
	/// <remarks>Deprecated. Use <see cref="PersonIdent.ZoneOffset"/> and read minutes from there</remarks>
	public virtual int TimeZoneOffset => ZoneOffset.GetTotalSeconds() / 60;

	/// <summary>Hashcode is based only on the email address and timestamp.</summary>
	public override int GetHashCode() {
		int hc = EmailAddress.GetHashCode();
		hc *= 31;
		hc += when.GetHashCode();
		return hc;
	}

	public override bool Equals(object o) {
		if (o is PersonIdent) {
			PersonIdent p = (PersonIdent)o;
			return Name.Equals(p.Name) && EmailAddress.Equals(p.EmailAddress) && when.TruncatedTo(ChronoUnit.SECONDS).Equals(p.when.TruncatedTo(ChronoUnit.SECONDS));
		}
		return false;
	}

	/// <summary>Format for Git storage.</summary>
	/// <returns>a string in the git author format</returns>
	public virtual string ToExternalString() {
		StringBuilder r = new StringBuilder();
		AppendSanitized(r, Name);
		r.Append(" <");
		//$NON-NLS-1$
		AppendSanitized(r, EmailAddress);
		r.Append("> ");
		//$NON-NLS-1$
		r.Append(when.ToEpochMilli() / 1000);
		r.Append(' ');
		r.Append(OffsetFormatter.Format(ZoneOffset));
		return r.ToString();
	}

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		DateTimeFormatter dtfmt = DateTimeFormatter.OfPattern("EEE MMM d HH:mm:ss yyyy Z", Locale.US).WithZone(tzOffset);
		r.Append("PersonIdent[");
		r.Append(Name);
		r.Append(", ");
		r.Append(EmailAddress);
		r.Append(", ");
		r.Append(dtfmt.Format(when));
		r.Append("]");
		return r.ToString();
	}
}
