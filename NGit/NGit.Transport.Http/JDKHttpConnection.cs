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

/*
 * A {@link org.eclipse.jgit.transport.http.HttpConnection} which simply
 * delegates every call to a {@link java.net.HttpURLConnection}. This is the
 * default implementation used by JGit
 *
 * @since 3.3
 */
public class JDKHttpConnection : HttpConnection {
	internal HttpURLConnection wrappedUrlConnection;

	// used for mock testing
	internal JDKHttpConnection(HttpURLConnection urlConnection) {
		this.wrappedUrlConnection = urlConnection;
	}

	/*
	 * Constructor for JDKHttpConnection.
	 *
	 * @param url
	 *            a {@link java.net.URL} object.
	 * @throws java.net.MalformedURLException
	 *             if URL is malformed
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	protected internal JDKHttpConnection(URL url) {
		this.wrappedUrlConnection = (HttpURLConnection)url.OpenConnection();
	}

	/*
	 * Constructor for JDKHttpConnection.
	 *
	 * @param url
	 *            a {@link java.net.URL} object.
	 * @param proxy
	 *            a {@link java.net.Proxy} object.
	 * @throws java.net.MalformedURLException
	 *             if URL is malformed
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	protected internal JDKHttpConnection(URL url, Proxy proxy) {
		this.wrappedUrlConnection = (HttpURLConnection)url.OpenConnection(proxy);
	}

	public virtual int GetResponseCode() {
		return wrappedUrlConnection.GetResponseCode();
	}

	public virtual URL GetURL() {
		return wrappedUrlConnection.GetURL();
	}

	public virtual string GetResponseMessage() {
		return wrappedUrlConnection.GetResponseMessage();
	}

	public virtual Map<string, List<string>> GetHeaderFields() {
		return wrappedUrlConnection.GetHeaderFields();
	}

	public virtual void SetRequestProperty(string key, string value) {
		wrappedUrlConnection.SetRequestProperty(key, value);
	}

	public virtual void SetRequestMethod(string method) {
		wrappedUrlConnection.SetRequestMethod(method);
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

	public virtual string GetContentType() {
		return wrappedUrlConnection.GetContentType();
	}

	public virtual InputStream GetInputStream() {
		return wrappedUrlConnection.GetInputStream();
	}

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

	public virtual int GetContentLength() {
		return wrappedUrlConnection.GetContentLength();
	}

	public virtual void SetInstanceFollowRedirects(bool followRedirects) {
		wrappedUrlConnection.SetInstanceFollowRedirects(followRedirects);
	}

	public virtual void SetDoOutput(bool dooutput) {
		wrappedUrlConnection.SetDoOutput(dooutput);
	}

	public virtual void SetFixedLengthStreamingMode(int contentLength) {
		wrappedUrlConnection.SetFixedLengthStreamingMode(contentLength);
	}

	public virtual OutputStream GetOutputStream() {
		return wrappedUrlConnection.GetOutputStream();
	}

	public virtual void SetChunkedStreamingMode(int chunklen) {
		wrappedUrlConnection.SetChunkedStreamingMode(chunklen);
	}

	public virtual string GetRequestMethod() {
		return wrappedUrlConnection.GetRequestMethod();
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
