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
using IPackBitmapIndexWriter = NGit.Internal.Storage.Pack.IPackBitmapIndexWriter;
using IPackIndexWriter = NGit.Internal.Storage.Pack.IPackIndexWriter;
using ObjectDatabase = NGit.ObjectDatabase;
using ObjectInserter = NGit.ObjectInserter;
using ObjectReader = NGit.ObjectReader;
using PackBitmapIndexWriterLambda = NGit.Internal.Storage.Pack.PackBitmapIndexWriterLambda;
using PackBitmapIndexWriterV1 = NGit.Internal.Storage.File.PackBitmapIndexWriterV1;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackIndexWriterLambda = NGit.Internal.Storage.Pack.PackIndexWriterLambda;

/// <summary>
/// Manages objects stored in
/// <see cref="DfsPackFile"/> on a storage
/// system.
/// </summary>
public abstract class DfsObjDatabase : ObjectDatabase {
	internal sealed class PackList_1 : DfsObjDatabase.PackList {
		internal PackList_1(DfsPackFile[] base0_, DfsReftable[] base1_) : base(base0_, base1_) {
		}

		internal override bool Dirty() {
			return true;
		}
	}

	[Sharpen.JavaName("NO_PACKS")] private static readonly DfsObjDatabase.PackList NoPacks = new PackList_1(new DfsPackFile[0], new DfsReftable[0]);

	/// <summary>Sources for a pack file.</summary>
	/// <remarks>
	/// Note: When sorting packs by source, do not use the default
	/// comparator based on <c>Enum.compareTo</c>. Prefer <see cref="DfsObjDatabase.PackSource.DefaultComparator"/> or your own <see cref="DfsObjDatabase.PackSource.ComparatorBuilder"/>.
	/// </remarks>
	public class PackSource : Sharpen.Enum {
		/// <summary>The pack is created by ObjectInserter due to local activity.</summary>
		[Sharpen.JavaName("INSERT")] public static readonly PackSource Insert = (PackSource)new PackSource().Init("INSERT", 0);

		/// <summary>The pack is created by PackParser due to a network event.</summary>
		/// <remarks>
		/// A received pack can be from either a push into the repository, or a
		/// fetch into the repository, the direction doesn't matter. A received
		/// pack was built by the remote Git implementation and may not match the
		/// storage layout preferred by this version. Received packs are likely
		/// to be either compacted or garbage collected in the future.
		/// </remarks>
		[Sharpen.JavaName("RECEIVE")] public static readonly PackSource Receive = (PackSource)new PackSource().Init("RECEIVE", 1);

		/// <summary>The pack was created by compacting multiple packs together.</summary>
		/// <seealso cref="DfsPackCompactor"/>
		/// <remarks>
		/// Packs created by compacting multiple packs together aren't nearly as
		/// efficient as a fully garbage collected repository, but may save disk
		/// space by reducing redundant copies of base objects.
		/// </remarks>
		[Sharpen.JavaName("COMPACT")] public static readonly PackSource Compact = (PackSource)new PackSource().Init("COMPACT", 2);

		/// <summary>
		/// Pack was created by Git incremental garbage collection from
		/// heads/tags.
		/// </summary>
		[Sharpen.JavaName("GC_PART")] public static readonly PackSource GcPart = (PackSource)new PackSource().Init("GC_PART", 3);

		/// <summary>Pack was created by Git garbage collection by this implementation.</summary>
		/// <seealso cref="DfsGarbageCollector"/>
		/// <remarks>
		/// This source is only used by the <see cref="DfsGarbageCollector"/> when it
		/// builds a pack file by traversing the object graph and copying all
		/// reachable objects into a new pack stream.
		/// </remarks>
		[Sharpen.JavaName("GC")] public static readonly PackSource Gc = (PackSource)new PackSource().Init("GC", 4);

		/// <summary>Created from non-heads by incremental garbage collection.</summary>
		[Sharpen.JavaName("GC_REST_PART")] public static readonly PackSource GcRestPart = (PackSource)new PackSource().Init("GC_REST_PART", 5);

		/// <summary>Created from non-heads by <see cref="DfsGarbageCollector"/>.</summary>
		[Sharpen.JavaName("GC_REST")] public static readonly PackSource GcRest = (PackSource)new PackSource().Init("GC_REST", 6);

		/// <summary>Pack was created by Git garbage collection.</summary>
		/// <remarks>
		/// This pack contains only unreachable garbage that was found during the
		/// last GC pass. It is retained in a new pack until it is safe to prune
		/// these objects from the repository.
		/// </remarks>
		[Sharpen.JavaName("UNREACHABLE_GARBAGE")] public static readonly PackSource UnreachableGarbage = (PackSource)new PackSource().Init("UNREACHABLE_GARBAGE", 7);

		private static readonly PackSource[] values_ = { Insert, Receive, Compact, GcPart, Gc, GcRestPart, GcRest, UnreachableGarbage };

		public static PackSource[] Values() {
			return (PackSource[])values_.Clone();
		}

		public static PackSource ValueOf(string name) {
			return (PackSource)Sharpen.Enum.ValueOf(typeof(PackSource), name);
		}

		/// <summary>Default comparator for sources.</summary>
		/// <remarks>
		/// Sorts generally newer, smaller types such as <c>INSERT</c> and <c>RECEIVE</c> earlier; older, larger types such as <c>GC</c> later; and
		/// <c>UNREACHABLE_GARBAGE</c> at the end.
		/// </remarks>
		[Sharpen.JavaName("DEFAULT_COMPARATOR")] public static readonly Comparator<DfsObjDatabase.PackSource> DefaultComparator = (new DfsObjDatabase.PackSource.ComparatorBuilder()).Add(Insert, Receive).Add(Compact).Add(GcPart).Add(Gc).Add(GcRestPart).Add(GcRest).Add(UnreachableGarbage).Build();

		/// <summary>
		/// Builder for describing <see cref="DfsObjDatabase.PackSource"/> ordering where some values are
		/// explicitly considered equal to others.
		/// </summary>
		public class ComparatorBuilder {
			internal readonly Map<DfsObjDatabase.PackSource, int?> ranks = new HashMap<DfsObjDatabase.PackSource, int?>();

			internal int counter;

			/// <summary>Add a collection of sources that should sort as equal.</summary>
			/// <param name="sources">sources in this equivalence class.</param>
			/// <returns>this.</returns>
			/// <remarks>
			/// Sources in the input will sort after sources listed in previous calls
			/// to this method.
			/// </remarks>
			public virtual DfsObjDatabase.PackSource.ComparatorBuilder Add(params DfsObjDatabase.PackSource[] sources) {
				foreach (DfsObjDatabase.PackSource s in sources) {
					ranks.Put(s, Integer.ValueOf(counter));
				}
				counter++;
				return this;
			}

			/// <summary>Build the comparator.</summary>
			/// <returns>new comparator instance.</returns>
			/// <exception cref="System.ArgumentException">
			/// not all <see cref="DfsObjDatabase.PackSource"/> instances were explicitly assigned
			///             an equivalence class.
			/// </exception>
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

	/// <summary>Initialize an object database for our repository.</summary>
	/// <param name="repository">repository owning this object database.</param>
	/// <param name="options">how readers should access the object database.</param>
	protected internal DfsObjDatabase(DfsRepository repository, DfsReaderOptions options) {
		this.repository = repository;
		this.packList = new AtomicReference<DfsObjDatabase.PackList>(NoPacks);
		this.readerOptions = options;
		this.packComparator = DfsPackDescription.ObjectLookupComparator();
		this.useMultipackIndex = repository.GetConfig().GetBoolean(ConfigConstants.ConfigCoreSection, ConfigConstants.ConfigKeyMultipackindex, false);
	}

	/// <summary>Get configured reader options, such as read-ahead.</summary>
	/// <value>configured reader options, such as read-ahead.</value>
	public virtual DfsReaderOptions ReaderOptions => readerOptions;

	/// <summary>Set the comparator used when searching for objects across packs.</summary>
	/// <param name="packComparator">comparator.</param>
	/// <remarks>
	/// An optimal comparator will find more objects without having to load large
	/// idx files from storage only to find that they don't contain the object.
	/// See <see cref="DfsPackDescription.ObjectLookupComparator"/> for the default
	/// heuristics.
	/// </remarks>
	public virtual void SetPackComparator(Comparator<DfsPackDescription> packComparator) {
		this.packComparator = packComparator;
	}

	public override DfsReader NewReader() {
		return new DfsReader(this);
	}

	public override ObjectInserter NewInserter() {
		return new DfsInserter(this);
	}

	/// <summary>Whether to use multipack indexes in the list of packs</summary>
	/// <param name="value">value to set in the flag</param>
	/// <remarks>
	/// This overrides the value in the core.multiPackIndex config key read at
	/// construction time.
	/// </remarks>
	public virtual void SetUseMultipackIndex(bool value) {
		this.useMultipackIndex = value;
	}

	/// <summary>Should this object db return multipack indexes</summary>
	/// <returns>current value of the flag</returns>
	protected internal virtual bool UseMultipackIndex() {
		return this.useMultipackIndex;
	}

	/// <summary>Scan and list all available pack files in the repository.</summary>
	/// <value>
	/// list of available packs. The returned array is shared with the
	///         implementation and must not be modified by the caller.
	/// </value>
	/// <exception cref="System.IO.IOException">the pack list cannot be initialized.</exception>
	public virtual DfsPackFile[] Packs => GetPackList().packs;

	/// <summary>Scan and list all available reftable files in the repository.</summary>
	/// <value>
	/// list of available reftables. The returned array is shared with
	///         the implementation and must not be modified by the caller.
	/// </value>
	/// <exception cref="System.IO.IOException">the pack list cannot be initialized.</exception>
	public virtual DfsReftable[] Reftables => GetPackList().reftables;

	/// <summary>Scan and list all available pack files in the repository.</summary>
	/// <returns>
	/// list of available packs, with some additional metadata. The
	///         returned array is shared with the implementation and must not be
	///         modified by the caller.
	/// </returns>
	/// <exception cref="System.IO.IOException">the pack list cannot be initialized.</exception>
	public virtual DfsObjDatabase.PackList GetPackList() {
		return ScanPacks(NoPacks);
	}

	/// <summary>Get repository owning this object database.</summary>
	/// <value>repository owning this object database.</value>
	protected internal virtual DfsRepository Repository => repository;

	/// <summary>List currently known pack files in the repository, without scanning.</summary>
	/// <value>
	/// list of available packs. The returned array is shared with the
	///         implementation and must not be modified by the caller.
	/// </value>
	public virtual DfsPackFile[] CurrentPacks => CurrentPackList.packs;

	/// <summary>List currently known reftable files in the repository, without scanning.</summary>
	/// <value>
	/// list of available reftables. The returned array is shared with
	///         the implementation and must not be modified by the caller.
	/// </value>
	public virtual DfsReftable[] CurrentReftables => CurrentPackList.reftables;

	/// <summary>List currently known pack files in the repository, without scanning.</summary>
	/// <value>
	/// list of available packs, with some additional metadata. The
	///         returned array is shared with the implementation and must not be
	///         modified by the caller.
	/// </value>
	public virtual DfsObjDatabase.PackList CurrentPackList => packList.Get();

	/// <summary>Does the requested object exist in this database?</summary>
	/// <param name="objectId">identity of the object to test for existence of.</param>
	/// <param name="avoidUnreachableObjects">if true, ignore objects that are unreachable.</param>
	/// <returns>true if the specified object is stored in this database.</returns>
	/// <exception cref="System.IO.IOException">the object store cannot be accessed.</exception>
	/// <remarks>
	/// This differs from ObjectDatabase's implementation in that we can selectively
	/// ignore unreachable (garbage) objects.
	/// </remarks>
	public virtual bool Has(AnyObjectId objectId, bool avoidUnreachableObjects) {
		using (ObjectReader or = NewReader())
		{
			or.SetAvoidUnreachableObjects(avoidUnreachableObjects);
			return or.Has(objectId);
		}
	}

	/// <summary>Generate a new unique name for a pack file.</summary>
	/// <param name="source">where the pack stream is created.</param>
	/// <returns>
	/// a unique name for the pack file. Must not collide with any other
	///         pack file name in the same DFS.
	/// </returns>
	/// <exception cref="System.IO.IOException">a new unique pack description cannot be generated.</exception>
	protected internal abstract DfsPackDescription NewPack(DfsObjDatabase.PackSource source);

	/// <summary>Generate a new unique name for a pack file.</summary>
	/// <param name="source">where the pack stream is created.</param>
	/// <param name="estimatedPackSize">the estimated size of the pack.</param>
	/// <returns>
	/// a unique name for the pack file. Must not collide with any other
	///         pack file name in the same DFS.
	/// </returns>
	/// <exception cref="System.IO.IOException">a new unique pack description cannot be generated.</exception>
	/// <remarks>
	/// Default implementation of this method would be equivalent to
	/// <c>newPack(source).setEstimatedPackSize(estimatedPackSize)</c>. But the
	/// clients can override this method to use the given
	/// <c>estimatedPackSize</c> value more efficiently in the process of
	/// creating a new
	/// <see cref="DfsPackDescription"/> object.
	/// </remarks>
	protected internal virtual DfsPackDescription NewPack(DfsObjDatabase.PackSource source, long estimatedPackSize) {
		DfsPackDescription pack = NewPack(source);
		pack.SetEstimatedPackSize(estimatedPackSize);
		return pack;
	}

	/// <summary>Commit a pack and index pair that was written to the DFS.</summary>
	/// <param name="desc">description of the new packs.</param>
	/// <param name="replaces">if not null, list of packs to remove.</param>
	/// <exception cref="System.IO.IOException">
	/// the packs cannot be committed. On failure a rollback must
	///             also be attempted by the caller.
	/// </exception>
	/// <remarks>
	/// <para>
	/// Committing the pack/index pair makes them visible to readers. The JGit
	/// DFS code always writes the pack, then the index. This allows a simple
	/// commit process to do nothing if readers always look for both files to
	/// exist and the DFS performs atomic creation of the file (e.g. stream to a
	/// temporary file and rename to target on close).
	/// </para><para>
	/// During pack compaction or GC the new pack file may be replacing other
	/// older files. Implementations should remove those older files (if any) as
	/// part of the commit of the new file.
	/// </para><para>
	/// This method is a trivial wrapper around
	/// <see cref="DfsObjDatabase.CommitPackImpl"/> that calls the
	/// implementation and fires events.</para>
	/// </remarks>
	protected internal virtual void CommitPack(Collection<DfsPackDescription> desc, Collection<DfsPackDescription> replaces) {
		CommitPackImpl(desc, replaces);
		Repository.FireEvent<IDfsPacksChangedListener>(new DfsPacksChangedEvent());
	}

	/// <summary>Implementation of pack commit.</summary>
	/// <seealso cref="DfsObjDatabase.CommitPack"/>
	/// <param name="desc">description of the new packs.</param>
	/// <param name="replaces">if not null, list of packs to remove.</param>
	/// <exception cref="System.IO.IOException">the packs cannot be committed.</exception>
	/// <remarks>
	/// Implementations must take care to clean up midxs that become invalid when
	/// any of their covered packs is replaced.
	/// </remarks>
	protected internal abstract void CommitPackImpl(Collection<DfsPackDescription> desc, Collection<DfsPackDescription> replaces);

	/// <summary>Try to rollback a pack creation.</summary>
	/// <param name="desc">pack to delete.</param>
	/// <remarks>
	/// <para>
	/// JGit DFS always writes the pack first, then the index. If the pack does
	/// not yet exist, then neither does the index. A safe DFS implementation
	/// would try to remove both files to ensure they are really gone.
	/// </para><para>
	/// A rollback does not support failures, as it only occurs when there is
	/// already a failure in progress. A DFS implementor may wish to log
	/// warnings/error messages when a rollback fails, but should not send new
	/// exceptions up the Java callstack.</para>
	/// </remarks>
	protected internal abstract void RollbackPack(Collection<DfsPackDescription> desc);

	/// <summary>List the available pack files.</summary>
	/// <returns>available packs. May be empty if there are no packs.</returns>
	/// <exception cref="System.IO.IOException">
	/// the packs cannot be listed and the object database is not
	///             functional to the caller.
	/// </exception>
	/// <remarks>
	/// <para>
	/// The returned list must support random access and must be mutable by the
	/// caller. It is sorted in place using the natural sorting of the returned
	/// DfsPackDescription objects.
	/// </para><para>
	/// With multipack index enabled, this method returns the descriptions of the
	/// multipack index(es) (which include descriptions of covered packs) and of
	/// packs not covered by the midxs. With multipack index disabled, it returns
	/// only regular packs (the midx is just ignored).</para>
	/// </remarks>
	protected internal abstract List<DfsPackDescription> ListPacks();

	/// <summary>Open a pack, pack index, or other related file for reading.</summary>
	/// <param name="desc">
	/// description of pack related to the data that will be read.
	///            This is an instance previously obtained from
	///            <see cref="DfsObjDatabase.ListPacks"/>, but not necessarily from the same
	///            DfsObjDatabase instance.
	/// </param>
	/// <param name="ext">file extension that will be read i.e "pack" or "idx".</param>
	/// <returns>channel to read the file.</returns>
	/// <exception cref="System.IO.FileNotFoundException">the file does not exist.</exception>
	/// <exception cref="System.IO.IOException">the file cannot be opened.</exception>
	protected internal abstract IReadableChannel OpenFile(DfsPackDescription desc, PackExt ext);

	/// <summary>Open a pack, pack index, or other related file for writing.</summary>
	/// <param name="desc">
	/// description of pack related to the data that will be written.
	///            This is an instance previously obtained from
	///            <see cref="DfsObjDatabase.NewPack"/>.
	/// </param>
	/// <param name="ext">file extension that will be written i.e "pack" or "idx".</param>
	/// <returns>channel to write the file.</returns>
	/// <exception cref="System.IO.IOException">the file cannot be opened.</exception>
	protected internal abstract DfsOutputStream WriteFile(DfsPackDescription desc, PackExt ext);

	/// <summary>Add a pack to the in-memory pack list without scanning storage.</summary>
	/// <param name="newPack">description of the pack to add.</param>
	/// <exception cref="System.IO.IOException">if existing packs must be scanned first and cannot be listed.</exception>
	/// <remarks>
	/// Inserts <c>newPack</c> at the front of this instance's cached pack list
	/// (initializing the cache via <see cref="DfsObjDatabase.ListPacks"/> first if needed, and
	/// skipping insertion if an entry with the same key is already present)
	/// without invoking <see cref="DfsObjDatabase.CommitPackImpl"/>. This
	/// allows subclasses to make a newly written pack visible to readers on this
	/// database instance before or without committing it to persistent storage.
	/// </remarks>
	protected internal virtual void AddPack(DfsPackDescription newPack) {
		AddPack(CreateDfsPackFile(DfsBlockCache.GetInstance(), newPack));
	}

	internal virtual void AddPack(DfsPackFile newPack) {
		DfsObjDatabase.PackList o;
		DfsObjDatabase.PackList n;
		do {
			o = packList.Get();
			if (o == NoPacks) {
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
			if (o == NoPacks) {
				o = ScanPacks(o);
				foreach (DfsReftable t in o.reftables) {
					if (t.PackDescription.Equals(add)) {
						return;
					}
				}
			}
			List<DfsReftable> tables = new ArrayList<DfsReftable>(1 + o.reftables.Length);
			foreach (DfsReftable t in o.reftables) {
				if (!remove.Contains(t.PackDescription)) {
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
		Repository.FireEvent<IDfsPacksChangedListener>(new DfsPacksChangedEvent());
		return n;
	}

	private DfsObjDatabase.PackList ScanPacksImpl(DfsObjDatabase.PackList old) {
		List<DfsPackDescription> scanned = UseMultipackIndex() ? MidxPackFilter.UseMidx(ListPacks()) : MidxPackFilter.SkipMidxs(ListPacks());
		scanned.Sort(packComparator);
		return DescTreeToPackList(scanned, old);
	}

	/// <summary>
	/// Translate the valid list of descriptions (with midx as trees of packs)
	/// into DfsPackFile and DfsReftable instances
	/// </summary>
	/// <param name="descTree">
	/// a valid list of descriptions, may contain midx. Covered packs
	///            and nested midxs are NOT in the top level list.
	/// </param>
	/// <returns>a packlist with the new/reused DfsPackFile instances</returns>
	public virtual DfsObjDatabase.PackList DescTreeToPackList(List<DfsPackDescription> descTree) {
		return DescTreeToPackList(descTree, NoPacks);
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
			else if (dsc.HasFileExt(PackExt.Pack)) {
				newPacks.Add(CreateDfsPackFile(cache, dsc));
				foundNew = true;
			}
			else if (dsc.HasFileExt(PackExt.MultiPackIndex)) {
				newPacks.Add(CreateDfsPackFileMidx(cache, dsc, packsWithReftables));
				foundNew = true;
			}
			if (dsc.HasFileExt(PackExt.Reftable)) {
				packsWithReftables.Add(dsc);
			}
		}
		List<DfsReftable> newReftables = new ArrayList<DfsReftable>(packsWithReftables.Size());
		foreach (DfsPackDescription dsc in packsWithReftables) {
			DfsReftable oldReftable = reftables.Remove(dsc);
			if (oldReftable != null) {
				newReftables.Add(oldReftable);
			}
			else if (dsc.HasFileExt(PackExt.Reftable)) {
				newReftables.Add(new DfsReftable(cache, dsc));
				foundNew = true;
			}
		}
		if (newPacks.IsEmpty() && newReftables.IsEmpty()) {
			return new DfsObjDatabase.PackList(NoPacks.packs, NoPacks.reftables);
		}
		if (!foundNew) {
			return old;
		}
		newReftables.Sort(ReftableComparator());
		return new DfsObjDatabase.PackList(newPacks.ToArray<DfsPackFile>(new DfsPackFile[0]), newReftables.ToArray<DfsReftable>(new DfsReftable[0]));
	}

	/// <summary>Create instances of DfsPackFile</summary>
	/// <param name="cache">block cache</param>
	/// <param name="dsc">pack description</param>
	/// <returns>the dfs packfile</returns>
	/// <remarks>
	/// Implementors can decide to construct or wrap DfsPackFile in different
	/// ways.
	/// </remarks>
	public virtual DfsPackFile CreateDfsPackFile(DfsBlockCache cache, DfsPackDescription dsc) {
		return new DfsPackFile(cache, dsc);
	}

	/// <summary>Create instances of DfsPackFileMidx</summary>
	/// <param name="cache">block cache</param>
	/// <param name="dsc">pack description</param>
	/// <param name="containsReftables">used to return packs inside this midx that also have reftables</param>
	/// <returns>the dfs packfile</returns>
	protected internal virtual DfsPackFileMidx CreateDfsPackFileMidx(DfsBlockCache cache, DfsPackDescription dsc, List<DfsPackDescription> containsReftables) {
		DfsPackFileMidx @base = null;
		if (dsc.MultiPackIndexBase != null) {
			// The base is always a multipack index
			@base = CreateDfsPackFileMidx(cache, dsc.MultiPackIndexBase, containsReftables);
		}
		// A pack shouldn't be in the pack list and inside a multipack index
		// at the same time. In that case, we will have it under two
		// different DfsPackFile instances.
		List<DfsPackFile> coveredPacks = dsc.CoveredPacks.Stream().Map<DfsPackFile>(new FunctionLambda<DfsPackDescription, DfsPackFile>((desc) => CreateDfsPackFile(cache, desc))).Collect<List<DfsPackFile>, object>(Collectors.ToUnmodifiableList<DfsPackFile>());
		dsc.CoveredPacks.Stream().Filter(new PredicateLambda<DfsPackDescription>((d) => d.HasFileExt(PackExt.Reftable))).ForEach(new ConsumerLambda<DfsPackDescription>((arg0) => containsReftables.Add(arg0)));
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

	/// <summary>Get comparator to sort <see cref="DfsReftable"/> by priority.</summary>
	/// <returns>comparator to sort <see cref="DfsReftable"/> by priority.</returns>
	protected internal virtual Comparator<DfsReftable> ReftableComparator() {
		return Comparator.Comparing<DfsReftable, DfsPackDescription>(new FunctionLambda<DfsReftable, DfsPackDescription>((a0_) => a0_.PackDescription), DfsPackDescription.ReftableComparator());
	}

	/// <summary>Clears the cached list of packs, forcing them to be scanned again.</summary>
	protected internal virtual void ClearCache() {
		packList.Set(NoPacks);
	}

	public override void Close() {
		packList.Set(NoPacks);
	}

	/// <summary>Snapshot of packs scanned in a single pass.</summary>
	public class PackList {
		/// <summary>All known packs, sorted.</summary>
		public readonly DfsPackFile[] packs;

		/// <summary>All known reftables, sorted.</summary>
		public readonly DfsReftable[] reftables;

		internal long lastModified = -1;

		internal PackList(DfsPackFile[] packs, DfsReftable[] reftables) {
			this.packs = packs;
			this.reftables = reftables;
		}

		/// <summary>Get last modified time of all packs</summary>
		/// <value>last modified time of all packs, in milliseconds.</value>
		public virtual long LastModified {
			get {
				if (lastModified < 0) {
					long max = 0;
					foreach (DfsPackFile pack in packs) {
						max = JavaMath.Max(max, pack.PackDescription.LastModified);
					}
					lastModified = max;
				}
				return lastModified;
			}
		}

		internal virtual bool Dirty() {
			return false;
		}
	}

	/// <summary>Returns a writer to store the bitmap index in this object database.</summary>
	/// <param name="pack">Pack file to which the bitmaps are associated.</param>
	/// <returns>a writer to store bitmaps associated with the pack</returns>
	/// <exception cref="System.IO.IOException">
	/// when some I/O problem occurs while creating or writing to
	///             output stream
	/// </exception>
	public virtual IPackBitmapIndexWriter GetPackBitmapIndexWriter(DfsPackDescription pack) {
		return new PackBitmapIndexWriterLambda((bitmaps, packDataChecksum) => {
			using (DfsOutputStream @out = WriteFile(pack, PackExt.BitmapIndex))
			{
				CountingOutputStream cnt = new CountingOutputStream(@out);
				PackBitmapIndexWriterV1 iw = new PackBitmapIndexWriterV1(cnt);
				iw.Write(bitmaps, packDataChecksum);
				pack.AddFileExt(PackExt.BitmapIndex);
				pack.SetFileSize(PackExt.BitmapIndex, cnt.Count);
				pack.SetBlockSize(PackExt.BitmapIndex, @out.BlockSize());
			}
		});
	}

	/// <summary>Returns a writer to store the pack index in this object database.</summary>
	/// <param name="pack">Pack file to which the index is associated.</param>
	/// <param name="indexVersion">which version of the index to write</param>
	/// <returns>a writer to store the index associated with the pack</returns>
	/// <exception cref="System.IO.IOException">
	/// when some I/O problem occurs while creating or writing to
	///             output stream
	/// </exception>
	public virtual IPackIndexWriter GetPackIndexWriter(DfsPackDescription pack, int indexVersion) {
		return new PackIndexWriterLambda((objectsToStore, packDataChecksum) => {
			using (DfsOutputStream @out = WriteFile(pack, PackExt.Index))
			using (CountingOutputStream cnt = new CountingOutputStream(@out))
			{
				IPackIndexWriter iw = BasePackIndexWriter.CreateVersion(cnt, indexVersion);
				iw.Write(objectsToStore, packDataChecksum);
				pack.AddFileExt(PackExt.Index);
				pack.SetFileSize(PackExt.Index, cnt.Count);
				pack.SetBlockSize(PackExt.Index, @out.BlockSize());
				pack.SetIndexVersion(indexVersion);
			}
		});
	}
}
