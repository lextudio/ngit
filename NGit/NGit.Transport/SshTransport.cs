/*
 * Copyright (C) 2009, Constantine Plotnikov <constantine.plotnikov@gmail.com>
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2009, JetBrains s.r.o.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2008-2009, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using FS = NGit.Util.FS;
using JGitText = NGit.Internal.JGitText;
using Repository = NGit.Repository;

/*
 * The base class for transports that use SSH protocol. This class allows
 * customizing SSH connection settings.
 */
public abstract class SshTransport : TcpTransport {
	private global::NGit.Transport.SshSessionFactory sch;

	/*
	 * The open SSH session
	 */
	private RemoteSession sock;

	/*
	 * Create a new transport instance.
	 *
	 * @param local
	 *            the repository this instance will fetch into, or push out of.
	 *            This must be the repository passed to
	 *            {@link #open(Repository, URIish)}.
	 * @param uri
	 *            the URI used to access the remote repository. This must be the
	 *            URI passed to {@link #open(Repository, URIish)}.
	 */
	protected internal SshTransport(Repository local, URIish uri) : base(local, uri) {
		sch = global::NGit.Transport.SshSessionFactory.GetInstance();
	}

	/*
	 * Create a new transport instance without a local repository.
	 *
	 * @param uri the URI used to access the remote repository. This must be the
	 *            URI passed to {@link #open(URIish)}.
	 * @since 3.5
	 */
	protected internal SshTransport(URIish uri) : base(uri) {
		sch = global::NGit.Transport.SshSessionFactory.GetInstance();
	}

	/*
	 * Get the SSH session factory
	 *
	 * @return the SSH session factory that will be used for creating SSH
	 *         sessions
	 */
	public virtual global::NGit.Transport.SshSessionFactory SshSessionFactory {
		get {
			return sch;
		}
		/*
		 * Set SSH session factory instead of the default one for this instance of
		 * the transport.
		 *
		 * @param factory
		 *            a factory to set, must not be null
		 * @throws java.lang.IllegalStateException
		 *             if session has been already created.
		 */
		set {
			if (value == null) {
				throw new System.NullReferenceException(JGitText.Get().theFactoryMustNotBeNull);
			}
			if (sock != null) {
				throw new System.InvalidOperationException(JGitText.Get().anSSHSessionHasBeenAlreadyCreated);
			}
			sch = value;
		}
	}

	/*
	 * Get the default SSH session
	 *
	 * @return a remote session
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             in case of error with opening SSH session
	 */
	protected internal virtual RemoteSession Session {
		get {
			if (sock != null) {
				return sock;
			}
			int tms = Timeout > 0 ? Timeout * 1000 : 0;
			FS fs = local == null ? FS.Detect() : local.FS;
			sock = sch.GetSession(uri, CredentialsProvider, fs, tms);
			return sock;
		}
	}

	public override void Close() {
		if (sock != null) {
			try {
				sch.ReleaseSession(sock);
			}
			finally {
				sock = null;
			}
		}
	}
}
