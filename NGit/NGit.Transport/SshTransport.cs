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
using TransportException = NGit.Errors.TransportException;

/// <summary>
/// The base class for transports that use SSH protocol. This class allows
/// customizing SSH connection settings.
/// </summary>
public abstract class SshTransport : TcpTransport {
	private global::NGit.Transport.SshSessionFactory sch;

	/// <summary>The open SSH session</summary>
	private IRemoteSession sock;

	/// <summary>Create a new transport instance.</summary>
	/// <param name="local">
	/// the repository this instance will fetch into, or push out of.
	///            This must be the repository passed to
	///            <see cref="Transport.Open"/>.
	/// </param>
	/// <param name="uri">
	/// the URI used to access the remote repository. This must be the
	///            URI passed to <see cref="Transport.Open"/>.
	/// </param>
	protected internal SshTransport(Repository local, URIish uri) : base(local, uri) {
		sch = global::NGit.Transport.SshSessionFactory.GetInstance();
	}

	/// <summary>Create a new transport instance without a local repository.</summary>
	/// <param name="uri">
	/// the URI used to access the remote repository. This must be the
	///            URI passed to <see cref="Transport.Open"/>.
	/// </param>
	protected internal SshTransport(URIish uri) : base(uri) {
		sch = global::NGit.Transport.SshSessionFactory.GetInstance();
	}

	/// <summary>Get the SSH session factory</summary>
	/// <value>
	/// the SSH session factory that will be used for creating SSH
	///         sessions
	/// </value>
	public virtual global::NGit.Transport.SshSessionFactory SshSessionFactory {
		get {
			return sch;
		}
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

	/// <summary>Get the default SSH session</summary>
	/// <value>a remote session</value>
	/// <exception cref="TransportException">in case of error with opening SSH session</exception>
	protected internal virtual IRemoteSession Session {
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
