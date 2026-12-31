/*
 * Copyright (C) 2007, Dave Watson <dwatson@mimvista.com>
 * Copyright (C) 2009-2010, Google Inc.
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using Constants = NGit.Constants;
using CoreConfig = NGit.CoreConfig;
using FS = NGit.Util.FS;
using FileUtils = NGit.Util.FileUtils;
using IO = NGit.Util.IO;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using IReflogReader = NGit.IReflogReader;
using IRefsChangedListener = NGit.Events.IRefsChangedListener;
using InvalidObjectIdException = NGit.Errors.InvalidObjectIdException;
using JGitText = NGit.Internal.JGitText;
using LockFailedException = NGit.Errors.LockFailedException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using ObjectWritingException = NGit.Errors.ObjectWritingException;
using PackRefsCommand = NGit.Api.PackRefsCommand;
using PackedRefsTrait = NGit.PackedRefsTrait;
using PackedRefsWriter = NGit.PackedRefsWriter;
using RawParseUtils = NGit.Util.RawParseUtils;
using RefComparator = NGit.RefComparator;
using RefDatabase = NGit.RefDatabase;
using RefMap = NGit.Util.RefMap;
using RefUpdate = NGit.RefUpdate;
using RefsChangedEvent = NGit.Events.RefsChangedEvent;
using RevObject = NGit.Revwalk.RevObject;
using RevTag = NGit.Revwalk.RevTag;
using RevWalk = NGit.Revwalk.RevWalk;
using StringUtils = NGit.Util.StringUtils;
using SymbolicRef = NGit.SymbolicRef;

/// <summary>Traditional file system based <see cref="RefDatabase"/>.</summary>
/// <remarks>
/// <para>
/// This is the classical reference database representation for a Git repository.
/// References are stored in two formats: loose, and packed.
/// </para><para>
/// Loose references are stored as individual files within the <c>refs/</c>
/// directory. The file name matches the reference name and the file contents is
/// the current <see cref="ObjectId"/> in string form.
/// </para><para>
/// Packed references are stored in a single text file named <c>packed-refs</c>.
/// In the packed format, each reference is stored on its own line. This file
/// reduces the number of files needed for large reference spaces, reducing the
/// overall size of a Git repository on disk.</para>
/// </remarks>
public class RefDirectory : RefDatabase {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(RefDirectory));

	/// <summary>Magic string denoting the start of a symbolic reference file.</summary>
	[Sharpen.JavaName("SYMREF")] public const string Symref = "ref: ";

	//$NON-NLS-1$
	/// <summary>Magic string denoting the header of a packed-refs file.</summary>
	[Sharpen.JavaName("PACKED_REFS_HEADER")] public const string PackedRefsHeader = "# pack-refs with:";

	//$NON-NLS-1$
	private static readonly List<int?> RETRY_SLEEP_MS = Collections.UnmodifiableList<int?>(Arrays.AsList<int?>(0, 100, 200, 400, 800, 1600));

	private readonly FileRepository parent;

	private readonly File gitDir;

	private readonly File gitCommonDir;

	internal readonly File refsDir;

	internal readonly File packedRefsFile;

	internal readonly File logsDir;

	internal readonly File logsRefsDir;

	/// <summary>Immutable sorted list of loose references.</summary>
	/// <remarks>
	/// Symbolic references in this collection are stored unresolved, that is
	/// their target appears to be a new reference with no ObjectId. These are
	/// converted into resolved references during a get operation, ensuring the
	/// live value is always returned.
	/// </remarks>
	private readonly AtomicReference<global::NGit.Util.RefList<RefDirectory.ILooseRef>> looseRefs = new AtomicReference<global::NGit.Util.RefList<RefDirectory.ILooseRef>>();

	/// <summary>Immutable sorted list of packed references.</summary>
	internal readonly AtomicReference<RefDirectory.PackedRefList> packedRefs = new AtomicReference<RefDirectory.PackedRefList>();

	internal readonly AtomicReference<RefDirectory.PackedRefsRefresher> packedRefsRefresher;

	/// <summary>
	/// Lock for coordinating operations within a single process that may contend
	/// on the <c>packed-refs</c> file.
	/// </summary>
	/// <remarks>
	/// <para>
	/// All operations that write <c>packed-refs</c> must still acquire a
	/// <see cref="LockFile"/> on <c>packedRefsFile</c>, even after they have acquired
	/// this lock, since there may be multiple <see cref="RefDirectory"/> instances or
	/// other processes operating on the same repo on disk.
	/// </para><para>
	/// This lock exists so multiple threads in the same process can wait in a fair
	/// queue without trying, failing, and retrying to acquire the on-disk lock. If
	/// <c>RepositoryCache</c> is used, this lock instance will be used by all
	/// threads.</para>
	/// </remarks>
	internal readonly ReentrantLock inProcessPackedRefsLock;

	/// <summary>Number of modifications made to this database.</summary>
	/// <remarks>
	/// This counter is incremented when a change is made, or detected from the
	/// filesystem during a read operation.
	/// </remarks>
	private readonly AtomicInteger modCnt = new AtomicInteger();

	/// <summary>Last <c>modCnt</c> that we sent to listeners.</summary>
	/// <remarks>
	/// This value is compared to <c>modCnt</c>, and a notification is sent to
	/// the listeners only when it differs.
	/// </remarks>
	private readonly AtomicInteger lastNotifiedModCnt = new AtomicInteger();

	private List<int?> retrySleepMs = RETRY_SLEEP_MS;

	private readonly CoreConfig coreConfig;

	internal RefDirectory(RefDirectory refDb) {
		parent = refDb.parent;
		gitDir = refDb.gitDir;
		gitCommonDir = refDb.gitCommonDir;
		refsDir = refDb.refsDir;
		logsDir = refDb.logsDir;
		logsRefsDir = refDb.logsRefsDir;
		packedRefsFile = refDb.packedRefsFile;
		looseRefs.Set(refDb.looseRefs.Get());
		packedRefs.Set(refDb.packedRefs.Get());
		coreConfig = refDb.coreConfig;
		packedRefsRefresher = refDb.packedRefsRefresher;
		inProcessPackedRefsLock = refDb.inProcessPackedRefsLock;
	}

	internal RefDirectory(FileRepository db) {
		FS fs = db.FS;
		parent = db;
		gitDir = db.Directory;
		gitCommonDir = db.CommonDirectory;
		refsDir = fs.Resolve(gitCommonDir, Constants.RRefs);
		logsDir = fs.Resolve(gitCommonDir, Constants.Logs);
		logsRefsDir = fs.Resolve(gitCommonDir, Constants.LLogs + Constants.RRefs);
		packedRefsFile = fs.Resolve(gitCommonDir, Constants.PackedRefs);
		looseRefs.Set(global::NGit.Util.RefList.EmptyList<RefDirectory.ILooseRef>());
		packedRefs.Set(NoPackedRefs);
		coreConfig = db.GetConfig().Get<CoreConfig>(CoreConfig.Key);
		packedRefsRefresher = new AtomicReference<RefDirectory.PackedRefsRefresher>();
		inProcessPackedRefsLock = new ReentrantLock(true);
	}

	internal virtual global::NGit.Repository Repository => parent;

	internal virtual ReflogWriter NewLogWriter(bool force) {
		return new ReflogWriter(this, force);
	}

	/// <summary>Locate the log file on disk for a single reference name.</summary>
	/// <param name="name">
	/// name of the ref, relative to the Git repository top level
	///            directory (so typically starts with refs/).
	/// </param>
	/// <returns>the log file location.</returns>
	public virtual File LogFor(string name) {
		if (name.StartsWithOrdinal(Constants.RRefs)) {
			name = name.Substring(Constants.RRefs.Length);
			return new File(logsRefsDir, name);
		}
		return new File(logsDir, name);
	}

	/// <summary>Create a cache of this <see cref="RefDirectory"/>.</summary>
	/// <returns>a cached RefDirectory.</returns>
	public virtual SnapshottingRefDirectory CreateSnapshottingRefDirectory() {
		return new SnapshottingRefDirectory(this);
	}

	public override void Create() {
		FileUtils.Mkdir(refsDir);
		FileUtils.Mkdir(new File(refsDir, Constants.RHeads.Substring(Constants.RRefs.Length)));
		FileUtils.Mkdir(new File(refsDir, Constants.RTags.Substring(Constants.RRefs.Length)));
		NewLogWriter(false).Create();
	}

	public override void Close() {
		ClearReferences();
	}

	private void ClearReferences() {
		looseRefs.Set(global::NGit.Util.RefList.EmptyList<RefDirectory.ILooseRef>());
		packedRefs.Set(NoPackedRefs);
	}

	public override void Refresh() {
		base.Refresh();
		ClearReferences();
	}

	/// <summary>
	/// For a RefDirectory database, by default this packs non-symbolic, loose
	/// tag refs into packed-refs. If <c>all</c> flag is set, this packs all the
	/// non-symbolic, loose refs.
	/// </summary>
	public override void PackRefs(IProgressMonitor pm, PackRefsCommand packRefs) {
		string prefix = packRefs.IsAll ? Constants.RRefs : Constants.RTags;
		Collection<IRef> refs = GetRefsByPrefix(prefix);
		List<string> refsToBePacked = new ArrayList<string>(refs.Size());
		pm.BeginTask(JGitText.Get().packRefs, refs.Size());
		try {
			foreach (IRef @ref in refs) {
				if (!@ref.IsSymbolic && @ref.GetStorage().IsLoose) {
					refsToBePacked.Add(@ref.Name);
				}
				pm.Update(1);
			}
			Pack(refsToBePacked);
		}
		finally {
			pm.EndTask();
		}
	}

	public override bool IsNameConflicting(string name) {
		// Cannot be nested within an existing reference.
		int lastSlash = name.LastIndexOfOrdinal('/');
		while (0 < lastSlash) {
			string needle = name.SubstringTo(0, lastSlash);
			if (ExactRef(needle) != null) {
				return true;
			}
			lastSlash = name.LastIndexOfOrdinal('/', lastSlash - 1);
		}
		// Cannot be the container of an existing reference.
		return !GetRefsByPrefix(name + '/').IsEmpty();
	}

	private IRef ReadAndResolve(string name, global::NGit.Util.RefList<IRef> packed) {
		try {
			IRef @ref = ReadRef(name, packed);
			if (@ref != null) {
				@ref = Resolve(@ref, 0, null, null, packed);
			}
			return @ref;
		}
		catch (System.IO.IOException e) {
			if (name.Contains("/") || !(e.GetCause() is InvalidObjectIdException)) {
				throw e;
			}
			// While looking for a ref outside of refs/ (e.g., 'config'), we
			// found a non-ref file (e.g., a config file) instead.  Treat this
			// as a ref-not-found condition.
			return null;
		}
	}

	public override IRef ExactRef(string name) {
		try {
			return ReadAndResolve(name, GetPackedRefs());
		}
		finally {
			FireRefsChanged();
		}
	}

	public override Map<string, IRef> ExactRef(params string[] refs) {
		try {
			global::NGit.Util.RefList<IRef> packed = GetPackedRefs();
			Map<string, IRef> result = new HashMap<string, IRef>(refs.Length);
			foreach (string name in refs) {
				IRef @ref = ReadAndResolve(name, packed);
				if (@ref != null) {
					result.Put(name, @ref);
				}
			}
			return result;
		}
		finally {
			FireRefsChanged();
		}
	}

	public override IRef FirstExactRef(params string[] refs) {
		try {
			global::NGit.Util.RefList<IRef> packed = GetPackedRefs();
			foreach (string name in refs) {
				IRef @ref = ReadAndResolve(name, packed);
				if (@ref != null) {
					return @ref;
				}
			}
			return null;
		}
		finally {
			FireRefsChanged();
		}
	}

	public override Map<string, IRef> GetRefs(string prefix) {
		global::NGit.Util.RefList<RefDirectory.ILooseRef> oldLoose = looseRefs.Get();
		RefDirectory.LooseScanner scan = new RefDirectory.LooseScanner(this, oldLoose);
		scan.Scan(prefix);
		global::NGit.Util.RefList<IRef> packed = GetPackedRefs();
		global::NGit.Util.RefList<RefDirectory.ILooseRef> loose;
		if (scan.newLoose != null) {
			scan.newLoose.Sort();
			loose = scan.newLoose.ToRefList();
			if (looseRefs.CompareAndSet(oldLoose, loose)) {
				modCnt.IncrementAndGet();
			}
		}
		else {
			loose = oldLoose;
		}
		FireRefsChanged();
		global::NGit.Util.RefList.Builder<IRef> symbolic = scan.symbolic;
		for (int idx = 0; idx < symbolic.Size(); ) {
			IRef symbolicRef = symbolic.Get(idx);
			IRef resolvedRef = Resolve(symbolicRef, 0, prefix, loose, packed);
			if (resolvedRef != null && resolvedRef.ObjectId != null) {
				symbolic.Set(idx, resolvedRef);
				idx++;
			}
			else {
				// A broken symbolic reference, we have to drop it from the
				// collections the client is about to receive. Should be a
				// rare occurrence so pay a copy penalty.
				symbolic.Remove(idx);
				int toRemove = loose.Find(symbolicRef.Name);
				if (0 <= toRemove) {
					loose = loose.Remove(toRemove);
				}
			}
		}
		symbolic.Sort();
		return new RefMap(prefix, packed, Upcast(loose), symbolic.ToRefList());
	}

	public override List<IRef> GetRefsByPrefix(params string[] prefixes) {
		return GetRefsByPrefix(StringUtils.CommonPrefix(prefixes)).ParallelStream().Filter(new PredicateLambda<IRef>((@ref) => Stream.Of<string>(prefixes).AnyMatch(new PredicateLambda<string>((arg0) => @ref.Name.StartsWithOrdinal(arg0))))).Collect<List<IRef>, object>(Collectors.ToUnmodifiableList<IRef>());
	}

	public override List<IRef> GetAdditionalRefs() {
		List<IRef> ret = new ArrayList<IRef>();
		foreach (string name in RefDatabase.additionalRefsNames) {
			IRef r = ExactRef(name);
			if (r != null) {
				ret.Add(r);
			}
		}
		return ret;
	}

	public override IReflogReader GetReflogReader(IRef @ref) {
		return new ReflogReaderImpl(Repository, @ref.Name);
	}

	private global::NGit.Util.RefList<IRef> Upcast<T0_>(global::NGit.Util.RefList<T0_> loose) where T0_ : class, IRef {
		return global::NGit.Util.RefList.Of(loose);
	}

	internal class LooseScanner {
		internal readonly global::NGit.Util.RefList<RefDirectory.ILooseRef> curLoose;

		internal int curIdx;

		internal readonly global::NGit.Util.RefList.Builder<IRef> symbolic = new global::NGit.Util.RefList.Builder<IRef>(4);

		internal global::NGit.Util.RefList.Builder<RefDirectory.ILooseRef> newLoose;

		internal LooseScanner(RefDirectory outer_, global::NGit.Util.RefList<RefDirectory.ILooseRef> curLoose) {
			this.outer_ = outer_;
			this.curLoose = curLoose;
		}

		internal virtual void Scan(string prefix) {
			if (RefDatabase.All.Equals(prefix)) {
				ScanOne(Constants.Head);
				ScanTree(Constants.RRefs, outer_.refsDir);
				// If any entries remain, they are deleted, drop them.
				if (newLoose == null && curIdx < curLoose.Size()) {
					newLoose = curLoose.Copy(curIdx);
				}
			}
			else if (prefix.StartsWithOrdinal(Constants.RRefs) && prefix.EndsWithOrdinal("/")) {
				//$NON-NLS-1$
				curIdx = -(curLoose.Find(prefix) + 1);
				File dir = new File(outer_.refsDir, prefix.Substring(Constants.RRefs.Length));
				ScanTree(prefix, dir);
				// Skip over entries still within the prefix; these have
				// been removed from the directory.
				while (curIdx < curLoose.Size()) {
					if (!curLoose.Get(curIdx).Name.StartsWithOrdinal(prefix)) {
						break;
					}
					if (newLoose == null) {
						newLoose = curLoose.Copy(curIdx);
					}
					curIdx++;
				}
				// Keep any entries outside of the prefix space, we
				// do not know anything about their status.
				if (newLoose != null) {
					while (curIdx < curLoose.Size()) {
						newLoose.Add(curLoose.Get(curIdx++));
					}
				}
			}
		}

		internal bool ScanTree(string prefix, File dir) {
			string[] entries = dir.List(LockFile.Filter);
			if (entries == null) {
				return false;
			}
			if (0 < entries.Length) {
				for (int i = 0; i < entries.Length; ++i) {
					string e = entries[i];
					File f = new File(dir, e);
					if (f.IsDirectory()) {
						entries[i] += '/';
					}
				}
				Arrays.Sort(entries);
				foreach (string name in entries) {
					if (name[name.Length - 1] == '/') {
						ScanTree(prefix + name, new File(dir, name));
					}
					else {
						ScanOne(prefix + name);
					}
				}
			}
			return true;
		}

		internal void ScanOne(string name) {
			RefDirectory.ILooseRef cur;
			if (curIdx < curLoose.Size()) {
				do {
					cur = curLoose.Get(curIdx);
					int cmp = RefComparator.CompareTo(cur, name);
					if (cmp < 0) {
						// Reference is not loose anymore, its been deleted.
						// Skip the name in the new result list.
						if (newLoose == null) {
							newLoose = curLoose.Copy(curIdx);
						}
						curIdx++;
						cur = null;
						continue;
					}
					if (cmp > 0) {
						cur = null;
					}
					break;
				} while (curIdx < curLoose.Size());
			}
			else {
				cur = null;
			}
			// Newly discovered loose reference.
			RefDirectory.ILooseRef n;
			try {
				n = outer_.ScanRef(cur, name);
			}
			catch (System.IO.IOException notValid) {
				n = null;
			}
			if (n != null) {
				if (cur != n && newLoose == null) {
					newLoose = curLoose.Copy(curIdx);
				}
				if (newLoose != null) {
					newLoose.Add(n);
				}
				if (n.IsSymbolic) {
					symbolic.Add(n);
				}
			}
			else if (cur != null) {
				// Tragically, this file is no longer a loose reference.
				// Kill our cached entry of it.
				if (newLoose == null) {
					newLoose = curLoose.Copy(curIdx);
				}
			}
			if (cur != null) {
				curIdx++;
			}
		}

		internal readonly RefDirectory outer_;
	}

	public override IRef Peel(IRef @ref) {
		IRef leaf = @ref.Leaf;
		if (leaf.IsPeeled || leaf.ObjectId == null) {
			return @ref;
		}
		ObjectIdRef newLeaf = DoPeel(leaf);
		// Try to remember this peeling in the cache, so we don't have to do
		// it again in the future, but only if the reference is unchanged.
		if (leaf.GetStorage().IsLoose) {
			global::NGit.Util.RefList<RefDirectory.ILooseRef> curList = looseRefs.Get();
			int idx = curList.Find(leaf.Name);
			if (0 <= idx && (object)curList.Get(idx) == (object)leaf) {
				RefDirectory.ILooseRef asPeeled = ((RefDirectory.ILooseRef)leaf).Peel(newLeaf);
				global::NGit.Util.RefList<RefDirectory.ILooseRef> newList = curList.Set(idx, asPeeled);
				looseRefs.CompareAndSet(curList, newList);
			}
		}
		return Recreate(@ref, newLeaf);
	}

	private ObjectIdRef DoPeel(IRef leaf) {
		using (RevWalk rw = new RevWalk(Repository))
		{
			RevObject obj = rw.ParseAny(leaf.ObjectId);
			if (obj is RevTag) {
				return new ObjectIdRef.PeeledTag(leaf.GetStorage(), leaf.Name, leaf.ObjectId, rw.Peel(obj).Copy());
			}
			return new ObjectIdRef.PeeledNonTag(leaf.GetStorage(), leaf.Name, leaf.ObjectId);
		}
	}

	private static IRef Recreate(IRef old, ObjectIdRef leaf) {
		if (old.IsSymbolic) {
			IRef dst = Recreate(old.Target, leaf);
			return new SymbolicRef(old.Name, dst);
		}
		return leaf;
	}

	internal virtual void StoredSymbolicRef(RefDirectoryUpdate u, FileSnapshot snapshot, string target) {
		PutLooseRef(NewSymbolicRef(snapshot, u.Ref.Name, target));
		FireRefsChanged();
	}

	public override RefDirectoryUpdate NewUpdate(string name, bool detach) {
		bool detachingSymbolicRef = false;
		global::NGit.Util.RefList<IRef> packed = GetPackedRefs();
		IRef @ref = ReadRef(name, packed);
		if (@ref != null) {
			@ref = Resolve(@ref, 0, null, null, packed);
		}
		if (@ref == null) {
			@ref = new ObjectIdRef.Unpeeled(IRef.Storage.New, name, null);
		}
		else {
			detachingSymbolicRef = detach && @ref.IsSymbolic;
		}
		RefDirectoryUpdate refDirUpdate = CreateRefDirectoryUpdate(@ref);
		if (detachingSymbolicRef) {
			refDirUpdate.SetDetachingSymbolicRef();
		}
		return refDirUpdate;
	}

	internal virtual RefDirectoryUpdate CreateRefDirectoryUpdate(IRef @ref) {
		return new RefDirectoryUpdate(this, @ref);
	}

	public override RefDirectoryRename NewRename(string fromName, string toName) {
		RefDirectoryUpdate from = NewUpdate(fromName, false);
		RefDirectoryUpdate to = NewUpdate(toName, false);
		return CreateRefDirectoryRename(from, to);
	}

	internal virtual RefDirectoryRename CreateRefDirectoryRename(RefDirectoryUpdate from, RefDirectoryUpdate to) {
		return new RefDirectoryRename(from, to);
	}

	public override PackedBatchRefUpdate NewBatchUpdate() {
		return new PackedBatchRefUpdate(this);
	}

	/// <summary>Create a new batch update to attempt on this database.</summary>
	/// <param name="shouldLockLooseRefs">
	/// whether loose refs should be locked during the batch ref
	///            update. Note that this should only be set to <c>false</c> if
	///            the application using this ensures that no other ref updates
	///            run concurrently to avoid lost updates caused by a race. In
	///            such cases it can improve performance.
	/// </param>
	/// <returns>a new batch update object</returns>
	public virtual PackedBatchRefUpdate NewBatchUpdate(bool shouldLockLooseRefs) {
		return new PackedBatchRefUpdate(this, shouldLockLooseRefs);
	}

	public override bool PerformsAtomicTransactions() {
		return true;
	}

	internal virtual void Stored(RefDirectoryUpdate update, FileSnapshot snapshot) {
		ObjectId target = update.NewObjectId.Copy();
		IRef leaf = update.Ref.Leaf;
		PutLooseRef(new RefDirectory.LooseUnpeeled(snapshot, leaf.Name, target));
	}

	private void PutLooseRef(RefDirectory.ILooseRef @ref) {
		global::NGit.Util.RefList<RefDirectory.ILooseRef> cList;
		global::NGit.Util.RefList<RefDirectory.ILooseRef> nList;
		do {
			cList = looseRefs.Get();
			nList = cList.Put(@ref);
		} while (!looseRefs.CompareAndSet(cList, nList));
		modCnt.IncrementAndGet();
		FireRefsChanged();
	}

	internal virtual void Delete(RefDirectoryUpdate update) {
		IRef dst = update.Ref;
		if (!update.IsDetachingSymbolicRef) {
			dst = dst.Leaf;
		}
		string name = dst.Name;
		// Get and keep the packed-refs lock while updating packed-refs and
		// removing any loose ref
		inProcessPackedRefsLock.Lock();
		try {
			LockFile lck = LockPackedRefsOrThrow();
			try {
				// Write the packed-refs file using an atomic update. We might
				// wind up reading it twice, before and after checking if the
				// ref to delete is included or not, to ensure
				// we don't rely on a PackedRefList that is a result of in-memory
				// or NFS caching.
				RefDirectory.PackedRefList packed = GetPackedRefs();
				if (packed.Contains(name)) {
					// Force update our packed-refs snapshot before writing
					packed = GetLockedPackedRefs(lck);
					int idx = packed.Find(name);
					if (0 <= idx) {
						CommitPackedRefs(lck, packed.Remove(idx), packed, true, packed.traits);
					}
				}
				global::NGit.Util.RefList<RefDirectory.ILooseRef> curLoose;
				global::NGit.Util.RefList<RefDirectory.ILooseRef> newLoose;
				do {
					curLoose = looseRefs.Get();
					int idx = curLoose.Find(name);
					if (idx < 0) {
						break;
					}
					newLoose = curLoose.Remove(idx);
				} while (!looseRefs.CompareAndSet(curLoose, newLoose));
				int levels = LevelsIn(name) - 2;
				Delete(LogFor(name), levels);
				if (dst.GetStorage().IsLoose) {
					File refFile = FileFor(name);
					ObjectId refObjectId = dst.ObjectId;
					DeleteAndUnlock(refFile, levels, update);
					LOG.Debug(JGitText.Get().deleteLooseRef, refFile, refObjectId);
				}
			}
			finally {
				lck.Unlock();
			}
		}
		finally {
			inProcessPackedRefsLock.Unlock();
		}
		modCnt.IncrementAndGet();
		FireRefsChanged();
	}

	/// <summary>
	/// Adds a set of refs to the set of packed-refs. Only non-symbolic refs are
	/// added. If a ref with the given name already existed in packed-refs it is
	/// updated with the new value. Each loose ref which was added to the
	/// packed-ref file is deleted. If a given ref can't be locked it will not be
	/// added to the pack file.
	/// </summary>
	/// <param name="refs">the refs to be added. Must be fully qualified.</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void Pack(List<string> refs) {
		Pack(refs, Collections.EmptyMap<string, LockFile>());
	}

	internal virtual void Pack(Map<string, LockFile> heldLocks) {
		Pack(heldLocks.KeySet(), heldLocks);
	}

	private void Pack(Collection<string> refs, Map<string, LockFile> heldLocks) {
		foreach (LockFile ol in heldLocks.Values()) {
			ol.RequireLock();
		}
		if (refs.IsEmpty()) {
			return;
		}
		FS fs = parent.FS;
		// Lock the packed refs file and read the content
		inProcessPackedRefsLock.Lock();
		try {
			LockFile lck = LockPackedRefsOrThrow();
			try {
				RefDirectory.PackedRefList oldPacked = GetLockedPackedRefs(lck);
				global::NGit.Util.RefList<IRef> newPacked = oldPacked;
				// Iterate over all refs to be packed
				bool dirty = false;
				foreach (string refName in refs) {
					IRef oldRef = ReadRef(refName, newPacked);
					if (oldRef == null) {
						continue;
						// A non-existent ref is already correctly packed.
					}
					if (oldRef.IsSymbolic) {
						continue;
						// can't pack symbolic refs
					}
					// Add/Update it to packed-refs
					IRef newRef = PeeledPackedRef(oldRef);
					if (newRef == oldRef) {
						// No-op; peeledPackedRef returns the input ref only if it's already
						// packed, and readRef returns a packed ref only if there is no
						// loose ref.
						continue;
					}
					dirty = true;
					int idx = newPacked.Find(refName);
					if (idx >= 0) {
						newPacked = newPacked.Set(idx, newRef);
					}
					else {
						newPacked = newPacked.Add(idx, newRef);
					}
				}
				if (!dirty) {
					// All requested refs were already packed accurately
					return;
				}
				// The new content for packed-refs is collected. Persist it.
				CommitPackedRefs(lck, newPacked, oldPacked, false, oldPacked.IsEmpty ? EnumSet.Of<PackedRefsTrait>(PackedRefsTrait.Sorted, PackedRefsTrait.Peeled, PackedRefsTrait.FullyPeeled) : oldPacked.traits);
				// Now delete the loose refs which are now packed
				foreach (string refName in refs) {
					// Lock the loose ref
					File refFile = FileFor(refName);
					if (!fs.Exists(refFile)) {
						continue;
					}
					LockFile rLck = heldLocks.Get(refName);
					bool shouldUnlock;
					if (rLck == null) {
						rLck = new LockFile(refFile);
						if (!rLck.Lock()) {
							continue;
						}
						shouldUnlock = true;
					}
					else {
						shouldUnlock = false;
					}
					try {
						RefDirectory.ILooseRef currentLooseRef = ScanRef(null, refName);
						if (currentLooseRef == null || currentLooseRef.IsSymbolic) {
							continue;
						}
						IRef packedRef = newPacked.Get(refName);
						ObjectId clr_oid = currentLooseRef.ObjectId;
						if (clr_oid != null && packedRef != null && clr_oid.Equals(packedRef.ObjectId)) {
							global::NGit.Util.RefList<RefDirectory.ILooseRef> curLoose;
							global::NGit.Util.RefList<RefDirectory.ILooseRef> newLoose;
							do {
								curLoose = looseRefs.Get();
								int idx = curLoose.Find(refName);
								if (idx < 0) {
									break;
								}
								newLoose = curLoose.Remove(idx);
							} while (!looseRefs.CompareAndSet(curLoose, newLoose));
							if (shouldUnlock) {
								int levels = LevelsIn(refName) - 2;
								DeleteAndUnlock(refFile, levels, rLck);
								shouldUnlock = false;
							}
							else {
								Delete(refFile);
							}
							LOG.Debug(JGitText.Get().deleteLooseRef, refFile, clr_oid);
						}
					}
					finally {
						if (shouldUnlock) {
							rLck.Unlock();
						}
					}
				}
				// Don't fire refsChanged. The refs have not change, only their
				// storage.
			}
			finally {
				lck.Unlock();
			}
		}
		finally {
			inProcessPackedRefsLock.Unlock();
		}
	}

	internal virtual LockFile LockPackedRefs() {
		LockFile lck = new LockFile(packedRefsFile);
		foreach (int ms in RetrySleepMs) {
			Sleep(ms);
			if (lck.Lock()) {
				return lck;
			}
		}
		return null;
	}

	internal virtual LockFile LockPackedRefsOrThrow() {
		LockFile lck = LockPackedRefs();
		if (lck == null) {
			throw new LockFailedException(packedRefsFile);
		}
		return lck;
	}

	/// <summary>
	/// Make sure a ref is peeled and has the Storage PACKED. If the given ref
	/// has this attributes simply return it. Otherwise create a new peeled
	/// <see cref="ObjectIdRef"/> where Storage is set to PACKED.
	/// </summary>
	/// <param name="ref">given ref</param>
	/// <returns>a ref for Storage PACKED having the same name, id, peeledId as f</returns>
	/// <exception cref="MissingObjectException">if an object is missing</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private IRef PeeledPackedRef(IRef @ref) {
		if (@ref.GetStorage().IsPacked && @ref.IsPeeled) {
			return @ref;
		}
		if (!@ref.IsPeeled) {
			@ref = Peel(@ref);
		}
		ObjectId peeledObjectId = @ref.PeeledObjectId;
		if (peeledObjectId != null) {
			return new ObjectIdRef.PeeledTag(IRef.Storage.Packed, @ref.Name, @ref.ObjectId, peeledObjectId);
		}
		return new ObjectIdRef.PeeledNonTag(IRef.Storage.Packed, @ref.Name, @ref.ObjectId);
	}

	internal virtual void Log(bool force, RefUpdate update, string msg, bool deref) {
		NewLogWriter(force).Log(update, msg, deref);
	}

	private IRef Resolve(IRef @ref, int depth, string prefix, global::NGit.Util.RefList<RefDirectory.ILooseRef> loose, global::NGit.Util.RefList<IRef> packed) {
		if (@ref.IsSymbolic) {
			IRef dst = @ref.Target;
			if (RefDatabase.MaxSymbolicRefDepth <= depth) {
				return null;
			}
			// claim it doesn't exist
			// If the cached value can be assumed to be current due to a
			// recent scan of the loose directory, use it.
			if (loose != null && dst.Name.StartsWithOrdinal(prefix)) {
				int idx;
				if (0 <= (idx = loose.Find(dst.Name))) {
					dst = loose.Get(idx);
				}
				else if (0 <= (idx = packed.Find(dst.Name))) {
					dst = packed.Get(idx);
				}
				else {
					return @ref;
				}
			}
			else {
				dst = ReadRef(dst.Name, packed);
				if (dst == null) {
					return @ref;
				}
			}
			dst = Resolve(dst, depth + 1, prefix, loose, packed);
			if (dst == null) {
				return null;
			}
			return new SymbolicRef(@ref.Name, dst);
		}
		return @ref;
	}

	internal virtual RefDirectory.PackedRefList GetPackedRefs() {
		return RefreshPackedRefsIfNeeded();
	}

	internal virtual RefDirectory.PackedRefList GetLockedPackedRefs(LockFile packedRefsFileLock) {
		packedRefsFileLock.RequireLock();
		return RefreshPackedRefsIfNeeded();
	}

	internal virtual RefDirectory.PackedRefList RefreshPackedRefsIfNeeded() {
		RefDirectory.PackedRefList curList = packedRefs.Get();
		if (!curList.ShouldRefresh()) {
			return curList;
		}
		RefDirectory.PackedRefList newList = GetPackedRefsRefresher(curList).OrThrowIOException;
		// The refresher may belong to another instance sharing it, in which
		// case it only updated that instance's packedRefs.
		CompareAndSetPackedRefs(curList, newList);
		return newList;
	}

	private RefDirectory.PackedRefsRefresher GetPackedRefsRefresher(RefDirectory.PackedRefList curList) {
		RefDirectory.PackedRefsRefresher refresher = packedRefsRefresher.Get();
		if (refresher != null && !refresher.ShouldRefresh()) {
			return refresher;
		}
		// This synchronized is NOT needed for correctness. Instead it is used
		// as a mechanism to try to avoid parallel reads of the same file content
		// since repeating work, even in parallel, hurts performance.
		// Unfortunately, this approach can still lead to some unnecessary re-reads
		// during the "racy" window of the snapshot timestamp.
		lock (this) {
			if (packedRefsRefresher.Get() != refresher) {
				refresher = packedRefsRefresher.Get();
				if (refresher != null) {
					// Refresher now guaranteed to have not started refreshing until
					// after the current thread entered getPackedRefsRefresher(),
					// even if it's currently out of date. And if the packed-refs
					// lock is held before calling this method, then it is also
					// guaranteed to not be out-of date even during the "racy"
					// window of the snapshot timestamp.
					return refresher;
				}
			}
			refresher = new RefDirectory.PackedRefsRefresher(this, curList);
			packedRefsRefresher.Set(refresher);
		}
		refresher.Run();
		packedRefsRefresher.CompareAndSet(refresher, null);
		return refresher;
	}

	private bool ShouldRefreshPackedRefs(FileSnapshot snapshot) {
		switch (coreConfig.GetTrustPackedRefsStat().Ordinal()) {
		case 0 /* NEVER */:
			break;
		case 2 /* AFTER_OPEN */:
			try {
				using (InputStream _ = Files.NewInputStream(packedRefsFile.ToPath()))
				{
					// open the file to refresh attributes (on some NFS clients)
				}
			}
			catch (System.IO.IOException ignored) {
				// best effort: packed-refs may not exist, or opening it may
				// otherwise fail
			}
			goto case 1 /* ALWAYS */;
		//$FALL-THROUGH$
		case 1 /* ALWAYS */:
			if (!snapshot.IsModified(packedRefsFile)) {
				return false;
			}
			break;
		case 3 /* INHERIT */:
			break;
			// only used in CoreConfig internally
		}
		return true;
	}

	private RefDirectory.PackedRefList RefreshPackedRefs(RefDirectory.PackedRefList curList) {
		RefDirectory.PackedRefList newList = ReadPackedRefs();
		if (packedRefs.CompareAndSet(curList, newList) && !curList.id.Equals(newList.id)) {
			modCnt.IncrementAndGet();
		}
		return newList;
	}

	private RefDirectory.PackedRefList ReadPackedRefs() {
		try {
			RefDirectory.PackedRefList result = FileUtils.ReadWithRetries<RefDirectory.NonEmptyPackedRefList>(packedRefsFile, new FileUtils.IOFunctionLambda<File, RefDirectory.NonEmptyPackedRefList>((f) => {
				FileSnapshot snapshot = FileSnapshot.Save(f);
				MessageDigest digest = Constants.NewMessageDigest();
				using (BufferedReader br = new BufferedReader(new InputStreamReader(new DigestInputStream(new FileInputStream(f), digest), StandardCharsets.UTF_8)))
				{
					return ParsePackedRefs(br, snapshot, digest);
				}
			}));
			return result != null ? result : NoPackedRefs;
		}
		catch (System.IO.IOException e) {
			throw e;
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotReadFile, packedRefsFile), e);
		}
	}

	internal virtual void CompareAndSetPackedRefs(RefDirectory.PackedRefList curList, RefDirectory.PackedRefList newList) {
		if (packedRefs.CompareAndSet(curList, newList) && !curList.id.Equals(newList.id)) {
			modCnt.IncrementAndGet();
		}
	}

	private RefDirectory.NonEmptyPackedRefList ParsePackedRefs(BufferedReader br, FileSnapshot snapshot, MessageDigest digest) {
		global::NGit.Util.RefList.Builder<IRef> all = new global::NGit.Util.RefList.Builder<IRef>();
		IRef last = null;
		bool peeled = false;
		bool fullyPeeled = false;
		bool needSort = false;
		bool isSorted = false;
		string p;
		while ((p = br.ReadLine()) != null) {
			if (p[0] == '#') {
				if (p.StartsWithOrdinal(PackedRefsHeader)) {
					p = p.Substring(PackedRefsHeader.Length);
					peeled = p.Contains(PackedRefsTrait.Peeled.Value());
					isSorted = p.Contains(PackedRefsTrait.Sorted.Value());
					fullyPeeled = p.Contains(PackedRefsTrait.FullyPeeled.Value());
				}
				continue;
			}
			if (p[0] == '^') {
				if (last == null) {
					throw new System.IO.IOException(JGitText.Get().peeledLineBeforeRef);
				}
				ObjectId id = ObjectId.FromString(p.Substring(1));
				last = new ObjectIdRef.PeeledTag(IRef.Storage.Packed, last.Name, last.ObjectId, id);
				all.Set(all.Size() - 1, last);
				continue;
			}
			int sp = p.IndexOfOrdinal(' ');
			if (sp < 0) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().packedRefsCorruptionDetected, packedRefsFile.GetAbsolutePath()));
			}
			ObjectId id_1 = ObjectId.FromString(p.SubstringTo(0, sp));
			string name = Copy(p, sp + 1, p.Length);
			ObjectIdRef cur;
			if (fullyPeeled || (peeled && name.StartsWithOrdinal(Constants.RTags))) {
				cur = new ObjectIdRef.PeeledNonTag(IRef.Storage.Packed, name, id_1);
			}
			else {
				cur = new ObjectIdRef.Unpeeled(IRef.Storage.Packed, name, id_1);
			}
			if (!isSorted && last != null && RefComparator.CompareTo(last, cur) > 0) {
				needSort = true;
			}
			all.Add(cur);
			last = cur;
		}
		if (needSort) {
			all.Sort();
		}
		EnumSet<PackedRefsTrait> traits = EnumSet.NoneOf<PackedRefsTrait>(typeof(PackedRefsTrait));
		traits.Add(PackedRefsTrait.Sorted);
		if (fullyPeeled || peeled) {
			traits.Add(PackedRefsTrait.Peeled);
		}
		if (fullyPeeled) {
			traits.Add(PackedRefsTrait.FullyPeeled);
		}
		return new RefDirectory.NonEmptyPackedRefList(this, all.ToRefList(), snapshot, ObjectId.FromRaw(digest.Digest()), traits);
	}

	private static string Copy(string src, int off, int end) {
		// Don't use substring since it could leave a reference to the much
		// larger existing string. Force construction of a full new object.
		return (new StringBuilder(end - off)).Append(Strings.Chars(src), off, end).ToString();
	}

	internal sealed class PackedRefsWriter_1 : PackedRefsWriter {
		internal PackedRefsWriter_1(RefDirectory outer_, LockFile val_lck, RefDirectory.PackedRefList val_oldPackedList, bool val_changed, Collection<IRef> base0_, EnumSet<PackedRefsTrait> base1_, RefDatabase base2_) : base(base0_, base1_, base2_) {
			this.outer_ = outer_;
			this.val_lck = val_lck;
			this.val_oldPackedList = val_oldPackedList;
			this.val_changed = val_changed;
		}

		protected internal override void WriteFile(string name, byte[] content) {
			val_lck.SetFSync(true);
			val_lck.SetNeedSnapshot(true);
			try {
				val_lck.Write(content);
			}
			catch (System.IO.IOException ioe) {
				throw new ObjectWritingException(MessageFormat.Format(JGitText.Get().unableToWrite, name), ioe);
			}
			try {
				val_lck.WaitForStatChange();
			}
			catch (System.Threading.ThreadInterruptedException e) {
				val_lck.Unlock();
				throw new ObjectWritingException(MessageFormat.Format(JGitText.Get().interruptedWriting, name), e);
			}
			if (!val_lck.Commit()) {
				throw new ObjectWritingException(MessageFormat.Format(JGitText.Get().unableToWrite, name));
			}
			byte[] digest = Constants.NewMessageDigest().Digest(content);
			RefDirectory.PackedRefList newPackedList = new RefDirectory.NonEmptyPackedRefList(this.outer_, AsRefList(), val_lck.CommitSnapshot, ObjectId.FromRaw(digest), traits);
			outer_.packedRefs.CompareAndSet(val_oldPackedList, newPackedList);
			if (val_changed) {
				outer_.modCnt.IncrementAndGet();
			}
		}

		internal readonly LockFile val_lck;

		internal readonly RefDirectory.PackedRefList val_oldPackedList;

		internal readonly bool val_changed;

		internal readonly RefDirectory outer_;
	}

	internal virtual void CommitPackedRefs(LockFile lck, global::NGit.Util.RefList<IRef> refsList, RefDirectory.PackedRefList oldPackedList, bool changed, EnumSet<PackedRefsTrait> traits) {
		(new PackedRefsWriter_1(this, lck, oldPackedList, changed, refsList.AsList(), traits, this)).WritePackedRefs();
	}

	private IRef ReadRef(string name, global::NGit.Util.RefList<IRef> packed) {
		global::NGit.Util.RefList<RefDirectory.ILooseRef> curList = looseRefs.Get();
		int idx = curList.Find(name);
		if (0 <= idx) {
			RefDirectory.ILooseRef o = curList.Get(idx);
			RefDirectory.ILooseRef n = ScanRef(o, name);
			if (n == null) {
				if (looseRefs.CompareAndSet(curList, curList.Remove(idx))) {
					modCnt.IncrementAndGet();
				}
				return packed.Get(name);
			}
			if (o == n) {
				return n;
			}
			if (looseRefs.CompareAndSet(curList, curList.Set(idx, n))) {
				modCnt.IncrementAndGet();
			}
			return n;
		}
		RefDirectory.ILooseRef n_1 = ScanRef(null, name);
		if (n_1 == null) {
			return packed.Get(name);
		}
		// check whether the found new ref is the an additional ref. These refs
		// should not go into looseRefs
		foreach (string additionalRefsName in RefDatabase.additionalRefsNames) {
			if (name.Equals(additionalRefsName)) {
				return n_1;
			}
		}
		if (looseRefs.CompareAndSet(curList, curList.Add(idx, n_1))) {
			modCnt.IncrementAndGet();
		}
		return n_1;
	}

	internal class LooseItems_2 {
		internal readonly FileSnapshot snapshot;

		internal readonly byte[] buf;

		internal LooseItems_2(RefDirectory outer_, FileSnapshot snapshot, byte[] buf) {
			this.outer_ = outer_;
			this.snapshot = snapshot;
			this.buf = buf;
		}

		internal readonly RefDirectory outer_;
	}

	internal virtual RefDirectory.ILooseRef ScanRef(RefDirectory.ILooseRef @ref, string name) {
		File path = FileFor(name);
		if (coreConfig.GetTrustLooseRefStat() == CoreConfig.TrustStat.AfterOpen) {
			RefreshPathToLooseRef(Paths.Get(name));
		}
		FileSnapshot currentSnapshot = null;
		if (@ref != null) {
			currentSnapshot = @ref.SnapShot;
			if (!currentSnapshot.IsModified(path)) {
				return @ref;
			}
			name = @ref.Name;
		}
		int limit = 4096;
		LooseItems_2 loose = null;
		try {
			loose = FileUtils.ReadWithRetries<LooseItems_2>(path, new FileUtils.IOFunctionLambda<File, LooseItems_2>((f) => new LooseItems_2(this, FileSnapshot.Save(f), IO.ReadSome(f, limit))));
		}
		catch (System.IO.IOException e) {
			throw e;
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotReadFile, path), e);
		}
		if (loose == null) {
			return null;
		}
		int n = loose.buf.Length;
		if (n == 0) {
			return null;
		}
		// empty file; not a reference.
		if (IsSymRef(loose.buf, n)) {
			if (n == limit) {
				return null;
			}
			// possibly truncated ref
			// trim trailing whitespace
			while (0 < n && Character.IsWhitespace((sbyte)loose.buf[n - 1])) {
				n--;
			}
			if (n < 6) {
				string content = RawParseUtils.Decode(loose.buf, 0, n);
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().notARef, name, content));
			}
			string target = RawParseUtils.Decode(loose.buf, 5, n);
			if (@ref != null && @ref.IsSymbolic && @ref.Target.Name.Equals(target)) {
				System.Diagnostics.Debug.Assert((currentSnapshot != null));
				currentSnapshot.SetClean(loose.snapshot);
				return @ref;
			}
			return NewSymbolicRef(loose.snapshot, name, target);
		}
		if (n < Constants.ObjectIdStringLength) {
			return null;
		}
		// impossibly short object identifier; not a reference.
		ObjectId id;
		try {
			id = ObjectId.FromString(loose.buf, 0);
			if (@ref != null && !@ref.IsSymbolic && id.Equals(@ref.Target.ObjectId)) {
				System.Diagnostics.Debug.Assert((currentSnapshot != null));
				currentSnapshot.SetClean(loose.snapshot);
				return @ref;
			}
		}
		catch (System.ArgumentException notRef) {
			while (0 < n && Character.IsWhitespace((sbyte)loose.buf[n - 1])) {
				n--;
			}
			string content = RawParseUtils.Decode(loose.buf, 0, n);
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().notARef, name, content), notRef);
		}
		return new RefDirectory.LooseUnpeeled(loose.snapshot, name, id);
	}

	/// <summary>
	/// Workaround for issues caused by NFS caching. Refresh directories starting
	/// from the repository root to a loose ref by opening an input stream. This
	/// refreshes file attributes of the loose ref (at least on some NFS
	/// clients).
	/// </summary>
	/// <param name="refPath">path of a loose ref relative to the repository root</param>
	internal virtual void RefreshPathToLooseRef(Path refPath) {
		for (int i = 1; i < refPath.GetNameCount(); i++) {
			File dir = FileFor(refPath.Subpath(0, i).ToString());
			// Use Files.newInputStream(Path) as it is consistent with other
			// code where a refresh is being done (see getPackedRefs()) and also
			// it performs slightly better than Files.newDirectoryStream(Path)
			try {
				using (InputStream _ = Files.NewInputStream(dir.ToPath()))
				{
					// open the dir to refresh attributes (on some NFS clients)
				}
			}
			catch (System.IO.IOException e) {
				break;
				// loose ref may not exist
			}
		}
	}

	private static bool IsSymRef(byte[] buf, int n) {
		if (n < 6) {
			return false;
		}
		return buf[0] == 'r' && buf[1] == 'e' && buf[2] == 'f' && buf[3] == ':' && buf[4] == ' ';
	}

	/// <summary>Detect if we are in a clone command execution</summary>
	/// <returns><c>true</c> if we are currently cloning a repository</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	internal virtual bool IsInClone() {
		return HasDanglingHead() && !packedRefsFile.Exists() && !HasLooseRef();
	}

	private bool HasDanglingHead() {
		IRef head = ExactRef(Constants.Head);
		if (head != null) {
			ObjectId id = head.ObjectId;
			return id == null || id.Equals(ObjectId.ZeroId());
		}
		return false;
	}

	private bool HasLooseRef() {
		using (Stream<Path> stream = Files.Walk(refsDir.ToPath()))
		{
			return stream.AnyMatch(new PredicateLambda<Path>((a0_) => Files.IsRegularFile(a0_)));
		}
	}

	/// <summary>If the parent should fire listeners, fires them.</summary>
	internal virtual void FireRefsChanged() {
		int last = lastNotifiedModCnt.Get();
		int curr = modCnt.Get();
		if (last != curr && lastNotifiedModCnt.CompareAndSet(last, curr) && last != 0) {
			parent.FireEvent<IRefsChangedListener>(new RefsChangedEvent());
		}
	}

	/// <summary>Create a reference update to write a temporary reference.</summary>
	/// <returns>an update for a new temporary reference.</returns>
	/// <exception cref="System.IO.IOException">a temporary name cannot be allocated.</exception>
	internal virtual RefDirectoryUpdate NewTemporaryUpdate() {
		File tmp = File.CreateTempFile("renamed_", "_ref", refsDir);
		//$NON-NLS-1$ //$NON-NLS-2$
		string name = Constants.RRefs + tmp.GetName();
		IRef @ref = new ObjectIdRef.Unpeeled(IRef.Storage.New, name, null);
		return CreateRefDirectoryUpdate(@ref);
	}

	/// <summary>Locate the file on disk for a single reference name.</summary>
	/// <param name="name">
	/// name of the ref, relative to the Git repository top level
	///            directory (so typically starts with refs/).
	/// </param>
	/// <returns>the loose file location.</returns>
	internal virtual File FileFor(string name) {
		if (name.StartsWithOrdinal(Constants.RRefs)) {
			name = name.Substring(Constants.RRefs.Length);
			return new File(refsDir, name);
		}
		// HEAD needs to get resolved from git dir as resolving it from common dir
		// would always lead back to current default branch
		if (name.Equals(Constants.Head)) {
			return new File(gitDir, name);
		}
		return new File(gitCommonDir, name);
	}

	internal static int LevelsIn(string name) {
		int count = 0;
		for (int p = name.IndexOfOrdinal('/'); p >= 0; p = name.IndexOfOrdinal('/', p + 1)) {
			count++;
		}
		return count;
	}

	internal static void Delete(File file, int depth) {
		Delete(file);
		DeleteEmptyParentDirs(file, depth);
	}

	private static void Delete(File file) {
		if (!file.Delete() && file.IsFile()) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().fileCannotBeDeleted, file));
		}
	}

	private static void DeleteAndUnlock(File file, int depth, RefDirectoryUpdate refUpdate) {
		Delete(file);
		if (refUpdate != null) {
			refUpdate.Unlock();
			// otherwise cannot delete parent directories emptied by the update
		}
		DeleteEmptyParentDirs(file, depth);
	}

	private static void DeleteAndUnlock(File file, int depth, LockFile rLck) {
		Delete(file);
		if (rLck != null) {
			rLck.Unlock();
			// otherwise cannot delete parent directories of the lock file
		}
		DeleteEmptyParentDirs(file, depth);
	}

	internal static void DeleteEmptyParentDirs(File file, int depth) {
		File dir = file.GetParentFile();
		for (int i = 0; i < depth; ++i) {
			if (!DeleteIfEmpty(dir)) {
				break;
			}
			dir = dir.GetParentFile();
		}
	}

	/// <summary>Delete the empty parent directories of the given loose refs.</summary>
	/// <param name="names">
	/// names of the refs whose parent directories should be deleted
	///            if empty
	/// </param>
	/// <remarks>
	/// Each directory is tried at most once, and only after any of its
	/// subdirectories that are also tried, so that parent directories shared by
	/// many refs are not tried repeatedly.
	/// </remarks>
	internal virtual void DeleteEmptyParentDirs(Collection<string> names) {
		Set<File> dirs = new HashSet<File>();
		foreach (string name in names) {
			File dir = FileFor(name).GetParentFile();
			for (int i = LevelsIn(name) - 2; i > 0; i--) {
				if (!dirs.Add(dir)) {
					// Ancestors were already added for another ref
					break;
				}
				dir = dir.GetParentFile();
			}
		}
		List<File> deepestFirst = new ArrayList<File>(dirs);
		// A directory's path is longer than its parent's path
		deepestFirst.Sort(Comparator.ComparingInt<File>(new ToIntFunctionLambda<File>((d) => d.GetPath().Length)).Reversed());
		Set<File> notEmpty = new HashSet<File>();
		foreach (File dir in deepestFirst) {
			if (notEmpty.Contains(dir) || !DeleteIfEmpty(dir)) {
				notEmpty.Add(dir.GetParentFile());
			}
		}
	}

	private static bool DeleteIfEmpty(File dir) {
		try {
			Files.DeleteIfExists(dir.ToPath());
			return true;
		}
		catch (DirectoryNotEmptyException e) {
			// Don't log; normal case when there are other refs with the
			// same prefix
			return false;
		}
		catch (System.IO.IOException e) {
			LOG.Warn(MessageFormat.Format(JGitText.Get().unableToRemovePath, dir), e);
			return false;
		}
	}

	/// <summary>Get times to sleep while retrying a possibly contentious operation.</summary>
	/// <value>
	/// iterable of times, in milliseconds, that the caller should sleep
	///         before attempting an operation.
	/// </value>
	/// <remarks>
	/// For retrying an operation that might have high contention, such as locking
	/// the <c>packed-refs</c> file, the caller may implement a retry loop using
	/// the returned values:
	///
	/// <code>
	/// for (int toSleepMs : getRetrySleepMs()) {
	///   sleep(toSleepMs);
	///   if (isSuccessful(doSomething())) {
	///     return success;
	///   }
	/// }
	/// return failure;
	/// </code>
	///
	/// The first value in the returned iterable is 0, and the caller should treat
	/// a fully-consumed iterator as a timeout.
	/// </remarks>
	internal virtual Iterable<int?> RetrySleepMs => retrySleepMs;

	internal virtual void SetRetrySleepMs(List<int?> retrySleepMs) {
		if (retrySleepMs == null || retrySleepMs.IsEmpty() || retrySleepMs.Get(0).IntValue() != 0) {
			throw new System.ArgumentException();
		}
		this.retrySleepMs = retrySleepMs;
	}

	/// <summary>
	/// Sleep with <c>Thread.sleep(long)</c>, converting <see cref="System.Threading.ThreadInterruptedException"/> to <c>InterruptedIOException</c>.
	/// </summary>
	/// <param name="ms">time to sleep, in milliseconds; zero or negative is a no-op.</param>
	/// <remarks>Throws <c>InterruptedIOException</c> if sleeping was interrupted.</remarks>
	internal static void Sleep(long ms) {
		if (ms <= 0) {
			return;
		}
		try {
			Thread.Sleep(ms);
		}
		catch (System.Threading.ThreadInterruptedException e) {
			InterruptedIOException ie = new InterruptedIOException();
			ie.InitCause(e);
			throw ie;
		}
	}

	internal class PackedRefList : global::NGit.Util.RefList<IRef> {
		internal readonly ObjectId id;

		internal readonly EnumSet<PackedRefsTrait> traits;

		internal PackedRefList() : this(global::NGit.Util.RefList.EmptyList<IRef>(), ObjectId.ZeroId(), EnumSet.NoneOf<PackedRefsTrait>(typeof(PackedRefsTrait))) {
		}

		protected internal PackedRefList(global::NGit.Util.RefList<IRef> src, ObjectId id, EnumSet<PackedRefsTrait> traits) : base(src) {
			this.id = id;
			this.traits = traits.Clone();
		}

		public virtual bool ShouldRefresh() {
			return true;
		}

		public virtual EnumSet<PackedRefsTrait> Traits() {
			return traits.Clone();
		}
	}

	[Sharpen.JavaName("NO_PACKED_REFS")] private static readonly RefDirectory.PackedRefList NoPackedRefs = new RefDirectory.PackedRefList();

	internal class NonEmptyPackedRefList : RefDirectory.PackedRefList {
		internal readonly FileSnapshot snapshot;

		internal NonEmptyPackedRefList(RefDirectory outer_, global::NGit.Util.RefList<IRef> src, FileSnapshot s, ObjectId id, EnumSet<PackedRefsTrait> traits) : base(src, id, traits) {
			this.outer_ = outer_;
			snapshot = s;
		}

		public override bool ShouldRefresh() {
			return outer_.ShouldRefreshPackedRefs(snapshot);
		}

		internal readonly RefDirectory outer_;
	}

	internal class PackedRefsRefresher : FutureTask<RefDirectory.PackedRefList> {
		internal FileSnapshot snapshot;

		public PackedRefsRefresher(RefDirectory outer_, RefDirectory.PackedRefList curList) : base(new CallableLambda<RefDirectory.PackedRefList>(() => outer_.RefreshPackedRefs(curList))) {
			this.outer_ = outer_;
			Init_();
		}

		public virtual RefDirectory.PackedRefList OrThrowIOException {
			get {
				try {
					return Get();
				}
				catch (ExecutionException e) {
					throw new System.IO.IOException(Throwables.TextOf(e), e);
				}
				catch (System.Threading.ThreadInterruptedException e) {
					throw new System.IO.IOException(Throwables.TextOf(e), e);
				}
			}
		}

		public virtual bool ShouldRefresh() {
			return outer_.ShouldRefreshPackedRefs(snapshot);
		}

		private void Init_() {
			snapshot = FileSnapshot.Save(outer_.packedRefsFile);
		}

		internal readonly RefDirectory outer_;
	}

	private static RefDirectory.LooseSymbolicRef NewSymbolicRef(FileSnapshot snapshot, string name, string target) {
		IRef dst = new ObjectIdRef.Unpeeled(IRef.Storage.New, target, null);
		return new RefDirectory.LooseSymbolicRef(snapshot, name, dst);
	}

	[Sharpen.JavaName("LooseRef")]
	internal interface ILooseRef : IRef {
		FileSnapshot SnapShot { get; }

		RefDirectory.ILooseRef Peel(ObjectIdRef newLeaf);
	}

	internal sealed class LoosePeeledTag : ObjectIdRef.PeeledTag, RefDirectory.ILooseRef {
		internal readonly FileSnapshot snapShot;

		internal LoosePeeledTag(FileSnapshot snapShot, string refName, global::NGit.ObjectId id, global::NGit.ObjectId p) : base(IRef.Storage.Loose, refName, id, p) {
			this.snapShot = snapShot;
		}

		public FileSnapshot SnapShot => snapShot;

		public RefDirectory.ILooseRef Peel(ObjectIdRef newLeaf) {
			return this;
		}
	}

	internal sealed class LooseNonTag : ObjectIdRef.PeeledNonTag, RefDirectory.ILooseRef {
		internal readonly FileSnapshot snapShot;

		internal LooseNonTag(FileSnapshot snapShot, string refName, global::NGit.ObjectId id) : base(IRef.Storage.Loose, refName, id) {
			this.snapShot = snapShot;
		}

		public FileSnapshot SnapShot => snapShot;

		public RefDirectory.ILooseRef Peel(ObjectIdRef newLeaf) {
			return this;
		}
	}

	internal sealed class LooseUnpeeled : ObjectIdRef.Unpeeled, RefDirectory.ILooseRef {
		internal FileSnapshot snapShot;

		internal LooseUnpeeled(FileSnapshot snapShot, string refName, global::NGit.ObjectId id) : base(IRef.Storage.Loose, refName, id) {
			this.snapShot = snapShot;
		}

		public FileSnapshot SnapShot => snapShot;

		public override global::NGit.ObjectId ObjectId {
			get {
				global::NGit.ObjectId id = base.ObjectId;
				System.Diagnostics.Debug.Assert(id != null);
				// checked in constructor
				return id;
			}
		}

		public RefDirectory.ILooseRef Peel(ObjectIdRef newLeaf) {
			global::NGit.ObjectId peeledObjectId = newLeaf.PeeledObjectId;
			global::NGit.ObjectId objectId = ObjectId;
			if (peeledObjectId != null) {
				return new RefDirectory.LoosePeeledTag(snapShot, Name, objectId, peeledObjectId);
			}
			return new RefDirectory.LooseNonTag(snapShot, Name, objectId);
		}
	}

	internal sealed class LooseSymbolicRef : SymbolicRef, RefDirectory.ILooseRef {
		internal readonly FileSnapshot snapShot;

		internal LooseSymbolicRef(FileSnapshot snapShot, string refName, IRef target) : base(refName, target) {
			this.snapShot = snapShot;
		}

		public FileSnapshot SnapShot => snapShot;

		public RefDirectory.ILooseRef Peel(ObjectIdRef newLeaf) {
			// We should never try to peel the symbolic references.
			throw new System.NotSupportedException();
		}
	}
}
