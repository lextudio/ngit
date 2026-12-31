/*
 * Copyright (C) 2008, 2010, Google Inc.
 * Copyright (C) 2017, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using Config = NGit.Config;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using JGitText = NGit.Internal.JGitText;
using StoredConfig = NGit.StoredConfig;
using StringUtils = NGit.Util.StringUtils;
using SystemReader = NGit.Util.SystemReader;

/// <summary>
/// A representation of the "http.*" config values in a git
/// <see cref="Config"/>. git provides for setting values for
/// specific URLs through "http.&lt;url&gt;.*" subsections. git always considers
/// only the initial original URL for such settings, not any redirected URL.
/// </summary>
public class HttpConfig {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(HttpConfig));

	private const string FTP = "ftp";

	//$NON-NLS-1$
	/// <summary>git config section key for http settings.</summary>
	public const string HTTP = "http";

	//$NON-NLS-1$
	/// <summary>git config key for the "followRedirects" setting.</summary>
	public const string FOLLOW_REDIRECTS_KEY = "followRedirects";

	//$NON-NLS-1$
	/// <summary>git config key for the "maxRedirects" setting.</summary>
	public const string MAX_REDIRECTS_KEY = "maxRedirects";

	//$NON-NLS-1$
	/// <summary>git config key for the "postBuffer" setting.</summary>
	public const string POST_BUFFER_KEY = "postBuffer";

	//$NON-NLS-1$
	/// <summary>git config key for the "sslVerify" setting.</summary>
	public const string SSL_VERIFY_KEY = "sslVerify";

	//$NON-NLS-1$
	/// <summary>git config key for the "userAgent" setting.</summary>
	public const string USER_AGENT = "userAgent";

	//$NON-NLS-1$
	/// <summary>git config key for the "extraHeader" setting.</summary>
	public const string EXTRA_HEADER = "extraHeader";

	//$NON-NLS-1$
	/// <summary>git config key for the "cookieFile" setting.</summary>
	public const string COOKIE_FILE_KEY = "cookieFile";

	//$NON-NLS-1$
	/// <summary>git config key for the "saveCookies" setting.</summary>
	public const string SAVE_COOKIES_KEY = "saveCookies";

	//$NON-NLS-1$
	/// <summary>
	/// Custom JGit config key which holds the maximum number of cookie files to
	/// keep in the cache.
	/// </summary>
	public const string COOKIE_FILE_CACHE_LIMIT_KEY = "cookieFileCacheLimit";

	//$NON-NLS-1$
	private const int DEFAULT_COOKIE_FILE_CACHE_LIMIT = 10;

	private const string MAX_REDIRECT_SYSTEM_PROPERTY = "http.maxRedirects";

	//$NON-NLS-1$
	private const int DEFAULT_MAX_REDIRECTS = 5;

	internal sealed class Supplier_1 : Supplier<int?> {
		internal Supplier_1() {
		}

		public int? Get() {
			string rawValue = SystemReader.GetInstance().GetProperty(MAX_REDIRECT_SYSTEM_PROPERTY);
			int? value = Integer.ValueOf(DEFAULT_MAX_REDIRECTS);
			if (rawValue != null) {
				try {
					value = Integer.ValueOf(Integer.ParseUnsignedInt(rawValue));
				}
				catch (NumberFormatException e) {
					LOG.Warn(MessageFormat.Format(JGitText.Get().invalidSystemProperty, MAX_REDIRECT_SYSTEM_PROPERTY, rawValue, value));
				}
			}
			return value;
		}
	}

	private static readonly int MAX_REDIRECTS = (new Supplier_1()).Get().IntValue();

	private const string ENV_HTTP_USER_AGENT = "GIT_HTTP_USER_AGENT";

	//$NON-NLS-1$
	/// <summary>Config values for http.followRedirect.</summary>
	public class HttpRedirectMode : Sharpen.Enum, Config.ConfigEnum {
		/// <summary>Always follow redirects (up to the http.maxRedirects limit).</summary>
		public static readonly HttpRedirectMode TRUE = (HttpRedirectMode)new HttpRedirectMode("true").Init("TRUE", 0);

		//$NON-NLS-1$
		/// <summary>
		/// Only follow redirects on the initial GET request. This is the
		/// default.
		/// </summary>
		public static readonly HttpRedirectMode INITIAL = (HttpRedirectMode)new HttpRedirectMode("initial").Init("INITIAL", 1);

		//$NON-NLS-1$
		/// <summary>Never follow redirects.</summary>
		public static readonly HttpRedirectMode FALSE = (HttpRedirectMode)new HttpRedirectMode("false").Init("FALSE", 2);

		private static readonly HttpRedirectMode[] values_ = { TRUE, INITIAL, FALSE };

		public static HttpRedirectMode[] Values() {
			return (HttpRedirectMode[])values_.Clone();
		}

		public static HttpRedirectMode ValueOf(string name) {
			return (HttpRedirectMode)Sharpen.Enum.ValueOf(typeof(HttpRedirectMode), name);
		}

		//$NON-NLS-1$
		internal readonly string configValue;

		internal HttpRedirectMode(string configValue) {
			this.configValue = configValue;
		}

		public virtual string ToConfigValue() {
			return configValue;
		}

		public virtual bool MatchConfigValue(string s) {
			return configValue.Equals(s);
		}
	}

	private int postBuffer;

	private bool sslVerify;

	private HttpConfig.HttpRedirectMode followRedirects;

	private int maxRedirects;

	private string userAgent;

	private List<string> extraHeaders;

	private string cookieFile;

	private bool saveCookies;

	private int cookieFileCacheLimit;

	/// <summary>Get the "http.postBuffer" setting</summary>
	/// <value>the value of the "http.postBuffer" setting</value>
	public virtual int PostBuffer => postBuffer;

	/// <summary>Get the "http.sslVerify" setting</summary>
	/// <value>the value of the "http.sslVerify" setting</value>
	public virtual bool IsSslVerify => sslVerify;

	/// <summary>Get the "http.followRedirects" setting</summary>
	/// <value>the value of the "http.followRedirects" setting</value>
	public virtual HttpConfig.HttpRedirectMode FollowRedirects => followRedirects;

	/// <summary>Get the "http.maxRedirects" setting</summary>
	/// <value>the value of the "http.maxRedirects" setting</value>
	public virtual int MaxRedirects => maxRedirects;

	/// <summary>Get the "http.userAgent" setting</summary>
	/// <value>the value of the "http.userAgent" setting</value>
	public virtual string UserAgent => userAgent;

	/// <summary>Get the "http.extraHeader" setting</summary>
	/// <value>the value of the "http.extraHeader" setting</value>
	public virtual List<string> ExtraHeaders => extraHeaders == null ? Collections.EmptyList<string>() : extraHeaders;

	/// <summary>Get the "http.cookieFile" setting</summary>
	/// <value>the value of the "http.cookieFile" setting</value>
	public virtual string CookieFile => cookieFile;

	/// <summary>Get the "http.saveCookies" setting</summary>
	/// <value>the value of the "http.saveCookies" setting</value>
	public virtual bool SaveCookies => saveCookies;

	/// <summary>
	/// Get the "http.cookieFileCacheLimit" setting (gives the maximum number of
	/// cookie files to keep in the LRU cache)
	/// </summary>
	/// <value>the value of the "http.cookieFileCacheLimit" setting</value>
	public virtual int CookieFileCacheLimit => cookieFileCacheLimit;

	/// <summary>
	/// Creates a new <see cref="HttpConfig"/> tailored to
	/// the given <see cref="URIish"/>.
	/// </summary>
	/// <param name="config">to read the <see cref="HttpConfig"/> from</param>
	/// <param name="uri">to get the configuration values for</param>
	public HttpConfig(Config config, URIish uri) {
		Init(config, uri);
	}

	/// <summary>
	/// Creates a <see cref="HttpConfig"/> that reads values
	/// solely from the user config.
	/// </summary>
	/// <param name="uri">to get the configuration values for</param>
	public HttpConfig(URIish uri) {
		StoredConfig userConfig = null;
		try {
			userConfig = SystemReader.GetInstance().UserConfig;
		}
		catch (System.IO.IOException e) {
			// Log it and then work with default values.
			LOG.Error(e.Message, e);
			Init(new Config(), uri);
			return;
		}
		catch (ConfigInvalidException e) {
			// Log it and then work with default values.
			LOG.Error(e.Message, e);
			Init(new Config(), uri);
			return;
		}
		Init(userConfig, uri);
	}

	private void Init(Config config, URIish uri) {
		// Set defaults from the section first
		int postBufferSize = config.GetInt(HTTP, POST_BUFFER_KEY, 1 * 1024 * 1024);
		bool sslVerifyFlag = config.GetBoolean(HTTP, SSL_VERIFY_KEY, true);
		HttpConfig.HttpRedirectMode followRedirectsMode = config.GetEnum<HttpConfig.HttpRedirectMode>(HTTP, null, FOLLOW_REDIRECTS_KEY, HttpConfig.HttpRedirectMode.INITIAL);
		int redirectLimit = config.GetInt(HTTP, MAX_REDIRECTS_KEY, MAX_REDIRECTS);
		if (redirectLimit < 0) {
			redirectLimit = MAX_REDIRECTS;
		}
		string agent = config.GetString(HTTP, null, USER_AGENT);
		if (agent != null) {
			agent = global::NGit.Transport.UserAgent.Clean(agent);
		}
		userAgent = agent;
		string[] headers = config.GetStringList(HTTP, null, EXTRA_HEADER);
		// https://git-scm.com/docs/git-config#Documentation/git-config.txt-httpextraHeader
		// "an empty value will reset the extra headers to the empty list."
		int start = FindLastEmpty(headers) + 1;
		if (start > 0) {
			headers = Arrays.CopyOfRange<string>(headers, start, headers.Length);
		}
		extraHeaders = Arrays.AsList<string>(headers);
		cookieFile = config.GetString(HTTP, null, COOKIE_FILE_KEY);
		saveCookies = config.GetBoolean(HTTP, SAVE_COOKIES_KEY, false);
		cookieFileCacheLimit = config.GetInt(HTTP, COOKIE_FILE_CACHE_LIMIT_KEY, DEFAULT_COOKIE_FILE_CACHE_LIMIT);
		string match = FindMatch(config.GetSubsections(HTTP), uri);
		if (match != null) {
			// Override with more specific items
			postBufferSize = config.GetInt(HTTP, match, POST_BUFFER_KEY, postBufferSize);
			sslVerifyFlag = config.GetBoolean(HTTP, match, SSL_VERIFY_KEY, sslVerifyFlag);
			followRedirectsMode = config.GetEnum<HttpConfig.HttpRedirectMode>(HTTP, match, FOLLOW_REDIRECTS_KEY, followRedirectsMode);
			int newMaxRedirects = config.GetInt(HTTP, match, MAX_REDIRECTS_KEY, redirectLimit);
			if (newMaxRedirects >= 0) {
				redirectLimit = newMaxRedirects;
			}
			string uriSpecificUserAgent = config.GetString(HTTP, match, USER_AGENT);
			if (uriSpecificUserAgent != null) {
				userAgent = global::NGit.Transport.UserAgent.Clean(uriSpecificUserAgent);
			}
			string[] uriSpecificExtraHeaders = config.GetStringList(HTTP, match, EXTRA_HEADER);
			if (uriSpecificExtraHeaders.Length > 0) {
				start = FindLastEmpty(uriSpecificExtraHeaders) + 1;
				if (start > 0) {
					uriSpecificExtraHeaders = Arrays.CopyOfRange<string>(uriSpecificExtraHeaders, start, uriSpecificExtraHeaders.Length);
				}
				extraHeaders = Arrays.AsList<string>(uriSpecificExtraHeaders);
			}
			string urlSpecificCookieFile = config.GetString(HTTP, match, COOKIE_FILE_KEY);
			if (urlSpecificCookieFile != null) {
				cookieFile = urlSpecificCookieFile;
			}
			saveCookies = config.GetBoolean(HTTP, match, SAVE_COOKIES_KEY, saveCookies);
		}
		// Environment overrides config
		agent = SystemReader.GetInstance().Getenv(ENV_HTTP_USER_AGENT);
		if (!StringUtils.IsEmptyOrNull(agent)) {
			userAgent = global::NGit.Transport.UserAgent.Clean(agent);
		}
		postBuffer = postBufferSize;
		sslVerify = sslVerifyFlag;
		followRedirects = followRedirectsMode;
		maxRedirects = redirectLimit;
	}

	private int FindLastEmpty(string[] values) {
		for (int i = values.Length - 1; i >= 0; i--) {
			if (values[i] == null) {
				return i;
			}
		}
		return -1;
	}

	/// <summary>
	/// Determines the best match from a set of subsection names (representing
	/// prefix URLs) for the given <see cref="URIish"/>.
	/// </summary>
	/// <param name="names">to match against the <c>uri</c></param>
	/// <param name="uri">to find a match for</param>
	/// <returns>
	/// the best matching subsection name, or <c>null</c> if no
	///         subsection matches
	/// </returns>
	private string FindMatch(Set<string> names, URIish uri) {
		string bestMatch = null;
		int bestMatchLength = -1;
		bool withUser = false;
		string uPath = uri.Path;
		bool hasPath = !StringUtils.IsEmptyOrNull(uPath);
		if (hasPath) {
			uPath = Normalize(uPath);
			if (uPath == null) {
				// Normalization failed; warning was logged.
				return null;
			}
		}
		foreach (string s in names) {
			try {
				URIish candidate = new URIish(s);
				// Scheme and host must match case-insensitively
				if (!Compare(uri.Scheme, candidate.Scheme) || !Compare(uri.Host, candidate.Host)) {
					continue;
				}
				// Ports must match after default ports have been substituted
				if (DefaultedPort(uri.Port, uri.Scheme) != DefaultedPort(candidate.Port, candidate.Scheme)) {
					continue;
				}
				// User: if present in candidate, must match
				bool hasUser = false;
				if (candidate.User != null) {
					if (!candidate.User.Equals(uri.User)) {
						continue;
					}
					hasUser = true;
				}
				// Path: prefix match, longer is better
				string cPath = candidate.Path;
				int matchLength = -1;
				if (StringUtils.IsEmptyOrNull(cPath)) {
					matchLength = 0;
				}
				else {
					if (!hasPath) {
						continue;
					}
					// Paths can match only on segments
					matchLength = SegmentCompare(uPath, cPath);
					if (matchLength < 0) {
						continue;
					}
				}
				// A longer path match is always preferred even over a user
				// match. If the path matches are equal, a match with user wins
				// over a match without user.
				if (matchLength > bestMatchLength || (!withUser && hasUser && matchLength >= 0 && matchLength == bestMatchLength)) {
					bestMatch = s;
					bestMatchLength = matchLength;
					withUser = hasUser;
				}
			}
			catch (URISyntaxException e) {
				LOG.Warn(MessageFormat.Format(JGitText.Get().httpConfigInvalidURL, s));
			}
		}
		return bestMatch;
	}

	private bool Compare(string a, string b) {
		if (a == null) {
			return b == null;
		}
		return a.EqualsIgnoreCase(b);
	}

	private int DefaultedPort(int port, string scheme) {
		if (port >= 0) {
			return port;
		}
		if (FTP.EqualsIgnoreCase(scheme)) {
			return 21;
		}
		else if (HTTP.EqualsIgnoreCase(scheme)) {
			return 80;
		}
		else {
			return 443;
			// https
		}
	}

	internal static int SegmentCompare(string uriPath, string m) {
		// Precondition: !uriPath.isEmpty() && !m.isEmpty(),and u must already
		// be normalized
		string matchPath = Normalize(m);
		if (matchPath == null || !uriPath.StartsWithOrdinal(matchPath)) {
			return -1;
		}
		// We can match only on a segment boundary: either both paths are equal,
		// or if matchPath does not end in '/', there is a '/' in uriPath right
		// after the match.
		int uLength = uriPath.Length;
		int mLength = matchPath.Length;
		if (mLength == uLength || matchPath[mLength - 1] == '/' || (mLength < uLength && uriPath[mLength] == '/')) {
			return mLength;
		}
		return -1;
	}

	internal static string Normalize(string path) {
		// C-git resolves . and .. segments
		int i = 0;
		int length = path.Length;
		StringBuilder builder = new StringBuilder(length);
		builder.Append('/');
		if (length > 0 && path[0] == '/') {
			i = 1;
		}
		while (i < length) {
			int slash = path.IndexOfOrdinal('/', i);
			if (slash < 0) {
				slash = length;
			}
			if (slash == i || (slash == i + 1 && path[i] == '.')) {
				// Skip /. or also double slashes
			}
			else if (slash == i + 2 && path[i] == '.' && path[i + 1] == '.') {
				// Remove previous segment if we have "/.."
				int l = builder.Length() - 2;
				// Skip terminating slash.
				while (l >= 0 && builder.CharAt(l) != '/') {
					l--;
				}
				if (l < 0) {
					LOG.Warn(MessageFormat.Format(JGitText.Get().httpConfigCannotNormalizeURL, path));
					return null;
				}
				builder.SetLength(l + 1);
			}
			else {
				// Include the slash, if any
				builder.Append(Strings.Chars(path), i, JavaMath.Min(length, slash + 1));
			}
			i = slash + 1;
		}
		if (builder.Length() > 1 && builder.CharAt(builder.Length() - 1) == '/' && length > 0 && path[length - 1] != '/') {
			// . or .. normalization left a trailing slash when the original
			// path had none at the end
			builder.SetLength(builder.Length() - 1);
		}
		return builder.ToString();
	}
}
