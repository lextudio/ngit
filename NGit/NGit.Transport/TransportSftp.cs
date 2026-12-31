/*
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
using Constants = NGit.Constants;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using Repository = NGit.Repository;
using SymbolicRef = NGit.SymbolicRef;
using TransportException = NGit.Errors.TransportException;

/// <summary>Transport over the non-Git aware SFTP (SSH based FTP) protocol.</summary>
/// <seealso cref="WalkFetchConnection"/>
/// <remarks>
/// <para>
/// The SFTP transport does not require any specialized Git support on the remote
/// (server side) repository. Object files are retrieved directly through secure
/// shell's FTP protocol, making it possible to copy objects from a remote
/// repository that is available over SSH, but whose remote host does not have
/// Git installed.
/// </para><para>
/// Unlike the HTTP variant (see
/// <see cref="TransportHttp"/>) we rely upon being able to
/// list files in directories, as the SFTP protocol supports this function. By
/// listing files through SFTP we can avoid needing to have current
/// <c>objects/info/packs</c> or <c>info/refs</c> files on the remote
/// repository and access the data directly, much as Git itself would.
/// </para><para>
/// Concurrent pushing over this transport is not supported. Multiple concurrent
/// push operations may cause confusion in the repository state.</para>
/// </remarks>
public class TransportSftp : SshTransport, IWalkTransport {
	internal sealed class TransportProtocol_1 : TransportProtocol {
		internal TransportProtocol_1() {
		}

		public override string Name => JGitText.Get().transportProtoSFTP;

		public override Set<string> Schemes {
			get {
				return Collections.Singleton<string>("sftp");
				//$NON-NLS-1$
			}
		}

		public override Set<TransportProtocol.URIishField> RequiredFields => Collections.UnmodifiableSet<TransportProtocol.URIishField>(EnumSet.Of<TransportProtocol.URIishField>(TransportProtocol.URIishField.Host, TransportProtocol.URIishField.Path));

		public override Set<TransportProtocol.URIishField> OptionalFields => Collections.UnmodifiableSet<TransportProtocol.URIishField>(EnumSet.Of<TransportProtocol.URIishField>(TransportProtocol.URIishField.User, TransportProtocol.URIishField.Pass, TransportProtocol.URIishField.Port));

		public override int DefaultPort => 22;

		public override Transport Open(URIish uri, Repository local, string remoteName) {
			return new TransportSftp(local, uri);
		}
	}

	[Sharpen.JavaName("PROTO_SFTP")] internal static readonly TransportProtocol ProtoSftp = new TransportProtocol_1();

	internal TransportSftp(Repository local, URIish uri) : base(local, uri) {
	}

	public override IFetchConnection OpenFetch() {
		TransportSftp.SftpObjectDB c = new TransportSftp.SftpObjectDB(this, uri.Path);
		WalkFetchConnection r = new WalkFetchConnection(this, c);
		r.Available(c.ReadAdvertisedRefs());
		return r;
	}

	public override IPushConnection OpenPush() {
		TransportSftp.SftpObjectDB c = new TransportSftp.SftpObjectDB(this, uri.Path);
		WalkPushConnection r = new WalkPushConnection(this, c);
		r.Available(c.ReadAdvertisedRefs());
		return r;
	}

	internal virtual IFtpChannel NewSftp() {
		IFtpChannel channel = Session.FtpChannel;
		channel.Connect(Timeout, TimeUnit.SECONDS);
		return channel;
	}

	internal class SftpObjectDB : WalkRemoteObjectDatabase {
		internal readonly string objectsPath;

		internal IFtpChannel ftp;

		internal SftpObjectDB(TransportSftp outer_, string path) {
			this.outer_ = outer_;
			if (path.StartsWithOrdinal("/~")) {
				path = path.Substring(1);
			}
			if (path.StartsWithOrdinal("~/")) {
				path = path.Substring(2);
			}
			try {
				ftp = outer_.NewSftp();
				ftp.Cd(path);
				ftp.Cd(Constants.Objects);
				objectsPath = ftp.Pwd();
			}
			catch (IFtpChannel.FtpException f) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().cannotEnterObjectsPath, path, f.Message), f);
			}
			catch (System.IO.IOException ioe) {
				Close();
				throw new TransportException(outer_.uri, ioe.Message, ioe);
			}
		}

		internal SftpObjectDB(TransportSftp outer_, TransportSftp.SftpObjectDB parent, string p) {
			this.outer_ = outer_;
			try {
				ftp = outer_.NewSftp();
				ftp.Cd(parent.objectsPath);
				ftp.Cd(p);
				objectsPath = ftp.Pwd();
			}
			catch (IFtpChannel.FtpException f) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().cannotEnterPathFromParent, p, parent.objectsPath, f.Message), f);
			}
			catch (System.IO.IOException ioe) {
				Close();
				throw new TransportException(outer_.uri, ioe.Message, ioe);
			}
		}

		internal override URIish URI => outer_.uri.SetPath(objectsPath);

		internal override Collection<WalkRemoteObjectDatabase> GetAlternates() {
			try {
				return ReadAlternates(Constants.InfoAlternates);
			}
			catch (System.IO.FileNotFoundException err) {
				return null;
			}
		}

		internal override WalkRemoteObjectDatabase OpenAlternate(string location) {
			return new TransportSftp.SftpObjectDB(this.outer_, this, location);
		}

		internal override Collection<string> GetPackNames() {
			List<string> packs = new ArrayList<string>();
			try {
				Collection<IFtpChannel.IDirEntry> list = ftp.Ls("pack");
				//$NON-NLS-1$
				Set<string> files = list.Stream().Map<string>(new FunctionLambda<IFtpChannel.IDirEntry, string>((a0_) => a0_.Filename)).Collect<Set<string>, object>(Collectors.ToSet<string>());
				HashMap<string, long?> mtimes = new HashMap<string, long?>();
				foreach (IFtpChannel.IDirEntry ent in list) {
					string n = ent.Filename;
					if (!n.StartsWithOrdinal("pack-") || !n.EndsWithOrdinal(".pack")) {
						//$NON-NLS-1$ //$NON-NLS-2$
						continue;
					}
					string @in = n.SubstringTo(0, n.Length - 5) + ".idx";
					//$NON-NLS-1$
					if (!files.Contains(@in)) {
						continue;
					}
					mtimes.Put(n, Long.ValueOf(ent.ModifiedTime));
					packs.Add(n);
				}
				Collections.Sort<string>(packs, new ComparatorLambda<string>((o1, o2) => mtimes.Get(o2).CompareTo(mtimes.Get(o1))));
			}
			catch (IFtpChannel.FtpException f) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().cannotListPackPath, objectsPath, f.Message), f);
			}
			return packs;
		}

		internal override WalkRemoteObjectDatabase.FileStream Open(string path) {
			try {
				return new WalkRemoteObjectDatabase.FileStream(ftp.Get(path));
			}
			catch (IFtpChannel.FtpException f) {
				if (f.Status == IFtpChannel.FtpException.NoSuchFile) {
					throw new System.IO.FileNotFoundException(path);
				}
				throw new TransportException(MessageFormat.Format(JGitText.Get().cannotGetObjectsPath, objectsPath, path, f.Message), f);
			}
		}

		internal override void DeleteFile(string path) {
			try {
				ftp.Delete(path);
			}
			catch (IFtpChannel.FtpException f) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().cannotDeleteObjectsPath, objectsPath, path, f.Message), f);
			}
			// Prune any now empty directories.
			//
			string dir = path;
			int s = dir.LastIndexOfOrdinal('/');
			while (s > 0) {
				try {
					dir = dir.SubstringTo(0, s);
					ftp.Rmdir(dir);
					s = dir.LastIndexOfOrdinal('/');
				}
				catch (System.IO.IOException je) {
					// If we cannot delete it, leave it alone. It may have
					// entries still in it, or maybe we lack write access on
					// the parent. Either way it isn't a fatal error.
					//
					break;
				}
			}
		}

		internal override OutputStream WriteFile(string path, IProgressMonitor monitor, string monitorTask) {
			System.Exception err = null;
			try {
				return ftp.Put(path);
			}
			catch (System.IO.FileNotFoundException e) {
				Mkdir_p(path);
			}
			catch (IFtpChannel.FtpException je) {
				if (je.Status == IFtpChannel.FtpException.NoSuchFile) {
					Mkdir_p(path);
				}
				else {
					err = je;
				}
			}
			if (err == null) {
				try {
					return ftp.Put(path);
				}
				catch (System.IO.IOException e) {
					err = e;
				}
			}
			throw new TransportException(MessageFormat.Format(JGitText.Get().cannotWriteObjectsPath, objectsPath, path, err.Message), err);
		}

		internal override void WriteFile(string path, byte[] data) {
			string @lock = path + Constants.LockSuffix;
			try {
				base.WriteFile(@lock, data);
				try {
					ftp.Rename(@lock, path);
				}
				catch (System.IO.IOException e) {
					throw new TransportException(MessageFormat.Format(JGitText.Get().cannotWriteObjectsPath, objectsPath, path, e.Message), e);
				}
			}
			catch (System.IO.IOException err) {
				try {
					ftp.Rm(@lock);
				}
				catch (System.IO.IOException e) {
					// Ignore deletion failure, we are already
					// failing anyway.
				}
				throw err;
			}
		}

		internal void Mkdir_p(string path) {
			int s = path.LastIndexOfOrdinal('/');
			if (s <= 0) {
				return;
			}
			path = path.SubstringTo(0, s);
			System.Exception err = null;
			try {
				ftp.Mkdir(path);
				return;
			}
			catch (System.IO.FileNotFoundException f) {
				Mkdir_p(path);
			}
			catch (IFtpChannel.FtpException je) {
				if (je.Status == IFtpChannel.FtpException.NoSuchFile) {
					Mkdir_p(path);
				}
				else {
					err = je;
				}
			}
			if (err == null) {
				try {
					ftp.Mkdir(path);
					return;
				}
				catch (System.IO.IOException e) {
					err = e;
				}
			}
			throw new TransportException(MessageFormat.Format(JGitText.Get().cannotMkdirObjectPath, objectsPath, path, err.Message), err);
		}

		internal virtual Map<string, IRef> ReadAdvertisedRefs() {
			TreeMap<string, IRef> avail = new TreeMap<string, IRef>();
			ReadPackedRefs(avail);
			ReadRef(avail, WalkRemoteObjectDatabase.RootDir + Constants.Head, Constants.Head);
			ReadLooseRefs(avail, WalkRemoteObjectDatabase.RootDir + "refs", "refs/");
			//$NON-NLS-1$ //$NON-NLS-2$
			return avail;
		}

		internal void ReadLooseRefs(TreeMap<string, IRef> avail, string dir, string prefix) {
			Collection<IFtpChannel.IDirEntry> list;
			try {
				list = ftp.Ls(dir);
			}
			catch (System.IO.IOException e) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().cannotListObjectsPath, objectsPath, dir, e.Message), e);
			}
			foreach (IFtpChannel.IDirEntry ent in list) {
				string n = ent.Filename;
				if (".".Equals(n) || "..".Equals(n)) {
					continue;
				}
				string nPath = dir + "/" + n;
				//$NON-NLS-1$
				if (ent.IsDirectory) {
					ReadLooseRefs(avail, nPath, prefix + n + "/");
					//$NON-NLS-1$
				}
				else {
					ReadRef(avail, nPath, prefix + n);
				}
			}
		}

		internal IRef ReadRef(TreeMap<string, IRef> avail, string path, string name) {
			string line;
			try {
				using (BufferedReader br = OpenReader(path))
				{
					line = br.ReadLine();
				}
			}
			catch (System.IO.FileNotFoundException noRef) {
				return null;
			}
			catch (System.IO.IOException err) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().cannotReadObjectsPath, objectsPath, path, err.Message), err);
			}
			if (line == null) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().emptyRef, name));
			}
			if (line.StartsWithOrdinal("ref: ")) {
				//$NON-NLS-1$
				string target = line.Substring("ref: ".Length);
				//$NON-NLS-1$
				IRef r = avail.Get(target);
				if (r == null) {
					r = ReadRef(avail, WalkRemoteObjectDatabase.RootDir + target, target);
				}
				if (r == null) {
					r = new ObjectIdRef.Unpeeled(IRef.Storage.New, target, null);
				}
				r = new SymbolicRef(name, r);
				avail.Put(r.Name, r);
				return r;
			}
			if (ObjectId.IsId(line)) {
				IRef r = new ObjectIdRef.Unpeeled(Loose(avail.Get(name)), name, ObjectId.FromString(line));
				avail.Put(r.Name, r);
				return r;
			}
			throw new TransportException(MessageFormat.Format(JGitText.Get().badRef, name, line));
		}

		internal IRef.Storage Loose(IRef r) {
			if (r != null && r.GetStorage() == IRef.Storage.Packed) {
				return IRef.Storage.LoosePacked;
			}
			return IRef.Storage.Loose;
		}

		internal override void Close() {
			if (ftp != null) {
				try {
					if (ftp.IsConnected) {
						ftp.Disconnect();
					}
				}
				finally {
					ftp = null;
				}
			}
		}

		internal readonly TransportSftp outer_;
	}
}
