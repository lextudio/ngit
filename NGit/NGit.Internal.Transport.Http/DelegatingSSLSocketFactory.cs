/*
 * Copyright (c) 2020 Thomas Wolf <thomas.wolf@paranor.ch>
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Http;

using Sharpen;

/// <summary>
/// An <c>SSLSocketFactory</c> that delegates to another factory and allows
/// configuring the created socket via <see cref="DelegatingSSLSocketFactory.Configure"/> before it is
/// returned.
/// </summary>
public abstract class DelegatingSSLSocketFactory : SSLSocketFactory {
	private readonly SSLSocketFactory @delegate;

	/// <summary>
	/// Creates a new <see cref="DelegatingSSLSocketFactory"/> based on the given
	/// delegate.
	/// </summary>
	/// <param name="delegate"><c>SSLSocketFactory</c> to delegate to</param>
	public DelegatingSSLSocketFactory(SSLSocketFactory @delegate) {
		this.@delegate = @delegate;
	}

	public override SSLSocket CreateSocket() {
		return Prepare(@delegate.CreateSocket());
	}

	public override SSLSocket CreateSocket(string host, int port) {
		return Prepare(@delegate.CreateSocket(host, port));
	}

	public override SSLSocket CreateSocket(string host, int port, InetAddress localAddress, int localPort) {
		return Prepare(@delegate.CreateSocket(host, port, localAddress, localPort));
	}

	public override SSLSocket CreateSocket(InetAddress host, int port) {
		return Prepare(@delegate.CreateSocket(host, port));
	}

	public override SSLSocket CreateSocket(InetAddress host, int port, InetAddress localAddress, int localPort) {
		return Prepare(@delegate.CreateSocket(host, port, localAddress, localPort));
	}

	public override SSLSocket CreateSocket(Socket socket, string host, int port, bool autoClose) {
		return Prepare(@delegate.CreateSocket(socket, host, port, autoClose));
	}

	public override string[] GetDefaultCipherSuites() {
		return @delegate.GetDefaultCipherSuites();
	}

	public override string[] GetSupportedCipherSuites() {
		return @delegate.GetSupportedCipherSuites();
	}

	private SSLSocket Prepare(Socket socket) {
		SSLSocket sslSocket = (SSLSocket)socket;
		Configure(sslSocket);
		return sslSocket;
	}

	/// <summary>Configure the newly created socket.</summary>
	/// <param name="socket">to configure</param>
	/// <exception cref="System.IO.IOException">if the socket cannot be configured</exception>
	protected internal abstract void Configure(SSLSocket socket);
}
