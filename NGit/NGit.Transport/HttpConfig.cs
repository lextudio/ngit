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

/*
 * A representation of the "http.*" config values in a git
 * {@link org.eclipse.jgit.lib.Config}. git provides for setting values for
 * specific URLs through "http.&lt;url&gt;.*" subsections. git always considers
 * only the initial original URL for such settings, not any redirected URL.
 *
 * @since 4.9
 */
public class HttpConfig {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(HttpConfig));

	private const string FTP = "ftp";

	//$NON-NLS-1$
	/* git config section key for http settings. */
	public const string HTTP = "http";

	//$NON-NLS-1$
	/* git config key for the "followRedirects" setting. */
	public const string FOLLOW_REDIRECTS_KEY = "followRedirects";

	//$NON-NLS-1$
	/* git config key for the "maxRedirects" setting. */
	public const string MAX_REDIRECTS_KEY = "maxRedirects";

	//$NON-NLS-1$
	/* git config key for the "postBuffer" setting. */
	public const string POST_BUFFER_KEY = "postBuffer";

	//$NON-NLS-1$
	/* git config key for the "sslVerify" setting. */
	public const string SSL_VERIFY_KEY = "sslVerify";

	//$NON-NLS-1$
	/*
	 * git config key for the "userAgent" setting.
	 *
	 * @since 5.10
	 */
	public const string USER_AGENT = "userAgent";

	//$NON-NLS-1$
	/*
	 * git config key for the "extraHeader" setting.
	 *
	 * @since 5.10
	 */
	public const string EXTRA_HEADER = "extraHeader";

	//$NON-NLS-1$
	/*
	 * git config key for the "cookieFile" setting.
	 *
	 * @since 5.4
	 */
	public const string COOKIE_FILE_KEY = "cookieFile";

	//$NON-NLS-1$
	/*
	 * git config key for the "saveCookies" setting.
	 *
	 * @since 5.4
	 */
	public const string SAVE_COOKIES_KEY = "saveCookies";

	//$NON-NLS-1$
	/*
	 * Custom JGit config key which holds the maximum number of cookie files to
	 * keep in the cache.
	 *
	 * @since 5.4
	 */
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
	/*
	 * Config values for http.followRedirect.
	 */
	public class HttpRedirectMode : Sharpen.Enum, Config.ConfigEnum {
		/* Always follow redirects (up to the http.maxRedirects limit). */
		public static readonly HttpRedirectMode TRUE = (HttpRedirectMode)new HttpRedirectMode("true").Init("TRUE", 0);

		//$NON-NLS-1$
		/*
		 * Only follow redirects on the initial GET request. This is the
		 * default.
		 */
		public static readonly HttpRedirectMode INITIAL = (HttpRedirectMode)new HttpRedirectMode("initial").Init("INITIAL", 1);

		//$NON-NLS-1$
		/* Never follow redirects. */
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

	/*
	 * Get the "http.postBuffer" setting
	 *
	 * @return the value of the "http.postBuffer" setting
	 */
	public virtual int GetPostBuffer() {
		return postBuffer;
	}

	/*
	 * Get the "http.sslVerify" setting
	 *
	 * @return the value of the "http.sslVerify" setting
	 */
	public virtual bool IsSslVerify() {
		return sslVerify;
	}

	/*
	 * Get the "http.followRedirects" setting
	 *
	 * @return the value of the "http.followRedirects" setting
	 */
	public virtual HttpConfig.HttpRedirectMode GetFollowRedirects() {
		return followRedirects;
	}

	/*
	 * Get the "http.maxRedirects" setting
	 *
	 * @return the value of the "http.maxRedirects" setting
	 */
	public virtual int GetMaxRedirects() {
		return maxRedirects;
	}

	/*
	 * Get the "http.userAgent" setting
	 *
	 * @return the value of the "http.userAgent" setting
	 * @since 5.10
	 */
	public virtual string GetUserAgent() {
		return userAgent;
	}

	/*
	 * Get the "http.extraHeader" setting
	 *
	 * @return the value of the "http.extraHeader" setting
	 * @since 5.10
	 */
	public virtual List<string> GetExtraHeaders() {
		return extraHeaders == null ? Collections.EmptyList<string>() : extraHeaders;
	}

	/*
	 * Get the "http.cookieFile" setting
	 *
	 * @return the value of the "http.cookieFile" setting
	 *
	 * @since 5.4
	 */
	public virtual string GetCookieFile() {
		return cookieFile;
	}

	/*
	 * Get the "http.saveCookies" setting
	 *
	 * @return the value of the "http.saveCookies" setting
	 *
	 * @since 5.4
	 */
	public virtual bool GetSaveCookies() {
		return saveCookies;
	}

	/*
	 * Get the "http.cookieFileCacheLimit" setting (gives the maximum number of
	 * cookie files to keep in the LRU cache)
	 *
	 * @return the value of the "http.cookieFileCacheLimit" setting
	 *
	 * @since 5.4
	 */
	public virtual int GetCookieFileCacheLimit() {
		return cookieFileCacheLimit;
	}

	/*
	 * Creates a new {@link org.eclipse.jgit.transport.HttpConfig} tailored to
	 * the given {@link org.eclipse.jgit.transport.URIish}.
	 *
	 * @param config
	 *            to read the {@link org.eclipse.jgit.transport.HttpConfig} from
	 * @param uri
	 *            to get the configuration values for
	 */
	public HttpConfig(Config config, URIish uri) {
		Init(config, uri);
	}

	/*
	 * Creates a {@link org.eclipse.jgit.transport.HttpConfig} that reads values
	 * solely from the user config.
	 *
	 * @param uri
	 *            to get the configuration values for
	 */
	public HttpConfig(URIish uri) {
		StoredConfig userConfig = null;
		try {
			userConfig = SystemReader.GetInstance().GetUserConfig();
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
			agent = UserAgent.Clean(agent);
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
				userAgent = UserAgent.Clean(uriSpecificUserAgent);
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
			userAgent = UserAgent.Clean(agent);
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

	/*
	 * Determines the best match from a set of subsection names (representing
	 * prefix URLs) for the given {@link URIish}.
	 *
	 * @param names
	 *            to match against the {@code uri}
	 * @param uri
	 *            to find a match for
	 * @return the best matching subsection name, or {@code null} if no
	 *         subsection matches
	 */
	private string FindMatch(Set<string> names, URIish uri) {
		string bestMatch = null;
		int bestMatchLength = -1;
		bool withUser = false;
		string uPath = uri.GetPath();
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
				if (!Compare(uri.GetScheme(), candidate.GetScheme()) || !Compare(uri.GetHost(), candidate.GetHost())) {
					continue;
				}
				// Ports must match after default ports have been substituted
				if (DefaultedPort(uri.GetPort(), uri.GetScheme()) != DefaultedPort(candidate.GetPort(), candidate.GetScheme())) {
					continue;
				}
				// User: if present in candidate, must match
				bool hasUser = false;
				if (candidate.GetUser() != null) {
					if (!candidate.GetUser().Equals(uri.GetUser())) {
						continue;
					}
					hasUser = true;
				}
				// Path: prefix match, longer is better
				string cPath = candidate.GetPath();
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
