/*
 * Copyright (C) 2009, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using RawParseUtils = NGit.Util.RawParseUtils;

/*
 * Single line at the end of a message, such as a "Signed-off-by: someone".
 * <p>
 * These footer lines tend to be used to represent additional information about
 * a commit, like the path it followed through reviewers before finally being
 * accepted into the project's main repository as an immutable commit.
 *
 * @see RevCommit#getFooterLines()
 */
public sealed class FooterLine {
	private readonly byte[] buffer;

	private readonly Charset enc;

	private readonly int keyStart;

	private readonly int keyEnd;

	private readonly int valStart;

	private readonly int valEnd;

	internal FooterLine(byte[] b, Charset e, int ks, int ke, int vs, int ve) {
		buffer = b;
		enc = e;
		keyStart = ks;
		keyEnd = ke;
		valStart = vs;
		valEnd = ve;
	}

	/*
	 * Extract the footer lines from the given message.
	 *
	 * @param str
	 *            the message to extract footers from.
	 * @return ordered list of footer lines; empty list if no footers found.
	 * @see RevCommit#getFooterLines()
	 * @since 6.7
	 */
	public static List<FooterLine> FromMessage(string str) {
		return FromMessage(str.GetBytes());
	}

	/*
	 * Extract the footer lines from the given message.
	 *
	 * @param raw
	 *            the raw message to extract footers from.
	 * @return ordered list of footer lines; empty list if no footers found.
	 * @see RevCommit#getFooterLines()
	 * @since 6.7
	 */
	public static List<FooterLine> FromMessage(byte[] raw) {
		// Find the end of the last paragraph.
		int parEnd = raw.Length;
		for (; parEnd > 0 && (raw[parEnd - 1] == '\n' || raw[parEnd - 1] == ' '); --parEnd) {
			// empty
		}
		// The first non-header line is never a footer.
		int msgB = RawParseUtils.NextLfSkippingSplitLines(raw, RawParseUtils.HasAnyKnownHeaders(raw) ? RawParseUtils.CommitMessage(raw, 0) : 0);
		ArrayList<FooterLine> r = new ArrayList<FooterLine>(4);
		Charset enc = RawParseUtils.GuessEncoding(raw);
		// Search for the beginning of last paragraph
		int parStart = parEnd;
		for (; parStart > msgB; --parStart) {
			if (parStart < 2) {
				// Too close to beginning: this is not a raw message
				parStart = 0;
				break;
			}
			if (raw[parStart - 1] == '\n' && raw[parStart - 2] == '\n') {
				break;
			}
		}
		for (int ptr = parStart; ptr < parEnd; ) {
			int keyStart = ptr;
			int keyEnd = RawParseUtils.EndOfFooterLineKey(raw, ptr);
			if (keyEnd < 0) {
				// Not a well-formed footer line, skip it.
				ptr = RawParseUtils.NextLF(raw, ptr);
				continue;
			}
			// Skip over the ': *' at the end of the key before the value.
			int valStart;
			int valEnd;
			for (valStart = keyEnd + 1; valStart < raw.Length && raw[valStart] == ' '; ++valStart) {
				// empty
			}
			for (ptr = valStart; ; ) {
				ptr = RawParseUtils.NextLF(raw, ptr);
				// Next line starts with whitespace for a multiline footer.
				if (ptr == raw.Length || raw[ptr] != ' ') {
					valEnd = raw[ptr - 1] == '\n' ? ptr - 1 : ptr;
					break;
				}
			}
			if (keyStart == msgB) {
				// Fist line cannot be a footer
				continue;
			}
			r.Add(new FooterLine(raw, enc, keyStart, keyEnd, valStart, valEnd));
		}
		return r;
	}

	/*
	 * Get the values of all footer lines with the given key.
	 *
	 * @param footers
	 *            list of footers to find the values in.
	 * @param keyName
	 *            footer key to find values of, case-insensitive.
	 * @return values of footers with key of {@code keyName}, ordered by their
	 *         order of appearance. Duplicates may be returned if the same
	 *         footer appeared more than once. Empty list if no footers appear
	 *         with the specified key, or there are no footers at all.
	 * @see #fromMessage
	 * @since 6.7
	 */
	public static List<string> GetValues(List<FooterLine> footers, string keyName) {
		return GetValues(footers, new FooterKey(keyName));
	}

	/*
	 * Get the values of all footer lines with the given key.
	 *
	 * @param footers
	 *            list of footers to find the values in.
	 * @param key
	 *            footer key to find values of, case-insensitive.
	 * @return values of footers with key of {@code keyName}, ordered by their
	 *         order of appearance. Duplicates may be returned if the same
	 *         footer appeared more than once. Empty list if no footers appear
	 *         with the specified key, or there are no footers at all.
	 * @see #fromMessage
	 * @since 6.7
	 */
	public static List<string> GetValues(List<FooterLine> footers, FooterKey key) {
		if (footers.IsEmpty()) {
			return Collections.EmptyList<string>();
		}
		ArrayList<string> r = new ArrayList<string>(footers.Size());
		foreach (FooterLine f in footers) {
			if (f.Matches(key)) {
				r.Add(f.GetValue());
			}
		}
		return r;
	}

	/*
	 * Whether keys match
	 *
	 * @param key
	 *            key to test this line's key name against.
	 * @return true if {@code key.getName().equalsIgnorecase(getKey())}.
	 */
	public bool Matches(FooterKey key) {
		byte[] kRaw = key.raw;
		int len = kRaw.Length;
		int bPtr = keyStart;
		if (keyEnd - bPtr != len) {
			return false;
		}
		for (int kPtr = 0; kPtr < len; ) {
			byte b = buffer[bPtr++];
			if ('A' <= (sbyte)b && (sbyte)b <= 'Z') {
				b += unchecked((byte)('a' - 'A'));
			}
			if (b != kRaw[kPtr++]) {
				return false;
			}
		}
		return true;
	}

	/*
	 * Get key name of this footer.
	 *
	 * @return key name of this footer; that is the text before the ":" on the
	 *         line footer's line. The text is decoded according to the commit's
	 *         specified (or assumed) character encoding.
	 */
	public string GetKey() {
		return RawParseUtils.Decode(enc, buffer, keyStart, keyEnd);
	}

	/*
	 * Get value of this footer.
	 *
	 * @return value of this footer; that is the text after the ":" and any
	 *         leading whitespace has been skipped. May be the empty string if
	 *         the footer has no value (line ended with ":"). The text is
	 *         decoded according to the commit's specified (or assumed)
	 *         character encoding.
	 */
	public string GetValue() {
		return RawParseUtils.Decode(enc, buffer, valStart, valEnd).ReplaceAll("\n +", " ");
		//$NON-NLS-1$ //$NON-NLS-2$
	}

	/*
	 * Extract the email address (if present) from the footer.
	 * <p>
	 * If there is an email address looking string inside of angle brackets
	 * (e.g. "&lt;a@b&gt;"), the return value is the part extracted from inside the
	 * brackets. If no brackets are found, then {@link #getValue()} is returned
	 * if the value contains an '@' sign. Otherwise, null.
	 *
	 * @return email address appearing in the value of this footer, or null.
	 */
	public string GetEmailAddress() {
		int lt = RawParseUtils.NextLF(buffer, valStart, '<');
		if (valEnd <= lt) {
			int at = RawParseUtils.NextLF(buffer, valStart, '@');
			if (valStart < at && at < valEnd) {
				return GetValue();
			}
			return null;
		}
		int gt = RawParseUtils.NextLF(buffer, lt, '>');
		if (valEnd < gt) {
			return null;
		}
		return RawParseUtils.Decode(enc, buffer, lt, gt - 1);
	}

	/*
	 * @return start offset of the footer relative to the original raw message
	 *         byte buffer
	 *
	 * @see #fromMessage(byte[])
	 * @since 6.9
	 */
	public int GetStartOffset() {
		return keyStart;
	}

	/*
	 * @return end offset of the footer relative to the original raw message
	 *         byte buffer
	 *
	 * @see #fromMessage(byte[])
	 * @since 6.9
	 */
	public int GetEndOffset() {
		return valEnd;
	}

	public override string ToString() {
		return GetKey() + ": " + GetValue();
		//$NON-NLS-1$
	}
}
