/*
 * Copyright (C) 2019 Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using BatchRefUpdate = NGit.BatchRefUpdate;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using FileUtils = NGit.Util.FileUtils;
using JGitText = NGit.Internal.JGitText;
using MergedReftable = NGit.Internal.Storage.Reftable.MergedReftable;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using PackRefsCommand = NGit.Api.PackRefsCommand;
using PersonIdent = NGit.PersonIdent;
using ProgressMonitor = NGit.ProgressMonitor;
using ReceiveCommand = NGit.Transport.ReceiveCommand;
using Ref = NGit.Ref;
using RefDatabase = NGit.RefDatabase;
using RefMap = NGit.Util.RefMap;
using RefRename = NGit.RefRename;
using RefUpdate = NGit.RefUpdate;
using ReflogEntry = NGit.ReflogEntry;
using ReflogReader = NGit.ReflogReader;
using RefsChangedEvent = NGit.Events.RefsChangedEvent;
using RefsChangedListener = NGit.Events.RefsChangedListener;
using ReftableBatchRefUpdate = NGit.Internal.Storage.Reftable.ReftableBatchRefUpdate;
using ReftableWriter = NGit.Internal.Storage.Reftable.ReftableWriter;
using Repository = NGit.Repository;
using RevObject = NGit.Revwalk.RevObject;
using RevTag = NGit.Revwalk.RevTag;
using RevWalk = NGit.Revwalk.RevWalk;
using SymbolicRef = NGit.SymbolicRef;

/*
 * Implements RefDatabase using reftable for storage.
 *
 * This class is threadsafe.
 */
public class FileReftableDatabase : RefDatabase {
	private readonly global::NGit.Internal.Storage.Reftable.ReftableDatabase reftableDatabase;

	private readonly FileRepository fileRepository;

	private readonly FileReftableStack reftableStack;

	private volatile bool autoRefresh;

	internal FileReftableDatabase(FileRepository repo) {
		this.fileRepository = repo;
		this.autoRefresh = repo.GetConfig().GetBoolean(ConfigConstants.CONFIG_REFTABLE_SECTION, ConfigConstants.CONFIG_KEY_AUTOREFRESH, false);
		this.reftableStack = new FileReftableStack(new File(fileRepository.CommonDirectory, Constants.REFTABLE), new RunnableLambda(() => fileRepository.FireEvent<RefsChangedListener>(new RefsChangedEvent())), new SupplierLambda<Config>(() => fileRepository.GetConfig()));
		this.reftableDatabase = new ReftableDatabase_1(this);
	}

	public override ReflogReader GetReflogReader(Ref @ref) {
		return reftableDatabase.GetReflogReader(@ref.Name);
	}

	public override ReflogReader GetReflogReader(string refname) {
		return reftableDatabase.GetReflogReader(refname);
	}

	/*
	 * Whether the given repo uses reftable for refdb storage
	 *
	 * @param repoDir
	 *            the repository's metadata directory
	 * @return whether the given repo uses reftable for refdb storage.
	 */
	public static bool IsReftable(File repoDir) {
		return (new File(repoDir, Constants.REFTABLE)).IsDirectory();
	}

	public override bool HasFastTipsWithSha1() {
		return reftableDatabase.HasFastTipsWithSha1();
	}

	/*
	 * {@inheritDoc}
	 *
	 * For Reftable, all the data is compacted into a single table.
	 */
	public override void PackRefs(ProgressMonitor pm, PackRefsCommand packRefs) {
		pm.BeginTask(JGitText.Get().packRefs, 1);
		try {
			CompactFully();
		}
		finally {
			pm.EndTask();
		}
	}

	/*
	 * Runs a full compaction for GC purposes.
	 * @throws IOException on I/O errors
	 */
	public virtual void CompactFully() {
		global::Sharpen.Lock l = reftableDatabase.Lock;
		l.Lock();
		try {
			reftableStack.CompactFully();
			reftableDatabase.ClearCache();
		}
		finally {
			l.Unlock();
		}
	}

	private ReentrantLock Lock => reftableDatabase.Lock;

	public override bool PerformsAtomicTransactions() {
		return true;
	}

	public override BatchRefUpdate NewBatchUpdate() {
		return new FileReftableDatabase.FileReftableBatchRefUpdate(this, this, fileRepository);
	}

	public override RefUpdate NewUpdate(string refName, bool detach) {
		bool detachingSymbolicRef = false;
		Ref @ref = ExactRef(refName);
		if (@ref == null) {
			@ref = new ObjectIdRef.Unpeeled(Ref.Storage.NEW, refName, null);
		}
		else {
			detachingSymbolicRef = detach && @ref.IsSymbolic;
		}
		RefUpdate update = new FileReftableDatabase.FileReftableRefUpdate(this, @ref);
		if (detachingSymbolicRef) {
			update.SetDetachingSymbolicRef();
		}
		return update;
	}

	public override Ref ExactRef(string name) {
		AutoRefresh();
		return reftableDatabase.ExactRef(name);
	}

	public override List<Ref> GetRefs() {
		return base.GetRefs();
	}

	public override Map<string, Ref> GetRefs(string prefix) {
		AutoRefresh();
		List<Ref> refs = reftableDatabase.GetRefsByPrefix(prefix);
		global::NGit.Util.RefList.Builder<Ref> builder = new global::NGit.Util.RefList.Builder<Ref>(refs.Size());
		foreach (Ref r in refs) {
			builder.Add(r);
		}
		return new RefMap(prefix, builder.ToRefList(), global::NGit.Util.RefList.EmptyList<Ref>(), global::NGit.Util.RefList.EmptyList<Ref>());
	}

	public override List<Ref> GetRefsByPrefix(string prefix) {
		AutoRefresh();
		return reftableDatabase.GetRefsByPrefix(prefix);
	}

	public override List<Ref> GetRefsByPrefixWithExclusions(string include, Set<string> excludes) {
		AutoRefresh();
		return reftableDatabase.GetRefsByPrefixWithExclusions(include, excludes);
	}

	public override List<Ref> GetAdditionalRefs() {
		return Collections.EmptyList<Ref>();
	}

	public override Ref Peel(Ref @ref) {
		Ref oldLeaf = @ref.Leaf;
		if (oldLeaf.IsPeeled || oldLeaf.ObjectId == null) {
			return @ref;
		}
		return Recreate(@ref, DoPeel(oldLeaf), HasVersioning());
	}

	/*
	 * Whether the reftable stack is auto-refreshed if it is out of date.
	 *
	 * @return whether the reftable stack is auto-refreshed if it is out of
	 *         date.
	 */
	public virtual bool IsAutoRefresh {
		get {
			return autoRefresh;
		}
		/*
		 * Whether to auto-refresh the reftable stack if it is out of date.
		 *
		 * @param autoRefresh
		 *            whether to auto-refresh the reftable stack if it is out of
		 *            date.
		 */
		set {
			this.autoRefresh = value;
		}
	}

	private void AutoRefresh() {
		if (autoRefresh) {
			Refresh();
		}
	}

	/*
	 * Check if the reftable stack is up to date, and if not, reload it.
	 * <p>
	 * {@inheritDoc}
	 */
	public override void Refresh() {
		try {
			if (!reftableStack.IsUpToDate()) {
				ReentrantLock @lock = Lock;
				@lock.Lock();
				try {
					reftableDatabase.ClearCache();
					reftableStack.Reload();
				}
				finally {
					@lock.Unlock();
				}
			}
		}
		catch (System.IO.IOException e) {
			throw new UncheckedIOException(e);
		}
	}

	private Ref DoPeel(Ref leaf) {
		using (RevWalk rw = new RevWalk(fileRepository))
		{
			RevObject obj = rw.ParseAny(leaf.ObjectId);
			if (obj is RevTag) {
				return new ObjectIdRef.PeeledTag(leaf.GetStorage(), leaf.Name, leaf.ObjectId, rw.Peel(obj).Copy(), HasVersioning() ? leaf.UpdateIndex : Ref.UNDEFINED_UPDATE_INDEX);
			}
			return new ObjectIdRef.PeeledNonTag(leaf.GetStorage(), leaf.Name, leaf.ObjectId, HasVersioning() ? leaf.UpdateIndex : Ref.UNDEFINED_UPDATE_INDEX);
		}
	}

	private static Ref Recreate(Ref old, Ref leaf, bool hasVersioning) {
		if (old.IsSymbolic) {
			Ref dst = Recreate(old.Target, leaf, hasVersioning);
			return new SymbolicRef(old.Name, dst, hasVersioning ? old.UpdateIndex : Ref.UNDEFINED_UPDATE_INDEX);
		}
		return leaf;
	}

	internal class FileRefRename : RefRename {
		internal FileRefRename(FileReftableDatabase outer_, RefUpdate src, RefUpdate dst) : base(src, dst) {
			this.outer_ = outer_;
		}

		internal virtual void WriteRename(ReftableWriter w) {
			long idx = outer_.reftableDatabase.NextUpdateIndex();
			w.SetMinUpdateIndex(idx).SetMaxUpdateIndex(idx).Begin();
			List<Ref> refs = new ArrayList<Ref>(3);
			Ref dest = destination.Ref;
			Ref head = outer_.ExactRef(Constants.HEAD);
			if (head != null && head.IsSymbolic && head.Leaf.Name.Equals(source.Name)) {
				head = new SymbolicRef(Constants.HEAD, dest, idx);
				refs.Add(head);
			}
			ObjectId objId = source.Ref.ObjectId;
			// XXX should we check if the source is a Tag vs. NonTag?
			refs.Add(new ObjectIdRef.PeeledNonTag(Ref.Storage.NEW, destination.Name, objId));
			refs.Add(new ObjectIdRef.Unpeeled(Ref.Storage.NEW, source.Name, null));
			w.SortAndWriteRefs(refs);
			PersonIdent who = destination.RefLogIdent;
			if (who == null) {
				who = new PersonIdent(outer_.fileRepository);
			}
			if (!destination.RefLogMessage.IsEmpty()) {
				List<string> refnames = refs.Stream().Map<string>(new FunctionLambda<Ref, string>((r) => r.Name)).Collect<List<string>, object>(Collectors.ToList<string>());
				Collections.Sort<string>(refnames);
				foreach (string s in refnames) {
					ObjectId old = (Constants.HEAD.Equals(s) || s.Equals(source.Name)) ? objId : ObjectId.ZeroId();
					ObjectId newId = (Constants.HEAD.Equals(s) || s.Equals(destination.Name)) ? objId : ObjectId.ZeroId();
					w.WriteLog(s, idx, who, old, newId, destination.RefLogMessage);
				}
			}
		}

		protected internal override RefUpdate.Result DoRename() {
			Ref src = outer_.ExactRef(source.Name);
			if (outer_.ExactRef(destination.Name) != null || src == null || !source.OldObjectId.Equals(src.ObjectId)) {
				return RefUpdate.Result.LOCK_FAILURE;
			}
			if (src.IsSymbolic) {
				// We could support this, but this is easier and compatible.
				return RefUpdate.Result.IO_FAILURE;
			}
			if (!outer_.AddReftable(new FileReftableStack.WriterLambda((a0_) => this.WriteRename(a0_)))) {
				return RefUpdate.Result.LOCK_FAILURE;
			}
			return RefUpdate.Result.RENAMED;
		}

		internal readonly FileReftableDatabase outer_;
	}

	public override RefRename NewRename(string fromName, string toName) {
		RefUpdate src = NewUpdate(fromName, true);
		RefUpdate dst = NewUpdate(toName, true);
		return new FileReftableDatabase.FileRefRename(this, src, dst);
	}

	public override bool IsNameConflicting(string name) {
		return reftableDatabase.IsNameConflicting(name, new TreeSet<string>(), new HashSet<string>());
	}

	public override void Close() {
		reftableStack.Close();
	}

	public override void Create() {
		FileUtils.Mkdir(new File(fileRepository.CommonDirectory, Constants.REFTABLE), true);
	}

	// Visible for testing
	internal virtual bool AddReftable(FileReftableStack.Writer w) {
		// reload() can close a table reader used by reftableDatabase's cached
		// merged table. Hold its reader lock so a ref lookup cannot use that table
		// while reload() runs.
		ReentrantLock @lock = Lock;
		@lock.Lock();
		try {
			if (!reftableStack.AddReftable(w)) {
				reftableStack.Reload();
				return false;
			}
			return true;
		}
		finally {
			reftableDatabase.ClearCache();
			@lock.Unlock();
		}
	}

	// Visible for testing
	internal virtual global::NGit.Internal.Storage.Reftable.ReftableDatabase ReftableDatabase => reftableDatabase;

	internal class FileReftableBatchRefUpdate : ReftableBatchRefUpdate {
		internal FileReftableBatchRefUpdate(FileReftableDatabase outer_, FileReftableDatabase db, Repository repository) : base(db, db.reftableDatabase, db.Lock, repository) {
			this.outer_ = outer_;
		}

		protected internal override void ApplyUpdates(List<Ref> newRefs, List<ReceiveCommand> pending) {
			if (!outer_.AddReftable(new FileReftableStack.WriterLambda((rw) => Write(rw, newRefs, pending)))) {
				foreach (ReceiveCommand c in pending) {
					if (c.GetResult() == ReceiveCommand.Result.NOT_ATTEMPTED) {
						c.SetResult(RefUpdate.Result.LOCK_FAILURE);
					}
				}
			}
		}

		internal readonly FileReftableDatabase outer_;
	}

	internal class FileReftableRefUpdate : RefUpdate {
		internal FileReftableRefUpdate(FileReftableDatabase outer_, global::NGit.Ref @ref) : base(@ref) {
			this.outer_ = outer_;
		}

		public override global::NGit.RefDatabase RefDatabase => this.outer_;

		protected internal override global::NGit.Repository Repository => this.outer_.fileRepository;

		protected internal override void Unlock() {
			// nop.
		}

		internal RevWalk rw;

		internal global::NGit.Ref dstRef;

		public override RefUpdate.Result Update(RevWalk walk) {
			try {
				rw = walk;
				return base.Update(walk);
			}
			finally {
				rw = null;
			}
		}

		protected internal override bool TryLock(bool deref) {
			dstRef = Ref;
			if (deref) {
				dstRef = dstRef.Leaf;
			}
			global::NGit.Ref derefed = outer_.ExactRef(dstRef.Name);
			if (derefed != null) {
				SetOldObjectId(derefed.ObjectId);
			}
			return true;
		}

		internal virtual void WriteUpdate(ReftableWriter w) {
			global::NGit.Ref newRef = null;
			if (rw != null && !ObjectId.ZeroId().Equals(NewObjectId)) {
				RevObject obj = rw.ParseAny(NewObjectId);
				if (obj is RevTag) {
					newRef = new ObjectIdRef.PeeledTag(global::NGit.Ref.Storage.PACKED, dstRef.Name, NewObjectId, rw.Peel(obj).Copy());
				}
			}
			if (newRef == null) {
				newRef = new ObjectIdRef.PeeledNonTag(global::NGit.Ref.Storage.PACKED, dstRef.Name, NewObjectId);
			}
			long idx = outer_.reftableDatabase.NextUpdateIndex();
			w.SetMinUpdateIndex(idx).SetMaxUpdateIndex(idx).Begin().WriteRef(newRef);
			ObjectId oldId = OldObjectId;
			if (oldId == null) {
				oldId = ObjectId.ZeroId();
			}
			w.WriteLog(dstRef.Name, idx, RefLogIdent, oldId, NewObjectId, RefLogMessage);
		}

		public override PersonIdent RefLogIdent {
			get {
				PersonIdent who = base.RefLogIdent;
				if (who == null) {
					who = new PersonIdent(Repository);
				}
				return who;
			}
		}

		internal virtual void WriteDelete(ReftableWriter w) {
			global::NGit.Ref newRef = new ObjectIdRef.Unpeeled(global::NGit.Ref.Storage.NEW, dstRef.Name, null);
			long idx = outer_.reftableDatabase.NextUpdateIndex();
			w.SetMinUpdateIndex(idx).SetMaxUpdateIndex(idx).Begin().WriteRef(newRef);
			ObjectId oldId = ObjectId.ZeroId();
			global::NGit.Ref old = outer_.ExactRef(dstRef.Name);
			if (old != null) {
				old = old.Leaf;
				if (old.ObjectId != null) {
					oldId = old.ObjectId;
				}
			}
			w.WriteLog(dstRef.Name, idx, RefLogIdent, oldId, ObjectId.ZeroId(), RefLogMessage);
		}

		protected internal override RefUpdate.Result DoUpdate(RefUpdate.Result desiredResult) {
			if (IsRefLogIncludingResult) {
				SetRefLogMessage(RefLogMessage + ": " + desiredResult.ToString(), false);
			}
			if (!outer_.AddReftable(new FileReftableStack.WriterLambda((a0_) => this.WriteUpdate(a0_)))) {
				return RefUpdate.Result.LOCK_FAILURE;
			}
			return desiredResult;
		}

		protected internal override RefUpdate.Result DoDelete(RefUpdate.Result desiredResult) {
			if (IsRefLogIncludingResult) {
				SetRefLogMessage(RefLogMessage + ": " + desiredResult.ToString(), false);
			}
			if (!outer_.AddReftable(new FileReftableStack.WriterLambda((a0_) => this.WriteDelete(a0_)))) {
				return RefUpdate.Result.LOCK_FAILURE;
			}
			return desiredResult;
		}

		internal virtual void WriteLink(ReftableWriter w) {
			long idx = outer_.reftableDatabase.NextUpdateIndex();
			w.SetMinUpdateIndex(idx).SetMaxUpdateIndex(idx).Begin().WriteRef(dstRef);
			ObjectId beforeId = ObjectId.ZeroId();
			global::NGit.Ref before = outer_.ExactRef(dstRef.Name);
			if (before != null) {
				before = before.Leaf;
				if (before.ObjectId != null) {
					beforeId = before.ObjectId;
				}
			}
			global::NGit.Ref after = dstRef.Leaf;
			ObjectId afterId = ObjectId.ZeroId();
			if (after.ObjectId != null) {
				afterId = after.ObjectId;
			}
			w.WriteLog(dstRef.Name, idx, RefLogIdent, beforeId, afterId, RefLogMessage);
		}

		protected internal override RefUpdate.Result DoLink(string target) {
			if (IsRefLogIncludingResult) {
				SetRefLogMessage(RefLogMessage + ": " + RefUpdate.Result.FORCED.ToString(), false);
			}
			bool exists = outer_.ExactRef(Name) != null;
			dstRef = new SymbolicRef(Name, new ObjectIdRef.Unpeeled(global::NGit.Ref.Storage.NEW, target, null), outer_.reftableDatabase.NextUpdateIndex());
			if (!outer_.AddReftable(new FileReftableStack.WriterLambda((a0_) => this.WriteLink(a0_)))) {
				return RefUpdate.Result.LOCK_FAILURE;
			}
			// XXX unclear if we should support FORCED here. Baseclass says
			// NEW is OK ?
			return exists ? RefUpdate.Result.FORCED : RefUpdate.Result.NEW;
		}

		internal readonly FileReftableDatabase outer_;
	}

	internal static List<Ref> GetRefsForConversion(RefDatabase refDb) {
		List<Ref> refs = new ArrayList<Ref>(refDb.GetRefs());
		// getRefs() omits an unresolved symbolic HEAD. Include it first so
		// reflogs (written in list order) keep "HEAD" before "refs/".
		Ref head = refDb.ExactRef(Constants.HEAD);
		if (head != null && head.IsSymbolic && head.Target.ObjectId == null) {
			refs.Add(0, head);
		}
		return refs;
	}

	private static void WriteConvertTable(Repository repo, ReftableWriter w, bool writeLogs) {
		int size = 0;
		RefDatabase refDb = repo.RefDatabase;
		List<Ref> refs = GetRefsForConversion(refDb);
		if (writeLogs) {
			foreach (Ref r in refs) {
				ReflogReader rlr = refDb.GetReflogReader(r);
				size = JavaMath.Max(rlr.GetReverseEntries().Size(), size);
			}
		}
		// We must use 1 here, nextUpdateIndex() on the empty stack is 1.
		w.SetMinUpdateIndex(1).SetMaxUpdateIndex(size + 1).Begin();
		// The spec says to write the logs in the first table, and put refs in a
		// separate table, but this complicates the compaction (when we can we drop
		// deletions? Can we compact the .log table and the .ref table together?)
		using (RevWalk rw = new RevWalk(repo))
		{
			List<Ref> toWrite = new ArrayList<Ref>(refs.Size());
			foreach (Ref r in refs) {
				toWrite.Add(RefForWrite(rw, r));
			}
			w.SortAndWriteRefs(toWrite);
		}
		if (writeLogs) {
			foreach (Ref r in refs) {
				long idx = size;
				ReflogReader reader = refDb.GetReflogReader(r);
				foreach (ReflogEntry e in reader.GetReverseEntries()) {
					w.WriteLog(r.Name, idx, e.Who, e.OldId, e.NewId, e.Comment);
					idx--;
				}
			}
		}
	}

	private static Ref RefForWrite(RevWalk rw, Ref r) {
		if (r.IsSymbolic) {
			return new SymbolicRef(r.Name, new ObjectIdRef.Unpeeled(Ref.Storage.NEW, r.Target.Name, null));
		}
		ObjectId newId = r.ObjectId;
		RevObject peel = null;
		try {
			RevObject obj = rw.ParseAny(newId);
			if (obj is RevTag) {
				peel = rw.Peel(obj);
			}
		}
		catch (MissingObjectException e) {
			/* ignore this error and copy the dangling object ID into reftable too. */
		}
		if (peel != null) {
			return new ObjectIdRef.PeeledTag(Ref.Storage.PACKED, r.Name, newId, peel.Copy());
		}
		return new ObjectIdRef.PeeledNonTag(Ref.Storage.PACKED, r.Name, newId);
	}

	/*
	 * Convert FileRepository to a FileReftableDatabase
	 *
	 * @param repo
	 *            the repository
	 * @param writeLogs
	 *            whether to write reflogs
	 * @throws IOException
	 *             on IO error
	 */
	public static void ConvertFrom(FileRepository repo, bool writeLogs) {
		File reftableDir = new File(repo.CommonDirectory, Constants.REFTABLE);
		if (!reftableDir.IsDirectory()) {
			reftableDir.Mkdir();
		}
		using (FileReftableStack stack = new FileReftableStack(reftableDir, null, new SupplierLambda<Config>(() => repo.GetConfig())))
		{
			stack.AddReftable(new FileReftableStack.WriterLambda((rw) => WriteConvertTable(repo, rw, writeLogs)));
		}
	}

	internal sealed class ReftableDatabase_1 : global::NGit.Internal.Storage.Reftable.ReftableDatabase {
		internal ReftableDatabase_1(FileReftableDatabase outer_) {
			this.outer_ = outer_;
		}

		public override MergedReftable OpenMergedReftable() {
			return outer_.reftableStack.MergedReftable;
		}

		internal readonly FileReftableDatabase outer_;
	}
}
