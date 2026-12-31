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
using IHttpConnection = NGit.Transport.Http.IHttpConnection;
using JGitText = NGit.Internal.JGitText;
using NoCheckX509TrustManager = NGit.Transport.Http.NoCheckX509TrustManager;

/// <summary>Extra utilities to support usage of HTTP.</summary>
public class HttpSupport {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(HttpSupport));

	/// <summary>The <c>GET</c> HTTP method.</summary>
	[Sharpen.JavaName("METHOD_GET")] public const string MethodGet = "GET";

	//$NON-NLS-1$
	/// <summary>The <c>HEAD</c> HTTP method.</summary>
	[Sharpen.JavaName("METHOD_HEAD")] public const string MethodHead = "HEAD";

	//$NON-NLS-1$
	/// <summary>The <c>POST</c> HTTP method.</summary>
	[Sharpen.JavaName("METHOD_PUT")] public const string MethodPut = "PUT";

	//$NON-NLS-1$
	/// <summary>The <c>POST</c> HTTP method.</summary>
	[Sharpen.JavaName("METHOD_POST")] public const string MethodPost = "POST";

	//$NON-NLS-1$
	/// <summary>The <c>Cache-Control</c> header.</summary>
	[Sharpen.JavaName("HDR_CACHE_CONTROL")] public const string HdrCacheControl = "Cache-Control";

	//$NON-NLS-1$
	/// <summary>The <c>Pragma</c> header.</summary>
	[Sharpen.JavaName("HDR_PRAGMA")] public const string HdrPragma = "Pragma";

	//$NON-NLS-1$
	/// <summary>The <c>User-Agent</c> header.</summary>
	[Sharpen.JavaName("HDR_USER_AGENT")] public const string HdrUserAgent = "User-Agent";

	//$NON-NLS-1$
	/// <summary>The <c>Server</c> header.</summary>
	[Sharpen.JavaName("HDR_SERVER")] public const string HdrServer = "Server";

	//$NON-NLS-1$
	/// <summary>The <c>Date</c> header.</summary>
	[Sharpen.JavaName("HDR_DATE")] public const string HdrDate = "Date";

	//$NON-NLS-1$
	/// <summary>The <c>Expires</c> header.</summary>
	[Sharpen.JavaName("HDR_EXPIRES")] public const string HdrExpires = "Expires";

	//$NON-NLS-1$
	/// <summary>The <c>ETag</c> header.</summary>
	[Sharpen.JavaName("HDR_ETAG")] public const string HdrEtag = "ETag";

	//$NON-NLS-1$
	/// <summary>The <c>If-None-Match</c> header.</summary>
	[Sharpen.JavaName("HDR_IF_NONE_MATCH")] public const string HdrIfNoneMatch = "If-None-Match";

	//$NON-NLS-1$
	/// <summary>The <c>Last-Modified</c> header.</summary>
	[Sharpen.JavaName("HDR_LAST_MODIFIED")] public const string HdrLastModified = "Last-Modified";

	//$NON-NLS-1$
	/// <summary>The <c>If-Modified-Since</c> header.</summary>
	[Sharpen.JavaName("HDR_IF_MODIFIED_SINCE")] public const string HdrIfModifiedSince = "If-Modified-Since";

	//$NON-NLS-1$
	/// <summary>The <c>Accept</c> header.</summary>
	[Sharpen.JavaName("HDR_ACCEPT")] public const string HdrAccept = "Accept";

	//$NON-NLS-1$
	/// <summary>The <c>Content-Type</c> header.</summary>
	[Sharpen.JavaName("HDR_CONTENT_TYPE")] public const string HdrContentType = "Content-Type";

	//$NON-NLS-1$
	/// <summary>The <c>Content-Length</c> header.</summary>
	[Sharpen.JavaName("HDR_CONTENT_LENGTH")] public const string HdrContentLength = "Content-Length";

	//$NON-NLS-1$
	/// <summary>The <c>Content-Encoding</c> header.</summary>
	[Sharpen.JavaName("HDR_CONTENT_ENCODING")] public const string HdrContentEncoding = "Content-Encoding";

	//$NON-NLS-1$
	/// <summary>The <c>Content-Range</c> header.</summary>
	[Sharpen.JavaName("HDR_CONTENT_RANGE")] public const string HdrContentRange = "Content-Range";

	//$NON-NLS-1$
	/// <summary>The <c>Accept-Ranges</c> header.</summary>
	[Sharpen.JavaName("HDR_ACCEPT_RANGES")] public const string HdrAcceptRanges = "Accept-Ranges";

	//$NON-NLS-1$
	/// <summary>The <c>If-Range</c> header.</summary>
	[Sharpen.JavaName("HDR_IF_RANGE")] public const string HdrIfRange = "If-Range";

	//$NON-NLS-1$
	/// <summary>The <c>Range</c> header.</summary>
	[Sharpen.JavaName("HDR_RANGE")] public const string HdrRange = "Range";

	//$NON-NLS-1$
	/// <summary>The <c>Accept-Encoding</c> header.</summary>
	[Sharpen.JavaName("HDR_ACCEPT_ENCODING")] public const string HdrAcceptEncoding = "Accept-Encoding";

	//$NON-NLS-1$
	/// <summary>The <c>Transfer-Encoding</c> header.</summary>
	[Sharpen.JavaName("HDR_TRANSFER_ENCODING")] public const string HdrTransferEncoding = "Transfer-Encoding";

	//$NON-NLS-1$
	/// <summary>The <c>Location</c> header.</summary>
	[Sharpen.JavaName("HDR_LOCATION")] public const string HdrLocation = "Location";

	//$NON-NLS-1$
	/// <summary>The <c>gzip</c> encoding value for <see cref="HttpSupport.HdrAcceptEncoding"/>.</summary>
	[Sharpen.JavaName("ENCODING_GZIP")] public const string EncodingGzip = "gzip";

	//$NON-NLS-1$
	/// <summary>The <c>x-gzip</c> encoding value for <see cref="HttpSupport.HdrAcceptEncoding"/>.</summary>
	[Sharpen.JavaName("ENCODING_X_GZIP")] public const string EncodingXGzip = "x-gzip";

	//$NON-NLS-1$
	/// <summary>The standard <c>text/plain</c> MIME type.</summary>
	[Sharpen.JavaName("TEXT_PLAIN")] public const string TextPlain = "text/plain";

	//$NON-NLS-1$
	/// <summary>The <c>Authorization</c> header.</summary>
	[Sharpen.JavaName("HDR_AUTHORIZATION")] public const string HdrAuthorization = "Authorization";

	//$NON-NLS-1$
	/// <summary>The <c>WWW-Authenticate</c> header.</summary>
	[Sharpen.JavaName("HDR_WWW_AUTHENTICATE")] public const string HdrWwwAuthenticate = "WWW-Authenticate";

	//$NON-NLS-1$
	/// <summary>The <c>Cookie</c> header.</summary>
	[Sharpen.JavaName("HDR_COOKIE")] public const string HdrCookie = "Cookie";

	//$NON-NLS-1$
	/// <summary>The <c>Set-Cookie</c> header.</summary>
	[Sharpen.JavaName("HDR_SET_COOKIE")] public const string HdrSetCookie = "Set-Cookie";

	//$NON-NLS-1$
	/// <summary>The <c>Set-Cookie2</c> header.</summary>
	[Sharpen.JavaName("HDR_SET_COOKIE2")] public const string HdrSetCookie2 = "Set-Cookie2";

	//$NON-NLS-1$
	private static Set<string> configuredHttpsProtocols;

	/// <summary>URL encode a value string into an output buffer.</summary>
	/// <param name="urlstr">the output buffer.</param>
	/// <param name="key">value which must be encoded to protected special characters.</param>
	public static void Encode(StringBuilder urlstr, string key) {
		if (key == null || key.Length == 0) {
			return;
		}
		urlstr.Append(URLEncoder.Encode(key, StandardCharsets.UTF_8));
	}

	/// <summary>
	/// Translates the provided URL into application/x-www-form-urlencoded
	/// format.
	/// </summary>
	/// <param name="url">The URL to translate.</param>
	/// <param name="keepPathSlash">
	/// Whether or not to keep "/" in the URL (i.e. don't translate
	///            them to "%2F").
	/// </param>
	/// <returns>The translated URL.</returns>
	public static string UrlEncode(string url, bool keepPathSlash) {
		string encoded;
		encoded = URLEncoder.Encode(url, StandardCharsets.UTF_8);
		if (keepPathSlash) {
			encoded = encoded.Replace("%2F", "/");
			//$NON-NLS-1$ //$NON-NLS-2$
		}
		return encoded;
	}

	/// <summary>Get the HTTP response code from the request.</summary>
	/// <param name="c">connection the code should be obtained from.</param>
	/// <returns>
	/// r HTTP status code, usually 200 to indicate success. See
	///         <see cref="IHttpConnection"/> for other
	///         defined constants.
	/// </returns>
	/// <exception cref="System.IO.IOException">communications error prevented obtaining the response code.</exception>
	/// <remarks>
	/// Roughly the same as <c>c.getResponseCode()</c> but the
	/// ConnectException is translated to be more understandable.
	/// </remarks>
	public static int Response(IHttpConnection c) {
		try {
			return c.ResponseCode;
		}
		catch (ConnectException ce) {
			URL url = c.URL;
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

	/// <summary>Get the HTTP response code from the request.</summary>
	/// <param name="c">connection the code should be obtained from.</param>
	/// <returns>
	/// r HTTP status code, usually 200 to indicate success. See
	///         <see cref="IHttpConnection"/> for other
	///         defined constants.
	/// </returns>
	/// <exception cref="System.IO.IOException">communications error prevented obtaining the response code.</exception>
	/// <remarks>
	/// Roughly the same as <c>c.getResponseCode()</c> but the
	/// ConnectException is translated to be more understandable.
	/// </remarks>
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

	/// <summary>Extract a HTTP header from the response.</summary>
	/// <param name="c">connection the header should be obtained from.</param>
	/// <param name="headerName">the header name</param>
	/// <returns>the header value</returns>
	/// <exception cref="System.IO.IOException">communications error prevented obtaining the header.</exception>
	public static string ResponseHeader(IHttpConnection c, string headerName) {
		return c.GetHeaderField(headerName);
	}

	/// <summary>Determine the proxy server (if any) needed to obtain a URL.</summary>
	/// <param name="proxySelector">proxy support for the caller.</param>
	/// <param name="u">location of the server caller wants to talk to.</param>
	/// <returns>proxy to communicate with the supplied URL.</returns>
	/// <remarks>
	/// Throws <c>java.net.ConnectException</c> the proxy could not be computed as the supplied URL could not
	///             be read. This failure should never occur.
	/// </remarks>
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

	/// <summary>Disable SSL and hostname verification for given HTTP connection</summary>
	/// <param name="conn">
	/// a <see cref="IHttpConnection"/>
	///            object.
	/// </param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static void DisableSslVerify(IHttpConnection conn) {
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

	/// <summary>
	/// Enables all supported TLS protocol versions on the socket given. If
	/// system property "https.protocols" is set, only protocols specified there
	/// are enabled.
	/// </summary>
	/// <param name="socket">to configure</param>
	/// <seealso href="https://www.ibm.com/support/knowledgecenter/en/SSYKE2_8.0.0/com.ibm.java.security.component.80.doc/security-component/jsse2Docs/matchsslcontext_tls.html"/>
	/// <seealso href="https://docs.oracle.com/javase/8/docs/technotes/guides/security/jsse/JSSERefGuide.html#InstallationAndCustomization"/>
	/// <remarks>
	/// <para>
	/// This is primarily a mechanism to deal with using TLS on IBM JDK. IBM JDK
	/// returns sockets that support all TLS protocol versions but have only the
	/// one specified in the context enabled. Oracle or OpenJDK return sockets
	/// that have all available protocols enabled already, up to the one
	/// specified.
	/// </para><para>
	///
	/// TLS versions
	///
	/// SSLContext.getInstance()
	/// OpenJDK
	/// IDM JDK
	///
	/// "TLS"
	/// Supported: TLSv1, TLSV1.1, TLSv1.2 (+ TLSv1.3)
	/// Enabled: TLSv1, TLSV1.1, TLSv1.2 (+ TLSv1.3)
	/// Supported: TLSv1, TLSV1.1, TLSv1.2
	/// Enabled: TLSv1
	///
	/// "TLSv1.2"
	/// Supported: TLSv1, TLSV1.1, TLSv1.2
	/// Enabled: TLSv1, TLSV1.1, TLSv1.2
	/// Supported: TLSv1, TLSV1.1, TLSv1.2
	/// Enabled: TLSv1.2
	///
	/// </para>
	/// </remarks>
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
			Log.Warn(JGitText.Get().failedReadHttpsProtocols, e);
			return null;
		}
	}

	/// <summary>Scan a RFC 7230 token as it appears in HTTP headers.</summary>
	/// <param name="header">to scan in</param>
	/// <param name="from">index in <c>header</c> to start scanning at</param>
	/// <returns>
	/// the index after the token, that is, on the first non-token
	///         character or <c>header.length</c>
	/// </returns>
	/// <seealso href="https://tools.ietf.org/html/rfc7230#appendix-B"/>
	/// <remarks>
	/// Throws <c>IndexOutOfBoundsException</c> if <c>from &lt; 0</c> or <c>from &gt; header.length()</c>
	/// </remarks>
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
