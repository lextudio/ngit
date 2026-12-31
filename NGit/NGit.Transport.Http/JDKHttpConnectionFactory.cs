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

/// <summary>
/// A factory returning instances of
/// <see cref="JDKHttpConnection"/>
/// </summary>
public class JDKHttpConnectionFactory : IHttpConnectionFactory2 {
	private readonly SSLSocketFactory customSslSocketFactory;

	/// <summary>Creates a factory using the JDK defaults for verified HTTPS connections.</summary>
	public JDKHttpConnectionFactory() : this(null) {
	}

	/// <summary>
	/// Creates a factory that applies <c>sslSocketFactory</c> to verified HTTPS
	/// connections (<c>sslVerify == true</c>).
	/// </summary>
	/// <param name="sslSocketFactory">
	/// custom <c>SSLSocketFactory</c> for verified HTTPS
	///            connections, or <c>null</c> to use the JDK defaults
	/// </param>
	/// <remarks>
	/// Connections with <c>sslVerify == false</c> continue to use an internal
	/// trust-all <c>SSLContext</c> rather than <c>sslSocketFactory</c>. The
	/// same <c>sslSocketFactory</c> instance is shared across all
	/// <see cref="IHttpConnectionFactory2.IGitSession"/>s created by this factory and
	/// must therefore be thread-safe.
	/// </remarks>
	public JDKHttpConnectionFactory(SSLSocketFactory sslSocketFactory) {
		this.customSslSocketFactory = sslSocketFactory;
	}

	public virtual IHttpConnection Create(URL url) {
		return new JDKHttpConnection(url);
	}

	public virtual IHttpConnection Create(URL url, Proxy proxy) {
		return new JDKHttpConnection(url, proxy);
	}

	public virtual IHttpConnectionFactory2.IGitSession NewSession() {
		return new JDKHttpConnectionFactory.JdkConnectionSession(customSslSocketFactory);
	}

	internal class JdkConnectionSession : IHttpConnectionFactory2.IGitSession {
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

		public virtual JDKHttpConnection Configure(IHttpConnection connection, bool sslVerify) {
			if (!(connection is JDKHttpConnection)) {
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().httpWrongConnectionType, (typeof(JDKHttpConnection)).GetName(), connection.GetType().GetName()));
			}
			JDKHttpConnection conn = (JDKHttpConnection)connection;
			string scheme = conn.URL.GetProtocol();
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

		IHttpConnection IHttpConnectionFactory2.IGitSession.Configure(IHttpConnection a0, bool a1) {
			return Configure(a0, a1);
		}
	}
}
