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

/*
 * An {@link SSLSocketFactory} that delegates to another factory and allows
 * configuring the created socket via {@link #configure(SSLSocket)} before it is
 * returned.
 */
public abstract class DelegatingSSLSocketFactory : SSLSocketFactory {
	private readonly SSLSocketFactory @delegate;

	/*
	 * Creates a new {@link DelegatingSSLSocketFactory} based on the given
	 * delegate.
	 *
	 * @param delegate
	 *            {@link SSLSocketFactory} to delegate to
	 */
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

	/*
	 * Configure the newly created socket.
	 *
	 * @param socket
	 *            to configure
	 * @throws IOException
	 *             if the socket cannot be configured
	 */
	protected internal abstract void Configure(SSLSocket socket);
}
