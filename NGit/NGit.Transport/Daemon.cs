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
using JGitText = NGit.Internal.JGitText;
using PersonIdent = NGit.PersonIdent;
using Repository = NGit.Repository;
using RepositoryNotFoundException = NGit.Errors.RepositoryNotFoundException;
using ServiceNotAuthorizedException = NGit.Transport.Resolver.ServiceNotAuthorizedException;
using ServiceNotEnabledException = NGit.Transport.Resolver.ServiceNotEnabledException;

/// <summary>Basic daemon for the anonymous <c>git://</c> transport protocol.</summary>
public class Daemon {
	/// <summary>9418: IANA assigned port number for Git.</summary>
	[Sharpen.JavaName("DEFAULT_PORT")] public const int DefaultPort = 9418;

	[Sharpen.JavaName("BACKLOG")] private const int Backlog = 5;

	private InetSocketAddress myAddress;

	private readonly DaemonService[] services;

	private readonly ThreadGroup processors;

	private Daemon.Acceptor acceptThread;

	private int timeout;

	private global::NGit.Storage.Pack.PackConfig packConfig;

	private volatile global::NGit.Transport.Resolver.IRepositoryResolver<DaemonClient> repositoryResolver;

	internal volatile global::NGit.Transport.Resolver.IUploadPackFactory<DaemonClient> uploadPackFactory;

	internal volatile global::NGit.Transport.Resolver.IReceivePackFactory<DaemonClient> receivePackFactory;

	/// <summary>Configure a daemon to listen on any available network port.</summary>
	public Daemon() : this(null) {
	}

	/// <summary>Configure a new daemon for the specified network address.</summary>
	/// <param name="addr">
	/// address to listen for connections on. If null, any available
	///            port will be chosen on all network interfaces.
	/// </param>
	public Daemon(InetSocketAddress addr) {
		myAddress = addr;
		processors = new ThreadGroup("Git-Daemon");
		//$NON-NLS-1$
		repositoryResolver = new global::NGit.Transport.Resolver.RepositoryResolverLambda<DaemonClient>((req, name) => {
			throw new RepositoryNotFoundException(name);
		});
		uploadPackFactory = new global::NGit.Transport.Resolver.UploadPackFactoryLambda<DaemonClient>((req, db) => {
			UploadPack up = new UploadPack(db);
			up.Timeout = Timeout;
			up.SetPackConfig(PackConfig);
			return up;
		});
		receivePackFactory = new global::NGit.Transport.Resolver.ReceivePackFactoryLambda<DaemonClient>((req, db) => {
			ReceivePack rp = new ReceivePack(db);
			InetAddress peer = req.RemoteAddress;
			string host = peer.GetCanonicalHostName();
			if (host == null) {
				host = peer.GetHostAddress();
			}
			string name = "anonymous";
			//$NON-NLS-1$
			string email = name + "@" + host;
			//$NON-NLS-1$
			rp.RefLogIdent = new PersonIdent(name, email);
			rp.Timeout = Timeout;
			return rp;
		});
		services = new DaemonService[] { new DaemonService_2(this, "upload-pack", "uploadpack"), new DaemonService_3(this, "receive-pack", "receivepack") };
	}

	/// <summary>Get the address connections are received on.</summary>
	/// <value>the address connections are received on.</value>
	public virtual InetSocketAddress Address {
		get {
			lock (this) {
				return myAddress;
			}
		}
	}

	/// <summary>Lookup a supported service so it can be reconfigured.</summary>
	/// <param name="name">
	/// name of the service; e.g. "receive-pack"/"git-receive-pack" or
	///            "upload-pack"/"git-upload-pack".
	/// </param>
	/// <returns>
	/// the service; null if this daemon implementation doesn't support
	///         the requested service type.
	/// </returns>
	public virtual DaemonService GetService(string name) {
		lock (this) {
			if (!name.StartsWithOrdinal("git-")) {
				name = "git-" + name;
			}
			//$NON-NLS-1$
			foreach (DaemonService s in services) {
				if (s.CommandName.Equals(name)) {
					return s;
				}
			}
			return null;
		}
	}

	/// <summary>Get timeout (in seconds) before aborting an IO operation.</summary>
	/// <value>timeout (in seconds) before aborting an IO operation.</value>
	public virtual int Timeout {
		get {
			return timeout;
		}
		set {
			timeout = value;
		}
	}

	/// <summary>Get configuration controlling packing, may be null.</summary>
	/// <value>configuration controlling packing, may be null.</value>
	public virtual global::NGit.Storage.Pack.PackConfig PackConfig {
		get {
			return packConfig;
		}
		set {
			this.packConfig = value;
		}
	}

	/// <summary>Set the resolver used to locate a repository by name.</summary>
	/// <param name="resolver">the resolver instance.</param>
	public virtual void SetRepositoryResolver(global::NGit.Transport.Resolver.IRepositoryResolver<DaemonClient> resolver) {
		repositoryResolver = resolver;
	}

	/// <summary>Set the factory to construct and configure per-request UploadPack.</summary>
	/// <param name="factory">the factory. If null upload-pack is disabled.</param>
	public virtual void SetUploadPackFactory(global::NGit.Transport.Resolver.IUploadPackFactory<DaemonClient> factory) {
		if (factory != null) {
			uploadPackFactory = factory;
		}
		else {
			uploadPackFactory = new global::NGit.Transport.Resolver.UploadPackFactoryLambda<DaemonClient>((req, db) => {
				throw new ServiceNotEnabledException();
			});
		}
	}

	/// <summary>Get the factory used to construct per-request ReceivePack.</summary>
	/// <value>the factory.</value>
	public virtual global::NGit.Transport.Resolver.IReceivePackFactory<DaemonClient> ReceivePackFactory {
		get {
			return receivePackFactory;
		}
		set {
			if (value != null) {
				receivePackFactory = value;
			}
			else {
				receivePackFactory = new global::NGit.Transport.Resolver.ReceivePackFactoryLambda<DaemonClient>((req, db) => {
					throw new ServiceNotEnabledException();
				});
			}
		}
	}

	internal class Acceptor : Thread {
		internal readonly ServerSocket listenSocket;

		internal readonly AtomicBoolean running = new AtomicBoolean(true);

		public Acceptor(global::NGit.Transport.Daemon outer_, ThreadGroup group, string name, ServerSocket socket) : base(group, name) {
			this.outer_ = outer_;
			this.listenSocket = socket;
		}

		public override void Run() {
			SetUncaughtExceptionHandler(new Thread.UncaughtExceptionHandlerLambda((thread, throwable) => Terminate()));
			while (IsRunning) {
				try {
					outer_.StartClient(listenSocket.Accept());
				}
				catch (SocketException e) {
					// Test again to see if we should keep accepting.
				}
				catch (System.IO.IOException e) {
					break;
				}
			}
			Terminate();
		}

		internal void Terminate() {
			try {
				ShutDown();
			}
			finally {
				outer_.ClearThread();
			}
		}

		public virtual bool IsRunning => running.Get();

		public virtual void ShutDown() {
			running.Set(false);
			try {
				listenSocket.Close();
			}
			catch (System.IO.IOException err) {
				//
			}
		}

		internal readonly global::NGit.Transport.Daemon outer_;
	}

	/// <summary>Start this daemon on a background thread.</summary>
	/// <exception cref="System.IO.IOException">the server socket could not be opened.</exception>
	/// <exception cref="System.InvalidOperationException">the daemon is already running.</exception>
	public virtual void Start() {
		lock (this) {
			if (acceptThread != null) {
				throw new System.InvalidOperationException(JGitText.Get().daemonAlreadyRunning);
			}
			ServerSocket socket = new ServerSocket();
			socket.SetReuseAddress(true);
			if (myAddress != null) {
				socket.Bind(myAddress, Backlog);
			}
			else {
				socket.Bind(new InetSocketAddress((InetAddress)(null), 0), Backlog);
			}
			myAddress = (InetSocketAddress)socket.GetLocalSocketAddress();
			acceptThread = new Daemon.Acceptor(this, processors, "Git-Daemon-Accept", socket);
			//$NON-NLS-1$
			acceptThread.Start();
		}
	}

	private void ClearThread() {
		lock (this) {
			acceptThread = null;
		}
	}

	/// <summary>Whether this daemon is receiving connections.</summary>
	/// <value><c>true</c> if this daemon is receiving connections.</value>
	public virtual bool IsRunning {
		get {
			lock (this) {
				return acceptThread != null && acceptThread.IsRunning;
			}
		}
	}

	/// <summary>Stop this daemon.</summary>
	public virtual void Stop() {
		lock (this) {
			if (acceptThread != null) {
				acceptThread.ShutDown();
			}
		}
	}

	/// <summary>Stops this daemon and waits until it's acceptor thread has finished.</summary>
	/// <exception cref="System.Threading.ThreadInterruptedException">if waiting for the acceptor thread is interrupted</exception>
	public virtual void StopAndWait() {
		Thread acceptor = null;
		lock (this) {
			acceptor = acceptThread;
			Stop();
		}
		if (acceptor != null) {
			acceptor.Join();
		}
	}

	internal sealed class Thread_1 : Thread {
		internal Thread_1(global::NGit.Transport.Daemon outer_, DaemonClient val_dc, Socket val_s, ThreadGroup base0_, string base1_) : base(base0_, base1_) {
			this.outer_ = outer_;
			this.val_dc = val_dc;
			this.val_s = val_s;
		}

		//$NON-NLS-1$
		public override void Run() {
			try {
				val_dc.Execute(val_s);
			}
			catch (ServiceNotEnabledException e) {
				// Ignored. Client cannot use this repository.
			}
			catch (ServiceNotAuthorizedException e) {
				// Ignored. Client cannot use this repository.
			}
			catch (System.IO.IOException e) {
				// Ignore unexpected IO exceptions from clients
			}
			finally {
				try {
					val_s.GetInputStream().Close();
				}
				catch (System.IO.IOException e) {
					// Ignore close exceptions
				}
				try {
					val_s.GetOutputStream().Close();
				}
				catch (System.IO.IOException e) {
					// Ignore close exceptions
				}
			}
		}

		internal readonly DaemonClient val_dc;

		internal readonly Socket val_s;

		internal readonly global::NGit.Transport.Daemon outer_;
	}

	internal virtual void StartClient(Socket s) {
		DaemonClient dc = new DaemonClient(this);
		SocketAddress peer = s.GetRemoteSocketAddress();
		if (peer is InetSocketAddress) {
			dc.SetRemoteAddress(((InetSocketAddress)peer).GetAddress());
		}
		(new Thread_1(this, dc, s, processors, "Git-Daemon-Client " + peer.ToString())).Start();
	}

	internal virtual DaemonService MatchService(string cmd) {
		lock (this) {
			foreach (DaemonService d in services) {
				if (d.Handles(cmd)) {
					return d;
				}
			}
			return null;
		}
	}

	internal virtual Repository OpenRepository(DaemonClient client, string name) {
		// Assume any attempt to use \ was by a Windows client
		// and correct to the more typical / used in Git URIs.
		//
		name = name.Replace('\\', '/');
		// git://thishost/path should always be name="/path" here
		//
		if (!name.StartsWithOrdinal("/")) {
			return null;
		}
		try {
			return repositoryResolver.Open(client, name.Substring(1));
		}
		catch (RepositoryNotFoundException e) {
			// null signals it "wasn't found", which is all that is suitable
			// for the remote client to know.
			return null;
		}
		catch (ServiceNotAuthorizedException e) {
			// null signals it "wasn't found", which is all that is suitable
			// for the remote client to know.
			return null;
		}
		catch (ServiceNotEnabledException e) {
			// null signals it "wasn't found", which is all that is suitable
			// for the remote client to know.
			return null;
		}
	}

	internal sealed class DaemonService_2 : DaemonService {
		internal DaemonService_2(Daemon outer_, string base0_, string base1_) : base(base0_, base1_) {
			this.outer_ = outer_;
			Init_();
		}

		protected internal override void Execute(DaemonClient dc, Repository db, Collection<string> extraParameters) {
			UploadPack up = outer_.uploadPackFactory.Create(dc, db);
			InputStream @in = dc.InputStream;
			OutputStream @out = dc.OutputStream;
			if (extraParameters != null) {
				up.SetExtraParameters(extraParameters);
			}
			up.Upload(@in, @out, null);
		}

		private void Init_() {
			{
				IsEnabled = true;
			}
		}

		internal readonly Daemon outer_;
	}

	internal sealed class DaemonService_3 : DaemonService {
		internal DaemonService_3(Daemon outer_, string base0_, string base1_) : base(base0_, base1_) {
			this.outer_ = outer_;
			Init_();
		}

		protected internal override void Execute(DaemonClient dc, Repository db, Collection<string> extraParameters) {
			ReceivePack rp = outer_.receivePackFactory.Create(dc, db);
			InputStream @in = dc.InputStream;
			OutputStream @out = dc.OutputStream;
			rp.Receive(@in, @out, null);
		}

		private void Init_() {
			{
				IsEnabled = false;
			}
		}

		internal readonly Daemon outer_;
	}
}
