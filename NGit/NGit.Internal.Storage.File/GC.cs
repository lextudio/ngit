/*
 * Copyright (C) 2012, Christian Halstrick <christian.halstrick@sap.com>
 * Copyright (C) 2011, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using CancelledException = NGit.Errors.CancelledException;
using CommitGraphWriter = NGit.Internal.Storage.Commitgraph.CommitGraphWriter;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using CoreConfig = NGit.CoreConfig;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using FS = NGit.Util.FS;
using FileMode = NGit.FileMode;
using FileUtils = NGit.Util.FileUtils;
using GcConfig = NGit.GcConfig;
using GitAPIException = NGit.Api.Errors.GitAPIException;
using GitTimeParser = NGit.Util.GitTimeParser;
using GraphCommits = NGit.Internal.Storage.Commitgraph.GraphCommits;
using JGitText = NGit.Internal.JGitText;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ObjectIdSet = NGit.ObjectIdSet;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using ObjectWalk = NGit.Revwalk.ObjectWalk;
using PackConfig = NGit.Storage.Pack.PackConfig;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackRefsCommand = NGit.Api.PackRefsCommand;
using PackWriter = NGit.Internal.Storage.Pack.PackWriter;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using RefDatabase = NGit.RefDatabase;
using ReflogEntry = NGit.ReflogEntry;
using ReflogReader = NGit.ReflogReader;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;
using ShutdownHook = NGit.Internal.Util.ShutdownHook;
using StringUtils = NGit.Util.StringUtils;
using SystemReader = NGit.Util.SystemReader;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkQueue = NGit.Internal.WorkQueue;

/*
 * A garbage collector for git
 * {@link org.eclipse.jgit.internal.storage.file.FileRepository}. Instances of
 * this class are not thread-safe. Don't use the same instance from multiple
 * threads.
 *
 * This class started as a copy of DfsGarbageCollector from Shawn O. Pearce
 * adapted to FileRepositories.
 */
public class GC {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(GC));

	private const string PRUNE_EXPIRE_DEFAULT = "2.weeks.ago";

	//$NON-NLS-1$
	private const string PRUNE_PACK_EXPIRE_DEFAULT = "1.hour.ago";

	//$NON-NLS-1$
	private static readonly Pattern PATTERN_LOOSE_OBJECT = Pattern.Compile("[0-9a-fA-F]{38}");

	//$NON-NLS-1$
	private static readonly Set<PackExt> PARENT_EXTS = Set.Of<PackExt>(PackExt.PACK, PackExt.KEEP);

	private static readonly Set<PackExt> CHILD_EXTS = Set.Of<PackExt>(PackExt.BITMAP_INDEX, PackExt.INDEX, PackExt.REVERSE_INDEX, PackExt.OBJECT_SIZE_INDEX);

	private const int DEFAULT_AUTOPACKLIMIT = 50;

	private const int DEFAULT_AUTOLIMIT = 6700;

	private const bool DEFAULT_WRITE_BLOOM_FILTER = false;

	private const bool DEFAULT_WRITE_COMMIT_GRAPH = false;

	private static volatile ExecutorService executor;

	/*
	 * Set the executor for running auto-gc in the background. If no executor is
	 * set JGit's own WorkQueue will be used.
	 *
	 * @param e
	 *            the executor to be used for running auto-gc
	 */
	public static void SetExecutor(ExecutorService e) {
		executor = e;
	}

	private readonly FileRepository repo;

	private ProgressMonitor pm;

	private Duration expireAge;

	private Instant expire;

	private Duration packExpireAge;

	private Instant packExpire;

	private bool? packKeptObjects;

	private PackConfig pconfig;

	private GcConfig gcConfig;

	/*
	 * the refs which existed during the last call to {@link #repack()}. This is
	 * needed during {@link #prune(Set)} where we can optimize by looking at the
	 * difference between the current refs and the refs which existed during
	 * last {@link #repack()}.
	 */
	private Collection<Ref> lastPackedRefs;

	/*
	 * Holds the starting time of the last repack() execution. This is needed in
	 * prune() to inspect only those reflog entries which have been added since
	 * last repack().
	 */
	private Instant lastRepackTime = Instant.EPOCH;

	/*
	 * Whether gc should do automatic housekeeping
	 */
	private bool automatic;

	/*
	 * Whether to run gc in a background thread
	 */
	private bool background;

	/*
	 * Creates a new garbage collector with default values. An expirationTime of
	 * two weeks and <code>null</code> as progress monitor will be used.
	 *
	 * @param repo
	 *            the repo to work on
	 */
	public GC(FileRepository repo) {
		this.repo = repo;
		this.pconfig = new PackConfig(repo);
		this.pm = NullProgressMonitor.INSTANCE;
		this.gcConfig = repo.GetConfig().Get<GcConfig>(GcConfig.KEY);
	}

	/*
	 * Runs a garbage collector on a
	 * {@link org.eclipse.jgit.internal.storage.file.FileRepository}. It will
	 * <ul>
	 * <li>pack loose references into packed-refs</li>
	 * <li>repack all reachable objects into new pack files and delete the old
	 * pack files</li>
	 * <li>prune all loose objects which are now reachable by packs</li>
	 * </ul>
	 *
	 * If {@link #setAuto(boolean)} was set to {@code true} {@code gc} will
	 * first check whether any housekeeping is required; if not, it exits
	 * without performing any work.
	 *
	 * If {@link #setBackground(boolean)} was set to {@code true}
	 * {@code collectGarbage} will start the gc in the background, and then
	 * return immediately. In this case, errors will not be reported except in
	 * gc.log.
	 *
	 * @return the collection of
	 *         {@link org.eclipse.jgit.internal.storage.file.Pack}'s which are
	 *         newly created
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @throws java.text.ParseException
	 *             If the configuration parameter "gc.pruneexpire" couldn't be
	 *             parsed
	 * @throws GitAPIException
	 *             If packing refs failed
	 */
	public virtual CompletableFuture<Collection<Pack>> Gc() {
		if (!background) {
			return CompletableFuture.CompletedFuture<Collection<Pack>>(DoGc());
		}
		GcLog gcLog = new GcLog(repo);
		if (!gcLog.Lock()) {
			// there is already a background gc running
			return CompletableFuture.CompletedFuture<Collection<Pack>>(Collections.EmptyList<Pack>());
		}
		Supplier<Collection<Pack>> gcTask = new SupplierLambda<Collection<Pack>>(() => {
			try {
				Collection<Pack> newPacks = DoGc();
				if (automatic && TooManyLooseObjects()) {
					string message = JGitText.Get().gcTooManyUnpruned;
					gcLog.Write(message);
					gcLog.Commit();
				}
				return newPacks;
			}
			catch (System.IO.IOException e) {
				try {
					gcLog.Write(e.Message);
					StringWriter sw = new StringWriter();
					e.PrintStackTrace(new PrintWriter(sw));
					gcLog.Write(sw.ToString());
					gcLog.Commit();
				}
				catch (System.IO.IOException e2) {
					e2.AddSuppressed(e);
					LOG.Error(e2.Message, e2);
				}
			}
			catch (ParseException e) {
				try {
					gcLog.Write(e.Message);
					StringWriter sw = new StringWriter();
					e.PrintStackTrace(new PrintWriter(sw));
					gcLog.Write(sw.ToString());
					gcLog.Commit();
				}
				catch (System.IO.IOException e2) {
					e2.AddSuppressed(e);
					LOG.Error(e2.Message, e2);
				}
			}
			catch (GitAPIException e) {
				try {
					gcLog.Write(e.Message);
					StringWriter sw = new StringWriter();
					e.PrintStackTrace(new PrintWriter(sw));
					gcLog.Write(sw.ToString());
					gcLog.Commit();
				}
				catch (System.IO.IOException e2) {
					e2.AddSuppressed(e);
					LOG.Error(e2.Message, e2);
				}
			}
			finally {
				gcLog.Unlock();
			}
			return Collections.EmptyList<Pack>();
		});
		return CompletableFuture.SupplyAsync<Collection<Pack>>(gcTask, Executor());
	}

	private ExecutorService Executor() {
		return (executor != null) ? executor : WorkQueue.GetExecutor();
	}

	/*
	 * Set the gc configuration.
	 *
	 * @param gcConfig
	 *            the gc configuration
	 * @return this instance
	 */
	public virtual GC SetGcConfig(GcConfig gcConfig) {
		this.gcConfig = gcConfig;
		return this;
	}

	private Collection<Pack> DoGc() {
		if (automatic && !NeedGc()) {
			return Collections.EmptyList<Pack>();
		}
		using (GC.PidLock @lock = new GC.PidLock(this))
		{
			if (!@lock.Lock()) {
				return Collections.EmptyList<Pack>();
			}
			pm.Start(6);
			bool packRefs = gcConfig.GetPackRefs() == GcConfig.PackRefsMode.TRUE || (gcConfig.GetPackRefs() == GcConfig.PackRefsMode.NOTBARE && !repo.IsBare());
			if (packRefs) {
				(new PackRefsCommand(repo)).SetProgressMonitor(pm).SetAll(true).Call();
			}
			// TODO: implement reflog_expire(pm, repo);
			Collection<Pack> newPacks = Repack();
			Prune(Collections.EmptySet<ObjectId>());
			// TODO: implement rerere_gc(pm);
			if (ShouldWriteCommitGraphWhenGc()) {
				WriteCommitGraph(RefsToObjectIds(GetAllRefs()));
			}
			return newPacks;
		}
	}

	/*
	 * Loosen objects in a pack file which are not also in the newly-created
	 * pack files.
	 *
	 * @param inserter
	 *            used to insert objects
	 * @param reader
	 *            used to read objects
	 * @param pack
	 *            the pack file to loosen objects for
	 * @param existing
	 *            existing objects
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private void Loosen(ObjectDirectoryInserter inserter, ObjectReader reader, Pack pack, HashSet<ObjectId> existing) {
		foreach (PackIndex.MutableEntry entry in pack) {
			ObjectId oid = entry.ToObjectId();
			if (existing.Contains(oid)) {
				continue;
			}
			existing.Add(oid);
			ObjectLoader loader = reader.Open(oid);
			inserter.Insert(loader.GetType(), loader.GetSize(), loader.OpenStream(), true);
		}
	}

	/*
	 * Delete old pack files. What is 'old' is defined by specifying a set of
	 * old pack files and a set of new pack files. Each pack file contained in
	 * old pack files but not contained in new pack files will be deleted. If
	 * preserveOldPacks is set, keep a copy of the pack file in the preserve
	 * directory. If an expirationDate is set then pack files which are younger
	 * than the expirationDate will not be deleted nor preserved.
	 * <p>
	 * If we're not immediately expiring loose objects, loosen any objects in
	 * the old pack files which aren't in the new pack files.
	 *
	 * @param oldPacks
	 *            old pack files
	 * @param newPacks
	 *            new pack files
	 * @throws ParseException
	 *             if an error occurred during parsing
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private void DeleteOldPacks(Collection<Pack> oldPacks, Collection<Pack> newPacks) {
		HashSet<ObjectId> ids = new HashSet<ObjectId>();
		foreach (Pack pack in newPacks) {
			foreach (PackIndex.MutableEntry entry in pack) {
				ids.Add(entry.ToObjectId());
			}
		}
		ObjectReader reader = repo.NewObjectReader();
		ObjectDirectory dir = repo.GetObjectDatabase();
		ObjectDirectoryInserter inserter = dir.NewInserter();
		bool shouldLoosen = !"now".Equals(GetPruneExpireStr()) && GetExpireDate() < Long.MAX_VALUE;
		PrunePreserved();
		long packExpireDate = GetPackExpireDate();
		List<PackFile> packFilesToPrune = new ArrayList<PackFile>();
		foreach (Pack oldPack in oldPacks) {
			CheckCancelled();
			string oldName = oldPack.GetPackName();
			// check whether an old pack file is also among the list of new
			// pack files. Then we must not delete it.
			foreach (Pack newPack in newPacks) {
				if (oldName.Equals(newPack.GetPackName())) {
					goto oldPackLoop_continue;
				}
			}
			if (!oldPack.ShouldBeKept() && repo.GetFS().LastModifiedInstant(oldPack.GetPackFile()).ToEpochMilli() < packExpireDate) {
				if (shouldLoosen) {
					Loosen(inserter, reader, oldPack, ids);
				}
				oldPack.Close();
				packFilesToPrune.Add(oldPack.GetPackFile());
			}
			oldPackLoop_continue: ;
		}
		packFilesToPrune.ForEach(new ConsumerLambda<PackFile>((a0_) => this.PrunePack(a0_)));
		// close the complete object database. That's my only chance to force
		// rescanning and to detect that certain pack files are now deleted.
		repo.GetObjectDatabase().Close();
	}

	/*
	 * Deletes old pack file, unless 'preserve-oldpacks' is set, in which case
	 * it moves the pack file to the preserved directory
	 *
	 * @param packFile
	 *            the packfile to delete
	 * @param deleteOptions
	 *            delete option flags
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private void RemoveOldPack(PackFile packFile, int deleteOptions) {
		if (!packFile.Exists()) {
			return;
		}
		if (pconfig.IsPreserveOldPacks()) {
			File oldPackDir = repo.GetObjectDatabase().GetPreservedDirectory();
			FileUtils.Mkdir(oldPackDir, true);
			PackFile oldPackFile = packFile.CreatePreservedForDirectory(oldPackDir);
			FileUtils.Rename(packFile, oldPackFile);
		}
		else {
			FileUtils.Delete(packFile, deleteOptions);
		}
	}

	/*
	 * Delete the preserved directory including all pack files within
	 */
	private void PrunePreserved() {
		if (pconfig.IsPrunePreserved()) {
			try {
				FileUtils.Delete(repo.GetObjectDatabase().GetPreservedDirectory(), FileUtils.RECURSIVE | FileUtils.RETRY | FileUtils.SKIP_MISSING);
			}
			catch (System.IO.IOException e) {
				// Deletion of the preserved pack files failed. Silently return.
			}
		}
	}

	/*
	 * Delete files associated with a single pack file. First try to delete the
	 * ".pack" file because on some platforms the ".pack" file may be locked and
	 * can't be deleted. In such a case it is better to detect this early and
	 * give up on deleting files for this packfile. Otherwise we may delete the
	 * ".index" file and when failing to delete the ".pack" file we are left
	 * with a ".pack" file without a ".index" file.
	 *
	 * @param packFile
	 *            the pack file to prune files for
	 */
	private void PrunePack(PackFile packFile) {
		try {
			// Delete the .pack file first and if this fails give up on deleting
			// the other files
			int deleteOptions = FileUtils.RETRY | FileUtils.SKIP_MISSING;
			RemoveOldPack(packFile.Create(PackExt.PACK), deleteOptions);
			// The .pack file has been deleted. Delete as many as the other
			// files as you can.
			deleteOptions |= FileUtils.IGNORE_ERRORS;
			foreach (PackExt ext in PackExt.Values()) {
				if (!PackExt.PACK.Equals(ext)) {
					RemoveOldPack(packFile.Create(ext), deleteOptions);
				}
			}
		}
		catch (System.IO.IOException e) {
			// Deletion of the .pack file failed. Silently return.
		}
	}

	/*
	 * Like "git prune-packed" this method tries to prune all loose objects
	 * which can be found in packs. If certain objects can't be pruned (e.g.
	 * because the filesystem delete operation fails) this is silently ignored.
	 *
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void PrunePacked() {
		ObjectDirectory objdb = repo.GetObjectDatabase();
		Collection<Pack> packs = objdb.GetPacks();
		File objects = repo.GetObjectsDirectory();
		string[] fanout = objects.List();
		if (fanout != null && fanout.Length > 0) {
			pm.BeginTask(JGitText.Get().pruneLoosePackedObjects, fanout.Length);
			try {
				foreach (string d in fanout) {
					CheckCancelled();
					pm.Update(1);
					if (d.Length != 2) {
						continue;
					}
					string[] entries = (new File(objects, d)).List();
					if (entries == null) {
						continue;
					}
					foreach (string e in entries) {
						CheckCancelled();
						if (e.Length != Constants.OBJECT_ID_STRING_LENGTH - 2) {
							continue;
						}
						ObjectId id;
						try {
							id = ObjectId.FromString(d + e);
						}
						catch (System.ArgumentException notAnObject) {
							// ignoring the file that does not represent loose
							// object
							continue;
						}
						bool found = false;
						foreach (Pack p in packs) {
							CheckCancelled();
							if (p.HasObject(id)) {
								found = true;
								break;
							}
						}
						if (found) {
							FileUtils.Delete(objdb.FileFor(id), FileUtils.RETRY | FileUtils.SKIP_MISSING | FileUtils.IGNORE_ERRORS);
						}
					}
				}
			}
			finally {
				pm.EndTask();
			}
		}
	}

	/*
	 * Like "git prune" this method tries to prune all loose objects which are
	 * unreferenced. If certain objects can't be pruned (e.g. because the
	 * filesystem delete operation fails) this is silently ignored.
	 *
	 * @param objectsToKeep
	 *            a set of objects which should explicitly not be pruned
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @throws java.text.ParseException
	 *             If the configuration parameter "gc.pruneexpire" couldn't be
	 *             parsed
	 */
	public virtual void Prune(Set<ObjectId> objectsToKeep) {
		long expireDate = GetExpireDate();
		// Collect all loose objects which are old enough, not referenced from
		// the index and not in objectsToKeep
		Map<ObjectId, File> deletionCandidates = new HashMap<ObjectId, File>();
		Set<ObjectId> indexObjects = null;
		File objects = repo.GetObjectsDirectory();
		string[] fanout = objects.List();
		if (fanout == null || fanout.Length == 0) {
			return;
		}
		pm.BeginTask(JGitText.Get().pruneLooseUnreferencedObjects, fanout.Length);
		try {
			foreach (string d in fanout) {
				CheckCancelled();
				pm.Update(1);
				if (d.Length != 2) {
					continue;
				}
				File dir = new File(objects, d);
				File[] entries = dir.ListFiles();
				if (entries == null || entries.Length == 0) {
					FileUtils.Delete(dir, FileUtils.IGNORE_ERRORS);
					continue;
				}
				foreach (File f in entries) {
					CheckCancelled();
					string fName = f.GetName();
					if (fName.Length != Constants.OBJECT_ID_STRING_LENGTH - 2) {
						continue;
					}
					if (repo.GetFS().LastModifiedInstant(f).ToEpochMilli() >= expireDate) {
						continue;
					}
					try {
						ObjectId id = ObjectId.FromString(d + fName);
						if (objectsToKeep.Contains(id)) {
							continue;
						}
						if (indexObjects == null) {
							indexObjects = ListNonHEADIndexObjects();
						}
						if (indexObjects.Contains(id)) {
							continue;
						}
						deletionCandidates.Put(id, f);
					}
					catch (System.ArgumentException notAnObject) {
						// ignoring the file that does not represent loose
						// object
					}
				}
			}
		}
		finally {
			pm.EndTask();
		}
		if (deletionCandidates.IsEmpty()) {
			return;
		}
		CheckCancelled();
		// From the set of current refs remove all those which have been handled
		// during last repack(). Only those refs will survive which have been
		// added or modified since the last repack. Only these can save existing
		// loose refs from being pruned.
		Collection<Ref> newRefs;
		if (lastPackedRefs == null || lastPackedRefs.IsEmpty()) {
			newRefs = GetAllRefs();
		}
		else {
			Map<string, Ref> last = new HashMap<string, Ref>();
			foreach (Ref r in lastPackedRefs) {
				last.Put(r.GetName(), r);
			}
			newRefs = new ArrayList<Ref>();
			foreach (Ref r in GetAllRefs()) {
				Ref old = last.Get(r.GetName());
				if (!Equals(r, old)) {
					newRefs.Add(r);
				}
			}
		}
		if (!newRefs.IsEmpty()) {
			// There are new/modified refs! Check which loose objects are now
			// referenced by these modified refs (or their reflogentries).
			// Remove these loose objects
			// from the deletionCandidates. When the last candidate is removed
			// leave this method.
			ObjectWalk w = new ObjectWalk(repo);
			try {
				foreach (Ref cr in newRefs) {
					CheckCancelled();
					w.MarkStart(w.ParseAny(cr.GetObjectId()));
				}
				if (lastPackedRefs != null) {
					foreach (Ref lpr in lastPackedRefs) {
						w.MarkUninteresting(w.ParseAny(lpr.GetObjectId()));
					}
				}
				RemoveReferenced(deletionCandidates, w);
			}
			finally {
				w.DoDispose();
			}
		}
		if (deletionCandidates.IsEmpty()) {
			return;
		}
		// Since we have not left the method yet there are still
		// deletionCandidates. Last chance for these objects not to be pruned is
		// that they are referenced by reflog entries. Even refs which currently
		// point to the same object as during last repack() may have
		// additional reflog entries not handled during last repack()
		ObjectWalk w_1 = new ObjectWalk(repo);
		try {
			foreach (Ref ar in GetAllRefs()) {
				foreach (ObjectId id in ListRefLogObjects(ar, lastRepackTime)) {
					CheckCancelled();
					w_1.MarkStart(w_1.ParseAny(id));
				}
			}
			if (lastPackedRefs != null) {
				foreach (Ref lpr in lastPackedRefs) {
					CheckCancelled();
					w_1.MarkUninteresting(w_1.ParseAny(lpr.GetObjectId()));
				}
			}
			RemoveReferenced(deletionCandidates, w_1);
		}
		finally {
			w_1.DoDispose();
		}
		if (deletionCandidates.IsEmpty()) {
			return;
		}
		CheckCancelled();
		// delete all candidates which have survived: these are unreferenced
		// loose objects. Make a last check, though, to avoid deleting objects
		// that could have been referenced while the candidates list was being
		// built (by an incoming push, for example).
		Set<File> touchedFanout = new HashSet<File>();
		foreach (File f in deletionCandidates.Values()) {
			if (f.LastModified() < expireDate) {
				f.Delete();
				touchedFanout.Add(f.GetParentFile());
			}
		}
		foreach (File f in touchedFanout) {
			FileUtils.Delete(f, FileUtils.EMPTY_DIRECTORIES_ONLY | FileUtils.IGNORE_ERRORS);
		}
		repo.GetObjectDatabase().Close();
	}

	private long GetExpireDate() {
		if (expire == null && expireAge == null) {
			string pruneExpireStr = GetPruneExpireStr();
			if (pruneExpireStr == null) {
				pruneExpireStr = PRUNE_EXPIRE_DEFAULT;
			}
			expire = GitTimeParser.ParseInstant(pruneExpireStr);
		}
		if (expireAge != null) {
			return Instant.Now().Minus(expireAge).ToEpochMilli();
		}
		return expire != null ? expire.ToEpochMilli() : Long.MAX_VALUE;
	}

	private string GetPruneExpireStr() {
		return repo.GetConfig().GetString(ConfigConstants.CONFIG_GC_SECTION, null, ConfigConstants.CONFIG_KEY_PRUNEEXPIRE);
	}

	private long GetPackExpireDate() {
		if (packExpire == null && packExpireAge == null) {
			string prunePackExpireStr = repo.GetConfig().GetString(ConfigConstants.CONFIG_GC_SECTION, null, ConfigConstants.CONFIG_KEY_PRUNEPACKEXPIRE);
			if (prunePackExpireStr == null) {
				prunePackExpireStr = PRUNE_PACK_EXPIRE_DEFAULT;
			}
			packExpire = GitTimeParser.ParseInstant(prunePackExpireStr);
		}
		if (packExpireAge != null) {
			return Instant.Now().Minus(packExpireAge).ToEpochMilli();
		}
		return packExpire != null ? packExpire.ToEpochMilli() : Long.MAX_VALUE;
	}

	/*
	 * Get the gc configuration.
	 *
	 * @return the gc configuration.
	 */
	public virtual GcConfig GetGcConfig() {
		return gcConfig;
	}

	/*
	 * Remove all entries from a map which key is the id of an object referenced
	 * by the given ObjectWalk
	 *
	 * @param id2File
	 *            mapping objectIds to files
	 * @param w
	 *            used to walk objects
	 * @throws MissingObjectException
	 *             if an object is missing
	 * @throws IncorrectObjectTypeException
	 *             if an object has an unexpected tyoe
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private void RemoveReferenced(Map<ObjectId, File> id2File, ObjectWalk w) {
		RevObject ro = w.Next();
		while (ro != null) {
			CheckCancelled();
			if (id2File.Remove(ro.GetId()) != null && id2File.IsEmpty()) {
				return;
			}
			ro = w.Next();
		}
		ro = w.NextObject();
		while (ro != null) {
			CheckCancelled();
			if (id2File.Remove(ro.GetId()) != null && id2File.IsEmpty()) {
				return;
			}
			ro = w.NextObject();
		}
	}

	private static bool Equals(Ref r1, Ref r2) {
		if (r1 == null || r2 == null) {
			return false;
		}
		if (r1.IsSymbolic()) {
			return r2.IsSymbolic() && r1.GetTarget().GetName().Equals(r2.GetTarget().GetName());
		}
		return !r2.IsSymbolic() && Objects.Equals(r1.GetObjectId(), r2.GetObjectId());
	}

	/*
	 * Packs all objects which reachable from any of the heads into one pack
	 * file. Additionally all objects which are not reachable from any head but
	 * which are reachable from any of the other refs (e.g. tags), special refs
	 * (e.g. FETCH_HEAD) or index are packed into a separate pack file. Objects
	 * included in pack files which have a .keep file associated are never
	 * repacked. All old pack files which existed before are deleted.
	 *
	 * @return a collection of the newly created pack files
	 * @throws java.io.IOException
	 *             when during reading of refs, index, packfiles, objects,
	 *             reflog-entries or during writing to the packfiles
	 *             {@link java.io.IOException} occurs
	 */
	public virtual Collection<Pack> Repack() {
		Collection<Pack> toBeDeleted = repo.GetObjectDatabase().GetPacks();
		Instant time = SystemReader.GetInstance().Now();
		Collection<Ref> refsBefore = GetAllRefs();
		Set<ObjectId> allHeadsAndTags = new HashSet<ObjectId>();
		Set<ObjectId> allHeads = new HashSet<ObjectId>();
		Set<ObjectId> allTags = new HashSet<ObjectId>();
		Set<ObjectId> nonHeads = new HashSet<ObjectId>();
		Set<ObjectId> tagTargets = new HashSet<ObjectId>();
		Set<ObjectId> indexObjects = ListNonHEADIndexObjects();
		Set<ObjectId> refsToExcludeFromBitmap = repo.GetRefDatabase().GetRefsByPrefix(pconfig.GetBitmapExcludedRefsPrefixes()).Stream().Map<ObjectId>(new FunctionLambda<Ref, ObjectId>((a0_) => a0_.GetObjectId())).Collect<Set<ObjectId>, object>(Collectors.ToSet<ObjectId>());
		foreach (Ref @ref in refsBefore) {
			CheckCancelled();
			nonHeads.AddAll(ListRefLogObjects(@ref, Instant.EPOCH));
			if (@ref.IsSymbolic() || @ref.GetObjectId() == null) {
				continue;
			}
			if (IsHead(@ref)) {
				allHeads.Add(@ref.GetObjectId());
			}
			else if (IsTag(@ref)) {
				allTags.Add(@ref.GetObjectId());
			}
			else {
				nonHeads.Add(@ref.GetObjectId());
			}
			if (@ref.GetPeeledObjectId() != null) {
				tagTargets.Add(@ref.GetPeeledObjectId());
			}
		}
		List<ObjectIdSet> excluded = new ArrayList<ObjectIdSet>();
		foreach (Pack p in repo.GetObjectDatabase().GetPacks()) {
			CheckCancelled();
			if (!ShouldPackKeptObjects() && p.ShouldBeKept()) {
				excluded.Add(p.GetIndex());
			}
		}
		// Don't exclude tags that are also branch tips
		allTags.RemoveAll(allHeads);
		allHeadsAndTags.AddAll(allHeads);
		allHeadsAndTags.AddAll(allTags);
		// Hoist all branch tips and tags earlier in the pack file
		tagTargets.AddAll(allHeadsAndTags);
		nonHeads.AddAll(indexObjects);
		// Combine the GC_REST objects into the GC pack if requested
		if (pconfig.GetSinglePack()) {
			allHeadsAndTags.AddAll(nonHeads);
			nonHeads.Clear();
		}
		List<Pack> ret = new ArrayList<Pack>(2);
		Pack heads = null;
		if (!allHeadsAndTags.IsEmpty()) {
			heads = WritePack(allHeadsAndTags, PackWriter.NONE, allTags, refsToExcludeFromBitmap, tagTargets, excluded, true);
			if (heads != null) {
				ret.Add(heads);
				excluded.Add(0, heads.GetIndex());
			}
		}
		if (!nonHeads.IsEmpty()) {
			Pack rest = WritePack(nonHeads, allHeadsAndTags, PackWriter.NONE, PackWriter.NONE, tagTargets, excluded, false);
			if (rest != null) {
				ret.Add(rest);
			}
		}
		try {
			DeleteOldPacks(toBeDeleted, ret);
		}
		catch (ParseException e) {
			// TODO: the exception has to be wrapped into an IOException because
			// throwing the ParseException directly would break the API, instead
			// we should throw a ConfigInvalidException
			throw new System.IO.IOException(Throwables.TextOf(e), e);
		}
		PrunePacked();
		if (repo.GetRefDatabase() is RefDirectory) {
			// TODO: abstract this more cleanly.
			DeleteEmptyRefsFolders();
		}
		DeleteOrphans();
		DeleteTempPacksIdx();
		lastPackedRefs = refsBefore;
		lastRepackTime = time;
		return ret;
	}

	private Set<ObjectId> RefsToObjectIds(Collection<Ref> refs) {
		Set<ObjectId> objectIds = new HashSet<ObjectId>();
		foreach (Ref @ref in refs) {
			CheckCancelled();
			if (@ref.GetPeeledObjectId() != null) {
				objectIds.Add(@ref.GetPeeledObjectId());
				continue;
			}
			if (@ref.GetObjectId() != null) {
				objectIds.Add(@ref.GetObjectId());
			}
		}
		return objectIds;
	}

	/*
	 * Generate a new commit-graph file when 'core.commitGraph' is true.
	 *
	 * @param wants
	 *            the list of wanted objects, writer walks commits starting at
	 *            these. Must not be {@code null}.
	 * @throws IOException
	 *             if an IO error occurred
	 */
	internal virtual void WriteCommitGraph<T0_>(Set<T0_> wants) where T0_ : ObjectId {
		if (!repo.GetConfig().Get<CoreConfig>(CoreConfig.KEY).EnableCommitGraph()) {
			return;
		}
		if (repo.GetObjectDatabase().GetShallowCommits().Size() > 0) {
			return;
		}
		CheckCancelled();
		if (wants.IsEmpty()) {
			return;
		}
		File tmpFile = null;
		try {
			using (RevWalk walk = new RevWalk(repo))
			{
				CommitGraphWriter writer = new CommitGraphWriter(GraphCommits.FromWalk(pm, wants, walk), ShouldWriteBloomFilter());
				tmpFile = File.CreateTempFile("commit_", PackExt.COMMIT_GRAPH.GetTmpExtension(), repo.GetObjectDatabase().GetInfoDirectory());
				// write the commit-graph to temporary file
				using (FileOutputStream fos = new FileOutputStream(tmpFile))
				{
					writer.Write(pm, fos);
				}
				// rename the temporary file to real file
				File realFile = new File(repo.GetObjectsDirectory(), Constants.INFO_COMMIT_GRAPH);
				FileUtils.Rename(tmpFile, realFile, StandardCopyOption.ATOMIC_MOVE);
			}
		}
		finally {
			if (tmpFile != null && tmpFile.Exists()) {
				tmpFile.Delete();
			}
		}
		DeleteTempCommitGraph();
	}

	private void DeleteTempCommitGraph() {
		Path objectsDir = repo.GetObjectDatabase().GetInfoDirectory().ToPath();
		Instant threshold = Instant.Now().Minus(1, ChronoUnit.DAYS);
		if (!Files.Exists(objectsDir)) {
			return;
		}
		try {
			using (DirectoryStream<Path> stream = Files.NewDirectoryStream(objectsDir, "commit_*_tmp"))
			{
				//$NON-NLS-1$
				stream.ForEach(new ConsumerLambda<Path>((t) => {
					try {
						Instant lastModified = Files.GetLastModifiedTime(t).ToInstant();
						if (lastModified.IsBefore(threshold)) {
							Files.DeleteIfExists(t);
						}
					}
					catch (System.IO.IOException e) {
						LOG.Error(e.Message, e);
					}
				}));
			}
		}
		catch (System.IO.IOException e) {
			LOG.Error(e.Message, e);
		}
	}

	/*
	 * If {@code true}, will rewrite the commit-graph file when gc is run.
	 *
	 * @return true if commit-graph should be written. Default is {@code false}.
	 */
	internal virtual bool ShouldWriteCommitGraphWhenGc() {
		return repo.GetConfig().GetBoolean(ConfigConstants.CONFIG_GC_SECTION, ConfigConstants.CONFIG_KEY_WRITE_COMMIT_GRAPH, DEFAULT_WRITE_COMMIT_GRAPH);
	}

	/*
	 * If {@code true}, generates bloom filter in the commit-graph file.
	 *
	 * @return true if bloom filter should be written. Default is {@code false}.
	 */
	internal virtual bool ShouldWriteBloomFilter() {
		return repo.GetConfig().GetBoolean(ConfigConstants.CONFIG_GC_SECTION, ConfigConstants.CONFIG_KEY_WRITE_CHANGED_PATHS, DEFAULT_WRITE_BLOOM_FILTER);
	}

	private static bool IsHead(Ref @ref) {
		return @ref.GetName().StartsWithOrdinal(Constants.R_HEADS);
	}

	private static bool IsTag(Ref @ref) {
		return @ref.GetName().StartsWithOrdinal(Constants.R_TAGS);
	}

	private void DeleteEmptyRefsFolders() {
		Path refs = repo.GetCommonDirectory().ToPath().Resolve(Constants.R_REFS);
		// Avoid deleting a folder that was created after the threshold so that concurrent
		// operations trying to create a reference are not impacted
		Instant threshold = Instant.Now().Minus(30, ChronoUnit.SECONDS);
		using (Stream<Path> entries = Files.List(refs).Filter(new PredicateLambda<Path>((a0_) => Files.IsDirectory(a0_))))
		{
			Iterator<Path> iterator = entries.Iterator();
			while (iterator.HasNext()) {
				using (Stream<Path> s = Files.List(iterator.Next()))
				{
					s.Filter(new PredicateLambda<Path>((path) => CanBeSafelyDeleted(path, threshold))).ForEach(new ConsumerLambda<Path>((a0_) => this.DeleteDir(a0_)));
				}
			}
		}
	}

	private bool CanBeSafelyDeleted(Path path, Instant threshold) {
		try {
			return Files.GetLastModifiedTime(path).ToInstant().IsBefore(threshold);
		}
		catch (System.IO.IOException e) {
			LOG.Warn(MessageFormat.Format(JGitText.Get().cannotAccessLastModifiedForSafeDeletion, path), e);
			return false;
		}
	}

	private void DeleteDir(Path dir) {
		try {
			using (Stream<Path> dirs = Files.Walk(dir))
			{
				dirs.Filter(new PredicateLambda<Path>((a0_) => this.IsDirectory(a0_))).Sorted(Comparator.ReverseOrder<Path>()).ForEach(new ConsumerLambda<Path>((a0_) => this.Delete(a0_)));
			}
		}
		catch (System.IO.IOException e) {
			LOG.Error(e.Message, e);
		}
	}

	private bool IsDirectory(Path p) {
		return p.ToFile().IsDirectory();
	}

	private void Delete(Path d) {
		try {
			Files.Delete(d);
		}
		catch (DirectoryNotEmptyException e) {
			// Don't log
		}
		catch (System.IO.IOException e) {
			LOG.Error(MessageFormat.Format(JGitText.Get().cannotDeleteFile, d), e);
		}
	}

	private static Optional<PackFile> ToPackFileWithValidExt(Path packFilePath) {
		try {
			PackFile packFile = new PackFile(packFilePath.ToFile());
			if (packFile.GetPackExt() == null) {
				return Optional.Empty<PackFile>();
			}
			return Optional.Of<PackFile>(packFile);
		}
		catch (System.ArgumentException e) {
			return Optional.Empty<PackFile>();
		}
	}

	/*
	 * Deletes orphans
	 * <p>
	 * A file is considered an orphan if it is some type of index file, but
	 * there is not a corresponding pack or keep file present in the directory.
	 * </p>
	 */
	private void DeleteOrphans() {
		Path packDir = repo.GetObjectDatabase().GetPackDirectory().ToPath();
		List<PackFile> childFiles;
		Set<string> seenParentIds = new HashSet<string>();
		try {
			using (Stream<Path> files = Files.List(packDir))
			{
				childFiles = files.Map<Optional<PackFile>>(new FunctionLambda<Path, Optional<PackFile>>((a0_) => ToPackFileWithValidExt(a0_))).Filter(new PredicateLambda<Optional<PackFile>>((a0_) => a0_.IsPresent())).Map<PackFile>(new FunctionLambda<Optional<PackFile>, PackFile>((a0_) => a0_.Get())).Filter(new PredicateLambda<PackFile>((packFile) => {
					PackExt ext = packFile.GetPackExt();
					if (PARENT_EXTS.Contains(ext)) {
						seenParentIds.Add(packFile.GetId());
						return false;
					}
					return CHILD_EXTS.Contains(ext);
				})).Collect<List<PackFile>, object>(Collectors.ToList<PackFile>());
			}
		}
		catch (System.IO.IOException e) {
			LOG.Error(e.Message, e);
			return;
		}
		foreach (PackFile child in childFiles) {
			if (!seenParentIds.Contains(child.GetId())) {
				try {
					FileUtils.Delete(child, FileUtils.RETRY | FileUtils.SKIP_MISSING);
					LOG.Warn(JGitText.Get().deletedOrphanInPackDir, child);
				}
				catch (System.IO.IOException e) {
					LOG.Error(e.Message, e);
				}
			}
		}
	}

	private void DeleteTempPacksIdx() {
		Path packDir = repo.GetObjectDatabase().GetPackDirectory().ToPath();
		Instant threshold = Instant.Now().Minus(1, ChronoUnit.DAYS);
		if (!Files.Exists(packDir)) {
			return;
		}
		try {
			using (DirectoryStream<Path> stream = Files.NewDirectoryStream(packDir, "gc_*_tmp"))
			{
				//$NON-NLS-1$
				stream.ForEach(new ConsumerLambda<Path>((t) => {
					try {
						Instant lastModified = Files.GetLastModifiedTime(t).ToInstant();
						if (lastModified.IsBefore(threshold)) {
							Files.DeleteIfExists(t);
						}
					}
					catch (System.IO.IOException e) {
						LOG.Error(e.Message, e);
					}
				}));
			}
		}
		catch (System.IO.IOException e) {
			LOG.Error(e.Message, e);
		}
	}

	/*
	 * @param ref
	 *            the ref which log should be inspected
	 * @param minTime
	 *            only reflog entries equal or younger than this time are
	 *            processed
	 * @return the {@link ObjectId}s contained in the reflog
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private Set<ObjectId> ListRefLogObjects(Ref @ref, Instant minTime) {
		ReflogReader reflogReader = repo.GetRefDatabase().GetReflogReader(@ref);
		List<ReflogEntry> rlEntries = reflogReader.GetReverseEntries();
		if (rlEntries == null || rlEntries.IsEmpty()) {
			return Collections.EmptySet<ObjectId>();
		}
		Set<ObjectId> ret = new HashSet<ObjectId>();
		foreach (ReflogEntry e in rlEntries) {
			if (e.GetWho().GetWhenAsInstant().IsBefore(minTime)) {
				break;
			}
			ObjectId newId = e.GetNewId();
			if (newId != null && !ObjectId.ZeroId().Equals(newId)) {
				ret.Add(newId);
			}
			ObjectId oldId = e.GetOldId();
			if (oldId != null && !ObjectId.ZeroId().Equals(oldId)) {
				ret.Add(oldId);
			}
		}
		return ret;
	}

	/*
	 * Returns a collection of all refs and additional refs.
	 *
	 * Additional refs which don't start with "refs/" are not returned because
	 * they should not save objects from being garbage collected. Examples for
	 * such references are ORIG_HEAD, MERGE_HEAD, FETCH_HEAD and
	 * CHERRY_PICK_HEAD.
	 *
	 * @return a collection of refs pointing to live objects.
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private Collection<Ref> GetAllRefs() {
		RefDatabase refdb = repo.GetRefDatabase();
		Collection<Ref> refs = refdb.GetRefs();
		List<Ref> addl = refdb.GetAdditionalRefs();
		if (!addl.IsEmpty()) {
			List<Ref> all = new ArrayList<Ref>(refs.Size() + addl.Size());
			all.AddAll(refs);
			// add additional refs which start with refs/
			foreach (Ref r in addl) {
				CheckCancelled();
				if (r.GetName().StartsWithOrdinal(Constants.R_REFS)) {
					all.Add(r);
				}
			}
			return all;
		}
		return refs;
	}

	/*
	 * Return a list of those objects in the index which differ from whats in
	 * HEAD
	 *
	 * @return a set of ObjectIds of changed objects in the index
	 * @throws IOException
	 *             if an IO error occurred
	 * @throws CorruptObjectException
	 *             if an object is corrupt
	 * @throws NoWorkTreeException
	 *             if the repository has no working directory
	 */
	private Set<ObjectId> ListNonHEADIndexObjects() {
		if (repo.IsBare()) {
			return Collections.EmptySet<ObjectId>();
		}
		using (TreeWalk treeWalk = new TreeWalk(repo))
		{
			treeWalk.AddTree(new DirCacheIterator(repo.ReadDirCache()));
			ObjectId headID = repo.Resolve(Constants.HEAD);
			if (headID != null) {
				using (RevWalk revWalk = new RevWalk(repo))
				{
					treeWalk.AddTree(revWalk.ParseTree(headID));
				}
			}
			treeWalk.SetFilter(TreeFilter.ANY_DIFF);
			treeWalk.SetRecursive(true);
			Set<ObjectId> ret = new HashSet<ObjectId>();
			while (treeWalk.Next()) {
				CheckCancelled();
				ObjectId objectId = treeWalk.GetObjectId(0);
				switch (treeWalk.GetRawMode(0) & FileMode.TYPE_MASK) {
				case FileMode.TYPE_MISSING:
				case FileMode.TYPE_GITLINK:
					continue;
				case FileMode.TYPE_TREE:
				case FileMode.TYPE_FILE:
				case FileMode.TYPE_SYMLINK:
					ret.Add(objectId);
					continue;
				default:
					throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().corruptObjectInvalidMode3, Strings.Format("%o", Integer.ValueOf(treeWalk.GetRawMode(0))), (objectId == null) ? "null" : objectId.Name(), treeWalk.GetPathString(), repo.GetIndexFile()));
				}
			}
			return ret;
		}
	}

	private Pack WritePack<T0_, T1_>(Set<T0_> want, Set<T1_> have, Set<ObjectId> tags, Set<ObjectId> excludedRefsTips, Set<ObjectId> tagTargets, List<ObjectIdSet> excludeObjects, bool createBitmap) where T0_ : ObjectId where T1_ : ObjectId {
		CheckCancelled();
		File tmpPack = null;
		Map<PackExt, File> tmpExts = new TreeMap<PackExt, File>(new ComparatorLambda<PackExt>((o1, o2) => {
			// INDEX entries must be returned last, so the pack
			// scanner does pick up the new pack until all the
			// PackExt entries have been written.
			if (o1 == o2) {
				return 0;
			}
			if (o1 == PackExt.INDEX) {
				return 1;
			}
			if (o2 == PackExt.INDEX) {
				return -1;
			}
			return Integer.Signum(o1.GetHashCode() - o2.GetHashCode());
		}));
		try {
			using (PackWriter pw = new PackWriter(pconfig, repo.NewObjectReader()))
			{
				// prepare the PackWriter
				pw.SetDeltaBaseAsOffset(true);
				pw.SetReuseDeltaCommits(false);
				if (tagTargets != null) {
					pw.SetTagTargets(tagTargets);
				}
				if (excludeObjects != null) {
					foreach (ObjectIdSet idx in excludeObjects) {
						pw.ExcludeObjects(idx);
					}
				}
				pw.SetCreateBitmaps(createBitmap);
				pw.PreparePack(pm, want, have, PackWriter.NONE, Union(tags, excludedRefsTips));
				if (pw.GetObjectCount() == 0) {
					return null;
				}
				CheckCancelled();
				// create temporary files
				ObjectId id = pw.ComputeName();
				File packdir = repo.GetObjectDatabase().GetPackDirectory();
				packdir.Mkdirs();
				tmpPack = File.CreateTempFile("gc_", PackExt.PACK.GetTmpExtension(), packdir);
				string tmpBase = tmpPack.GetName().SubstringTo(0, tmpPack.GetName().LastIndexOfOrdinal('.'));
				File tmpIdx = new File(packdir, tmpBase + PackExt.INDEX.GetTmpExtension());
				tmpExts.Put(PackExt.INDEX, tmpIdx);
				if (!tmpIdx.CreateNewFile()) {
					throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotCreateIndexfile, tmpIdx.GetPath()));
				}
				// write the packfile
				using (FileOutputStream fos = new FileOutputStream(tmpPack))
				using (FileChannel channel = fos.GetChannel())
				using (OutputStream channelStream = Channels.NewOutputStream(channel))
				{
					pw.WritePack(pm, pm, channelStream);
					channel.Force(true);
				}
				// write the packindex
				using (FileOutputStream fos = new FileOutputStream(tmpIdx))
				using (FileChannel idxChannel = fos.GetChannel())
				using (OutputStream idxStream = Channels.NewOutputStream(idxChannel))
				{
					pw.WriteIndex(idxStream);
					idxChannel.Force(true);
				}
				if (pw.IsReverseIndexEnabled()) {
					File tmpReverseIndexFile = new File(packdir, tmpBase + PackExt.REVERSE_INDEX.GetTmpExtension());
					tmpExts.Put(PackExt.REVERSE_INDEX, tmpReverseIndexFile);
					if (!tmpReverseIndexFile.CreateNewFile()) {
						throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotCreateIndexfile, tmpReverseIndexFile.GetPath()));
					}
					using (FileOutputStream fos = new FileOutputStream(tmpReverseIndexFile))
					using (FileChannel channel = fos.GetChannel())
					using (OutputStream stream = Channels.NewOutputStream(channel))
					{
						pw.WriteReverseIndex(stream);
						channel.Force(true);
					}
				}
				// write the object size
				if (pconfig.IsWriteObjSizeIndex()) {
					File tmpSizeIdx = new File(packdir, tmpBase + ".objsize_tmp");
					//$NON-NLS-1$
					tmpExts.Put(PackExt.OBJECT_SIZE_INDEX, tmpSizeIdx);
					using (FileOutputStream fos = new FileOutputStream(tmpSizeIdx))
					using (FileChannel idxChannel = fos.GetChannel())
					using (OutputStream idxStream = Channels.NewOutputStream(idxChannel))
					{
						pw.WriteObjectSizeIndex(idxStream);
						idxChannel.Force(true);
					}
				}
				if (pw.PrepareBitmapIndex(pm)) {
					File tmpBitmapIdx = new File(packdir, tmpBase + PackExt.BITMAP_INDEX.GetTmpExtension());
					tmpExts.Put(PackExt.BITMAP_INDEX, tmpBitmapIdx);
					if (!tmpBitmapIdx.CreateNewFile()) {
						throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotCreateIndexfile, tmpBitmapIdx.GetPath()));
					}
					using (FileOutputStream fos = new FileOutputStream(tmpBitmapIdx))
					using (FileChannel idxChannel = fos.GetChannel())
					using (OutputStream idxStream = Channels.NewOutputStream(idxChannel))
					{
						pw.WriteBitmapIndex(new PackBitmapIndexWriterV1(idxStream));
						idxChannel.Force(true);
					}
				}
				// rename the temporary files to real files
				File packDir = repo.GetObjectDatabase().GetPackDirectory();
				PackFile realPack = new PackFile(packDir, id, PackExt.PACK);
				repo.GetObjectDatabase().CloseAllPackHandles(realPack);
				tmpPack.SetReadOnly();
				FileUtils.Rename(tmpPack, realPack, StandardCopyOption.ATOMIC_MOVE);
				foreach (Map.Entry<PackExt, File> tmpEntry in tmpExts.EntrySet()) {
					File tmpExt = tmpEntry.GetValue();
					tmpExt.SetReadOnly();
					PackFile realExt = new PackFile(packDir, id, tmpEntry.GetKey());
					try {
						FileUtils.Rename(tmpExt, realExt, StandardCopyOption.ATOMIC_MOVE);
					}
					catch (System.IO.IOException e) {
						File newExt = new File(realExt.GetParentFile(), realExt.GetName() + ".new");
						//$NON-NLS-1$
						try {
							FileUtils.Rename(tmpExt, newExt, StandardCopyOption.ATOMIC_MOVE);
						}
						catch (System.IO.IOException e2) {
							newExt = tmpExt;
							e = e2;
						}
						throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().panicCantRenameIndexFile, newExt, realExt), e);
					}
				}
				bool interrupted = false;
				try {
					FileSnapshot snapshot = FileSnapshot.Save(realPack);
					if (pconfig.DoWaitPreventRacyPack(snapshot.Size())) {
						snapshot.WaitUntilNotRacy();
					}
				}
				catch (System.Threading.ThreadInterruptedException e) {
					interrupted = true;
				}
				try {
					return repo.GetObjectDatabase().OpenPack(realPack);
				}
				finally {
					if (interrupted) {
						// Re-set interrupted flag
						Thread.CurrentThread().Interrupt();
					}
				}
			}
		}
		finally {
			if (tmpPack != null && tmpPack.Exists()) {
				tmpPack.Delete();
			}
			foreach (File tmpExt in tmpExts.Values()) {
				if (tmpExt.Exists()) {
					tmpExt.Delete();
				}
			}
		}
	}

	private Set<ObjectId> Union(Set<ObjectId> tags, Set<ObjectId> excludedRefsHeadsTips) {
		HashSet<ObjectId> unionSet = new HashSet<ObjectId>(tags.Size() + excludedRefsHeadsTips.Size());
		unionSet.AddAll(tags);
		unionSet.AddAll(excludedRefsHeadsTips);
		return unionSet;
	}

	private void CheckCancelled() {
		if (pm.IsCancelled() || Thread.CurrentThread().IsInterrupted()) {
			throw new CancelledException(JGitText.Get().operationCanceled);
		}
	}

	/*
	 * Define whether to include objects in `.keep` files when repacking.
	 *
	 * @param packKeptObjects Whether to include objects in `.keep` files when repacking.
	 */
	public virtual void SetPackKeptObjects(bool packKeptObjects) {
		this.packKeptObjects = Boolean.ValueOf(packKeptObjects);
	}

	private bool ShouldPackKeptObjects() {
		return Optional.OfNullable<bool?>(packKeptObjects).OrElse(pconfig.IsPackKeptObjects()).Value;
	}

	/*
	 * A class holding statistical data for a FileRepository regarding how many
	 * objects are stored as loose or packed objects
	 */
	public class RepoStatistics {
		/*
		 * The number of objects stored in pack files. If the same object is
		 * stored in multiple pack files then it is counted as often as it
		 * occurs in pack files.
		 */
		public long numberOfPackedObjects;

		/*
		 * The number of pack files
		 */
		public long numberOfPackFiles;

		/*
		 * The number of pack files that were created since the last bitmap
		 * generation.
		 */
		public long numberOfPackFilesSinceBitmap;

		/*
		 * The number of objects stored in pack files and as loose object
		 * created after the last bitmap generation.
		 */
		public long numberOfObjectsSinceBitmap;

		/*
		 * The number of objects stored as loose objects.
		 */
		public long numberOfLooseObjects;

		/*
		 * The sum of the sizes of all files used to persist loose objects.
		 */
		public long sizeOfLooseObjects;

		/*
		 * The sum of the sizes of all pack files.
		 */
		public long sizeOfPackedObjects;

		/*
		 * The number of loose refs.
		 */
		public long numberOfLooseRefs;

		/*
		 * The number of refs stored in pack files.
		 */
		public long numberOfPackedRefs;

		/*
		 * The number of bitmaps in the bitmap indices.
		 */
		public long numberOfBitmaps;

		/*
		 * The number of objects in the size-index of the packs
		 */
		public long numberOfSizeIndexedObjects;

		public override string ToString() {
			StringBuilder b = new StringBuilder();
			b.Append("numberOfPackedObjects=").Append(numberOfPackedObjects);
			//$NON-NLS-1$
			b.Append(", numberOfPackFiles=").Append(numberOfPackFiles);
			//$NON-NLS-1$
			b.Append(", numberOfPackFilesSinceBitmap=").Append(numberOfPackFilesSinceBitmap);
			b.Append(", numberOfObjectsSinceBitmap=").Append(numberOfObjectsSinceBitmap);
			b.Append(", numberOfLooseObjects=").Append(numberOfLooseObjects);
			//$NON-NLS-1$
			b.Append(", numberOfLooseRefs=").Append(numberOfLooseRefs);
			//$NON-NLS-1$
			b.Append(", numberOfPackedRefs=").Append(numberOfPackedRefs);
			//$NON-NLS-1$
			b.Append(", sizeOfLooseObjects=").Append(sizeOfLooseObjects);
			//$NON-NLS-1$
			b.Append(", sizeOfPackedObjects=").Append(sizeOfPackedObjects);
			//$NON-NLS-1$
			b.Append(", numberOfBitmaps=").Append(numberOfBitmaps);
			//$NON-NLS-1$
			b.Append(", numberOfSizeIndexedObjects=").Append(numberOfSizeIndexedObjects);
			return b.ToString();
		}
	}

	/*
	 * Returns information about objects and pack files for a FileRepository.
	 *
	 * @return information about objects and pack files for a FileRepository
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual GC.RepoStatistics GetStatistics() {
		GC.RepoStatistics ret = new GC.RepoStatistics();
		Collection<Pack> packs = repo.GetObjectDatabase().GetPacks();
		long latestBitmapTime = 0L;
		foreach (Pack p in packs) {
			long packedObjects = p.GetIndex().GetObjectCount();
			ret.numberOfPackedObjects += packedObjects;
			ret.numberOfPackFiles++;
			ret.sizeOfPackedObjects += p.GetPackFile().Length();
			ret.numberOfSizeIndexedObjects += p.GetObjectSizeIndexCount();
			if (p.GetBitmapIndex() != null) {
				ret.numberOfBitmaps += p.GetBitmapIndex().GetBitmapCount();
				if (latestBitmapTime == 0L) {
					latestBitmapTime = p.GetFileSnapshot().LastModifiedInstant().ToEpochMilli();
				}
			}
			else if (latestBitmapTime == 0L) {
				ret.numberOfPackFilesSinceBitmap++;
				ret.numberOfObjectsSinceBitmap += packedObjects;
			}
		}
		File objDir = repo.GetObjectsDirectory();
		string[] fanout = objDir.List();
		if (fanout != null && fanout.Length > 0) {
			foreach (string d in fanout) {
				if (d.Length != 2) {
					continue;
				}
				File[] entries = (new File(objDir, d)).ListFiles();
				if (entries == null) {
					continue;
				}
				foreach (File f in entries) {
					if (f.GetName().Length != Constants.OBJECT_ID_STRING_LENGTH - 2) {
						continue;
					}
					ret.numberOfLooseObjects++;
					ret.sizeOfLooseObjects += f.Length();
					if (f.LastModified() > latestBitmapTime) {
						ret.numberOfObjectsSinceBitmap++;
					}
				}
			}
		}
		RefDatabase refDb = repo.GetRefDatabase();
		foreach (Ref r in refDb.GetRefs()) {
			Ref.Storage storage = r.GetStorage();
			if (storage == Ref.Storage.LOOSE || storage == Ref.Storage.LOOSE_PACKED) {
				ret.numberOfLooseRefs++;
			}
			if (storage == Ref.Storage.PACKED || storage == Ref.Storage.LOOSE_PACKED) {
				ret.numberOfPackedRefs++;
			}
		}
		return ret;
	}

	/*
	 * Set the progress monitor used for garbage collection methods.
	 *
	 * @param pm a {@link org.eclipse.jgit.lib.ProgressMonitor} object.
	 * @return this
	 */
	public virtual GC SetProgressMonitor(ProgressMonitor pm) {
		this.pm = (pm == null) ? NullProgressMonitor.INSTANCE : pm;
		return this;
	}

	/*
	 * During gc() or prune() each unreferenced, loose object which has been
	 * created or modified in the last <code>expireAgeMillis</code> milliseconds
	 * will not be pruned. Only older objects may be pruned. If set to 0 then
	 * every object is a candidate for pruning.
	 *
	 * @param expireAgeMillis
	 *            minimal age of objects to be pruned in milliseconds.
	 * @deprecated use {@link #setExpireAge(Duration)} instead
	 */
	public virtual void SetExpireAgeMillis(long expireAgeMillis) {
		this.expireAge = expireAgeMillis < 0 ? null : Duration.OfMillis(expireAgeMillis);
		expire = null;
	}

	/*
	 * During gc() or prune() each unreferenced, loose object which has been
	 * created or modified within the last <code>expireAge</code> duration will
	 * not be pruned. Only older objects may be pruned. If set to
	 * {@link Duration#ZERO} then every object is a candidate for pruning.
	 *
	 * @param expireAge
	 *            minimal age of objects to be pruned, or {@code null} to reset
	 *            to the configured default
	 * @since 8.0
	 */
	public virtual void SetExpireAge(Duration expireAge) {
		this.expireAge = expireAge;
		expire = null;
	}

	/*
	 * During gc() or prune() packfiles which are created or modified in the
	 * last <code>packExpireAgeMillis</code> milliseconds will not be deleted.
	 * Only older packfiles may be deleted. If set to 0 then every packfile is a
	 * candidate for deletion.
	 *
	 * @param packExpireAgeMillis
	 *            minimal age of packfiles to be deleted in milliseconds.
	 * @deprecated use {@link #setPackExpireAge(Duration)} instead
	 */
	public virtual void SetPackExpireAgeMillis(long packExpireAgeMillis) {
		this.packExpireAge = packExpireAgeMillis < 0 ? null : Duration.OfMillis(packExpireAgeMillis);
		packExpire = null;
	}

	/*
	 * During gc() or prune() packfiles which are created or modified within the
	 * last <code>packExpireAge</code> duration will not be deleted. Only older
	 * packfiles may be deleted. If set to {@link Duration#ZERO} then every
	 * packfile is a candidate for deletion.
	 *
	 * @param packExpireAge
	 *            minimal age of packfiles to be deleted, or {@code null} to
	 *            reset to the configured default
	 * @since 8.0
	 */
	public virtual void SetPackExpireAge(Duration packExpireAge) {
		this.packExpireAge = packExpireAge;
		packExpire = null;
	}

	/*
	 * Set the PackConfig used when (re-)writing packfiles. This allows to
	 * influence how packs are written and to implement something similar to
	 * "git gc --aggressive"
	 *
	 * @param pconfig
	 *            the {@link org.eclipse.jgit.storage.pack.PackConfig} used when
	 *            writing packs
	 */
	public virtual void SetPackConfig(PackConfig pconfig) {
		this.pconfig = pconfig;
	}

	/*
	 * During gc() or prune() each unreferenced, loose object which has been
	 * created or modified after or at <code>expire</code> will not be pruned.
	 * Only older objects may be pruned. If set to null then every object is a
	 * candidate for pruning.
	 *
	 * @param expire
	 *            instant in time which defines object expiration objects with
	 *            modification time before this instant are expired objects with
	 *            modification time newer or equal to this instant are not
	 *            expired
	 * @deprecated use {@link #setExpire(Instant)} instead
	 */
	public virtual void SetExpire(Date expire) {
		this.expire = expire.ToInstant();
		expireAge = null;
	}

	/*
	 * During gc() or prune() each unreferenced, loose object which has been
	 * created or modified after or at <code>expire</code> will not be pruned.
	 * Only older objects may be pruned. If set to null then every object is a
	 * candidate for pruning.
	 *
	 * @param expire
	 *            instant in time which defines object expiration objects with
	 *            modification time before this instant are expired objects with
	 *            modification time newer or equal to this instant are not
	 *            expired
	 */
	public virtual void SetExpire(Instant expire) {
		this.expire = expire;
		expireAge = null;
	}

	/*
	 * During gc() or prune() packfiles which are created or modified after or
	 * at <code>packExpire</code> will not be deleted. Only older packfiles may
	 * be deleted. If set to null then every packfile is a candidate for
	 * deletion.
	 *
	 * @param packExpire
	 *            instant in time which defines packfile expiration
	 * @deprecated use {@link #setPackExpire(Instant)} instead
	 */
	public virtual void SetPackExpire(Date packExpire) {
		this.packExpire = packExpire.ToInstant();
		packExpireAge = null;
	}

	/*
	 * During gc() or prune() packfiles which are created or modified after or
	 * at <code>packExpire</code> will not be deleted. Only older packfiles may
	 * be deleted. If set to null then every packfile is a candidate for
	 * deletion.
	 *
	 * @param packExpire
	 *            instant in time which defines packfile expiration
	 */
	public virtual void SetPackExpire(Instant packExpire) {
		this.packExpire = packExpire;
		packExpireAge = null;
	}

	/*
	 * Set the {@code gc --auto} option.
	 *
	 * With this option, gc checks whether any housekeeping is required; if not,
	 * it exits without performing any work. Some JGit commands run
	 * {@code gc --auto} after performing operations that could create many
	 * loose objects.
	 * <p>
	 * Housekeeping is required if there are too many loose objects or too many
	 * packs in the repository. If the number of loose objects exceeds the value
	 * of the gc.auto option JGit GC consolidates all existing packs into a
	 * single pack (equivalent to {@code -A} option), whereas git-core would
	 * combine all loose objects into a single pack using {@code repack -d -l}.
	 * Setting the value of {@code gc.auto} to 0 disables automatic packing of
	 * loose objects.
	 * <p>
	 * If the number of packs exceeds the value of {@code gc.autoPackLimit},
	 * then existing packs (except those marked with a .keep file) are
	 * consolidated into a single pack by using the {@code -A} option of repack.
	 * Setting {@code gc.autoPackLimit} to 0 disables automatic consolidation of
	 * packs.
	 * <p>
	 * Like git the following jgit commands run auto gc:
	 * <ul>
	 * <li>fetch</li>
	 * <li>merge</li>
	 * <li>rebase</li>
	 * <li>receive-pack</li>
	 * </ul>
	 * The auto gc for receive-pack can be suppressed by setting the config
	 * option {@code receive.autogc = false}
	 *
	 * @param auto
	 *            defines whether gc should do automatic housekeeping
	 */
	public virtual void SetAuto(bool auto) {
		this.automatic = auto;
	}

	/*
	 * @param background
	 *            whether to run the gc in a background thread.
	 */
	internal virtual void SetBackground(bool background) {
		this.background = background;
	}

	private bool NeedGc() {
		if (TooManyPacks()) {
			AddRepackAllOption();
		}
		else {
			return TooManyLooseObjects();
		}
		// TODO run pre-auto-gc hook, if it fails return false
		return true;
	}

	private void AddRepackAllOption() {
		// TODO: if JGit GC is enhanced to support repack's option -l this
		// method needs to be implemented
	}

	/*
	 * Whether number of packs exceeds gc.autopacklimit
	 *
	 * @return {@code true} if number of packs &gt; gc.autopacklimit (default
	 *         50)
	 */
	internal virtual bool TooManyPacks() {
		int autopacklimit = repo.GetConfig().GetInt(ConfigConstants.CONFIG_GC_SECTION, ConfigConstants.CONFIG_KEY_AUTOPACKLIMIT, DEFAULT_AUTOPACKLIMIT);
		if (autopacklimit <= 0) {
			return false;
		}
		// JGit always creates two packfiles, one for the objects reachable from
		// branches, and another one for the rest
		return repo.GetObjectDatabase().GetPacks().Size() > (autopacklimit + 1);
	}

	/*
	 * Quickly estimate number of loose objects, SHA1 is distributed evenly so
	 * counting objects in one directory (bucket 17) is sufficient
	 *
	 * @return {@code true} if number of loose objects &gt; gc.auto (default
	 *         6700)
	 */
	internal virtual bool TooManyLooseObjects() {
		int auto = GetLooseObjectLimit();
		if (auto <= 0) {
			return false;
		}
		int n = 0;
		int threshold = (auto + 255) / 256;
		Path dir = repo.GetObjectsDirectory().ToPath().Resolve("17");
		//$NON-NLS-1$
		if (!dir.ToFile().Exists()) {
			return false;
		}
		try {
			using (DirectoryStream<Path> stream = Files.NewDirectoryStream(dir, new DirectoryStream.FilterLambda<Path>((file) => {
				Path fileName = file.GetFileName();
				return file.ToFile().IsFile() && fileName != null && PATTERN_LOOSE_OBJECT.Matcher(Strings.Chars(fileName.ToString())).Matches();
			})))
			{
				for (Iterator<Path> iter = stream.Iterator(); iter.HasNext(); iter.Next()) {
					if (++n > threshold) {
						return true;
					}
				}
			}
		}
		catch (System.IO.IOException e) {
			LOG.Error(e.Message, e);
		}
		return false;
	}

	private int GetLooseObjectLimit() {
		return repo.GetConfig().GetInt(ConfigConstants.CONFIG_GC_SECTION, ConfigConstants.CONFIG_KEY_AUTO, DEFAULT_AUTOLIMIT);
	}

	internal class PidLock : AutoCloseable {
		internal const string GC_PID = "gc.pid";

		//$NON-NLS-1$
		internal readonly Path pidFile;

		internal FS.LockToken token;

		internal FileLock @lock;

		internal RandomAccessFile f;

		internal FileChannel channel;

		internal ShutdownHook.Listener shutdownListener;

		internal PidLock(GC outer_) {
			this.outer_ = outer_;
			Init_();
			pidFile = outer_.repo.GetDirectory().ToPath().Resolve(GC_PID);
		}

		internal virtual bool Lock() {
			if (Files.Exists(pidFile)) {
				Instant mtime = FS.DETECTED.LastModifiedInstant(pidFile.ToFile());
				Instant twelveHoursAgo = Instant.Now().Minus(12, ChronoUnit.HOURS);
				if (mtime.CompareTo(twelveHoursAgo) > 0) {
					GcAlreadyRunning();
					return false;
				}
				LOG.Warn(MessageFormat.Format(JGitText.Get().stalePidLock, pidFile, mtime));
			}
			try {
				token = FS.DETECTED.CreateNewFileAtomic(pidFile.ToFile());
				f = new RandomAccessFile(pidFile.ToFile(), "rw");
				//$NON-NLS-1$
				channel = f.GetChannel();
				@lock = channel.TryLock();
				if (@lock == null || !@lock.IsValid()) {
					GcAlreadyRunning();
					return false;
				}
				channel.Write(ByteBuffer.Wrap(GetProcDesc().GetBytes(StandardCharsets.UTF_8)));
				ShutdownHook.INSTANCE.Register(shutdownListener);
			}
			catch (System.IO.IOException e) {
				try {
					FailedToLock();
				}
				catch (System.Exception e1) when (!Sharpen.Throwables.IsError(e1)) {
					LOG.Error(MessageFormat.Format(JGitText.Get().closePidLockFailed, pidFile), e1);
				}
				throw e;
			}
			catch (OverlappingFileLockException e) {
				try {
					FailedToLock();
				}
				catch (System.Exception e1) when (!Sharpen.Throwables.IsError(e1)) {
					LOG.Error(MessageFormat.Format(JGitText.Get().closePidLockFailed, pidFile), e1);
				}
				throw e;
			}
			return true;
		}

		internal void FailedToLock() {
			Close();
			LOG.Error(MessageFormat.Format(JGitText.Get().failedPidLock, pidFile));
		}

		internal void GcAlreadyRunning() {
			Close();
			Optional<string> s;
			try {
				using (Stream<string> lines = Files.Lines(pidFile))
				{
					s = lines.FindFirst();
					string machine = null;
					string pid = null;
					if (s.IsPresent()) {
						string[] c = s.Get().SplitRegex("\\s+");
						//$NON-NLS-1$
						pid = c[0];
						machine = c[1];
					}
					if (!StringUtils.IsEmptyOrNull(machine) && !StringUtils.IsEmptyOrNull(pid)) {
						LOG.Error(MessageFormat.Format(JGitText.Get().gcAlreadyRunning, machine, pid));
						return;
					}
				}
			}
			catch (System.IO.IOException e) {
				// ignore
			}
			LOG.Error(MessageFormat.Format(JGitText.Get().failedPidLock, pidFile));
		}

		internal string GetProcDesc() {
			StringBuilder s = new StringBuilder(Long.ToString(GetPID()));
			s.Append(' ');
			s.Append(GetHostName());
			return s.ToString();
		}

		internal long GetPID() {
			if (SystemReader.GetInstance().IsAndroid()) {
				return 0;
			}
			return ProcessHandle.Current().Pid();
		}

		internal string GetHostName() {
			try {
				return InetAddress.GetLocalHost().GetHostName();
			}
			catch (UnknownHostException e) {
				return "";
				//$NON-NLS-1$
			}
		}

		public virtual void Close() {
			bool wasLocked = false;
			try {
				ShutdownHook.INSTANCE.Unregister(shutdownListener);
				if (@lock != null && @lock.IsValid()) {
					@lock.Release();
					wasLocked = true;
				}
				if (channel != null) {
					channel.Close();
				}
				if (f != null) {
					f.Close();
				}
				if (token != null) {
					token.Close();
				}
				if (wasLocked) {
					FileUtils.Delete(pidFile.ToFile(), FileUtils.RETRY | FileUtils.SKIP_MISSING);
				}
			}
			catch (System.IO.IOException e) {
				LOG.Error(MessageFormat.Format(JGitText.Get().closePidLockFailed, pidFile), e);
			}
		}

		private void Init_() {
			shutdownListener = new ShutdownHook.ListenerLambda(() => this.Close());
		}

		internal readonly GC outer_;
	}
}
