/*
 * Copyright (C) 2008, 2010 Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2013, Matthias Sohn <matthias.sohn@sap.com>
 * Copyright (C) 2017, 2020 Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using Constants = NGit.Constants;
using DisabledOutputStream = NGit.Util.Io.DisabledOutputStream;
using FS = NGit.Util.FS;
using HttpConnection = NGit.Transport.Http.HttpConnection;
using HttpConnectionFactory = NGit.Transport.Http.HttpConnectionFactory;
using HttpConnectionFactory2 = NGit.Transport.Http.HttpConnectionFactory2;
using HttpSupport = NGit.Util.HttpSupport;
using IO = NGit.Util.IO;
using JGitText = NGit.Internal.JGitText;
using NetscapeCookieFile = NGit.Internal.Transport.Http.NetscapeCookieFile;
using NetscapeCookieFileCache = NGit.Internal.Transport.Http.NetscapeCookieFileCache;
using NoRemoteRepositoryException = NGit.Errors.NoRemoteRepositoryException;
using NotSupportedException = NGit.Errors.NotSupportedException;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using PackProtocolException = NGit.Errors.PackProtocolException;
using ProgressMonitor = NGit.ProgressMonitor;
using RawParseUtils = NGit.Util.RawParseUtils;
using Ref = NGit.Ref;
using RefDirectory = NGit.Internal.Storage.File.RefDirectory;
using Repository = NGit.Repository;
using SilentInputStream = NGit.Util.Io.SilentInputStream;
using StoredConfig = NGit.StoredConfig;
using StringUtils = NGit.Util.StringUtils;
using SymbolicRef = NGit.SymbolicRef;
using SystemReader = NGit.Util.SystemReader;
using TemporaryBuffer = NGit.Util.TemporaryBuffer;
using TransportException = NGit.Errors.TransportException;
using UnionInputStream = NGit.Util.Io.UnionInputStream;

/*
 * Transport over HTTP and FTP protocols.
 * <p>
 * If the transport is using HTTP and the remote HTTP service is Git-aware
 * (speaks the "smart-http protocol") this client will automatically take
 * advantage of the additional Git-specific HTTP extensions. If the remote
 * service does not support these extensions, the client will degrade to direct
 * file fetching.
 * <p>
 * If the remote (server side) repository does not have the specialized Git
 * support, object files are retrieved directly through standard HTTP GET (or
 * binary FTP GET) requests. This make it easy to serve a Git repository through
 * a standard web host provider that does not offer specific support for Git.
 *
 * @see WalkFetchConnection
 */
public class TransportHttp : HttpTransport, WalkTransport, PackTransport {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(TransportHttp));

	private const string SVC_UPLOAD_PACK = "git-upload-pack";

	//$NON-NLS-1$
	private const string SVC_RECEIVE_PACK = "git-receive-pack";

	//$NON-NLS-1$
	private static readonly byte[] VERSION = "version".GetBytes(StandardCharsets.US_ASCII);

	/*
	 * Accept-Encoding header in the HTTP request
	 * (https://www.w3.org/Protocols/rfc2616/rfc2616-sec14.html).
	 *
	 * @since 4.6
	 */
	public class AcceptEncoding : Sharpen.Enum {
		/*
		 * Do not specify an Accept-Encoding header. In most servers this
		 * results in the content being transmitted as-is.
		 */
		public static readonly AcceptEncoding UNSPECIFIED = (AcceptEncoding)new AcceptEncoding().Init("UNSPECIFIED", 0);

		/*
		 * Accept gzip content encoding.
		 */
		public static readonly AcceptEncoding GZIP = (AcceptEncoding)new AcceptEncoding().Init("GZIP", 1);

		private static readonly AcceptEncoding[] values_ = { UNSPECIFIED, GZIP };

		public static AcceptEncoding[] Values() {
			return (AcceptEncoding[])values_.Clone();
		}

		public static AcceptEncoding ValueOf(string name) {
			return (AcceptEncoding)Sharpen.Enum.ValueOf(typeof(AcceptEncoding), name);
		}
	}

	internal sealed class TransportProtocol_1 : TransportProtocol {
		internal TransportProtocol_1() {
			Init_();
		}

		internal readonly string[] schemeNames = new string[] { "http", "https" };

		//$NON-NLS-1$ //$NON-NLS-2$
		internal Set<string> schemeSet;

		public override string GetName() {
			return JGitText.Get().transportProtoHTTP;
		}

		public override Set<string> GetSchemes() {
			return schemeSet;
		}

		public override Set<TransportProtocol.URIishField> GetRequiredFields() {
			return Collections.UnmodifiableSet<TransportProtocol.URIishField>(EnumSet.Of<TransportProtocol.URIishField>(TransportProtocol.URIishField.HOST, TransportProtocol.URIishField.PATH));
		}

		public override Set<TransportProtocol.URIishField> GetOptionalFields() {
			return Collections.UnmodifiableSet<TransportProtocol.URIishField>(EnumSet.Of<TransportProtocol.URIishField>(TransportProtocol.URIishField.USER, TransportProtocol.URIishField.PASS, TransportProtocol.URIishField.PORT));
		}

		public override int GetDefaultPort() {
			return 80;
		}

		public override Transport Open(URIish uri, Repository local, string remoteName) {
			return new TransportHttp(local, uri);
		}

		public override Transport Open(URIish uri) {
			return new TransportHttp(uri);
		}

		private void Init_() {
			schemeSet = Collections.UnmodifiableSet<string>(new LinkedHashSet<string>(Arrays.AsList<string>(schemeNames)));
		}
	}

	internal static readonly TransportProtocol PROTO_HTTP = new TransportProtocol_1();

	internal sealed class TransportProtocol_2 : TransportProtocol {
		internal TransportProtocol_2() {
		}

		public override string GetName() {
			return JGitText.Get().transportProtoFTP;
		}

		public override Set<string> GetSchemes() {
			return Collections.Singleton<string>("ftp");
			//$NON-NLS-1$
		}

		public override Set<TransportProtocol.URIishField> GetRequiredFields() {
			return Collections.UnmodifiableSet<TransportProtocol.URIishField>(EnumSet.Of<TransportProtocol.URIishField>(TransportProtocol.URIishField.HOST, TransportProtocol.URIishField.PATH));
		}

		public override Set<TransportProtocol.URIishField> GetOptionalFields() {
			return Collections.UnmodifiableSet<TransportProtocol.URIishField>(EnumSet.Of<TransportProtocol.URIishField>(TransportProtocol.URIishField.USER, TransportProtocol.URIishField.PASS, TransportProtocol.URIishField.PORT));
		}

		public override int GetDefaultPort() {
			return 21;
		}

		public override Transport Open(URIish uri, Repository local, string remoteName) {
			return new TransportHttp(local, uri);
		}
	}

	internal static readonly TransportProtocol PROTO_FTP = new TransportProtocol_2();

	/*
	 * The current URI we're talking to. The inherited (final) field
	 * {@link #uri} stores the original URI; {@code currentUri} may be different
	 * after redirects.
	 */
	private URIish currentUri;

	private URL baseUrl;

	private URL objectsUrl;

	private readonly HttpConfig http;

	private readonly ProxySelector proxySelector;

	private bool useSmartHttp = true;

	private HttpAuthMethod authMethod = HttpAuthMethod.Type.NONE.Method(null);

	private Map<string, string> headers;

	private bool sslVerify;

	private bool sslFailure = false;

	private HttpConnectionFactory factory;

	private HttpConnectionFactory2.GitSession gitSession;

	private bool factoryUsed;

	/*
	 * All stored cookies bound to this repo (independent of the baseUrl)
	 */
	private readonly NetscapeCookieFile cookieFile;

	/*
	 * The cookies to be sent with each request to the given {@link #baseUrl}.
	 * Filtered view on top of {@link #cookieFile} where only cookies which
	 * apply to the current url are left. This set needs to be filtered for
	 * expired entries each time prior to sending them.
	 */
	private readonly Set<HttpCookie> relevantCookies;

	internal TransportHttp(Repository local, URIish uri) : base(local, uri) {
		SetURI(uri);
		http = new HttpConfig(local.GetConfig(), uri);
		proxySelector = ProxySelector.GetDefault();
		sslVerify = http.IsSslVerify();
		cookieFile = GetCookieFileFromConfig(http);
		relevantCookies = FilterCookies(cookieFile, baseUrl);
		factory = HttpTransport.GetConnectionFactory();
	}

	/*
	 * Create a minimal HTTP transport with default configuration values.
	 *
	 * @param uri
	 *            URI to create a HTTP transport for
	 * @throws NotSupportedException
	 *             if URI is not supported by JGit
	 */
	internal TransportHttp(URIish uri) : base(uri) {
		SetURI(uri);
		http = new HttpConfig(uri);
		proxySelector = ProxySelector.GetDefault();
		sslVerify = http.IsSslVerify();
		cookieFile = GetCookieFileFromConfig(http);
		relevantCookies = FilterCookies(cookieFile, baseUrl);
		factory = HttpTransport.GetConnectionFactory();
	}

	private URL ToURL(URIish urish) {
		string uriString = urish.ToString();
		if (!uriString.EndsWithOrdinal("/")) {
			//$NON-NLS-1$
			uriString += '/';
		}
		return new URL(uriString);
	}

	/*
	 * Set uri a {@link org.eclipse.jgit.transport.URIish} object.
	 *
	 * @param uri
	 *            a {@link org.eclipse.jgit.transport.URIish} object.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             if URI is not supported by JGit
	 * @since 4.9
	 */
	protected internal virtual void SetURI(URIish uri) {
		try {
			currentUri = uri;
			baseUrl = ToURL(uri);
			objectsUrl = new URL(baseUrl, "objects/");
			//$NON-NLS-1$
		}
		catch (MalformedURLException e) {
			throw new NotSupportedException(MessageFormat.Format(JGitText.Get().invalidURL, uri), e);
		}
	}

	/*
	 * Toggle whether or not smart HTTP transport should be used.
	 * <p>
	 * This flag exists primarily to support backwards compatibility testing
	 * within a testing framework, there is no need to modify it in most
	 * applications.
	 *
	 * @param on
	 *            if {@code true} (default), smart HTTP is enabled.
	 */
	public virtual void SetUseSmartHttp(bool on) {
		useSmartHttp = on;
	}

	// Closed by caller
	private FetchConnection GetConnection(HttpConnection c, InputStream @in, string service, Collection<RefSpec> refSpecs, params string[] additionalPatterns) {
		BaseConnection f;
		if (IsSmartHttp(c, service)) {
			InputStream withMark = @in.MarkSupported() ? @in : new BufferedInputStream(@in);
			ReadSmartHeaders(withMark, service);
			f = new TransportHttp.SmartHttpFetchConnection(this, withMark, refSpecs, additionalPatterns);
		}
		else {
			// Assume this server doesn't support smart HTTP fetch
			// and fall back on dumb object walking.
			f = NewDumbConnection(@in);
		}
		f.SetPeerUserAgent(c.GetHeaderField(HttpSupport.HDR_SERVER));
		return (FetchConnection)f;
	}

	/*
	 * Sets the {@link HttpConnectionFactory} to be used by this
	 * {@link TransportHttp} instance.
	 * <p>
	 * If no factory is set explicitly, the {@link TransportHttp} instance uses
	 * the {@link HttpTransport#getConnectionFactory() globally defined
	 * factory}.
	 * </p>
	 *
	 * @param customFactory
	 *            the {@link HttpConnectionFactory} to use
	 * @throws IllegalStateException
	 *             if an HTTP/HTTPS connection has already been opened on this
	 *             {@link TransportHttp} instance
	 * @since 5.11
	 */
	public virtual void SetHttpConnectionFactory(HttpConnectionFactory customFactory) {
		if (factoryUsed) {
			throw new System.InvalidOperationException(JGitText.Get().httpFactoryInUse);
		}
		factory = customFactory;
	}

	/*
	 * Retrieves the {@link HttpConnectionFactory} used by this
	 * {@link TransportHttp} instance.
	 *
	 * @return the {@link HttpConnectionFactory}
	 * @since 5.11
	 */
	public virtual HttpConnectionFactory GetHttpConnectionFactory() {
		return factory;
	}

	/*
	 * Sets preemptive Basic HTTP authentication. If the given {@code username}
	 * or {@code password} is empty or {@code null}, no preemptive
	 * authentication will be done. If {@code username} and {@code password} are
	 * set, they will override authority information from the URI
	 * ("user:password@").
	 * <p>
	 * If the connection encounters redirects, the pre-authentication will be
	 * cleared if the redirect goes to a different host.
	 * </p>
	 *
	 * @param username
	 *            to use
	 * @param password
	 *            to use
	 * @throws IllegalStateException
	 *             if an HTTP/HTTPS connection has already been opened on this
	 *             {@link TransportHttp} instance
	 * @since 5.11
	 */
	public virtual void SetPreemptiveBasicAuthentication(string username, string password) {
		if (factoryUsed) {
			throw new System.InvalidOperationException(JGitText.Get().httpPreAuthTooLate);
		}
		if (StringUtils.IsEmptyOrNull(username) || StringUtils.IsEmptyOrNull(password)) {
			authMethod = AuthFromUri(currentUri);
		}
		else {
			HttpAuthMethod basic = HttpAuthMethod.Type.BASIC.Method(null);
			basic.Authorize(username, password);
			authMethod = basic;
		}
	}

	public override FetchConnection OpenFetch() {
		return OpenFetch(Collections.EmptyList<RefSpec>());
	}

	public override FetchConnection OpenFetch(Collection<RefSpec> refSpecs, params string[] additionalPatterns) {
		string service = SVC_UPLOAD_PACK;
		try {
			TransferConfig.ProtocolVersion gitProtocol = protocol;
			if (gitProtocol == null) {
				gitProtocol = TransferConfig.ProtocolVersion.V2;
			}
			HttpConnection c = Connect(service, gitProtocol);
			using (InputStream @in = OpenInputStream(c))
			{
				return GetConnection(c, @in, service, refSpecs, additionalPatterns);
			}
		}
		catch (NotSupportedException err) {
			throw err;
		}
		catch (TransportException err) {
			throw err;
		}
		catch (System.IO.IOException err) {
			throw new TransportException(uri, JGitText.Get().errorReadingInfoRefs, err);
		}
	}

	private WalkFetchConnection NewDumbConnection(InputStream @in) {
		TransportHttp.HttpObjectDB d = new TransportHttp.HttpObjectDB(this, objectsUrl);
		Map<string, Ref> refs;
		using (BufferedReader br = ToBufferedReader(@in))
		{
			refs = d.ReadAdvertisedImpl(br);
		}
		if (!refs.ContainsKey(Constants.HEAD)) {
			// If HEAD was not published in the info/refs file (it usually
			// is not there) download HEAD by itself as a loose file and do
			// the resolution by hand.
			//
			HttpConnection conn = HttpOpen(HttpSupport.METHOD_GET, new URL(baseUrl, Constants.HEAD), TransportHttp.AcceptEncoding.GZIP);
			int status = HttpSupport.Response(conn);
			switch (status) {
			case HttpConnection.HTTP_OK:
				{
					using (BufferedReader br = ToBufferedReader(OpenInputStream(conn)))
					{
						string line = br.ReadLine();
						if (line != null && line.StartsWithOrdinal(RefDirectory.SYMREF)) {
							string target = line.Substring(RefDirectory.SYMREF.Length);
							Ref r = refs.Get(target);
							if (r == null) {
								r = new ObjectIdRef.Unpeeled(Ref.Storage.NEW, target, null);
							}
							r = new SymbolicRef(Constants.HEAD, r);
							refs.Put(r.GetName(), r);
						}
						else if (line != null && ObjectId.IsId(line)) {
							Ref r = new ObjectIdRef.Unpeeled(Ref.Storage.NETWORK, Constants.HEAD, ObjectId.FromString(line));
							refs.Put(r.GetName(), r);
						}
					}
					break;
				}
			case HttpConnection.HTTP_NOT_FOUND:
				break;
			default:
				throw new TransportException(uri, MessageFormat.Format(JGitText.Get().cannotReadHEAD, Integer.ValueOf(status), conn.GetResponseMessage()));
			}
		}
		WalkFetchConnection wfc = new WalkFetchConnection(this, d);
		wfc.Available(refs);
		return wfc;
	}

	private BufferedReader ToBufferedReader(InputStream @in) {
		return new BufferedReader(new InputStreamReader(@in, StandardCharsets.UTF_8));
	}

	public override PushConnection OpenPush() {
		string service = SVC_RECEIVE_PACK;
		try {
			HttpConnection c = Connect(service);
			using (InputStream @in = OpenInputStream(c))
			{
				if (IsSmartHttp(c, service)) {
					return SmartPush(service, c, @in);
				}
				else if (!useSmartHttp) {
					string msg = JGitText.Get().smartHTTPPushDisabled;
					throw new NotSupportedException(msg);
				}
				else {
					string msg = JGitText.Get().remoteDoesNotSupportSmartHTTPPush;
					throw new NotSupportedException(msg);
				}
			}
		}
		catch (NotSupportedException err) {
			throw err;
		}
		catch (TransportException err) {
			throw err;
		}
		catch (System.IO.IOException err) {
			throw new TransportException(uri, JGitText.Get().errorReadingInfoRefs, err);
		}
	}

	private PushConnection SmartPush(string service, HttpConnection c, InputStream @in) {
		BufferedInputStream inBuf = new BufferedInputStream(@in);
		ReadSmartHeaders(inBuf, service);
		TransportHttp.SmartHttpPushConnection p = new TransportHttp.SmartHttpPushConnection(this, inBuf);
		p.SetPeerUserAgent(c.GetHeaderField(HttpSupport.HDR_SERVER));
		return p;
	}

	public override void Close() {
		if (gitSession != null) {
			gitSession.Close();
			gitSession = null;
		}
	}

	/*
	 * Set additional headers on the HTTP connection
	 *
	 * @param headers
	 *            a map of name:values that are to be set as headers on the HTTP
	 *            connection
	 * @since 3.4
	 */
	public virtual void SetAdditionalHeaders(Map<string, string> headers) {
		this.headers = headers;
	}

	/*
	 * Get additional headers on the HTTP connection
	 *
	 * @return unmodifiable map of additional name:values that are set as
	 *         headers on the HTTP connection
	 * @since 6.6
	 */
	public virtual Map<string, string> GetAdditionalHeaders() {
		return Collections.UnmodifiableMap<string, string>(headers);
	}

	private NoRemoteRepositoryException CreateNotFoundException(URIish u, URL url, string msg) {
		string text;
		if (msg != null && !msg.IsEmpty()) {
			text = MessageFormat.Format(JGitText.Get().uriNotFoundWithMessage, url, msg);
		}
		else {
			text = MessageFormat.Format(JGitText.Get().uriNotFound, url);
		}
		return new NoRemoteRepositoryException(u, text);
	}

	private HttpAuthMethod AuthFromUri(URIish u) {
		string user = u.GetUser();
		string pass = u.GetPass();
		if (user != null && pass != null) {
			try {
				// User/password are _not_ application/x-www-form-urlencoded. In
				// particular the "+" sign would be replaced by a space.
				user = URLDecoder.Decode(user.Replace("+", "%2B"), StandardCharsets.UTF_8);
				pass = URLDecoder.Decode(pass.Replace("+", "%2B"), StandardCharsets.UTF_8);
				HttpAuthMethod basic = HttpAuthMethod.Type.BASIC.Method(null);
				basic.Authorize(user, pass);
				return basic;
			}
			catch (System.ArgumentException e) {
				LOG.Warn(JGitText.Get().httpUserInfoDecodeError, u);
			}
		}
		return HttpAuthMethod.Type.NONE.Method(null);
	}

	private HttpConnection Connect(string service) {
		return Connect(service, null);
	}

	private HttpConnection Connect(string service, TransferConfig.ProtocolVersion protocolVersion) {
		URL u = GetServiceURL(service);
		if (HttpAuthMethod.Type.NONE.Equals(authMethod.GetType())) {
			authMethod = AuthFromUri(currentUri);
		}
		int authAttempts = 1;
		int redirects = 0;
		Collection<HttpAuthMethod.Type> ignoreTypes = null;
		for (; ; ) {
			try {
				HttpConnection conn = HttpOpen(HttpSupport.METHOD_GET, u, TransportHttp.AcceptEncoding.GZIP);
				if (useSmartHttp) {
					string exp = "application/x-" + service + "-advertisement";
					//$NON-NLS-1$ //$NON-NLS-2$
					conn.SetRequestProperty(HttpSupport.HDR_ACCEPT, exp + ", */*");
					//$NON-NLS-1$
				}
				else {
					conn.SetRequestProperty(HttpSupport.HDR_ACCEPT, "*/*");
					//$NON-NLS-1$
				}
				if (TransferConfig.ProtocolVersion.V2.Equals(protocolVersion)) {
					conn.SetRequestProperty(GitProtocolConstants.PROTOCOL_HEADER, GitProtocolConstants.VERSION_2_REQUEST);
				}
				int status = HttpSupport.Response(conn);
				ProcessResponseCookies(conn);
				switch (status) {
				case HttpConnection.HTTP_OK:
					// Check if HttpConnection did some authentication in the
					// background (e.g Kerberos/SPNEGO).
					// That may not work for streaming requests and jgit
					// explicit authentication would be required
					if (authMethod.GetType() == HttpAuthMethod.Type.NONE && conn.GetHeaderField(HttpSupport.HDR_WWW_AUTHENTICATE) != null) {
						authMethod = HttpAuthMethod.ScanResponse(conn, ignoreTypes);
					}
					return conn;
				case HttpConnection.HTTP_NOT_FOUND:
					throw CreateNotFoundException(uri, u, conn.GetResponseMessage());
				case HttpConnection.HTTP_UNAUTHORIZED:
					authMethod = HttpAuthMethod.ScanResponse(conn, ignoreTypes);
					if (authMethod.GetType() == HttpAuthMethod.Type.NONE) {
						throw new TransportException(uri, MessageFormat.Format(JGitText.Get().authenticationNotSupported, uri));
					}
					CredentialsProvider credentialsProvider = GetCredentialsProvider();
					if (credentialsProvider == null) {
						throw new TransportException(uri, JGitText.Get().noCredentialsProvider);
					}
					if (authAttempts > 1) {
						credentialsProvider.Reset(currentUri);
					}
					if (3 < authAttempts || !authMethod.Authorize(currentUri, credentialsProvider)) {
						throw new TransportException(uri, JGitText.Get().notAuthorized);
					}
					authAttempts++;
					continue;
				case HttpConnection.HTTP_FORBIDDEN:
					throw new TransportException(uri, MessageFormat.Format(JGitText.Get().serviceNotPermitted, baseUrl, service));
				case HttpConnection.HTTP_MOVED_PERM:
				case HttpConnection.HTTP_MOVED_TEMP:
				case HttpConnection.HTTP_SEE_OTHER:
				case HttpConnection.HTTP_11_MOVED_PERM:
				case HttpConnection.HTTP_11_MOVED_TEMP:
					// SEE_OTHER should actually never be sent by a git server,
					// and in general should occur only on POST requests. But it
					// doesn't hurt to accept it here as a redirect.
					if (http.GetFollowRedirects() == HttpConfig.HttpRedirectMode.FALSE) {
						throw new TransportException(uri, MessageFormat.Format(JGitText.Get().redirectsOff, Integer.ValueOf(status)));
					}
					URIish newUri = Redirect(u, conn.GetHeaderField(HttpSupport.HDR_LOCATION), Constants.INFO_REFS, redirects++);
					SetURI(newUri);
					u = GetServiceURL(service);
					authAttempts = 1;
					break;
				default:
					string err = status + " " + conn.GetResponseMessage();
					//$NON-NLS-1$
					throw new TransportException(uri, err);
				}
			}
			catch (NotSupportedException e) {
				throw e;
			}
			catch (TransportException e) {
				throw e;
			}
			catch (InterruptedIOException e) {
				// Timeout!? Don't try other authentication methods.
				throw new TransportException(uri, MessageFormat.Format(JGitText.Get().connectionTimeOut, u.GetHost()), e);
			}
			catch (SocketException e) {
				// Nothing on other end, timeout, connection reset, ...
				throw new TransportException(uri, JGitText.Get().connectionFailed, e);
			}
			catch (SSLHandshakeException e) {
				HandleSslFailure(e);
				continue;
				// Re-try
			}
			catch (System.IO.IOException e) {
				if (authMethod.GetType() != HttpAuthMethod.Type.NONE) {
					if (ignoreTypes == null) {
						ignoreTypes = new HashSet<HttpAuthMethod.Type>();
					}
					ignoreTypes.Add(authMethod.GetType());
					// reset auth method & attempts for next authentication type
					authMethod = HttpAuthMethod.Type.NONE.Method(null);
					authAttempts = 1;
					continue;
				}
				throw new TransportException(uri, MessageFormat.Format(JGitText.Get().cannotOpenService, service), e);
			}
		}
	}

	internal virtual void ProcessResponseCookies(HttpConnection conn) {
		if (cookieFile != null && http.GetSaveCookies()) {
			List<HttpCookie> foundCookies = new ArrayList<HttpCookie>();
			List<string> cookieHeaderValues = conn.GetHeaderFields(HttpSupport.HDR_SET_COOKIE);
			if (!cookieHeaderValues.IsEmpty()) {
				foundCookies.AddAll(ExtractCookies(HttpSupport.HDR_SET_COOKIE, cookieHeaderValues));
			}
			cookieHeaderValues = conn.GetHeaderFields(HttpSupport.HDR_SET_COOKIE2);
			if (!cookieHeaderValues.IsEmpty()) {
				foundCookies.AddAll(ExtractCookies(HttpSupport.HDR_SET_COOKIE2, cookieHeaderValues));
			}
			if (!foundCookies.IsEmpty()) {
				try {
					// update cookie lists with the newly received cookies!
					Set<HttpCookie> cookies = cookieFile.GetCookies(false);
					cookies.AddAll(foundCookies);
					cookieFile.Write(baseUrl);
					relevantCookies.AddAll(foundCookies);
				}
				catch (System.IO.IOException e) {
					LOG.Warn(MessageFormat.Format(JGitText.Get().couldNotPersistCookies, cookieFile.GetPath()), e);
				}
				catch (System.ArgumentException e) {
					LOG.Warn(MessageFormat.Format(JGitText.Get().couldNotPersistCookies, cookieFile.GetPath()), e);
				}
				catch (System.Threading.ThreadInterruptedException e) {
					LOG.Warn(MessageFormat.Format(JGitText.Get().couldNotPersistCookies, cookieFile.GetPath()), e);
				}
			}
		}
	}

	private List<HttpCookie> ExtractCookies(string headerKey, List<string> headerValues) {
		List<HttpCookie> foundCookies = new ArrayList<HttpCookie>();
		foreach (string headerValue in headerValues) {
			foundCookies.AddAll(HttpCookie.Parse(headerKey + ':' + headerValue));
		}
		// HttpCookies.parse(...) is only compliant with RFC 2965. Make it RFC
		// 6265 compliant by applying the logic from
		// https://tools.ietf.org/html/rfc6265#section-5.2.3
		foreach (HttpCookie foundCookie in foundCookies) {
			string domain = foundCookie.GetDomain();
			if (domain != null && domain.StartsWithOrdinal(".")) {
				//$NON-NLS-1$
				foundCookie.SetDomain(domain.Substring(1));
			}
		}
		return foundCookies;
	}

	internal class CredentialItems {
		internal CredentialItem.InformationalMessage message;

		/* Trust the server for this git operation */
		internal CredentialItem.YesNoType now;

		/*
		 * Trust the server for all git operations from this repository; may be
		 * {@code null} if the transport was created via
		 * {@link TransportHttp#TransportHttp(URIish)}.
		 */
		internal CredentialItem.YesNoType forRepo;

		/* Always trust the server from now on. */
		internal CredentialItem.YesNoType always;

		public virtual CredentialItem[] Items() {
			if (forRepo == null) {
				return new CredentialItem[] { message, now, always };
			}
			return new CredentialItem[] { message, now, forRepo, always };
		}
	}

	private void HandleSslFailure(System.Exception e) {
		if (sslFailure || !TrustInsecureSslConnection(e.GetCause())) {
			throw new TransportException(uri, MessageFormat.Format(JGitText.Get().sslFailureExceptionMessage, currentUri.SetPass(null)), e);
		}
		sslFailure = true;
	}

	private bool TrustInsecureSslConnection(System.Exception cause) {
		if (cause is CertificateException || cause is CertPathBuilderException || cause is CertPathValidatorException) {
			// Certificate expired or revoked, PKIX path building not
			// possible, self-signed certificate, host does not match ...
			CredentialsProvider provider = GetCredentialsProvider();
			if (provider != null) {
				TransportHttp.CredentialItems trust = ConstructSslTrustItems(cause);
				CredentialItem[] items = trust.Items();
				if (provider.Supports(items)) {
					bool answered = provider.Get(uri, items);
					if (answered) {
						// Not canceled
						bool trustNow = trust.now.GetValue();
						bool trustLocal = trust.forRepo != null && trust.forRepo.GetValue();
						bool trustAlways = trust.always.GetValue();
						if (trustNow || trustLocal || trustAlways) {
							sslVerify = false;
							if (trustAlways) {
								UpdateSslVerifyUser(false);
							}
							else if (trustLocal) {
								UpdateSslVerify(local.GetConfig(), false);
							}
							return true;
						}
					}
				}
			}
		}
		return false;
	}

	private TransportHttp.CredentialItems ConstructSslTrustItems(System.Exception cause) {
		TransportHttp.CredentialItems items = new TransportHttp.CredentialItems();
		string info = MessageFormat.Format(JGitText.Get().sslFailureInfo, currentUri.SetPass(null));
		string sslMessage = cause.Message;
		if (sslMessage == null) {
			sslMessage = Strings.Of(cause);
		}
		sslMessage = MessageFormat.Format(JGitText.Get().sslFailureCause, sslMessage);
		items.message = new CredentialItem.InformationalMessage(info + '\n' + sslMessage + '\n' + JGitText.Get().sslFailureTrustExplanation);
		items.now = new CredentialItem.YesNoType(JGitText.Get().sslTrustNow);
		if (local != null) {
			items.forRepo = new CredentialItem.YesNoType(MessageFormat.Format(JGitText.Get().sslTrustForRepo, local.GetDirectory()));
		}
		items.always = new CredentialItem.YesNoType(JGitText.Get().sslTrustAlways);
		return items;
	}

	private void UpdateSslVerify(StoredConfig config, bool value) {
		// Since git uses the original URI for matching, we must also use the
		// original URI and cannot use the current URI (which might be different
		// after redirects).
		string uriPattern = uri.GetScheme() + "://" + uri.GetHost();
		//$NON-NLS-1$
		int port = uri.GetPort();
		if (port > 0) {
			uriPattern += ":" + port;
			//$NON-NLS-1$
		}
		config.SetBoolean(HttpConfig.HTTP, uriPattern, HttpConfig.SSL_VERIFY_KEY, value);
		try {
			config.Save();
		}
		catch (System.IO.IOException e) {
			LOG.Error(JGitText.Get().sslVerifyCannotSave, e);
		}
	}

	private void UpdateSslVerifyUser(bool value) {
		StoredConfig userConfig = null;
		try {
			userConfig = SystemReader.GetInstance().GetUserConfig();
			UpdateSslVerify(userConfig, value);
		}
		catch (System.IO.IOException e) {
			// Log it, but otherwise ignore here.
			LOG.Error(e.Message, e);
		}
		catch (ConfigInvalidException e) {
			// Log it, but otherwise ignore here.
			LOG.Error(e.Message, e);
		}
	}

	private URIish Redirect(URL currentUrl, string location, string checkFor, int redirects) {
		if (location == null || location.IsEmpty()) {
			throw new TransportException(uri, MessageFormat.Format(JGitText.Get().redirectLocationMissing, baseUrl));
		}
		if (redirects >= http.GetMaxRedirects()) {
			throw new TransportException(uri, MessageFormat.Format(JGitText.Get().redirectLimitExceeded, Integer.ValueOf(http.GetMaxRedirects()), baseUrl, location));
		}
		try {
			URI redirectTo = new URI(location);
			// Reset authentication if the redirect has user/password info or
			// if the host is different.
			bool resetAuth = !StringUtils.IsEmptyOrNull(redirectTo.GetUserInfo());
			string currentHost = currentUrl.GetHost();
			redirectTo = currentUrl.ToURI().Resolve(redirectTo);
			resetAuth = resetAuth || !currentHost.Equals(redirectTo.GetHost());
			string redirected = redirectTo.ToASCIIString();
			if (!IsValidRedirect(baseUrl, redirected, checkFor)) {
				throw new TransportException(uri, MessageFormat.Format(JGitText.Get().redirectBlocked, baseUrl, redirected));
			}
			redirected = redirected.SubstringTo(0, redirected.IndexOfOrdinal(checkFor));
			URIish result = new URIish(redirected);
			if (resetAuth) {
				authMethod = HttpAuthMethod.Type.NONE.Method(null);
			}
			if (LOG.IsInfoEnabled()) {
				LOG.Info(MessageFormat.Format(JGitText.Get().redirectHttp, uri.SetPass(null), Integer.ValueOf(redirects), baseUrl, result));
			}
			return result;
		}
		catch (URISyntaxException e) {
			throw new TransportException(uri, MessageFormat.Format(JGitText.Get().invalidRedirectLocation, baseUrl, location), e);
		}
	}

	private bool IsValidRedirect(URL current, string next, string checkFor) {
		// Protocols must be the same, or current is "http" and next "https". We
		// do not follow redirects from https back to http.
		string oldProtocol = current.GetProtocol().ToLowerCase(Locale.ROOT);
		int schemeEnd = next.IndexOfOrdinal("://");
		//$NON-NLS-1$
		if (schemeEnd < 0) {
			return false;
		}
		string newProtocol = next.SubstringTo(0, schemeEnd).ToLowerCase(Locale.ROOT);
		if (!oldProtocol.Equals(newProtocol)) {
			if (!"https".Equals(newProtocol)) {
				//$NON-NLS-1$
				return false;
			}
		}
		// git allows only rewriting the root, i.e., everything before INFO_REFS
		// or the service name
		if (!next.Contains(checkFor)) {
			return false;
		}
		// Basically we should test here that whatever follows INFO_REFS is
		// unchanged. But since we re-construct the query part
		// anyway, it doesn't matter.
		return true;
	}

	private URL GetServiceURL(string service) {
		try {
			StringBuilder b = new StringBuilder();
			b.Append(baseUrl);
			if (b.CharAt(b.Length() - 1) != '/') {
				b.Append('/');
			}
			b.Append(Constants.INFO_REFS);
			if (useSmartHttp) {
				b.Append(b.IndexOf("?") < 0 ? '?' : '&');
				//$NON-NLS-1$
				b.Append("service=");
				//$NON-NLS-1$
				b.Append(service);
			}
			return new URL(b.ToString());
		}
		catch (MalformedURLException e) {
			throw new NotSupportedException(MessageFormat.Format(JGitText.Get().invalidURL, uri), e);
		}
	}

	/*
	 * Open an HTTP connection.
	 *
	 * @param method
	 *            HTTP request method
	 * @param u
	 *            url of the HTTP connection
	 * @param acceptEncoding
	 *            accept-encoding header option
	 * @return the HTTP connection
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 4.6
	 */
	protected internal virtual HttpConnection HttpOpen(string method, URL u, TransportHttp.AcceptEncoding acceptEncoding) {
		if (method == null || u == null || acceptEncoding == null) {
			throw new System.NullReferenceException();
		}
		Proxy proxy = HttpSupport.ProxyFor(proxySelector, u);
		factoryUsed = true;
		HttpConnection conn = factory.Create(u, proxy);
		if (gitSession == null && (factory is HttpConnectionFactory2)) {
			gitSession = ((HttpConnectionFactory2)factory).NewSession();
		}
		if (gitSession != null) {
			try {
				gitSession.Configure(conn, sslVerify);
			}
			catch (GeneralSecurityException e) {
				throw new System.IO.IOException(e.Message, e);
			}
		}
		else if (!sslVerify && "https".Equals(u.GetProtocol())) {
			//$NON-NLS-1$
			// Backwards compatibility
			HttpSupport.DisableSslVerify(conn);
		}
		// We must do our own redirect handling to implement git rules and to
		// handle http->https redirects
		conn.SetInstanceFollowRedirects(false);
		conn.SetRequestMethod(method);
		conn.SetUseCaches(false);
		if (acceptEncoding == TransportHttp.AcceptEncoding.GZIP) {
			conn.SetRequestProperty(HttpSupport.HDR_ACCEPT_ENCODING, HttpSupport.ENCODING_GZIP);
		}
		conn.SetRequestProperty(HttpSupport.HDR_PRAGMA, "no-cache");
		//$NON-NLS-1$
		if (http.GetUserAgent() != null) {
			conn.SetRequestProperty(HttpSupport.HDR_USER_AGENT, http.GetUserAgent());
		}
		else if (UserAgent.Get() != null) {
			conn.SetRequestProperty(HttpSupport.HDR_USER_AGENT, UserAgent.Get());
		}
		int timeOut = GetTimeout();
		if (timeOut != -1) {
			int effTimeOut = timeOut * 1000;
			conn.SetConnectTimeout(effTimeOut);
			conn.SetReadTimeout(effTimeOut);
		}
		AddHeaders(conn, http.GetExtraHeaders());
		// set cookie header if necessary
		if (!relevantCookies.IsEmpty()) {
			SetCookieHeader(conn);
		}
		if (this.headers != null && !this.headers.IsEmpty()) {
			foreach (Map.Entry<string, string> entry in this.headers.EntrySet()) {
				conn.SetRequestProperty(entry.GetKey(), entry.GetValue());
			}
		}
		authMethod.ConfigureRequest(conn);
		return conn;
	}

	/*
	 * Adds a list of header strings to the connection. Headers are expected to
	 * separate keys from values, i.e. "Key: Value". Headers without colon or
	 * key are ignored (and logged), as are headers with keys that are not RFC
	 * 7230 tokens or with non-ASCII values.
	 *
	 * @param conn
	 *            The target HttpConnection
	 * @param headersToAdd
	 *            A list of header strings
	 */
	internal static void AddHeaders(HttpConnection conn, List<string> headersToAdd) {
		foreach (string header in headersToAdd) {
			// Empty values are allowed according to
			// https://tools.ietf.org/html/rfc7230
			int colon = header.IndexOfOrdinal(':');
			string key = null;
			if (colon > 0) {
				key = header.SubstringTo(0, colon).TrimAscii();
			}
			if (key == null || key.IsEmpty()) {
				LOG.Warn(MessageFormat.Format(JGitText.Get().invalidHeaderFormat, header));
			}
			else if (HttpSupport.ScanToken(key, 0) != key.Length) {
				LOG.Warn(MessageFormat.Format(JGitText.Get().invalidHeaderKey, header));
			}
			else {
				string value = header.Substring(colon + 1).TrimAscii();
				if (!StandardCharsets.US_ASCII.NewEncoder().CanEncode(Strings.Chars(value))) {
					LOG.Warn(MessageFormat.Format(JGitText.Get().invalidHeaderValue, header));
				}
				else {
					conn.SetRequestProperty(key, value);
				}
			}
		}
	}

	private void SetCookieHeader(HttpConnection conn) {
		StringBuilder cookieHeaderValue = new StringBuilder();
		foreach (HttpCookie cookie in relevantCookies) {
			if (!cookie.HasExpired()) {
				if (cookieHeaderValue.Length() > 0) {
					cookieHeaderValue.Append(';');
				}
				cookieHeaderValue.Append(cookie.ToString());
			}
		}
		if (cookieHeaderValue.Length() > 0) {
			conn.SetRequestProperty(HttpSupport.HDR_COOKIE, cookieHeaderValue.ToString());
		}
	}

	internal InputStream OpenInputStream(HttpConnection conn) {
		InputStream input = conn.GetInputStream();
		if (IsGzipContent(conn)) {
			input = new GZIPInputStream(input);
		}
		return input;
	}

	internal virtual System.IO.IOException WrongContentType(string expType, string actType) {
		string why = MessageFormat.Format(JGitText.Get().expectedReceivedContentType, expType, actType);
		return new TransportException(uri, why);
	}

	private NetscapeCookieFile GetCookieFileFromConfig(HttpConfig config) {
		string path = config.GetCookieFile();
		if (!StringUtils.IsEmptyOrNull(path)) {
			try {
				FS fs = local != null ? local.GetFS() : FS.DETECTED;
				File f;
				if (path.StartsWithOrdinal("~/")) {
					//$NON-NLS-1$
					f = fs.Resolve(fs.UserHome(), path.Substring(2));
				}
				else {
					f = new File(path);
					if (!f.IsAbsolute()) {
						f = fs.Resolve(null, path);
						LOG.Warn(MessageFormat.Format(JGitText.Get().cookieFilePathRelative, f));
					}
				}
				return NetscapeCookieFileCache.GetInstance(config).GetEntry(f.ToPath());
			}
			catch (InvalidPathException e) {
				LOG.Warn(MessageFormat.Format(JGitText.Get().couldNotReadCookieFile, path), e);
			}
		}
		return null;
	}

	private static Set<HttpCookie> FilterCookies(NetscapeCookieFile cookieFile, URL url) {
		if (cookieFile != null) {
			return FilterCookies(cookieFile.GetCookies(true), url);
		}
		return Collections.EmptySet<HttpCookie>();
	}

	/*
	 *
	 * @param allCookies
	 *            a list of cookies.
	 * @param url
	 *            the url for which to filter the list of cookies.
	 * @return only the cookies from {@code allCookies} which are relevant (i.e.
	 *         are not expired, have a matching domain, have a matching path and
	 *         have a matching secure attribute)
	 */
	private static Set<HttpCookie> FilterCookies(Set<HttpCookie> allCookies, URL url) {
		Set<HttpCookie> filteredCookies = new HashSet<HttpCookie>();
		foreach (HttpCookie cookie in allCookies) {
			if (cookie.HasExpired()) {
				continue;
			}
			if (!MatchesCookieDomain(url.GetHost(), cookie.GetDomain())) {
				continue;
			}
			if (!MatchesCookiePath(url.GetPath(), cookie.GetPath())) {
				continue;
			}
			if (cookie.GetSecure() && !"https".Equals(url.GetProtocol())) {
				//$NON-NLS-1$
				continue;
			}
			filteredCookies.Add(cookie);
		}
		return filteredCookies;
	}

	/*
	 *
	 * The utility method to check whether a host name is in a cookie's domain
	 * or not. Similar to {@link HttpCookie#domainMatches(String, String)} but
	 * implements domain matching rules according to
	 * <a href="https://tools.ietf.org/html/rfc6265#section-5.1.3">RFC 6265,
	 * section 5.1.3</a> instead of the rules from
	 * <a href="https://tools.ietf.org/html/rfc2965#section-3.3">RFC 2965,
	 * section 3.3.1</a>.
	 * <p>
	 * The former rules are also used by libcurl internally.
	 * <p>
	 * The rules are as follows
	 *
	 * A string matches another domain string if at least one of the following
	 * conditions holds:
	 * <ul>
	 * <li>The domain string and the string are identical. (Note that both the
	 * domain string and the string will have been canonicalized to lower case
	 * at this point.)</li>
	 * <li>All of the following conditions hold
	 * <ul>
	 * <li>The domain string is a suffix of the string.</li>
	 * <li>The last character of the string that is not included in the domain
	 * string is a %x2E (".") character.</li>
	 * <li>The string is a host name (i.e., not an IP address).</li>
	 * </ul>
	 * </li>
	 * </ul>
	 *
	 * @param host
	 *            the host to compare against the cookieDomain
	 * @param cookieDomain
	 *            the domain to compare against
	 * @return {@code true} if they domain-match; {@code false} if not
	 *
	 * @see <a href= "https://tools.ietf.org/html/rfc6265#section-5.1.3">RFC
	 *      6265, section 5.1.3 (Domain Matching)</a>
	 * @see <a href=
	 *      "https://bugs.java.com/bugdatabase/view_bug.do?bug_id=8206092">JDK-8206092
	 *      : HttpCookie.domainMatches() does not match to sub-sub-domain</a>
	 */
	internal static bool MatchesCookieDomain(string host, string cookieDomain) {
		cookieDomain = cookieDomain.ToLowerCase(Locale.ROOT);
		host = host.ToLowerCase(Locale.ROOT);
		if (host.Equals(cookieDomain)) {
			return true;
		}
		if (!host.EndsWithOrdinal(cookieDomain)) {
			return false;
		}
		return host[host.Length - cookieDomain.Length - 1] == '.';
	}

	/*
	 * The utility method to check whether a path is matching a cookie path
	 * domain or not. The rules are defined by
	 * <a href="https://tools.ietf.org/html/rfc6265#section-5.1.4">RFC 6265,
	 * section 5.1.4</a>:
	 *
	 * A request-path path-matches a given cookie-path if at least one of the
	 * following conditions holds:
	 * <ul>
	 * <li>The cookie-path and the request-path are identical.</li>
	 * <li>The cookie-path is a prefix of the request-path, and the last
	 * character of the cookie-path is %x2F ("/").</li>
	 * <li>The cookie-path is a prefix of the request-path, and the first
	 * character of the request-path that is not included in the cookie- path is
	 * a %x2F ("/") character.</li>
	 * </ul>
	 * @param path
	 *            the path to check
	 * @param cookiePath
	 *            the cookie's path
	 *
	 * @return {@code true} if they path-match; {@code false} if not
	 */
	internal static bool MatchesCookiePath(string path, string cookiePath) {
		if (cookiePath.Equals(path)) {
			return true;
		}
		if (!cookiePath.EndsWithOrdinal("/")) {
			//$NON-NLS-1$
			cookiePath += "/";
			//$NON-NLS-1$
		}
		return path.StartsWithOrdinal(cookiePath);
	}

	private bool IsSmartHttp(HttpConnection c, string service) {
		string expType = "application/x-" + service + "-advertisement";
		//$NON-NLS-1$ //$NON-NLS-2$
		string actType = c.GetContentType();
		return expType.Equals(actType);
	}

	private bool IsGzipContent(HttpConnection c) {
		return HttpSupport.ENCODING_GZIP.Equals(c.GetHeaderField(HttpSupport.HDR_CONTENT_ENCODING)) || HttpSupport.ENCODING_X_GZIP.Equals(c.GetHeaderField(HttpSupport.HDR_CONTENT_ENCODING));
	}

	private void ReadSmartHeaders(InputStream @in, string service) {
		// A smart protocol V0 reply will have a '#' after the first 4 bytes,
		// but a dumb reply cannot contain a '#' until after byte 41. Do a
		// quick check to make sure its a smart reply before we parse
		// as a pkt-line stream.
		//
		// There appears to be a confusion about this in protocol V2. Github
		// sends the # service line as a git (not http) header also when
		// protocol V2 is used. Gitlab also does so. JGit's UploadPack doesn't,
		// and thus Gerrit also does not.
		byte[] magic = new byte[14];
		if (!@in.MarkSupported()) {
			throw new TransportException(uri, JGitText.Get().inputStreamMustSupportMark);
		}
		@in.Mark(14);
		IO.ReadFully(@in, magic, 0, magic.Length);
		// Did we get 000dversion 2 or similar? (Canonical is 000eversion 2\n,
		// but JGit and thus Gerrit omits the \n.)
		if (Arrays.Equals(Arrays.CopyOfRange(magic, 4, 11), VERSION) && (sbyte)magic[12] >= '1' && (sbyte)magic[12] <= '9') {
			// It's a smart server doing version 1 or greater, but not sending
			// the # service line header. Don't consume the version line.
			@in.Reset();
			return;
		}
		if (magic[4] != '#') {
			throw new TransportException(uri, MessageFormat.Format(JGitText.Get().expectedPktLineWithService, RawParseUtils.Decode(magic)));
		}
		@in.Reset();
		PacketLineIn pckIn = new PacketLineIn(@in);
		string exp = "# service=" + service;
		//$NON-NLS-1$
		string act = pckIn.ReadString();
		if (!exp.Equals(act)) {
			throw new TransportException(uri, MessageFormat.Format(JGitText.Get().expectedGot, exp, act));
		}
		while (!PacketLineIn.IsEnd(pckIn.ReadString())) {
			// for now, ignore the remaining header lines
		}
	}

	internal class HttpObjectDB : WalkRemoteObjectDatabase {
		internal readonly URL httpObjectsUrl;

		internal HttpObjectDB(TransportHttp outer_, URL b) {
			this.outer_ = outer_;
			httpObjectsUrl = b;
		}

		internal override URIish GetURI() {
			return new URIish(httpObjectsUrl);
		}

		internal override Collection<WalkRemoteObjectDatabase> GetAlternates() {
			try {
				return ReadAlternates(Constants.INFO_HTTP_ALTERNATES);
			}
			catch (System.IO.FileNotFoundException err) {
				// Fall through.
			}
			try {
				return ReadAlternates(Constants.INFO_ALTERNATES);
			}
			catch (System.IO.FileNotFoundException err) {
				// Fall through.
			}
			return null;
		}

		internal override WalkRemoteObjectDatabase OpenAlternate(string location) {
			return new TransportHttp.HttpObjectDB(this.outer_, new URL(httpObjectsUrl, location));
		}

		internal override BufferedReader OpenReader(string path) {
			// Line oriented readable content is likely to compress well.
			// Request gzip encoding.
			InputStream @is = Open(path, TransportHttp.AcceptEncoding.GZIP).@in;
			return new BufferedReader(new InputStreamReader(@is, StandardCharsets.UTF_8));
		}

		internal override Collection<string> GetPackNames() {
			Collection<string> packs = new ArrayList<string>();
			try {
				using (BufferedReader br = OpenReader(WalkRemoteObjectDatabase.INFO_PACKS))
				{
					for (; ; ) {
						string s = br.ReadLine();
						if (s == null || s.Length == 0) {
							break;
						}
						if (!s.StartsWithOrdinal("P pack-") || !s.EndsWithOrdinal(".pack")) {
							throw InvalidAdvertisement(s);
						}
						packs.Add(s.Substring(2));
					}
					return packs;
				}
			}
			catch (System.IO.FileNotFoundException err) {
				return packs;
			}
		}

		internal override WalkRemoteObjectDatabase.FileStream Open(string path) {
			return Open(path, TransportHttp.AcceptEncoding.UNSPECIFIED);
		}

		internal virtual WalkRemoteObjectDatabase.FileStream Open(string path, TransportHttp.AcceptEncoding acceptEncoding) {
			URL @base = httpObjectsUrl;
			URL u = new URL(@base, path);
			HttpConnection c = outer_.HttpOpen(HttpSupport.METHOD_GET, u, acceptEncoding);
			switch (HttpSupport.Response(c)) {
			case HttpConnection.HTTP_OK:
				InputStream @in = outer_.OpenInputStream(c);
				// If content is being gzipped and then transferred, the content
				// length in the header is the zipped content length, not the
				// actual content length.
				if (!outer_.IsGzipContent(c)) {
					int len = c.GetContentLength();
					return new WalkRemoteObjectDatabase.FileStream(@in, len);
				}
				return new WalkRemoteObjectDatabase.FileStream(@in);
			case HttpConnection.HTTP_NOT_FOUND:
				throw new System.IO.FileNotFoundException(u.ToString());
			default:
				throw new System.IO.IOException(u.ToString() + ": " + HttpSupport.Response(c) + " " + c.GetResponseMessage());
			}
		}

		internal virtual Map<string, Ref> ReadAdvertisedImpl(BufferedReader br) {
			TreeMap<string, Ref> avail = new TreeMap<string, Ref>();
			for (; ; ) {
				string line = br.ReadLine();
				if (line == null) {
					break;
				}
				int tab = line.IndexOfOrdinal('\t');
				if (tab < 0) {
					throw InvalidAdvertisement(line);
				}
				string name;
				ObjectId id;
				name = line.Substring(tab + 1);
				id = ObjectId.FromString(line.SubstringTo(0, tab));
				if (name.EndsWithOrdinal("^{}")) {
					//$NON-NLS-1$
					name = name.SubstringTo(0, name.Length - 3);
					Ref prior = avail.Get(name);
					if (prior == null) {
						throw OutOfOrderAdvertisement(name);
					}
					if (prior.GetPeeledObjectId() != null) {
						throw DuplicateAdvertisement(name + "^{}");
					}
					//$NON-NLS-1$
					avail.Put(name, new ObjectIdRef.PeeledTag(Ref.Storage.NETWORK, name, prior.GetObjectId(), id));
				}
				else {
					Ref prior = avail.Put(name, new ObjectIdRef.PeeledNonTag(Ref.Storage.NETWORK, name, id));
					if (prior != null) {
						throw DuplicateAdvertisement(name);
					}
				}
			}
			return avail;
		}

		internal PackProtocolException OutOfOrderAdvertisement(string n) {
			return new PackProtocolException(MessageFormat.Format(JGitText.Get().advertisementOfCameBefore, n, n));
		}

		internal PackProtocolException InvalidAdvertisement(string n) {
			return new PackProtocolException(MessageFormat.Format(JGitText.Get().invalidAdvertisementOf, n));
		}

		internal PackProtocolException DuplicateAdvertisement(string n) {
			return new PackProtocolException(MessageFormat.Format(JGitText.Get().duplicateAdvertisementsOf, n));
		}

		internal override void Close() {
			// We do not maintain persistent connections.
		}

		internal readonly TransportHttp outer_;
	}

	internal class SmartHttpFetchConnection : BasePackFetchConnection {
		internal TransportHttp.MultiRequestService svc;

		internal SmartHttpFetchConnection(TransportHttp outer_, InputStream advertisement) : this(outer_, advertisement, Collections.EmptyList<RefSpec>()) {
		}

		internal SmartHttpFetchConnection(TransportHttp outer_, InputStream advertisement, Collection<RefSpec> refSpecs, params string[] additionalPatterns) : base(outer_) {
			this.outer_ = outer_;
			statelessRPC = true;
			Init(advertisement, DisabledOutputStream.INSTANCE);
			outNeedsEnd = false;
			if (!ReadAdvertisedRefs()) {
				// Must be protocol V2
				TransportHttp.LongPollService service = new TransportHttp.LongPollService(this.outer_, SVC_UPLOAD_PACK, GetProtocolVersion());
				Init(service.GetInputStream(), service.GetOutputStream());
				LsRefs(refSpecs, additionalPatterns);
			}
		}

		protected internal override void DoFetch(ProgressMonitor monitor, Collection<Ref> want, Set<ObjectId> have, OutputStream outputStream) {
			svc = new TransportHttp.MultiRequestService(this.outer_, SVC_UPLOAD_PACK, GetProtocolVersion());
			try {
				using (InputStream svcIn = new SilentInputStream(svc.GetInputStream()))
				using (OutputStream svcOut = svc.GetOutputStream())
				{
					Init(svcIn, svcOut);
					base.DoFetch(monitor, want, have, outputStream);
				}
			}
			catch (TransportException e) {
				throw e;
			}
			catch (System.IO.IOException e) {
				throw new TransportException(e.Message, e);
			}
			finally {
				svc = null;
			}
		}

		protected internal override void OnReceivePack() {
			svc.finalRequest = true;
		}

		internal readonly TransportHttp outer_;
	}

	internal class SmartHttpPushConnection : BasePackPushConnection {
		internal SmartHttpPushConnection(TransportHttp outer_, InputStream advertisement) : base(outer_) {
			this.outer_ = outer_;
			statelessRPC = true;
			Init(advertisement, DisabledOutputStream.INSTANCE);
			outNeedsEnd = false;
			ReadAdvertisedRefs();
		}

		protected internal override void DoPush(ProgressMonitor monitor, Map<string, RemoteRefUpdate> refUpdates, OutputStream outputStream) {
			TransportHttp.Service svc = new TransportHttp.MultiRequestService(this.outer_, SVC_RECEIVE_PACK, GetProtocolVersion());
			try {
				using (InputStream svcIn = svc.GetInputStream())
				using (OutputStream svcOut = svc.GetOutputStream())
				{
					Init(svcIn, svcOut);
					base.DoPush(monitor, refUpdates, outputStream);
				}
			}
			catch (TransportException e) {
				throw e;
			}
			catch (System.IO.IOException e) {
				throw new TransportException(e.Message, e);
			}
		}

		internal readonly TransportHttp outer_;
	}

	/* Basic service for sending and receiving HTTP requests. */
	internal abstract class Service {
		protected internal readonly string serviceName;

		protected internal readonly string requestType;

		protected internal readonly string responseType;

		protected internal HttpConnection conn;

		protected internal TransportHttp.Service.HttpOutputStream @out;

		protected internal readonly TransportHttp.Service.HttpExecuteStream execute;

		protected internal readonly TransferConfig.ProtocolVersion protocolVersion;

		internal readonly UnionInputStream @in;

		internal Service(TransportHttp outer_, string serviceName, TransferConfig.ProtocolVersion protocolVersion) {
			this.outer_ = outer_;
			this.serviceName = serviceName;
			this.protocolVersion = protocolVersion;
			this.requestType = "application/x-" + serviceName + "-request";
			//$NON-NLS-1$ //$NON-NLS-2$
			this.responseType = "application/x-" + serviceName + "-result";
			//$NON-NLS-1$ //$NON-NLS-2$
			this.@out = new TransportHttp.Service.HttpOutputStream(this);
			this.execute = new TransportHttp.Service.HttpExecuteStream(this);
			this.@in = new UnionInputStream(execute);
		}

		internal virtual void OpenStream() {
			conn = outer_.HttpOpen(HttpSupport.METHOD_POST, new URL(outer_.baseUrl, serviceName), TransportHttp.AcceptEncoding.GZIP);
			conn.SetInstanceFollowRedirects(false);
			conn.SetDoOutput(true);
			conn.SetRequestProperty(HttpSupport.HDR_CONTENT_TYPE, requestType);
			conn.SetRequestProperty(HttpSupport.HDR_ACCEPT, responseType);
			if (TransferConfig.ProtocolVersion.V2.Equals(protocolVersion)) {
				conn.SetRequestProperty(GitProtocolConstants.PROTOCOL_HEADER, GitProtocolConstants.VERSION_2_REQUEST);
			}
		}

		internal virtual void SendRequest() {
			// Try to compress the content, but only if that is smaller.
			TemporaryBuffer buf = new TemporaryBuffer.Heap(outer_.http.GetPostBuffer());
			try {
				using (GZIPOutputStream gzip = new GZIPOutputStream(buf))
				{
					@out.WriteTo(gzip, null);
					if (@out.Length() < buf.Length()) {
						buf = @out;
					}
				}
			}
			catch (System.IO.IOException err) {
				// Most likely caused by overflowing the buffer, meaning
				// its larger if it were compressed. Don't compress.
				buf = @out;
			}
			HttpAuthMethod authenticator = null;
			Collection<HttpAuthMethod.Type> ignoreTypes = EnumSet.NoneOf<HttpAuthMethod.Type>(typeof(HttpAuthMethod.Type));
			// Counts number of repeated authentication attempts using the same
			// authentication scheme
			int authAttempts = 1;
			int redirects = 0;
			for (; ; ) {
				try {
					// The very first time we will try with the authentication
					// method used on the initial GET request. This is a hint
					// only; it may fail. If so, we'll then re-try with proper
					// 401 handling, going through the available authentication
					// schemes.
					OpenStream();
					if ((object)buf != (object)@out) {
						conn.SetRequestProperty(HttpSupport.HDR_CONTENT_ENCODING, HttpSupport.ENCODING_GZIP);
					}
					conn.SetFixedLengthStreamingMode((int)buf.Length());
					using (OutputStream httpOut = conn.GetOutputStream())
					{
						buf.WriteTo(httpOut, null);
					}
					int status = HttpSupport.Response(conn);
					switch (status) {
					case HttpConnection.HTTP_OK:
						// We're done.
						return;
					case HttpConnection.HTTP_NOT_FOUND:
						throw outer_.CreateNotFoundException(outer_.uri, conn.GetURL(), conn.GetResponseMessage());
					case HttpConnection.HTTP_FORBIDDEN:
						throw new TransportException(outer_.uri, MessageFormat.Format(JGitText.Get().serviceNotPermitted, outer_.baseUrl, serviceName));
					case HttpConnection.HTTP_MOVED_PERM:
					case HttpConnection.HTTP_MOVED_TEMP:
					case HttpConnection.HTTP_11_MOVED_PERM:
					case HttpConnection.HTTP_11_MOVED_TEMP:
						// SEE_OTHER after a POST doesn't make sense for a git
						// server, so we don't handle it here and thus we'll
						// report an error in openResponse() later on.
						if (outer_.http.GetFollowRedirects() != HttpConfig.HttpRedirectMode.TRUE) {
							// Let openResponse() issue an error
							return;
						}
						outer_.currentUri = outer_.Redirect(conn.GetURL(), conn.GetHeaderField(HttpSupport.HDR_LOCATION), '/' + serviceName, redirects++);
						try {
							outer_.baseUrl = outer_.ToURL(outer_.currentUri);
						}
						catch (MalformedURLException e) {
							throw new TransportException(outer_.uri, MessageFormat.Format(JGitText.Get().invalidRedirectLocation, outer_.baseUrl, outer_.currentUri), e);
						}
						continue;
					case HttpConnection.HTTP_UNAUTHORIZED:
						HttpAuthMethod nextMethod = HttpAuthMethod.ScanResponse(conn, ignoreTypes);
						switch (nextMethod.GetType().Ordinal()) {
						case 0 /* NONE */:
							throw new TransportException(outer_.uri, MessageFormat.Format(JGitText.Get().authenticationNotSupported, conn.GetURL()));
						case 3 /* NEGOTIATE */:
							// RFC 4559 states "When using the SPNEGO [...] with
							// [...] POST, the authentication should be complete
							// [...] before sending the user data." So in theory
							// the initial GET should have been authenticated
							// already. (Unless there was a redirect?)
							//
							// We try this only once:
							ignoreTypes.Add(HttpAuthMethod.Type.NEGOTIATE);
							if (authenticator != null) {
								ignoreTypes.Add(authenticator.GetType());
							}
							authAttempts = 1;
							// We only do the Kerberos part of SPNEGO, which
							// requires only one round.
							break;
						default:
							// DIGEST or BASIC. Let's be sure we ignore
							// NEGOTIATE; if it was available, we have tried it
							// before.
							ignoreTypes.Add(HttpAuthMethod.Type.NEGOTIATE);
							if (authenticator == null || authenticator.GetType() != nextMethod.GetType()) {
								if (authenticator != null) {
									ignoreTypes.Add(authenticator.GetType());
								}
								authAttempts = 1;
							}
							break;
						}
						outer_.authMethod = nextMethod;
						authenticator = nextMethod;
						CredentialsProvider credentialsProvider = outer_.GetCredentialsProvider();
						if (credentialsProvider == null) {
							throw new TransportException(outer_.uri, JGitText.Get().noCredentialsProvider);
						}
						if (authAttempts > 1) {
							credentialsProvider.Reset(outer_.currentUri);
						}
						if (3 < authAttempts || !outer_.authMethod.Authorize(outer_.currentUri, credentialsProvider)) {
							throw new TransportException(outer_.uri, JGitText.Get().notAuthorized);
						}
						authAttempts++;
						continue;
					default:
						// Just return here; openResponse() will report an
						// appropriate error.
						return;
					}
				}
				catch (SSLHandshakeException e) {
					outer_.HandleSslFailure(e);
					continue;
					// Re-try
				}
				catch (SocketException e) {
					// Timeout!? Must propagate; don't try other authentication
					// methods.
					throw e;
				}
				catch (InterruptedIOException e) {
					// Timeout!? Must propagate; don't try other authentication
					// methods.
					throw e;
				}
				catch (System.IO.IOException e) {
					if (authenticator == null || outer_.authMethod.GetType() != HttpAuthMethod.Type.NONE) {
						// Can happen for instance if the server advertises
						// Negotiate, but the client isn't configured for
						// Kerberos. The first time (authenticator == null) we
						// must re-try even if the authMethod was NONE: this may
						// occur if the server advertised NTLM on the GET
						// and the HttpConnection managed to successfully
						// authenticate under the hood with NTLM. We might not
						// have picked this up on the GET's 200 response.
						if (outer_.authMethod.GetType() != HttpAuthMethod.Type.NONE) {
							ignoreTypes.Add(outer_.authMethod.GetType());
						}
						// Start over with the remaining available methods.
						outer_.authMethod = HttpAuthMethod.Type.NONE.Method(null);
						authenticator = outer_.authMethod;
						authAttempts = 1;
						continue;
					}
					throw e;
				}
			}
		}

		internal virtual void OpenResponse() {
			int status = HttpSupport.Response(conn);
			if (status != HttpConnection.HTTP_OK) {
				throw new TransportException(outer_.uri, status + " " + conn.GetResponseMessage());
			}
			string contentType = conn.GetContentType();
			if (!responseType.Equals(contentType)) {
				conn.GetInputStream().Close();
				throw outer_.WrongContentType(responseType, contentType);
			}
		}

		internal virtual TransportHttp.Service.HttpOutputStream GetOutputStream() {
			return @out;
		}

		internal virtual InputStream GetInputStream() {
			return @in;
		}

		internal abstract void Execute();

		internal class HttpExecuteStream : InputStream {
			public override int Read() {
				outer_.Execute();
				return -1;
			}

			public override int Read(byte[] b, int off, int len) {
				outer_.Execute();
				return -1;
			}

			public override long Skip(long n) {
				outer_.Execute();
				return 0;
			}

			public HttpExecuteStream(TransportHttp.Service outer_) {
				this.outer_ = outer_;
			}

			internal readonly TransportHttp.Service outer_;
		}

		internal class HttpOutputStream : TemporaryBuffer {
			internal HttpOutputStream(TransportHttp.Service outer_) : base(outer_.outer_.http.GetPostBuffer()) {
				this.outer_ = outer_;
			}

			protected internal override OutputStream Overflow() {
				outer_.OpenStream();
				outer_.conn.SetChunkedStreamingMode(0);
				return outer_.conn.GetOutputStream();
			}

			internal readonly TransportHttp.Service outer_;
		}

		internal readonly TransportHttp outer_;
	}

	/*
	 * State required to speak multiple HTTP requests with the remote.
	 * <p>
	 * A service wrapper provides a normal looking InputStream and OutputStream
	 * pair which are connected via HTTP to the named remote service. Writing to
	 * the OutputStream is buffered until either the buffer overflows, or
	 * reading from the InputStream occurs. If overflow occurs HTTP/1.1 and its
	 * chunked transfer encoding is used to stream the request data to the
	 * remote service. If the entire request fits in the memory buffer, the
	 * older HTTP/1.0 standard and a fixed content length is used instead.
	 * <p>
	 * It is an error to attempt to read without there being outstanding data
	 * ready for transmission on the OutputStream.
	 * <p>
	 * No state is preserved between write-read request pairs. The caller is
	 * responsible for replaying state vector information as part of the request
	 * data written to the OutputStream. Any session HTTP cookies may or may not
	 * be preserved between requests, it is left up to the JVM's implementation
	 * of the HTTP client.
	 */
	internal class MultiRequestService : TransportHttp.Service {
		internal bool finalRequest;

		internal MultiRequestService(TransportHttp outer_, string serviceName, TransferConfig.ProtocolVersion protocolVersion) : base(outer_, serviceName, protocolVersion) {
			this.outer_ = outer_;
		}

		/* Keep opening send-receive pairs to the given URI. */
		internal override void Execute() {
			@out.Close();
			if (conn == null) {
				if (@out.Length() == 0) {
					// Request output hasn't started yet, but more data is being
					// requested. If there is no request data buffered and the
					// final request was already sent, do nothing to ensure the
					// caller is shown EOF on the InputStream; otherwise an
					// programming error has occurred within this module.
					if (finalRequest) {
						return;
					}
					throw new TransportException(outer_.uri, JGitText.Get().startingReadStageWithoutWrittenRequestDataPendingIsNotSupported);
				}
				SendRequest();
			}
			@out.Reset();
			OpenResponse();
			@in.Add(outer_.OpenInputStream(conn));
			if (!finalRequest) {
				@in.Add(execute);
			}
			conn = null;
		}

		internal readonly TransportHttp outer_;
	}

	/* Service for maintaining a single long-poll connection. */
	internal class LongPollService : TransportHttp.Service {
		internal LongPollService(TransportHttp outer_, string serviceName, TransferConfig.ProtocolVersion protocolVersion) : base(outer_, serviceName, protocolVersion) {
			this.outer_ = outer_;
		}

		/* Only open one send-receive request. */
		internal override void Execute() {
			@out.Close();
			if (conn == null) {
				SendRequest();
			}
			OpenResponse();
			@in.Add(outer_.OpenInputStream(conn));
		}

		internal readonly TransportHttp outer_;
	}
}
