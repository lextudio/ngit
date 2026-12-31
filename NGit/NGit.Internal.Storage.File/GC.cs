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
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using FS = NGit.Util.FS;
using FileMode = NGit.FileMode;
using FileUtils = NGit.Util.FileUtils;
using GitAPIException = NGit.Api.Errors.GitAPIException;
using GitTimeParser = NGit.Util.GitTimeParser;
using GraphCommits = NGit.Internal.Storage.Commitgraph.GraphCommits;
using IObjectIdSet = NGit.IObjectIdSet;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using IReflogEntry = NGit.IReflogEntry;
using IReflogReader = NGit.IReflogReader;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NoWorkTreeException = NGit.Errors.NoWorkTreeException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using ObjectWalk = NGit.Revwalk.ObjectWalk;
using PackConfig = NGit.Storage.Pack.PackConfig;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackRefsCommand = NGit.Api.PackRefsCommand;
using PackWriter = NGit.Internal.Storage.Pack.PackWriter;
using RefDatabase = NGit.RefDatabase;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;
using ShutdownHook = NGit.Internal.Util.ShutdownHook;
using StringUtils = NGit.Util.StringUtils;
using SystemReader = NGit.Util.SystemReader;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkQueue = NGit.Internal.WorkQueue;

/// <summary>
/// A garbage collector for git
/// <see cref="FileRepository"/>. Instances of
/// this class are not thread-safe. Don't use the same instance from multiple
/// threads.
///
/// This class started as a copy of DfsGarbageCollector from Shawn O. Pearce
/// adapted to FileRepositories.
/// </summary>
public class GC {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(GC));

	[Sharpen.JavaName("PRUNE_EXPIRE_DEFAULT")] private const string PruneExpireDefault = "2.weeks.ago";

	//$NON-NLS-1$
	[Sharpen.JavaName("PRUNE_PACK_EXPIRE_DEFAULT")] private const string PrunePackExpireDefault = "1.hour.ago";

	//$NON-NLS-1$
	[Sharpen.JavaName("PATTERN_LOOSE_OBJECT")] private static readonly Pattern PatternLooseObject = Pattern.Compile("[0-9a-fA-F]{38}");

	//$NON-NLS-1$
	[Sharpen.JavaName("PARENT_EXTS")] private static readonly Set<PackExt> ParentExts = Set.Of<PackExt>(PackExt.Pack, PackExt.Keep);

	[Sharpen.JavaName("CHILD_EXTS")] private static readonly Set<PackExt> ChildExts = Set.Of<PackExt>(PackExt.BitmapIndex, PackExt.Index, PackExt.ReverseIndex, PackExt.ObjectSizeIndex);

	[Sharpen.JavaName("DEFAULT_AUTOPACKLIMIT")] private const int DefaultAutopacklimit = 50;

	[Sharpen.JavaName("DEFAULT_AUTOLIMIT")] private const int DefaultAutolimit = 6700;

	[Sharpen.JavaName("DEFAULT_WRITE_BLOOM_FILTER")] private const bool DefaultWriteBloomFilter = false;

	[Sharpen.JavaName("DEFAULT_WRITE_COMMIT_GRAPH")] private const bool DefaultWriteCommitGraph = false;

	private static volatile ExecutorService executor;

	/// <summary>
	/// Set the executor for running auto-gc in the background. If no executor is
	/// set JGit's own WorkQueue will be used.
	/// </summary>
	/// <param name="e">the executor to be used for running auto-gc</param>
	public static void SetExecutor(ExecutorService e) {
		executor = e;
	}

	private readonly FileRepository repo;

	private IProgressMonitor pm;

	private Duration expireAge;

	private Instant expire;

	private Duration packExpireAge;

	private Instant packExpire;

	private bool? packKeptObjects;

	private PackConfig pconfig;

	private global::NGit.GcConfig gcConfig;

	/// <summary>
	/// the refs which existed during the last call to <see cref="GC.Repack"/>. This is
	/// needed during <see cref="GC.Prune"/> where we can optimize by looking at the
	/// difference between the current refs and the refs which existed during
	/// last <see cref="GC.Repack"/>.
	/// </summary>
	private Collection<IRef> lastPackedRefs;

	/// <summary>
	/// Holds the starting time of the last repack() execution. This is needed in
	/// prune() to inspect only those reflog entries which have been added since
	/// last repack().
	/// </summary>
	private Instant lastRepackTime = Instant.EPOCH;

	/// <summary>Whether gc should do automatic housekeeping</summary>
	private bool automatic;

	/// <summary>Whether to run gc in a background thread</summary>
	private bool background;

	/// <summary>
	/// Creates a new garbage collector with default values. An expirationTime of
	/// two weeks and <c>null</c> as progress monitor will be used.
	/// </summary>
	/// <param name="repo">the repo to work on</param>
	public GC(FileRepository repo) {
		this.repo = repo;
		this.pconfig = new PackConfig(repo);
		this.pm = NullProgressMonitor.Instance;
		this.gcConfig = repo.GetConfig().Get<global::NGit.GcConfig>(global::NGit.GcConfig.Key);
	}

	/// <summary>
	/// Runs a garbage collector on a
	/// <see cref="FileRepository"/>. It will
	/// </summary>
	/// <returns>
	/// the collection of
	///         <see cref="Pack"/>'s which are
	///         newly created
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <exception cref="GitAPIException">If packing refs failed</exception>
	/// <remarks>
	/// <list type="bullet">
	/// <item><description>pack loose references into packed-refs</description></item>
	/// <item><description>repack all reachable objects into new pack files and delete the old
	/// pack files</description></item>
	/// <item><description>prune all loose objects which are now reachable by packs</description></item>
	/// </list>
	///
	/// If <see cref="GC.SetAuto"/> was set to <c>true</c> <c>gc</c> will
	/// first check whether any housekeeping is required; if not, it exits
	/// without performing any work.
	///
	/// If <c>setBackground(boolean)</c> was set to <c>true</c>
	/// <c>collectGarbage</c> will start the gc in the background, and then
	/// return immediately. In this case, errors will not be reported except in
	/// gc.log.<para>Throws <c>java.text.ParseException</c> If the configuration parameter "gc.pruneexpire" couldn't be
	///             parsed</para>
	/// </remarks>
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
					Log.Error(e2.Message, e2);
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
					Log.Error(e2.Message, e2);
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
					Log.Error(e2.Message, e2);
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

	/// <summary>Set the gc configuration.</summary>
	/// <param name="gcConfig">the gc configuration</param>
	/// <returns>this instance</returns>
	public virtual GC SetGcConfig(global::NGit.GcConfig gcConfig) {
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
			bool packRefs = gcConfig.PackRefs == global::NGit.GcConfig.PackRefsMode.True || (gcConfig.PackRefs == global::NGit.GcConfig.PackRefsMode.Notbare && !repo.IsBare);
			if (packRefs) {
				(new PackRefsCommand(repo)).SetProgressMonitor(pm).SetAll(true).Call();
			}
			// TODO: implement reflog_expire(pm, repo);
			Collection<Pack> newPacks = Repack();
			Prune(Collections.EmptySet<ObjectId>());
			// TODO: implement rerere_gc(pm);
			if (ShouldWriteCommitGraphWhenGc()) {
				WriteCommitGraph(RefsToObjectIds(AllRefs));
			}
			return newPacks;
		}
	}

	/// <summary>
	/// Loosen objects in a pack file which are not also in the newly-created
	/// pack files.
	/// </summary>
	/// <param name="inserter">used to insert objects</param>
	/// <param name="reader">used to read objects</param>
	/// <param name="pack">the pack file to loosen objects for</param>
	/// <param name="existing">existing objects</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private void Loosen(ObjectDirectoryInserter inserter, ObjectReader reader, Pack pack, HashSet<ObjectId> existing) {
		foreach (IPackIndex.MutableEntry entry in pack) {
			ObjectId oid = entry.ToObjectId();
			if (existing.Contains(oid)) {
				continue;
			}
			existing.Add(oid);
			ObjectLoader loader = reader.Open(oid);
			inserter.Insert(loader.Type, loader.Size, loader.OpenStream(), true);
		}
	}

	/// <summary>
	/// Delete old pack files. What is 'old' is defined by specifying a set of
	/// old pack files and a set of new pack files. Each pack file contained in
	/// old pack files but not contained in new pack files will be deleted. If
	/// preserveOldPacks is set, keep a copy of the pack file in the preserve
	/// directory. If an expirationDate is set then pack files which are younger
	/// than the expirationDate will not be deleted nor preserved.
	/// </summary>
	/// <param name="oldPacks">old pack files</param>
	/// <param name="newPacks">new pack files</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// <para>
	/// If we're not immediately expiring loose objects, loosen any objects in
	/// the old pack files which aren't in the new pack files.</para><para>Throws <c>ParseException</c> if an error occurred during parsing</para>
	/// </remarks>
	private void DeleteOldPacks(Collection<Pack> oldPacks, Collection<Pack> newPacks) {
		HashSet<ObjectId> ids = new HashSet<ObjectId>();
		foreach (Pack pack in newPacks) {
			foreach (IPackIndex.MutableEntry entry in pack) {
				ids.Add(entry.ToObjectId());
			}
		}
		ObjectReader reader = repo.NewObjectReader();
		ObjectDirectory dir = repo.ObjectDatabase;
		ObjectDirectoryInserter inserter = dir.NewInserter();
		bool shouldLoosen = !"now".Equals(GetPruneExpireStr()) && GetExpireDate() < Long.MAX_VALUE;
		PrunePreserved();
		long packExpireDate = GetPackExpireDate();
		List<PackFile> packFilesToPrune = new ArrayList<PackFile>();
		foreach (Pack oldPack in oldPacks) {
			CheckCancelled();
			string oldName = oldPack.PackName;
			// check whether an old pack file is also among the list of new
			// pack files. Then we must not delete it.
			foreach (Pack newPack in newPacks) {
				if (oldName.Equals(newPack.PackName)) {
					goto oldPackLoop_continue;
				}
			}
			if (!oldPack.ShouldBeKept() && repo.FS.LastModifiedInstant(oldPack.PackFile).ToEpochMilli() < packExpireDate) {
				if (shouldLoosen) {
					Loosen(inserter, reader, oldPack, ids);
				}
				oldPack.Close();
				packFilesToPrune.Add(oldPack.PackFile);
			}
			oldPackLoop_continue: ;
		}
		packFilesToPrune.ForEach(new ConsumerLambda<PackFile>((a0_) => this.PrunePack(a0_)));
		// close the complete object database. That's my only chance to force
		// rescanning and to detect that certain pack files are now deleted.
		repo.ObjectDatabase.Close();
	}

	/// <summary>
	/// Deletes old pack file, unless 'preserve-oldpacks' is set, in which case
	/// it moves the pack file to the preserved directory
	/// </summary>
	/// <param name="packFile">the packfile to delete</param>
	/// <param name="deleteOptions">delete option flags</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private void RemoveOldPack(PackFile packFile, int deleteOptions) {
		if (!packFile.Exists()) {
			return;
		}
		if (pconfig.IsPreserveOldPacks) {
			File oldPackDir = repo.ObjectDatabase.PreservedDirectory;
			FileUtils.Mkdir(oldPackDir, true);
			PackFile oldPackFile = packFile.CreatePreservedForDirectory(oldPackDir);
			FileUtils.Rename(packFile, oldPackFile);
		}
		else {
			FileUtils.Delete(packFile, deleteOptions);
		}
	}

	/// <summary>Delete the preserved directory including all pack files within</summary>
	private void PrunePreserved() {
		if (pconfig.PrunePreserved) {
			try {
				FileUtils.Delete(repo.ObjectDatabase.PreservedDirectory, FileUtils.Recursive | FileUtils.Retry | FileUtils.SkipMissing);
			}
			catch (System.IO.IOException e) {
				// Deletion of the preserved pack files failed. Silently return.
			}
		}
	}

	/// <summary>
	/// Delete files associated with a single pack file. First try to delete the
	/// ".pack" file because on some platforms the ".pack" file may be locked and
	/// can't be deleted. In such a case it is better to detect this early and
	/// give up on deleting files for this packfile. Otherwise we may delete the
	/// ".index" file and when failing to delete the ".pack" file we are left
	/// with a ".pack" file without a ".index" file.
	/// </summary>
	/// <param name="packFile">the pack file to prune files for</param>
	private void PrunePack(PackFile packFile) {
		try {
			// Delete the .pack file first and if this fails give up on deleting
			// the other files
			int deleteOptions = FileUtils.Retry | FileUtils.SkipMissing;
			RemoveOldPack(packFile.Create(PackExt.Pack), deleteOptions);
			// The .pack file has been deleted. Delete as many as the other
			// files as you can.
			deleteOptions |= FileUtils.IgnoreErrors;
			foreach (PackExt ext in PackExt.Values()) {
				if (!PackExt.Pack.Equals(ext)) {
					RemoveOldPack(packFile.Create(ext), deleteOptions);
				}
			}
		}
		catch (System.IO.IOException e) {
			// Deletion of the .pack file failed. Silently return.
		}
	}

	/// <summary>
	/// Like "git prune-packed" this method tries to prune all loose objects
	/// which can be found in packs. If certain objects can't be pruned (e.g.
	/// because the filesystem delete operation fails) this is silently ignored.
	/// </summary>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void PrunePacked() {
		ObjectDirectory objdb = repo.ObjectDatabase;
		Collection<Pack> packs = objdb.Packs;
		File objects = repo.ObjectsDirectory;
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
						if (e.Length != Constants.ObjectIdStringLength - 2) {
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
							FileUtils.Delete(objdb.FileFor(id), FileUtils.Retry | FileUtils.SkipMissing | FileUtils.IgnoreErrors);
						}
					}
				}
			}
			finally {
				pm.EndTask();
			}
		}
	}

	/// <summary>
	/// Like "git prune" this method tries to prune all loose objects which are
	/// unreferenced. If certain objects can't be pruned (e.g. because the
	/// filesystem delete operation fails) this is silently ignored.
	/// </summary>
	/// <param name="objectsToKeep">a set of objects which should explicitly not be pruned</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// Throws <c>java.text.ParseException</c> If the configuration parameter "gc.pruneexpire" couldn't be
	///             parsed
	/// </remarks>
	public virtual void Prune(Set<ObjectId> objectsToKeep) {
		long expireDate = GetExpireDate();
		// Collect all loose objects which are old enough, not referenced from
		// the index and not in objectsToKeep
		Map<ObjectId, File> deletionCandidates = new HashMap<ObjectId, File>();
		Set<ObjectId> indexObjects = null;
		File objects = repo.ObjectsDirectory;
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
					FileUtils.Delete(dir, FileUtils.IgnoreErrors);
					continue;
				}
				foreach (File f in entries) {
					CheckCancelled();
					string fName = f.GetName();
					if (fName.Length != Constants.ObjectIdStringLength - 2) {
						continue;
					}
					if (repo.FS.LastModifiedInstant(f).ToEpochMilli() >= expireDate) {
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
		Collection<IRef> newRefs;
		if (lastPackedRefs == null || lastPackedRefs.IsEmpty()) {
			newRefs = AllRefs;
		}
		else {
			Map<string, IRef> last = new HashMap<string, IRef>();
			foreach (IRef r in lastPackedRefs) {
				last.Put(r.Name, r);
			}
			newRefs = new ArrayList<IRef>();
			foreach (IRef r in AllRefs) {
				IRef old = last.Get(r.Name);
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
				foreach (IRef cr in newRefs) {
					CheckCancelled();
					w.MarkStart(w.ParseAny(cr.ObjectId));
				}
				if (lastPackedRefs != null) {
					foreach (IRef lpr in lastPackedRefs) {
						w.MarkUninteresting(w.ParseAny(lpr.ObjectId));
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
			foreach (IRef ar in AllRefs) {
				foreach (ObjectId id in ListRefLogObjects(ar, lastRepackTime)) {
					CheckCancelled();
					w_1.MarkStart(w_1.ParseAny(id));
				}
			}
			if (lastPackedRefs != null) {
				foreach (IRef lpr in lastPackedRefs) {
					CheckCancelled();
					w_1.MarkUninteresting(w_1.ParseAny(lpr.ObjectId));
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
			FileUtils.Delete(f, FileUtils.EmptyDirectoriesOnly | FileUtils.IgnoreErrors);
		}
		repo.ObjectDatabase.Close();
	}

	private long GetExpireDate() {
		if (expire == null && expireAge == null) {
			string pruneExpireStr = GetPruneExpireStr();
			if (pruneExpireStr == null) {
				pruneExpireStr = PruneExpireDefault;
			}
			expire = GitTimeParser.ParseInstant(pruneExpireStr);
		}
		if (expireAge != null) {
			return Instant.Now().Minus(expireAge).ToEpochMilli();
		}
		return expire != null ? expire.ToEpochMilli() : Long.MAX_VALUE;
	}

	private string GetPruneExpireStr() {
		return repo.GetConfig().GetString(ConfigConstants.ConfigGcSection, null, ConfigConstants.ConfigKeyPruneexpire);
	}

	private long GetPackExpireDate() {
		if (packExpire == null && packExpireAge == null) {
			string prunePackExpireStr = repo.GetConfig().GetString(ConfigConstants.ConfigGcSection, null, ConfigConstants.ConfigKeyPrunepackexpire);
			if (prunePackExpireStr == null) {
				prunePackExpireStr = PrunePackExpireDefault;
			}
			packExpire = GitTimeParser.ParseInstant(prunePackExpireStr);
		}
		if (packExpireAge != null) {
			return Instant.Now().Minus(packExpireAge).ToEpochMilli();
		}
		return packExpire != null ? packExpire.ToEpochMilli() : Long.MAX_VALUE;
	}

	/// <summary>Get the gc configuration.</summary>
	/// <value>the gc configuration.</value>
	public virtual global::NGit.GcConfig GcConfig => gcConfig;

	/// <summary>
	/// Remove all entries from a map which key is the id of an object referenced
	/// by the given ObjectWalk
	/// </summary>
	/// <param name="id2File">mapping objectIds to files</param>
	/// <param name="w">used to walk objects</param>
	/// <exception cref="MissingObjectException">if an object is missing</exception>
	/// <exception cref="IncorrectObjectTypeException">if an object has an unexpected tyoe</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private void RemoveReferenced(Map<ObjectId, File> id2File, ObjectWalk w) {
		RevObject ro = w.Next();
		while (ro != null) {
			CheckCancelled();
			if (id2File.Remove(ro.Id) != null && id2File.IsEmpty()) {
				return;
			}
			ro = w.Next();
		}
		ro = w.NextObject();
		while (ro != null) {
			CheckCancelled();
			if (id2File.Remove(ro.Id) != null && id2File.IsEmpty()) {
				return;
			}
			ro = w.NextObject();
		}
	}

	private static bool Equals(IRef r1, IRef r2) {
		if (r1 == null || r2 == null) {
			return false;
		}
		if (r1.IsSymbolic) {
			return r2.IsSymbolic && r1.Target.Name.Equals(r2.Target.Name);
		}
		return !r2.IsSymbolic && Objects.Equals(r1.ObjectId, r2.ObjectId);
	}

	/// <summary>
	/// Packs all objects which reachable from any of the heads into one pack
	/// file. Additionally all objects which are not reachable from any head but
	/// which are reachable from any of the other refs (e.g. tags), special refs
	/// (e.g. FETCH_HEAD) or index are packed into a separate pack file. Objects
	/// included in pack files which have a .keep file associated are never
	/// repacked. All old pack files which existed before are deleted.
	/// </summary>
	/// <returns>a collection of the newly created pack files</returns>
	/// <exception cref="System.IO.IOException">
	/// when during reading of refs, index, packfiles, objects,
	///             reflog-entries or during writing to the packfiles
	///             <see cref="System.IO.IOException"/> occurs
	/// </exception>
	public virtual Collection<Pack> Repack() {
		Collection<Pack> toBeDeleted = repo.ObjectDatabase.Packs;
		Instant time = SystemReader.GetInstance().Now();
		Collection<IRef> refsBefore = AllRefs;
		Set<ObjectId> allHeadsAndTags = new HashSet<ObjectId>();
		Set<ObjectId> allHeads = new HashSet<ObjectId>();
		Set<ObjectId> allTags = new HashSet<ObjectId>();
		Set<ObjectId> nonHeads = new HashSet<ObjectId>();
		Set<ObjectId> tagTargets = new HashSet<ObjectId>();
		Set<ObjectId> indexObjects = ListNonHEADIndexObjects();
		Set<ObjectId> refsToExcludeFromBitmap = repo.RefDatabase.GetRefsByPrefix(pconfig.BitmapExcludedRefsPrefixes).Stream().Map<ObjectId>(new FunctionLambda<IRef, ObjectId>((a0_) => a0_.ObjectId)).Collect<Set<ObjectId>, object>(Collectors.ToSet<ObjectId>());
		foreach (IRef @ref in refsBefore) {
			CheckCancelled();
			nonHeads.AddAll(ListRefLogObjects(@ref, Instant.EPOCH));
			if (@ref.IsSymbolic || @ref.ObjectId == null) {
				continue;
			}
			if (IsHead(@ref)) {
				allHeads.Add(@ref.ObjectId);
			}
			else if (IsTag(@ref)) {
				allTags.Add(@ref.ObjectId);
			}
			else {
				nonHeads.Add(@ref.ObjectId);
			}
			if (@ref.PeeledObjectId != null) {
				tagTargets.Add(@ref.PeeledObjectId);
			}
		}
		List<IObjectIdSet> excluded = new ArrayList<IObjectIdSet>();
		foreach (Pack p in repo.ObjectDatabase.Packs) {
			CheckCancelled();
			if (!ShouldPackKeptObjects() && p.ShouldBeKept()) {
				excluded.Add(p.Index);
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
		if (pconfig.SinglePack) {
			allHeadsAndTags.AddAll(nonHeads);
			nonHeads.Clear();
		}
		List<Pack> ret = new ArrayList<Pack>(2);
		Pack heads = null;
		if (!allHeadsAndTags.IsEmpty()) {
			heads = WritePack(allHeadsAndTags, PackWriter.None, allTags, refsToExcludeFromBitmap, tagTargets, excluded, true);
			if (heads != null) {
				ret.Add(heads);
				excluded.Add(0, heads.Index);
			}
		}
		if (!nonHeads.IsEmpty()) {
			Pack rest = WritePack(nonHeads, allHeadsAndTags, PackWriter.None, PackWriter.None, tagTargets, excluded, false);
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
		if (repo.RefDatabase is RefDirectory) {
			// TODO: abstract this more cleanly.
			DeleteEmptyRefsFolders();
		}
		DeleteOrphans();
		DeleteTempPacksIdx();
		lastPackedRefs = refsBefore;
		lastRepackTime = time;
		return ret;
	}

	private Set<ObjectId> RefsToObjectIds(Collection<IRef> refs) {
		Set<ObjectId> objectIds = new HashSet<ObjectId>();
		foreach (IRef @ref in refs) {
			CheckCancelled();
			if (@ref.PeeledObjectId != null) {
				objectIds.Add(@ref.PeeledObjectId);
				continue;
			}
			if (@ref.ObjectId != null) {
				objectIds.Add(@ref.ObjectId);
			}
		}
		return objectIds;
	}

	/// <summary>Generate a new commit-graph file when 'core.commitGraph' is true.</summary>
	/// <param name="wants">
	/// the list of wanted objects, writer walks commits starting at
	///            these. Must not be <c>null</c>.
	/// </param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	internal virtual void WriteCommitGraph<T0_>(Set<T0_> wants) where T0_ : ObjectId {
		if (!repo.GetConfig().Get<CoreConfig>(CoreConfig.Key).EnableCommitGraph()) {
			return;
		}
		if (repo.ObjectDatabase.ShallowCommits.Size() > 0) {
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
				tmpFile = File.CreateTempFile("commit_", PackExt.CommitGraph.TmpExtension, repo.ObjectDatabase.InfoDirectory);
				// write the commit-graph to temporary file
				using (FileOutputStream fos = new FileOutputStream(tmpFile))
				{
					writer.Write(pm, fos);
				}
				// rename the temporary file to real file
				File realFile = new File(repo.ObjectsDirectory, Constants.InfoCommitGraph);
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
		Path objectsDir = repo.ObjectDatabase.InfoDirectory.ToPath();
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
						Log.Error(e.Message, e);
					}
				}));
			}
		}
		catch (System.IO.IOException e) {
			Log.Error(e.Message, e);
		}
	}

	/// <summary>If <c>true</c>, will rewrite the commit-graph file when gc is run.</summary>
	/// <returns>true if commit-graph should be written. Default is <c>false</c>.</returns>
	internal virtual bool ShouldWriteCommitGraphWhenGc() {
		return repo.GetConfig().GetBoolean(ConfigConstants.ConfigGcSection, ConfigConstants.ConfigKeyWriteCommitGraph, DefaultWriteCommitGraph);
	}

	/// <summary>If <c>true</c>, generates bloom filter in the commit-graph file.</summary>
	/// <returns>true if bloom filter should be written. Default is <c>false</c>.</returns>
	internal virtual bool ShouldWriteBloomFilter() {
		return repo.GetConfig().GetBoolean(ConfigConstants.ConfigGcSection, ConfigConstants.ConfigKeyWriteChangedPaths, DefaultWriteBloomFilter);
	}

	private static bool IsHead(IRef @ref) {
		return @ref.Name.StartsWithOrdinal(Constants.RHeads);
	}

	private static bool IsTag(IRef @ref) {
		return @ref.Name.StartsWithOrdinal(Constants.RTags);
	}

	private void DeleteEmptyRefsFolders() {
		Path refs = repo.CommonDirectory.ToPath().Resolve(Constants.RRefs);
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
			Log.Warn(MessageFormat.Format(JGitText.Get().cannotAccessLastModifiedForSafeDeletion, path), e);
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
			Log.Error(e.Message, e);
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
			Log.Error(MessageFormat.Format(JGitText.Get().cannotDeleteFile, d), e);
		}
	}

	private static Optional<PackFile> ToPackFileWithValidExt(Path packFilePath) {
		try {
			PackFile packFile = new PackFile(packFilePath.ToFile());
			if (packFile.PackExt == null) {
				return Optional.Empty<PackFile>();
			}
			return Optional.Of<PackFile>(packFile);
		}
		catch (System.ArgumentException e) {
			return Optional.Empty<PackFile>();
		}
	}

	/// <summary>Deletes orphans</summary>
	/// <remarks>
	/// A file is considered an orphan if it is some type of index file, but
	/// there is not a corresponding pack or keep file present in the directory.
	/// </remarks>
	private void DeleteOrphans() {
		Path packDir = repo.ObjectDatabase.PackDirectory.ToPath();
		List<PackFile> childFiles;
		Set<string> seenParentIds = new HashSet<string>();
		try {
			using (Stream<Path> files = Files.List(packDir))
			{
				childFiles = files.Map<Optional<PackFile>>(new FunctionLambda<Path, Optional<PackFile>>((a0_) => ToPackFileWithValidExt(a0_))).Filter(new PredicateLambda<Optional<PackFile>>((a0_) => a0_.IsPresent())).Map<PackFile>(new FunctionLambda<Optional<PackFile>, PackFile>((a0_) => a0_.Get())).Filter(new PredicateLambda<PackFile>((packFile) => {
					PackExt ext = packFile.PackExt;
					if (ParentExts.Contains(ext)) {
						seenParentIds.Add(packFile.Id);
						return false;
					}
					return ChildExts.Contains(ext);
				})).Collect<List<PackFile>, object>(Collectors.ToList<PackFile>());
			}
		}
		catch (System.IO.IOException e) {
			Log.Error(e.Message, e);
			return;
		}
		foreach (PackFile child in childFiles) {
			if (!seenParentIds.Contains(child.Id)) {
				try {
					FileUtils.Delete(child, FileUtils.Retry | FileUtils.SkipMissing);
					Log.Warn(JGitText.Get().deletedOrphanInPackDir, child);
				}
				catch (System.IO.IOException e) {
					Log.Error(e.Message, e);
				}
			}
		}
	}

	private void DeleteTempPacksIdx() {
		Path packDir = repo.ObjectDatabase.PackDirectory.ToPath();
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
						Log.Error(e.Message, e);
					}
				}));
			}
		}
		catch (System.IO.IOException e) {
			Log.Error(e.Message, e);
		}
	}

	/// <param name="ref">the ref which log should be inspected</param>
	/// <param name="minTime">
	/// only reflog entries equal or younger than this time are
	///            processed
	/// </param>
	/// <returns>the <see cref="ObjectId"/>s contained in the reflog</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private Set<ObjectId> ListRefLogObjects(IRef @ref, Instant minTime) {
		IReflogReader reflogReader = repo.RefDatabase.GetReflogReader(@ref);
		List<IReflogEntry> rlEntries = reflogReader.GetReverseEntries();
		if (rlEntries == null || rlEntries.IsEmpty()) {
			return Collections.EmptySet<ObjectId>();
		}
		Set<ObjectId> ret = new HashSet<ObjectId>();
		foreach (IReflogEntry e in rlEntries) {
			if (e.Who.WhenAsInstant.IsBefore(minTime)) {
				break;
			}
			ObjectId newId = e.NewId;
			if (newId != null && !ObjectId.ZeroId().Equals(newId)) {
				ret.Add(newId);
			}
			ObjectId oldId = e.OldId;
			if (oldId != null && !ObjectId.ZeroId().Equals(oldId)) {
				ret.Add(oldId);
			}
		}
		return ret;
	}

	/// <summary>
	/// Returns a collection of all refs and additional refs.
	///
	/// Additional refs which don't start with "refs/" are not returned because
	/// they should not save objects from being garbage collected. Examples for
	/// such references are ORIG_HEAD, MERGE_HEAD, FETCH_HEAD and
	/// CHERRY_PICK_HEAD.
	/// </summary>
	/// <value>a collection of refs pointing to live objects.</value>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private Collection<IRef> AllRefs {
		get {
			RefDatabase refdb = repo.RefDatabase;
			Collection<IRef> refs = refdb.GetRefs();
			List<IRef> addl = refdb.GetAdditionalRefs();
			if (!addl.IsEmpty()) {
				List<IRef> all = new ArrayList<IRef>(refs.Size() + addl.Size());
				all.AddAll(refs);
				// add additional refs which start with refs/
				foreach (IRef r in addl) {
					CheckCancelled();
					if (r.Name.StartsWithOrdinal(Constants.RRefs)) {
						all.Add(r);
					}
				}
				return all;
			}
			return refs;
		}
	}

	/// <summary>
	/// Return a list of those objects in the index which differ from whats in
	/// HEAD
	/// </summary>
	/// <returns>a set of ObjectIds of changed objects in the index</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <exception cref="CorruptObjectException">if an object is corrupt</exception>
	/// <exception cref="NoWorkTreeException">if the repository has no working directory</exception>
	private Set<ObjectId> ListNonHEADIndexObjects() {
		if (repo.IsBare) {
			return Collections.EmptySet<ObjectId>();
		}
		using (TreeWalk treeWalk = new TreeWalk(repo))
		{
			treeWalk.AddTree(new DirCacheIterator(repo.ReadDirCache()));
			ObjectId headID = repo.Resolve(Constants.Head);
			if (headID != null) {
				using (RevWalk revWalk = new RevWalk(repo))
				{
					treeWalk.AddTree(revWalk.ParseTree(headID));
				}
			}
			treeWalk.Filter = TreeFilter.AnyDiff;
			treeWalk.IsRecursive = true;
			Set<ObjectId> ret = new HashSet<ObjectId>();
			while (treeWalk.Next()) {
				CheckCancelled();
				ObjectId objectId = treeWalk.GetObjectId(0);
				switch (treeWalk.GetRawMode(0) & FileMode.TypeMask) {
				case FileMode.TypeMissing:
				case FileMode.TypeGitlink:
					continue;
				case FileMode.TypeTree:
				case FileMode.TypeFile:
				case FileMode.TypeSymlink:
					ret.Add(objectId);
					continue;
				default:
					throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().corruptObjectInvalidMode3, Strings.Format("%o", Integer.ValueOf(treeWalk.GetRawMode(0))), (objectId == null) ? "null" : objectId.Name(), treeWalk.PathString, repo.IndexFile));
				}
			}
			return ret;
		}
	}

	private Pack WritePack<T0_, T1_>(Set<T0_> want, Set<T1_> have, Set<ObjectId> tags, Set<ObjectId> excludedRefsTips, Set<ObjectId> tagTargets, List<IObjectIdSet> excludeObjects, bool createBitmap) where T0_ : ObjectId where T1_ : ObjectId {
		CheckCancelled();
		File tmpPack = null;
		Map<PackExt, File> tmpExts = new TreeMap<PackExt, File>(new ComparatorLambda<PackExt>((o1, o2) => {
			// INDEX entries must be returned last, so the pack
			// scanner does pick up the new pack until all the
			// PackExt entries have been written.
			if (o1 == o2) {
				return 0;
			}
			if (o1 == PackExt.Index) {
				return 1;
			}
			if (o2 == PackExt.Index) {
				return -1;
			}
			return Integer.Signum(o1.GetHashCode() - o2.GetHashCode());
		}));
		try {
			using (PackWriter pw = new PackWriter(pconfig, repo.NewObjectReader()))
			{
				// prepare the PackWriter
				pw.IsDeltaBaseAsOffset = true;
				pw.IsReuseDeltaCommits = false;
				if (tagTargets != null) {
					pw.SetTagTargets(tagTargets);
				}
				if (excludeObjects != null) {
					foreach (IObjectIdSet idx in excludeObjects) {
						pw.ExcludeObjects(idx);
					}
				}
				pw.CreateBitmaps = createBitmap;
				pw.PreparePack(pm, want, have, PackWriter.None, Union(tags, excludedRefsTips));
				if (pw.ObjectCount == 0) {
					return null;
				}
				CheckCancelled();
				// create temporary files
				ObjectId id = pw.ComputeName();
				File packdir = repo.ObjectDatabase.PackDirectory;
				packdir.Mkdirs();
				tmpPack = File.CreateTempFile("gc_", PackExt.Pack.TmpExtension, packdir);
				string tmpBase = tmpPack.GetName().SubstringTo(0, tmpPack.GetName().LastIndexOfOrdinal('.'));
				File tmpIdx = new File(packdir, tmpBase + PackExt.Index.TmpExtension);
				tmpExts.Put(PackExt.Index, tmpIdx);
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
					File tmpReverseIndexFile = new File(packdir, tmpBase + PackExt.ReverseIndex.TmpExtension);
					tmpExts.Put(PackExt.ReverseIndex, tmpReverseIndexFile);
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
				if (pconfig.IsWriteObjSizeIndex) {
					File tmpSizeIdx = new File(packdir, tmpBase + ".objsize_tmp");
					//$NON-NLS-1$
					tmpExts.Put(PackExt.ObjectSizeIndex, tmpSizeIdx);
					using (FileOutputStream fos = new FileOutputStream(tmpSizeIdx))
					using (FileChannel idxChannel = fos.GetChannel())
					using (OutputStream idxStream = Channels.NewOutputStream(idxChannel))
					{
						pw.WriteObjectSizeIndex(idxStream);
						idxChannel.Force(true);
					}
				}
				if (pw.PrepareBitmapIndex(pm)) {
					File tmpBitmapIdx = new File(packdir, tmpBase + PackExt.BitmapIndex.TmpExtension);
					tmpExts.Put(PackExt.BitmapIndex, tmpBitmapIdx);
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
				File packDir = repo.ObjectDatabase.PackDirectory;
				PackFile realPack = new PackFile(packDir, id, PackExt.Pack);
				repo.ObjectDatabase.CloseAllPackHandles(realPack);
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
					return repo.ObjectDatabase.OpenPack(realPack);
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
		if (pm.IsCancelled || Thread.CurrentThread().IsInterrupted()) {
			throw new CancelledException(JGitText.Get().operationCanceled);
		}
	}

	/// <summary>Define whether to include objects in `.keep` files when repacking.</summary>
	/// <param name="packKeptObjects">Whether to include objects in `.keep` files when repacking.</param>
	public virtual void SetPackKeptObjects(bool packKeptObjects) {
		this.packKeptObjects = Boolean.ValueOf(packKeptObjects);
	}

	private bool ShouldPackKeptObjects() {
		return Optional.OfNullable<bool?>(packKeptObjects).OrElse(pconfig.IsPackKeptObjects).Value;
	}

	/// <summary>
	/// A class holding statistical data for a FileRepository regarding how many
	/// objects are stored as loose or packed objects
	/// </summary>
	public class RepoStatistics {
		/// <summary>
		/// The number of objects stored in pack files. If the same object is
		/// stored in multiple pack files then it is counted as often as it
		/// occurs in pack files.
		/// </summary>
		public long numberOfPackedObjects;

		/// <summary>The number of pack files</summary>
		public long numberOfPackFiles;

		/// <summary>
		/// The number of pack files that were created since the last bitmap
		/// generation.
		/// </summary>
		public long numberOfPackFilesSinceBitmap;

		/// <summary>
		/// The number of objects stored in pack files and as loose object
		/// created after the last bitmap generation.
		/// </summary>
		public long numberOfObjectsSinceBitmap;

		/// <summary>The number of objects stored as loose objects.</summary>
		public long numberOfLooseObjects;

		/// <summary>The sum of the sizes of all files used to persist loose objects.</summary>
		public long sizeOfLooseObjects;

		/// <summary>The sum of the sizes of all pack files.</summary>
		public long sizeOfPackedObjects;

		/// <summary>The number of loose refs.</summary>
		public long numberOfLooseRefs;

		/// <summary>The number of refs stored in pack files.</summary>
		public long numberOfPackedRefs;

		/// <summary>The number of bitmaps in the bitmap indices.</summary>
		public long numberOfBitmaps;

		/// <summary>The number of objects in the size-index of the packs</summary>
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

	/// <summary>Returns information about objects and pack files for a FileRepository.</summary>
	/// <returns>information about objects and pack files for a FileRepository</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual GC.RepoStatistics GetStatistics() {
		GC.RepoStatistics ret = new GC.RepoStatistics();
		Collection<Pack> packs = repo.ObjectDatabase.Packs;
		long latestBitmapTime = 0L;
		foreach (Pack p in packs) {
			long packedObjects = p.Index.GetObjectCount();
			ret.numberOfPackedObjects += packedObjects;
			ret.numberOfPackFiles++;
			ret.sizeOfPackedObjects += p.PackFile.Length();
			ret.numberOfSizeIndexedObjects += p.ObjectSizeIndexCount;
			if (p.BitmapIndex != null) {
				ret.numberOfBitmaps += p.BitmapIndex.GetBitmapCount();
				if (latestBitmapTime == 0L) {
					latestBitmapTime = p.FileSnapshot.LastModifiedInstant().ToEpochMilli();
				}
			}
			else if (latestBitmapTime == 0L) {
				ret.numberOfPackFilesSinceBitmap++;
				ret.numberOfObjectsSinceBitmap += packedObjects;
			}
		}
		File objDir = repo.ObjectsDirectory;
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
					if (f.GetName().Length != Constants.ObjectIdStringLength - 2) {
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
		RefDatabase refDb = repo.RefDatabase;
		foreach (IRef r in refDb.GetRefs()) {
			IRef.Storage storage = r.GetStorage();
			if (storage == IRef.Storage.Loose || storage == IRef.Storage.LoosePacked) {
				ret.numberOfLooseRefs++;
			}
			if (storage == IRef.Storage.Packed || storage == IRef.Storage.LoosePacked) {
				ret.numberOfPackedRefs++;
			}
		}
		return ret;
	}

	/// <summary>Set the progress monitor used for garbage collection methods.</summary>
	/// <param name="pm">a <see cref="IProgressMonitor"/> object.</param>
	/// <returns>this</returns>
	public virtual GC SetProgressMonitor(IProgressMonitor pm) {
		this.pm = (pm == null) ? NullProgressMonitor.Instance : pm;
		return this;
	}

	/// <summary>
	/// During gc() or prune() each unreferenced, loose object which has been
	/// created or modified in the last <c>expireAgeMillis</c> milliseconds
	/// will not be pruned. Only older objects may be pruned. If set to 0 then
	/// every object is a candidate for pruning.
	/// </summary>
	/// <param name="expireAgeMillis">minimal age of objects to be pruned in milliseconds.</param>
	/// <remarks>Deprecated. use <see cref="GC.SetExpireAge"/> instead</remarks>
	public virtual void SetExpireAgeMillis(long expireAgeMillis) {
		this.expireAge = expireAgeMillis < 0 ? null : Duration.OfMillis(expireAgeMillis);
		expire = null;
	}

	/// <summary>
	/// During gc() or prune() each unreferenced, loose object which has been
	/// created or modified within the last <c>expireAge</c> duration will
	/// not be pruned. Only older objects may be pruned. If set to
	/// <c>Duration.ZERO</c> then every object is a candidate for pruning.
	/// </summary>
	/// <param name="expireAge">
	/// minimal age of objects to be pruned, or <c>null</c> to reset
	///            to the configured default
	/// </param>
	public virtual void SetExpireAge(Duration expireAge) {
		this.expireAge = expireAge;
		expire = null;
	}

	/// <summary>
	/// During gc() or prune() packfiles which are created or modified in the
	/// last <c>packExpireAgeMillis</c> milliseconds will not be deleted.
	/// Only older packfiles may be deleted. If set to 0 then every packfile is a
	/// candidate for deletion.
	/// </summary>
	/// <param name="packExpireAgeMillis">minimal age of packfiles to be deleted in milliseconds.</param>
	/// <remarks>Deprecated. use <see cref="GC.SetPackExpireAge"/> instead</remarks>
	public virtual void SetPackExpireAgeMillis(long packExpireAgeMillis) {
		this.packExpireAge = packExpireAgeMillis < 0 ? null : Duration.OfMillis(packExpireAgeMillis);
		packExpire = null;
	}

	/// <summary>
	/// During gc() or prune() packfiles which are created or modified within the
	/// last <c>packExpireAge</c> duration will not be deleted. Only older
	/// packfiles may be deleted. If set to <c>Duration.ZERO</c> then every
	/// packfile is a candidate for deletion.
	/// </summary>
	/// <param name="packExpireAge">
	/// minimal age of packfiles to be deleted, or <c>null</c> to
	///            reset to the configured default
	/// </param>
	public virtual void SetPackExpireAge(Duration packExpireAge) {
		this.packExpireAge = packExpireAge;
		packExpire = null;
	}

	/// <summary>
	/// Set the PackConfig used when (re-)writing packfiles. This allows to
	/// influence how packs are written and to implement something similar to
	/// "git gc --aggressive"
	/// </summary>
	/// <param name="pconfig">
	/// the <see cref="PackConfig"/> used when
	///            writing packs
	/// </param>
	public virtual void SetPackConfig(PackConfig pconfig) {
		this.pconfig = pconfig;
	}

	/// <summary>
	/// During gc() or prune() each unreferenced, loose object which has been
	/// created or modified after or at <c>expire</c> will not be pruned.
	/// Only older objects may be pruned. If set to null then every object is a
	/// candidate for pruning.
	/// </summary>
	/// <param name="expire">
	/// instant in time which defines object expiration objects with
	///            modification time before this instant are expired objects with
	///            modification time newer or equal to this instant are not
	///            expired
	/// </param>
	/// <remarks>Deprecated. use <see cref="GC.SetExpire"/> instead</remarks>
	public virtual void SetExpire(Date expire) {
		this.expire = expire.ToInstant();
		expireAge = null;
	}

	/// <summary>
	/// During gc() or prune() each unreferenced, loose object which has been
	/// created or modified after or at <c>expire</c> will not be pruned.
	/// Only older objects may be pruned. If set to null then every object is a
	/// candidate for pruning.
	/// </summary>
	/// <param name="expire">
	/// instant in time which defines object expiration objects with
	///            modification time before this instant are expired objects with
	///            modification time newer or equal to this instant are not
	///            expired
	/// </param>
	public virtual void SetExpire(Instant expire) {
		this.expire = expire;
		expireAge = null;
	}

	/// <summary>
	/// During gc() or prune() packfiles which are created or modified after or
	/// at <c>packExpire</c> will not be deleted. Only older packfiles may
	/// be deleted. If set to null then every packfile is a candidate for
	/// deletion.
	/// </summary>
	/// <param name="packExpire">instant in time which defines packfile expiration</param>
	/// <remarks>Deprecated. use <see cref="GC.SetPackExpire"/> instead</remarks>
	public virtual void SetPackExpire(Date packExpire) {
		this.packExpire = packExpire.ToInstant();
		packExpireAge = null;
	}

	/// <summary>
	/// During gc() or prune() packfiles which are created or modified after or
	/// at <c>packExpire</c> will not be deleted. Only older packfiles may
	/// be deleted. If set to null then every packfile is a candidate for
	/// deletion.
	/// </summary>
	/// <param name="packExpire">instant in time which defines packfile expiration</param>
	public virtual void SetPackExpire(Instant packExpire) {
		this.packExpire = packExpire;
		packExpireAge = null;
	}

	/// <summary>
	/// Set the <c>gc --auto</c> option.
	///
	/// With this option, gc checks whether any housekeeping is required; if not,
	/// it exits without performing any work. Some JGit commands run
	/// <c>gc --auto</c> after performing operations that could create many
	/// loose objects.
	/// </summary>
	/// <param name="auto">defines whether gc should do automatic housekeeping</param>
	/// <remarks>
	/// <para>
	/// Housekeeping is required if there are too many loose objects or too many
	/// packs in the repository. If the number of loose objects exceeds the value
	/// of the gc.auto option JGit GC consolidates all existing packs into a
	/// single pack (equivalent to <c>-A</c> option), whereas git-core would
	/// combine all loose objects into a single pack using <c>repack -d -l</c>.
	/// Setting the value of <c>gc.auto</c> to 0 disables automatic packing of
	/// loose objects.
	/// </para><para>
	/// If the number of packs exceeds the value of <c>gc.autoPackLimit</c>,
	/// then existing packs (except those marked with a .keep file) are
	/// consolidated into a single pack by using the <c>-A</c> option of repack.
	/// Setting <c>gc.autoPackLimit</c> to 0 disables automatic consolidation of
	/// packs.
	/// </para><para>
	/// Like git the following jgit commands run auto gc:
	/// </para><list type="bullet">
	/// <item><description>fetch</description></item>
	/// <item><description>merge</description></item>
	/// <item><description>rebase</description></item>
	/// <item><description>receive-pack</description></item>
	/// </list>
	/// The auto gc for receive-pack can be suppressed by setting the config
	/// option <c>receive.autogc = false</c>
	/// </remarks>
	public virtual void SetAuto(bool auto) {
		this.automatic = auto;
	}

	/// <param name="background">whether to run the gc in a background thread.</param>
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

	/// <summary>Whether number of packs exceeds gc.autopacklimit</summary>
	/// <returns>
	/// <c>true</c> if number of packs &gt; gc.autopacklimit (default
	///         50)
	/// </returns>
	internal virtual bool TooManyPacks() {
		int autopacklimit = repo.GetConfig().GetInt(ConfigConstants.ConfigGcSection, ConfigConstants.ConfigKeyAutopacklimit, DefaultAutopacklimit);
		if (autopacklimit <= 0) {
			return false;
		}
		// JGit always creates two packfiles, one for the objects reachable from
		// branches, and another one for the rest
		return repo.ObjectDatabase.Packs.Size() > (autopacklimit + 1);
	}

	/// <summary>
	/// Quickly estimate number of loose objects, SHA1 is distributed evenly so
	/// counting objects in one directory (bucket 17) is sufficient
	/// </summary>
	/// <returns>
	/// <c>true</c> if number of loose objects &gt; gc.auto (default
	///         6700)
	/// </returns>
	internal virtual bool TooManyLooseObjects() {
		int auto = GetLooseObjectLimit();
		if (auto <= 0) {
			return false;
		}
		int n = 0;
		int threshold = (auto + 255) / 256;
		Path dir = repo.ObjectsDirectory.ToPath().Resolve("17");
		//$NON-NLS-1$
		if (!dir.ToFile().Exists()) {
			return false;
		}
		try {
			using (DirectoryStream<Path> stream = Files.NewDirectoryStream(dir, new DirectoryStream.FilterLambda<Path>((file) => {
				Path fileName = file.GetFileName();
				return file.ToFile().IsFile() && fileName != null && PatternLooseObject.Matcher(Strings.Chars(fileName.ToString())).Matches();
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
			Log.Error(e.Message, e);
		}
		return false;
	}

	private int GetLooseObjectLimit() {
		return repo.GetConfig().GetInt(ConfigConstants.ConfigGcSection, ConfigConstants.ConfigKeyAuto, DefaultAutolimit);
	}

	internal class PidLock : AutoCloseable {
		[Sharpen.JavaName("GC_PID")] internal const string GcPid = "gc.pid";

		//$NON-NLS-1$
		internal readonly Path pidFile;

		internal FS.LockToken token;

		internal FileLock @lock;

		internal RandomAccessFile f;

		internal FileChannel channel;

		internal ShutdownHook.IListener shutdownListener;

		internal PidLock(GC outer_) {
			this.outer_ = outer_;
			Init_();
			pidFile = outer_.repo.Directory.ToPath().Resolve(GcPid);
		}

		internal virtual bool Lock() {
			if (Files.Exists(pidFile)) {
				Instant mtime = FS.Detected.LastModifiedInstant(pidFile.ToFile());
				Instant twelveHoursAgo = Instant.Now().Minus(12, ChronoUnit.HOURS);
				if (mtime.CompareTo(twelveHoursAgo) > 0) {
					GcAlreadyRunning();
					return false;
				}
				Log.Warn(MessageFormat.Format(JGitText.Get().stalePidLock, pidFile, mtime));
			}
			try {
				token = FS.Detected.CreateNewFileAtomic(pidFile.ToFile());
				f = new RandomAccessFile(pidFile.ToFile(), "rw");
				//$NON-NLS-1$
				channel = f.GetChannel();
				@lock = channel.TryLock();
				if (@lock == null || !@lock.IsValid()) {
					GcAlreadyRunning();
					return false;
				}
				channel.Write(ByteBuffer.Wrap(ProcDesc.GetBytes(StandardCharsets.UTF_8)));
				ShutdownHook.Instance.Register(shutdownListener);
			}
			catch (System.IO.IOException e) {
				try {
					FailedToLock();
				}
				catch (System.Exception e1) when (!Sharpen.Throwables.IsError(e1)) {
					Log.Error(MessageFormat.Format(JGitText.Get().closePidLockFailed, pidFile), e1);
				}
				throw e;
			}
			catch (OverlappingFileLockException e) {
				try {
					FailedToLock();
				}
				catch (System.Exception e1) when (!Sharpen.Throwables.IsError(e1)) {
					Log.Error(MessageFormat.Format(JGitText.Get().closePidLockFailed, pidFile), e1);
				}
				throw e;
			}
			return true;
		}

		internal void FailedToLock() {
			Close();
			Log.Error(MessageFormat.Format(JGitText.Get().failedPidLock, pidFile));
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
						Log.Error(MessageFormat.Format(JGitText.Get().gcAlreadyRunning, machine, pid));
						return;
					}
				}
			}
			catch (System.IO.IOException e) {
				// ignore
			}
			Log.Error(MessageFormat.Format(JGitText.Get().failedPidLock, pidFile));
		}

		internal string ProcDesc {
			get {
				StringBuilder s = new StringBuilder(Long.ToString(PID));
				s.Append(' ');
				s.Append(HostName);
				return s.ToString();
			}
		}

		internal long PID {
			get {
				if (SystemReader.GetInstance().IsAndroid) {
					return 0;
				}
				return ProcessHandle.Current().Pid();
			}
		}

		internal string HostName {
			get {
				try {
					return InetAddress.GetLocalHost().GetHostName();
				}
				catch (UnknownHostException e) {
					return "";
					//$NON-NLS-1$
				}
			}
		}

		public virtual void Close() {
			bool wasLocked = false;
			try {
				ShutdownHook.Instance.Unregister(shutdownListener);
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
					FileUtils.Delete(pidFile.ToFile(), FileUtils.Retry | FileUtils.SkipMissing);
				}
			}
			catch (System.IO.IOException e) {
				Log.Error(MessageFormat.Format(JGitText.Get().closePidLockFailed, pidFile), e);
			}
		}

		private void Init_() {
			shutdownListener = new ShutdownHook.ListenerLambda(() => this.Close());
		}

		internal readonly GC outer_;
	}
}
