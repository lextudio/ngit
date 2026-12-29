/*
 * Copyright (C) 2015, Google Inc. and others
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
using ServiceNotAuthorizedException = NGit.Transport.Resolver.ServiceNotAuthorizedException;
using ServiceNotEnabledException = NGit.Transport.Resolver.ServiceNotEnabledException;
using TransportException = NGit.Errors.TransportException;

internal class InternalPushConnection<C> : BasePackPushConnection {
	internal Thread worker;

	/*
	 * Constructor for InternalPushConnection.
	 *
	 * @param transport
	 *            a {@link org.eclipse.jgit.transport.PackTransport}
	 * @param receivePackFactory
	 *            a
	 *            {@link org.eclipse.jgit.transport.resolver.ReceivePackFactory}
	 * @param req
	 *            a request
	 * @param remote
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             if any.
	 */
	public InternalPushConnection(PackTransport transport, global::NGit.Transport.Resolver.ReceivePackFactory<C> receivePackFactory, C req, Repository remote) : base(transport) {
		PipedInputStream in_r;
		PipedOutputStream in_w;
		PipedInputStream out_r;
		PipedOutputStream out_w;
		try {
			in_r = new PipedInputStream();
			in_w = new PipedOutputStream(in_r);
			out_r = new PipedInputStream();
			out_w = new PipedOutputStream(out_r);
		}
		catch (System.IO.IOException err) {
			remote.Close();
			throw new TransportException(uri, JGitText.Get().cannotConnectPipes, err);
		}
		worker = new Thread_1(this, receivePackFactory, req, remote, out_r, in_w, "JGit-Receive-Pack");
		worker.Start();
		Init(in_r, out_w);
		ReadAdvertisedRefs();
	}

	public override void Close() {
		base.Close();
		if (worker != null) {
			try {
				worker.Join();
			}
			catch (System.Threading.ThreadInterruptedException ie) {
				// Stop waiting and return anyway.
			}
			finally {
				worker = null;
			}
		}
	}

	internal sealed class Thread_1 : Thread {
		internal Thread_1(InternalPushConnection<C> outer_, global::NGit.Transport.Resolver.ReceivePackFactory<C> val_receivePackFactory, C val_req, Repository val_remote, PipedInputStream val_out_r, PipedOutputStream val_in_w, string base0_) : base(base0_) {
			this.outer_ = outer_;
			this.val_receivePackFactory = val_receivePackFactory;
			this.val_req = val_req;
			this.val_remote = val_remote;
			this.val_out_r = val_out_r;
			this.val_in_w = val_in_w;
		}

		//$NON-NLS-1$
		public override void Run() {
			try {
				ReceivePack rp = val_receivePackFactory.Create(val_req, val_remote);
				rp.Receive(val_out_r, val_in_w, JavaSystem.err);
			}
			catch (ServiceNotEnabledException e) {
				// Ignored. Client cannot use this repository.
			}
			catch (ServiceNotAuthorizedException e) {
				// Ignored. Client cannot use this repository.
			}
			catch (System.IO.IOException e) {
				// Since the InternalPushConnection is used in tests, we
				// want to avoid hiding exceptions because they can point to
				// programming errors on the server side. By rethrowing, the
				// default handler will dump it to stderr.
				throw new UncheckedIOException(e);
			}
			finally {
				try {
					val_out_r.Close();
				}
				catch (System.IO.IOException e2) {
					// Ignore close failure, we probably crashed above.
				}
				try {
					val_in_w.Close();
				}
				catch (System.IO.IOException e2) {
					// Ignore close failure, we probably crashed above.
				}
				val_remote.Close();
			}
		}

		internal readonly global::NGit.Transport.Resolver.ReceivePackFactory<C> val_receivePackFactory;

		internal readonly C val_req;

		internal readonly Repository val_remote;

		internal readonly PipedInputStream val_out_r;

		internal readonly PipedOutputStream val_in_w;

		internal readonly InternalPushConnection<C> outer_;
	}
}
