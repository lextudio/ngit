/*
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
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
using AnyObjectId = NGit.AnyObjectId;
using CompoundException = NGit.Errors.CompoundException;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using DateRevQueue = NGit.Revwalk.DateRevQueue;
using FileMode = NGit.FileMode;
using FileUtils = NGit.Util.FileUtils;
using IPackIndex = NGit.Internal.Storage.File.IPackIndex;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using MutableObjectId = NGit.MutableObjectId;
using ObjectChecker = NGit.ObjectChecker;
using ObjectDirectory = NGit.Internal.Storage.File.ObjectDirectory;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFlag = NGit.Revwalk.RevFlag;
using RevObject = NGit.Revwalk.RevObject;
using RevTag = NGit.Revwalk.RevTag;
using RevTree = NGit.Revwalk.RevTree;
using RevWalk = NGit.Revwalk.RevWalk;
using TransportException = NGit.Errors.TransportException;
using TreeWalk = NGit.Treewalk.TreeWalk;
using UnpackedObject = NGit.Internal.Storage.File.UnpackedObject;

/// <summary>Generic fetch support for dumb transport protocols.</summary>
/// <seealso cref="WalkRemoteObjectDatabase"/>
/// <remarks>
/// <para>
/// Since there are no Git-specific smarts on the remote side of the connection
/// the client side must determine which objects it needs to copy in order to
/// completely fetch the requested refs and their history. The generic walk
/// support in this class parses each individual object (once it has been copied
/// to the local repository) and examines the list of objects that must also be
/// copied to create a complete history. Objects which are already available
/// locally are retained (and not copied), saving bandwidth for incremental
/// fetches. Pack files are copied from the remote repository only as a last
/// resort, as the entire pack must be copied locally in order to access any
/// single object.
/// </para><para>
/// This fetch connection does not actually perform the object data transfer.
/// Instead it delegates the transfer to a <see cref="WalkRemoteObjectDatabase"/>,
/// which knows how to read individual files from the remote repository and
/// supply the data as a standard Java InputStream.</para>
/// </remarks>
internal class WalkFetchConnection : BaseFetchConnection {
	/// <summary>The repository this transport fetches into, or pushes out of.</summary>
	internal readonly Repository local;

	/// <summary>If not null the validator for received objects.</summary>
	internal readonly ObjectChecker objCheck;

	/// <summary>List of all remote repositories we may need to get objects out of.</summary>
	/// <remarks>
	/// The first repository in the list is the one we were asked to fetch from;
	/// the remaining repositories point to the alternate locations we can fetch
	/// objects through.
	/// </remarks>
	private readonly List<WalkRemoteObjectDatabase> remotes;

	/// <summary>Most recently used item in <c>remotes</c>.</summary>
	private int lastRemoteIdx;

	private readonly RevWalk revWalk;

	private readonly TreeWalk treeWalk;

	/// <summary>Objects whose direct dependents we know we have (or will have).</summary>
	private readonly RevFlag COMPLETE;

	/// <summary>Objects that have already entered <c>workQueue</c>.</summary>
	private readonly RevFlag IN_WORK_QUEUE;

	/// <summary>Commits that have already entered <c>localCommitQueue</c>.</summary>
	private readonly RevFlag LOCALLY_SEEN;

	/// <summary>Commits already reachable from all local refs.</summary>
	private readonly DateRevQueue localCommitQueue;

	/// <summary>Objects we need to copy from the remote repository.</summary>
	private Deque<ObjectId> workQueue;

	/// <summary>Databases we have not yet obtained the list of packs from.</summary>
	private readonly Deque<WalkRemoteObjectDatabase> noPacksYet;

	/// <summary>Databases we have not yet obtained the alternates from.</summary>
	private readonly Deque<WalkRemoteObjectDatabase> noAlternatesYet;

	/// <summary>Packs we have discovered, but have not yet fetched locally.</summary>
	private readonly Map<string, WalkFetchConnection.RemotePack> unfetchedPacks;

	/// <summary>Packs whose indexes we have looked at in <c>unfetchedPacks</c>.</summary>
	/// <remarks>
	/// We try to avoid getting duplicate copies of the same pack through
	/// multiple alternates by only looking at packs whose names are not yet in
	/// this collection.
	/// </remarks>
	private readonly Set<string> packsConsidered;

	private readonly MutableObjectId idBuffer = new MutableObjectId();

	/// <summary>Errors received while trying to obtain an object.</summary>
	/// <remarks>
	/// If the fetch winds up failing because we cannot locate a specific object
	/// then we need to report all errors related to that object back to the
	/// caller as there may be cascading failures.
	/// </remarks>
	private readonly HashMap<ObjectId, List<System.Exception>> fetchErrors;

	internal string lockMessage;

	internal readonly List<IPackLock> packLocks;

	/// <summary>Inserter to write objects onto <c>local</c>.</summary>
	internal readonly ObjectInserter inserter;

	/// <summary>Inserter to read objects from <c>local</c>.</summary>
	private readonly ObjectReader reader;

	internal WalkFetchConnection(IWalkTransport t, WalkRemoteObjectDatabase w) {
		Transport wt = (Transport)t;
		local = wt.local;
		objCheck = wt.ObjectChecker;
		inserter = local.NewObjectInserter();
		reader = inserter.NewReader();
		remotes = new ArrayList<WalkRemoteObjectDatabase>();
		remotes.Add(w);
		unfetchedPacks = new LinkedHashMap<string, WalkFetchConnection.RemotePack>();
		packsConsidered = new HashSet<string>();
		noPacksYet = new ArrayDeque<WalkRemoteObjectDatabase>();
		noPacksYet.Add(w);
		noAlternatesYet = new ArrayDeque<WalkRemoteObjectDatabase>();
		noAlternatesYet.Add(w);
		fetchErrors = new HashMap<ObjectId, List<System.Exception>>();
		packLocks = new ArrayList<IPackLock>(4);
		revWalk = new RevWalk(reader);
		revWalk.RetainBody = false;
		treeWalk = new TreeWalk(reader);
		COMPLETE = revWalk.NewFlag("COMPLETE");
		//$NON-NLS-1$
		IN_WORK_QUEUE = revWalk.NewFlag("IN_WORK_QUEUE");
		//$NON-NLS-1$
		LOCALLY_SEEN = revWalk.NewFlag("LOCALLY_SEEN");
		//$NON-NLS-1$
		localCommitQueue = new DateRevQueue();
		workQueue = new ArrayDeque<ObjectId>();
	}

	public override bool DidFetchTestConnectivity() {
		return true;
	}

	protected internal override void DoFetch(IProgressMonitor monitor, Collection<IRef> want, Set<ObjectId> have) {
		MarkLocalRefsComplete(have);
		QueueWants(want);
		while (!monitor.IsCancelled && !workQueue.IsEmpty()) {
			ObjectId id = workQueue.RemoveFirst();
			if (!(id is RevObject) || !((RevObject)id).Has(COMPLETE)) {
				DownloadObject(monitor, id);
			}
			Process(id);
		}
		try {
			inserter.Flush();
		}
		catch (System.IO.IOException e) {
			throw new TransportException(e.Message, e);
		}
	}

	public override Collection<IPackLock> PackLocks => packLocks;

	public override void SetPackLockMessage(string message) {
		lockMessage = message;
	}

	public override void Close() {
		inserter.Close();
		reader.Close();
		foreach (WalkFetchConnection.RemotePack p in unfetchedPacks.Values()) {
			if (p.tmpIdx != null) {
				p.tmpIdx.Delete();
			}
		}
		foreach (WalkRemoteObjectDatabase r in remotes) {
			r.Close();
		}
	}

	private void QueueWants(Collection<IRef> want) {
		HashSet<ObjectId> inWorkQueue = new HashSet<ObjectId>();
		foreach (IRef r in want) {
			ObjectId id = r.ObjectId;
			if (id == null) {
				throw new System.NullReferenceException(MessageFormat.Format(JGitText.Get().transportProvidedRefWithNoObjectId, r.Name));
			}
			try {
				RevObject obj = revWalk.ParseAny(id);
				if (obj.Has(COMPLETE)) {
					continue;
				}
				if (inWorkQueue.Add(id)) {
					obj.Add(IN_WORK_QUEUE);
					workQueue.Add(obj);
				}
			}
			catch (MissingObjectException e) {
				if (inWorkQueue.Add(id)) {
					workQueue.Add(id);
				}
			}
			catch (System.IO.IOException e) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().cannotRead, id.Name()), e);
			}
		}
	}

	private void Process(ObjectId id) {
		RevObject obj;
		try {
			if (id is RevObject) {
				obj = (RevObject)id;
				if (obj.Has(COMPLETE)) {
					return;
				}
				revWalk.ParseHeaders(obj);
			}
			else {
				obj = revWalk.ParseAny(id);
				if (obj.Has(COMPLETE)) {
					return;
				}
			}
		}
		catch (System.IO.IOException e) {
			throw new TransportException(MessageFormat.Format(JGitText.Get().cannotRead, id.Name()), e);
		}
		switch (obj.Type) {
		case Constants.ObjBlob:
			ProcessBlob(obj);
			break;
		case Constants.ObjTree:
			ProcessTree(obj);
			break;
		case Constants.ObjCommit:
			ProcessCommit(obj);
			break;
		case Constants.ObjTag:
			ProcessTag(obj);
			break;
		default:
			throw new TransportException(MessageFormat.Format(JGitText.Get().unknownObjectType, id.Name()));
		}
		// If we had any prior errors fetching this object they are
		// now resolved, as the object was parsed successfully.
		//
		fetchErrors.Remove(id);
	}

	private void ProcessBlob(RevObject obj) {
		try {
			if (reader.Has(obj, Constants.ObjBlob)) {
				obj.Add(COMPLETE);
			}
			else {
				throw new TransportException(MessageFormat.Format(JGitText.Get().cannotReadBlob, obj.Name()), new MissingObjectException(obj, Constants.TypeBlob));
			}
		}
		catch (System.IO.IOException error) {
			throw new TransportException(MessageFormat.Format(JGitText.Get().cannotReadBlob, obj.Name()), error);
		}
	}

	private void ProcessTree(RevObject obj) {
		try {
			treeWalk.Reset(obj);
			while (treeWalk.Next()) {
				FileMode mode = treeWalk.GetFileMode(0);
				int sType = mode.ObjectType;
				switch (sType) {
				case Constants.ObjBlob:
				case Constants.ObjTree:
					treeWalk.GetObjectId(idBuffer, 0);
					Needs(revWalk.LookupAny(idBuffer, sType));
					continue;
				default:
					if (FileMode.Gitlink.Equals(mode)) {
						continue;
					}
					treeWalk.GetObjectId(idBuffer, 0);
					throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().invalidModeFor, mode, idBuffer.Name(), treeWalk.PathString, obj.Id.Name()));
				}
			}
		}
		catch (System.IO.IOException ioe) {
			throw new TransportException(MessageFormat.Format(JGitText.Get().cannotReadTree, obj.Name()), ioe);
		}
		obj.Add(COMPLETE);
	}

	private void ProcessCommit(RevObject obj) {
		RevCommit commit = (RevCommit)obj;
		MarkLocalCommitsComplete(commit.CommitTime);
		Needs(commit.Tree);
		foreach (RevCommit p in commit.Parents) {
			Needs(p);
		}
		obj.Add(COMPLETE);
	}

	private void ProcessTag(RevObject obj) {
		RevTag tag = (RevTag)obj;
		Needs(tag.Object);
		obj.Add(COMPLETE);
	}

	private void Needs(RevObject obj) {
		if (obj.Has(COMPLETE)) {
			return;
		}
		if (!obj.Has(IN_WORK_QUEUE)) {
			obj.Add(IN_WORK_QUEUE);
			workQueue.Add(obj);
		}
	}

	private void DownloadObject(IProgressMonitor pm, AnyObjectId id) {
		if (AlreadyHave(id)) {
			return;
		}
		for (; ; ) {
			// Try a pack file we know about, but don't have yet. Odds are
			// that if it has this object, it has others related to it so
			// getting the pack is a good bet.
			//
			if (DownloadPackedObject(pm, id)) {
				return;
			}
			// Search for a loose object over all alternates, starting
			// from the one we last successfully located an object through.
			//
			string idStr = id.Name();
			string subdir = idStr.SubstringTo(0, 2);
			string file = idStr.Substring(2);
			string looseName = subdir + "/" + file;
			//$NON-NLS-1$
			for (int i = lastRemoteIdx; i < remotes.Size(); i++) {
				if (DownloadLooseObject(id, looseName, remotes.Get(i))) {
					lastRemoteIdx = i;
					return;
				}
			}
			for (int i = 0; i < lastRemoteIdx; i++) {
				if (DownloadLooseObject(id, looseName, remotes.Get(i))) {
					lastRemoteIdx = i;
					return;
				}
			}
			// Try to obtain more pack information and search those.
			//
			while (!noPacksYet.IsEmpty()) {
				WalkRemoteObjectDatabase wrr = noPacksYet.RemoveFirst();
				Collection<string> packNameList;
				try {
					pm.BeginTask(JGitText.Get().listingPacks, IProgressMonitor.Unknown);
					packNameList = wrr.GetPackNames();
				}
				catch (System.IO.IOException e) {
					// Try another repository.
					//
					RecordError(id, e);
					continue;
				}
				finally {
					pm.EndTask();
				}
				if (packNameList == null || packNameList.IsEmpty()) {
					continue;
				}
				foreach (string packName in packNameList) {
					if (packsConsidered.Add(packName)) {
						unfetchedPacks.Put(packName, new WalkFetchConnection.RemotePack(this, wrr, packName));
					}
				}
				if (DownloadPackedObject(pm, id)) {
					return;
				}
			}
			// Try to expand the first alternate we haven't expanded yet.
			//
			Collection<WalkRemoteObjectDatabase> al = ExpandOneAlternate(id, pm);
			if (al != null && !al.IsEmpty()) {
				foreach (WalkRemoteObjectDatabase alt in al) {
					remotes.Add(alt);
					noPacksYet.Add(alt);
					noAlternatesYet.Add(alt);
				}
				continue;
			}
			// We could not obtain the object. There may be reasons why.
			//
			List<System.Exception> failures = fetchErrors.Get(id);
			TransportException te;
			te = new TransportException(MessageFormat.Format(JGitText.Get().cannotGet, id.Name()));
			if (failures != null && !failures.IsEmpty()) {
				if (failures.Size() == 1) {
					te.InitCause(failures.Get(0));
				}
				else {
					te.InitCause(new CompoundException(failures));
				}
			}
			throw te;
		}
	}

	private bool AlreadyHave(AnyObjectId id) {
		try {
			return reader.Has(id);
		}
		catch (System.IO.IOException error) {
			throw new TransportException(MessageFormat.Format(JGitText.Get().cannotReadObject, id.Name()), error);
		}
	}

	private bool DownloadPackedObject(IProgressMonitor monitor, AnyObjectId id) {
		Set<string> brokenPacks = new HashSet<string>();
		try {
			return DownloadPackedObject(monitor, id, brokenPacks);
		}
		finally {
			brokenPacks.ForEach(new ConsumerLambda<string>((arg0) => unfetchedPacks.Remove(arg0)));
		}
	}

	private bool DownloadPackedObject(IProgressMonitor monitor, AnyObjectId id, Set<string> brokenPacks) {
		// Search for the object in a remote pack whose index we have,
		// but whose pack we do not yet have.
		//
		foreach (Map.Entry<string, WalkFetchConnection.RemotePack> entry in unfetchedPacks.EntrySet()) {
			if (monitor.IsCancelled) {
				break;
			}
			WalkFetchConnection.RemotePack pack = entry.GetValue();
			try {
				pack.OpenIndex(monitor);
			}
			catch (System.IO.IOException err) {
				// If the index won't open its either not found or
				// its a format we don't recognize. In either case
				// we may still be able to obtain the object from
				// another source, so don't consider it a failure.
				//
				RecordError(id, err);
				brokenPacks.Add(entry.GetKey());
				continue;
			}
			if (monitor.IsCancelled) {
				// If we were cancelled while the index was opening
				// the open may have aborted. We can't search an
				// unopen index.
				//
				return false;
			}
			if (!pack.index.HasObject(id)) {
				// Not in this pack? Try another.
				//
				continue;
			}
			// It should be in the associated pack. Download that
			// and attach it to the local repository so we can use
			// all of the contained objects.
			//
			System.Exception e1 = null;
			try {
				pack.DownloadPack(monitor);
			}
			catch (System.IO.IOException err) {
				// If the pack failed to download, index correctly,
				// or open in the local repository we may still be
				// able to obtain this object from another pack or
				// an alternate.
				//
				RecordError(id, err);
				e1 = err;
				continue;
			}
			finally {
				// If the pack was good its in the local repository
				// and Repository.getObjectDatabase().has(id) will
				// succeed in the future, so we do not need this
				// data any more. If it failed the index and pack
				// are unusable and we shouldn't consult them again.
				//
				try {
					if (pack.tmpIdx != null) {
						FileUtils.Delete(pack.tmpIdx);
					}
				}
				catch (System.Exception e) {
					if (e1 != null) {
						e.AddSuppressed(e1);
					}
					throw new TransportException(e.Message, e);
				}
				brokenPacks.Add(entry.GetKey());
			}
			if (!AlreadyHave(id)) {
				// What the hell? This pack claimed to have
				// the object, but after indexing we didn't
				// actually find it in the pack.
				//
				RecordError(id, new System.IO.FileNotFoundException(MessageFormat.Format(JGitText.Get().objectNotFoundIn, id.Name(), pack.packName)));
				continue;
			}
			// Complete any other objects that we can.
			//
			Deque<ObjectId> pending = SwapFetchQueue();
			foreach (ObjectId p in pending) {
				if (pack.index.HasObject(p)) {
					Process(p);
				}
				else {
					workQueue.Add(p);
				}
			}
			return true;
		}
		return false;
	}

	private Deque<ObjectId> SwapFetchQueue() {
		Deque<ObjectId> r = workQueue;
		workQueue = new ArrayDeque<ObjectId>();
		return r;
	}

	private bool DownloadLooseObject(AnyObjectId id, string looseName, WalkRemoteObjectDatabase remote) {
		try {
			byte[] compressed = remote.Open(looseName).ToArray();
			VerifyAndInsertLooseObject(id, compressed);
			return true;
		}
		catch (System.IO.FileNotFoundException e) {
			// Not available in a loose format from this alternate?
			// Try another strategy to get the object.
			//
			RecordError(id, e);
			return false;
		}
		catch (System.IO.IOException e) {
			throw new TransportException(MessageFormat.Format(JGitText.Get().cannotDownload, id.Name()), e);
		}
	}

	private void VerifyAndInsertLooseObject(AnyObjectId id, byte[] compressed) {
		ObjectLoader uol;
		try {
			uol = UnpackedObject.Parse(compressed, id);
		}
		catch (CorruptObjectException parsingError) {
			// Some HTTP servers send back a "200 OK" status with an HTML
			// page that explains the requested file could not be found.
			// These servers are most certainly misconfigured, but many
			// of them exist in the world, and many of those are hosting
			// Git repositories.
			//
			// Since an HTML page is unlikely to hash to one of our loose
			// objects we treat this condition as a FileNotFoundException
			// and attempt to recover by getting the object from another
			// source.
			//
			System.IO.FileNotFoundException e;
			e = new System.IO.FileNotFoundException(id.Name());
			e.InitCause(parsingError);
			throw e;
		}
		int type = uol.Type;
		byte[] raw = uol.CachedBytes;
		if (objCheck != null) {
			try {
				objCheck.Check(id, type, raw);
			}
			catch (CorruptObjectException e) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().transportExceptionInvalid, Constants.TypeString(type), id.Name(), e.Message));
			}
		}
		ObjectId act = inserter.Insert(type, raw);
		if (!AnyObjectId.IsEqual(id, act)) {
			throw new TransportException(MessageFormat.Format(JGitText.Get().incorrectHashFor, id.Name(), act.Name(), Constants.TypeString(type), Integer.ValueOf(compressed.Length)));
		}
	}

	private Collection<WalkRemoteObjectDatabase> ExpandOneAlternate(AnyObjectId id, IProgressMonitor pm) {
		while (!noAlternatesYet.IsEmpty()) {
			WalkRemoteObjectDatabase wrr = noAlternatesYet.RemoveFirst();
			try {
				pm.BeginTask(JGitText.Get().listingAlternates, IProgressMonitor.Unknown);
				Collection<WalkRemoteObjectDatabase> altList = wrr.GetAlternates();
				if (altList != null && !altList.IsEmpty()) {
					return altList;
				}
			}
			catch (System.IO.IOException e) {
				// Try another repository.
				//
				RecordError(id, e);
			}
			finally {
				pm.EndTask();
			}
		}
		return null;
	}

	private void MarkLocalRefsComplete(Set<ObjectId> have) {
		List<IRef> refs;
		try {
			refs = local.RefDatabase.GetRefs();
		}
		catch (System.IO.IOException e) {
			throw new TransportException(e.Message, e);
		}
		foreach (IRef r in refs) {
			try {
				MarkLocalObjComplete(revWalk.ParseAny(r.ObjectId));
			}
			catch (System.IO.IOException readError) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().localRefIsMissingObjects, r.Name), readError);
			}
		}
		foreach (ObjectId id in have) {
			try {
				MarkLocalObjComplete(revWalk.ParseAny(id));
			}
			catch (System.IO.IOException readError) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().transportExceptionMissingAssumed, id.Name()), readError);
			}
		}
	}

	private void MarkLocalObjComplete(RevObject obj) {
		while (obj.Type == Constants.ObjTag) {
			obj.Add(COMPLETE);
			obj = ((RevTag)obj).Object;
			revWalk.ParseHeaders(obj);
		}
		switch (obj.Type) {
		case Constants.ObjBlob:
			obj.Add(COMPLETE);
			break;
		case Constants.ObjCommit:
			PushLocalCommit((RevCommit)obj);
			break;
		case Constants.ObjTree:
			MarkTreeComplete((RevTree)obj);
			break;
		}
	}

	private void MarkLocalCommitsComplete(int until) {
		try {
			for (; ; ) {
				RevCommit c = localCommitQueue.Peek();
				if (c == null || c.CommitTime < until) {
					return;
				}
				localCommitQueue.Next();
				MarkTreeComplete(c.Tree);
				foreach (RevCommit p in c.Parents) {
					PushLocalCommit(p);
				}
			}
		}
		catch (System.IO.IOException err) {
			throw new TransportException(JGitText.Get().localObjectsIncomplete, err);
		}
	}

	private void PushLocalCommit(RevCommit p) {
		if (p.Has(LOCALLY_SEEN)) {
			return;
		}
		revWalk.ParseHeaders(p);
		p.Add(LOCALLY_SEEN);
		p.Add(COMPLETE);
		p.Carry(COMPLETE);
		localCommitQueue.Add(p);
	}

	private void MarkTreeComplete(RevTree tree) {
		if (tree.Has(COMPLETE)) {
			return;
		}
		tree.Add(COMPLETE);
		treeWalk.Reset(tree);
		while (treeWalk.Next()) {
			FileMode mode = treeWalk.GetFileMode(0);
			int sType = mode.ObjectType;
			switch (sType) {
			case Constants.ObjBlob:
				treeWalk.GetObjectId(idBuffer, 0);
				revWalk.LookupAny(idBuffer, sType).Add(COMPLETE);
				continue;
			case Constants.ObjTree:
				{
					treeWalk.GetObjectId(idBuffer, 0);
					RevObject o = revWalk.LookupAny(idBuffer, sType);
					if (!o.Has(COMPLETE)) {
						o.Add(COMPLETE);
						treeWalk.EnterSubtree();
					}
					continue;
				}
			default:
				if (FileMode.Gitlink.Equals(mode)) {
					continue;
				}
				treeWalk.GetObjectId(idBuffer, 0);
				throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().corruptObjectInvalidMode3, mode, idBuffer.Name(), treeWalk.PathString, tree.Name()));
			}
		}
	}

	private void RecordError(AnyObjectId id, System.Exception what) {
		ObjectId objId = id.Copy();
		List<System.Exception> errors = fetchErrors.Get(objId);
		if (errors == null) {
			errors = new ArrayList<System.Exception>(2);
			fetchErrors.Put(objId, errors);
		}
		errors.Add(what);
	}

	internal class RemotePack {
		internal readonly WalkRemoteObjectDatabase connection;

		internal readonly string packName;

		internal readonly string idxName;

		internal File tmpIdx;

		internal IPackIndex index;

		internal RemotePack(WalkFetchConnection outer_, WalkRemoteObjectDatabase c, string pn) {
			this.outer_ = outer_;
			connection = c;
			packName = pn;
			idxName = packName.SubstringTo(0, packName.Length - 5) + ".idx";
			//$NON-NLS-1$
			string tn = idxName;
			if (tn.StartsWithOrdinal("pack-")) {
				tn = tn.Substring(5);
			}
			if (tn.EndsWithOrdinal(".idx")) {
				tn = tn.SubstringTo(0, tn.Length - 4);
			}
			if (outer_.local.ObjectDatabase is ObjectDirectory) {
				tmpIdx = new File(((ObjectDirectory)outer_.local.ObjectDatabase).Directory, "walk-" + tn + ".walkidx");
				//$NON-NLS-1$ //$NON-NLS-2$
			}
		}

		internal virtual void OpenIndex(IProgressMonitor pm) {
			if (index != null) {
				return;
			}
			if (tmpIdx == null) {
				tmpIdx = File.CreateTempFile("jgit-walk-", ".idx");
			}
			else if (tmpIdx.IsFile()) {
				try {
					index = IPackIndex.Open(tmpIdx);
					return;
				}
				catch (System.IO.FileNotFoundException err) {
					// Fall through and get the file.
				}
			}
			WalkRemoteObjectDatabase.FileStream s;
			s = connection.Open("pack/" + idxName);
			//$NON-NLS-1$
			pm.BeginTask("Get " + idxName.SubstringTo(0, 12) + "..idx", s.length < 0 ? IProgressMonitor.Unknown : (int)(s.length / 1024));
			try {
				using (FileOutputStream fos = new FileOutputStream(tmpIdx))
				{
					byte[] buf = new byte[2048];
					int cnt;
					while (!pm.IsCancelled && (cnt = s.@in.Read(buf)) >= 0) {
						fos.Write(buf, 0, cnt);
						pm.Update(cnt / 1024);
					}
				}
			}
			catch (System.IO.IOException err) {
				FileUtils.Delete(tmpIdx);
				throw err;
			}
			finally {
				s.@in.Close();
			}
			pm.EndTask();
			if (pm.IsCancelled) {
				FileUtils.Delete(tmpIdx);
				return;
			}
			try {
				index = IPackIndex.Open(tmpIdx);
			}
			catch (System.IO.IOException e) {
				FileUtils.Delete(tmpIdx);
				throw e;
			}
		}

		internal virtual void DownloadPack(IProgressMonitor monitor) {
			string name = "pack/" + packName;
			//$NON-NLS-1$
			WalkRemoteObjectDatabase.FileStream s = connection.Open(name);
			try {
				PackParser parser = outer_.inserter.NewPackParser(s.@in);
				parser.AllowThin = false;
				parser.SetObjectChecker(outer_.objCheck);
				parser.LockMessage = outer_.lockMessage;
				IPackLock @lock = parser.Parse(monitor);
				if (@lock != null) {
					outer_.packLocks.Add(@lock);
				}
			}
			finally {
				s.@in.Close();
			}
		}

		internal readonly WalkFetchConnection outer_;
	}
}
