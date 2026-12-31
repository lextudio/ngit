/*
 * Copyright (C) 2015, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using MutableInteger = NGit.Util.MutableInteger;
using RawParseUtils = NGit.Util.RawParseUtils;

/*
 * Identity in a push certificate.
 * <p>
 * This is similar to a {@link org.eclipse.jgit.lib.PersonIdent} in that it
 * contains a name, timestamp, and timezone offset, but differs in the following
 * ways:
 * <ul>
 * <li>It is always parsed from a UTF-8 string, rather than a raw commit
 * buffer.</li>
 * <li>It is not guaranteed to contain a name and email portion, since any UTF-8
 * string is a valid OpenPGP User ID (RFC4880 5.1.1). The raw User ID is always
 * available as {@link #getUserId()}, but {@link #getEmailAddress()} may return
 * null.</li>
 * <li>The raw text from which the identity was parsed is available with
 * {@link #getRaw()}. This is necessary for losslessly reconstructing the signed
 * push certificate payload.</li>
 * <li>
 * </ul>
 *
 * @since 4.1
 */
public class PushCertificateIdent {
	/*
	 * Parse an identity from a string.
	 * <p>
	 * Spaces are trimmed when parsing the timestamp and timezone offset, with
	 * one exception. The timestamp must be preceded by a single space, and the
	 * rest of the string prior to that space (including any additional
	 * whitespace) is treated as the OpenPGP User ID.
	 * <p>
	 * If either the timestamp or timezone offsets are missing, mimics
	 * {@link RawParseUtils#parsePersonIdent(String)} behavior and sets them
	 * both to zero.
	 *
	 * @param str
	 *            string to parse.
	 * @return a {@link org.eclipse.jgit.transport.PushCertificateIdent} object.
	 */
	public static PushCertificateIdent Parse(string str) {
		MutableInteger p = new MutableInteger();
		byte[] raw = str.GetBytes(StandardCharsets.UTF_8);
		int tzBegin = raw.Length - 1;
		tzBegin = RawParseUtils.LastIndexOfTrim(raw, ' ', tzBegin);
		if (tzBegin < 0 || raw[tzBegin] != ' ') {
			return new PushCertificateIdent(str, str, Instant.EPOCH, ZoneOffset.UTC);
		}
		int whenBegin = tzBegin++;
		// Don't parse the timezone yet: if tz is missing, this could
		// be the timestamp
		int hhmm = RawParseUtils.ParseBase10(raw, tzBegin, p);
		bool hasTz = p.value != tzBegin;
		whenBegin = RawParseUtils.LastIndexOfTrim(raw, ' ', whenBegin);
		if (whenBegin < 0 || raw[whenBegin] != ' ') {
			return new PushCertificateIdent(str, str, Instant.EPOCH, ZoneOffset.UTC);
		}
		int idEnd = whenBegin++;
		long when = RawParseUtils.ParseLongBase10(raw, whenBegin, p);
		bool hasWhen = p.value != whenBegin;
		if (hasTz && hasWhen) {
			idEnd = whenBegin - 1;
		}
		else {
			// If either tz or when are non-numeric, mimic parsePersonIdent behavior and
			// set them both to zero.
			hhmm = 0;
			when = 0;
			if (hasTz && !hasWhen) {
				// Only one trailing numeric field; assume User ID ends before this
				// field, but discard its value.
				idEnd = tzBegin - 1;
			}
			else {
				// No trailing numeric fields; User ID is whole raw value.
				idEnd = raw.Length;
			}
		}
		string id = Strings.New(raw, 0, idEnd, StandardCharsets.UTF_8);
		return new PushCertificateIdent(str, id, Instant.OfEpochSecond(when), AsZoneId(hhmm));
	}

	private static readonly DateTimeFormatter OFFSET_FORMATTER = DateTimeFormatter.OfPattern("Z", Locale.US);

	private static readonly DateTimeFormatter TO_STRING_FORMATTER = DateTimeFormatter.OfPattern("EEE MMM d HH:mm:ss yyyy Z").WithLocale(Locale.US);

	private readonly string raw;

	private readonly string userId;

	private readonly Instant when;

	private readonly global::Sharpen.ZoneId tzOffset;

	/*
	 * Construct a new identity from an OpenPGP User ID.
	 *
	 * @param userId
	 *            OpenPGP User ID; any UTF-8 string.
	 * @param when
	 *            local time.
	 * @param tzOffset
	 *            timezone offset; see {@link #getTimeZoneOffset()}.
	 * @deprecated Use {@link #PushCertificateIdent(String,Instant,ZoneId)}
	 *             instead.
	 */
	public PushCertificateIdent(string userId, long when, int tzOffset) : this(userId, Instant.OfEpochMilli(when), ZoneOffset.OfHoursMinutes(tzOffset / 60, tzOffset % 60)) {
	}

	/*
	 * Construct a new identity from an OpenPGP User ID.
	 *
	 * @param userId
	 *            OpenPGP User ID; any UTF-8 string.
	 * @param when
	 *            local time.
	 * @param tzOffset
	 *            timezone offset.
	 */
	public PushCertificateIdent(string userId, Instant when, global::Sharpen.ZoneId tzOffset) {
		this.userId = userId;
		this.when = when;
		this.tzOffset = tzOffset;
		StringBuilder sb = (new StringBuilder(userId)).Append(' ').Append(when.GetEpochSecond()).Append(' ').Append(OFFSET_FORMATTER.Format(tzOffset.GetRules().GetOffset(when)));
		raw = sb.ToString();
	}

	private PushCertificateIdent(string raw, string userId, Instant when, global::Sharpen.ZoneId tzOffset) {
		this.raw = raw;
		this.userId = userId;
		this.when = when;
		this.tzOffset = tzOffset;
	}

	/*
	 * Get the raw string from which this identity was parsed.
	 * <p>
	 * If the string was constructed manually, a suitable canonical string is
	 * returned.
	 * <p>
	 * For the purposes of bytewise comparisons with other OpenPGP IDs, the string
	 * must be encoded as UTF-8.
	 *
	 * @return the raw string.
	 */
	public virtual string Raw => raw;

	/*
	 * Get the OpenPGP User ID, which may be any string.
	 *
	 * @return the OpenPGP User ID, which may be any string.
	 */
	public virtual string UserId => userId;

	/*
	 * Get the name portion of the User ID.
	 *
	 * @return the name portion of the User ID. If no email address would be
	 *         parsed by {@link #getEmailAddress()}, returns the full User ID
	 *         with spaces trimmed.
	 */
	public virtual string Name {
		get {
			int nameEnd = userId.IndexOfOrdinal('<');
			if (nameEnd < 0 || userId.IndexOfOrdinal('>', nameEnd) < 0) {
				nameEnd = userId.Length;
			}
			nameEnd--;
			while (nameEnd >= 0 && userId[nameEnd] == ' ') {
				nameEnd--;
			}
			int nameBegin = 0;
			while (nameBegin < nameEnd && userId[nameBegin] == ' ') {
				nameBegin++;
			}
			return userId.SubstringTo(nameBegin, nameEnd + 1);
		}
	}

	/*
	 * Get the email portion of the User ID
	 *
	 * @return the email portion of the User ID, if one was successfully parsed
	 *         from {@link #getUserId()}, or null.
	 */
	public virtual string EmailAddress {
		get {
			int emailBegin = userId.IndexOfOrdinal('<');
			if (emailBegin < 0) {
				return null;
			}
			int emailEnd = userId.IndexOfOrdinal('>', emailBegin);
			if (emailEnd < 0) {
				return null;
			}
			return userId.SubstringTo(emailBegin + 1, emailEnd);
		}
	}

	/*
	 * Get the timestamp of the identity.
	 *
	 * @return the timestamp of the identity.
	 *
	 * @deprecated Use getWhenAsInstant() instead.
	 */
	public virtual Date When => Date.From(when);

	/*
	 * Get the timestamp of the identity.
	 *
	 * @return the timestamp of the identity
	 */
	public virtual Instant WhenAsInstant => when;

	/*
	 * Get this person's declared time zone
	 *
	 * @return this person's declared time zone; null if the timezone is
	 *         unknown.
	 *
	 * @deprecated Use {@link #getZoneId()} instead.
	 */
	public virtual global::Sharpen.TimeZone TimeZone => global::Sharpen.TimeZone.GetTimeZone(tzOffset);

	/*
	 * Get this person's declared time zone
	 *
	 * @return this person's declared time zone; null if the timezone is
	 *         unknown.
	 */
	public virtual global::Sharpen.ZoneId ZoneId => tzOffset;

	/*
	 * Get this person's declared time zone as minutes east of UTC.
	 *
	 * @return this person's declared time zone as minutes east of UTC. If the
	 *         timezone is to the west of UTC it is negative.
	 *
	 * @deprecated Not used. This offset can be read from the ZoneId.
	 */
	public virtual int TimeZoneOffset => tzOffset.GetRules().GetOffset(when).GetTotalSeconds() / 60;

	public override bool Equals(object o) {
		return (o is PushCertificateIdent) && raw.Equals(((PushCertificateIdent)o).raw);
	}

	public override int GetHashCode() {
		return raw.GetHashCode();
	}

	public override string ToString() {
		StringBuilder sb = new StringBuilder();
		sb.Append(this.GetType().GetSimpleName());
		sb.Append("[");
		sb.Append("raw=\"").Append(raw).Append("\", ");
		sb.Append("userId=\"").Append(userId).Append("\", ");
		sb.Append(TO_STRING_FORMATTER.WithZone(ZoneId).Format(when));
		sb.Append("]");
		return sb.ToString();
	}

	private static global::Sharpen.ZoneId AsZoneId(int hhmm) {
		// Before 7.2, hhmm was converted to minutes and then back to hhmm.
		// That accepted invalid timezones like +0061 (which became 61 minutes
		// and then GMT+0101). That is as arbitrary as defaulting to UTC.
		try {
			return ZoneOffset.OfHoursMinutes(hhmm / 100, hhmm % 100);
		}
		catch (DateTimeException e) {
			return ZoneOffset.UTC;
		}
	}
}
