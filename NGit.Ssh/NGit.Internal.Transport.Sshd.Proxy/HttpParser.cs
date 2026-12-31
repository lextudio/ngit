/*
 * Copyright (C) 2018, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd.Proxy;

using Sharpen;
using HttpSupport = NGit.Util.HttpSupport;

/// <summary>
/// A basic parser for HTTP response headers. Handles status lines and
/// authentication headers (WWW-Authenticate, Proxy-Authenticate).
/// </summary>
/// <seealso href="https://tools.ietf.org/html/rfc7230"/>
/// <seealso href="https://tools.ietf.org/html/rfc7235"/>
public sealed class HttpParser {
	/// <summary>An exception indicating some problem parsing HTPP headers.</summary>
	public class ParseException : System.Exception {
		/// <summary>Creates a new <see cref="HttpParser.ParseException"/> without cause.</summary>
		public ParseException() {
		}

		/// <summary>Creates a new <see cref="HttpParser.ParseException"/> with the given <c>cause</c>.</summary>
		/// <param name="cause">
		/// <c>Throwable</c> that caused this exception, or
		///            <c>null</c> if none
		/// </param>
		public ParseException(System.Exception cause) : base(Throwables.TextOf(cause), cause) {
		}
	}

	private HttpParser() {
		// No instantiation
	}

	/// <summary>Parse a HTTP response status line.</summary>
	/// <param name="line">to parse</param>
	/// <returns>the <see cref="StatusLine"/></returns>
	/// <exception cref="HttpParser.ParseException">if the line cannot be parsed or has the wrong HTTP version</exception>
	public static StatusLine ParseStatusLine(string line) {
		// Format is HTTP/<version> Code Reason
		int firstBlank = line.IndexOfOrdinal(' ');
		if (firstBlank < 0) {
			throw new HttpParser.ParseException();
		}
		int secondBlank = line.IndexOfOrdinal(' ', firstBlank + 1);
		if (secondBlank < 0) {
			// Accept the line even if the (according to RFC 2616 mandatory)
			// reason is missing.
			secondBlank = line.Length;
		}
		int resultCode;
		try {
			resultCode = Integer.ParseUnsignedInt(line.SubstringTo(firstBlank + 1, secondBlank));
		}
		catch (NumberFormatException e) {
			throw new HttpParser.ParseException(e);
		}
		// Again, accept even if the reason is missing
		string reason = "";
		//$NON-NLS-1$
		if (secondBlank < line.Length) {
			reason = line.Substring(secondBlank + 1);
		}
		return new StatusLine(line.SubstringTo(0, firstBlank), resultCode, reason);
	}

	/// <summary>
	/// Extract the authentication headers from the header lines. It is assumed
	/// that the first element in <c>reply</c> is the raw status line as
	/// received from the server. It is skipped. Line processing stops on the
	/// first empty line thereafter.
	/// </summary>
	/// <param name="reply">The complete (header) lines of the HTTP response</param>
	/// <param name="authenticationHeader">to look for (including the terminating ':'!)</param>
	/// <returns>a list of <see cref="AuthenticationChallenge"/>s found.</returns>
	public static List<AuthenticationChallenge> GetAuthenticationHeaders(List<string> reply, string authenticationHeader) {
		List<AuthenticationChallenge> challenges = new ArrayList<AuthenticationChallenge>();
		Iterator<string> lines = reply.Iterator();
		// We know we have at least one line. Skip the response line.
		lines.Next();
		StringBuilder value = null;
		while (lines.HasNext()) {
			string line = lines.Next();
			if (line.IsEmpty()) {
				break;
			}
			if (Character.IsWhitespace(line[0])) {
				// Continuation line.
				if (value == null) {
					// Skip if we have no current value
					continue;
				}
				// Skip leading whitespace
				int i = SkipWhiteSpace(line, 1);
				value.Append(' ').Append(Strings.Chars(line), i, line.Length);
				continue;
			}
			if (value != null) {
				ParseChallenges(challenges, value.ToString());
				value = null;
			}
			int firstColon = line.IndexOfOrdinal(':');
			if (firstColon > 0 && authenticationHeader.EqualsIgnoreCase(line.SubstringTo(0, firstColon + 1))) {
				value = new StringBuilder(line.Substring(firstColon + 1));
			}
		}
		if (value != null) {
			ParseChallenges(challenges, value.ToString());
		}
		return challenges;
	}

	private static void ParseChallenges(List<AuthenticationChallenge> challenges, string header) {
		// Comma-separated list of challenges, each itself a scheme name
		// followed optionally by either: a comma-separated list of key=value
		// pairs, where the value may be a quoted string with backslash escapes,
		// or a single token value, which itself may end in zero or more '='
		// characters. Ugh.
		int length = header.Length;
		for (int i = 0; i < length; ) {
			int start = SkipWhiteSpace(header, i);
			int end = HttpSupport.ScanToken(header, start);
			if (end <= start) {
				break;
			}
			AuthenticationChallenge challenge = new AuthenticationChallenge(header.SubstringTo(start, end));
			challenges.Add(challenge);
			i = ParseChallenge(challenge, header, end);
		}
	}

	private static int ParseChallenge(AuthenticationChallenge challenge, string header, int from) {
		int length = header.Length;
		bool first = true;
		for (int start = from; start <= length; first = false) {
			// Now we have either a single token, which may end in zero or more
			// equal signs, or a comma-separated list of key=value pairs (with
			// optional legacy whitespace around the equals sign), where the
			// value can be either a token or a quoted string.
			start = SkipWhiteSpace(header, start);
			int end = HttpSupport.ScanToken(header, start);
			if (end == start) {
				// Nothing found. Either at end or on a comma.
				if (start < header.Length && header[start] == ',') {
					return start + 1;
				}
				return start;
			}
			int next = SkipWhiteSpace(header, end);
			// Comma, or equals sign, or end of string
			if (next >= length || header[next] != '=') {
				if (first) {
					// It must be a token
					challenge.SetToken(header.SubstringTo(start, end));
					if (next < length && header[next] == ',') {
						next++;
					}
					return next;
				}
				// This token must be the name of the next authentication
				// scheme.
				return start;
			}
			int nextStart = SkipWhiteSpace(header, next + 1);
			if (nextStart >= length) {
				if (next == end) {
					// '=' immediately after the key, no value: key must be the
					// token, and the equals sign is part of the token
					challenge.SetToken(header.SubstringTo(start, end + 1));
				}
				else {
					// Key without value...
					challenge.AddArgument(header.SubstringTo(start, end), null);
				}
				return nextStart;
			}
			if (nextStart == end + 1 && header[nextStart] == '=') {
				// More than one equals sign: must be the single token.
				end = nextStart + 1;
				while (end < length && header[end] == '=') {
					end++;
				}
				challenge.SetToken(header.SubstringTo(start, end));
				end = SkipWhiteSpace(header, end);
				if (end < length && header[end] == ',') {
					end++;
				}
				return end;
			}
			if (header[nextStart] == ',') {
				if (next == end) {
					// '=' immediately after the key, no value: key must be the
					// token, and the equals sign is part of the token
					challenge.SetToken(header.SubstringTo(start, end + 1));
					return nextStart + 1;
				}
				// Key without value...
				challenge.AddArgument(header.SubstringTo(start, end), null);
				start = nextStart + 1;
			}
			else {
				if (header[nextStart] == '"') {
					int[] nextEnd = new int[] { nextStart + 1 };
					string value = ScanQuotedString(header, nextStart + 1, nextEnd);
					challenge.AddArgument(header.SubstringTo(start, end), value);
					start = nextEnd[0];
				}
				else {
					int nextEnd = HttpSupport.ScanToken(header, nextStart);
					challenge.AddArgument(header.SubstringTo(start, end), header.SubstringTo(nextStart, nextEnd));
					start = nextEnd;
				}
				start = SkipWhiteSpace(header, start);
				if (start < length && header[start] == ',') {
					start++;
				}
			}
		}
		return length;
	}

	private static int SkipWhiteSpace(string header, int i) {
		int length = header.Length;
		while (i < length && Character.IsWhitespace(header[i])) {
			i++;
		}
		return i;
	}

	private static string ScanQuotedString(string header, int from, int[] to) {
		StringBuilder result = new StringBuilder();
		int length = header.Length;
		bool quoted = false;
		int i = from;
		while (i < length) {
			char c = header[i++];
			if (quoted) {
				result.Append(c);
				quoted = false;
			}
			else if (c == '\\') {
				quoted = true;
			}
			else if (c == '"') {
				break;
			}
			else {
				result.Append(c);
			}
		}
		to[0] = i;
		return result.ToString();
	}
}
