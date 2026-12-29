/*
 * Copyright (C) 2010, Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using HttpConnection = NGit.Transport.Http.HttpConnection;
using JGitText = NGit.Internal.JGitText;
using NoCheckX509TrustManager = NGit.Transport.Http.NoCheckX509TrustManager;

/*
 * Extra utilities to support usage of HTTP.
 */
public class HttpSupport {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(HttpSupport));

	/* The {@code GET} HTTP method. */
	public const string METHOD_GET = "GET";

	//$NON-NLS-1$
	/* The {@code HEAD} HTTP method.
	 * @since 4.3 */
	public const string METHOD_HEAD = "HEAD";

	//$NON-NLS-1$
	/* The {@code POST} HTTP method.
	 * @since 4.3 */
	public const string METHOD_PUT = "PUT";

	//$NON-NLS-1$
	/* The {@code POST} HTTP method. */
	public const string METHOD_POST = "POST";

	//$NON-NLS-1$
	/* The {@code Cache-Control} header. */
	public const string HDR_CACHE_CONTROL = "Cache-Control";

	//$NON-NLS-1$
	/* The {@code Pragma} header. */
	public const string HDR_PRAGMA = "Pragma";

	//$NON-NLS-1$
	/* The {@code User-Agent} header. */
	public const string HDR_USER_AGENT = "User-Agent";

	//$NON-NLS-1$
	/*
	 * The {@code Server} header.
	 * @since 4.0
	 */
	public const string HDR_SERVER = "Server";

	//$NON-NLS-1$
	/* The {@code Date} header. */
	public const string HDR_DATE = "Date";

	//$NON-NLS-1$
	/* The {@code Expires} header. */
	public const string HDR_EXPIRES = "Expires";

	//$NON-NLS-1$
	/* The {@code ETag} header. */
	public const string HDR_ETAG = "ETag";

	//$NON-NLS-1$
	/* The {@code If-None-Match} header. */
	public const string HDR_IF_NONE_MATCH = "If-None-Match";

	//$NON-NLS-1$
	/* The {@code Last-Modified} header. */
	public const string HDR_LAST_MODIFIED = "Last-Modified";

	//$NON-NLS-1$
	/* The {@code If-Modified-Since} header. */
	public const string HDR_IF_MODIFIED_SINCE = "If-Modified-Since";

	//$NON-NLS-1$
	/* The {@code Accept} header. */
	public const string HDR_ACCEPT = "Accept";

	//$NON-NLS-1$
	/* The {@code Content-Type} header. */
	public const string HDR_CONTENT_TYPE = "Content-Type";

	//$NON-NLS-1$
	/* The {@code Content-Length} header. */
	public const string HDR_CONTENT_LENGTH = "Content-Length";

	//$NON-NLS-1$
	/* The {@code Content-Encoding} header. */
	public const string HDR_CONTENT_ENCODING = "Content-Encoding";

	//$NON-NLS-1$
	/* The {@code Content-Range} header. */
	public const string HDR_CONTENT_RANGE = "Content-Range";

	//$NON-NLS-1$
	/* The {@code Accept-Ranges} header. */
	public const string HDR_ACCEPT_RANGES = "Accept-Ranges";

	//$NON-NLS-1$
	/* The {@code If-Range} header. */
	public const string HDR_IF_RANGE = "If-Range";

	//$NON-NLS-1$
	/* The {@code Range} header. */
	public const string HDR_RANGE = "Range";

	//$NON-NLS-1$
	/* The {@code Accept-Encoding} header. */
	public const string HDR_ACCEPT_ENCODING = "Accept-Encoding";

	//$NON-NLS-1$
	/*
	 * The {@code Transfer-Encoding} header.
	 * @since 8.1
	 */
	public const string HDR_TRANSFER_ENCODING = "Transfer-Encoding";

	//$NON-NLS-1$
	/*
	 * The {@code Location} header.
	 * @since 4.7
	 */
	public const string HDR_LOCATION = "Location";

	//$NON-NLS-1$
	/* The {@code gzip} encoding value for {@link #HDR_ACCEPT_ENCODING}. */
	public const string ENCODING_GZIP = "gzip";

	//$NON-NLS-1$
	/*
	 * The {@code x-gzip} encoding value for {@link #HDR_ACCEPT_ENCODING}.
	 * @since 4.6
	 */
	public const string ENCODING_X_GZIP = "x-gzip";

	//$NON-NLS-1$
	/* The standard {@code text/plain} MIME type. */
	public const string TEXT_PLAIN = "text/plain";

	//$NON-NLS-1$
	/* The {@code Authorization} header. */
	public const string HDR_AUTHORIZATION = "Authorization";

	//$NON-NLS-1$
	/* The {@code WWW-Authenticate} header. */
	public const string HDR_WWW_AUTHENTICATE = "WWW-Authenticate";

	//$NON-NLS-1$
	/*
	 * The {@code Cookie} header.
	 *
	 * @since 5.4
	 */
	public const string HDR_COOKIE = "Cookie";

	//$NON-NLS-1$
	/*
	 * The {@code Set-Cookie} header.
	 *
	 * @since 5.4
	 */
	public const string HDR_SET_COOKIE = "Set-Cookie";

	//$NON-NLS-1$
	/*
	 * The {@code Set-Cookie2} header.
	 *
	 * @since 5.4
	 */
	public const string HDR_SET_COOKIE2 = "Set-Cookie2";

	//$NON-NLS-1$
	private static Set<string> configuredHttpsProtocols;

	/*
	 * URL encode a value string into an output buffer.
	 *
	 * @param urlstr
	 *            the output buffer.
	 * @param key
	 *            value which must be encoded to protected special characters.
	 */
	public static void Encode(StringBuilder urlstr, string key) {
		if (key == null || key.Length == 0) {
			return;
		}
		urlstr.Append(URLEncoder.Encode(key, StandardCharsets.UTF_8));
	}

	/*
	 * Translates the provided URL into application/x-www-form-urlencoded
	 * format.
	 *
	 * @param url
	 *            The URL to translate.
	 * @param keepPathSlash
	 *            Whether or not to keep "/" in the URL (i.e. don't translate
	 *            them to "%2F").
	 *
	 * @return The translated URL.
	 * @since 5.13.1
	 */
	public static string UrlEncode(string url, bool keepPathSlash) {
		string encoded;
		encoded = URLEncoder.Encode(url, StandardCharsets.UTF_8);
		if (keepPathSlash) {
			encoded = encoded.Replace("%2F", "/");
			//$NON-NLS-1$ //$NON-NLS-2$
		}
		return encoded;
	}

	/*
	 * Get the HTTP response code from the request.
	 * <p>
	 * Roughly the same as <code>c.getResponseCode()</code> but the
	 * ConnectException is translated to be more understandable.
	 *
	 * @param c
	 *            connection the code should be obtained from.
	 * @return r HTTP status code, usually 200 to indicate success. See
	 *         {@link org.eclipse.jgit.transport.http.HttpConnection} for other
	 *         defined constants.
	 * @throws java.io.IOException
	 *             communications error prevented obtaining the response code.
	 * @since 3.3
	 */
	public static int Response(HttpConnection c) {
		try {
			return c.GetResponseCode();
		}
		catch (ConnectException ce) {
			URL url = c.GetURL();
			string host = (url == null) ? "<null>" : url.GetHost();
			//$NON-NLS-1$
			// The standard J2SE error message is not very useful.
			//
			if ("Connection timed out: connect".Equals(ce.Message)) {
				throw new ConnectException(MessageFormat.Format(JGitText.Get().connectionTimeOut, host));
			}
			throw new ConnectException(ce.Message + " " + host);
			//$NON-NLS-1$
		}
	}

	/*
	 * Get the HTTP response code from the request.
	 * <p>
	 * Roughly the same as <code>c.getResponseCode()</code> but the
	 * ConnectException is translated to be more understandable.
	 *
	 * @param c
	 *            connection the code should be obtained from.
	 * @return r HTTP status code, usually 200 to indicate success. See
	 *         {@link org.eclipse.jgit.transport.http.HttpConnection} for other
	 *         defined constants.
	 * @throws java.io.IOException
	 *             communications error prevented obtaining the response code.
	 */
	public static int Response(HttpURLConnection c) {
		try {
			return c.GetResponseCode();
		}
		catch (ConnectException ce) {
			URL url = c.GetURL();
			string host = (url == null) ? "<null>" : url.GetHost();
			//$NON-NLS-1$
			// The standard J2SE error message is not very useful.
			//
			if ("Connection timed out: connect".Equals(ce.Message)) {
				throw new ConnectException(MessageFormat.Format(JGitText.Get().connectionTimeOut, host));
			}
			throw new ConnectException(ce.Message + " " + host);
			//$NON-NLS-1$
		}
	}

	/*
	 * Extract a HTTP header from the response.
	 *
	 * @param c
	 *            connection the header should be obtained from.
	 * @param headerName
	 *            the header name
	 * @return the header value
	 * @throws java.io.IOException
	 *             communications error prevented obtaining the header.
	 * @since 4.7
	 */
	public static string ResponseHeader(HttpConnection c, string headerName) {
		return c.GetHeaderField(headerName);
	}

	/*
	 * Determine the proxy server (if any) needed to obtain a URL.
	 *
	 * @param proxySelector
	 *            proxy support for the caller.
	 * @param u
	 *            location of the server caller wants to talk to.
	 * @return proxy to communicate with the supplied URL.
	 * @throws java.net.ConnectException
	 *             the proxy could not be computed as the supplied URL could not
	 *             be read. This failure should never occur.
	 */
	public static Proxy ProxyFor(ProxySelector proxySelector, URL u) {
		try {
			URI uri = new URI(u.GetProtocol(), null, u.GetHost(), u.GetPort(), null, null, null);
			return proxySelector.Select(uri).Get(0);
		}
		catch (URISyntaxException e) {
			ConnectException err;
			err = new ConnectException(MessageFormat.Format(JGitText.Get().cannotDetermineProxyFor, u));
			err.InitCause(e);
			throw err;
		}
	}

	/*
	 * Disable SSL and hostname verification for given HTTP connection
	 *
	 * @param conn
	 *            a {@link org.eclipse.jgit.transport.http.HttpConnection}
	 *            object.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 4.3
	 */
	public static void DisableSslVerify(HttpConnection conn) {
		TrustManager[] trustAllCerts = new TrustManager[] { new NoCheckX509TrustManager() };
		try {
			conn.Configure(null, trustAllCerts, null);
			conn.SetHostnameVerifier(new HostnameVerifierLambda((name, session) => true));
		}
		catch (KeyManagementException e) {
			throw new System.IO.IOException(e.Message, e);
		}
		catch (NoSuchAlgorithmException e) {
			throw new System.IO.IOException(e.Message, e);
		}
	}

	/*
	 * Enables all supported TLS protocol versions on the socket given. If
	 * system property "https.protocols" is set, only protocols specified there
	 * are enabled.
	 * <p>
	 * This is primarily a mechanism to deal with using TLS on IBM JDK. IBM JDK
	 * returns sockets that support all TLS protocol versions but have only the
	 * one specified in the context enabled. Oracle or OpenJDK return sockets
	 * that have all available protocols enabled already, up to the one
	 * specified.
	 * <p>
	 * <br>
	 * <table>
	 * <caption>TLS versions</caption>
	 * <tr>
	 * <td>SSLContext.getInstance()</td>
	 * <td>OpenJDK</td>
	 * <td>IDM JDK</td>
	 * </tr>
	 * <tr>
	 * <td>"TLS"</td>
	 * <td>Supported: TLSv1, TLSV1.1, TLSv1.2 (+ TLSv1.3)<br>
	 * Enabled: TLSv1, TLSV1.1, TLSv1.2 (+ TLSv1.3)</td>
	 * <td>Supported: TLSv1, TLSV1.1, TLSv1.2<br>
	 * Enabled: TLSv1</td>
	 * </tr>
	 * <tr>
	 * <td>"TLSv1.2"</td>
	 * <td>Supported: TLSv1, TLSV1.1, TLSv1.2<br>
	 * Enabled: TLSv1, TLSV1.1, TLSv1.2</td>
	 * <td>Supported: TLSv1, TLSV1.1, TLSv1.2<br>
	 * Enabled: TLSv1.2</td>
	 * </tr>
	 * </table>
	 *
	 * @param socket
	 *            to configure
	 * @see <a href=
	 *      "https://www.ibm.com/support/knowledgecenter/en/SSYKE2_8.0.0/com.ibm.java.security.component.80.doc/security-component/jsse2Docs/matchsslcontext_tls.html">Behavior
	 *      of SSLContext.getInstance("TLS") on IBM JDK</a>
	 * @see <a href=
	 *      "https://docs.oracle.com/javase/8/docs/technotes/guides/security/jsse/JSSERefGuide.html#InstallationAndCustomization">Customizing
	 *      JSSE about https.protocols</a>
	 * @since 5.7
	 */
	public static void ConfigureTLS(SSLSocket socket) {
		// 1. Enable all available TLS protocol versions
		Set<string> enabled = new LinkedHashSet<string>(Arrays.AsList<string>(socket.GetEnabledProtocols()));
		foreach (string s in socket.GetSupportedProtocols()) {
			if (s.StartsWithOrdinal("TLS")) {
				//$NON-NLS-1$
				enabled.Add(s);
			}
		}
		// 2. Respect the https.protocols system property
		Set<string> configured = GetConfiguredProtocols();
		if (!configured.IsEmpty()) {
			enabled.RetainAll(configured);
		}
		if (!enabled.IsEmpty()) {
			socket.SetEnabledProtocols(enabled.ToArray<string>(new string[0]));
		}
	}

	private static Set<string> GetConfiguredProtocols() {
		Set<string> result = configuredHttpsProtocols;
		if (result == null) {
			string configured = GetProperty("https.protocols");
			//$NON-NLS-1$
			if (StringUtils.IsEmptyOrNull(configured)) {
				result = Collections.EmptySet<string>();
			}
			else {
				result = new LinkedHashSet<string>(Arrays.AsList<string>(configured.SplitRegex("\\s*,\\s*")));
				//$NON-NLS-1$
			}
			configuredHttpsProtocols = result;
		}
		return result;
	}

	private static string GetProperty(string property) {
		try {
			return SystemReader.GetInstance().GetProperty(property);
		}
		catch (System.Security.SecurityException e) {
			LOG.Warn(JGitText.Get().failedReadHttpsProtocols, e);
			return null;
		}
	}

	/*
	 * Scan a RFC 7230 token as it appears in HTTP headers.
	 *
	 * @param header
	 *            to scan in
	 * @param from
	 *            index in {@code header} to start scanning at
	 * @return the index after the token, that is, on the first non-token
	 *         character or {@code header.length}
	 * @throws IndexOutOfBoundsException
	 *             if {@code from < 0} or {@code from > header.length()}
	 *
	 * @see <a href="https://tools.ietf.org/html/rfc7230#appendix-B">RFC 7230,
	 *      Appendix B: Collected Grammar; "token" production</a>
	 * @since 5.10
	 */
	public static int ScanToken(string header, int from) {
		int length = header.Length;
		int i = from;
		if (i < 0 || i > length) {
			throw new System.IndexOutOfRangeException();
		}
		while (i < length) {
			char c = header[i];
			switch (c) {
			case '!':
			case '#':
			case '$':
			case '%':
			case '&':
			case '\'':
			case '*':
			case '+':
			case '-':
			case '.':
			case '^':
			case '_':
			case '`':
			case '|':
			case '~':
			case '0':
			case '1':
			case '2':
			case '3':
			case '4':
			case '5':
			case '6':
			case '7':
			case '8':
			case '9':
				i++;
				break;
			default:
				if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')) {
					i++;
					break;
				}
				return i;
			}
		}
		return i;
	}

	private HttpSupport() {
		// Utility class only.
	}
}
