/*
 * Copyright (C) 2007, Dave Watson <dwatson@mimvista.com>
 * Copyright (C) 2008, 2010 Google Inc.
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
using FS = NGit.Util.FS;
using JGitText = NGit.Internal.JGitText;
using MessageWriter = NGit.Util.Io.MessageWriter;
using NoRemoteRepositoryException = NGit.Errors.NoRemoteRepositoryException;
using Repository = NGit.Repository;
using RepositoryBuilder = NGit.RepositoryBuilder;
using RepositoryCache = NGit.RepositoryCache;
using StreamCopyThread = NGit.Util.Io.StreamCopyThread;
using TransportException = NGit.Errors.TransportException;

/*
 * Transport to access a local directory as though it were a remote peer.
 * <p>
 * This transport is suitable for use on the local system, where the caller has
 * direct read or write access to the "remote" repository.
 * <p>
 * By default this transport works by spawning a helper thread within the same
 * JVM, and processes the data transfer using a shared memory buffer between the
 * calling thread and the helper thread. This is a pure-Java implementation
 * which does not require forking an external process.
 * <p>
 * However, during {@link #openFetch()}, if the Transport has configured
 * {@link Transport#getOptionUploadPack()} to be anything other than
 * <code>"git-upload-pack"</code> or <code>"git upload-pack"</code>, this
 * implementation will fork and execute the external process, using an operating
 * system pipe to transfer data.
 * <p>
 * Similarly, during {@link #openPush()}, if the Transport has configured
 * {@link Transport#getOptionReceivePack()} to be anything other than
 * <code>"git-receive-pack"</code> or <code>"git receive-pack"</code>, this
 * implementation will fork and execute the external process, using an operating
 * system pipe to transfer data.
 */
internal class TransportLocal : Transport, PackTransport {
	internal sealed class TransportProtocol_1 : TransportProtocol {
		internal TransportProtocol_1() {
		}

		public override string GetName() {
			return JGitText.Get().transportProtoLocal;
		}

		public override Set<string> GetSchemes() {
			return Collections.Singleton<string>("file");
			//$NON-NLS-1$
		}

		public override bool CanHandle(URIish uri, Repository local, string remoteName) {
			if (uri.GetPath() == null || uri.GetPort() > 0 || uri.GetUser() != null || uri.GetPass() != null || uri.GetHost() != null || (uri.GetScheme() != null && !GetSchemes().Contains(uri.GetScheme()))) {
				return false;
			}
			return true;
		}

		public override Transport Open(URIish uri, Repository local, string remoteName) {
			File localPath = local.IsBare() ? local.GetDirectory() : local.GetWorkTree();
			File path = local.GetFS().Resolve(localPath, uri.GetPath());
			// If the reference is to a local file, C Git behavior says
			// assume this is a bundle, since repositories are directories.
			if (path.IsFile()) {
				return new TransportBundleFile(local, uri, path);
			}
			File gitDir = RepositoryCache.FileKey.Resolve(path, local.GetFS());
			if (gitDir == null) {
				throw new NoRemoteRepositoryException(uri, JGitText.Get().notFound);
			}
			return new TransportLocal(local, uri, gitDir);
		}

		public override Transport Open(URIish uri) {
			File path = FS.DETECTED.Resolve(new File("."), uri.GetPath());
			//$NON-NLS-1$
			// If the reference is to a local file, C Git behavior says
			// assume this is a bundle, since repositories are directories.
			if (path.IsFile()) {
				return new TransportBundleFile(uri, path);
			}
			File gitDir = RepositoryCache.FileKey.Resolve(path, FS.DETECTED);
			if (gitDir == null) {
				throw new NoRemoteRepositoryException(uri, JGitText.Get().notFound);
			}
			return new TransportLocal(uri, gitDir);
		}
	}

	internal static readonly TransportProtocol PROTO_LOCAL = new TransportProtocol_1();

	private readonly File remoteGitDir;

	internal TransportLocal(Repository local, URIish uri, File gitDir) : base(local, uri) {
		remoteGitDir = gitDir;
	}

	internal TransportLocal(URIish uri, File gitDir) : base(uri) {
		remoteGitDir = gitDir;
	}

	internal virtual UploadPack CreateUploadPack(Repository dst) {
		return new UploadPack(dst);
	}

	internal virtual ReceivePack CreateReceivePack(Repository dst) {
		return new ReceivePack(dst);
	}

	private Repository OpenRepo() {
		try {
			return (new RepositoryBuilder()).SetFS(local != null ? local.GetFS() : FS.DETECTED).SetGitDir(remoteGitDir).Build();
		}
		catch (System.IO.IOException err) {
			TransportException te = new TransportException(uri, JGitText.Get().notAGitDirectory);
			te.InitCause(err);
			throw te;
		}
	}

	public override FetchConnection OpenFetch() {
		return OpenFetch(Collections.EmptyList<RefSpec>());
	}

	public override FetchConnection OpenFetch(Collection<RefSpec> refSpecs, params string[] additionalPatterns) {
		string up = GetOptionUploadPack();
		if (!"git-upload-pack".Equals(up) && !"git upload-pack".Equals(up)) {
			//$NON-NLS-1$
			return new TransportLocal.ForkLocalFetchConnection(this, refSpecs, additionalPatterns);
		}
		global::NGit.Transport.Resolver.UploadPackFactory<object> upf = new global::NGit.Transport.Resolver.UploadPackFactoryLambda<object>((req, db) => CreateUploadPack(db));
		return new InternalFetchConnection<object>(this, upf, null, OpenRepo());
	}

	public override PushConnection OpenPush() {
		string rp = GetOptionReceivePack();
		if (!"git-receive-pack".Equals(rp) && !"git receive-pack".Equals(rp)) {
			return new TransportLocal.ForkLocalPushConnection(this);
		}
		global::NGit.Transport.Resolver.ReceivePackFactory<object> rpf = new global::NGit.Transport.Resolver.ReceivePackFactoryLambda<object>((req, db) => CreateReceivePack(db));
		return new InternalPushConnection<object>(this, rpf, null, OpenRepo());
	}

	public override void Close() {
		// Resources must be established per-connection.
	}

	/*
	 * Spawn process
	 *
	 * @param cmd
	 *            command
	 * @return a {@link java.lang.Process} object.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             if any.
	 */
	protected internal virtual Process Spawn(string cmd) {
		return Spawn(cmd, null);
	}

	/*
	 * Spawn process
	 *
	 * @param cmd
	 *            command
	 * @param protocolVersion
	 *            to use
	 * @return a {@link java.lang.Process} object.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             if any.
	 */
	private Process Spawn(string cmd, TransferConfig.ProtocolVersion protocolVersion) {
		try {
			string[] args = new string[] { "." };
			//$NON-NLS-1$
			ProcessBuilder proc = local.GetFS().RunInShell(cmd, args);
			proc.Directory(remoteGitDir);
			// Remove the same variables CGit does.
			Map<string, string> env = proc.Environment();
			env.Remove("GIT_ALTERNATE_OBJECT_DIRECTORIES");
			//$NON-NLS-1$
			env.Remove("GIT_CONFIG");
			//$NON-NLS-1$
			env.Remove("GIT_CONFIG_PARAMETERS");
			//$NON-NLS-1$
			env.Remove("GIT_DIR");
			//$NON-NLS-1$
			env.Remove("GIT_COMMON_DIR");
			//$NON-NLS-1$
			env.Remove("GIT_WORK_TREE");
			//$NON-NLS-1$
			env.Remove("GIT_GRAFT_FILE");
			//$NON-NLS-1$
			env.Remove("GIT_INDEX_FILE");
			//$NON-NLS-1$
			env.Remove("GIT_NO_REPLACE_OBJECTS");
			//$NON-NLS-1$
			if (TransferConfig.ProtocolVersion.V2.Equals(protocolVersion)) {
				env.Put(GitProtocolConstants.PROTOCOL_ENVIRONMENT_VARIABLE, GitProtocolConstants.VERSION_2_REQUEST);
			}
			return proc.Start();
		}
		catch (System.IO.IOException err) {
			throw new TransportException(uri, err.Message, err);
		}
	}

	internal class ForkLocalFetchConnection : BasePackFetchConnection {
		internal Process uploadPack;

		internal Thread errorReaderThread;

		internal ForkLocalFetchConnection(TransportLocal outer_) : this(outer_, Collections.EmptyList<RefSpec>()) {
		}

		internal ForkLocalFetchConnection(TransportLocal outer_, Collection<RefSpec> refSpecs, params string[] additionalPatterns) : base(outer_) {
			this.outer_ = outer_;
			MessageWriter msg = new MessageWriter();
			SetMessageWriter(msg);
			TransferConfig.ProtocolVersion gitProtocol = outer_.protocol;
			if (gitProtocol == null) {
				gitProtocol = TransferConfig.ProtocolVersion.V2;
			}
			uploadPack = outer_.Spawn(outer_.GetOptionUploadPack(), gitProtocol);
			InputStream upErr = uploadPack.GetErrorStream();
			errorReaderThread = new StreamCopyThread(upErr, msg.GetRawStream());
			errorReaderThread.Start();
			InputStream upIn = uploadPack.GetInputStream();
			OutputStream upOut = uploadPack.GetOutputStream();
			upIn = new BufferedInputStream(upIn);
			upOut = new BufferedOutputStream(upOut);
			Init(upIn, upOut);
			if (!ReadAdvertisedRefs()) {
				LsRefs(refSpecs, additionalPatterns);
			}
		}

		public override void Close() {
			base.Close();
			if (uploadPack != null) {
				try {
					uploadPack.WaitFor();
				}
				catch (System.Threading.ThreadInterruptedException ie) {
					// Stop waiting and return anyway.
				}
				finally {
					uploadPack = null;
				}
			}
			if (errorReaderThread != null) {
				try {
					errorReaderThread.Join();
				}
				catch (System.Threading.ThreadInterruptedException e) {
					// Stop waiting and return anyway.
				}
				finally {
					errorReaderThread = null;
				}
			}
		}

		internal readonly TransportLocal outer_;
	}

	internal class ForkLocalPushConnection : BasePackPushConnection {
		internal Process receivePack;

		internal Thread errorReaderThread;

		internal ForkLocalPushConnection(TransportLocal outer_) : base(outer_) {
			this.outer_ = outer_;
			MessageWriter msg = new MessageWriter();
			SetMessageWriter(msg);
			receivePack = outer_.Spawn(outer_.GetOptionReceivePack());
			InputStream rpErr = receivePack.GetErrorStream();
			errorReaderThread = new StreamCopyThread(rpErr, msg.GetRawStream());
			errorReaderThread.Start();
			InputStream rpIn = receivePack.GetInputStream();
			OutputStream rpOut = receivePack.GetOutputStream();
			rpIn = new BufferedInputStream(rpIn);
			rpOut = new BufferedOutputStream(rpOut);
			Init(rpIn, rpOut);
			ReadAdvertisedRefs();
		}

		public override void Close() {
			base.Close();
			if (receivePack != null) {
				try {
					receivePack.WaitFor();
				}
				catch (System.Threading.ThreadInterruptedException ie) {
					// Stop waiting and return anyway.
				}
				finally {
					receivePack = null;
				}
			}
			if (errorReaderThread != null) {
				try {
					errorReaderThread.Join();
				}
				catch (System.Threading.ThreadInterruptedException e) {
					// Stop waiting and return anyway.
				}
				finally {
					errorReaderThread = null;
				}
			}
		}

		internal readonly TransportLocal outer_;
	}
}
