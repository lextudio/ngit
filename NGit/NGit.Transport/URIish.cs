/*
 * Copyright (C) 2009, Mykola Nikishov <mn@mn.com.ua>
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2010, Christian Halstrick <christian.halstrick@sap.com>
 * Copyright (C) 2013, Robin Stocker <robin@nibor.org>
 * Copyright (C) 2015, Patrick Steinhardt <ps@pks.im> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using RawParseUtils = NGit.Util.RawParseUtils;
using References = NGit.Util.References;
using StringUtils = NGit.Util.StringUtils;

/*
 * This URI like construct used for referencing Git archives over the net, as
 * well as locally stored archives. It is similar to RFC 2396 URI's, but also
 * support SCP and the malformed file://&lt;path&gt; syntax (as opposed to the correct
 * file:&lt;path&gt; syntax.
 */
public class URIish {
	/*
	 * Part of a pattern which matches the scheme part (git, http, ...) of an
	 * URI. Defines one capturing group containing the scheme without the
	 * trailing colon and slashes
	 */
	private const string SCHEME_P = "([a-z][a-z0-9+-]+)://";

	//$NON-NLS-1$
	/*
	 * Part of a pattern which matches the optional user/password part (e.g.
	 * root:pwd@ in git://root:pwd@host.xyz/a.git) of URIs. Defines two
	 * capturing groups: the first containing the user and the second containing
	 * the password
	 */
	private const string OPT_USER_PWD_P = "(?:([^/:]+)(?::([^\\\\/]+))?@)?";

	//$NON-NLS-1$
	/*
	 * Part of a pattern which matches the host part of URIs. Defines one
	 * capturing group containing the host name.
	 */
	private const string HOST_P = "((?:[^\\\\/:]+)|(?:\\[[0-9a-f:]+\\]))";

	//$NON-NLS-1$
	/*
	 * Part of a pattern which matches the optional port part of URIs. Defines
	 * one capturing group containing the port without the preceding colon.
	 */
	private const string OPT_PORT_P = "(?::(\\d*))?";

	//$NON-NLS-1$
	/*
	 * Part of a pattern which matches the ~username part (e.g. /~root in
	 * git://host.xyz/~root/a.git) of URIs. Defines no capturing group.
	 */
	private const string USER_HOME_P = "(?:/~(?:[^\\\\/]+))";

	//$NON-NLS-1$
	/*
	 * Part of a pattern which matches the optional drive letter in paths (e.g.
	 * D: in file:///D:/a.txt). Defines no capturing group.
	 */
	private const string OPT_DRIVE_LETTER_P = "(?:[A-Za-z]:)?";

	//$NON-NLS-1$
	/*
	 * Part of a pattern which matches a relative path. Relative paths don't
	 * start with slash or drive letters. Defines no capturing group.
	 */
	private const string RELATIVE_PATH_P = "(?:(?:[^\\\\/]+[\\\\/]+)*+[^\\\\/]*)";

	//$NON-NLS-1$
	/*
	 * Part of a pattern which matches a relative or absolute path. Defines no
	 * capturing group.
	 */
	private const string PATH_P = "((?:[A-Za-z]:)?[\\\\/]?(?:(?:[^\\\\/]+[\\\\/]+)*+[^\\\\/]*))";

	//$NON-NLS-1$
	/*
	 * A pattern matching standard URI: <br>
	 * <code>scheme "://" user_password? hostname? portnumber? path</code>
	 */
	private static readonly Pattern FULL_URI;

	//$NON-NLS-1$
	/*
	 * A pattern matching the reference to a local file. This may be an absolute
	 * path (maybe even containing windows drive-letters) or a relative path.
	 */
	private static readonly Pattern LOCAL_FILE;

	//$NON-NLS-1$
	/*
	 * A pattern matching a URI for the scheme 'file' which has only ':/' as
	 * separator between scheme and path. Standard file URIs have '://' as
	 * separator, but java.io.File.toURI() constructs those URIs.
	 */
	private static readonly Pattern SINGLE_SLASH_FILE_URI;

	//$NON-NLS-1$
	/*
	 * A pattern matching a SCP URI's of the form user@host:path/to/repo.git
	 */
	private static readonly Pattern RELATIVE_SCP_URI;

	//$NON-NLS-1$
	/*
	 * A pattern matching a SCP URI's of the form user@host:/path/to/repo.git
	 */
	private static readonly Pattern ABSOLUTE_SCP_URI;

	//$NON-NLS-1$
	private string scheme;

	private string path;

	private string rawPath;

	private string user;

	private string pass;

	private int port = -1;

	private string host;

	/*
	 * Parse and construct an {@link org.eclipse.jgit.transport.URIish} from a
	 * string
	 *
	 * @param s
	 *            a {@link java.lang.String} object.
	 * @throws java.net.URISyntaxException
	 *             if {@code s} was null or couldn't be parsed
	 */
	public URIish(string s) {
		if (StringUtils.IsEmptyOrNull(s)) {
			throw new URISyntaxException("The uri was empty or null", JGitText.Get().cannotParseGitURIish);
		}
		Matcher matcher = SINGLE_SLASH_FILE_URI.Matcher(Strings.Chars(s));
		if (matcher.Matches()) {
			scheme = matcher.Group(1);
			rawPath = CleanLeadingSlashes(matcher.Group(2), scheme);
			path = Unescape(rawPath);
			return;
		}
		matcher = FULL_URI.Matcher(Strings.Chars(s));
		if (matcher.Matches()) {
			scheme = matcher.Group(1);
			user = Unescape(matcher.Group(2));
			pass = Unescape(matcher.Group(3));
			// empty ports are in general allowed, except for URLs like
			// file://D:/path for which it is more desirable to parse with
			// host=null and path=D:/path
			string portString = matcher.Group(5);
			if ("file".Equals(scheme) && "".Equals(portString)) {
				//$NON-NLS-1$ //$NON-NLS-2$
				rawPath = CleanLeadingSlashes(N2e(matcher.Group(4)) + ":" + portString + N2e(matcher.Group(6)) + N2e(matcher.Group(7)), scheme);
			}
			else {
				host = Unescape(matcher.Group(4));
				if (portString != null && portString.Length > 0) {
					port = Integer.ParseInt(portString);
				}
				rawPath = CleanLeadingSlashes(N2e(matcher.Group(6)) + N2e(matcher.Group(7)), scheme);
			}
			path = Unescape(rawPath);
			return;
		}
		matcher = RELATIVE_SCP_URI.Matcher(Strings.Chars(s));
		if (matcher.Matches()) {
			user = matcher.Group(1);
			pass = matcher.Group(2);
			host = matcher.Group(3);
			rawPath = matcher.Group(4);
			path = rawPath;
			return;
		}
		matcher = ABSOLUTE_SCP_URI.Matcher(Strings.Chars(s));
		if (matcher.Matches()) {
			user = matcher.Group(1);
			pass = matcher.Group(2);
			host = matcher.Group(3);
			rawPath = matcher.Group(4);
			path = rawPath;
			return;
		}
		matcher = LOCAL_FILE.Matcher(Strings.Chars(s));
		if (matcher.Matches()) {
			rawPath = matcher.Group(1);
			path = rawPath;
			return;
		}
		throw new URISyntaxException(s, JGitText.Get().cannotParseGitURIish);
	}

	/*
	 * Construct a URIish from a standard URL.
	 *
	 * @param u
	 *            the source URL to convert from.
	 */
	public URIish(URL u) {
		scheme = u.GetProtocol();
		path = u.GetPath();
		path = CleanLeadingSlashes(path, scheme);
		try {
			rawPath = u.ToURI().GetRawPath();
			rawPath = CleanLeadingSlashes(rawPath, scheme);
		}
		catch (URISyntaxException e) {
			throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
			// Impossible
		}
		string ui = u.GetUserInfo();
		if (ui != null) {
			int d = ui.IndexOfOrdinal(':');
			user = d < 0 ? ui : ui.SubstringTo(0, d);
			pass = d < 0 ? null : ui.Substring(d + 1);
		}
		port = u.GetPort();
		host = u.GetHost();
	}

	/*
	 * Create an empty, non-configured URI.
	 */
	public URIish() {
		// Configure nothing.
	}

	private URIish(URIish u) {
		this.scheme = u.scheme;
		this.rawPath = u.rawPath;
		this.path = u.path;
		this.user = u.user;
		this.pass = u.pass;
		this.port = u.port;
		this.host = u.host;
	}

	private static int ParseHexByte(byte c1, byte c2) {
		return ((RawParseUtils.ParseHexInt4(c1) << 4) | RawParseUtils.ParseHexInt4(c2));
	}

	private static string Unescape(string s) {
		if (s == null) {
			return null;
		}
		if (s.IndexOfOrdinal('%') < 0) {
			return s;
		}
		byte[] bytes = s.GetBytes(StandardCharsets.UTF_8);
		byte[] os = new byte[bytes.Length];
		int j = 0;
		for (int i = 0; i < bytes.Length; ++i) {
			byte c = bytes[i];
			if (c == '%') {
				if (i + 2 >= bytes.Length) {
					throw new URISyntaxException(s, JGitText.Get().cannotParseGitURIish);
				}
				byte c1 = bytes[i + 1];
				byte c2 = bytes[i + 2];
				int val;
				try {
					val = ParseHexByte(c1, c2);
				}
				catch (System.IndexOutOfRangeException e) {
					URISyntaxException use = new URISyntaxException(s, JGitText.Get().cannotParseGitURIish);
					use.InitCause(e);
					throw use;
				}
				os[j++] = (byte)val;
				i += 2;
			}
			else {
				os[j++] = c;
			}
		}
		return RawParseUtils.Decode(os, 0, j);
	}

	private static readonly BitSet reservedChars;

	/*
	 * Escape unprintable characters optionally URI-reserved characters
	 *
	 * @param s
	 *            The Java String to encode (may contain any character)
	 * @param escapeReservedChars
	 *            true to escape URI reserved characters
	 * @param encodeNonAscii
	 *            encode any non-ASCII characters
	 * @return a URI-encoded string
	 */
	private static string Escape(string s, bool escapeReservedChars, bool encodeNonAscii) {
		if (s == null) {
			return null;
		}
		ByteArrayOutputStream os = new ByteArrayOutputStream(s.Length);
		byte[] bytes = s.GetBytes(StandardCharsets.UTF_8);
		foreach (byte c in bytes) {
			int b = c & 0xFF;
			if (b <= 32 || (encodeNonAscii && b > 127) || b == '%' || (escapeReservedChars && reservedChars.Get(b))) {
				os.Write('%');
				byte[] tmp = Constants.EncodeASCII(Strings.Format("%02x", Integer.ValueOf(b)));
				os.Write((sbyte)tmp[0]);
				os.Write((sbyte)tmp[1]);
			}
			else {
				os.Write(b);
			}
		}
		byte[] buf = os.ToByteArray();
		return RawParseUtils.Decode(buf, 0, buf.Length);
	}

	private string N2e(string s) {
		return s == null ? "" : s;
		//$NON-NLS-1$
	}

	// takes care to cut of a leading slash if a windows drive letter or a
	// user-home-dir specifications are
	private string CleanLeadingSlashes(string p, string s) {
		if (p.Length >= 3 && p[0] == '/' && p[2] == ':' && ((p[1] >= 'A' && p[1] <= 'Z') || (p[1] >= 'a' && p[1] <= 'z'))) {
			return p.Substring(1);
		}
		else if (s != null && p.Length >= 2 && p[0] == '/' && p[1] == '~') {
			return p.Substring(1);
		}
		else {
			return p;
		}
	}

	/*
	 * Whether this URI references a repository on another system.
	 *
	 * @return true if this URI references a repository on another system.
	 */
	public virtual bool IsRemote() {
		return GetHost() != null;
	}

	/*
	 * Get host name part.
	 *
	 * @return host name part or null
	 */
	public virtual string GetHost() {
		return host;
	}

	/*
	 * Return a new URI matching this one, but with a different host.
	 *
	 * @param n
	 *            the new value for host.
	 * @return a new URI with the updated value.
	 */
	public virtual URIish SetHost(string n) {
		URIish r = new URIish(this);
		r.host = n;
		return r;
	}

	/*
	 * Get protocol name
	 *
	 * @return protocol name or null for local references
	 */
	public virtual string GetScheme() {
		return scheme;
	}

	/*
	 * Return a new URI matching this one, but with a different scheme.
	 *
	 * @param n
	 *            the new value for scheme.
	 * @return a new URI with the updated value.
	 */
	public virtual URIish SetScheme(string n) {
		URIish r = new URIish(this);
		r.scheme = n;
		return r;
	}

	/*
	 * Get path name component
	 *
	 * @return path name component
	 */
	public virtual string GetPath() {
		return path;
	}

	/*
	 * Get path name component
	 *
	 * @return path name component
	 */
	public virtual string GetRawPath() {
		return rawPath;
	}

	/*
	 * Return a new URI matching this one, but with a different path.
	 *
	 * @param n
	 *            the new value for path.
	 * @return a new URI with the updated value.
	 */
	public virtual URIish SetPath(string n) {
		URIish r = new URIish(this);
		r.path = n;
		r.rawPath = n;
		return r;
	}

	/*
	 * Return a new URI matching this one, but with a different (raw) path.
	 *
	 * @param n
	 *            the new value for path.
	 * @return a new URI with the updated value.
	 * @throws java.net.URISyntaxException
	 *             if URI couldn't be parsed from String
	 */
	public virtual URIish SetRawPath(string n) {
		URIish r = new URIish(this);
		r.path = Unescape(n);
		r.rawPath = n;
		return r;
	}

	/*
	 * Get user name requested for transfer
	 *
	 * @return user name requested for transfer or null
	 */
	public virtual string GetUser() {
		return user;
	}

	/*
	 * Return a new URI matching this one, but with a different user.
	 *
	 * @param n
	 *            the new value for user.
	 * @return a new URI with the updated value.
	 */
	public virtual URIish SetUser(string n) {
		URIish r = new URIish(this);
		r.user = n;
		return r;
	}

	/*
	 * Get password requested for transfer
	 *
	 * @return password requested for transfer or null
	 */
	public virtual string GetPass() {
		return pass;
	}

	/*
	 * Return a new URI matching this one, but with a different password.
	 *
	 * @param n
	 *            the new value for password.
	 * @return a new URI with the updated value.
	 */
	public virtual URIish SetPass(string n) {
		URIish r = new URIish(this);
		r.pass = n;
		return r;
	}

	/*
	 * Get port number requested for transfer or -1 if not explicit
	 *
	 * @return port number requested for transfer or -1 if not explicit
	 */
	public virtual int GetPort() {
		return port;
	}

	/*
	 * Return a new URI matching this one, but with a different port.
	 *
	 * @param n
	 *            the new value for port.
	 * @return a new URI with the updated value.
	 */
	public virtual URIish SetPort(int n) {
		URIish r = new URIish(this);
		r.port = n > 0 ? n : -1;
		return r;
	}

	public override int GetHashCode() {
		int hc = 0;
		if (GetScheme() != null) {
			hc = hc * 31 + GetScheme().GetHashCode();
		}
		if (GetUser() != null) {
			hc = hc * 31 + GetUser().GetHashCode();
		}
		if (GetPass() != null) {
			hc = hc * 31 + GetPass().GetHashCode();
		}
		if (GetHost() != null) {
			hc = hc * 31 + GetHost().GetHashCode();
		}
		if (GetPort() > 0) {
			hc = hc * 31 + GetPort();
		}
		if (GetPath() != null) {
			hc = hc * 31 + GetPath().GetHashCode();
		}
		return hc;
	}

	public override bool Equals(object obj) {
		if (!(obj is URIish)) {
			return false;
		}
		URIish b = (URIish)obj;
		if (!Eq(GetScheme(), b.GetScheme())) {
			return false;
		}
		if (!Eq(GetUser(), b.GetUser())) {
			return false;
		}
		if (!Eq(GetPass(), b.GetPass())) {
			return false;
		}
		if (!Eq(GetHost(), b.GetHost())) {
			return false;
		}
		if (GetPort() != b.GetPort()) {
			return false;
		}
		if (!Eq(GetPath(), b.GetPath())) {
			return false;
		}
		return true;
	}

	private static bool Eq(string a, string b) {
		if (References.IsSameObject<string>(a, b)) {
			return true;
		}
		if (StringUtils.IsEmptyOrNull(a) && StringUtils.IsEmptyOrNull(b)) {
			return true;
		}
		if (a == null || b == null) {
			return false;
		}
		return a.Equals(b);
	}

	/*
	 * Obtain the string form of the URI, with the password included.
	 *
	 * @return the URI, including its password field, if any.
	 */
	public virtual string ToPrivateString() {
		return Format(true, false);
	}

	public override string ToString() {
		return Format(false, false);
	}

	private string Format(bool includePassword, bool escapeNonAscii) {
		StringBuilder r = new StringBuilder();
		if (GetScheme() != null) {
			r.Append(GetScheme());
			r.Append("://");
			//$NON-NLS-1$
		}
		if (GetUser() != null) {
			r.Append(Escape(GetUser(), true, escapeNonAscii));
			if (includePassword && GetPass() != null) {
				r.Append(':');
				r.Append(Escape(GetPass(), true, escapeNonAscii));
			}
		}
		if (GetHost() != null) {
			if (GetUser() != null && GetUser().Length > 0) {
				r.Append('@');
			}
			r.Append(Escape(GetHost(), false, escapeNonAscii));
			if (GetScheme() != null && GetPort() > 0) {
				r.Append(':');
				r.Append(GetPort());
			}
		}
		if (GetPath() != null) {
			if (GetScheme() != null) {
				if (!GetPath().StartsWithOrdinal("/") && !GetPath().IsEmpty()) {
					r.Append('/');
				}
			}
			else if (GetHost() != null) {
				r.Append(':');
			}
			if (GetScheme() != null) {
				if (escapeNonAscii) {
					r.Append(Escape(GetPath(), false, escapeNonAscii));
				}
				else {
					r.Append(GetRawPath());
				}
			}
			else {
				r.Append(GetPath());
			}
		}
		return r.ToString();
	}

	/*
	 * Get the URI as an ASCII string.
	 *
	 * @return the URI as an ASCII string. Password is not included.
	 */
	public virtual string ToASCIIString() {
		return Format(false, true);
	}

	/*
	 * Convert the URI including password, formatted with only ASCII characters
	 * such that it will be valid for use over the network.
	 *
	 * @return the URI including password, formatted with only ASCII characters
	 *         such that it will be valid for use over the network.
	 */
	public virtual string ToPrivateASCIIString() {
		return Format(true, true);
	}

	/*
	 * Get the "humanish" part of the path. Some examples of a 'humanish' part
	 * for a full path:
	 * <table border="1">
	 * <caption>path vs. humanish path</caption>
	 * <tr>
	 * <th>Path</th>
	 * <th>Humanish part</th>
	 * </tr>
	 * <tr>
	 * <td><code>/path/to/repo.git</code></td>
	 * <td rowspan="4"><code>repo</code></td>
	 * </tr>
	 * <tr>
	 * <td><code>/path/to/repo.git/</code></td>
	 * </tr>
	 * <tr>
	 * <td><code>/path/to/repo/.git</code></td>
	 * </tr>
	 * <tr>
	 * <td><code>/path/to/repo/</code></td>
	 * </tr>
	 * <tr>
	 * <td><code>localhost</code></td>
	 * <td><code>ssh://localhost/</code></td>
	 * </tr>
	 * <tr>
	 * <td><code>/path//to</code></td>
	 * <td>an empty string</td>
	 * </tr>
	 * </table>
	 *
	 * @return the "humanish" part of the path. May be an empty string. Never
	 *         {@code null}.
	 * @throws java.lang.IllegalArgumentException
	 *             if it's impossible to determine a humanish part, or path is
	 *             {@code null} or empty
	 * @see #getPath
	 */
	public virtual string GetHumanishName() {
		string s = GetPath();
		if ("/".Equals(s) || "".Equals(s)) {
			s = GetHost();
		}
		if (s == null) {
			throw new System.ArgumentException();
		}
		string[] elements;
		if ("file".Equals(scheme) || LOCAL_FILE.Matcher(Strings.Chars(s)).Matches()) {
			elements = s.SplitRegex("[\\" + File.separatorChar + "/]");
		}
		else {
			elements = s.SplitRegex("/+");
		}
		//$NON-NLS-1$
		if (elements.Length == 0) {
			throw new System.ArgumentException();
		}
		string result = elements[elements.Length - 1];
		if (Constants.DOT_GIT.Equals(result)) {
			result = elements[elements.Length - 2];
		}
		else if (result.EndsWithOrdinal(Constants.DOT_GIT_EXT)) {
			result = result.SubstringTo(0, result.Length - Constants.DOT_GIT_EXT.Length);
		}
		if (("file".Equals(scheme) || LOCAL_FILE.Matcher(Strings.Chars(s)).Matches()) && result.EndsWithOrdinal(Constants.DOT_BUNDLE_EXT)) {
			result = result.SubstringTo(0, result.Length - Constants.DOT_BUNDLE_EXT.Length);
		}
		return result;
	}

	static URIish() {
		FULL_URI = Pattern.Compile("^" + SCHEME_P + "(?:" + OPT_USER_PWD_P + HOST_P + OPT_PORT_P + "(" + (USER_HOME_P + "?") + "(?:" + "[\\\\/])|$" + ")" + ")?" + "(.+)?" + "$");
		LOCAL_FILE = Pattern.Compile("^" + "([\\\\/]?+" + PATH_P + ")" + "$");
		SINGLE_SLASH_FILE_URI = Pattern.Compile("^" + "(file):([\\\\/](?![\\\\/])" + PATH_P + ")$");
		RELATIVE_SCP_URI = Pattern.Compile("^" + OPT_USER_PWD_P + HOST_P + ":(" + ("(?:" + USER_HOME_P + "[\\\\/])?") + RELATIVE_PATH_P + ")$");
		ABSOLUTE_SCP_URI = Pattern.Compile("^" + OPT_USER_PWD_P + "([^\\\\/:]{2,})" + ":(" + "[\\\\/]" + RELATIVE_PATH_P + ")$");
		reservedChars = new BitSet(127);
		{
			foreach (byte b in Constants.EncodeASCII("!*'();:@&=+$,/?#[]")) {
				reservedChars.Set((sbyte)b);
			}
		}
	}
}
