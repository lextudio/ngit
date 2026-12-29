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

internal class InternalFetchConnection<C> : BasePackFetchConnection {
	internal Thread worker;

	/*
	 * Constructor for InternalFetchConnection.
	 *
	 * @param transport
	 *            a {@link org.eclipse.jgit.transport.PackTransport}
	 * @param uploadPackFactory
	 *            a
	 *            {@link org.eclipse.jgit.transport.resolver.UploadPackFactory}
	 * @param req
	 *            request
	 * @param remote
	 *            the remote {@link org.eclipse.jgit.lib.Repository}
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             if any.
	 */
	public InternalFetchConnection(PackTransport transport, global::NGit.Transport.Resolver.UploadPackFactory<C> uploadPackFactory, C req, Repository remote) : base(transport) {
		PipedInputStream in_r;
		PipedOutputStream in_w;
		PipedInputStream out_r;
		PipedOutputStream out_w;
		try {
			in_r = new PipedInputStream();
			in_w = new PipedOutputStream(in_r);
			out_r = new PipedInputStream_1(this);
			out_w = new PipedOutputStream(out_r);
		}
		catch (System.IO.IOException err) {
			remote.Close();
			throw new TransportException(uri, JGitText.Get().cannotConnectPipes, err);
		}
		worker = new Thread_2(this, uploadPackFactory, req, remote, out_r, in_w, "JGit-Upload-Pack");
		worker.Start();
		Init(in_r, out_w);
		ReadAdvertisedRefs();
	}

	public override void Close() {
		base.Close();
		try {
			if (worker != null) {
				worker.Join();
			}
		}
		catch (System.Threading.ThreadInterruptedException ie) {
			// Stop waiting and return anyway.
		}
		finally {
			worker = null;
		}
	}

	internal sealed class PipedInputStream_1 : PipedInputStream {
		internal PipedInputStream_1(InternalFetchConnection<C> outer_) {
			this.outer_ = outer_;
			Init_();
		}

		private void Init_() {
			{
				buffer = new byte[BasePackFetchConnection.MIN_CLIENT_BUFFER];
			}
		}

		internal readonly InternalFetchConnection<C> outer_;
	}

	internal sealed class Thread_2 : Thread {
		internal Thread_2(InternalFetchConnection<C> outer_, global::NGit.Transport.Resolver.UploadPackFactory<C> val_uploadPackFactory, C val_req, Repository val_remote, PipedInputStream val_out_r, PipedOutputStream val_in_w, string base0_) : base(base0_) {
			this.outer_ = outer_;
			this.val_uploadPackFactory = val_uploadPackFactory;
			this.val_req = val_req;
			this.val_remote = val_remote;
			this.val_out_r = val_out_r;
			this.val_in_w = val_in_w;
		}

		//$NON-NLS-1$
		public override void Run() {
			try {
				UploadPack rp = val_uploadPackFactory.Create(val_req, val_remote);
				rp.Upload(val_out_r, val_in_w, null);
			}
			catch (ServiceNotEnabledException e) {
				// Ignored. Client cannot use this repository.
			}
			catch (ServiceNotAuthorizedException e) {
				// Ignored. Client cannot use this repository.
			}
			catch (System.IO.IOException err) {
				// Client side of the pipes should report the problem.
				err.PrintStackTrace();
			}
			catch (System.Exception err) when (Sharpen.Throwables.IsRuntime(err)) {
				// Client side of the pipes should report the problem.
				err.PrintStackTrace();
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

		internal readonly global::NGit.Transport.Resolver.UploadPackFactory<C> val_uploadPackFactory;

		internal readonly C val_req;

		internal readonly Repository val_remote;

		internal readonly PipedInputStream val_out_r;

		internal readonly PipedOutputStream val_in_w;

		internal readonly InternalFetchConnection<C> outer_;
	}
}
