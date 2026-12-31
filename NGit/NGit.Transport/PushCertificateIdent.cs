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
using PersonIdent = NGit.PersonIdent;
using RawParseUtils = NGit.Util.RawParseUtils;

/// <summary>Identity in a push certificate.</summary>
/// <remarks>
/// <para>
/// This is similar to a <see cref="PersonIdent"/> in that it
/// contains a name, timestamp, and timezone offset, but differs in the following
/// ways:
/// </para><list type="bullet">
/// <item><description>It is always parsed from a UTF-8 string, rather than a raw commit
/// buffer.</description></item>
/// <item><description>It is not guaranteed to contain a name and email portion, since any UTF-8
/// string is a valid OpenPGP User ID (RFC4880 5.1.1). The raw User ID is always
/// available as <see cref="PushCertificateIdent.UserId"/>, but <see cref="PushCertificateIdent.EmailAddress"/> may return
/// null.</description></item>
/// <item><description>The raw text from which the identity was parsed is available with
/// <see cref="PushCertificateIdent.Raw"/>. This is necessary for losslessly reconstructing the signed
/// push certificate payload.</description></item>
/// <item><description>
/// </description></item></list>
/// </remarks>
public class PushCertificateIdent {
	/// <summary>Parse an identity from a string.</summary>
	/// <param name="str">string to parse.</param>
	/// <returns>a <see cref="PushCertificateIdent"/> object.</returns>
	/// <remarks>
	/// <para>
	/// Spaces are trimmed when parsing the timestamp and timezone offset, with
	/// one exception. The timestamp must be preceded by a single space, and the
	/// rest of the string prior to that space (including any additional
	/// whitespace) is treated as the OpenPGP User ID.
	/// </para><para>
	/// If either the timestamp or timezone offsets are missing, mimics
	/// <see cref="RawParseUtils.ParsePersonIdent"/> behavior and sets them
	/// both to zero.</para>
	/// </remarks>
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

	[Sharpen.JavaName("OFFSET_FORMATTER")] private static readonly DateTimeFormatter OffsetFormatter = DateTimeFormatter.OfPattern("Z", Locale.US);

	[Sharpen.JavaName("TO_STRING_FORMATTER")] private static readonly DateTimeFormatter ToStringFormatter = DateTimeFormatter.OfPattern("EEE MMM d HH:mm:ss yyyy Z").WithLocale(Locale.US);

	private readonly string raw;

	private readonly string userId;

	private readonly Instant when;

	private readonly global::Sharpen.ZoneId tzOffset;

	/// <summary>Construct a new identity from an OpenPGP User ID.</summary>
	/// <param name="userId">OpenPGP User ID; any UTF-8 string.</param>
	/// <param name="when">local time.</param>
	/// <param name="tzOffset">timezone offset; see <see cref="PushCertificateIdent.TimeZoneOffset"/>.</param>
	/// <remarks>
	/// Deprecated. Use <see cref="PushCertificateIdent"/>
	///             instead.
	/// </remarks>
	public PushCertificateIdent(string userId, long when, int tzOffset) : this(userId, Instant.OfEpochMilli(when), ZoneOffset.OfHoursMinutes(tzOffset / 60, tzOffset % 60)) {
	}

	/// <summary>Construct a new identity from an OpenPGP User ID.</summary>
	/// <param name="userId">OpenPGP User ID; any UTF-8 string.</param>
	/// <param name="when">local time.</param>
	/// <param name="tzOffset">timezone offset.</param>
	public PushCertificateIdent(string userId, Instant when, global::Sharpen.ZoneId tzOffset) {
		this.userId = userId;
		this.when = when;
		this.tzOffset = tzOffset;
		StringBuilder sb = (new StringBuilder(userId)).Append(' ').Append(when.GetEpochSecond()).Append(' ').Append(OffsetFormatter.Format(tzOffset.GetRules().GetOffset(when)));
		raw = sb.ToString();
	}

	private PushCertificateIdent(string raw, string userId, Instant when, global::Sharpen.ZoneId tzOffset) {
		this.raw = raw;
		this.userId = userId;
		this.when = when;
		this.tzOffset = tzOffset;
	}

	/// <summary>Get the raw string from which this identity was parsed.</summary>
	/// <value>the raw string.</value>
	/// <remarks>
	/// <para>
	/// If the string was constructed manually, a suitable canonical string is
	/// returned.
	/// </para><para>
	/// For the purposes of bytewise comparisons with other OpenPGP IDs, the string
	/// must be encoded as UTF-8.</para>
	/// </remarks>
	public virtual string Raw => raw;

	/// <summary>Get the OpenPGP User ID, which may be any string.</summary>
	/// <value>the OpenPGP User ID, which may be any string.</value>
	public virtual string UserId => userId;

	/// <summary>Get the name portion of the User ID.</summary>
	/// <value>
	/// the name portion of the User ID. If no email address would be
	///         parsed by <see cref="PushCertificateIdent.EmailAddress"/>, returns the full User ID
	///         with spaces trimmed.
	/// </value>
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

	/// <summary>Get the email portion of the User ID</summary>
	/// <value>
	/// the email portion of the User ID, if one was successfully parsed
	///         from <see cref="PushCertificateIdent.UserId"/>, or null.
	/// </value>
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

	/// <summary>Get the timestamp of the identity.</summary>
	/// <value>the timestamp of the identity.</value>
	/// <remarks>Deprecated. Use getWhenAsInstant() instead.</remarks>
	public virtual Date When => Date.From(when);

	/// <summary>Get the timestamp of the identity.</summary>
	/// <value>the timestamp of the identity</value>
	public virtual Instant WhenAsInstant => when;

	/// <summary>Get this person's declared time zone</summary>
	/// <value>
	/// this person's declared time zone; null if the timezone is
	///         unknown.
	/// </value>
	/// <remarks>Deprecated. Use <see cref="PushCertificateIdent.ZoneId"/> instead.</remarks>
	public virtual global::Sharpen.TimeZone TimeZone => global::Sharpen.TimeZone.GetTimeZone(tzOffset);

	/// <summary>Get this person's declared time zone</summary>
	/// <value>
	/// this person's declared time zone; null if the timezone is
	///         unknown.
	/// </value>
	public virtual global::Sharpen.ZoneId ZoneId => tzOffset;

	/// <summary>Get this person's declared time zone as minutes east of UTC.</summary>
	/// <value>
	/// this person's declared time zone as minutes east of UTC. If the
	///         timezone is to the west of UTC it is negative.
	/// </value>
	/// <remarks>Deprecated. Not used. This offset can be read from the ZoneId.</remarks>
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
		sb.Append(ToStringFormatter.WithZone(ZoneId).Format(when));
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
