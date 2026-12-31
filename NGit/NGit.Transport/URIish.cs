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
using IReferences = NGit.Util.IReferences;
using JGitText = NGit.Internal.JGitText;
using RawParseUtils = NGit.Util.RawParseUtils;
using StringUtils = NGit.Util.StringUtils;

/// <summary>
/// This URI like construct used for referencing Git archives over the net, as
/// well as locally stored archives. It is similar to RFC 2396 URI's, but also
/// support SCP and the malformed file://&lt;path&gt; syntax (as opposed to the correct
/// file:&lt;path&gt; syntax.
/// </summary>
public class URIish {
	/// <summary>
	/// Part of a pattern which matches the scheme part (git, http, ...) of an
	/// URI. Defines one capturing group containing the scheme without the
	/// trailing colon and slashes
	/// </summary>
	[Sharpen.JavaName("SCHEME_P")] private const string SchemeP = "([a-z][a-z0-9+-]+)://";

	//$NON-NLS-1$
	/// <summary>
	/// Part of a pattern which matches the optional user/password part (e.g.
	/// root:pwd@ in git://root:pwd@host.xyz/a.git) of URIs. Defines two
	/// capturing groups: the first containing the user and the second containing
	/// the password
	/// </summary>
	[Sharpen.JavaName("OPT_USER_PWD_P")] private const string OptUserPwdP = "(?:([^/:]+)(?::([^\\\\/]+))?@)?";

	//$NON-NLS-1$
	/// <summary>
	/// Part of a pattern which matches the host part of URIs. Defines one
	/// capturing group containing the host name.
	/// </summary>
	[Sharpen.JavaName("HOST_P")] private const string HostP = "((?:[^\\\\/:]+)|(?:\\[[0-9a-f:]+\\]))";

	//$NON-NLS-1$
	/// <summary>
	/// Part of a pattern which matches the optional port part of URIs. Defines
	/// one capturing group containing the port without the preceding colon.
	/// </summary>
	[Sharpen.JavaName("OPT_PORT_P")] private const string OptPortP = "(?::(\\d*))?";

	//$NON-NLS-1$
	/// <summary>
	/// Part of a pattern which matches the ~username part (e.g. /~root in
	/// git://host.xyz/~root/a.git) of URIs. Defines no capturing group.
	/// </summary>
	[Sharpen.JavaName("USER_HOME_P")] private const string UserHomeP = "(?:/~(?:[^\\\\/]+))";

	//$NON-NLS-1$
	/// <summary>
	/// Part of a pattern which matches the optional drive letter in paths (e.g.
	/// D: in file:///D:/a.txt). Defines no capturing group.
	/// </summary>
	[Sharpen.JavaName("OPT_DRIVE_LETTER_P")] private const string OptDriveLetterP = "(?:[A-Za-z]:)?";

	//$NON-NLS-1$
	/// <summary>
	/// Part of a pattern which matches a relative path. Relative paths don't
	/// start with slash or drive letters. Defines no capturing group.
	/// </summary>
	[Sharpen.JavaName("RELATIVE_PATH_P")] private const string RelativePathP = "(?:(?:[^\\\\/]+[\\\\/]+)*+[^\\\\/]*)";

	//$NON-NLS-1$
	/// <summary>
	/// Part of a pattern which matches a relative or absolute path. Defines no
	/// capturing group.
	/// </summary>
	[Sharpen.JavaName("PATH_P")] private const string PathP = "((?:[A-Za-z]:)?[\\\\/]?(?:(?:[^\\\\/]+[\\\\/]+)*+[^\\\\/]*))";

	//$NON-NLS-1$
	/// <summary>
	/// A pattern matching standard URI:
	/// <c>scheme "://" user_password? hostname? portnumber? path</c>
	/// </summary>
	[Sharpen.JavaName("FULL_URI")] private static readonly Pattern FullUri;

	//$NON-NLS-1$
	/// <summary>
	/// A pattern matching the reference to a local file. This may be an absolute
	/// path (maybe even containing windows drive-letters) or a relative path.
	/// </summary>
	[Sharpen.JavaName("LOCAL_FILE")] private static readonly Pattern LocalFile;

	//$NON-NLS-1$
	/// <summary>
	/// A pattern matching a URI for the scheme 'file' which has only ':/' as
	/// separator between scheme and path. Standard file URIs have '://' as
	/// separator, but java.io.File.toURI() constructs those URIs.
	/// </summary>
	[Sharpen.JavaName("SINGLE_SLASH_FILE_URI")] private static readonly Pattern SingleSlashFileUri;

	//$NON-NLS-1$
	/// <summary>A pattern matching a SCP URI's of the form user@host:path/to/repo.git</summary>
	[Sharpen.JavaName("RELATIVE_SCP_URI")] private static readonly Pattern RelativeScpUri;

	//$NON-NLS-1$
	/// <summary>A pattern matching a SCP URI's of the form user@host:/path/to/repo.git</summary>
	[Sharpen.JavaName("ABSOLUTE_SCP_URI")] private static readonly Pattern AbsoluteScpUri;

	//$NON-NLS-1$
	private string scheme;

	private string path;

	private string rawPath;

	private string user;

	private string pass;

	private int port = -1;

	private string host;

	/// <summary>
	/// Parse and construct an <see cref="URIish"/> from a
	/// string
	/// </summary>
	/// <param name="s">a <c>java.lang.String</c> object.</param>
	/// <remarks>Throws <c>java.net.URISyntaxException</c> if <c>s</c> was null or couldn't be parsed</remarks>
	public URIish(string s) {
		if (StringUtils.IsEmptyOrNull(s)) {
			throw new URISyntaxException("The uri was empty or null", JGitText.Get().cannotParseGitURIish);
		}
		Matcher matcher = SingleSlashFileUri.Matcher(Strings.Chars(s));
		if (matcher.Matches()) {
			scheme = matcher.Group(1);
			rawPath = CleanLeadingSlashes(matcher.Group(2), scheme);
			path = Unescape(rawPath);
			return;
		}
		matcher = FullUri.Matcher(Strings.Chars(s));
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
		matcher = RelativeScpUri.Matcher(Strings.Chars(s));
		if (matcher.Matches()) {
			user = matcher.Group(1);
			pass = matcher.Group(2);
			host = matcher.Group(3);
			rawPath = matcher.Group(4);
			path = rawPath;
			return;
		}
		matcher = AbsoluteScpUri.Matcher(Strings.Chars(s));
		if (matcher.Matches()) {
			user = matcher.Group(1);
			pass = matcher.Group(2);
			host = matcher.Group(3);
			rawPath = matcher.Group(4);
			path = rawPath;
			return;
		}
		matcher = LocalFile.Matcher(Strings.Chars(s));
		if (matcher.Matches()) {
			rawPath = matcher.Group(1);
			path = rawPath;
			return;
		}
		throw new URISyntaxException(s, JGitText.Get().cannotParseGitURIish);
	}

	/// <summary>Construct a URIish from a standard URL.</summary>
	/// <param name="u">the source URL to convert from.</param>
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

	/// <summary>Create an empty, non-configured URI.</summary>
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

	/// <summary>Escape unprintable characters optionally URI-reserved characters</summary>
	/// <param name="s">The Java String to encode (may contain any character)</param>
	/// <param name="escapeReservedChars">true to escape URI reserved characters</param>
	/// <param name="encodeNonAscii">encode any non-ASCII characters</param>
	/// <returns>a URI-encoded string</returns>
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

	/// <summary>Whether this URI references a repository on another system.</summary>
	/// <value>true if this URI references a repository on another system.</value>
	public virtual bool IsRemote => Host != null;

	/// <summary>Get host name part.</summary>
	/// <value>host name part or null</value>
	public virtual string Host => host;

	/// <summary>Return a new URI matching this one, but with a different host.</summary>
	/// <param name="n">the new value for host.</param>
	/// <returns>a new URI with the updated value.</returns>
	public virtual URIish SetHost(string n) {
		URIish r = new URIish(this);
		r.host = n;
		return r;
	}

	/// <summary>Get protocol name</summary>
	/// <value>protocol name or null for local references</value>
	public virtual string Scheme => scheme;

	/// <summary>Return a new URI matching this one, but with a different scheme.</summary>
	/// <param name="n">the new value for scheme.</param>
	/// <returns>a new URI with the updated value.</returns>
	public virtual URIish SetScheme(string n) {
		URIish r = new URIish(this);
		r.scheme = n;
		return r;
	}

	/// <summary>Get path name component</summary>
	/// <value>path name component</value>
	public virtual string Path => path;

	/// <summary>Get path name component</summary>
	/// <value>path name component</value>
	public virtual string RawPath => rawPath;

	/// <summary>Return a new URI matching this one, but with a different path.</summary>
	/// <param name="n">the new value for path.</param>
	/// <returns>a new URI with the updated value.</returns>
	public virtual URIish SetPath(string n) {
		URIish r = new URIish(this);
		r.path = n;
		r.rawPath = n;
		return r;
	}

	/// <summary>Return a new URI matching this one, but with a different (raw) path.</summary>
	/// <param name="n">the new value for path.</param>
	/// <returns>a new URI with the updated value.</returns>
	/// <remarks>Throws <c>java.net.URISyntaxException</c> if URI couldn't be parsed from String</remarks>
	public virtual URIish SetRawPath(string n) {
		URIish r = new URIish(this);
		r.path = Unescape(n);
		r.rawPath = n;
		return r;
	}

	/// <summary>Get user name requested for transfer</summary>
	/// <value>user name requested for transfer or null</value>
	public virtual string User => user;

	/// <summary>Return a new URI matching this one, but with a different user.</summary>
	/// <param name="n">the new value for user.</param>
	/// <returns>a new URI with the updated value.</returns>
	public virtual URIish SetUser(string n) {
		URIish r = new URIish(this);
		r.user = n;
		return r;
	}

	/// <summary>Get password requested for transfer</summary>
	/// <value>password requested for transfer or null</value>
	public virtual string Pass => pass;

	/// <summary>Return a new URI matching this one, but with a different password.</summary>
	/// <param name="n">the new value for password.</param>
	/// <returns>a new URI with the updated value.</returns>
	public virtual URIish SetPass(string n) {
		URIish r = new URIish(this);
		r.pass = n;
		return r;
	}

	/// <summary>Get port number requested for transfer or -1 if not explicit</summary>
	/// <value>port number requested for transfer or -1 if not explicit</value>
	public virtual int Port => port;

	/// <summary>Return a new URI matching this one, but with a different port.</summary>
	/// <param name="n">the new value for port.</param>
	/// <returns>a new URI with the updated value.</returns>
	public virtual URIish SetPort(int n) {
		URIish r = new URIish(this);
		r.port = n > 0 ? n : -1;
		return r;
	}

	public override int GetHashCode() {
		int hc = 0;
		if (Scheme != null) {
			hc = hc * 31 + Scheme.GetHashCode();
		}
		if (User != null) {
			hc = hc * 31 + User.GetHashCode();
		}
		if (Pass != null) {
			hc = hc * 31 + Pass.GetHashCode();
		}
		if (Host != null) {
			hc = hc * 31 + Host.GetHashCode();
		}
		if (Port > 0) {
			hc = hc * 31 + Port;
		}
		if (Path != null) {
			hc = hc * 31 + Path.GetHashCode();
		}
		return hc;
	}

	public override bool Equals(object obj) {
		if (!(obj is URIish)) {
			return false;
		}
		URIish b = (URIish)obj;
		if (!Eq(Scheme, b.Scheme)) {
			return false;
		}
		if (!Eq(User, b.User)) {
			return false;
		}
		if (!Eq(Pass, b.Pass)) {
			return false;
		}
		if (!Eq(Host, b.Host)) {
			return false;
		}
		if (Port != b.Port) {
			return false;
		}
		if (!Eq(Path, b.Path)) {
			return false;
		}
		return true;
	}

	private static bool Eq(string a, string b) {
		if (IReferences.IsSameObject<string>(a, b)) {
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

	/// <summary>Obtain the string form of the URI, with the password included.</summary>
	/// <returns>the URI, including its password field, if any.</returns>
	public virtual string ToPrivateString() {
		return Format(true, false);
	}

	public override string ToString() {
		return Format(false, false);
	}

	private string Format(bool includePassword, bool escapeNonAscii) {
		StringBuilder r = new StringBuilder();
		if (Scheme != null) {
			r.Append(Scheme);
			r.Append("://");
			//$NON-NLS-1$
		}
		if (User != null) {
			r.Append(Escape(User, true, escapeNonAscii));
			if (includePassword && Pass != null) {
				r.Append(':');
				r.Append(Escape(Pass, true, escapeNonAscii));
			}
		}
		if (Host != null) {
			if (User != null && User.Length > 0) {
				r.Append('@');
			}
			r.Append(Escape(Host, false, escapeNonAscii));
			if (Scheme != null && Port > 0) {
				r.Append(':');
				r.Append(Port);
			}
		}
		if (Path != null) {
			if (Scheme != null) {
				if (!Path.StartsWithOrdinal("/") && !Path.IsEmpty()) {
					r.Append('/');
				}
			}
			else if (Host != null) {
				r.Append(':');
			}
			if (Scheme != null) {
				if (escapeNonAscii) {
					r.Append(Escape(Path, false, escapeNonAscii));
				}
				else {
					r.Append(RawPath);
				}
			}
			else {
				r.Append(Path);
			}
		}
		return r.ToString();
	}

	/// <summary>Get the URI as an ASCII string.</summary>
	/// <returns>the URI as an ASCII string. Password is not included.</returns>
	public virtual string ToASCIIString() {
		return Format(false, true);
	}

	/// <summary>
	/// Convert the URI including password, formatted with only ASCII characters
	/// such that it will be valid for use over the network.
	/// </summary>
	/// <returns>
	/// the URI including password, formatted with only ASCII characters
	///         such that it will be valid for use over the network.
	/// </returns>
	public virtual string ToPrivateASCIIString() {
		return Format(true, true);
	}

	/// <summary>
	/// Get the "humanish" part of the path. Some examples of a 'humanish' part
	/// for a full path:
	/// </summary>
	/// <value>
	/// the "humanish" part of the path. May be an empty string. Never
	///         <c>null</c>.
	/// </value>
	/// <exception cref="System.ArgumentException">
	/// if it's impossible to determine a humanish part, or path is
	///             <c>null</c> or empty
	/// </exception>
	/// <seealso cref="URIish.Path"/>
	/// <remarks>
	/// path vs. humanish path
	///
	/// Path
	/// Humanish part
	///
	/// <c>/path/to/repo.git</c>
	/// <c>repo</c>
	///
	/// <c>/path/to/repo.git/</c>
	///
	/// <c>/path/to/repo/.git</c>
	///
	/// <c>/path/to/repo/</c>
	///
	/// <c>localhost</c>
	/// <c>ssh://localhost/</c>
	///
	/// <c>/path//to</c>
	/// an empty string
	/// </remarks>
	public virtual string HumanishName {
		get {
			string s = Path;
			if ("/".Equals(s) || "".Equals(s)) {
				s = Host;
			}
			if (s == null) {
				throw new System.ArgumentException();
			}
			string[] elements;
			if ("file".Equals(scheme) || LocalFile.Matcher(Strings.Chars(s)).Matches()) {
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
			if (Constants.DotGit.Equals(result)) {
				result = elements[elements.Length - 2];
			}
			else if (result.EndsWithOrdinal(Constants.DotGitExt)) {
				result = result.SubstringTo(0, result.Length - Constants.DotGitExt.Length);
			}
			if (("file".Equals(scheme) || LocalFile.Matcher(Strings.Chars(s)).Matches()) && result.EndsWithOrdinal(Constants.DotBundleExt)) {
				result = result.SubstringTo(0, result.Length - Constants.DotBundleExt.Length);
			}
			return result;
		}
	}

	static URIish() {
		FullUri = Pattern.Compile("^" + SchemeP + "(?:" + OptUserPwdP + HostP + OptPortP + "(" + (UserHomeP + "?") + "(?:" + "[\\\\/])|$" + ")" + ")?" + "(.+)?" + "$");
		LocalFile = Pattern.Compile("^" + "([\\\\/]?+" + PathP + ")" + "$");
		SingleSlashFileUri = Pattern.Compile("^" + "(file):([\\\\/](?![\\\\/])" + PathP + ")$");
		RelativeScpUri = Pattern.Compile("^" + OptUserPwdP + HostP + ":(" + ("(?:" + UserHomeP + "[\\\\/])?") + RelativePathP + ")$");
		AbsoluteScpUri = Pattern.Compile("^" + OptUserPwdP + "([^\\\\/:]{2,})" + ":(" + "[\\\\/]" + RelativePathP + ")$");
		reservedChars = new BitSet(127);
		{
			foreach (byte b in Constants.EncodeASCII("!*'();:@&=+$,/?#[]")) {
				reservedChars.Set((sbyte)b);
			}
		}
	}
}
