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
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using PersonIdent = NGit.PersonIdent;
using Ref = NGit.Ref;
using RefUpdate = NGit.RefUpdate;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;

/*
 * Storage for recorded push certificates.
 * <p>
 * Push certificates are stored in a special ref {@code refs/meta/push-certs}.
 * The filenames in the tree are ref names followed by the special suffix
 * <code>@{cert}</code>, and the contents are the latest push cert affecting
 * that ref. The special suffix allows storing certificates for both refs/foo
 * and refs/foo/bar in case those both existed at some point.
 *
 * @since 4.1
 */
public class PushCertificateStore : AutoCloseable {
	/* Ref name storing push certificates. */
	internal const string REF_NAME = "refs/meta/push-certs";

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

	/*
	 * Create a new store backed by the given repository.
	 *
	 * @param db
	 *            the repository.
	 */
	public PushCertificateStore(Repository db) {
		this.db = db;
		pending = new ArrayList<PushCertificateStore.PendingCert>();
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Close resources opened by this store.
	 * <p>
	 * If {@link #get(String)} was called, closes the cached object reader
	 * created by that method. Does not close the underlying repository.
	 */
	public virtual void Close() {
		if (reader != null) {
			reader.Close();
			reader = null;
			commit = null;
		}
	}

	/*
	 * Get latest push certificate associated with a ref.
	 * <p>
	 * Lazily opens {@code refs/meta/push-certs} and reads from the repository as
	 * necessary. The state is cached between calls to {@code get}; to reread the,
	 * call {@link #close()} first.
	 *
	 * @param refName
	 *            the ref name to get the certificate for.
	 * @return last certificate affecting the ref, or null if no cert was recorded
	 *         for the last update to this ref.
	 * @throws java.io.IOException
	 *             if a problem occurred reading the repository.
	 */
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
							using (TreeWalk tw = TreeWalk.ForPath(rw.GetObjectReader(), path, c.GetTree()))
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
						rw.SetTreeFilter(AndTreeFilter.Create(PathFilterGroup.Create(Collections.Singleton<PathFilter>(PathFilter.Create(path))), TreeFilter.ANY_DIFF));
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

	/*
	 * Iterate over all push certificates affecting a ref.
	 * <p>
	 * Only includes push certificates actually stored in the tree; see class
	 * Javadoc for conditions where this might not include all push certs ever
	 * seen for this ref.
	 * <p>
	 * The returned iterable may be iterated multiple times, and push certs will
	 * be re-read from the current state of the store on each call to {@link
	 * Iterable#iterator()}. However, method calls on the returned iterator may
	 * fail if {@code save} or {@code close} is called on the enclosing store
	 * during iteration.
	 *
	 * @param refName
	 *            the ref name to get certificates for.
	 * @return iterable over certificates; must be fully iterated in order to
	 *         close resources.
	 */
	public virtual Iterable<PushCertificate> GetAll(string refName) {
		return new IterableLambda<PushCertificate>(() => new Iterator_1(this, refName));
	}

	internal virtual void Load() {
		Close();
		reader = db.NewObjectReader();
		Ref @ref = db.GetRefDatabase().ExactRef(REF_NAME);
		if (@ref == null) {
			// No ref, same as empty.
			return;
		}
		using (RevWalk rw = new RevWalk(reader))
		{
			commit = rw.ParseCommit(@ref.GetObjectId());
		}
	}

	internal static PushCertificate Read(TreeWalk tw) {
		if (tw == null || (tw.GetRawMode(0) & FileMode.TYPE_FILE) != FileMode.TYPE_FILE) {
			return null;
		}
		ObjectLoader loader = tw.GetObjectReader().Open(tw.GetObjectId(0), Constants.OBJ_BLOB);
		using (InputStream @in = loader.OpenStream())
		using (Reader r = new BufferedReader(new InputStreamReader(@in, StandardCharsets.UTF_8)))
		{
			return PushCertificateParser.FromReader(r);
		}
	}

	/*
	 * Put a certificate to be saved to the store.
	 * <p>
	 * Writes the contents of this certificate for each ref mentioned. It is up
	 * to the caller to ensure this certificate accurately represents the state
	 * of the ref.
	 * <p>
	 * Pending certificates added to this method are not returned by
	 * {@link #get(String)} and {@link #getAll(String)} until after calling
	 * {@link #save()}.
	 *
	 * @param cert
	 *            certificate to store.
	 * @param ident
	 *            identity for the commit that stores this certificate. Pending
	 *            certificates are sorted by identity timestamp during
	 *            {@link #save()}.
	 */
	public virtual void Put(PushCertificate cert, PersonIdent ident) {
		Put(cert, ident, null);
	}

	/*
	 * Put a certificate to be saved to the store, matching a set of commands.
	 * <p>
	 * Like {@link #put(PushCertificate, PersonIdent)}, except a value is only
	 * stored for a push certificate if there is a corresponding command in the
	 * list that exactly matches the old/new values mentioned in the push
	 * certificate.
	 * <p>
	 * Pending certificates added to this method are not returned by
	 * {@link #get(String)} and {@link #getAll(String)} until after calling
	 * {@link #save()}.
	 *
	 * @param cert
	 *            certificate to store.
	 * @param ident
	 *            identity for the commit that stores this certificate. Pending
	 *            certificates are sorted by identity timestamp during
	 *            {@link #save()}.
	 * @param matching
	 *            only store certs for the refs listed in this list whose values
	 *            match the commands in the cert.
	 */
	public virtual void Put(PushCertificate cert, PersonIdent ident, Collection<ReceiveCommand> matching) {
		pending.Add(new PushCertificateStore.PendingCert(cert, ident, matching));
	}

	/*
	 * Save pending certificates to the store.
	 * <p>
	 * One commit is created per certificate added with
	 * {@link #put(PushCertificate, PersonIdent)}, in order of identity
	 * timestamps, and a single ref update is performed.
	 * <p>
	 * The pending list is cleared if and only the ref update fails, which
	 * allows for easy retries in case of lock failure.
	 *
	 * @return the result of attempting to update the ref.
	 * @throws java.io.IOException
	 *             if there was an error reading from or writing to the
	 *             repository.
	 */
	public virtual RefUpdate.Result Save() {
		ObjectId newId = Write();
		if (newId == null) {
			return RefUpdate.Result.NO_CHANGE;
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

	/*
	 * Save pending certificates to the store in an existing batch ref update.
	 * <p>
	 * One commit is created per certificate added with
	 * {@link #put(PushCertificate, PersonIdent)}, in order of identity
	 * timestamps, all commits are flushed, and a single command is added to the
	 * batch.
	 * <p>
	 * The cached ref value and pending list are <em>not</em> cleared. If the
	 * ref update succeeds, the caller is responsible for calling
	 * {@link #close()} and/or {@link #clear()}.
	 *
	 * @param batch
	 *            update to save to.
	 * @return whether a command was added to the batch.
	 * @throws java.io.IOException
	 *             if there was an error reading from or writing to the
	 *             repository.
	 */
	public virtual bool Save(BatchRefUpdate batch) {
		ObjectId newId = Write();
		if (newId == null || newId.Equals(commit)) {
			return false;
		}
		batch.AddCommand(new ReceiveCommand(commit != null ? commit : ObjectId.ZeroId(), newId, REF_NAME));
		return true;
	}

	/*
	 * Clear pending certificates added with {@link #put(PushCertificate,
	 * PersonIdent)}.
	 */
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
		Collections.Sort<PushCertificateStore.PendingCert>(pending, Comparator.Comparing<PushCertificateStore.PendingCert, Instant>(new FunctionLambda<PushCertificateStore.PendingCert, Instant>((a) => a.ident.GetWhenAsInstant())));
	}

	private DirCache NewDirCache() {
		if (commit != null) {
			return DirCache.Read(reader, commit.GetTree());
		}
		return DirCache.NewInCore();
	}

	internal sealed class PathEdit_2 : DirCacheEditor.PathEdit {
		internal PathEdit_2(PushCertificateStore outer_, ObjectId val_certId, string base0_) : base(base0_) {
			this.outer_ = outer_;
			this.val_certId = val_certId;
		}

		public override void Apply(DirCacheEntry ent) {
			ent.SetFileMode(FileMode.REGULAR_FILE);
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
				if (byRef.Put(cmd.GetRefName(), cmd) != null) {
					throw new System.InvalidOperationException();
				}
			}
		}
		else {
			byRef = null;
		}
		DirCacheEditor editor = dc.Editor();
		string certText = pc.cert.ToText() + pc.cert.GetSignature();
		ObjectId certId = inserter.Insert(Constants.OBJ_BLOB, certText.GetBytes(StandardCharsets.UTF_8));
		bool any = false;
		foreach (ReceiveCommand cmd in pc.cert.GetCommands()) {
			if (byRef != null && !CommandsEqual(cmd, byRef.Get(cmd.GetRefName()))) {
				continue;
			}
			any = true;
			editor.Add(new PathEdit_2(this, certId, PathName(cmd.GetRefName())));
		}
		if (!any) {
			return curr;
		}
		editor.Finish();
		CommitBuilder cb = new CommitBuilder();
		cb.SetAuthor(pc.ident);
		cb.SetCommitter(pc.ident);
		cb.SetTreeId(dc.WriteTree(inserter));
		if (curr != null) {
			cb.SetParentId(curr);
		}
		else {
			cb.SetParentIds(Collections.EmptyList<ObjectId>());
		}
		cb.SetMessage(BuildMessage(pc.cert));
		return inserter.Insert(Constants.OBJ_COMMIT, cb.Build());
	}

	private static bool CommandsEqual(ReceiveCommand c1, ReceiveCommand c2) {
		if (c1 == null || c2 == null) {
			return c1 == c2;
		}
		return c1.GetRefName().Equals(c2.GetRefName()) && c1.GetOldId().Equals(c2.GetOldId()) && c1.GetNewId().Equals(c2.GetNewId());
	}

	private RefUpdate.Result UpdateRef(ObjectId newId) {
		RefUpdate ru = db.UpdateRef(REF_NAME);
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
		return TreeWalk.ForPath(reader, PathName(refName), commit.GetTree());
	}

	internal static string PathName(string refName) {
		return refName + "@{cert}";
		//$NON-NLS-1$
	}

	private static string BuildMessage(PushCertificate cert) {
		StringBuilder sb = new StringBuilder();
		if (cert.GetCommands().Size() == 1) {
			sb.Append(MessageFormat.Format(JGitText.Get().storePushCertOneRef, cert.GetCommands().Get(0).GetRefName()));
		}
		else {
			sb.Append(MessageFormat.Format(JGitText.Get().storePushCertMultipleRefs, Integer.ValueOf(cert.GetCommands().Size())));
		}
		return sb.Append('\n').ToString();
	}
}
