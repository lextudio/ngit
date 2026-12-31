/*
 * Copyright (C) 2018, 2022 Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Sshd;

using Sharpen;
using AttributeRepository = SshdSharp.Common.AttributeRepository;
using AuthenticationCanceledException = NGit.Internal.Transport.Sshd.AuthenticationCanceledException;
using AuthenticationLogger = NGit.Internal.Transport.Sshd.AuthenticationLogger;
using ChannelExec = SshdSharp.Client.Channel.ChannelExec;
using ClientChannelEvent = SshdSharp.Client.Channel.ClientChannelEvent;
using ClientSession = SshdSharp.Client.Session.ClientSession;
using CloseFuture = SshdSharp.Common.Future.CloseFuture;
using ConnectFuture = SshdSharp.Client.Future.ConnectFuture;
using HostConfigEntry = SshdSharp.Client.Config.Hosts.HostConfigEntry;
using IoUtils = SshdSharp.Common.Util.Io.IoUtils;
using JGitSshClient = NGit.Internal.Transport.Sshd.JGitSshClient;
using OpenSshConfigFile = NGit.Internal.Transport.Ssh.OpenSshConfigFile;
using PortForwardingTracker = SshdSharp.Client.Session.Forward.PortForwardingTracker;
using RemoteSession = NGit.Transport.RemoteSession;
using RemoteSession2 = NGit.Transport.RemoteSession2;
using SftpClient = SshdSharp.Sftp.Client.SftpClient;
using SftpClientFactory = SshdSharp.Sftp.Client.SftpClientFactory;
using SftpException = SshdSharp.Sftp.Common.SftpException;
using SftpModuleProperties = SshdSharp.Sftp.SftpModuleProperties;
using SshClient = SshdSharp.Client.SshClient;
using SshConstants = NGit.Transport.SshConstants;
using SshException = SshdSharp.Common.SshException;
using SshdSocketAddress = SshdSharp.Common.Util.Net.SshdSocketAddress;
using SshdText = NGit.Internal.Transport.Sshd.SshdText;
using StringUtils = NGit.Util.StringUtils;
using TransportException = NGit.Errors.TransportException;
using URIish = NGit.Transport.URIish;

/// <summary>
/// An implementation of <see cref="RemoteSession">RemoteSession</see> based on Apache MINA sshd.
/// </summary>
public class SshdSession : RemoteSession2 {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(SshdSession));

	[Sharpen.JavaName("SHORT_SSH_FORMAT")] private static readonly Pattern ShortSshFormat = Pattern.Compile("[-\\w.]+(?:@[-\\w.]+)?(?::\\d+)?");

	//$NON-NLS-1$
	[Sharpen.JavaName("MAX_DEPTH")] private const int MaxDepth = 10;

	private readonly CopyOnWriteArrayList<SessionCloseListener> listeners = new CopyOnWriteArrayList<SessionCloseListener>();

	private readonly URIish uri;

	private SshClient client;

	private ClientSession session;

	internal SshdSession(URIish uri, Supplier<SshClient> clientFactory) {
		this.uri = uri;
		this.client = clientFactory.Get();
	}

	internal virtual void Connect(Duration timeout) {
		if (!client.IsStarted) {
			client.Start();
		}
		try {
			session = Connect(uri, Collections.EmptyList<URIish>(), new global::SshdSharp.Common.Future.SshFutureListenerLambda<CloseFuture>((_) => NotifyCloseListeners()), timeout, MaxDepth);
		}
		catch (System.IO.IOException e) {
			Disconnect(e);
			throw e;
		}
	}

	private ClientSession Connect(URIish target, List<URIish> jumps, global::SshdSharp.Common.Future.SshFutureListener<CloseFuture> listener, Duration timeout, int depth) {
		if (--depth < 0) {
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxyJumpAbort, target));
		}
		HostConfigEntry hostConfig = GetHostConfig(target.User, target.Host, target.Port);
		string host = hostConfig.HostName;
		int port = hostConfig.Port;
		List<URIish> hops = DetermineHops(jumps, hostConfig, target.Host);
		ClientSession resultSession = null;
		ClientSession proxySession = null;
		PortForwardingTracker portForward = null;
		AuthenticationLogger authLog = null;
		try {
			if (!hops.IsEmpty()) {
				URIish hop = hops.Remove(0);
				if (Log.IsDebugEnabled()) {
					Log.Debug("Connecting to jump host {}", hop);
					//$NON-NLS-1$
				}
				proxySession = Connect(hop, hops, null, timeout, depth);
			}
			AttributeRepository context = null;
			if (proxySession != null) {
				SshdSocketAddress remoteAddress = new SshdSocketAddress(host, port);
				portForward = proxySession.CreateLocalPortForwardingTracker(SshdSocketAddress.LocalhostAddress, remoteAddress);
				// We must connect to the locally bound address, not the one
				// from the host config.
				context = AttributeRepository.OfKeyValuePair<SshdSocketAddress>(JGitSshClient.LocalForwardAddress, portForward.BoundAddress);
			}
			int timeoutInSec = OpenSshConfigFile.TimeSpec(hostConfig.GetProperty(SshConstants.ConnectTimeout));
			resultSession = Connect(hostConfig, context, timeoutInSec > 0 ? Duration.OfSeconds(timeoutInSec) : timeout);
			if (proxySession != null) {
				PortForwardingTracker tracker = portForward;
				ClientSession pSession = proxySession;
				resultSession.AddCloseFutureListener(new global::SshdSharp.Common.Future.SshFutureListenerLambda<CloseFuture>((_) => {
					IoUtils.CloseQuietly(tracker);
					string sessionName = pSession.ToString();
					try {
						pSession.Close();
					}
					catch (System.IO.IOException e) {
						Log.Error(MessageFormat.Format(SshdText.Get().sshProxySessionCloseFailed, sessionName), e);
					}
				}));
				portForward = null;
				proxySession = null;
			}
			if (listener != null) {
				resultSession.AddCloseFutureListener(listener);
			}
			// Authentication timeout is by default 2 minutes.
			authLog = new AuthenticationLogger(resultSession);
			resultSession.Auth().Verify(resultSession.AuthTimeout);
			return resultSession;
		}
		catch (System.IO.IOException e) {
			Close(portForward, e);
			Close(proxySession, e);
			Close(resultSession, e);
			if (e is SshException && ((SshException)e).DisconnectCode == global::SshdSharp.Common.SshConstants.Ssh2DisconnectNoMoreAuthMethodsAvailable) {
				string message = MessageFormat.Format(SshdText.Get().loginDenied, host, Integer.ToString(port));
				throw new TransportException(target, WithAuthLog(message, authLog), e);
			}
			else if (e is SshException && e.GetCause() is AuthenticationCanceledException) {
				string message = e.GetCause().Message;
				throw new TransportException(target, WithAuthLog(message, authLog), e.GetCause());
			}
			throw e;
		}
		finally {
			if (authLog != null) {
				authLog.Clear();
			}
		}
	}

	private string WithAuthLog(string message, AuthenticationLogger authLog) {
		if (authLog != null) {
			string log = Strings.Join(JavaSystem.LineSeparator(), authLog.Log);
			if (!log.IsEmpty()) {
				return message + JavaSystem.LineSeparator() + log;
			}
		}
		return message;
	}

	private ClientSession Connect(HostConfigEntry config, AttributeRepository context, Duration timeout) {
		ConnectFuture connected = client.Connect(config, context, null);
		long timeoutMillis = timeout.ToMillis();
		if (timeoutMillis <= 0) {
			connected = connected.Verify();
		}
		else {
			connected = connected.Verify(timeoutMillis);
		}
		return connected.Session;
	}

	private void Close(Closeable toClose, System.Exception error) {
		if (toClose != null) {
			try {
				toClose.Close();
			}
			catch (System.IO.IOException e) {
				error.AddSuppressed(e);
			}
		}
	}

	private HostConfigEntry GetHostConfig(string username, string host, int port) {
		HostConfigEntry entry = client.HostConfigEntryResolver.ResolveEffectiveHost(host, port, null, username, null, null);
		if (entry == null) {
			if (SshdSocketAddress.IsIPv6Address(host)) {
				return new HostConfigEntry("", host, port, username);
				//$NON-NLS-1$
			}
			return new HostConfigEntry(host, host, port, username);
		}
		return entry;
	}

	private List<URIish> DetermineHops(List<URIish> currentHops, HostConfigEntry hostConfig, string host) {
		if (currentHops.IsEmpty()) {
			string jumpHosts = hostConfig.GetProperty(SshConstants.ProxyJump);
			if (!StringUtils.IsEmptyOrNull(jumpHosts) && !SshConstants.None.Equals(jumpHosts)) {
				try {
					return ParseProxyJump(jumpHosts);
				}
				catch (URISyntaxException e) {
					throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().configInvalidProxyJump, host, jumpHosts), e);
				}
			}
		}
		return currentHops;
	}

	private List<URIish> ParseProxyJump(string proxyJump) {
		string[] hops = proxyJump.SplitRegex(",");
		//$NON-NLS-1$
		List<URIish> result = new ArrayList<URIish>();
		foreach (string hop_each in hops) {
			string hop = hop_each;
			// There shouldn't be any whitespace, but let's be lenient
			hop = hop.TrimAscii();
			if (ShortSshFormat.Matcher(Strings.Chars(hop)).Matches()) {
				// URIish doesn't understand the short SSH format
				// user@host:port, only user@host:path
				hop = SshConstants.SshScheme + "://" + hop;
				//$NON-NLS-1$
			}
			URIish to = new URIish(hop);
			if (!SshConstants.SshScheme.EqualsIgnoreCase(to.Scheme)) {
				throw new URISyntaxException(hop, SshdText.Get().configProxyJumpNotSsh);
			}
			else if (!StringUtils.IsEmptyOrNull(to.Path)) {
				throw new URISyntaxException(hop, SshdText.Get().configProxyJumpWithPath);
			}
			result.Add(to);
		}
		return result;
	}

	/// <summary>
	/// Adds a <see cref="SessionCloseListener"/> to this session. Has no effect if the
	/// given <c>listener</c> is already registered with this session.
	/// </summary>
	/// <param name="listener">to add</param>
	public virtual void AddCloseListener(SessionCloseListener listener) {
		listeners.AddIfAbsent(listener);
	}

	/// <summary>
	/// Removes the given <c>listener</c>; has no effect if the listener is not
	/// currently registered with this session.
	/// </summary>
	/// <param name="listener">to remove</param>
	public virtual void RemoveCloseListener(SessionCloseListener listener) {
		listeners.Remove(listener);
	}

	private void NotifyCloseListeners() {
		foreach (SessionCloseListener l in listeners) {
			try {
				l.SessionClosed(this);
			}
			catch (System.Exception e) when (Sharpen.Throwables.IsRuntime(e)) {
				Log.Warn(SshdText.Get().closeListenerFailed, e);
			}
		}
	}

	public virtual Process Exec(string commandName, int timeout) {
		return Exec(commandName, Collections.EmptyMap<string, string>(), timeout);
	}

	public virtual Process Exec(string commandName, Map<string, string> environment, int timeout) {
		Map<string, object> variables = new HashMap<string, object>();
		foreach (Map.Entry<string, string> variable in environment.EntrySet()) {
			variables.Put(variable.GetKey(), variable.GetValue());
		}
		ChannelExec exec = session.CreateExecChannel(commandName, null, variables);
		if (timeout <= 0) {
			try {
				exec.Open().Verify();
			}
			catch (System.IO.IOException e) {
				exec.Close(true);
				throw e;
			}
			catch (System.Exception e) when (Sharpen.Throwables.IsRuntime(e)) {
				exec.Close(true);
				throw e;
			}
		}
		else {
			try {
				exec.Open().Verify(TimeUnit.SECONDS.ToMillis(timeout));
			}
			catch (System.IO.IOException e) {
				exec.Close(true);
				throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().sshCommandTimeout, commandName, Integer.ValueOf(timeout)), e);
			}
			catch (System.Exception e) when (Sharpen.Throwables.IsRuntime(e)) {
				exec.Close(true);
				throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().sshCommandTimeout, commandName, Integer.ValueOf(timeout)), e);
			}
		}
		return new SshdSession.SshdExecProcess(exec, commandName);
	}

	/// <summary>
	/// Obtain an <see cref="global::NGit.Transport.FtpChannel"/> to perform SFTP operations in this
	/// <see cref="SshdSession"/>.
	/// </summary>
	public virtual global::NGit.Transport.FtpChannel FtpChannel => new SshdSession.SshdFtpChannel(this);

	public virtual void Disconnect() {
		Disconnect(null);
	}

	private void Disconnect(System.Exception reason) {
		try {
			if (session != null) {
				session.Close();
				session = null;
			}
		}
		catch (System.IO.IOException e) {
			if (reason != null) {
				reason.AddSuppressed(e);
			}
			else {
				Log.Error(SshdText.Get().sessionCloseFailed, e);
			}
		}
		finally {
			client.Stop();
			client = null;
		}
	}

	internal class SshdExecProcess : Process {
		internal readonly ChannelExec channel;

		internal readonly string commandName;

		public SshdExecProcess(ChannelExec channel, string commandName) {
			this.channel = channel;
			this.commandName = commandName;
		}

		public override OutputStream GetOutputStream() {
			return channel.InvertedIn;
		}

		public override InputStream GetInputStream() {
			return channel.InvertedOut;
		}

		public override InputStream GetErrorStream() {
			return channel.InvertedErr;
		}

		public override int WaitFor() {
			if (WaitFor(-1L, TimeUnit.MILLISECONDS)) {
				return ExitValue();
			}
			return -1;
		}

		public override bool WaitFor(long timeout, TimeUnit unit) {
			long millis = timeout >= 0 ? unit.ToMillis(timeout) : -1L;
			return channel.WaitFor(EnumSet.Of<ClientChannelEvent>(ClientChannelEvent.Closed), millis).Contains(ClientChannelEvent.Closed);
		}

		public override int ExitValue() {
			int? exitCode = channel.ExitStatus;
			if (exitCode == null) {
				throw new IllegalThreadStateException(MessageFormat.Format(SshdText.Get().sshProcessStillRunning, commandName));
			}
			return exitCode.IntValue();
		}

		public override void Destroy() {
			if (((global::SshdSharp.Common.Closeable)channel).IsOpen()) {
				channel.Close(false);
			}
		}
	}

	internal class SshdFtpChannel : global::NGit.Transport.FtpChannel {
		internal SftpClient ftp;

		/// <summary>Current working directory.</summary>
		internal string cwd = "";

		//$NON-NLS-1$
		public virtual void Connect(int timeout, TimeUnit unit) {
			if (timeout > 0) {
				// If timeout <= 0 rely on the session's default setting (15s)
				SftpModuleProperties.SftpChannelOpenTimeout.Set(outer_.session, Duration.OfMillis(unit.ToMillis(timeout)));
			}
			ftp = SftpClientFactory.Instance().CreateSftpClient(outer_.session);
			try {
				Cd(cwd);
			}
			catch (System.IO.IOException e) {
				ftp.Close();
			}
		}

		public virtual void Disconnect() {
			try {
				ftp.Close();
			}
			catch (System.IO.IOException e) {
				Log.Error(SshdText.Get().ftpCloseFailed, e);
			}
		}

		public virtual bool IsConnected => outer_.session.IsAuthenticated && ftp.IsOpen();

		internal string Absolute(string path) {
			if (path.IsEmpty()) {
				return cwd;
			}
			// Note: there is no path injection vulnerability here. If
			// path has too many ".." components, we rely on the server
			// catching it and returning an error.
			if (path[0] != '/') {
				if (cwd[cwd.Length - 1] == '/') {
					return cwd + path;
				}
				return cwd + '/' + path;
			}
			return path;
		}

		internal T Map<T>(global::SshdSharp.Common.Util.Io.Functors.IOFunction<object, T> op) {
			try {
				return op.Apply(null);
			}
			catch (System.IO.IOException e) {
				if (e is SftpException) {
					throw new global::NGit.Transport.FtpChannel.FtpException(e.Message, ((SftpException)e).Status, e);
				}
				throw e;
			}
		}

		public virtual void Cd(string path) {
			cwd = Map<string>(new global::SshdSharp.Common.Util.Io.Functors.IOFunctionLambda<object, string>((_) => ftp.CanonicalPath(Absolute(path))));
			if (cwd.IsEmpty()) {
				cwd += '/';
			}
		}

		public virtual string Pwd() {
			return cwd;
		}

		internal sealed class DirEntry_1 : global::NGit.Transport.FtpChannel.DirEntry {
			internal DirEntry_1(SshdSession.SshdFtpChannel outer_, SftpClient.DirEntry val_remote) {
				this.outer_ = outer_;
				this.val_remote = val_remote;
			}

			public string Filename => val_remote.Filename;

			public long ModifiedTime => val_remote.Attributes.GetModifyTime().ToMillis();

			public bool IsDirectory => val_remote.Attributes.IsDirectory;

			internal readonly SftpClient.DirEntry val_remote;

			internal readonly SshdSession.SshdFtpChannel outer_;
		}

		public virtual Collection<global::NGit.Transport.FtpChannel.DirEntry> Ls(string path) {
			return Map<List<global::NGit.Transport.FtpChannel.DirEntry>>(new global::SshdSharp.Common.Util.Io.Functors.IOFunctionLambda<object, List<global::NGit.Transport.FtpChannel.DirEntry>>((_) => {
				List<global::NGit.Transport.FtpChannel.DirEntry> result = new ArrayList<global::NGit.Transport.FtpChannel.DirEntry>();
				foreach (SftpClient.DirEntry remote in ftp.ReadDir(Absolute(path))) {
					result.Add(new DirEntry_1(this, remote));
				}
				return result;
			}));
		}

		public virtual void Rmdir(string path) {
			Map<object>(new global::SshdSharp.Common.Util.Io.Functors.IOFunctionLambda<object, object>((_) => {
				ftp.Rmdir(Absolute(path));
				return null;
			}));
		}

		public virtual void Mkdir(string path) {
			Map<object>(new global::SshdSharp.Common.Util.Io.Functors.IOFunctionLambda<object, object>((_) => {
				ftp.Mkdir(Absolute(path));
				return null;
			}));
		}

		public virtual InputStream Get(string path) {
			return Map<InputStream>(new global::SshdSharp.Common.Util.Io.Functors.IOFunctionLambda<object, InputStream>((_) => ftp.Read(Absolute(path))));
		}

		public virtual OutputStream Put(string path) {
			return Map<OutputStream>(new global::SshdSharp.Common.Util.Io.Functors.IOFunctionLambda<object, OutputStream>((_) => ftp.Write(Absolute(path))));
		}

		public virtual void Rm(string path) {
			Map<object>(new global::SshdSharp.Common.Util.Io.Functors.IOFunctionLambda<object, object>((_) => {
				ftp.Remove(Absolute(path));
				return null;
			}));
		}

		public virtual void Rename(string from, string to) {
			Map<object>(new global::SshdSharp.Common.Util.Io.Functors.IOFunctionLambda<object, object>((_) => {
				string src = Absolute(from);
				string dest = Absolute(to);
				try {
					ftp.Rename(src, dest, SftpClient.CopyMode.Atomic, SftpClient.CopyMode.Overwrite);
				}
				catch (System.NotSupportedException e) {
					// Older server cannot do POSIX rename...
					if (!src.Equals(dest)) {
						((global::NGit.Transport.FtpChannel)this).Delete(dest);
						ftp.Rename(src, dest);
					}
				}
				return null;
			}));
		}

		public SshdFtpChannel(SshdSession outer_) {
			this.outer_ = outer_;
		}

		internal readonly SshdSession outer_;
	}
}
