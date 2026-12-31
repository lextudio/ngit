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
using HttpSupport = NGit.Util.HttpSupport;
using IHttpConnection = NGit.Transport.Http.IHttpConnection;
using IHttpConnectionFactory = NGit.Transport.Http.IHttpConnectionFactory;
using IHttpConnectionFactory2 = NGit.Transport.Http.IHttpConnectionFactory2;
using IO = NGit.Util.IO;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;
using NetscapeCookieFile = NGit.Internal.Transport.Http.NetscapeCookieFile;
using NetscapeCookieFileCache = NGit.Internal.Transport.Http.NetscapeCookieFileCache;
using NoRemoteRepositoryException = NGit.Errors.NoRemoteRepositoryException;
using NotSupportedException = NGit.Errors.NotSupportedException;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using PackProtocolException = NGit.Errors.PackProtocolException;
using RawParseUtils = NGit.Util.RawParseUtils;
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

/// <summary>Transport over HTTP and FTP protocols.</summary>
/// <seealso cref="WalkFetchConnection"/>
/// <remarks>
/// <para>
/// If the transport is using HTTP and the remote HTTP service is Git-aware
/// (speaks the "smart-http protocol") this client will automatically take
/// advantage of the additional Git-specific HTTP extensions. If the remote
/// service does not support these extensions, the client will degrade to direct
/// file fetching.
/// </para><para>
/// If the remote (server side) repository does not have the specialized Git
/// support, object files are retrieved directly through standard HTTP GET (or
/// binary FTP GET) requests. This make it easy to serve a Git repository through
/// a standard web host provider that does not offer specific support for Git.</para>
/// </remarks>
public class TransportHttp : HttpTransport, IWalkTransport, IPackTransport {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(TransportHttp));

	[Sharpen.JavaName("SVC_UPLOAD_PACK")] private const string SvcUploadPack = "git-upload-pack";

	//$NON-NLS-1$
	[Sharpen.JavaName("SVC_RECEIVE_PACK")] private const string SvcReceivePack = "git-receive-pack";

	//$NON-NLS-1$
	[Sharpen.JavaName("VERSION")] private static readonly byte[] Version = "version".GetBytes(StandardCharsets.US_ASCII);

	/// <summary>
	/// Accept-Encoding header in the HTTP request
	/// (https://www.w3.org/Protocols/rfc2616/rfc2616-sec14.html).
	/// </summary>
	public class AcceptEncoding : Sharpen.Enum {
		/// <summary>
		/// Do not specify an Accept-Encoding header. In most servers this
		/// results in the content being transmitted as-is.
		/// </summary>
		[Sharpen.JavaName("UNSPECIFIED")] public static readonly AcceptEncoding Unspecified = (AcceptEncoding)new AcceptEncoding().Init("UNSPECIFIED", 0);

		/// <summary>Accept gzip content encoding.</summary>
		[Sharpen.JavaName("GZIP")] public static readonly AcceptEncoding Gzip = (AcceptEncoding)new AcceptEncoding().Init("GZIP", 1);

		private static readonly AcceptEncoding[] values_ = { Unspecified, Gzip };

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

		public override string Name => JGitText.Get().transportProtoHTTP;

		public override Set<string> Schemes => schemeSet;

		public override Set<TransportProtocol.URIishField> RequiredFields => Collections.UnmodifiableSet<TransportProtocol.URIishField>(EnumSet.Of<TransportProtocol.URIishField>(TransportProtocol.URIishField.Host, TransportProtocol.URIishField.Path));

		public override Set<TransportProtocol.URIishField> OptionalFields => Collections.UnmodifiableSet<TransportProtocol.URIishField>(EnumSet.Of<TransportProtocol.URIishField>(TransportProtocol.URIishField.User, TransportProtocol.URIishField.Pass, TransportProtocol.URIishField.Port));

		public override int DefaultPort => 80;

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

	[Sharpen.JavaName("PROTO_HTTP")] internal static readonly TransportProtocol ProtoHttp = new TransportProtocol_1();

	internal sealed class TransportProtocol_2 : TransportProtocol {
		internal TransportProtocol_2() {
		}

		public override string Name => JGitText.Get().transportProtoFTP;

		public override Set<string> Schemes {
			get {
				return Collections.Singleton<string>("ftp");
				//$NON-NLS-1$
			}
		}

		public override Set<TransportProtocol.URIishField> RequiredFields => Collections.UnmodifiableSet<TransportProtocol.URIishField>(EnumSet.Of<TransportProtocol.URIishField>(TransportProtocol.URIishField.Host, TransportProtocol.URIishField.Path));

		public override Set<TransportProtocol.URIishField> OptionalFields => Collections.UnmodifiableSet<TransportProtocol.URIishField>(EnumSet.Of<TransportProtocol.URIishField>(TransportProtocol.URIishField.User, TransportProtocol.URIishField.Pass, TransportProtocol.URIishField.Port));

		public override int DefaultPort => 21;

		public override Transport Open(URIish uri, Repository local, string remoteName) {
			return new TransportHttp(local, uri);
		}
	}

	[Sharpen.JavaName("PROTO_FTP")] internal static readonly TransportProtocol ProtoFtp = new TransportProtocol_2();

	/// <summary>
	/// The current URI we're talking to. The inherited (final) field
	/// <see cref="Transport.uri"/> stores the original URI; <c>currentUri</c> may be different
	/// after redirects.
	/// </summary>
	private URIish currentUri;

	private URL baseUrl;

	private URL objectsUrl;

	private readonly HttpConfig http;

	private readonly ProxySelector proxySelector;

	private bool useSmartHttp = true;

	private HttpAuthMethod authMethod = HttpAuthMethod.Type.None.Method(null);

	private Map<string, string> headers;

	private bool sslVerify;

	private bool sslFailure = false;

	private IHttpConnectionFactory factory;

	private IHttpConnectionFactory2.IGitSession gitSession;

	private bool factoryUsed;

	/// <summary>All stored cookies bound to this repo (independent of the baseUrl)</summary>
	private readonly NetscapeCookieFile cookieFile;

	/// <summary>
	/// The cookies to be sent with each request to the given <c>baseUrl</c>.
	/// Filtered view on top of <c>cookieFile</c> where only cookies which
	/// apply to the current url are left. This set needs to be filtered for
	/// expired entries each time prior to sending them.
	/// </summary>
	private readonly Set<HttpCookie> relevantCookies;

	internal TransportHttp(Repository local, URIish uri) : base(local, uri) {
		SetURI(uri);
		http = new HttpConfig(local.GetConfig(), uri);
		proxySelector = ProxySelector.GetDefault();
		sslVerify = http.IsSslVerify;
		cookieFile = GetCookieFileFromConfig(http);
		relevantCookies = FilterCookies(cookieFile, baseUrl);
		factory = HttpTransport.GetConnectionFactory();
	}

	/// <summary>Create a minimal HTTP transport with default configuration values.</summary>
	/// <param name="uri">URI to create a HTTP transport for</param>
	/// <exception cref="NotSupportedException">if URI is not supported by JGit</exception>
	internal TransportHttp(URIish uri) : base(uri) {
		SetURI(uri);
		http = new HttpConfig(uri);
		proxySelector = ProxySelector.GetDefault();
		sslVerify = http.IsSslVerify;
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

	/// <summary>Set uri a <see cref="URIish"/> object.</summary>
	/// <param name="uri">a <see cref="URIish"/> object.</param>
	/// <exception cref="NotSupportedException">if URI is not supported by JGit</exception>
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

	/// <summary>Toggle whether or not smart HTTP transport should be used.</summary>
	/// <param name="on">if <c>true</c> (default), smart HTTP is enabled.</param>
	/// <remarks>
	/// This flag exists primarily to support backwards compatibility testing
	/// within a testing framework, there is no need to modify it in most
	/// applications.
	/// </remarks>
	public virtual void SetUseSmartHttp(bool on) {
		useSmartHttp = on;
	}

	// Closed by caller
	private IFetchConnection GetConnection(IHttpConnection c, InputStream @in, string service, Collection<RefSpec> refSpecs, params string[] additionalPatterns) {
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
		f.SetPeerUserAgent(c.GetHeaderField(HttpSupport.HdrServer));
		return (IFetchConnection)f;
	}

	/// <summary>
	/// Retrieves the <see cref="IHttpConnectionFactory"/> used by this
	/// <see cref="TransportHttp"/> instance.
	/// </summary>
	/// <value>the <see cref="IHttpConnectionFactory"/></value>
	public virtual IHttpConnectionFactory HttpConnectionFactory {
		get {
			return factory;
		}
		set {
			if (factoryUsed) {
				throw new System.InvalidOperationException(JGitText.Get().httpFactoryInUse);
			}
			factory = value;
		}
	}

	/// <summary>
	/// Sets preemptive Basic HTTP authentication. If the given <c>username</c>
	/// or <c>password</c> is empty or <c>null</c>, no preemptive
	/// authentication will be done. If <c>username</c> and <c>password</c> are
	/// set, they will override authority information from the URI
	/// ("user:password@").
	/// </summary>
	/// <param name="username">to use</param>
	/// <param name="password">to use</param>
	/// <exception cref="System.InvalidOperationException">
	/// if an HTTP/HTTPS connection has already been opened on this
	///             <see cref="TransportHttp"/> instance
	/// </exception>
	/// <remarks>
	/// If the connection encounters redirects, the pre-authentication will be
	/// cleared if the redirect goes to a different host.
	/// </remarks>
	public virtual void SetPreemptiveBasicAuthentication(string username, string password) {
		if (factoryUsed) {
			throw new System.InvalidOperationException(JGitText.Get().httpPreAuthTooLate);
		}
		if (StringUtils.IsEmptyOrNull(username) || StringUtils.IsEmptyOrNull(password)) {
			authMethod = AuthFromUri(currentUri);
		}
		else {
			HttpAuthMethod basic = HttpAuthMethod.Type.Basic.Method(null);
			basic.Authorize(username, password);
			authMethod = basic;
		}
	}

	public override IFetchConnection OpenFetch() {
		return OpenFetch(Collections.EmptyList<RefSpec>());
	}

	public override IFetchConnection OpenFetch(Collection<RefSpec> refSpecs, params string[] additionalPatterns) {
		string service = SvcUploadPack;
		try {
			TransferConfig.ProtocolVersion gitProtocol = protocol;
			if (gitProtocol == null) {
				gitProtocol = TransferConfig.ProtocolVersion.V2;
			}
			IHttpConnection c = Connect(service, gitProtocol);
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
		Map<string, IRef> refs;
		using (BufferedReader br = ToBufferedReader(@in))
		{
			refs = d.ReadAdvertisedImpl(br);
		}
		if (!refs.ContainsKey(Constants.Head)) {
			// If HEAD was not published in the info/refs file (it usually
			// is not there) download HEAD by itself as a loose file and do
			// the resolution by hand.
			//
			IHttpConnection conn = HttpOpen(HttpSupport.MethodGet, new URL(baseUrl, Constants.Head), TransportHttp.AcceptEncoding.Gzip);
			int status = HttpSupport.Response(conn);
			switch (status) {
			case IHttpConnection.HttpOk:
				{
					using (BufferedReader br = ToBufferedReader(OpenInputStream(conn)))
					{
						string line = br.ReadLine();
						if (line != null && line.StartsWithOrdinal(RefDirectory.Symref)) {
							string target = line.Substring(RefDirectory.Symref.Length);
							IRef r = refs.Get(target);
							if (r == null) {
								r = new ObjectIdRef.Unpeeled(IRef.Storage.New, target, null);
							}
							r = new SymbolicRef(Constants.Head, r);
							refs.Put(r.Name, r);
						}
						else if (line != null && ObjectId.IsId(line)) {
							IRef r = new ObjectIdRef.Unpeeled(IRef.Storage.Network, Constants.Head, ObjectId.FromString(line));
							refs.Put(r.Name, r);
						}
					}
					break;
				}
			case IHttpConnection.HttpNotFound:
				break;
			default:
				throw new TransportException(uri, MessageFormat.Format(JGitText.Get().cannotReadHEAD, Integer.ValueOf(status), conn.ResponseMessage));
			}
		}
		WalkFetchConnection wfc = new WalkFetchConnection(this, d);
		wfc.Available(refs);
		return wfc;
	}

	private BufferedReader ToBufferedReader(InputStream @in) {
		return new BufferedReader(new InputStreamReader(@in, StandardCharsets.UTF_8));
	}

	public override IPushConnection OpenPush() {
		string service = SvcReceivePack;
		try {
			IHttpConnection c = Connect(service);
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

	private IPushConnection SmartPush(string service, IHttpConnection c, InputStream @in) {
		BufferedInputStream inBuf = new BufferedInputStream(@in);
		ReadSmartHeaders(inBuf, service);
		TransportHttp.SmartHttpPushConnection p = new TransportHttp.SmartHttpPushConnection(this, inBuf);
		p.SetPeerUserAgent(c.GetHeaderField(HttpSupport.HdrServer));
		return p;
	}

	public override void Close() {
		if (gitSession != null) {
			gitSession.Close();
			gitSession = null;
		}
	}

	/// <summary>Get additional headers on the HTTP connection</summary>
	/// <value>
	/// unmodifiable map of additional name:values that are set as
	///         headers on the HTTP connection
	/// </value>
	public virtual Map<string, string> AdditionalHeaders {
		get {
			return Collections.UnmodifiableMap<string, string>(headers);
		}
		set {
			this.headers = value;
		}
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
		string user = u.User;
		string pass = u.Pass;
		if (user != null && pass != null) {
			try {
				// User/password are _not_ application/x-www-form-urlencoded. In
				// particular the "+" sign would be replaced by a space.
				user = URLDecoder.Decode(user.Replace("+", "%2B"), StandardCharsets.UTF_8);
				pass = URLDecoder.Decode(pass.Replace("+", "%2B"), StandardCharsets.UTF_8);
				HttpAuthMethod basic = HttpAuthMethod.Type.Basic.Method(null);
				basic.Authorize(user, pass);
				return basic;
			}
			catch (System.ArgumentException e) {
				Log.Warn(JGitText.Get().httpUserInfoDecodeError, u);
			}
		}
		return HttpAuthMethod.Type.None.Method(null);
	}

	private IHttpConnection Connect(string service) {
		return Connect(service, null);
	}

	private IHttpConnection Connect(string service, TransferConfig.ProtocolVersion protocolVersion) {
		URL u = GetServiceURL(service);
		if (HttpAuthMethod.Type.None.Equals(authMethod.GetType())) {
			authMethod = AuthFromUri(currentUri);
		}
		int authAttempts = 1;
		int redirects = 0;
		Collection<HttpAuthMethod.Type> ignoreTypes = null;
		for (; ; ) {
			try {
				IHttpConnection conn = HttpOpen(HttpSupport.MethodGet, u, TransportHttp.AcceptEncoding.Gzip);
				if (useSmartHttp) {
					string exp = "application/x-" + service + "-advertisement";
					//$NON-NLS-1$ //$NON-NLS-2$
					conn.SetRequestProperty(HttpSupport.HdrAccept, exp + ", */*");
					//$NON-NLS-1$
				}
				else {
					conn.SetRequestProperty(HttpSupport.HdrAccept, "*/*");
					//$NON-NLS-1$
				}
				if (TransferConfig.ProtocolVersion.V2.Equals(protocolVersion)) {
					conn.SetRequestProperty(GitProtocolConstants.ProtocolHeader, GitProtocolConstants.Version2Request);
				}
				int status = HttpSupport.Response(conn);
				ProcessResponseCookies(conn);
				switch (status) {
				case IHttpConnection.HttpOk:
					// Check if HttpConnection did some authentication in the
					// background (e.g Kerberos/SPNEGO).
					// That may not work for streaming requests and jgit
					// explicit authentication would be required
					if (authMethod.GetType() == HttpAuthMethod.Type.None && conn.GetHeaderField(HttpSupport.HdrWwwAuthenticate) != null) {
						authMethod = HttpAuthMethod.ScanResponse(conn, ignoreTypes);
					}
					return conn;
				case IHttpConnection.HttpNotFound:
					throw CreateNotFoundException(uri, u, conn.ResponseMessage);
				case IHttpConnection.HttpUnauthorized:
					authMethod = HttpAuthMethod.ScanResponse(conn, ignoreTypes);
					if (authMethod.GetType() == HttpAuthMethod.Type.None) {
						throw new TransportException(uri, MessageFormat.Format(JGitText.Get().authenticationNotSupported, uri));
					}
					global::NGit.Transport.CredentialsProvider credentialsProvider = CredentialsProvider;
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
				case IHttpConnection.HttpForbidden:
					throw new TransportException(uri, MessageFormat.Format(JGitText.Get().serviceNotPermitted, baseUrl, service));
				case IHttpConnection.HttpMovedPerm:
				case IHttpConnection.HttpMovedTemp:
				case IHttpConnection.HttpSeeOther:
				case IHttpConnection.Http11MovedPerm:
				case IHttpConnection.Http11MovedTemp:
					// SEE_OTHER should actually never be sent by a git server,
					// and in general should occur only on POST requests. But it
					// doesn't hurt to accept it here as a redirect.
					if (http.FollowRedirects == HttpConfig.HttpRedirectMode.False) {
						throw new TransportException(uri, MessageFormat.Format(JGitText.Get().redirectsOff, Integer.ValueOf(status)));
					}
					URIish newUri = Redirect(u, conn.GetHeaderField(HttpSupport.HdrLocation), Constants.InfoRefs, redirects++);
					SetURI(newUri);
					u = GetServiceURL(service);
					authAttempts = 1;
					break;
				default:
					string err = status + " " + conn.ResponseMessage;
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
				if (authMethod.GetType() != HttpAuthMethod.Type.None) {
					if (ignoreTypes == null) {
						ignoreTypes = new HashSet<HttpAuthMethod.Type>();
					}
					ignoreTypes.Add(authMethod.GetType());
					// reset auth method & attempts for next authentication type
					authMethod = HttpAuthMethod.Type.None.Method(null);
					authAttempts = 1;
					continue;
				}
				throw new TransportException(uri, MessageFormat.Format(JGitText.Get().cannotOpenService, service), e);
			}
		}
	}

	internal virtual void ProcessResponseCookies(IHttpConnection conn) {
		if (cookieFile != null && http.SaveCookies) {
			List<HttpCookie> foundCookies = new ArrayList<HttpCookie>();
			List<string> cookieHeaderValues = conn.GetHeaderFields(HttpSupport.HdrSetCookie);
			if (!cookieHeaderValues.IsEmpty()) {
				foundCookies.AddAll(ExtractCookies(HttpSupport.HdrSetCookie, cookieHeaderValues));
			}
			cookieHeaderValues = conn.GetHeaderFields(HttpSupport.HdrSetCookie2);
			if (!cookieHeaderValues.IsEmpty()) {
				foundCookies.AddAll(ExtractCookies(HttpSupport.HdrSetCookie2, cookieHeaderValues));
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
					Log.Warn(MessageFormat.Format(JGitText.Get().couldNotPersistCookies, cookieFile.Path), e);
				}
				catch (System.ArgumentException e) {
					Log.Warn(MessageFormat.Format(JGitText.Get().couldNotPersistCookies, cookieFile.Path), e);
				}
				catch (System.Threading.ThreadInterruptedException e) {
					Log.Warn(MessageFormat.Format(JGitText.Get().couldNotPersistCookies, cookieFile.Path), e);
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

		/// <summary>Trust the server for this git operation</summary>
		internal CredentialItem.YesNoType now;

		/// <summary>
		/// Trust the server for all git operations from this repository; may be
		/// <c>null</c> if the transport was created via
		/// <c>TransportHttp.TransportHttp(URIish)</c>.
		/// </summary>
		internal CredentialItem.YesNoType forRepo;

		/// <summary>Always trust the server from now on.</summary>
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
			global::NGit.Transport.CredentialsProvider provider = CredentialsProvider;
			if (provider != null) {
				TransportHttp.CredentialItems trust = ConstructSslTrustItems(cause);
				CredentialItem[] items = trust.Items();
				if (provider.Supports(items)) {
					bool answered = provider.Get(uri, items);
					if (answered) {
						// Not canceled
						bool trustNow = trust.now.Value;
						bool trustLocal = trust.forRepo != null && trust.forRepo.Value;
						bool trustAlways = trust.always.Value;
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
			items.forRepo = new CredentialItem.YesNoType(MessageFormat.Format(JGitText.Get().sslTrustForRepo, local.Directory));
		}
		items.always = new CredentialItem.YesNoType(JGitText.Get().sslTrustAlways);
		return items;
	}

	private void UpdateSslVerify(StoredConfig config, bool value) {
		// Since git uses the original URI for matching, we must also use the
		// original URI and cannot use the current URI (which might be different
		// after redirects).
		string uriPattern = uri.Scheme + "://" + uri.Host;
		//$NON-NLS-1$
		int port = uri.Port;
		if (port > 0) {
			uriPattern += ":" + port;
			//$NON-NLS-1$
		}
		config.SetBoolean(HttpConfig.Http, uriPattern, HttpConfig.SslVerifyKey, value);
		try {
			config.Save();
		}
		catch (System.IO.IOException e) {
			Log.Error(JGitText.Get().sslVerifyCannotSave, e);
		}
	}

	private void UpdateSslVerifyUser(bool value) {
		StoredConfig userConfig = null;
		try {
			userConfig = SystemReader.GetInstance().UserConfig;
			UpdateSslVerify(userConfig, value);
		}
		catch (System.IO.IOException e) {
			// Log it, but otherwise ignore here.
			Log.Error(e.Message, e);
		}
		catch (ConfigInvalidException e) {
			// Log it, but otherwise ignore here.
			Log.Error(e.Message, e);
		}
	}

	private URIish Redirect(URL currentUrl, string location, string checkFor, int redirects) {
		if (location == null || location.IsEmpty()) {
			throw new TransportException(uri, MessageFormat.Format(JGitText.Get().redirectLocationMissing, baseUrl));
		}
		if (redirects >= http.MaxRedirects) {
			throw new TransportException(uri, MessageFormat.Format(JGitText.Get().redirectLimitExceeded, Integer.ValueOf(http.MaxRedirects), baseUrl, location));
		}
		try {
			global::Sharpen.URI redirectTo = new global::Sharpen.URI(location);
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
				authMethod = HttpAuthMethod.Type.None.Method(null);
			}
			if (Log.IsInfoEnabled()) {
				Log.Info(MessageFormat.Format(JGitText.Get().redirectHttp, uri.SetPass(null), Integer.ValueOf(redirects), baseUrl, result));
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
			b.Append(Constants.InfoRefs);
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

	/// <summary>Open an HTTP connection.</summary>
	/// <param name="method">HTTP request method</param>
	/// <param name="u">url of the HTTP connection</param>
	/// <param name="acceptEncoding">accept-encoding header option</param>
	/// <returns>the HTTP connection</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	protected internal virtual IHttpConnection HttpOpen(string method, URL u, TransportHttp.AcceptEncoding acceptEncoding) {
		if (method == null || u == null || acceptEncoding == null) {
			throw new System.NullReferenceException();
		}
		Proxy proxy = HttpSupport.ProxyFor(proxySelector, u);
		factoryUsed = true;
		IHttpConnection conn = factory.Create(u, proxy);
		if (gitSession == null && (factory is IHttpConnectionFactory2)) {
			gitSession = ((IHttpConnectionFactory2)factory).NewSession();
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
		conn.RequestMethod = method;
		conn.SetUseCaches(false);
		if (acceptEncoding == TransportHttp.AcceptEncoding.Gzip) {
			conn.SetRequestProperty(HttpSupport.HdrAcceptEncoding, HttpSupport.EncodingGzip);
		}
		conn.SetRequestProperty(HttpSupport.HdrPragma, "no-cache");
		//$NON-NLS-1$
		if (http.UserAgent != null) {
			conn.SetRequestProperty(HttpSupport.HdrUserAgent, http.UserAgent);
		}
		else if (UserAgent.Get() != null) {
			conn.SetRequestProperty(HttpSupport.HdrUserAgent, UserAgent.Get());
		}
		int timeOut = Timeout;
		if (timeOut != -1) {
			int effTimeOut = timeOut * 1000;
			conn.SetConnectTimeout(effTimeOut);
			conn.SetReadTimeout(effTimeOut);
		}
		AddHeaders(conn, http.ExtraHeaders);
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

	/// <summary>
	/// Adds a list of header strings to the connection. Headers are expected to
	/// separate keys from values, i.e. "Key: Value". Headers without colon or
	/// key are ignored (and logged), as are headers with keys that are not RFC
	/// 7230 tokens or with non-ASCII values.
	/// </summary>
	/// <param name="conn">The target HttpConnection</param>
	/// <param name="headersToAdd">A list of header strings</param>
	internal static void AddHeaders(IHttpConnection conn, List<string> headersToAdd) {
		foreach (string header in headersToAdd) {
			// Empty values are allowed according to
			// https://tools.ietf.org/html/rfc7230
			int colon = header.IndexOfOrdinal(':');
			string key = null;
			if (colon > 0) {
				key = header.SubstringTo(0, colon).TrimAscii();
			}
			if (key == null || key.IsEmpty()) {
				Log.Warn(MessageFormat.Format(JGitText.Get().invalidHeaderFormat, header));
			}
			else if (HttpSupport.ScanToken(key, 0) != key.Length) {
				Log.Warn(MessageFormat.Format(JGitText.Get().invalidHeaderKey, header));
			}
			else {
				string value = header.Substring(colon + 1).TrimAscii();
				if (!StandardCharsets.US_ASCII.NewEncoder().CanEncode(Strings.Chars(value))) {
					Log.Warn(MessageFormat.Format(JGitText.Get().invalidHeaderValue, header));
				}
				else {
					conn.SetRequestProperty(key, value);
				}
			}
		}
	}

	private void SetCookieHeader(IHttpConnection conn) {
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
			conn.SetRequestProperty(HttpSupport.HdrCookie, cookieHeaderValue.ToString());
		}
	}

	internal InputStream OpenInputStream(IHttpConnection conn) {
		InputStream input = conn.InputStream;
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
		string path = config.CookieFile;
		if (!StringUtils.IsEmptyOrNull(path)) {
			try {
				FS fs = local != null ? local.FS : FS.Detected;
				File f;
				if (path.StartsWithOrdinal("~/")) {
					//$NON-NLS-1$
					f = fs.Resolve(fs.UserHome(), path.Substring(2));
				}
				else {
					f = new File(path);
					if (!f.IsAbsolute()) {
						f = fs.Resolve(null, path);
						Log.Warn(MessageFormat.Format(JGitText.Get().cookieFilePathRelative, f));
					}
				}
				return NetscapeCookieFileCache.GetInstance(config).GetEntry(f.ToPath());
			}
			catch (InvalidPathException e) {
				Log.Warn(MessageFormat.Format(JGitText.Get().couldNotReadCookieFile, path), e);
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

	/// <param name="allCookies">a list of cookies.</param>
	/// <param name="url">the url for which to filter the list of cookies.</param>
	/// <returns>
	/// only the cookies from <c>allCookies</c> which are relevant (i.e.
	///         are not expired, have a matching domain, have a matching path and
	///         have a matching secure attribute)
	/// </returns>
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

	/// <summary>
	/// The utility method to check whether a host name is in a cookie's domain
	/// or not. Similar to <c>HttpCookie.domainMatches(String, String)</c> but
	/// implements domain matching rules according to
	/// <see href="https://tools.ietf.org/html/rfc6265#section-5.1.3">RFC 6265,
	/// section 5.1.3</see> instead of the rules from
	/// <see href="https://tools.ietf.org/html/rfc2965#section-3.3">RFC 2965,
	/// section 3.3.1</see>.
	/// </summary>
	/// <param name="host">the host to compare against the cookieDomain</param>
	/// <param name="cookieDomain">the domain to compare against</param>
	/// <returns><c>true</c> if they domain-match; <c>false</c> if not</returns>
	/// <seealso href="https://tools.ietf.org/html/rfc6265#section-5.1.3"/>
	/// <seealso href="https://bugs.java.com/bugdatabase/view_bug.do?bug_id=8206092"/>
	/// <remarks>
	/// <para>
	/// The former rules are also used by libcurl internally.
	/// </para><para>
	/// The rules are as follows
	///
	/// A string matches another domain string if at least one of the following
	/// conditions holds:
	/// </para><list type="bullet">
	/// <item><description>The domain string and the string are identical. (Note that both the
	/// domain string and the string will have been canonicalized to lower case
	/// at this point.)</description></item>
	/// <item><description>All of the following conditions hold
	/// <list type="bullet">
	/// <item><description>The domain string is a suffix of the string.</description></item>
	/// <item><description>The last character of the string that is not included in the domain
	/// string is a %x2E (".") character.</description></item>
	/// <item><description>The string is a host name (i.e., not an IP address).</description></item>
	/// </list>
	/// </description></item>
	/// </list>
	/// </remarks>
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

	/// <summary>
	/// The utility method to check whether a path is matching a cookie path
	/// domain or not. The rules are defined by
	/// <see href="https://tools.ietf.org/html/rfc6265#section-5.1.4">RFC 6265,
	/// section 5.1.4</see>:
	///
	/// A request-path path-matches a given cookie-path if at least one of the
	/// following conditions holds:
	/// </summary>
	/// <param name="path">the path to check</param>
	/// <param name="cookiePath">the cookie's path</param>
	/// <returns><c>true</c> if they path-match; <c>false</c> if not</returns>
	/// <remarks>
	/// <list type="bullet">
	/// <item><description>The cookie-path and the request-path are identical.</description></item>
	/// <item><description>The cookie-path is a prefix of the request-path, and the last
	/// character of the cookie-path is %x2F ("/").</description></item>
	/// <item><description>The cookie-path is a prefix of the request-path, and the first
	/// character of the request-path that is not included in the cookie- path is
	/// a %x2F ("/") character.</description></item>
	/// </list>
	/// </remarks>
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

	private bool IsSmartHttp(IHttpConnection c, string service) {
		string expType = "application/x-" + service + "-advertisement";
		//$NON-NLS-1$ //$NON-NLS-2$
		string actType = c.ContentType;
		return expType.Equals(actType);
	}

	private bool IsGzipContent(IHttpConnection c) {
		return HttpSupport.EncodingGzip.Equals(c.GetHeaderField(HttpSupport.HdrContentEncoding)) || HttpSupport.EncodingXGzip.Equals(c.GetHeaderField(HttpSupport.HdrContentEncoding));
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
		if (Arrays.Equals(Arrays.CopyOfRange(magic, 4, 11), Version) && (sbyte)magic[12] >= '1' && (sbyte)magic[12] <= '9') {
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

		internal override URIish URI => new URIish(httpObjectsUrl);

		internal override Collection<WalkRemoteObjectDatabase> GetAlternates() {
			try {
				return ReadAlternates(Constants.InfoHttpAlternates);
			}
			catch (System.IO.FileNotFoundException err) {
				// Fall through.
			}
			try {
				return ReadAlternates(Constants.InfoAlternates);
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
			InputStream @is = Open(path, TransportHttp.AcceptEncoding.Gzip).@in;
			return new BufferedReader(new InputStreamReader(@is, StandardCharsets.UTF_8));
		}

		internal override Collection<string> GetPackNames() {
			Collection<string> packs = new ArrayList<string>();
			try {
				using (BufferedReader br = OpenReader(WalkRemoteObjectDatabase.InfoPacks))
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
			return Open(path, TransportHttp.AcceptEncoding.Unspecified);
		}

		internal virtual WalkRemoteObjectDatabase.FileStream Open(string path, TransportHttp.AcceptEncoding acceptEncoding) {
			URL @base = httpObjectsUrl;
			URL u = new URL(@base, path);
			IHttpConnection c = outer_.HttpOpen(HttpSupport.MethodGet, u, acceptEncoding);
			switch (HttpSupport.Response(c)) {
			case IHttpConnection.HttpOk:
				InputStream @in = outer_.OpenInputStream(c);
				// If content is being gzipped and then transferred, the content
				// length in the header is the zipped content length, not the
				// actual content length.
				if (!outer_.IsGzipContent(c)) {
					int len = c.ContentLength;
					return new WalkRemoteObjectDatabase.FileStream(@in, len);
				}
				return new WalkRemoteObjectDatabase.FileStream(@in);
			case IHttpConnection.HttpNotFound:
				throw new System.IO.FileNotFoundException(u.ToString());
			default:
				throw new System.IO.IOException(u.ToString() + ": " + HttpSupport.Response(c) + " " + c.ResponseMessage);
			}
		}

		internal virtual Map<string, IRef> ReadAdvertisedImpl(BufferedReader br) {
			TreeMap<string, IRef> avail = new TreeMap<string, IRef>();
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
					IRef prior = avail.Get(name);
					if (prior == null) {
						throw OutOfOrderAdvertisement(name);
					}
					if (prior.PeeledObjectId != null) {
						throw DuplicateAdvertisement(name + "^{}");
					}
					//$NON-NLS-1$
					avail.Put(name, new ObjectIdRef.PeeledTag(IRef.Storage.Network, name, prior.ObjectId, id));
				}
				else {
					IRef prior = avail.Put(name, new ObjectIdRef.PeeledNonTag(IRef.Storage.Network, name, id));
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
			Init(advertisement, DisabledOutputStream.Instance);
			outNeedsEnd = false;
			if (!ReadAdvertisedRefs()) {
				// Must be protocol V2
				TransportHttp.LongPollService service = new TransportHttp.LongPollService(this.outer_, SvcUploadPack, ProtocolVersion);
				Init(service.InputStream, service.OutputStream);
				LsRefs(refSpecs, additionalPatterns);
			}
		}

		protected internal override void DoFetch(IProgressMonitor monitor, Collection<IRef> want, Set<ObjectId> have, OutputStream outputStream) {
			svc = new TransportHttp.MultiRequestService(this.outer_, SvcUploadPack, ProtocolVersion);
			try {
				using (InputStream svcIn = new SilentInputStream(svc.InputStream))
				using (OutputStream svcOut = svc.OutputStream)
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
			Init(advertisement, DisabledOutputStream.Instance);
			outNeedsEnd = false;
			ReadAdvertisedRefs();
		}

		protected internal override void DoPush(IProgressMonitor monitor, Map<string, RemoteRefUpdate> refUpdates, OutputStream outputStream) {
			TransportHttp.Service svc = new TransportHttp.MultiRequestService(this.outer_, SvcReceivePack, ProtocolVersion);
			try {
				using (InputStream svcIn = svc.InputStream)
				using (OutputStream svcOut = svc.OutputStream)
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

	/// <summary>Basic service for sending and receiving HTTP requests.</summary>
	internal abstract class Service {
		protected internal readonly string serviceName;

		protected internal readonly string requestType;

		protected internal readonly string responseType;

		protected internal IHttpConnection conn;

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
			conn = outer_.HttpOpen(HttpSupport.MethodPost, new URL(outer_.baseUrl, serviceName), TransportHttp.AcceptEncoding.Gzip);
			conn.SetInstanceFollowRedirects(false);
			conn.SetDoOutput(true);
			conn.SetRequestProperty(HttpSupport.HdrContentType, requestType);
			conn.SetRequestProperty(HttpSupport.HdrAccept, responseType);
			if (TransferConfig.ProtocolVersion.V2.Equals(protocolVersion)) {
				conn.SetRequestProperty(GitProtocolConstants.ProtocolHeader, GitProtocolConstants.Version2Request);
			}
		}

		internal virtual void SendRequest() {
			// Try to compress the content, but only if that is smaller.
			TemporaryBuffer buf = new TemporaryBuffer.Heap(outer_.http.PostBuffer);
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
						conn.SetRequestProperty(HttpSupport.HdrContentEncoding, HttpSupport.EncodingGzip);
					}
					conn.SetFixedLengthStreamingMode((int)buf.Length());
					using (global::Sharpen.OutputStream httpOut = conn.OutputStream)
					{
						buf.WriteTo(httpOut, null);
					}
					int status = HttpSupport.Response(conn);
					switch (status) {
					case IHttpConnection.HttpOk:
						// We're done.
						return;
					case IHttpConnection.HttpNotFound:
						throw outer_.CreateNotFoundException(outer_.uri, conn.URL, conn.ResponseMessage);
					case IHttpConnection.HttpForbidden:
						throw new TransportException(outer_.uri, MessageFormat.Format(JGitText.Get().serviceNotPermitted, outer_.baseUrl, serviceName));
					case IHttpConnection.HttpMovedPerm:
					case IHttpConnection.HttpMovedTemp:
					case IHttpConnection.Http11MovedPerm:
					case IHttpConnection.Http11MovedTemp:
						// SEE_OTHER after a POST doesn't make sense for a git
						// server, so we don't handle it here and thus we'll
						// report an error in openResponse() later on.
						if (outer_.http.FollowRedirects != HttpConfig.HttpRedirectMode.True) {
							// Let openResponse() issue an error
							return;
						}
						outer_.currentUri = outer_.Redirect(conn.URL, conn.GetHeaderField(HttpSupport.HdrLocation), '/' + serviceName, redirects++);
						try {
							outer_.baseUrl = outer_.ToURL(outer_.currentUri);
						}
						catch (MalformedURLException e) {
							throw new TransportException(outer_.uri, MessageFormat.Format(JGitText.Get().invalidRedirectLocation, outer_.baseUrl, outer_.currentUri), e);
						}
						continue;
					case IHttpConnection.HttpUnauthorized:
						HttpAuthMethod nextMethod = HttpAuthMethod.ScanResponse(conn, ignoreTypes);
						switch (nextMethod.GetType().Ordinal()) {
						case 0 /* NONE */:
							throw new TransportException(outer_.uri, MessageFormat.Format(JGitText.Get().authenticationNotSupported, conn.URL));
						case 3 /* NEGOTIATE */:
							// RFC 4559 states "When using the SPNEGO [...] with
							// [...] POST, the authentication should be complete
							// [...] before sending the user data." So in theory
							// the initial GET should have been authenticated
							// already. (Unless there was a redirect?)
							//
							// We try this only once:
							ignoreTypes.Add(HttpAuthMethod.Type.Negotiate);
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
							ignoreTypes.Add(HttpAuthMethod.Type.Negotiate);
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
						global::NGit.Transport.CredentialsProvider credentialsProvider = outer_.CredentialsProvider;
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
					if (authenticator == null || outer_.authMethod.GetType() != HttpAuthMethod.Type.None) {
						// Can happen for instance if the server advertises
						// Negotiate, but the client isn't configured for
						// Kerberos. The first time (authenticator == null) we
						// must re-try even if the authMethod was NONE: this may
						// occur if the server advertised NTLM on the GET
						// and the HttpConnection managed to successfully
						// authenticate under the hood with NTLM. We might not
						// have picked this up on the GET's 200 response.
						if (outer_.authMethod.GetType() != HttpAuthMethod.Type.None) {
							ignoreTypes.Add(outer_.authMethod.GetType());
						}
						// Start over with the remaining available methods.
						outer_.authMethod = HttpAuthMethod.Type.None.Method(null);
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
			if (status != IHttpConnection.HttpOk) {
				throw new TransportException(outer_.uri, status + " " + conn.ResponseMessage);
			}
			string contentType = conn.ContentType;
			if (!responseType.Equals(contentType)) {
				conn.InputStream.Close();
				throw outer_.WrongContentType(responseType, contentType);
			}
		}

		internal virtual TransportHttp.Service.HttpOutputStream OutputStream => @out;

		internal virtual global::Sharpen.InputStream InputStream => @in;

		internal abstract void Execute();

		internal class HttpExecuteStream : global::Sharpen.InputStream {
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
			internal HttpOutputStream(TransportHttp.Service outer_) : base(outer_.outer_.http.PostBuffer) {
				this.outer_ = outer_;
			}

			protected internal override global::Sharpen.OutputStream Overflow() {
				outer_.OpenStream();
				outer_.conn.SetChunkedStreamingMode(0);
				return outer_.conn.OutputStream;
			}

			internal readonly TransportHttp.Service outer_;
		}

		internal readonly TransportHttp outer_;
	}

	/// <summary>State required to speak multiple HTTP requests with the remote.</summary>
	/// <remarks>
	/// <para>
	/// A service wrapper provides a normal looking InputStream and OutputStream
	/// pair which are connected via HTTP to the named remote service. Writing to
	/// the OutputStream is buffered until either the buffer overflows, or
	/// reading from the InputStream occurs. If overflow occurs HTTP/1.1 and its
	/// chunked transfer encoding is used to stream the request data to the
	/// remote service. If the entire request fits in the memory buffer, the
	/// older HTTP/1.0 standard and a fixed content length is used instead.
	/// </para><para>
	/// It is an error to attempt to read without there being outstanding data
	/// ready for transmission on the OutputStream.
	/// </para><para>
	/// No state is preserved between write-read request pairs. The caller is
	/// responsible for replaying state vector information as part of the request
	/// data written to the OutputStream. Any session HTTP cookies may or may not
	/// be preserved between requests, it is left up to the JVM's implementation
	/// of the HTTP client.</para>
	/// </remarks>
	internal class MultiRequestService : TransportHttp.Service {
		internal bool finalRequest;

		internal MultiRequestService(TransportHttp outer_, string serviceName, TransferConfig.ProtocolVersion protocolVersion) : base(outer_, serviceName, protocolVersion) {
			this.outer_ = outer_;
		}

		/// <summary>Keep opening send-receive pairs to the given URI.</summary>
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

	/// <summary>Service for maintaining a single long-poll connection.</summary>
	internal class LongPollService : TransportHttp.Service {
		internal LongPollService(TransportHttp outer_, string serviceName, TransferConfig.ProtocolVersion protocolVersion) : base(outer_, serviceName, protocolVersion) {
			this.outer_ = outer_;
		}

		/// <summary>Only open one send-receive request.</summary>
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
