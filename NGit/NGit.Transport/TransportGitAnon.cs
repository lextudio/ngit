/*
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, 2020 Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using Repository = NGit.Repository;
using TransportException = NGit.Errors.TransportException;

/*
 * Transport through a git-daemon waiting for anonymous TCP connections.
 * <p>
 * This transport supports the <code>git://</code> protocol, usually run on
 * the IANA registered port 9418. It is a popular means for distributing open
 * source projects, as there are no authentication or authorization overheads.
 */
internal class TransportGitAnon : TcpTransport, PackTransport {
	internal const int GIT_PORT = Daemon.DEFAULT_PORT;

	internal sealed class TransportProtocol_1 : TransportProtocol {
		internal TransportProtocol_1() {
		}

		public override string GetName() {
			return JGitText.Get().transportProtoGitAnon;
		}

		public override Set<string> GetSchemes() {
			return Collections.Singleton<string>("git");
			//$NON-NLS-1$
		}

		public override Set<TransportProtocol.URIishField> GetRequiredFields() {
			return Collections.UnmodifiableSet<TransportProtocol.URIishField>(EnumSet.Of<TransportProtocol.URIishField>(TransportProtocol.URIishField.HOST, TransportProtocol.URIishField.PATH));
		}

		public override Set<TransportProtocol.URIishField> GetOptionalFields() {
			return Collections.UnmodifiableSet<TransportProtocol.URIishField>(EnumSet.Of<TransportProtocol.URIishField>(TransportProtocol.URIishField.PORT));
		}

		public override int GetDefaultPort() {
			return GIT_PORT;
		}

		public override Transport Open(URIish uri, Repository local, string remoteName) {
			return new TransportGitAnon(local, uri);
		}

		public override Transport Open(URIish uri) {
			return new TransportGitAnon(uri);
		}
	}

	internal static readonly TransportProtocol PROTO_GIT = new TransportProtocol_1();

	internal TransportGitAnon(Repository local, URIish uri) : base(local, uri) {
	}

	internal TransportGitAnon(URIish uri) : base(uri) {
	}

	public override FetchConnection OpenFetch() {
		return new TransportGitAnon.TcpFetchConnection(this);
	}

	public override FetchConnection OpenFetch(Collection<RefSpec> refSpecs, params string[] additionalPatterns) {
		return new TransportGitAnon.TcpFetchConnection(this, refSpecs, additionalPatterns);
	}

	public override PushConnection OpenPush() {
		return new TransportGitAnon.TcpPushConnection(this);
	}

	public override void Close() {
		// Resources must be established per-connection.
	}

	internal virtual Socket OpenConnection() {
		int tms = GetTimeout() > 0 ? GetTimeout() * 1000 : 0;
		int port = uri.GetPort() > 0 ? uri.GetPort() : GIT_PORT;
		Socket s = new Socket();
		try {
			InetAddress host = InetAddress.GetByName(uri.GetHost());
			s.Connect(new InetSocketAddress(host, port), tms);
		}
		catch (System.IO.IOException c) {
			try {
				s.Close();
			}
			catch (System.IO.IOException closeErr) {
				// ignore a failure during close, we're already failing
			}
			if (c is UnknownHostException) {
				throw new TransportException(uri, JGitText.Get().unknownHost);
			}
			if (c is ConnectException) {
				throw new TransportException(uri, c.Message);
			}
			throw new TransportException(uri, c.Message, c);
		}
		return s;
	}

	internal virtual void Service(string name, PacketLineOut pckOut, TransferConfig.ProtocolVersion gitProtocol) {
		StringBuilder cmd = new StringBuilder();
		cmd.Append(name);
		cmd.Append(' ');
		cmd.Append(uri.GetPath());
		cmd.Append('\u0000');
		cmd.Append("host=");
		//$NON-NLS-1$
		cmd.Append(uri.GetHost());
		if (uri.GetPort() > 0 && uri.GetPort() != GIT_PORT) {
			cmd.Append(":");
			//$NON-NLS-1$
			cmd.Append(uri.GetPort());
		}
		cmd.Append('\u0000');
		if (TransferConfig.ProtocolVersion.V2.Equals(gitProtocol)) {
			cmd.Append('\u0000');
			cmd.Append(GitProtocolConstants.VERSION_2_REQUEST);
			cmd.Append('\u0000');
		}
		pckOut.WriteString(cmd.ToString());
		pckOut.Flush();
	}

	internal class TcpFetchConnection : BasePackFetchConnection {
		internal Socket sock;

		internal TcpFetchConnection(TransportGitAnon outer_) : this(outer_, Collections.EmptyList<RefSpec>()) {
		}

		internal TcpFetchConnection(TransportGitAnon outer_, Collection<RefSpec> refSpecs, params string[] additionalPatterns) : base(outer_) {
			this.outer_ = outer_;
			sock = outer_.OpenConnection();
			try {
				InputStream sIn = sock.GetInputStream();
				OutputStream sOut = sock.GetOutputStream();
				sIn = new BufferedInputStream(sIn);
				sOut = new BufferedOutputStream(sOut);
				Init(sIn, sOut);
				TransferConfig.ProtocolVersion gitProtocol = outer_.protocol;
				if (gitProtocol == null) {
					gitProtocol = TransferConfig.ProtocolVersion.V2;
				}
				outer_.Service("git-upload-pack", pckOut, gitProtocol);
				//$NON-NLS-1$
			}
			catch (System.IO.IOException err) {
				Close();
				throw new TransportException(uri, JGitText.Get().remoteHungUpUnexpectedly, err);
			}
			if (!ReadAdvertisedRefs()) {
				LsRefs(refSpecs, additionalPatterns);
			}
		}

		public override void Close() {
			base.Close();
			if (sock != null) {
				try {
					sock.Close();
				}
				catch (System.IO.IOException err) {
					// Ignore errors during close.
				}
				finally {
					sock = null;
				}
			}
		}

		internal readonly TransportGitAnon outer_;
	}

	internal class TcpPushConnection : BasePackPushConnection {
		internal Socket sock;

		internal TcpPushConnection(TransportGitAnon outer_) : base(outer_) {
			this.outer_ = outer_;
			sock = outer_.OpenConnection();
			try {
				InputStream sIn = sock.GetInputStream();
				OutputStream sOut = sock.GetOutputStream();
				sIn = new BufferedInputStream(sIn);
				sOut = new BufferedOutputStream(sOut);
				Init(sIn, sOut);
				outer_.Service("git-receive-pack", pckOut, null);
				//$NON-NLS-1$
			}
			catch (System.IO.IOException err) {
				Close();
				throw new TransportException(uri, JGitText.Get().remoteHungUpUnexpectedly, err);
			}
			ReadAdvertisedRefs();
		}

		public override void Close() {
			base.Close();
			if (sock != null) {
				try {
					sock.Close();
				}
				catch (System.IO.IOException err) {
					// Ignore errors during close.
				}
				finally {
					sock = null;
				}
			}
		}

		internal readonly TransportGitAnon outer_;
	}
}
