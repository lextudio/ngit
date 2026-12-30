/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using BasePackIndexWriter = NGit.Internal.Storage.File.BasePackIndexWriter;
using ConfigConstants = NGit.ConfigConstants;
using CountingOutputStream = NGit.Util.Io.CountingOutputStream;
using ObjectDatabase = NGit.ObjectDatabase;
using ObjectInserter = NGit.ObjectInserter;
using ObjectReader = NGit.ObjectReader;
using PackBitmapIndexWriter = NGit.Internal.Storage.Pack.PackBitmapIndexWriter;
using PackBitmapIndexWriterLambda = NGit.Internal.Storage.Pack.PackBitmapIndexWriterLambda;
using PackBitmapIndexWriterV1 = NGit.Internal.Storage.File.PackBitmapIndexWriterV1;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackIndexWriter = NGit.Internal.Storage.Pack.PackIndexWriter;
using PackIndexWriterLambda = NGit.Internal.Storage.Pack.PackIndexWriterLambda;

/*
 * Manages objects stored in
 * {@link org.eclipse.jgit.internal.storage.dfs.DfsPackFile} on a storage
 * system.
 */
public abstract class DfsObjDatabase : ObjectDatabase {
	internal sealed class PackList_1 : DfsObjDatabase.PackList {
		internal PackList_1(DfsPackFile[] base0_, DfsReftable[] base1_) : base(base0_, base1_) {
		}

		internal override bool Dirty() {
			return true;
		}
	}

	private static readonly DfsObjDatabase.PackList NO_PACKS = new PackList_1(new DfsPackFile[0], new DfsReftable[0]);

	/*
	 * Sources for a pack file.
	 * <p>
	 * <strong>Note:</strong> When sorting packs by source, do not use the default
	 * comparator based on {@link Enum#compareTo}. Prefer {@link
	 * #DEFAULT_COMPARATOR} or your own {@link ComparatorBuilder}.
	 */
	public class PackSource : Sharpen.Enum {
		/* The pack is created by ObjectInserter due to local activity. */
		public static readonly PackSource INSERT = (PackSource)new PackSource().Init("INSERT", 0);

		/*
		 * The pack is created by PackParser due to a network event.
		 * <p>
		 * A received pack can be from either a push into the repository, or a
		 * fetch into the repository, the direction doesn't matter. A received
		 * pack was built by the remote Git implementation and may not match the
		 * storage layout preferred by this version. Received packs are likely
		 * to be either compacted or garbage collected in the future.
		 */
		public static readonly PackSource RECEIVE = (PackSource)new PackSource().Init("RECEIVE", 1);

		/*
		 * The pack was created by compacting multiple packs together.
		 * <p>
		 * Packs created by compacting multiple packs together aren't nearly as
		 * efficient as a fully garbage collected repository, but may save disk
		 * space by reducing redundant copies of base objects.
		 *
		 * @see DfsPackCompactor
		 */
		public static readonly PackSource COMPACT = (PackSource)new PackSource().Init("COMPACT", 2);

		/*
		 * Pack was created by Git incremental garbage collection from
		 * heads/tags.
		 */
		public static readonly PackSource GC_PART = (PackSource)new PackSource().Init("GC_PART", 3);

		/*
		 * Pack was created by Git garbage collection by this implementation.
		 * <p>
		 * This source is only used by the {@link DfsGarbageCollector} when it
		 * builds a pack file by traversing the object graph and copying all
		 * reachable objects into a new pack stream.
		 *
		 * @see DfsGarbageCollector
		 */
		public static readonly PackSource GC = (PackSource)new PackSource().Init("GC", 4);

		/* Created from non-heads by incremental garbage collection. */
		public static readonly PackSource GC_REST_PART = (PackSource)new PackSource().Init("GC_REST_PART", 5);

		/* Created from non-heads by {@link DfsGarbageCollector}. */
		public static readonly PackSource GC_REST = (PackSource)new PackSource().Init("GC_REST", 6);

		/*
		 * Pack was created by Git garbage collection.
		 * <p>
		 * This pack contains only unreachable garbage that was found during the
		 * last GC pass. It is retained in a new pack until it is safe to prune
		 * these objects from the repository.
		 */
		public static readonly PackSource UNREACHABLE_GARBAGE = (PackSource)new PackSource().Init("UNREACHABLE_GARBAGE", 7);

		private static readonly PackSource[] values_ = { INSERT, RECEIVE, COMPACT, GC_PART, GC, GC_REST_PART, GC_REST, UNREACHABLE_GARBAGE };

		public static PackSource[] Values() {
			return (PackSource[])values_.Clone();
		}

		public static PackSource ValueOf(string name) {
			return (PackSource)Sharpen.Enum.ValueOf(typeof(PackSource), name);
		}

		/*
		 * Default comparator for sources.
		 * <p>
		 * Sorts generally newer, smaller types such as {@code INSERT} and {@code
		 * RECEIVE} earlier; older, larger types such as {@code GC} later; and
		 * {@code UNREACHABLE_GARBAGE} at the end.
		 */
		public static readonly Comparator<DfsObjDatabase.PackSource> DEFAULT_COMPARATOR = (new DfsObjDatabase.PackSource.ComparatorBuilder()).Add(INSERT, RECEIVE).Add(COMPACT).Add(GC_PART).Add(GC).Add(GC_REST_PART).Add(GC_REST).Add(UNREACHABLE_GARBAGE).Build();

		/*
		 * Builder for describing {@link PackSource} ordering where some values are
		 * explicitly considered equal to others.
		 */
		public class ComparatorBuilder {
			internal readonly Map<DfsObjDatabase.PackSource, int?> ranks = new HashMap<DfsObjDatabase.PackSource, int?>();

			internal int counter;

			/*
			 * Add a collection of sources that should sort as equal.
			 * <p>
			 * Sources in the input will sort after sources listed in previous calls
			 * to this method.
			 *
			 * @param sources
			 *            sources in this equivalence class.
			 * @return this.
			 */
			public virtual DfsObjDatabase.PackSource.ComparatorBuilder Add(params DfsObjDatabase.PackSource[] sources) {
				foreach (DfsObjDatabase.PackSource s in sources) {
					ranks.Put(s, Integer.ValueOf(counter));
				}
				counter++;
				return this;
			}

			/*
			 * Build the comparator.
			 *
			 * @return new comparator instance.
			 * @throws IllegalArgumentException
			 *             not all {@link PackSource} instances were explicitly assigned
			 *             an equivalence class.
			 */
			public virtual Comparator<DfsObjDatabase.PackSource> Build() {
				return new DfsObjDatabase.PackSource.PackSourceComparator(ranks);
			}
		}

		internal class PackSourceComparator : Comparator<DfsObjDatabase.PackSource> {
			internal readonly Map<DfsObjDatabase.PackSource, int?> ranks;

			internal PackSourceComparator(Map<DfsObjDatabase.PackSource, int?> ranks) {
				if (!ranks.KeySet().Equals(new HashSet<DfsObjDatabase.PackSource>(Arrays.AsList<DfsObjDatabase.PackSource>(DfsObjDatabase.PackSource.Values())))) {
					throw new System.ArgumentException();
				}
				this.ranks = new HashMap<DfsObjDatabase.PackSource, int?>(ranks);
			}

			public virtual int Compare(DfsObjDatabase.PackSource a, DfsObjDatabase.PackSource b) {
				return ranks.Get(a).CompareTo(ranks.Get(b));
			}

			public override string ToString() {
				return Arrays.Stream<DfsObjDatabase.PackSource>(DfsObjDatabase.PackSource.Values()).Map<string>(new FunctionLambda<DfsObjDatabase.PackSource, string>((s) => s + "=" + Strings.Of(ranks.Get(s)))).Collect<string, object>(Collectors.Joining(Strings.Chars(", "), Strings.Chars(this.GetType().GetSimpleName() + "{"), Strings.Chars("}")));
				//$NON-NLS-1$ //$NON-NLS-2$ //$NON-NLS-3$
			}
		}
	}

	private readonly AtomicReference<DfsObjDatabase.PackList> packList;

	private readonly DfsRepository repository;

	private DfsReaderOptions readerOptions;

	private Comparator<DfsPackDescription> packComparator;

	private bool useMultipackIndex;

	/*
	 * Initialize an object database for our repository.
	 *
	 * @param repository
	 *            repository owning this object database.
	 * @param options
	 *            how readers should access the object database.
	 */
	protected internal DfsObjDatabase(DfsRepository repository, DfsReaderOptions options) {
		this.repository = repository;
		this.packList = new AtomicReference<DfsObjDatabase.PackList>(NO_PACKS);
		this.readerOptions = options;
		this.packComparator = DfsPackDescription.ObjectLookupComparator();
		this.useMultipackIndex = repository.GetConfig().GetBoolean(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_KEY_MULTIPACKINDEX, false);
	}

	/*
	 * Get configured reader options, such as read-ahead.
	 *
	 * @return configured reader options, such as read-ahead.
	 */
	public virtual DfsReaderOptions GetReaderOptions() {
		return readerOptions;
	}

	/*
	 * Set the comparator used when searching for objects across packs.
	 * <p>
	 * An optimal comparator will find more objects without having to load large
	 * idx files from storage only to find that they don't contain the object.
	 * See {@link DfsPackDescription#objectLookupComparator()} for the default
	 * heuristics.
	 *
	 * @param packComparator
	 *            comparator.
	 */
	public virtual void SetPackComparator(Comparator<DfsPackDescription> packComparator) {
		this.packComparator = packComparator;
	}

	public override DfsReader NewReader() {
		return new DfsReader(this);
	}

	public override ObjectInserter NewInserter() {
		return new DfsInserter(this);
	}

	/*
	 * Whether to use multipack indexes in the list of packs
	 * <p>
	 * This overrides the value in the core.multiPackIndex config key read at
	 * construction time.
	 *
	 * @param value
	 *            value to set in the flag
	 */
	public virtual void SetUseMultipackIndex(bool value) {
		this.useMultipackIndex = value;
	}

	/*
	 * Should this object db return multipack indexes
	 *
	 * @return current value of the flag
	 */
	protected internal virtual bool UseMultipackIndex() {
		return this.useMultipackIndex;
	}

	/*
	 * Scan and list all available pack files in the repository.
	 *
	 * @return list of available packs. The returned array is shared with the
	 *         implementation and must not be modified by the caller.
	 * @throws java.io.IOException
	 *             the pack list cannot be initialized.
	 */
	public virtual DfsPackFile[] GetPacks() {
		return GetPackList().packs;
	}

	/*
	 * Scan and list all available reftable files in the repository.
	 *
	 * @return list of available reftables. The returned array is shared with
	 *         the implementation and must not be modified by the caller.
	 * @throws java.io.IOException
	 *             the pack list cannot be initialized.
	 */
	public virtual DfsReftable[] GetReftables() {
		return GetPackList().reftables;
	}

	/*
	 * Scan and list all available pack files in the repository.
	 *
	 * @return list of available packs, with some additional metadata. The
	 *         returned array is shared with the implementation and must not be
	 *         modified by the caller.
	 * @throws java.io.IOException
	 *             the pack list cannot be initialized.
	 */
	public virtual DfsObjDatabase.PackList GetPackList() {
		return ScanPacks(NO_PACKS);
	}

	/*
	 * Get repository owning this object database.
	 *
	 * @return repository owning this object database.
	 */
	protected internal virtual DfsRepository GetRepository() {
		return repository;
	}

	/*
	 * List currently known pack files in the repository, without scanning.
	 *
	 * @return list of available packs. The returned array is shared with the
	 *         implementation and must not be modified by the caller.
	 */
	public virtual DfsPackFile[] GetCurrentPacks() {
		return GetCurrentPackList().packs;
	}

	/*
	 * List currently known reftable files in the repository, without scanning.
	 *
	 * @return list of available reftables. The returned array is shared with
	 *         the implementation and must not be modified by the caller.
	 */
	public virtual DfsReftable[] GetCurrentReftables() {
		return GetCurrentPackList().reftables;
	}

	/*
	 * List currently known pack files in the repository, without scanning.
	 *
	 * @return list of available packs, with some additional metadata. The
	 *         returned array is shared with the implementation and must not be
	 *         modified by the caller.
	 */
	public virtual DfsObjDatabase.PackList GetCurrentPackList() {
		return packList.Get();
	}

	/*
	 * Does the requested object exist in this database?
	 * <p>
	 * This differs from ObjectDatabase's implementation in that we can selectively
	 * ignore unreachable (garbage) objects.
	 *
	 * @param objectId
	 *            identity of the object to test for existence of.
	 * @param avoidUnreachableObjects
	 *            if true, ignore objects that are unreachable.
	 * @return true if the specified object is stored in this database.
	 * @throws java.io.IOException
	 *             the object store cannot be accessed.
	 */
	public virtual bool Has(AnyObjectId objectId, bool avoidUnreachableObjects) {
		using (ObjectReader or = NewReader())
		{
			or.SetAvoidUnreachableObjects(avoidUnreachableObjects);
			return or.Has(objectId);
		}
	}

	/*
	 * Generate a new unique name for a pack file.
	 *
	 * @param source
	 *            where the pack stream is created.
	 * @return a unique name for the pack file. Must not collide with any other
	 *         pack file name in the same DFS.
	 * @throws java.io.IOException
	 *             a new unique pack description cannot be generated.
	 */
	protected internal abstract DfsPackDescription NewPack(DfsObjDatabase.PackSource source);

	/*
	 * Generate a new unique name for a pack file.
	 *
	 * <p>
	 * Default implementation of this method would be equivalent to
	 * {@code newPack(source).setEstimatedPackSize(estimatedPackSize)}. But the
	 * clients can override this method to use the given
	 * {@code estimatedPackSize} value more efficiently in the process of
	 * creating a new
	 * {@link org.eclipse.jgit.internal.storage.dfs.DfsPackDescription} object.
	 *
	 * @param source
	 *            where the pack stream is created.
	 * @param estimatedPackSize
	 *            the estimated size of the pack.
	 * @return a unique name for the pack file. Must not collide with any other
	 *         pack file name in the same DFS.
	 * @throws java.io.IOException
	 *             a new unique pack description cannot be generated.
	 */
	protected internal virtual DfsPackDescription NewPack(DfsObjDatabase.PackSource source, long estimatedPackSize) {
		DfsPackDescription pack = NewPack(source);
		pack.SetEstimatedPackSize(estimatedPackSize);
		return pack;
	}

	/*
	 * Commit a pack and index pair that was written to the DFS.
	 * <p>
	 * Committing the pack/index pair makes them visible to readers. The JGit
	 * DFS code always writes the pack, then the index. This allows a simple
	 * commit process to do nothing if readers always look for both files to
	 * exist and the DFS performs atomic creation of the file (e.g. stream to a
	 * temporary file and rename to target on close).
	 * <p>
	 * During pack compaction or GC the new pack file may be replacing other
	 * older files. Implementations should remove those older files (if any) as
	 * part of the commit of the new file.
	 * <p>
	 * This method is a trivial wrapper around
	 * {@link #commitPackImpl(Collection, Collection)} that calls the
	 * implementation and fires events.
	 *
	 * @param desc
	 *            description of the new packs.
	 * @param replaces
	 *            if not null, list of packs to remove.
	 * @throws java.io.IOException
	 *             the packs cannot be committed. On failure a rollback must
	 *             also be attempted by the caller.
	 */
	protected internal virtual void CommitPack(Collection<DfsPackDescription> desc, Collection<DfsPackDescription> replaces) {
		CommitPackImpl(desc, replaces);
		GetRepository().FireEvent<DfsPacksChangedListener>(new DfsPacksChangedEvent());
	}

	/*
	 * Implementation of pack commit.
	 * <p>
	 * Implementations must take care to clean up midxs that become invalid when
	 * any of their covered packs is replaced.
	 *
	 * @see #commitPack(Collection, Collection)
	 * @param desc
	 *            description of the new packs.
	 * @param replaces
	 *            if not null, list of packs to remove.
	 * @throws java.io.IOException
	 *             the packs cannot be committed.
	 */
	protected internal abstract void CommitPackImpl(Collection<DfsPackDescription> desc, Collection<DfsPackDescription> replaces);

	/*
	 * Try to rollback a pack creation.
	 * <p>
	 * JGit DFS always writes the pack first, then the index. If the pack does
	 * not yet exist, then neither does the index. A safe DFS implementation
	 * would try to remove both files to ensure they are really gone.
	 * <p>
	 * A rollback does not support failures, as it only occurs when there is
	 * already a failure in progress. A DFS implementor may wish to log
	 * warnings/error messages when a rollback fails, but should not send new
	 * exceptions up the Java callstack.
	 *
	 * @param desc
	 *            pack to delete.
	 */
	protected internal abstract void RollbackPack(Collection<DfsPackDescription> desc);

	/*
	 * List the available pack files.
	 * <p>
	 * The returned list must support random access and must be mutable by the
	 * caller. It is sorted in place using the natural sorting of the returned
	 * DfsPackDescription objects.
	 * <p>
	 * With multipack index enabled, this method returns the descriptions of the
	 * multipack index(es) (which include descriptions of covered packs) and of
	 * packs not covered by the midxs. With multipack index disabled, it returns
	 * only regular packs (the midx is just ignored).
	 *
	 * @return available packs. May be empty if there are no packs.
	 * @throws java.io.IOException
	 *             the packs cannot be listed and the object database is not
	 *             functional to the caller.
	 */
	protected internal abstract List<DfsPackDescription> ListPacks();

	/*
	 * Open a pack, pack index, or other related file for reading.
	 *
	 * @param desc
	 *            description of pack related to the data that will be read.
	 *            This is an instance previously obtained from
	 *            {@link #listPacks()}, but not necessarily from the same
	 *            DfsObjDatabase instance.
	 * @param ext
	 *            file extension that will be read i.e "pack" or "idx".
	 * @return channel to read the file.
	 * @throws java.io.FileNotFoundException
	 *             the file does not exist.
	 * @throws java.io.IOException
	 *             the file cannot be opened.
	 */
	protected internal abstract ReadableChannel OpenFile(DfsPackDescription desc, PackExt ext);

	/*
	 * Open a pack, pack index, or other related file for writing.
	 *
	 * @param desc
	 *            description of pack related to the data that will be written.
	 *            This is an instance previously obtained from
	 *            {@link #newPack(PackSource)}.
	 * @param ext
	 *            file extension that will be written i.e "pack" or "idx".
	 * @return channel to write the file.
	 * @throws java.io.IOException
	 *             the file cannot be opened.
	 */
	protected internal abstract DfsOutputStream WriteFile(DfsPackDescription desc, PackExt ext);

	/*
	 * Add a pack to the in-memory pack list without scanning storage.
	 * <p>
	 * Inserts {@code newPack} at the front of this instance's cached pack list
	 * (initializing the cache via {@link #listPacks()} first if needed, and
	 * skipping insertion if an entry with the same key is already present)
	 * without invoking {@link #commitPackImpl(Collection, Collection)}. This
	 * allows subclasses to make a newly written pack visible to readers on this
	 * database instance before or without committing it to persistent storage.
	 *
	 * @param newPack
	 *            description of the pack to add.
	 * @throws java.io.IOException
	 *             if existing packs must be scanned first and cannot be listed.
	 */
	protected internal virtual void AddPack(DfsPackDescription newPack) {
		AddPack(CreateDfsPackFile(DfsBlockCache.GetInstance(), newPack));
	}

	internal virtual void AddPack(DfsPackFile newPack) {
		DfsObjDatabase.PackList o;
		DfsObjDatabase.PackList n;
		do {
			o = packList.Get();
			if (o == NO_PACKS) {
				// The repository may not have needed any existing objects to
				// complete the current task of creating a pack (e.g. push of a
				// pack with no external deltas). Because we don't scan for
				// newly added packs on missed object lookups, scan now to
				// make sure all older packs are available in the packList.
				o = ScanPacks(o);
				// Its possible the scan identified the pack we were asked to
				// add, as the pack was already committed via commitPack().
				// If this is the case return without changing the list.
				foreach (DfsPackFile p in o.packs) {
					if (p.key.Equals(newPack.key)) {
						return;
					}
				}
			}
			DfsPackFile[] packs = new DfsPackFile[1 + o.packs.Length];
			packs[0] = newPack;
			JavaSystem.Arraycopy(o.packs, 0, packs, 1, o.packs.Length);
			n = new DfsObjDatabase.PackList(packs, o.reftables);
		} while (!packList.CompareAndSet(o, n));
	}

	internal virtual void AddReftable(DfsPackDescription add, Set<DfsPackDescription> remove) {
		DfsObjDatabase.PackList o;
		DfsObjDatabase.PackList n;
		do {
			o = packList.Get();
			if (o == NO_PACKS) {
				o = ScanPacks(o);
				foreach (DfsReftable t in o.reftables) {
					if (t.GetPackDescription().Equals(add)) {
						return;
					}
				}
			}
			List<DfsReftable> tables = new ArrayList<DfsReftable>(1 + o.reftables.Length);
			foreach (DfsReftable t in o.reftables) {
				if (!remove.Contains(t.GetPackDescription())) {
					tables.Add(t);
				}
			}
			tables.Add(new DfsReftable(add));
			n = new DfsObjDatabase.PackList(o.packs, tables.ToArray<DfsReftable>(new DfsReftable[0]));
		} while (!packList.CompareAndSet(o, n));
	}

	internal virtual DfsObjDatabase.PackList ScanPacks(DfsObjDatabase.PackList original) {
		DfsObjDatabase.PackList o;
		DfsObjDatabase.PackList n;
		lock (packList) {
			do {
				o = packList.Get();
				if (o != original) {
					// Another thread did the scan for us, while we
					// were blocked on the monitor above.
					//
					return o;
				}
				n = ScanPacksImpl(o);
				if (n == o) {
					return n;
				}
			} while (!packList.CompareAndSet(o, n));
		}
		GetRepository().FireEvent<DfsPacksChangedListener>(new DfsPacksChangedEvent());
		return n;
	}

	private DfsObjDatabase.PackList ScanPacksImpl(DfsObjDatabase.PackList old) {
		List<DfsPackDescription> scanned = UseMultipackIndex() ? MidxPackFilter.UseMidx(ListPacks()) : MidxPackFilter.SkipMidxs(ListPacks());
		scanned.Sort(packComparator);
		return DescTreeToPackList(scanned, old);
	}

	/*
	 * Translate the valid list of descriptions (with midx as trees of packs)
	 * into DfsPackFile and DfsReftable instances
	 *
	 * @param descTree
	 *            a valid list of descriptions, may contain midx. Covered packs
	 *            and nested midxs are NOT in the top level list.
	 * @return a packlist with the new/reused DfsPackFile instances
	 */
	public virtual DfsObjDatabase.PackList DescTreeToPackList(List<DfsPackDescription> descTree) {
		return DescTreeToPackList(descTree, NO_PACKS);
	}

	private DfsObjDatabase.PackList DescTreeToPackList(List<DfsPackDescription> descTree, DfsObjDatabase.PackList old) {
		Map<DfsPackDescription, DfsPackFile> packs = PackMap(old);
		Map<DfsPackDescription, DfsReftable> reftables = ReftableMap(old);
		DfsBlockCache cache = DfsBlockCache.GetInstance();
		List<DfsPackFile> newPacks = new ArrayList<DfsPackFile>(descTree.Size());
		List<DfsPackDescription> packsWithReftables = new ArrayList<DfsPackDescription>();
		bool foundNew = false;
		foreach (DfsPackDescription dsc in descTree) {
			DfsPackFile oldPack = packs.Remove(dsc);
			if (oldPack != null) {
				newPacks.Add(oldPack);
			}
			else if (dsc.HasFileExt(PackExt.PACK)) {
				newPacks.Add(CreateDfsPackFile(cache, dsc));
				foundNew = true;
			}
			else if (dsc.HasFileExt(PackExt.MULTI_PACK_INDEX)) {
				newPacks.Add(CreateDfsPackFileMidx(cache, dsc, packsWithReftables));
				foundNew = true;
			}
			if (dsc.HasFileExt(PackExt.REFTABLE)) {
				packsWithReftables.Add(dsc);
			}
		}
		List<DfsReftable> newReftables = new ArrayList<DfsReftable>(packsWithReftables.Size());
		foreach (DfsPackDescription dsc in packsWithReftables) {
			DfsReftable oldReftable = reftables.Remove(dsc);
			if (oldReftable != null) {
				newReftables.Add(oldReftable);
			}
			else if (dsc.HasFileExt(PackExt.REFTABLE)) {
				newReftables.Add(new DfsReftable(cache, dsc));
				foundNew = true;
			}
		}
		if (newPacks.IsEmpty() && newReftables.IsEmpty()) {
			return new DfsObjDatabase.PackList(NO_PACKS.packs, NO_PACKS.reftables);
		}
		if (!foundNew) {
			return old;
		}
		newReftables.Sort(ReftableComparator());
		return new DfsObjDatabase.PackList(newPacks.ToArray<DfsPackFile>(new DfsPackFile[0]), newReftables.ToArray<DfsReftable>(new DfsReftable[0]));
	}

	/*
	 * Create instances of DfsPackFile
	 * <p>
	 * Implementors can decide to construct or wrap DfsPackFile in different
	 * ways.
	 *
	 * @param cache
	 *            block cache
	 * @param dsc
	 *            pack description
	 * @return the dfs packfile
	 */
	public virtual DfsPackFile CreateDfsPackFile(DfsBlockCache cache, DfsPackDescription dsc) {
		return new DfsPackFile(cache, dsc);
	}

	/*
	 * Create instances of DfsPackFileMidx
	 *
	 * @param cache
	 *            block cache
	 * @param dsc
	 *            pack description
	 * @param containsReftables
	 *            used to return packs inside this midx that also have reftables
	 *
	 * @return the dfs packfile
	 */
	protected internal virtual DfsPackFileMidx CreateDfsPackFileMidx(DfsBlockCache cache, DfsPackDescription dsc, List<DfsPackDescription> containsReftables) {
		DfsPackFileMidx @base = null;
		if (dsc.GetMultiPackIndexBase() != null) {
			// The base is always a multipack index
			@base = CreateDfsPackFileMidx(cache, dsc.GetMultiPackIndexBase(), containsReftables);
		}
		// A pack shouldn't be in the pack list and inside a multipack index
		// at the same time. In that case, we will have it under two
		// different DfsPackFile instances.
		List<DfsPackFile> coveredPacks = dsc.GetCoveredPacks().Stream().Map<DfsPackFile>(new FunctionLambda<DfsPackDescription, DfsPackFile>((desc) => CreateDfsPackFile(cache, desc))).Collect<List<DfsPackFile>, object>(Collectors.ToUnmodifiableList<DfsPackFile>());
		dsc.GetCoveredPacks().Stream().Filter(new PredicateLambda<DfsPackDescription>((d) => d.HasFileExt(PackExt.REFTABLE))).ForEach(new ConsumerLambda<DfsPackDescription>((arg0) => containsReftables.Add(arg0)));
		return DfsPackFileMidx.Create(cache, dsc, coveredPacks, @base);
	}

	private static Map<DfsPackDescription, DfsPackFile> PackMap(DfsObjDatabase.PackList old) {
		Map<DfsPackDescription, DfsPackFile> forReuse = new HashMap<DfsPackDescription, DfsPackFile>();
		foreach (DfsPackFile p in old.packs) {
			if (!p.Invalid()) {
				forReuse.Put(p.desc, p);
			}
		}
		return forReuse;
	}

	private static Map<DfsPackDescription, DfsReftable> ReftableMap(DfsObjDatabase.PackList old) {
		Map<DfsPackDescription, DfsReftable> forReuse = new HashMap<DfsPackDescription, DfsReftable>();
		foreach (DfsReftable p in old.reftables) {
			if (!p.Invalid()) {
				forReuse.Put(p.desc, p);
			}
		}
		return forReuse;
	}

	/*
	 * Get comparator to sort {@link DfsReftable} by priority.
	 *
	 * @return comparator to sort {@link DfsReftable} by priority.
	 */
	protected internal virtual Comparator<DfsReftable> ReftableComparator() {
		return Comparator.Comparing<DfsReftable, DfsPackDescription>(new FunctionLambda<DfsReftable, DfsPackDescription>((a0_) => a0_.GetPackDescription()), DfsPackDescription.ReftableComparator());
	}

	/*
	 * Clears the cached list of packs, forcing them to be scanned again.
	 */
	protected internal virtual void ClearCache() {
		packList.Set(NO_PACKS);
	}

	public override void Close() {
		packList.Set(NO_PACKS);
	}

	/* Snapshot of packs scanned in a single pass. */
	public class PackList {
		/* All known packs, sorted. */
		public readonly DfsPackFile[] packs;

		/* All known reftables, sorted. */
		public readonly DfsReftable[] reftables;

		internal long lastModified = -1;

		internal PackList(DfsPackFile[] packs, DfsReftable[] reftables) {
			this.packs = packs;
			this.reftables = reftables;
		}

		/*
		 * Get last modified time of all packs
		 *
		 * @return last modified time of all packs, in milliseconds.
		 */
		public virtual long GetLastModified() {
			if (lastModified < 0) {
				long max = 0;
				foreach (DfsPackFile pack in packs) {
					max = JavaMath.Max(max, pack.GetPackDescription().GetLastModified());
				}
				lastModified = max;
			}
			return lastModified;
		}

		internal virtual bool Dirty() {
			return false;
		}
	}

	/*
	 * Returns a writer to store the bitmap index in this object database.
	 *
	 * @param pack
	 *            Pack file to which the bitmaps are associated.
	 * @return a writer to store bitmaps associated with the pack
	 * @throws IOException
	 *             when some I/O problem occurs while creating or writing to
	 *             output stream
	 */
	public virtual PackBitmapIndexWriter GetPackBitmapIndexWriter(DfsPackDescription pack) {
		return new PackBitmapIndexWriterLambda((bitmaps, packDataChecksum) => {
			using (DfsOutputStream @out = WriteFile(pack, PackExt.BITMAP_INDEX))
			{
				CountingOutputStream cnt = new CountingOutputStream(@out);
				PackBitmapIndexWriterV1 iw = new PackBitmapIndexWriterV1(cnt);
				iw.Write(bitmaps, packDataChecksum);
				pack.AddFileExt(PackExt.BITMAP_INDEX);
				pack.SetFileSize(PackExt.BITMAP_INDEX, cnt.GetCount());
				pack.SetBlockSize(PackExt.BITMAP_INDEX, @out.BlockSize());
			}
		});
	}

	/*
	 * Returns a writer to store the pack index in this object database.
	 *
	 * @param pack
	 *            Pack file to which the index is associated.
	 * @param indexVersion
	 *            which version of the index to write
	 * @return a writer to store the index associated with the pack
	 * @throws IOException
	 *             when some I/O problem occurs while creating or writing to
	 *             output stream
	 */
	public virtual PackIndexWriter GetPackIndexWriter(DfsPackDescription pack, int indexVersion) {
		return new PackIndexWriterLambda((objectsToStore, packDataChecksum) => {
			using (DfsOutputStream @out = WriteFile(pack, PackExt.INDEX))
			using (CountingOutputStream cnt = new CountingOutputStream(@out))
			{
				PackIndexWriter iw = BasePackIndexWriter.CreateVersion(cnt, indexVersion);
				iw.Write(objectsToStore, packDataChecksum);
				pack.AddFileExt(PackExt.INDEX);
				pack.SetFileSize(PackExt.INDEX, cnt.GetCount());
				pack.SetBlockSize(PackExt.INDEX, @out.BlockSize());
				pack.SetIndexVersion(indexVersion);
			}
		});
	}
}
