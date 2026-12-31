/*
 * Copyright (C) 2008-2009, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/// <summary>Active network client of <see cref="Daemon"/>.</summary>
public class DaemonClient {
	private readonly global::NGit.Transport.Daemon daemon;

	private InetAddress peer;

	private global::Sharpen.InputStream rawIn;

	private global::Sharpen.OutputStream rawOut;

	internal DaemonClient(global::NGit.Transport.Daemon d) {
		daemon = d;
	}

	internal virtual void SetRemoteAddress(InetAddress ia) {
		peer = ia;
	}

	/// <summary>Get the daemon which spawned this client.</summary>
	/// <value>the daemon which spawned this client.</value>
	public virtual global::NGit.Transport.Daemon Daemon => daemon;

	/// <summary>Get Internet address of the remote client.</summary>
	/// <value>Internet address of the remote client.</value>
	public virtual InetAddress RemoteAddress => peer;

	/// <summary>Get input stream to read from the connected client.</summary>
	/// <value>input stream to read from the connected client.</value>
	public virtual global::Sharpen.InputStream InputStream => rawIn;

	/// <summary>Get output stream to send data to the connected client.</summary>
	/// <value>output stream to send data to the connected client.</value>
	public virtual global::Sharpen.OutputStream OutputStream => rawOut;

	internal virtual void Execute(Socket sock) {
		rawIn = new BufferedInputStream(sock.GetInputStream());
		rawOut = new BufferedOutputStream(sock.GetOutputStream());
		if (0 < daemon.Timeout) {
			sock.SetSoTimeout(daemon.Timeout * 1000);
		}
		string cmd = (new PacketLineIn(rawIn)).ReadStringRaw();
		Collection<string> extraParameters = null;
		int nulnul = cmd.IndexOfOrdinal("\u0000\u0000");
		//$NON-NLS-1$
		if (nulnul != -1) {
			extraParameters = Arrays.AsList<string>(cmd.Substring(nulnul + 2).SplitRegex("\u0000"));
			//$NON-NLS-1$
		}
		int nul = cmd.IndexOfOrdinal('\u0000');
		if (nul >= 0) {
			// Newer clients hide a "host" header behind this byte.
			// Currently we don't use it for anything, so we ignore
			// this portion of the command.
			//
			cmd = cmd.SubstringTo(0, nul);
		}
		DaemonService srv = Daemon.MatchService(cmd);
		if (srv == null) {
			return;
		}
		sock.SetSoTimeout(0);
		srv.Execute(this, cmd, extraParameters);
	}
}
