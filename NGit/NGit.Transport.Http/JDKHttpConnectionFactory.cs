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
using JGitText = NGit.Internal.JGitText;

/*
 * A factory returning instances of
 * {@link org.eclipse.jgit.transport.http.JDKHttpConnection}
 *
 * @since 3.3
 */
public class JDKHttpConnectionFactory : HttpConnectionFactory2 {
	private readonly SSLSocketFactory customSslSocketFactory;

	/*
	 * Creates a factory using the JDK defaults for verified HTTPS connections.
	 */
	public JDKHttpConnectionFactory() : this(null) {
	}

	/*
	 * Creates a factory that applies {@code sslSocketFactory} to verified HTTPS
	 * connections ({@code sslVerify == true}).
	 * <p>
	 * Connections with {@code sslVerify == false} continue to use an internal
	 * trust-all {@link SSLContext} rather than {@code sslSocketFactory}. The
	 * same {@code sslSocketFactory} instance is shared across all
	 * {@link HttpConnectionFactory2.GitSession}s created by this factory and
	 * must therefore be thread-safe.
	 *
	 * @param sslSocketFactory
	 *            custom {@link SSLSocketFactory} for verified HTTPS
	 *            connections, or {@code null} to use the JDK defaults
	 * @since 8.1
	 */
	public JDKHttpConnectionFactory(SSLSocketFactory sslSocketFactory) {
		this.customSslSocketFactory = sslSocketFactory;
	}

	public virtual HttpConnection Create(URL url) {
		return new JDKHttpConnection(url);
	}

	public virtual HttpConnection Create(URL url, Proxy proxy) {
		return new JDKHttpConnection(url, proxy);
	}

	public virtual HttpConnectionFactory2.GitSession NewSession() {
		return new JDKHttpConnectionFactory.JdkConnectionSession(customSslSocketFactory);
	}

	internal class JdkConnectionSession : HttpConnectionFactory2.GitSession {
		internal readonly SSLSocketFactory customSslSocketFactory;

		internal SSLContext securityContext;

		internal SSLSocketFactory socketFactory;

		internal JdkConnectionSession(SSLSocketFactory customSslSocketFactory) {
			this.customSslSocketFactory = customSslSocketFactory;
		}

		internal sealed class DelegatingSSLSocketFactory_1 : DelegatingSSLSocketFactory {
			internal DelegatingSSLSocketFactory_1(JDKHttpConnectionFactory.JdkConnectionSession outer_, SSLSocketFactory base0_) : base(base0_) {
				this.outer_ = outer_;
			}

			protected internal override void Configure(SSLSocket socket) {
				HttpSupport.ConfigureTLS(socket);
			}

			internal readonly JDKHttpConnectionFactory.JdkConnectionSession outer_;
		}

		public virtual JDKHttpConnection Configure(HttpConnection connection, bool sslVerify) {
			if (!(connection is JDKHttpConnection)) {
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().httpWrongConnectionType, (typeof(JDKHttpConnection)).GetName(), connection.GetType().GetName()));
			}
			JDKHttpConnection conn = (JDKHttpConnection)connection;
			string scheme = conn.GetURL().GetProtocol();
			if (!"https".Equals(scheme)) {
				//$NON-NLS-1$
				return conn;
			}
			if (sslVerify) {
				if (customSslSocketFactory != null) {
					((HttpsURLConnection)conn.wrappedUrlConnection).SetSSLSocketFactory(customSslSocketFactory);
				}
				return conn;
			}
			if (securityContext == null) {
				securityContext = SSLContext.GetInstance("TLS");
				//$NON-NLS-1$
				TrustManager[] trustAllCerts = new TrustManager[] { new NoCheckX509TrustManager() };
				securityContext.Init(null, trustAllCerts, null);
				socketFactory = new DelegatingSSLSocketFactory_1(this, securityContext.GetSocketFactory());
			}
			conn.SetHostnameVerifier(new HostnameVerifierLambda((name, session) => true));
			((HttpsURLConnection)conn.wrappedUrlConnection).SetSSLSocketFactory(socketFactory);
			return conn;
		}

		public virtual void Close() {
			securityContext = null;
			socketFactory = null;
		}

		HttpConnection HttpConnectionFactory2.GitSession.Configure(HttpConnection a0, bool a1) {
			return Configure(a0, a1);
		}
	}
}
