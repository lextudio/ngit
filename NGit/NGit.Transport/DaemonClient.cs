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

/*
 * Active network client of {@link org.eclipse.jgit.transport.Daemon}.
 */
public class DaemonClient {
	private readonly Daemon daemon;

	private InetAddress peer;

	private InputStream rawIn;

	private OutputStream rawOut;

	internal DaemonClient(Daemon d) {
		daemon = d;
	}

	internal virtual void SetRemoteAddress(InetAddress ia) {
		peer = ia;
	}

	/*
	 * Get the daemon which spawned this client.
	 *
	 * @return the daemon which spawned this client.
	 */
	public virtual Daemon GetDaemon() {
		return daemon;
	}

	/*
	 * Get Internet address of the remote client.
	 *
	 * @return Internet address of the remote client.
	 */
	public virtual InetAddress GetRemoteAddress() {
		return peer;
	}

	/*
	 * Get input stream to read from the connected client.
	 *
	 * @return input stream to read from the connected client.
	 */
	public virtual InputStream GetInputStream() {
		return rawIn;
	}

	/*
	 * Get output stream to send data to the connected client.
	 *
	 * @return output stream to send data to the connected client.
	 */
	public virtual OutputStream GetOutputStream() {
		return rawOut;
	}

	internal virtual void Execute(Socket sock) {
		rawIn = new BufferedInputStream(sock.GetInputStream());
		rawOut = new BufferedOutputStream(sock.GetOutputStream());
		if (0 < daemon.GetTimeout()) {
			sock.SetSoTimeout(daemon.GetTimeout() * 1000);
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
		DaemonService srv = GetDaemon().MatchService(cmd);
		if (srv == null) {
			return;
		}
		sock.SetSoTimeout(0);
		srv.Execute(this, cmd, extraParameters);
	}
}
