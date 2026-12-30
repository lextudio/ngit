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
using FS = NGit.Util.FS;
using JGitText = NGit.Internal.JGitText;
using NotSupportedException = NGit.Errors.NotSupportedException;
using Repository = NGit.Repository;
using TransportException = NGit.Errors.TransportException;

internal class TransportBundleFile : Transport, TransportBundle {
	internal sealed class TransportProtocol_1 : TransportProtocol {
		internal TransportProtocol_1() {
			Init_();
		}

		internal readonly string[] schemeNames = new string[] { "bundle", "file" };

		//$NON-NLS-1$ //$NON-NLS-2$
		internal Set<string> schemeSet;

		public override string GetName() {
			return JGitText.Get().transportProtoBundleFile;
		}

		public override Set<string> GetSchemes() {
			return schemeSet;
		}

		public override bool CanHandle(URIish uri, Repository local, string remoteName) {
			if (uri.GetPath() == null || uri.GetPort() > 0 || uri.GetUser() != null || uri.GetPass() != null || uri.GetHost() != null || (uri.GetScheme() != null && !GetSchemes().Contains(uri.GetScheme()))) {
				return false;
			}
			return true;
		}

		public override Transport Open(URIish uri, Repository local, string remoteName) {
			if ("bundle".Equals(uri.GetScheme())) {
				//$NON-NLS-1$
				File path = FS.DETECTED.Resolve(new File("."), uri.GetPath());
				//$NON-NLS-1$
				return new TransportBundleFile(local, uri, path);
			}
			// This is an ambiguous reference, it could be a bundle file
			// or it could be a Git repository. Allow TransportLocal to
			// resolve the path and figure out which type it is by testing
			// the target.
			//
			return TransportLocal.PROTO_LOCAL.Open(uri, local, remoteName);
		}

		public override Transport Open(URIish uri) {
			if ("bundle".Equals(uri.GetScheme())) {
				//$NON-NLS-1$
				File path = FS.DETECTED.Resolve(new File("."), uri.GetPath());
				//$NON-NLS-1$
				return new TransportBundleFile(uri, path);
			}
			return TransportLocal.PROTO_LOCAL.Open(uri);
		}

		private void Init_() {
			schemeSet = Collections.UnmodifiableSet<string>(new LinkedHashSet<string>(Arrays.AsList<string>(schemeNames)));
		}
	}

	internal static readonly TransportProtocol PROTO_BUNDLE = new TransportProtocol_1();

	private readonly File bundle;

	internal TransportBundleFile(Repository local, URIish uri, File bundlePath) : base(local, uri) {
		bundle = bundlePath;
	}

	/*
	 * Constructor for TransportBundleFile.
	 *
	 * @param uri
	 *            a {@link org.eclipse.jgit.transport.URIish} object.
	 * @param bundlePath
	 *            transport bundle path
	 */
	public TransportBundleFile(URIish uri, File bundlePath) : base(uri) {
		bundle = bundlePath;
	}

	public override FetchConnection OpenFetch() {
		InputStream src;
		try {
			src = new FileInputStream(bundle);
		}
		catch (System.IO.FileNotFoundException err) {
			TransportException te = new TransportException(uri, JGitText.Get().notFound);
			te.InitCause(err);
			throw te;
		}
		return new BundleFetchConnection(this, src);
	}

	public override PushConnection OpenPush() {
		throw new NotSupportedException(JGitText.Get().pushIsNotSupportedForBundleTransport);
	}

	public override void Close() {
		// Resources must be established per-connection.
	}
}
