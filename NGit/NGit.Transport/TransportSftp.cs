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
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using Repository = NGit.Repository;
using SymbolicRef = NGit.SymbolicRef;
using TransportException = NGit.Errors.TransportException;

/*
 * Transport over the non-Git aware SFTP (SSH based FTP) protocol.
 * <p>
 * The SFTP transport does not require any specialized Git support on the remote
 * (server side) repository. Object files are retrieved directly through secure
 * shell's FTP protocol, making it possible to copy objects from a remote
 * repository that is available over SSH, but whose remote host does not have
 * Git installed.
 * <p>
 * Unlike the HTTP variant (see
 * {@link org.eclipse.jgit.transport.TransportHttp}) we rely upon being able to
 * list files in directories, as the SFTP protocol supports this function. By
 * listing files through SFTP we can avoid needing to have current
 * <code>objects/info/packs</code> or <code>info/refs</code> files on the remote
 * repository and access the data directly, much as Git itself would.
 * <p>
 * Concurrent pushing over this transport is not supported. Multiple concurrent
 * push operations may cause confusion in the repository state.
 *
 * @see WalkFetchConnection
 */
public class TransportSftp : SshTransport, WalkTransport {
	internal sealed class TransportProtocol_1 : TransportProtocol {
		internal TransportProtocol_1() {
		}

		public override string GetName() {
			return JGitText.Get().transportProtoSFTP;
		}

		public override Set<string> GetSchemes() {
			return Collections.Singleton<string>("sftp");
			//$NON-NLS-1$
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

		public override Transport Open(URIish uri, Repository local, string remoteName) {
			return new TransportSftp(local, uri);
		}
	}

	internal static readonly TransportProtocol PROTO_SFTP = new TransportProtocol_1();

	internal TransportSftp(Repository local, URIish uri) : base(local, uri) {
	}

	public override FetchConnection OpenFetch() {
		TransportSftp.SftpObjectDB c = new TransportSftp.SftpObjectDB(this, uri.GetPath());
		WalkFetchConnection r = new WalkFetchConnection(this, c);
		r.Available(c.ReadAdvertisedRefs());
		return r;
	}

	public override PushConnection OpenPush() {
		TransportSftp.SftpObjectDB c = new TransportSftp.SftpObjectDB(this, uri.GetPath());
		WalkPushConnection r = new WalkPushConnection(this, c);
		r.Available(c.ReadAdvertisedRefs());
		return r;
	}

	internal virtual FtpChannel NewSftp() {
		FtpChannel channel = GetSession().GetFtpChannel();
		channel.Connect(GetTimeout(), TimeUnit.SECONDS);
		return channel;
	}

	internal class SftpObjectDB : WalkRemoteObjectDatabase {
		internal readonly string objectsPath;

		internal FtpChannel ftp;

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
				ftp.Cd(Constants.OBJECTS);
				objectsPath = ftp.Pwd();
			}
			catch (FtpChannel.FtpException f) {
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
			catch (FtpChannel.FtpException f) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().cannotEnterPathFromParent, p, parent.objectsPath, f.Message), f);
			}
			catch (System.IO.IOException ioe) {
				Close();
				throw new TransportException(outer_.uri, ioe.Message, ioe);
			}
		}

		internal override URIish GetURI() {
			return outer_.uri.SetPath(objectsPath);
		}

		internal override Collection<WalkRemoteObjectDatabase> GetAlternates() {
			try {
				return ReadAlternates(Constants.INFO_ALTERNATES);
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
				Collection<FtpChannel.DirEntry> list = ftp.Ls("pack");
				//$NON-NLS-1$
				Set<string> files = list.Stream().Map<string>(new FunctionLambda<FtpChannel.DirEntry, string>((a0_) => a0_.GetFilename())).Collect<Set<string>, object>(Collectors.ToSet<string>());
				HashMap<string, long?> mtimes = new HashMap<string, long?>();
				foreach (FtpChannel.DirEntry ent in list) {
					string n = ent.GetFilename();
					if (!n.StartsWithOrdinal("pack-") || !n.EndsWithOrdinal(".pack")) {
						//$NON-NLS-1$ //$NON-NLS-2$
						continue;
					}
					string @in = n.SubstringTo(0, n.Length - 5) + ".idx";
					//$NON-NLS-1$
					if (!files.Contains(@in)) {
						continue;
					}
					mtimes.Put(n, Long.ValueOf(ent.GetModifiedTime()));
					packs.Add(n);
				}
				Collections.Sort<string>(packs, new ComparatorLambda<string>((o1, o2) => mtimes.Get(o2).CompareTo(mtimes.Get(o1))));
			}
			catch (FtpChannel.FtpException f) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().cannotListPackPath, objectsPath, f.Message), f);
			}
			return packs;
		}

		internal override WalkRemoteObjectDatabase.FileStream Open(string path) {
			try {
				return new WalkRemoteObjectDatabase.FileStream(ftp.Get(path));
			}
			catch (FtpChannel.FtpException f) {
				if (f.GetStatus() == FtpChannel.FtpException.NO_SUCH_FILE) {
					throw new System.IO.FileNotFoundException(path);
				}
				throw new TransportException(MessageFormat.Format(JGitText.Get().cannotGetObjectsPath, objectsPath, path, f.Message), f);
			}
		}

		internal override void DeleteFile(string path) {
			try {
				ftp.Delete(path);
			}
			catch (FtpChannel.FtpException f) {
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

		internal override OutputStream WriteFile(string path, ProgressMonitor monitor, string monitorTask) {
			System.Exception err = null;
			try {
				return ftp.Put(path);
			}
			catch (System.IO.FileNotFoundException e) {
				Mkdir_p(path);
			}
			catch (FtpChannel.FtpException je) {
				if (je.GetStatus() == FtpChannel.FtpException.NO_SUCH_FILE) {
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
			string @lock = path + Constants.LOCK_SUFFIX;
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
			catch (FtpChannel.FtpException je) {
				if (je.GetStatus() == FtpChannel.FtpException.NO_SUCH_FILE) {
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

		internal virtual Map<string, Ref> ReadAdvertisedRefs() {
			TreeMap<string, Ref> avail = new TreeMap<string, Ref>();
			ReadPackedRefs(avail);
			ReadRef(avail, WalkRemoteObjectDatabase.ROOT_DIR + Constants.HEAD, Constants.HEAD);
			ReadLooseRefs(avail, WalkRemoteObjectDatabase.ROOT_DIR + "refs", "refs/");
			//$NON-NLS-1$ //$NON-NLS-2$
			return avail;
		}

		internal void ReadLooseRefs(TreeMap<string, Ref> avail, string dir, string prefix) {
			Collection<FtpChannel.DirEntry> list;
			try {
				list = ftp.Ls(dir);
			}
			catch (System.IO.IOException e) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().cannotListObjectsPath, objectsPath, dir, e.Message), e);
			}
			foreach (FtpChannel.DirEntry ent in list) {
				string n = ent.GetFilename();
				if (".".Equals(n) || "..".Equals(n)) {
					continue;
				}
				string nPath = dir + "/" + n;
				//$NON-NLS-1$
				if (ent.IsDirectory()) {
					ReadLooseRefs(avail, nPath, prefix + n + "/");
					//$NON-NLS-1$
				}
				else {
					ReadRef(avail, nPath, prefix + n);
				}
			}
		}

		internal Ref ReadRef(TreeMap<string, Ref> avail, string path, string name) {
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
				Ref r = avail.Get(target);
				if (r == null) {
					r = ReadRef(avail, WalkRemoteObjectDatabase.ROOT_DIR + target, target);
				}
				if (r == null) {
					r = new ObjectIdRef.Unpeeled(Ref.Storage.NEW, target, null);
				}
				r = new SymbolicRef(name, r);
				avail.Put(r.GetName(), r);
				return r;
			}
			if (ObjectId.IsId(line)) {
				Ref r = new ObjectIdRef.Unpeeled(Loose(avail.Get(name)), name, ObjectId.FromString(line));
				avail.Put(r.GetName(), r);
				return r;
			}
			throw new TransportException(MessageFormat.Format(JGitText.Get().badRef, name, line));
		}

		internal Ref.Storage Loose(Ref r) {
			if (r != null && r.GetStorage() == Ref.Storage.PACKED) {
				return Ref.Storage.LOOSE_PACKED;
			}
			return Ref.Storage.LOOSE;
		}

		internal override void Close() {
			if (ftp != null) {
				try {
					if (ftp.IsConnected()) {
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
