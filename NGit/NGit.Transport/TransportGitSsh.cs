/*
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
using Constants = NGit.Constants;
using FS = NGit.Util.FS;
using JGitText = NGit.Internal.JGitText;
using MessageWriter = NGit.Util.Io.MessageWriter;
using NoRemoteRepositoryException = NGit.Errors.NoRemoteRepositoryException;
using QuotedString = NGit.Util.QuotedString;
using Repository = NGit.Repository;
using StreamCopyThread = NGit.Util.Io.StreamCopyThread;
using SystemReader = NGit.Util.SystemReader;
using TransportException = NGit.Errors.TransportException;

/*
 * Transport through an SSH tunnel.
 * <p>
 * The SSH transport requires the remote side to have Git installed, as the
 * transport logs into the remote system and executes a Git helper program on
 * the remote side to read (or write) the remote repository's files.
 * <p>
 * This transport does not support direct SCP style of copying files, as it
 * assumes there are Git specific smarts on the remote side to perform object
 * enumeration, save file modification and hook execution.
 */
public class TransportGitSsh : SshTransport, PackTransport {
	private const string EXT = "ext";

	internal sealed class TransportProtocol_1 : TransportProtocol {
		internal TransportProtocol_1() {
			Init_();
		}

		internal readonly string[] schemeNames = new string[] { "ssh", "ssh+git", "git+ssh" };

		//$NON-NLS-1$ //$NON-NLS-2$ //$NON-NLS-3$
		internal Set<string> schemeSet;

		public override string GetName() {
			return JGitText.Get().transportProtoSSH;
		}

		public override Set<string> GetSchemes() {
			return schemeSet;
		}

		public override Set<TransportProtocol.URIishField> GetRequiredFields() {
			return Collections.UnmodifiableSet<TransportProtocol.URIishField>(EnumSet.Of<TransportProtocol.URIishField>(TransportProtocol.URIishField.HOST, TransportProtocol.URIishField.PATH));
		}

		public override Set<TransportProtocol.URIishField> GetOptionalFields() {
			return Collections.UnmodifiableSet<TransportProtocol.URIishField>(EnumSet.Of<TransportProtocol.URIishField>(TransportProtocol.URIishField.USER, TransportProtocol.URIishField.PASS, TransportProtocol.URIishField.PORT));
		}

		public override int GetDefaultPort() {
			return 22;
		}

		public override bool CanHandle(URIish uri, Repository local, string remoteName) {
			if (uri.GetScheme() == null) {
				// scp-style URI "host:path" does not have scheme.
				return uri.GetHost() != null && uri.GetPath() != null && uri.GetHost().Length != 0 && uri.GetPath().Length != 0;
			}
			return base.CanHandle(uri, local, remoteName);
		}

		public override Transport Open(URIish uri, Repository local, string remoteName) {
			return new TransportGitSsh(local, uri);
		}

		public override Transport Open(URIish uri) {
			return new TransportGitSsh(uri);
		}

		private void Init_() {
			schemeSet = Collections.UnmodifiableSet<string>(new LinkedHashSet<string>(Arrays.AsList<string>(schemeNames)));
		}
	}

	//$NON-NLS-1$
	internal static readonly TransportProtocol PROTO_SSH = new TransportProtocol_1();

	internal TransportGitSsh(Repository local, URIish uri) : base(local, uri) {
		InitSshSessionFactory();
	}

	internal TransportGitSsh(URIish uri) : base(uri) {
		InitSshSessionFactory();
	}

	internal sealed class SshSessionFactory_2 : SshSessionFactory {
		internal SshSessionFactory_2(TransportGitSsh outer_) {
			this.outer_ = outer_;
		}

		public override RemoteSession GetSession(URIish uri2, CredentialsProvider credentialsProvider, FS fs, int tms) {
			return new TransportGitSsh.ExtSession(this.outer_);
		}

		public override string GetType() {
			return EXT;
		}

		internal readonly TransportGitSsh outer_;
	}

	private void InitSshSessionFactory() {
		if (UseExtSession()) {
			SetSshSessionFactory(new SshSessionFactory_2(this));
		}
	}

	public override FetchConnection OpenFetch() {
		return new TransportGitSsh.SshFetchConnection(this);
	}

	public override FetchConnection OpenFetch(Collection<RefSpec> refSpecs, params string[] additionalPatterns) {
		return new TransportGitSsh.SshFetchConnection(this, refSpecs, additionalPatterns);
	}

	public override PushConnection OpenPush() {
		return new TransportGitSsh.SshPushConnection(this);
	}

	internal virtual string CommandFor(string exe) {
		string path = uri.GetPath();
		if (uri.GetScheme() != null && uri.GetPath().StartsWithOrdinal("/~")) {
			path = uri.GetPath().Substring(1);
		}
		StringBuilder cmd = new StringBuilder();
		cmd.Append(exe);
		cmd.Append(' ');
		cmd.Append(QuotedString.BOURNE.Quote(path));
		return cmd.ToString();
	}

	internal virtual void CheckExecFailure(int status, string exe, string why) {
		if (status == 127) {
			System.IO.IOException cause = null;
			if (why != null && why.Length > 0) {
				cause = new System.IO.IOException(why);
			}
			throw new TransportException(uri, MessageFormat.Format(JGitText.Get().cannotExecute, CommandFor(exe)), cause);
		}
	}

	internal virtual NoRemoteRepositoryException CleanNotFound(NoRemoteRepositoryException nf, string why) {
		if (why == null || why.Length == 0) {
			return nf;
		}
		string path = uri.GetPath();
		if (uri.GetScheme() != null && uri.GetPath().StartsWithOrdinal("/~")) {
			path = uri.GetPath().Substring(1);
		}
		StringBuilder pfx = new StringBuilder();
		pfx.Append("fatal: ");
		//$NON-NLS-1$
		pfx.Append(QuotedString.BOURNE.Quote(path));
		pfx.Append(": ");
		//$NON-NLS-1$
		if (why.StartsWithOrdinal(pfx.ToString())) {
			why = why.Substring(pfx.Length());
		}
		return new NoRemoteRepositoryException(uri, why);
	}

	private static bool UseExtSession() {
		return SystemReader.GetInstance().Getenv("GIT_SSH") != null;
		//$NON-NLS-1$
	}

	internal class ExtSession : RemoteSession2 {
		public virtual Process Exec(string command, int timeout) {
			return Exec(command, null, timeout);
		}

		public virtual Process Exec(string command, Map<string, string> environment, int timeout) {
			string ssh = SystemReader.GetInstance().Getenv("GIT_SSH");
			//$NON-NLS-1$
			bool putty = ssh.ToLowerCase(Locale.ROOT).Contains("plink");
			//$NON-NLS-1$
			List<string> args = new ArrayList<string>();
			args.Add(ssh);
			if (putty && !ssh.ToLowerCase(Locale.ROOT).Contains("tortoiseplink")) {
				//$NON-NLS-1$
				args.Add("-batch");
				//$NON-NLS-1$
			}
			if (0 < outer_.GetURI().GetPort()) {
				args.Add(putty ? "-P" : "-p");
				//$NON-NLS-1$ //$NON-NLS-2$
				args.Add(Strings.ValueOf(outer_.GetURI().GetPort()));
			}
			if (outer_.GetURI().GetUser() != null) {
				args.Add(outer_.GetURI().GetUser() + "@" + outer_.GetURI().GetHost());
				//$NON-NLS-1$
			}
			else {
				args.Add(outer_.GetURI().GetHost());
			}
			args.Add(command);
			ProcessBuilder pb = CreateProcess(args, environment);
			try {
				return pb.Start();
			}
			catch (System.IO.IOException err) {
				throw new TransportException(err.Message, err);
			}
		}

		internal ProcessBuilder CreateProcess(List<string> args, Map<string, string> environment) {
			ProcessBuilder pb = new ProcessBuilder();
			pb.Command(args);
			if (environment != null) {
				pb.Environment().PutAll(environment);
			}
			File directory = outer_.local != null ? outer_.local.GetDirectory() : null;
			if (directory != null) {
				pb.Environment().Put(Constants.GIT_DIR_KEY, directory.GetPath());
			}
			File commonDirectory = outer_.local != null ? outer_.local.GetCommonDirectory() : null;
			if (commonDirectory != null) {
				pb.Environment().Put(Constants.GIT_COMMON_DIR_KEY, commonDirectory.GetPath());
			}
			return pb;
		}

		public virtual void Disconnect() {
			// Nothing to do
		}

		public ExtSession(TransportGitSsh outer_) {
			this.outer_ = outer_;
		}

		internal readonly TransportGitSsh outer_;
	}

	internal class SshFetchConnection : BasePackFetchConnection {
		internal readonly Process process;

		internal StreamCopyThread errorThread;

		internal SshFetchConnection(TransportGitSsh outer_) : this(outer_, Collections.EmptyList<RefSpec>()) {
		}

		internal SshFetchConnection(TransportGitSsh outer_, Collection<RefSpec> refSpecs, params string[] additionalPatterns) : base(outer_) {
			this.outer_ = outer_;
			try {
				RemoteSession session = outer_.GetSession();
				TransferConfig.ProtocolVersion gitProtocol = outer_.protocol;
				if (gitProtocol == null) {
					gitProtocol = TransferConfig.ProtocolVersion.V2;
				}
				if (session is RemoteSession2 && TransferConfig.ProtocolVersion.V2.Equals(gitProtocol)) {
					process = ((RemoteSession2)session).Exec(outer_.CommandFor(outer_.GetOptionUploadPack()), Collections.SingletonMap<string, string>(GitProtocolConstants.PROTOCOL_ENVIRONMENT_VARIABLE, GitProtocolConstants.VERSION_2_REQUEST), outer_.GetTimeout());
				}
				else {
					process = session.Exec(outer_.CommandFor(outer_.GetOptionUploadPack()), outer_.GetTimeout());
				}
				MessageWriter msg = new MessageWriter();
				SetMessageWriter(msg);
				InputStream upErr = process.GetErrorStream();
				errorThread = new StreamCopyThread(upErr, msg.GetRawStream());
				errorThread.Start();
				Init(process.GetInputStream(), process.GetOutputStream());
			}
			catch (TransportException err) {
				Close();
				throw err;
			}
			catch (System.Exception err) {
				Close();
				throw new TransportException(uri, JGitText.Get().remoteHungUpUnexpectedly, err);
			}
			try {
				if (!ReadAdvertisedRefs()) {
					LsRefs(refSpecs, additionalPatterns);
				}
			}
			catch (NoRemoteRepositoryException notFound) {
				string msgs = GetMessages();
				outer_.CheckExecFailure(process.ExitValue(), outer_.GetOptionUploadPack(), msgs);
				throw outer_.CleanNotFound(notFound, msgs);
			}
		}

		public override void Close() {
			EndOut();
			if (process != null) {
				process.Destroy();
			}
			if (errorThread != null) {
				try {
					errorThread.Halt();
				}
				catch (System.Threading.ThreadInterruptedException e) {
					// Stop waiting and return anyway.
				}
				finally {
					errorThread = null;
				}
			}
			base.Close();
		}

		internal readonly TransportGitSsh outer_;
	}

	internal class SshPushConnection : BasePackPushConnection {
		internal readonly Process process;

		internal StreamCopyThread errorThread;

		internal SshPushConnection(TransportGitSsh outer_) : base(outer_) {
			this.outer_ = outer_;
			try {
				process = outer_.GetSession().Exec(outer_.CommandFor(outer_.GetOptionReceivePack()), outer_.GetTimeout());
				MessageWriter msg = new MessageWriter();
				SetMessageWriter(msg);
				InputStream rpErr = process.GetErrorStream();
				errorThread = new StreamCopyThread(rpErr, msg.GetRawStream());
				errorThread.Start();
				Init(process.GetInputStream(), process.GetOutputStream());
			}
			catch (TransportException err) {
				try {
					Close();
				}
				catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
					// ignore
				}
				throw err;
			}
			catch (System.Exception err) {
				try {
					Close();
				}
				catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
					// ignore
				}
				throw new TransportException(uri, JGitText.Get().remoteHungUpUnexpectedly, err);
			}
			try {
				ReadAdvertisedRefs();
			}
			catch (NoRemoteRepositoryException notFound) {
				string msgs = GetMessages();
				outer_.CheckExecFailure(process.ExitValue(), outer_.GetOptionReceivePack(), msgs);
				throw outer_.CleanNotFound(notFound, msgs);
			}
		}

		public override void Close() {
			EndOut();
			if (process != null) {
				process.Destroy();
			}
			if (errorThread != null) {
				try {
					errorThread.Halt();
				}
				catch (System.Threading.ThreadInterruptedException e) {
					// Stop waiting and return anyway.
				}
				finally {
					errorThread = null;
				}
			}
			base.Close();
		}

		internal readonly TransportGitSsh outer_;
	}
}
