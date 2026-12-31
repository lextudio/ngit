/*
 * Copyright (C) 2013, 2020 Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Http;

using Sharpen;
using DelegatingSSLSocketFactory = NGit.Internal.Transport.Http.DelegatingSSLSocketFactory;
using HttpSupport = NGit.Util.HttpSupport;

/// <summary>
/// A <see cref="IHttpConnection"/> which simply
/// delegates every call to a <c>java.net.HttpURLConnection</c>. This is the
/// default implementation used by JGit
/// </summary>
public class JDKHttpConnection : IHttpConnection {
	internal HttpURLConnection wrappedUrlConnection;

	// used for mock testing
	internal JDKHttpConnection(HttpURLConnection urlConnection) {
		this.wrappedUrlConnection = urlConnection;
	}

	/// <summary>Constructor for JDKHttpConnection.</summary>
	/// <param name="url">a <c>java.net.URL</c> object.</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>Throws <c>java.net.MalformedURLException</c> if URL is malformed</remarks>
	protected internal JDKHttpConnection(global::Sharpen.URL url) {
		this.wrappedUrlConnection = (HttpURLConnection)url.OpenConnection();
	}

	/// <summary>Constructor for JDKHttpConnection.</summary>
	/// <param name="url">a <c>java.net.URL</c> object.</param>
	/// <param name="proxy">a <c>java.net.Proxy</c> object.</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>Throws <c>java.net.MalformedURLException</c> if URL is malformed</remarks>
	protected internal JDKHttpConnection(global::Sharpen.URL url, Proxy proxy) {
		this.wrappedUrlConnection = (HttpURLConnection)url.OpenConnection(proxy);
	}

	public virtual int ResponseCode => wrappedUrlConnection.GetResponseCode();

	public virtual global::Sharpen.URL URL => wrappedUrlConnection.GetURL();

	public virtual string ResponseMessage => wrappedUrlConnection.GetResponseMessage();

	public virtual Map<string, List<string>> HeaderFields => wrappedUrlConnection.GetHeaderFields();

	public virtual void SetRequestProperty(string key, string value) {
		wrappedUrlConnection.SetRequestProperty(key, value);
	}

	public virtual string RequestMethod {
		get {
			return wrappedUrlConnection.GetRequestMethod();
		}
		set {
			wrappedUrlConnection.SetRequestMethod(value);
		}
	}

	public virtual void SetUseCaches(bool usecaches) {
		wrappedUrlConnection.SetUseCaches(usecaches);
	}

	public virtual void SetConnectTimeout(int timeout) {
		wrappedUrlConnection.SetConnectTimeout(timeout);
	}

	public virtual void SetReadTimeout(int timeout) {
		wrappedUrlConnection.SetReadTimeout(timeout);
	}

	public virtual string ContentType => wrappedUrlConnection.GetContentType();

	public virtual global::Sharpen.InputStream InputStream => wrappedUrlConnection.GetInputStream();

	public virtual string GetHeaderField(string name) {
		return wrappedUrlConnection.GetHeaderField(name);
	}

	public virtual List<string> GetHeaderFields(string name) {
		Map<string, List<string>> m = wrappedUrlConnection.GetHeaderFields();
		List<string> fields = MapValuesToListIgnoreCase(name, m);
		return fields;
	}

	private static List<string> MapValuesToListIgnoreCase(string keyName, Map<string, List<string>> m) {
		List<string> fields = new ArrayList<string>();
		m.EntrySet().Stream().Filter(new PredicateLambda<Map.Entry<string, List<string>>>((e) => keyName.EqualsIgnoreCase(e.GetKey()))).Filter(new PredicateLambda<Map.Entry<string, List<string>>>((e) => e.GetValue() != null)).ForEach(new ConsumerLambda<Map.Entry<string, List<string>>>((e) => fields.AddAll(e.GetValue())));
		return fields;
	}

	public virtual int ContentLength => wrappedUrlConnection.GetContentLength();

	public virtual void SetInstanceFollowRedirects(bool followRedirects) {
		wrappedUrlConnection.SetInstanceFollowRedirects(followRedirects);
	}

	public virtual void SetDoOutput(bool dooutput) {
		wrappedUrlConnection.SetDoOutput(dooutput);
	}

	public virtual void SetFixedLengthStreamingMode(int contentLength) {
		wrappedUrlConnection.SetFixedLengthStreamingMode(contentLength);
	}

	public virtual global::Sharpen.OutputStream OutputStream => wrappedUrlConnection.GetOutputStream();

	public virtual void SetChunkedStreamingMode(int chunklen) {
		wrappedUrlConnection.SetChunkedStreamingMode(chunklen);
	}

	public virtual bool UsingProxy() {
		return wrappedUrlConnection.UsingProxy();
	}

	public virtual void Connect() {
		wrappedUrlConnection.Connect();
	}

	public virtual void SetHostnameVerifier(HostnameVerifier hostnameverifier) {
		((HttpsURLConnection)wrappedUrlConnection).SetHostnameVerifier(hostnameverifier);
	}

	internal sealed class DelegatingSSLSocketFactory_1 : DelegatingSSLSocketFactory {
		internal DelegatingSSLSocketFactory_1(JDKHttpConnection outer_, SSLSocketFactory base0_) : base(base0_) {
			this.outer_ = outer_;
		}

		protected internal override void Configure(SSLSocket socket) {
			HttpSupport.ConfigureTLS(socket);
		}

		internal readonly JDKHttpConnection outer_;
	}

	public virtual void Configure(KeyManager[] km, TrustManager[] tm, SecureRandom random) {
		SSLContext ctx = SSLContext.GetInstance("TLS");
		//$NON-NLS-1$
		ctx.Init(km, tm, random);
		((HttpsURLConnection)wrappedUrlConnection).SetSSLSocketFactory(new DelegatingSSLSocketFactory_1(this, ctx.GetSocketFactory()));
	}
}
