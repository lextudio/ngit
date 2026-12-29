/*
 * Copyright (C) 2010, 2013, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using Base64 = NGit.Util.Base64;
using GSSManagerFactory = NGit.Util.GSSManagerFactory;
using HttpConnection = NGit.Transport.Http.HttpConnection;
using HttpSupport = NGit.Util.HttpSupport;

/*
 * Support class to populate user authentication data on a connection.
 * <p>
 * Instances of an HttpAuthMethod are not thread-safe, as some implementations
 * may need to maintain per-connection state information.
 */
internal abstract class HttpAuthMethod {
	/*
	 * Enum listing the http authentication method types supported by jgit. They
	 * are sorted by priority order!!!
	 */
	public abstract class Type : Sharpen.Enum {
		internal sealed class Type_1 : HttpAuthMethod.Type {
			internal Type_1() {
			}

			public override HttpAuthMethod Method(string hdr) {
				return HttpAuthMethod.None.INSTANCE;
			}

			public override string GetSchemeName() {
				return "None";
				//$NON-NLS-1$
			}
		}

		public static readonly Type NONE = (Type)new Type_1().Init("NONE", 0);

		internal sealed class Type_2 : HttpAuthMethod.Type {
			internal Type_2() {
			}

			public override HttpAuthMethod Method(string hdr) {
				return new HttpAuthMethod.Basic();
			}

			public override string GetSchemeName() {
				return "Basic";
				//$NON-NLS-1$
			}
		}

		public static readonly Type BASIC = (Type)new Type_2().Init("BASIC", 1);

		internal sealed class Type_3 : HttpAuthMethod.Type {
			internal Type_3() {
			}

			public override HttpAuthMethod Method(string hdr) {
				return new HttpAuthMethod.Digest(hdr);
			}

			public override string GetSchemeName() {
				return "Digest";
				//$NON-NLS-1$
			}
		}

		public static readonly Type DIGEST = (Type)new Type_3().Init("DIGEST", 2);

		internal sealed class Type_4 : HttpAuthMethod.Type {
			internal Type_4() {
			}

			public override HttpAuthMethod Method(string hdr) {
				return new HttpAuthMethod.Negotiate(hdr);
			}

			public override string GetSchemeName() {
				return "Negotiate";
				//$NON-NLS-1$
			}
		}

		public static readonly Type NEGOTIATE = (Type)new Type_4().Init("NEGOTIATE", 3);

		private static readonly Type[] values_ = { NONE, BASIC, DIGEST, NEGOTIATE };

		public static Type[] Values() {
			return (Type[])values_.Clone();
		}

		public static Type ValueOf(string name) {
			return (Type)Sharpen.Enum.ValueOf(typeof(Type), name);
		}

		/*
		 * Creates a HttpAuthMethod instance configured with the provided HTTP
		 * WWW-Authenticate header.
		 *
		 * @param hdr the http header
		 * @return a configured HttpAuthMethod instance
		 */
		public abstract HttpAuthMethod Method(string hdr);

		/*
		 * @return the name of the authentication scheme in the form to be used
		 *         in HTTP authentication headers as specified in RFC2617 and
		 *         RFC4559
		 */
		public abstract string GetSchemeName();
	}

	internal const string EMPTY_STRING = "";

	//$NON-NLS-1$
	internal const string SCHEMA_NAME_SEPARATOR = " ";

	//$NON-NLS-1$
	/*
	 * Handle an authentication failure and possibly return a new response.
	 *
	 * @param conn
	 *            the connection that failed.
	 * @param ignoreTypes
	 *            authentication types to be ignored.
	 * @return new authentication method to try.
	 */
	internal static HttpAuthMethod ScanResponse(HttpConnection conn, Collection<HttpAuthMethod.Type> ignoreTypes) {
		Map<string, List<string>> headers = conn.GetHeaderFields();
		HttpAuthMethod authentication = HttpAuthMethod.Type.NONE.Method(EMPTY_STRING);
		foreach (Map.Entry<string, List<string>> entry in headers.EntrySet()) {
			if (HttpSupport.HDR_WWW_AUTHENTICATE.EqualsIgnoreCase(entry.GetKey())) {
				if (entry.GetValue() != null) {
					foreach (string value in entry.GetValue()) {
						if (value != null && value.Length != 0) {
							string[] valuePart = value.SplitRegex(SCHEMA_NAME_SEPARATOR, 2);
							try {
								HttpAuthMethod.Type methodType = HttpAuthMethod.Type.ValueOf(valuePart[0].ToUpperCase(Locale.ROOT));
								if ((ignoreTypes != null) && ignoreTypes.Contains(methodType)) {
									continue;
								}
								if (authentication.GetType().CompareTo(methodType) >= 0) {
									continue;
								}
								string param;
								if (valuePart.Length == 1) {
									param = EMPTY_STRING;
								}
								else {
									param = valuePart[1];
								}
								authentication = methodType.Method(param);
							}
							catch (System.ArgumentException e) {
								// This auth method is not supported
							}
						}
					}
				}
				break;
			}
		}
		return authentication;
	}

	protected internal readonly HttpAuthMethod.Type type;

	/*
	 * Constructor for HttpAuthMethod.
	 *
	 * @param type
	 *            authentication method type
	 */
	protected internal HttpAuthMethod(HttpAuthMethod.Type type) {
		this.type = type;
	}

	/*
	 * Update this method with the credentials from the URIish.
	 *
	 * @param uri
	 *            the URI used to create the connection.
	 * @param credentialsProvider
	 *            the credentials provider, or null. If provided,
	 *            {@link URIish#getPass() credentials in the URI} are ignored.
	 *
	 * @return true if the authentication method is able to provide
	 *         authorization for the given URI
	 */
	internal virtual bool Authorize(URIish uri, CredentialsProvider credentialsProvider) {
		string username;
		string password;
		if (credentialsProvider != null) {
			CredentialItem.Username u = new CredentialItem.Username();
			CredentialItem.Password p = new CredentialItem.Password();
			if (credentialsProvider.Supports(u, p) && credentialsProvider.Get(uri, u, p)) {
				username = u.GetValue();
				char[] v = p.GetValue();
				password = (v == null) ? null : Strings.New(p.GetValue());
				p.Clear();
			}
			else {
				return false;
			}
		}
		else {
			username = uri.GetUser();
			password = uri.GetPass();
		}
		if (username != null) {
			Authorize(username, password);
			return true;
		}
		return false;
	}

	/*
	 * Update this method with the given username and password pair.
	 *
	 * @param user
	 *            username
	 * @param pass
	 *            password
	 */
	internal abstract void Authorize(string user, string pass);

	/*
	 * Update connection properties based on this authentication method.
	 *
	 * @param conn
	 *            the connection to configure
	 * @throws IOException
	 *             if an IO error occurred
	 */
	internal abstract void ConfigureRequest(HttpConnection conn);

	/*
	 * Gives the method type associated to this http auth method
	 *
	 * @return the method type
	 */
	public virtual HttpAuthMethod.Type GetType() {
		return type;
	}

	/* Performs no user authentication. */
	internal class None : HttpAuthMethod {
		internal static readonly HttpAuthMethod.None INSTANCE = new HttpAuthMethod.None();

		public None() : base(HttpAuthMethod.Type.NONE) {
		}

		internal override void Authorize(string user, string pass) {
			// Do nothing when no authentication is enabled.
		}

		internal override void ConfigureRequest(HttpConnection conn) {
			// Do nothing when no authentication is enabled.
		}
	}

	/* Performs HTTP basic authentication (plaintext username/password). */
	internal class Basic : HttpAuthMethod {
		internal string user;

		internal string pass;

		public Basic() : base(HttpAuthMethod.Type.BASIC) {
		}

		internal override void Authorize(string username, string password) {
			this.user = username;
			this.pass = password;
		}

		internal override void ConfigureRequest(HttpConnection conn) {
			string ident = user + ":" + pass;
			//$NON-NLS-1$
			string enc = Base64.EncodeBytes(ident.GetBytes(StandardCharsets.UTF_8));
			conn.SetRequestProperty(HttpSupport.HDR_AUTHORIZATION, type.GetSchemeName() + " " + enc);
			//$NON-NLS-1$
		}
	}

	/* Performs HTTP digest authentication. */
	internal class Digest : HttpAuthMethod {
		internal static readonly SecureRandom PRNG = new SecureRandom();

		internal readonly Map<string, string> @params;

		internal int requestCount;

		internal string user;

		internal string pass;

		internal Digest(string hdr) : base(HttpAuthMethod.Type.DIGEST) {
			@params = Parse(hdr);
			string qop = @params.Get("qop");
			//$NON-NLS-1$
			if ("auth".Equals(qop)) {
				//$NON-NLS-1$
				byte[] bin = new byte[8];
				PRNG.NextBytes(bin);
				@params.Put("cnonce", Base64.EncodeBytes(bin));
				//$NON-NLS-1$
			}
		}

		internal override void Authorize(string username, string password) {
			this.user = username;
			this.pass = password;
		}

		internal override void ConfigureRequest(HttpConnection conn) {
			Map<string, string> r = new LinkedHashMap<string, string>();
			string realm = @params.Get("realm");
			//$NON-NLS-1$
			string nonce = @params.Get("nonce");
			//$NON-NLS-1$
			string cnonce = @params.Get("cnonce");
			//$NON-NLS-1$
			string uri = Uri(conn.GetURL());
			string qop = @params.Get("qop");
			//$NON-NLS-1$
			string method = conn.GetRequestMethod();
			string A1 = user + ":" + realm + ":" + pass;
			//$NON-NLS-1$ //$NON-NLS-2$
			string A2 = method + ":" + uri;
			//$NON-NLS-1$
			r.Put("username", user);
			//$NON-NLS-1$
			r.Put("realm", realm);
			//$NON-NLS-1$
			r.Put("nonce", nonce);
			//$NON-NLS-1$
			r.Put("uri", uri);
			//$NON-NLS-1$
			string response;
			string nc;
			if ("auth".Equals(qop)) {
				//$NON-NLS-1$
				nc = Strings.Format("%08x", ++requestCount);
				//$NON-NLS-1$
				response = KD(H(A1), nonce + ":" + nc + ":" + cnonce + ":" + qop + ":" + H(A2));
			}
			else {
				nc = null;
				response = KD(H(A1), nonce + ":" + H(A2));
				//$NON-NLS-1$
			}
			r.Put("response", response);
			//$NON-NLS-1$
			if (@params.ContainsKey("algorithm")) {
				r.Put("algorithm", "MD5");
			}
			//$NON-NLS-1$ //$NON-NLS-2$
			if (cnonce != null && qop != null) {
				r.Put("cnonce", cnonce);
			}
			//$NON-NLS-1$
			if (@params.ContainsKey("opaque")) {
				r.Put("opaque", @params.Get("opaque"));
			}
			//$NON-NLS-1$ //$NON-NLS-2$
			if (qop != null) {
				r.Put("qop", qop);
			}
			//$NON-NLS-1$
			if (nc != null) {
				r.Put("nc", nc);
			}
			//$NON-NLS-1$
			StringBuilder v = new StringBuilder();
			foreach (Map.Entry<string, string> e in r.EntrySet()) {
				if (v.Length() > 0) {
					v.Append(", ");
				}
				//$NON-NLS-1$
				v.Append(e.GetKey());
				v.Append('=');
				v.Append('"');
				v.Append(e.GetValue());
				v.Append('"');
			}
			conn.SetRequestProperty(HttpSupport.HDR_AUTHORIZATION, type.GetSchemeName() + " " + v);
			//$NON-NLS-1$
		}

		internal static string Uri(URL u) {
			StringBuilder r = new StringBuilder();
			r.Append(u.GetProtocol());
			r.Append("://");
			//$NON-NLS-1$
			r.Append(u.GetHost());
			if (0 < u.GetPort()) {
				if (u.GetPort() == 80 && "http".Equals(u.GetProtocol())) {
					//$NON-NLS-1$
					/* nothing */
				}
				else if (u.GetPort() == 443 && "https".Equals(u.GetProtocol())) {
					//$NON-NLS-1$
					/* nothing */
				}
				else {
					r.Append(':').Append(u.GetPort());
				}
			}
			r.Append(u.GetPath());
			if (u.GetQuery() != null) {
				r.Append('?').Append(u.GetQuery());
			}
			return r.ToString();
		}

		internal static string H(string data) {
			MessageDigest md = NewMD5();
			md.Update(data.GetBytes(StandardCharsets.UTF_8));
			return DoLHEX(md.Digest());
		}

		internal static string KD(string secret, string data) {
			MessageDigest md = NewMD5();
			md.Update(secret.GetBytes(StandardCharsets.UTF_8));
			md.Update(unchecked((byte)(':')));
			md.Update(data.GetBytes(StandardCharsets.UTF_8));
			return DoLHEX(md.Digest());
		}

		internal static MessageDigest NewMD5() {
			try {
				return MessageDigest.GetInstance("MD5");
				//$NON-NLS-1$
			}
			catch (NoSuchAlgorithmException e) {
				throw new Sharpen.RuntimeException("No MD5 available", e);
				//$NON-NLS-1$
			}
		}

		internal static readonly char[] LHEX = new char[] { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9', 'a', 'b', 'c', 'd', 'e', 'f' };

		internal static string DoLHEX(byte[] bin) {
			StringBuilder r = new StringBuilder(bin.Length * 2);
			foreach (byte b in bin) {
				r.Append(LHEX[((sbyte)b >>> 4) & 0x0f]);
				r.Append(LHEX[b & 0x0f]);
			}
			return r.ToString();
		}

		internal static Map<string, string> Parse(string auth) {
			Map<string, string> p = new HashMap<string, string>();
			int next = 0;
			while (next < auth.Length) {
				if (next < auth.Length && auth[next] == ',') {
					next++;
				}
				while (next < auth.Length && Character.IsWhitespace(auth[next])) {
					next++;
				}
				int eq = auth.IndexOfOrdinal('=', next);
				if (eq < 0 || eq + 1 == auth.Length) {
					return Collections.EmptyMap<string, string>();
				}
				string name = auth.SubstringTo(next, eq);
				string value;
				if (auth[eq + 1] == '"') {
					int dq = auth.IndexOfOrdinal('"', eq + 2);
					if (dq < 0) {
						return Collections.EmptyMap<string, string>();
					}
					value = auth.SubstringTo(eq + 2, dq);
					next = dq + 1;
				}
				else {
					int space = auth.IndexOfOrdinal(' ', eq + 1);
					int comma = auth.IndexOfOrdinal(',', eq + 1);
					if (space < 0) {
						space = auth.Length;
					}
					if (comma < 0) {
						comma = auth.Length;
					}
					int e = JavaMath.Min(space, comma);
					value = auth.SubstringTo(eq + 1, e);
					next = e + 1;
				}
				p.Put(name, value);
			}
			return p;
		}
	}

	internal class Negotiate : HttpAuthMethod {
		internal static readonly GSSManagerFactory GSS_MANAGER_FACTORY;

		internal static readonly Oid OID;

		internal readonly byte[] prevToken;

		public Negotiate(string hdr) : base(HttpAuthMethod.Type.NEGOTIATE) {
			prevToken = Base64.Decode(hdr);
		}

		internal override void Authorize(string user, string pass) {
			// not used
		}

		internal override void ConfigureRequest(HttpConnection conn) {
			GSSManager gssManager = GSS_MANAGER_FACTORY.NewInstance(conn.GetURL());
			string host = conn.GetURL().GetHost();
			string peerName = "HTTP@" + host.ToLowerCase(Locale.ROOT);
			//$NON-NLS-1$
			try {
				GSSName gssName = gssManager.CreateName(peerName, GSSName.NT_HOSTBASED_SERVICE);
				GSSContext context = gssManager.CreateContext(gssName, OID, null, GSSContext.DEFAULT_LIFETIME);
				// Respect delegation policy in HTTP/SPNEGO.
				context.RequestCredDeleg(true);
				byte[] token = context.InitSecContext(prevToken, 0, prevToken.Length);
				conn.SetRequestProperty(HttpSupport.HDR_AUTHORIZATION, GetType().GetSchemeName() + " " + Base64.EncodeBytes(token));
				//$NON-NLS-1$
			}
			catch (GSSException e) {
				throw new System.IO.IOException(Throwables.TextOf(e), e);
			}
		}

		static Negotiate() {
			GSS_MANAGER_FACTORY = GSSManagerFactory.Detect();
			{
				try {
					// OID for SPNEGO
					OID = new Oid("1.3.6.1.5.5.2");
					//$NON-NLS-1$
				}
				catch (GSSException e) {
					throw new Sharpen.Error("Cannot create NEGOTIATE oid.", e);
					//$NON-NLS-1$
				}
			}
		}
	}
}
