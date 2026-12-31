/*
 * Copyright (C) 2009, Constantine Plotnikov <constantine.plotnikov@gmail.com>
 * Copyright (C) 2008, Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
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
using NotSupportedException = NGit.Errors.NotSupportedException;
using Repository = NGit.Repository;
using TransportException = NGit.Errors.TransportException;

/// <summary>Single shot fetch from a streamed Git bundle.</summary>
/// <remarks>
/// The bundle is read from an unbuffered input stream, which limits the
/// transport to opening at most one FetchConnection before needing to recreate
/// the transport instance.
/// </remarks>
public class TransportBundleStream : Transport, ITransportBundle {
	private InputStream src;

	/// <summary>Create a new transport to fetch objects from a streamed bundle.</summary>
	/// <param name="db">repository the fetched objects will be loaded into.</param>
	/// <param name="uri">
	/// symbolic name of the source of the stream. The URI can
	///            reference a non-existent resource. It is used only for
	///            exception reporting.
	/// </param>
	/// <param name="in">the stream to read the bundle from.</param>
	/// <remarks>
	/// <para>
	/// The stream can be unbuffered (buffering is automatically provided
	/// internally to smooth out short reads) and unpositionable (the stream is
	/// read from only once, sequentially).
	/// </para><para>
	/// When the FetchConnection or the this instance is closed the supplied
	/// input stream is also automatically closed. This frees callers from
	/// needing to keep track of the supplied stream.</para>
	/// </remarks>
	public TransportBundleStream(Repository db, URIish uri, InputStream @in) : base(db, uri) {
		src = @in;
	}

	public override IFetchConnection OpenFetch() {
		if (src == null) {
			throw new TransportException(uri, JGitText.Get().onlyOneFetchSupported);
		}
		try {
			return new BundleFetchConnection(this, src);
		}
		finally {
			src = null;
		}
	}

	public override IPushConnection OpenPush() {
		throw new NotSupportedException(JGitText.Get().pushIsNotSupportedForBundleTransport);
	}

	public override void Close() {
		if (src != null) {
			try {
				src.Close();
			}
			catch (System.IO.IOException err) {
				// Ignore a close error.
			}
			finally {
				src = null;
			}
		}
	}
}
