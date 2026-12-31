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
using AndTreeFilter = NGit.Treewalk.Filter.AndTreeFilter;
using BatchRefUpdate = NGit.BatchRefUpdate;
using CommitBuilder = NGit.CommitBuilder;
using Constants = NGit.Constants;
using DirCache = NGit.Dircache.DirCache;
using DirCacheEditor = NGit.Dircache.DirCacheEditor;
using DirCacheEntry = NGit.Dircache.DirCacheEntry;
using FileMode = NGit.FileMode;
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using PersonIdent = NGit.PersonIdent;
using RefUpdate = NGit.RefUpdate;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>Storage for recorded push certificates.</summary>
/// <remarks>
/// Push certificates are stored in a special ref <c>refs/meta/push-certs</c>.
/// The filenames in the tree are ref names followed by the special suffix
/// <c>@{cert}</c>, and the contents are the latest push cert affecting
/// that ref. The special suffix allows storing certificates for both refs/foo
/// and refs/foo/bar in case those both existed at some point.
/// </remarks>
public class PushCertificateStore : AutoCloseable {
	/// <summary>Ref name storing push certificates.</summary>
	[Sharpen.JavaName("REF_NAME")] internal const string RefName = "refs/meta/push-certs";

	//$NON-NLS-1$
	internal class PendingCert {
		internal PushCertificate cert;

		internal PersonIdent ident;

		internal Collection<ReceiveCommand> matching;

		internal PendingCert(PushCertificate cert, PersonIdent ident, Collection<ReceiveCommand> matching) {
			this.cert = cert;
			this.ident = ident;
			this.matching = matching;
		}
	}

	private readonly Repository db;

	private readonly List<PushCertificateStore.PendingCert> pending;

	internal ObjectReader reader;

	internal RevCommit commit;

	/// <summary>Create a new store backed by the given repository.</summary>
	/// <param name="db">the repository.</param>
	public PushCertificateStore(Repository db) {
		this.db = db;
		pending = new ArrayList<PushCertificateStore.PendingCert>();
	}

	/// <summary>Close resources opened by this store.</summary>
	/// <remarks>
	/// If <see cref="PushCertificateStore.Get"/> was called, closes the cached object reader
	/// created by that method. Does not close the underlying repository.
	/// </remarks>
	public virtual void Close() {
		if (reader != null) {
			reader.Close();
			reader = null;
			commit = null;
		}
	}

	/// <summary>Get latest push certificate associated with a ref.</summary>
	/// <param name="refName">the ref name to get the certificate for.</param>
	/// <returns>
	/// last certificate affecting the ref, or null if no cert was recorded
	///         for the last update to this ref.
	/// </returns>
	/// <exception cref="System.IO.IOException">if a problem occurred reading the repository.</exception>
	/// <remarks>
	/// Lazily opens <c>refs/meta/push-certs</c> and reads from the repository as
	/// necessary. The state is cached between calls to <c>get</c>; to reread the,
	/// call <c>close()</c> first.
	/// </remarks>
	public virtual PushCertificate Get(string refName) {
		if (reader == null) {
			Load();
		}
		using (TreeWalk tw = NewTreeWalk(refName))
		{
			return Read(tw);
		}
	}

	internal sealed class Iterator_1 : Iterator<PushCertificate> {
		internal Iterator_1(PushCertificateStore outer_, string val_refName) {
			this.outer_ = outer_;
			this.val_refName = val_refName;
			Init_();
		}

		internal string path;

		internal PushCertificate next;

		internal RevWalk rw;

		public bool HasNext() {
			try {
				if (next == null) {
					if (rw == null) {
						return false;
					}
					try {
						RevCommit c = rw.Next();
						if (c != null) {
							using (TreeWalk tw = TreeWalk.ForPath(rw.ObjectReader, path, c.Tree))
							{
								next = PushCertificateStore.Read(tw);
							}
						}
						else {
							next = null;
						}
					}
					catch (System.IO.IOException e) {
						throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
					}
				}
				return next != null;
			}
			finally {
				if (next == null && rw != null) {
					rw.Close();
					rw = null;
				}
			}
		}

		public PushCertificate Next() {
			if (!HasNext()) {
				throw new NoSuchElementException();
			}
			PushCertificate n = next;
			next = null;
			return n;
		}

		public void Remove() {
			throw new System.NotSupportedException();
		}

		private void Init_() {
			path = PushCertificateStore.PathName(val_refName);
			{
				try {
					if (outer_.reader == null) {
						outer_.Load();
					}
					if (outer_.commit != null) {
						rw = new RevWalk(outer_.reader);
						rw.TreeFilter = AndTreeFilter.Create(PathFilterGroup.Create(Collections.Singleton<PathFilter>(PathFilter.Create(path))), TreeFilter.AnyDiff);
						rw.SetRewriteParents(false);
						rw.MarkStart(rw.ParseCommit(outer_.commit));
					}
					else {
						rw = null;
					}
				}
				catch (System.IO.IOException e) {
					throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
				}
			}
		}

		internal readonly string val_refName;

		internal readonly PushCertificateStore outer_;
	}

	/// <summary>Iterate over all push certificates affecting a ref.</summary>
	/// <param name="refName">the ref name to get certificates for.</param>
	/// <returns>
	/// iterable over certificates; must be fully iterated in order to
	///         close resources.
	/// </returns>
	/// <remarks>
	/// <para>
	/// Only includes push certificates actually stored in the tree; see class
	/// Javadoc for conditions where this might not include all push certs ever
	/// seen for this ref.
	/// </para><para>
	/// The returned iterable may be iterated multiple times, and push certs will
	/// be re-read from the current state of the store on each call to <c>Iterable.iterator()</c>. However, method calls on the returned iterator may
	/// fail if <c>save</c> or <c>close</c> is called on the enclosing store
	/// during iteration.</para>
	/// </remarks>
	public virtual Iterable<PushCertificate> GetAll(string refName) {
		return new IterableLambda<PushCertificate>(() => new Iterator_1(this, refName));
	}

	internal virtual void Load() {
		Close();
		reader = db.NewObjectReader();
		IRef @ref = db.RefDatabase.ExactRef(RefName);
		if (@ref == null) {
			// No ref, same as empty.
			return;
		}
		using (RevWalk rw = new RevWalk(reader))
		{
			commit = rw.ParseCommit(@ref.ObjectId);
		}
	}

	internal static PushCertificate Read(TreeWalk tw) {
		if (tw == null || (tw.GetRawMode(0) & FileMode.TypeFile) != FileMode.TypeFile) {
			return null;
		}
		ObjectLoader loader = tw.ObjectReader.Open(tw.GetObjectId(0), Constants.ObjBlob);
		using (InputStream @in = loader.OpenStream())
		using (Reader r = new BufferedReader(new InputStreamReader(@in, StandardCharsets.UTF_8)))
		{
			return PushCertificateParser.FromReader(r);
		}
	}

	/// <summary>Put a certificate to be saved to the store.</summary>
	/// <param name="cert">certificate to store.</param>
	/// <param name="ident">
	/// identity for the commit that stores this certificate. Pending
	///            certificates are sorted by identity timestamp during
	///            <see cref="PushCertificateStore.Save"/>.
	/// </param>
	/// <remarks>
	/// <para>
	/// Writes the contents of this certificate for each ref mentioned. It is up
	/// to the caller to ensure this certificate accurately represents the state
	/// of the ref.
	/// </para><para>
	/// Pending certificates added to this method are not returned by
	/// <see cref="PushCertificateStore.Get"/> and <see cref="PushCertificateStore.GetAll"/> until after calling
	/// <see cref="PushCertificateStore.Save"/>.</para>
	/// </remarks>
	public virtual void Put(PushCertificate cert, PersonIdent ident) {
		Put(cert, ident, null);
	}

	/// <summary>Put a certificate to be saved to the store, matching a set of commands.</summary>
	/// <param name="cert">certificate to store.</param>
	/// <param name="ident">
	/// identity for the commit that stores this certificate. Pending
	///            certificates are sorted by identity timestamp during
	///            <see cref="PushCertificateStore.Save"/>.
	/// </param>
	/// <param name="matching">
	/// only store certs for the refs listed in this list whose values
	///            match the commands in the cert.
	/// </param>
	/// <remarks>
	/// <para>
	/// Like <see cref="PushCertificateStore.Put"/>, except a value is only
	/// stored for a push certificate if there is a corresponding command in the
	/// list that exactly matches the old/new values mentioned in the push
	/// certificate.
	/// </para><para>
	/// Pending certificates added to this method are not returned by
	/// <see cref="PushCertificateStore.Get"/> and <see cref="PushCertificateStore.GetAll"/> until after calling
	/// <see cref="PushCertificateStore.Save"/>.</para>
	/// </remarks>
	public virtual void Put(PushCertificate cert, PersonIdent ident, Collection<ReceiveCommand> matching) {
		pending.Add(new PushCertificateStore.PendingCert(cert, ident, matching));
	}

	/// <summary>Save pending certificates to the store.</summary>
	/// <returns>the result of attempting to update the ref.</returns>
	/// <exception cref="System.IO.IOException">
	/// if there was an error reading from or writing to the
	///             repository.
	/// </exception>
	/// <remarks>
	/// <para>
	/// One commit is created per certificate added with
	/// <see cref="PushCertificateStore.Put"/>, in order of identity
	/// timestamps, and a single ref update is performed.
	/// </para><para>
	/// The pending list is cleared if and only the ref update fails, which
	/// allows for easy retries in case of lock failure.</para>
	/// </remarks>
	public virtual RefUpdate.Result Save() {
		ObjectId newId = Write();
		if (newId == null) {
			return RefUpdate.Result.NoChange;
		}
		try {
			RefUpdate.Result result = UpdateRef(newId);
			switch (result.Ordinal()) {
			case 5 /* FAST_FORWARD */:
			case 3 /* NEW */:
			case 2 /* NO_CHANGE */:
				pending.Clear();
				break;
			default:
				break;
			}
			return result;
		}
		finally {
			Close();
		}
	}

	/// <summary>Save pending certificates to the store in an existing batch ref update.</summary>
	/// <param name="batch">update to save to.</param>
	/// <returns>whether a command was added to the batch.</returns>
	/// <exception cref="System.IO.IOException">
	/// if there was an error reading from or writing to the
	///             repository.
	/// </exception>
	/// <remarks>
	/// <para>
	/// One commit is created per certificate added with
	/// <see cref="PushCertificateStore.Put"/>, in order of identity
	/// timestamps, all commits are flushed, and a single command is added to the
	/// batch.
	/// </para><para>
	/// The cached ref value and pending list are not cleared. If the
	/// ref update succeeds, the caller is responsible for calling
	/// <c>close()</c> and/or <see cref="PushCertificateStore.Clear"/>.</para>
	/// </remarks>
	public virtual bool Save(BatchRefUpdate batch) {
		ObjectId newId = Write();
		if (newId == null || newId.Equals(commit)) {
			return false;
		}
		batch.AddCommand(new ReceiveCommand(commit != null ? commit : ObjectId.ZeroId(), newId, RefName));
		return true;
	}

	/// <summary>
	/// Clear pending certificates added with <c>put(PushCertificate,
	/// PersonIdent)</c>.
	/// </summary>
	public virtual void Clear() {
		pending.Clear();
	}

	private ObjectId Write() {
		if (pending.IsEmpty()) {
			return null;
		}
		if (reader == null) {
			Load();
		}
		SortPending(pending);
		ObjectId curr = commit;
		DirCache dc = NewDirCache();
		using (ObjectInserter inserter = db.NewObjectInserter())
		{
			foreach (PushCertificateStore.PendingCert pc in pending) {
				curr = SaveCert(inserter, dc, pc, curr);
			}
			inserter.Flush();
			return curr;
		}
	}

	private static void SortPending(List<PushCertificateStore.PendingCert> pending) {
		Collections.Sort<PushCertificateStore.PendingCert>(pending, Comparator.Comparing<PushCertificateStore.PendingCert, Instant>(new FunctionLambda<PushCertificateStore.PendingCert, Instant>((a) => a.ident.WhenAsInstant)));
	}

	private DirCache NewDirCache() {
		if (commit != null) {
			return DirCache.Read(reader, commit.Tree);
		}
		return DirCache.NewInCore();
	}

	internal sealed class PathEdit_2 : DirCacheEditor.PathEdit {
		internal PathEdit_2(PushCertificateStore outer_, ObjectId val_certId, string base0_) : base(base0_) {
			this.outer_ = outer_;
			this.val_certId = val_certId;
		}

		public override void Apply(DirCacheEntry ent) {
			ent.FileMode = FileMode.RegularFile;
			ent.SetObjectId(val_certId);
		}

		internal readonly ObjectId val_certId;

		internal readonly PushCertificateStore outer_;
	}

	private ObjectId SaveCert(ObjectInserter inserter, DirCache dc, PushCertificateStore.PendingCert pc, ObjectId curr) {
		Map<string, ReceiveCommand> byRef;
		if (pc.matching != null) {
			byRef = new HashMap<string, ReceiveCommand>();
			foreach (ReceiveCommand cmd in pc.matching) {
				if (byRef.Put(cmd.RefName, cmd) != null) {
					throw new System.InvalidOperationException();
				}
			}
		}
		else {
			byRef = null;
		}
		DirCacheEditor editor = dc.Editor();
		string certText = pc.cert.ToText() + pc.cert.Signature;
		ObjectId certId = inserter.Insert(Constants.ObjBlob, certText.GetBytes(StandardCharsets.UTF_8));
		bool any = false;
		foreach (ReceiveCommand cmd in pc.cert.Commands) {
			if (byRef != null && !CommandsEqual(cmd, byRef.Get(cmd.RefName))) {
				continue;
			}
			any = true;
			editor.Add(new PathEdit_2(this, certId, PathName(cmd.RefName)));
		}
		if (!any) {
			return curr;
		}
		editor.Finish();
		CommitBuilder cb = new CommitBuilder();
		cb.Author = pc.ident;
		cb.Committer = pc.ident;
		cb.SetTreeId(dc.WriteTree(inserter));
		if (curr != null) {
			cb.SetParentId(curr);
		}
		else {
			cb.SetParentIds(Collections.EmptyList<ObjectId>());
		}
		cb.Message = BuildMessage(pc.cert);
		return inserter.Insert(Constants.ObjCommit, cb.Build());
	}

	private static bool CommandsEqual(ReceiveCommand c1, ReceiveCommand c2) {
		if (c1 == null || c2 == null) {
			return c1 == c2;
		}
		return c1.RefName.Equals(c2.RefName) && c1.OldId.Equals(c2.OldId) && c1.NewId.Equals(c2.NewId);
	}

	private RefUpdate.Result UpdateRef(ObjectId newId) {
		RefUpdate ru = db.UpdateRef(RefName);
		ru.SetExpectedOldObjectId(commit != null ? commit : ObjectId.ZeroId());
		ru.SetNewObjectId(newId);
		ru.SetRefLogIdent(pending.Get(pending.Size() - 1).ident);
		ru.SetRefLogMessage(JGitText.Get().storePushCertReflog, false);
		using (RevWalk rw = new RevWalk(reader))
		{
			return ru.Update(rw);
		}
	}

	private TreeWalk NewTreeWalk(string refName) {
		if (commit == null) {
			return null;
		}
		return TreeWalk.ForPath(reader, PathName(refName), commit.Tree);
	}

	internal static string PathName(string refName) {
		return refName + "@{cert}";
		//$NON-NLS-1$
	}

	private static string BuildMessage(PushCertificate cert) {
		StringBuilder sb = new StringBuilder();
		if (cert.Commands.Size() == 1) {
			sb.Append(MessageFormat.Format(JGitText.Get().storePushCertOneRef, cert.Commands.Get(0).RefName));
		}
		else {
			sb.Append(MessageFormat.Format(JGitText.Get().storePushCertMultipleRefs, Integer.ValueOf(cert.Commands.Size())));
		}
		return sb.Append('\n').ToString();
	}
}
