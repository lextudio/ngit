/*
 * Copyright (C) 2024, Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Signing.Ssh;

using Sharpen;
using IOpenSshCertificate = SshdSharp.Common.Config.Keys.IOpenSshCertificate;
using KeyUtils = SshdSharp.Common.Config.Keys.KeyUtils;
using ModifiableFileWatcher = SshdSharp.Common.Util.Io.ModifiableFileWatcher;
using OpenSshConfigFile = NGit.Internal.Transport.Ssh.OpenSshConfigFile;
using PublicKeyEntry = SshdSharp.Common.Config.Keys.PublicKeyEntry;
using SshdText = NGit.Internal.Transport.Sshd.SshdText;
using StringUtils = NGit.Util.StringUtils;
using SystemReader = NGit.Util.SystemReader;
using VerificationException = NGit.Signing.Ssh.VerificationException;

/// <summary>Encapsulates the allowed signers handling.</summary>
internal sealed class AllowedSigners : ModifiableFileWatcher {
	[Sharpen.JavaName("CERT_AUTHORITY")] private const string CertAuthority = "cert-authority";

	//$NON-NLS-1$
	[Sharpen.JavaName("NAMESPACES")] private const string Namespaces = "namespaces=";

	//$NON-NLS-1$
	[Sharpen.JavaName("VALID_AFTER")] private const string ValidAfter = "valid-after=";

	//$NON-NLS-1$
	[Sharpen.JavaName("VALID_BEFORE")] private const string ValidBefore = "valid-before=";

	//$NON-NLS-1$
	[Sharpen.JavaName("SSH_DATE_FORMAT")] private static readonly DateTimeFormatter SshDateFormat = (new DateTimeFormatterBuilder()).AppendValue(ChronoField.YEAR, 4).AppendValue(ChronoField.MONTH_OF_YEAR, 2).AppendValue(ChronoField.DAY_OF_MONTH, 2).OptionalStart().AppendValue(ChronoField.HOUR_OF_DAY, 2).AppendValue(ChronoField.MINUTE_OF_HOUR, 2).OptionalStart().AppendValue(ChronoField.SECOND_OF_MINUTE, 2).ToFormatter(Locale.ROOT);

	[Sharpen.JavaName("CERTIFICATES")] private static readonly Predicate<AllowedSigners.AllowedEntry> Certificates = new PredicateLambda<AllowedSigners.AllowedEntry>((a0_) => a0_.IsCA);

	[Sharpen.JavaName("PLAIN_KEYS")] private static readonly Predicate<AllowedSigners.AllowedEntry> PlainKeys = Predicate.Not<AllowedSigners.AllowedEntry>(Certificates);

	internal sealed class AllowedEntry {
		internal readonly string[] identities;

		internal readonly bool isCA;

		internal readonly string[] namespaces;

		internal readonly Instant validAfter;

		internal readonly Instant validBefore;

		internal readonly string key;

		internal AllowedEntry(string[] identities, bool isCA, string[] namespaces, Instant validAfter, Instant validBefore, string key) {
			this.identities = identities;
			this.isCA = isCA;
			this.namespaces = namespaces;
			this.validAfter = validAfter;
			this.validBefore = validBefore;
			this.key = key;
		}

		public sealed override bool Equals(object any) {
			if ((object)this == (object)any) {
				return true;
			}
			if (any == null || !(any is AllowedSigners.AllowedEntry)) {
				return false;
			}
			AllowedSigners.AllowedEntry other = (AllowedSigners.AllowedEntry)any;
			return isCA == other.isCA && Arrays.Equals(identities, other.identities) && Arrays.Equals(namespaces, other.namespaces) && Objects.Equals(validAfter, other.validAfter) && Objects.Equals(validBefore, other.validBefore) && Objects.Equals(key, other.key);
		}

		public sealed override int GetHashCode() {
			int hash = Boolean.HashCode(isCA);
			hash = hash * 31 + Arrays.HashCode(identities);
			hash = hash * 31 + Arrays.HashCode(namespaces);
			return hash * 31 + Objects.Hash(validAfter, validBefore, key);
		}

		/// <returns>identities</returns>
		public string[] Identities() {
			return identities;
		}

		/// <summary>IsCA</summary>
		/// <value>isCA</value>
		public bool IsCA => isCA;

		/// <returns>namespaces</returns>
		public string[] Namespaces() {
			return namespaces;
		}

		/// <returns>validAfter</returns>
		public Instant ValidAfter() {
			return validAfter;
		}

		/// <returns>validBefore</returns>
		public Instant ValidBefore() {
			return validBefore;
		}

		/// <returns>key</returns>
		public string Key() {
			return key;
		}

		public override string ToString() {
			return "AllowedEntry[" + "identities=" + Strings.Of(identities) + ", isCA=" + Strings.Of(isCA) + ", namespaces=" + Strings.Of(namespaces) + ", validAfter=" + validAfter + ", validBefore=" + validBefore + ", key=" + key + "]";
		}
	}

	internal sealed class State {
		internal readonly Map<string, List<AllowedSigners.AllowedEntry>> entries;

		internal State(Map<string, List<AllowedSigners.AllowedEntry>> entries) {
			this.entries = entries;
		}

		/// <returns>entries</returns>
		public Map<string, List<AllowedSigners.AllowedEntry>> Entries() {
			return entries;
		}

		public override bool Equals(object o) {
			if (!(o is AllowedSigners.State)) {
				return false;
			}
			AllowedSigners.State other = (AllowedSigners.State)o;
			return true && Objects.Equals(entries, other.entries);
		}

		public override int GetHashCode() {
			return Objects.Hash(entries);
		}

		public override string ToString() {
			return "State[" + "entries=" + entries + "]";
		}
	}

	private AllowedSigners.State state;

	public AllowedSigners(global::Sharpen.Path path) : base(path) {
		state = new AllowedSigners.State(new HashMap<string, List<AllowedSigners.AllowedEntry>>());
	}

	public string IsAllowed(PublicKey key, string @namespace, string name, Instant time) {
		AllowedSigners.State currentState = Refresh();
		PublicKey keyToCheck = key;
		if (key is IOpenSshCertificate certificate) {
			AllowedSigners.AllowedEntry entry = Find(currentState, certificate.CaPubKey, @namespace, name, time, Certificates);
			if (entry != null) {
				Collection<string> principals = certificate.Principals;
				if (principals.IsEmpty()) {
					// According to the OpenSSH documentation, a certificate
					// without principals is valid for anyone.
					//
					// See https://man.openbsd.org/ssh-keygen.1#CERTIFICATES .
					//
					// However, the same documentation also says that a name
					// must match both the entry's patterns and be listed in the
					// certificate's principals.
					//
					// See https://man.openbsd.org/ssh-keygen.1#ALLOWED_SIGNERS
					//
					// git/OpenSSH considers signatures made by such
					// certificates untrustworthy.
					string identities;
					if (!StringUtils.IsEmptyOrNull(name)) {
						// The name must have matched entry.identities.
						identities = name;
					}
					else {
						identities = Arrays.Stream<string>(entry.Identities()).Collect<string, object>(Collectors.Joining(Strings.Chars(",")));
						//$NON-NLS-1$
					}
					throw new VerificationException(false, MessageFormat.Format(SshdText.Get().signCertificateWithoutPrincipals, KeyUtils.GetFingerPrint(certificate.CaPubKey), identities));
				}
				if (!StringUtils.IsEmptyOrNull(name)) {
					if (!principals.Contains(name)) {
						throw new VerificationException(false, MessageFormat.Format(SshdText.Get().signCertificateNotForName, KeyUtils.GetFingerPrint(certificate.CaPubKey), name));
					}
					return name;
				}
				// Filter the principals listed in the certificate by
				// the patterns defined in the file.
				Set<string> filtered = new LinkedHashSet<string>();
				List<string> patterns = Arrays.AsList<string>(entry.Identities());
				foreach (string principal in principals) {
					if (OpenSshConfigFile.PatternMatch(patterns, principal)) {
						filtered.Add(principal);
					}
				}
				return filtered.Stream().Collect<string, object>(Collectors.Joining(Strings.Chars(",")));
				//$NON-NLS-1$
			}
			// Certificate not found. git/OpenSSH considers this untrustworthy,
			// even if the certified key itself might be listed.
			return null;
			// Alternative: go check for the certified key itself:
			// keyToCheck = certificate.getCertPubKey();
		}
		AllowedSigners.AllowedEntry entry_1 = Find(currentState, keyToCheck, @namespace, name, time, PlainKeys);
		if (entry_1 != null) {
			if (!StringUtils.IsEmptyOrNull(name)) {
				// The name must have matched entry.identities.
				return name;
			}
			// No name given, but we consider the key valid: report the
			// identities.
			return Arrays.Stream<string>(entry_1.Identities()).Collect<string, object>(Collectors.Joining(Strings.Chars(",")));
			//$NON-NLS-1$
		}
		return null;
	}

	private AllowedSigners.AllowedEntry Find(AllowedSigners.State current, PublicKey key, string @namespace, string name, Instant time, Predicate<AllowedSigners.AllowedEntry> filter) {
		string k = PublicKeyEntry.ToString(key);
		VerificationException v = null;
		List<AllowedSigners.AllowedEntry> candidates = current.Entries().Get(k);
		if (candidates == null) {
			return null;
		}
		foreach (AllowedSigners.AllowedEntry entry in candidates) {
			if (!filter.Test(entry)) {
				continue;
			}
			if (name != null && !OpenSshConfigFile.PatternMatch(Arrays.AsList<string>(entry.Identities()), name)) {
				continue;
			}
			if (entry.Namespaces() != null) {
				if (!OpenSshConfigFile.PatternMatch(Arrays.AsList<string>(entry.Namespaces()), @namespace)) {
					if (v == null) {
						v = new VerificationException(false, MessageFormat.Format(SshdText.Get().signWrongNamespace, KeyUtils.GetFingerPrint(key), @namespace));
					}
					continue;
				}
			}
			if (time != null) {
				if (entry.ValidAfter() != null && time.IsBefore(entry.ValidAfter())) {
					if (v == null) {
						v = new VerificationException(true, MessageFormat.Format(SshdText.Get().signKeyTooEarly, KeyUtils.GetFingerPrint(key)));
					}
					continue;
				}
				else if (entry.ValidBefore() != null && time.IsAfter(entry.ValidBefore())) {
					if (v == null) {
						v = new VerificationException(true, MessageFormat.Format(SshdText.Get().signKeyTooEarly, KeyUtils.GetFingerPrint(key)));
					}
					continue;
				}
			}
			return entry;
		}
		if (v != null) {
			throw v;
		}
		return null;
	}

	private AllowedSigners.State Refresh() {
		lock (this) {
			if (CheckReloadRequired()) {
				UpdateReloadAttributes();
				try {
					state = Reload(Path);
				}
				catch (NoSuchFileException e) {
					// File disappeared
					ResetReloadAttributes();
					state = new AllowedSigners.State(new HashMap<string, List<AllowedSigners.AllowedEntry>>());
				}
			}
			return state;
		}
	}

	private static AllowedSigners.State Reload(global::Sharpen.Path path) {
		Map<string, List<AllowedSigners.AllowedEntry>> entries = new HashMap<string, List<AllowedSigners.AllowedEntry>>();
		using (BufferedReader r = Files.NewBufferedReader(path, StandardCharsets.UTF_8))
		{
			string line;
			for (int lineNumber = 1; ; lineNumber++) {
				line = r.ReadLine();
				if (line == null) {
					break;
				}
				line = line.Strip();
				try {
					AllowedSigners.AllowedEntry entry = ParseLine(line);
					if (entry != null) {
						entries.ComputeIfAbsent(entry.Key(), new FunctionLambda<string, List<AllowedSigners.AllowedEntry>>((_) => new ArrayList<AllowedSigners.AllowedEntry>())).Add(entry);
					}
				}
				catch (System.IO.IOException e) {
					throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().signAllowedSignersFormatError, path, Integer.ToString(lineNumber), line), e);
				}
				catch (System.Exception e) when (Sharpen.Throwables.IsRuntime(e)) {
					throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().signAllowedSignersFormatError, path, Integer.ToString(lineNumber), line), e);
				}
			}
		}
		return new AllowedSigners.State(entries);
	}

	private static bool Matches(string src, string other, int offset) {
		return src.RegionMatches(true, offset, other, 0, other.Length);
	}

	// Things below have package visibility for testing.
	internal static AllowedSigners.AllowedEntry ParseLine(string line) {
		if (StringUtils.IsEmptyOrNull(line) || line[0] == '#') {
			return null;
		}
		int length = line.Length;
		if ((Matches(line, CertAuthority, 0) && CertAuthority.Length < length && Character.IsWhitespace(line[CertAuthority.Length])) || Matches(line, Namespaces, 0) || Matches(line, ValidAfter, 0) || Matches(line, ValidBefore, 0)) {
			throw new StreamCorruptedException(SshdText.Get().signAllowedSignersNoIdentities);
		}
		int i = 0;
		while (i < length && !Character.IsWhitespace(line[i])) {
			i++;
		}
		if (i >= length) {
			throw new StreamCorruptedException(SshdText.Get().signAllowedSignersLineFormat);
		}
		string[] identities = line.SubstringTo(0, i).SplitRegex(",");
		//$NON-NLS-1$
		if (Arrays.Stream<string>(identities).AnyMatch(new PredicateLambda<string>((a0_) => a0_.IsEmpty()))) {
			throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signAllowedSignersEmptyIdentity, line.SubstringTo(0, i)));
		}
		// Parse the options
		i++;
		bool isCA = false;
		List<string> namespaces = null;
		Instant validAfter = null;
		Instant validBefore = null;
		while (i < length) {
			// Skip whitespace
			if (Character.IsSpaceChar(line[i])) {
				i++;
				continue;
			}
			if (Matches(line, CertAuthority, i)) {
				i += CertAuthority.Length;
				isCA = true;
				if (!Character.IsWhitespace(line[i])) {
					throw new StreamCorruptedException(SshdText.Get().signAllowedSignersCertAuthorityError);
				}
				i++;
			}
			else if (Matches(line, Namespaces, i)) {
				if (namespaces != null) {
					throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signAllowedSignersMultiple, Namespaces));
				}
				i += Namespaces.Length;
				AllowedSigners.Dequoted parsed = Dequote(line, i);
				i = parsed.After();
				string ns = parsed.Value();
				string[] items = ns.SplitRegex(",");
				//$NON-NLS-1$
				namespaces = new ArrayList<string>(items.Length);
				for (int j = 0; j < items.Length; j++) {
					string n = items[j].Strip();
					if (!n.IsEmpty()) {
						namespaces.Add(n);
					}
				}
				if (namespaces.IsEmpty()) {
					throw new StreamCorruptedException(SshdText.Get().signAllowedSignersEmptyNamespaces);
				}
			}
			else if (Matches(line, ValidAfter, i)) {
				if (validAfter != null) {
					throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signAllowedSignersMultiple, ValidAfter));
				}
				i += ValidAfter.Length;
				AllowedSigners.Dequoted parsed = Dequote(line, i);
				i = parsed.After();
				validAfter = ParseDate(parsed.Value());
			}
			else if (Matches(line, ValidBefore, i)) {
				if (validBefore != null) {
					throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signAllowedSignersMultiple, ValidBefore));
				}
				i += ValidBefore.Length;
				AllowedSigners.Dequoted parsed = Dequote(line, i);
				i = parsed.After();
				validBefore = ParseDate(parsed.Value());
			}
			else {
				break;
			}
		}
		// Now we should be at the key
		string key = ParsePublicKey(line, i);
		return new AllowedSigners.AllowedEntry(identities, isCA, namespaces == null ? null : namespaces.ToArray<string>(new string[0]), validAfter, validBefore, key);
	}

	internal static string ParsePublicKey(string s, int from) {
		int i = from;
		int length = s.Length;
		while (i < length && Character.IsWhitespace(s[i])) {
			i++;
		}
		if (i >= length) {
			throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signAllowedSignersPublicKeyParsing, s.Substring(from)));
		}
		int start = i;
		while (i < length && !Character.IsWhitespace(s[i])) {
			i++;
		}
		if (i >= length) {
			throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signAllowedSignersPublicKeyParsing, s.Substring(start)));
		}
		int endOfKeyType = i;
		i = endOfKeyType + 1;
		while (i < length && Character.IsWhitespace(s[i])) {
			i++;
		}
		int startOfKey = i;
		while (i < length && !Character.IsWhitespace(s[i])) {
			i++;
		}
		if (i == startOfKey) {
			throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signAllowedSignersPublicKeyParsing, s.Substring(start)));
		}
		string keyType = s.SubstringTo(start, endOfKeyType);
		string key = s.SubstringTo(startOfKey, i);
		if (!key.StartsWithOrdinal("AAAA")) {
			//$NON-NLS-1$
			// base64 encoded SSH keys always start with four 'A's.
			throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signAllowedSignersPublicKeyParsing, s.Substring(start)));
		}
		return keyType + ' ' + s.SubstringTo(startOfKey, i);
	}

	internal static Instant ParseDate(string input) {
		// Allowed formats are YYYYMMDD[Z] or YYYYMMDDHHMM[SS][Z]. If 'Z', it's
		// UTC, otherwise local time.
		string timeSpec = input;
		int length = input.Length;
		if (length < 8) {
			throw new System.ArgumentException(MessageFormat.Format(SshdText.Get().signAllowedSignersInvalidDate, input));
		}
		bool isUTC = false;
		if (timeSpec[length - 1] == 'Z') {
			isUTC = true;
			timeSpec = timeSpec.SubstringTo(0, length - 1);
		}
		LocalDateTime time;
		TemporalAccessor temporalAccessor = SshDateFormat.ParseBest(Strings.Chars(timeSpec), new TemporalQueryLambda<object>((a0_) => LocalDateTime.From(a0_)), new TemporalQueryLambda<object>((a0_) => LocalDate.From(a0_)));
		if (temporalAccessor is LocalDateTime) {
			time = (LocalDateTime)temporalAccessor;
		}
		else {
			time = ((LocalDate)temporalAccessor).AtStartOfDay();
		}
		if (isUTC) {
			return time.AtOffset(ZoneOffset.UTC).ToInstant();
		}
		ZoneId tz = SystemReader.GetInstance().TimeZoneId;
		return ((ChronoZonedDateTime<LocalDate>)time.AtZone(tz)).ToInstant();
	}

	// OpenSSH uses the backslash *only* to quote the double-quote.
	internal static AllowedSigners.Dequoted Dequote(string line, int from) {
		int length = line.Length;
		int i = from;
		if (line[i] == '"') {
			bool quoted = false;
			i++;
			StringBuilder b = new StringBuilder();
			while (i < length) {
				char ch = line[i];
				if (ch == '"') {
					if (quoted) {
						b.Append(ch);
						quoted = false;
					}
					else {
						break;
					}
				}
				else if (ch == '\\') {
					quoted = true;
				}
				else {
					if (quoted) {
						b.Append('\\');
					}
					b.Append(ch);
					quoted = false;
				}
				i++;
			}
			if (i >= length) {
				throw new System.ArgumentException(SshdText.Get().signAllowedSignersUnterminatedQuote);
			}
			return new AllowedSigners.Dequoted(b.ToString(), i + 1);
		}
		while (i < length && !Character.IsWhitespace(line[i])) {
			i++;
		}
		return new AllowedSigners.Dequoted(line.SubstringTo(from, i), i);
	}

	internal sealed class Dequoted {
		internal readonly string value;

		internal readonly int after;

		internal Dequoted(string value, int after) {
			this.value = value;
			this.after = after;
		}

		/// <returns>value</returns>
		public string Value() {
			return value;
		}

		/// <returns>after</returns>
		public int After() {
			return after;
		}

		public override bool Equals(object o) {
			if (!(o is AllowedSigners.Dequoted)) {
				return false;
			}
			AllowedSigners.Dequoted other = (AllowedSigners.Dequoted)o;
			return true && Objects.Equals(value, other.value) && Objects.Equals(after, other.after);
		}

		public override int GetHashCode() {
			return Objects.Hash(value, after);
		}

		public override string ToString() {
			return "Dequoted[" + "value=" + value + ", after=" + after + "]";
		}
	}
}
