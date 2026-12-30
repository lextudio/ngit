/*
 * Copyright (C) 2008-2010, Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using AsyncRevObjectQueue = NGit.Revwalk.AsyncRevObjectQueue;
using BasePackIndexWriter = NGit.Internal.Storage.File.BasePackIndexWriter;
using BatchingProgressMonitor = NGit.BatchingProgressMonitor;
using BitmapIndex = NGit.BitmapIndex;
using BitmapObject = NGit.BitmapObject;
using BitmapWalker = NGit.Revwalk.BitmapWalker;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using DepthWalk = NGit.Revwalk.DepthWalk;
using FilterSpec = NGit.Transport.FilterSpec;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectCountCallback = NGit.Transport.ObjectCountCallback;
using ObjectId = NGit.ObjectId;
using ObjectIdSet = NGit.ObjectIdSet;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using ObjectWalk = NGit.Revwalk.ObjectWalk;
using PackBitmapIndexBuilder = NGit.Internal.Storage.File.PackBitmapIndexBuilder;
using PackConfig = NGit.Storage.Pack.PackConfig;
using PackObjectSizeIndexWriter = NGit.Internal.Storage.File.PackObjectSizeIndexWriter;
using PackReverseIndexWriter = NGit.Internal.Storage.File.PackReverseIndexWriter;
using PackStatistics = NGit.Storage.Pack.PackStatistics;
using PacketLineOut = NGit.Transport.PacketLineOut;
using ProgressMonitor = NGit.ProgressMonitor;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFlag = NGit.Revwalk.RevFlag;
using RevObject = NGit.Revwalk.RevObject;
using RevSort = NGit.Revwalk.RevSort;
using RevTag = NGit.Revwalk.RevTag;
using RevTree = NGit.Revwalk.RevTree;
using SearchForReuseTimeout = NGit.Errors.SearchForReuseTimeout;
using StoredObjectRepresentationNotAvailableException = NGit.Errors.StoredObjectRepresentationNotAvailableException;
using TemporaryBuffer = NGit.Util.TemporaryBuffer;
using ThreadSafeProgressMonitor = NGit.ThreadSafeProgressMonitor;

/*
 * <p>
 * PackWriter class is responsible for generating pack files from specified set
 * of objects from repository. This implementation produce pack files in format
 * version 2.
 * </p>
 * <p>
 * Source of objects may be specified in two ways:
 * <ul>
 * <li>(usually) by providing sets of interesting and uninteresting objects in
 * repository - all interesting objects and their ancestors except uninteresting
 * objects and their ancestors will be included in pack, or</li>
 * <li>by providing iterator of {@link org.eclipse.jgit.revwalk.RevObject}
 * specifying exact list and order of objects in pack</li>
 * </ul>
 * <p>
 * Typical usage consists of creating an instance, configuring options,
 * preparing the list of objects by calling {@link #preparePack(Iterator)} or
 * {@link #preparePack(ProgressMonitor, Set, Set)}, and streaming with
 * {@link #writePack(ProgressMonitor, ProgressMonitor, OutputStream)}. If the
 * pack is being stored as a file the matching index can be written out after
 * writing the pack by {@link #writeIndex(PackIndexWriter)}. An optional bitmap
 * index can be made by calling {@link #prepareBitmapIndex(ProgressMonitor)}
 * followed by {@link #writeBitmapIndex(PackBitmapIndexWriter)}.
 * </p>
 * <p>
 * Class provide set of configurable options and
 * {@link org.eclipse.jgit.lib.ProgressMonitor} support, as operations may take
 * a long time for big repositories. Deltas searching algorithm is <b>NOT
 * IMPLEMENTED</b> yet - this implementation relies only on deltas and objects
 * reuse.
 * </p>
 * <p>
 * This class is not thread safe. It is intended to be used in one thread as a
 * single pass to produce one pack. Invoking methods multiple times or out of
 * order is not supported as internal data structures are destroyed during
 * certain phases to save memory when packing large repositories.
 * </p>
 */
public class PackWriter : AutoCloseable {
	private const int PACK_VERSION_GENERATED = 2;

	/* Empty set of objects for {@code preparePack()}. */
	public static readonly Set<ObjectId> NONE = Collections.EmptySet<ObjectId>();

	private static readonly Map<WeakReference<PackWriter>, bool?> instances = new ConcurrentHashMap<WeakReference<PackWriter>, bool?>();

	internal sealed class Iterator_1 : Iterator<PackWriter> {
		internal Iterator_1() {
		}

		internal readonly Iterator<WeakReference<PackWriter>> it = instances.KeySet().Iterator();

		internal PackWriter next;

		public bool HasNext() {
			if (next != null) {
				return true;
			}
			while (it.HasNext()) {
				WeakReference<PackWriter> @ref = it.Next();
				next = @ref.Get();
				if (next != null) {
					return true;
				}
				it.Remove();
			}
			return false;
		}

		public PackWriter Next() {
			if (HasNext()) {
				PackWriter result = next;
				next = null;
				return result;
			}
			throw new NoSuchElementException();
		}

		public void Remove() {
			throw new System.NotSupportedException();
		}
	}

	private static Iterator<PackWriter> InstancesIterable() {
		return new Iterator_1();
	}

	/*
	 * Get all allocated, non-released PackWriters instances.
	 *
	 * @return all allocated, non-released PackWriters instances.
	 */
	public static Iterable<PackWriter> GetInstances() {
		return new IterableLambda<PackWriter>(() => InstancesIterable());
	}

	internal global::NGit.Util.BlockList<ObjectToPack>[] objectsLists = new global::NGit.Util.BlockList<ObjectToPack>[Constants.OBJ_TAG + 1];

	private global::NGit.ObjectIdOwnerMap<ObjectToPack> objectsMap = new global::NGit.ObjectIdOwnerMap<ObjectToPack>();

	// edge objects for thin packs
	private List<ObjectToPack> edgeObjects = new global::NGit.Util.BlockList<ObjectToPack>();

	// Objects the client is known to have already.
	private BitmapIndex.BitmapBuilder haveObjects;

	private List<CachedPack> cachedPacks = new ArrayList<CachedPack>(2);

	private Set<ObjectId> tagTargets = NONE;

	private Set<ObjectId> excludeFromBitmapSelection = NONE;

	private ObjectIdSet[] excludeInPacks;

	private ObjectIdSet excludeInPackLast;

	private global::Sharpen.Deflater myDeflater;

	private readonly ObjectReader reader;

	/* {@link #reader} recast to the reuse interface, if it supports it. */
	private readonly ObjectReuseAsIs reuseSupport;

	internal readonly PackConfig config;

	private readonly PackStatistics.Accumulator stats;

	private readonly PackWriter.MutableState state;

	private readonly WeakReference<PackWriter> selfRef;

	private PackStatistics.ObjectType.Accumulator typeStats;

	private List<ObjectToPack> sortedByName;

	private byte[] packcsum;

	private bool deltaBaseAsOffset;

	private bool reuseDeltas;

	private bool reuseDeltaCommits;

	private bool reuseValidate;

	private bool thin;

	private bool useCachedPacks;

	private bool useBitmaps;

	private bool createBitmaps = true;

	private bool ignoreMissingUninteresting = true;

	private bool pruneCurrentObjectList;

	private bool shallowPack;

	private bool canBuildBitmaps;

	private bool indexDisabled;

	private bool checkSearchForReuseTimeout = false;

	private readonly Duration searchForReuseTimeout;

	private long searchForReuseStartTimeEpoc;

	private int depth;

	private Collection<ObjectId> unshallowObjects;

	private PackBitmapIndexBuilder writeBitmaps;

	private CRC32 crc32;

	private ObjectCountCallback callback;

	private FilterSpec filterSpec = FilterSpec.NO_FILTER;

	private PackWriter.PackfileUriConfig packfileUriConfig;

	/*
	 * Create writer for specified repository.
	 * <p>
	 * Objects for packing are specified in {@link #preparePack(Iterator)} or
	 * {@link #preparePack(ProgressMonitor, Set, Set)}.
	 *
	 * @param repo
	 *            repository where objects are stored.
	 */
	public PackWriter(Repository repo) : this(repo, repo.NewObjectReader()) {
	}

	/*
	 * Create writer for specified repository.
	 * <p>
	 * Objects for packing are specified in {@link #preparePack(Iterator)} or
	 * {@link #preparePack(ProgressMonitor, Set, Set)}.
	 *
	 * @param repo
	 *            repository where objects are stored.
	 * @param reader
	 *            reader to read from the repository with.
	 */
	public PackWriter(Repository repo, ObjectReader reader) : this(new PackConfig(repo), reader) {
	}

	/*
	 * Create writer with a specified configuration.
	 * <p>
	 * Objects for packing are specified in {@link #preparePack(Iterator)} or
	 * {@link #preparePack(ProgressMonitor, Set, Set)}.
	 *
	 * @param config
	 *            configuration for the pack writer.
	 * @param reader
	 *            reader to read from the repository with.
	 */
	public PackWriter(PackConfig config, ObjectReader reader) : this(config, reader, null) {
	}

	/*
	 * Create writer with a specified configuration.
	 * <p>
	 * Objects for packing are specified in {@link #preparePack(Iterator)} or
	 * {@link #preparePack(ProgressMonitor, Set, Set)}.
	 *
	 * @param config
	 *            configuration for the pack writer.
	 * @param reader
	 *            reader to read from the repository with.
	 * @param statsAccumulator
	 *            accumulator for statics
	 */
	public PackWriter(PackConfig config, ObjectReader reader, PackStatistics.Accumulator statsAccumulator) {
		Init_();
		this.config = config;
		this.reader = reader;
		if (reader is ObjectReuseAsIs) {
			reuseSupport = ((ObjectReuseAsIs)reader);
		}
		else {
			reuseSupport = null;
		}
		deltaBaseAsOffset = config.IsDeltaBaseAsOffset();
		reuseDeltas = config.IsReuseDeltas();
		searchForReuseTimeout = config.GetSearchForReuseTimeout();
		reuseValidate = true;
		// be paranoid by default
		stats = statsAccumulator != null ? statsAccumulator : new PackStatistics.Accumulator();
		state = new PackWriter.MutableState(this);
		selfRef = new WeakReference<PackWriter>(this);
		instances.Put(selfRef, Boolean.TRUE);
	}

	/*
	 * Set the {@code ObjectCountCallback}.
	 * <p>
	 * It should be set before calling
	 * {@link #writePack(ProgressMonitor, ProgressMonitor, OutputStream)}.
	 *
	 * @param callback
	 *            the callback to set
	 * @return this object for chaining.
	 */
	public virtual PackWriter SetObjectCountCallback(ObjectCountCallback callback) {
		this.callback = callback;
		return this;
	}

	/*
	 * Records the set of shallow commits in the client.
	 *
	 * @param clientShallowCommits
	 *            the shallow commits in the client
	 */
	public virtual void SetClientShallowCommits(Set<ObjectId> clientShallowCommits) {
		stats.clientShallowCommits = Collections.UnmodifiableSet<ObjectId>(new HashSet<ObjectId>(clientShallowCommits));
	}

	/*
	 * Check whether writer can store delta base as an offset (new style
	 * reducing pack size) or should store it as an object id (legacy style,
	 * compatible with old readers).
	 *
	 * Default setting: {@value PackConfig#DEFAULT_DELTA_BASE_AS_OFFSET}
	 *
	 * @return true if delta base is stored as an offset; false if it is stored
	 *         as an object id.
	 */
	public virtual bool IsDeltaBaseAsOffset() {
		return deltaBaseAsOffset;
	}

	/*
	 * Check whether the search for reuse phase is taking too long. This could
	 * be the case when the number of objects and pack files is high and the
	 * system is under pressure. If that's the case and
	 * checkSearchForReuseTimeout is true abort the search.
	 *
	 * @throws SearchForReuseTimeout
	 *             if the search for reuse is taking too long.
	 */
	public virtual void CheckSearchForReuseTimeout() {
		if (checkSearchForReuseTimeout && Duration.OfMillis(JavaSystem.CurrentTimeMillis() - searchForReuseStartTimeEpoc).CompareTo(searchForReuseTimeout) > 0) {
			throw new SearchForReuseTimeout(searchForReuseTimeout);
		}
	}

	/*
	 * Set writer delta base format. Delta base can be written as an offset in a
	 * pack file (new approach reducing file size) or as an object id (legacy
	 * approach, compatible with old readers).
	 *
	 * Default setting: {@value PackConfig#DEFAULT_DELTA_BASE_AS_OFFSET}
	 *
	 * @param deltaBaseAsOffset
	 *            boolean indicating whether delta base can be stored as an
	 *            offset.
	 */
	public virtual void SetDeltaBaseAsOffset(bool deltaBaseAsOffset) {
		this.deltaBaseAsOffset = deltaBaseAsOffset;
	}

	/*
	 * Set the writer to check for long search for reuse, exceeding the timeout.
	 * Selecting an object representation can be an expensive operation. It is
	 * possible to set a max search for reuse time (see
	 * PackConfig#CONFIG_KEY_SEARCH_FOR_REUSE_TIMEOUT for more details).
	 *
	 * However some operations, i.e.: GC, need to find the best candidate
	 * regardless how much time the operation will need to finish.
	 *
	 * This method enables the search for reuse timeout check, otherwise
	 * disabled.
	 */
	public virtual void EnableSearchForReuseTimeout() {
		this.checkSearchForReuseTimeout = true;
	}

	/*
	 * Check if the writer will reuse commits that are already stored as deltas.
	 *
	 * @return true if the writer would reuse commits stored as deltas, assuming
	 *         delta reuse is already enabled.
	 */
	public virtual bool IsReuseDeltaCommits() {
		return reuseDeltaCommits;
	}

	/*
	 * Set the writer to reuse existing delta versions of commits.
	 *
	 * @param reuse
	 *            if true, the writer will reuse any commits stored as deltas.
	 *            By default the writer does not reuse delta commits.
	 */
	public virtual void SetReuseDeltaCommits(bool reuse) {
		reuseDeltaCommits = reuse;
	}

	/*
	 * Check if the writer validates objects before copying them.
	 *
	 * @return true if validation is enabled; false if the reader will handle
	 *         object validation as a side-effect of it consuming the output.
	 */
	public virtual bool IsReuseValidatingObjects() {
		return reuseValidate;
	}

	/*
	 * Enable (or disable) object validation during packing.
	 *
	 * @param validate
	 *            if true the pack writer will validate an object before it is
	 *            put into the output. This additional validation work may be
	 *            necessary to avoid propagating corruption from one local pack
	 *            file to another local pack file.
	 */
	public virtual void SetReuseValidatingObjects(bool validate) {
		reuseValidate = validate;
	}

	/*
	 * Whether this writer is producing a thin pack.
	 *
	 * @return true if this writer is producing a thin pack.
	 */
	public virtual bool IsThin() {
		return thin;
	}

	/*
	 * Whether writer may pack objects with delta base object not within set of
	 * objects to pack
	 *
	 * @param packthin
	 *            a boolean indicating whether writer may pack objects with
	 *            delta base object not within set of objects to pack, but
	 *            belonging to party repository (uninteresting/boundary) as
	 *            determined by set; this kind of pack is used only for
	 *            transport; true - to produce thin pack, false - otherwise.
	 */
	public virtual void SetThin(bool packthin) {
		thin = packthin;
	}

	/*
	 * Whether to reuse cached packs.
	 *
	 * @return {@code true} to reuse cached packs. If true index creation isn't
	 *         available.
	 */
	public virtual bool IsUseCachedPacks() {
		return useCachedPacks;
	}

	/*
	 * Whether to use cached packs
	 *
	 * @param useCached
	 *            if set to {@code true} and a cached pack is present, it will
	 *            be appended onto the end of a thin-pack, reducing the amount
	 *            of working set space and CPU used by PackWriter. Enabling this
	 *            feature prevents PackWriter from creating an index for the
	 *            newly created pack, so its only suitable for writing to a
	 *            network client, where the client will make the index.
	 */
	public virtual void SetUseCachedPacks(bool useCached) {
		useCachedPacks = useCached;
	}

	/*
	 * Whether to use bitmaps
	 *
	 * @return {@code true} to use bitmaps for ObjectWalks, if available.
	 */
	public virtual bool IsUseBitmaps() {
		return useBitmaps;
	}

	/*
	 * Whether to use bitmaps
	 *
	 * @param useBitmaps
	 *            if set to true, bitmaps will be used when preparing a pack.
	 */
	public virtual void SetUseBitmaps(bool useBitmaps) {
		this.useBitmaps = useBitmaps;
	}

	/*
	 * Whether to generate bitmaps.
	 *
	 * @param createBitmaps
	 *            if set to true, bitmaps will be generated when creating a pack.
	 */
	public virtual void SetCreateBitmaps(bool createBitmaps) {
		this.createBitmaps = createBitmaps;
	}

	/*
	 * Whether the bitmap file is to be created by this PackWriter.
	 *
	 * @return {@code true} if the bitmap file is to be created by this
	 *         PackWriter.
	 */
	public virtual bool IsCreateBitmaps() {
		return createBitmaps;
	}

	/*
	 * Whether the index file cannot be created by this PackWriter.
	 *
	 * @return {@code true} if the index file cannot be created by this
	 *         PackWriter.
	 */
	public virtual bool IsIndexDisabled() {
		return indexDisabled || !cachedPacks.IsEmpty();
	}

	/*
	 * Whether to disable creation of the index file.
	 *
	 * @param noIndex
	 *            {@code true} to disable creation of the index file.
	 */
	public virtual void SetIndexDisabled(bool noIndex) {
		this.indexDisabled = noIndex;
	}

	/*
	 * Whether to ignore missing uninteresting objects
	 *
	 * @return {@code true} to ignore objects that are uninteresting and also
	 *         not found on local disk; false to throw a
	 *         {@link org.eclipse.jgit.errors.MissingObjectException} out of
	 *         {@link #preparePack(ProgressMonitor, Set, Set)} if an
	 *         uninteresting object is not in the source repository. By default,
	 *         true, permitting gracefully ignoring of uninteresting objects.
	 */
	public virtual bool IsIgnoreMissingUninteresting() {
		return ignoreMissingUninteresting;
	}

	/*
	 * Whether writer should ignore non existing uninteresting objects
	 *
	 * @param ignore
	 *            {@code true} if writer should ignore non existing
	 *            uninteresting objects during construction set of objects to
	 *            pack; false otherwise - non existing uninteresting objects may
	 *            cause {@link org.eclipse.jgit.errors.MissingObjectException}
	 */
	public virtual void SetIgnoreMissingUninteresting(bool ignore) {
		ignoreMissingUninteresting = ignore;
	}

	/*
	 * Set the tag targets that should be hoisted earlier during packing.
	 * <p>
	 * Callers may put objects into this set before invoking any of the
	 * preparePack methods to influence where an annotated tag's target is
	 * stored within the resulting pack. Typically these will be clustered
	 * together, and hoisted earlier in the file even if they are ancient
	 * revisions, allowing readers to find tag targets with better locality.
	 *
	 * @param objects
	 *            objects that annotated tags point at.
	 */
	public virtual void SetTagTargets(Set<ObjectId> objects) {
		tagTargets = objects;
	}

	/*
	 * Configure this pack for a shallow clone.
	 *
	 * @param depth
	 *            maximum depth of history to return. 1 means return only the
	 *            "wants".
	 * @param unshallow
	 *            objects which used to be shallow on the client, but are being
	 *            extended as part of this fetch
	 */
	public virtual void SetShallowPack<T0_>(int depth, Collection<T0_> unshallow) where T0_ : ObjectId {
		this.shallowPack = true;
		this.depth = depth;
		this.unshallowObjects = Collections.ListOf<ObjectId>(unshallow);
	}

	/*
	 * Set filter spec
	 *
	 * @param filter
	 *            the filter which indicates what and what not this writer
	 *            should include
	 */
	public virtual void SetFilterSpec(FilterSpec filter) {
		filterSpec = Objects.RequireNonNull<FilterSpec>(filter);
	}

	/*
	 * Set packfile URI config
	 *
	 * @param config
	 *            configuration related to packfile URIs
	 * @since 5.5
	 */
	public virtual void SetPackfileUriConfig(PackWriter.PackfileUriConfig config) {
		packfileUriConfig = config;
	}

	/*
	 * Returns objects number in a pack file that was created by this writer.
	 *
	 * @return number of objects in pack.
	 * @throws java.io.IOException
	 *             a cached pack cannot supply its object count.
	 */
	public virtual long GetObjectCount() {
		if (stats.totalObjects == 0) {
			long objCnt = 0;
			objCnt += objectsLists[Constants.OBJ_COMMIT].Size();
			objCnt += objectsLists[Constants.OBJ_TREE].Size();
			objCnt += objectsLists[Constants.OBJ_BLOB].Size();
			objCnt += objectsLists[Constants.OBJ_TAG].Size();
			foreach (CachedPack pack in cachedPacks) {
				objCnt += pack.GetObjectCount();
			}
			return objCnt;
		}
		return stats.totalObjects;
	}

	private long GetUnoffloadedObjectCount() {
		long objCnt = 0;
		objCnt += objectsLists[Constants.OBJ_COMMIT].Size();
		objCnt += objectsLists[Constants.OBJ_TREE].Size();
		objCnt += objectsLists[Constants.OBJ_BLOB].Size();
		objCnt += objectsLists[Constants.OBJ_TAG].Size();
		foreach (CachedPack pack in cachedPacks) {
			CachedPackUriProvider.PackInfo packInfo = packfileUriConfig.cachedPackUriProvider.GetInfo(pack, packfileUriConfig.protocolsSupported);
			if (packInfo == null) {
				objCnt += pack.GetObjectCount();
			}
		}
		return objCnt;
	}

	internal sealed class Entry_2 : global::NGit.ObjectIdOwnerMap.Entry {
		internal Entry_2(PackWriter outer_, AnyObjectId base0_) : base(base0_) {
			this.outer_ = outer_;
		}

		internal readonly PackWriter outer_;
	}

	/*
	 * Returns the object ids in the pack file that was created by this writer.
	 * <p>
	 * This method can only be invoked after
	 * {@link #writePack(ProgressMonitor, ProgressMonitor, OutputStream)} has
	 * been invoked and completed successfully.
	 *
	 * @return set of objects in pack.
	 * @throws java.io.IOException
	 *             a cached pack cannot supply its object ids.
	 */
	public virtual global::NGit.ObjectIdOwnerMap<global::NGit.ObjectIdOwnerMap.Entry> GetObjectSet() {
		if (!cachedPacks.IsEmpty()) {
			throw new System.IO.IOException(JGitText.Get().cachedPacksPreventsListingObjects);
		}
		if (writeBitmaps != null) {
			return writeBitmaps.GetObjectSet();
		}
		global::NGit.ObjectIdOwnerMap<global::NGit.ObjectIdOwnerMap.Entry> r = new global::NGit.ObjectIdOwnerMap<global::NGit.ObjectIdOwnerMap.Entry>();
		foreach (global::NGit.Util.BlockList<ObjectToPack> objList in objectsLists) {
			if (objList != null) {
				foreach (ObjectToPack otp in objList) {
					r.Add<global::NGit.ObjectIdOwnerMap.Entry>(new Entry_2(this, otp));
				}
			}
		}
		return r;
	}

	/*
	 * Add a pack index whose contents should be excluded from the result.
	 *
	 * @param idx
	 *            objects in this index will not be in the output pack.
	 */
	public virtual void ExcludeObjects(ObjectIdSet idx) {
		if (excludeInPacks == null) {
			excludeInPacks = new ObjectIdSet[] { idx };
			excludeInPackLast = idx;
		}
		else {
			int cnt = excludeInPacks.Length;
			ObjectIdSet[] newList = new ObjectIdSet[cnt + 1];
			JavaSystem.Arraycopy(excludeInPacks, 0, newList, 0, cnt);
			newList[cnt] = idx;
			excludeInPacks = newList;
		}
	}

	/*
	 * Prepare the list of objects to be written to the pack stream.
	 * <p>
	 * Iterator <b>exactly</b> determines which objects are included in a pack
	 * and order they appear in pack (except that objects order by type is not
	 * needed at input). This order should conform general rules of ordering
	 * objects in git - by recency and path (type and delta-base first is
	 * internally secured) and responsibility for guaranteeing this order is on
	 * a caller side. Iterator must return each id of object to write exactly
	 * once.
	 * </p>
	 *
	 * @param objectsSource
	 *            iterator of object to store in a pack; order of objects within
	 *            each type is important, ordering by type is not needed;
	 *            allowed types for objects are
	 *            {@link org.eclipse.jgit.lib.Constants#OBJ_COMMIT},
	 *            {@link org.eclipse.jgit.lib.Constants#OBJ_TREE},
	 *            {@link org.eclipse.jgit.lib.Constants#OBJ_BLOB} and
	 *            {@link org.eclipse.jgit.lib.Constants#OBJ_TAG}; objects
	 *            returned by iterator may be later reused by caller as object
	 *            id and type are internally copied in each iteration.
	 * @throws java.io.IOException
	 *             when some I/O problem occur during reading objects.
	 */
	public virtual void PreparePack(Iterator<RevObject> objectsSource) {
		while (objectsSource.HasNext()) {
			AddObject(objectsSource.Next());
		}
	}

	/*
	 * Prepare the list of objects to be written to the pack stream.
	 *
	 * <p>
	 * PackWriter will concat and write out the specified packs as-is.
	 *
	 * @param c
	 *            cached packs to be written.
	 */
	public virtual void PreparePack<T0_>(Collection<T0_> c) where T0_ : CachedPack {
		cachedPacks.AddAll(c);
	}

	/*
	 * Prepare the list of objects to be written to the pack stream.
	 * <p>
	 * Basing on these 2 sets, another set of objects to put in a pack file is
	 * created: this set consists of all objects reachable (ancestors) from
	 * interesting objects, except uninteresting objects and their ancestors.
	 * This method uses class {@link org.eclipse.jgit.revwalk.ObjectWalk}
	 * extensively to find out that appropriate set of output objects and their
	 * optimal order in output pack. Order is consistent with general git
	 * in-pack rules: sort by object type, recency, path and delta-base first.
	 * </p>
	 *
	 * @param countingMonitor
	 *            progress during object enumeration.
	 * @param want
	 *            collection of objects to be marked as interesting (start
	 *            points of graph traversal). Must not be {@code null}.
	 * @param have
	 *            collection of objects to be marked as uninteresting (end
	 *            points of graph traversal). Pass {@link #NONE} if all objects
	 *            reachable from {@code want} are desired, such as when serving
	 *            a clone.
	 * @throws java.io.IOException
	 *             when some I/O problem occur during reading objects.
	 */
	public virtual void PreparePack<T0_, T1_>(ProgressMonitor countingMonitor, Set<T0_> want, Set<T1_> have) where T0_ : ObjectId where T1_ : ObjectId {
		PreparePack(countingMonitor, want, have, NONE, NONE);
	}

	/*
	 * Prepare the list of objects to be written to the pack stream.
	 * <p>
	 * Like {@link #preparePack(ProgressMonitor, Set, Set)} but also allows
	 * specifying commits that should not be walked past ("shallow" commits).
	 * The caller is responsible for filtering out commits that should not be
	 * shallow any more ("unshallow" commits as in {@link #setShallowPack}) from
	 * the shallow set.
	 *
	 * @param countingMonitor
	 *            progress during object enumeration.
	 * @param want
	 *            objects of interest, ancestors of which will be included in
	 *            the pack. Must not be {@code null}.
	 * @param have
	 *            objects whose ancestors (up to and including {@code shallow}
	 *            commits) do not need to be included in the pack because they
	 *            are already available from elsewhere. Must not be
	 *            {@code null}.
	 * @param shallow
	 *            commits indicating the boundary of the history marked with
	 *            {@code have}. Shallow commits have parents but those parents
	 *            are considered not to be already available. Parents of
	 *            {@code shallow} commits and earlier generations will be
	 *            included in the pack if requested by {@code want}. Must not be
	 *            {@code null}.
	 * @throws java.io.IOException
	 *             an I/O problem occurred while reading objects.
	 */
	public virtual void PreparePack<T0_, T1_, T2_>(ProgressMonitor countingMonitor, Set<T0_> want, Set<T1_> have, Set<T2_> shallow) where T0_ : ObjectId where T1_ : ObjectId where T2_ : ObjectId {
		PreparePack(countingMonitor, want, have, shallow, NONE);
	}

	/*
	 * Prepare the list of objects to be written to the pack stream.
	 * <p>
	 * Like {@link #preparePack(ProgressMonitor, Set, Set)} but also allows
	 * specifying commits that should not be walked past ("shallow" commits).
	 * The caller is responsible for filtering out commits that should not be
	 * shallow any more ("unshallow" commits as in {@link #setShallowPack}) from
	 * the shallow set.
	 *
	 * @param countingMonitor
	 *            progress during object enumeration.
	 * @param want
	 *            objects of interest, ancestors of which will be included in
	 *            the pack. Must not be {@code null}.
	 * @param have
	 *            objects whose ancestors (up to and including {@code shallow}
	 *            commits) do not need to be included in the pack because they
	 *            are already available from elsewhere. Must not be
	 *            {@code null}.
	 * @param shallow
	 *            commits indicating the boundary of the history marked with
	 *            {@code have}. Shallow commits have parents but those parents
	 *            are considered not to be already available. Parents of
	 *            {@code shallow} commits and earlier generations will be
	 *            included in the pack if requested by {@code want}. Must not be
	 *            {@code null}.
	 * @param noBitmaps
	 *            collection of objects to be excluded from bitmap commit
	 *            selection.
	 * @throws java.io.IOException
	 *             an I/O problem occurred while reading objects.
	 */
	public virtual void PreparePack<T0_, T1_, T2_, T3_>(ProgressMonitor countingMonitor, Set<T0_> want, Set<T1_> have, Set<T2_> shallow, Set<T3_> noBitmaps) where T0_ : ObjectId where T1_ : ObjectId where T2_ : ObjectId where T3_ : ObjectId {
		using (ObjectWalk ow = GetObjectWalk())
		{
			ow.AssumeShallow(shallow);
			PreparePack(countingMonitor, ow, want, have, noBitmaps);
		}
	}

	private ObjectWalk GetObjectWalk() {
		return shallowPack ? new DepthWalk.ObjectWalk(reader, depth - 1) : new ObjectWalk(reader);
	}

	/*
	 * A visitation policy which uses the depth at which the object is seen to
	 * decide if re-traversal is necessary. In particular, if the object has
	 * already been visited at this depth or shallower, it is not necessary to
	 * re-visit at this depth.
	 */
	internal class DepthAwareVisitationPolicy : ObjectWalk.VisitationPolicy {
		internal readonly Map<ObjectId, int?> lowestDepthVisited = new HashMap<ObjectId, int?>();

		internal readonly ObjectWalk walk;

		internal DepthAwareVisitationPolicy(ObjectWalk walk) {
			this.walk = Objects.RequireNonNull<ObjectWalk>(walk);
		}

		public virtual bool ShouldVisit(RevObject o) {
			int? lastDepth = lowestDepthVisited.Get(o);
			if (lastDepth == null) {
				return true;
			}
			return walk.GetTreeDepth() < lastDepth.IntValue();
		}

		public virtual void Visited(RevObject o) {
			lowestDepthVisited.Put(o, Integer.ValueOf(walk.GetTreeDepth()));
		}
	}

	/*
	 * Prepare the list of objects to be written to the pack stream.
	 * <p>
	 * Basing on these 2 sets, another set of objects to put in a pack file is
	 * created: this set consists of all objects reachable (ancestors) from
	 * interesting objects, except uninteresting objects and their ancestors.
	 * This method uses class {@link org.eclipse.jgit.revwalk.ObjectWalk}
	 * extensively to find out that appropriate set of output objects and their
	 * optimal order in output pack. Order is consistent with general git
	 * in-pack rules: sort by object type, recency, path and delta-base first.
	 * </p>
	 *
	 * @param countingMonitor
	 *            progress during object enumeration.
	 * @param walk
	 *            ObjectWalk to perform enumeration.
	 * @param interestingObjects
	 *            collection of objects to be marked as interesting (start
	 *            points of graph traversal). Must not be {@code null}.
	 * @param uninterestingObjects
	 *            collection of objects to be marked as uninteresting (end
	 *            points of graph traversal). Pass {@link #NONE} if all objects
	 *            reachable from {@code want} are desired, such as when serving
	 *            a clone.
	 * @param noBitmaps
	 *            collection of objects to be excluded from bitmap commit
	 *            selection.
	 * @throws java.io.IOException
	 *             when some I/O problem occur during reading objects.
	 */
	public virtual void PreparePack<T0_, T1_, T2_>(ProgressMonitor countingMonitor, ObjectWalk walk, Set<T0_> interestingObjects, Set<T1_> uninterestingObjects, Set<T2_> noBitmaps) where T0_ : ObjectId where T1_ : ObjectId where T2_ : ObjectId {
		if (countingMonitor == null) {
			countingMonitor = NullProgressMonitor.INSTANCE;
		}
		if (shallowPack && !(walk is DepthWalk.ObjectWalk)) {
			throw new System.ArgumentException(JGitText.Get().shallowPacksRequireDepthWalk);
		}
		if (filterSpec.GetTreeDepthLimit() >= 0) {
			walk.SetVisitationPolicy(new PackWriter.DepthAwareVisitationPolicy(walk));
		}
		FindObjectsToPack(countingMonitor, walk, interestingObjects, uninterestingObjects, noBitmaps);
	}

	/*
	 * Determine if the pack file will contain the requested object.
	 *
	 * @param id
	 *            the object to test the existence of.
	 * @return true if the object will appear in the output pack file.
	 * @throws java.io.IOException
	 *             a cached pack cannot be examined.
	 */
	public virtual bool WillInclude(AnyObjectId id) {
		ObjectToPack obj = objectsMap.Get(id);
		return obj != null && !obj.IsEdge();
	}

	/*
	 * Lookup the ObjectToPack object for a given ObjectId.
	 *
	 * @param id
	 *            the object to find in the pack.
	 * @return the object we are packing, or null.
	 */
	public virtual ObjectToPack Get(AnyObjectId id) {
		ObjectToPack obj = objectsMap.Get(id);
		return obj != null && !obj.IsEdge() ? obj : null;
	}

	/*
	 * Computes SHA-1 of lexicographically sorted objects ids written in this
	 * pack, as used to name a pack file in repository.
	 *
	 * @return ObjectId representing SHA-1 name of a pack that was created.
	 */
	public virtual ObjectId ComputeName() {
		byte[] buf = new byte[Constants.OBJECT_ID_LENGTH];
		MessageDigest md = Constants.NewMessageDigest();
		foreach (ObjectToPack otp in SortByName()) {
			otp.CopyRawTo(buf, 0);
			md.Update(buf, 0, Constants.OBJECT_ID_LENGTH);
		}
		return ObjectId.FromRaw(md.Digest());
	}

	/*
	 * Returns the index format version that will be written.
	 * <p>
	 * This method can only be invoked after
	 * {@link #writePack(ProgressMonitor, ProgressMonitor, OutputStream)} has
	 * been invoked and completed successfully.
	 *
	 * @return the index format version.
	 */
	public virtual int GetIndexVersion() {
		int indexVersion = config.GetIndexVersion();
		if (indexVersion <= 0) {
			foreach (global::NGit.Util.BlockList<ObjectToPack> objs in objectsLists) {
				indexVersion = JavaMath.Max(indexVersion, BasePackIndexWriter.OldestPossibleFormat(objs));
			}
		}
		return indexVersion;
	}

	/*
	 * Create an index file to match the pack file just written.
	 * <p>
	 * Called after
	 * {@link #writePack(ProgressMonitor, ProgressMonitor, OutputStream)}.
	 * <p>
	 * Writing an index is only required for local pack storage. Packs sent on
	 * the network do not need to create an index.
	 *
	 * @param indexStream
	 *            output for the index data. Caller is responsible for closing
	 *            this stream.
	 * @throws java.io.IOException
	 *             the index data could not be written to the supplied stream.
	 */
	public virtual void WriteIndex(OutputStream indexStream) {
		WriteIndex(BasePackIndexWriter.CreateVersion(indexStream, GetIndexVersion()));
	}

	/*
	 * Create an index file to match the pack file just written.
	 * <p>
	 * Called after
	 * {@link #writePack(ProgressMonitor, ProgressMonitor, OutputStream)}.
	 * <p>
	 * Writing an index is only required for local pack storage. Packs sent on
	 * the network do not need to create an index.
	 *
	 * @param iw
	 *            an {@link PackIndexWriter} instance to write the index
	 * @throws java.io.IOException
	 *             the index data could not be written to the supplied stream.
	 */
	public virtual void WriteIndex(PackIndexWriter iw) {
		if (IsIndexDisabled()) {
			throw new System.IO.IOException(JGitText.Get().cachedPacksPreventsIndexCreation);
		}
		long writeStart = JavaSystem.CurrentTimeMillis();
		iw.Write(SortByName(), packcsum);
		stats.timeWriting += JavaSystem.CurrentTimeMillis() - writeStart;
	}

	/*
	 * Create an object size index file for the contents of the pack file just
	 * written.
	 * <p>
	 * Called after
	 * {@link #writePack(ProgressMonitor, ProgressMonitor, OutputStream)} that
	 * populates the list of objects to pack and before
	 * {@link #writeBitmapIndex(PackBitmapIndexWriter)} that destroys it.
	 * <p>
	 * Writing this index is only required for local pack storage. Packs sent on
	 * the network do not need to create an object size index.
	 *
	 * @param objIdxStream
	 *            output for the object size index data. Caller is responsible
	 *            for closing this stream.
	 * @throws IOException
	 *             errors while writing
	 */
	public virtual void WriteObjectSizeIndex(OutputStream objIdxStream) {
		if (config.GetMinBytesForObjSizeIndex() < 0) {
			return;
		}
		long writeStart = JavaSystem.CurrentTimeMillis();
		// We only need to populate the size of blobs
		global::NGit.AsyncObjectSizeQueue<ObjectToPack> sizeQueue = reader.GetObjectSize<ObjectToPack>(objectsLists[Constants.OBJ_BLOB], false);
		try {
			while (sizeQueue.Next()) {
				ObjectToPack otp = sizeQueue.GetCurrent();
				long sz = sizeQueue.GetSize();
				otp.SetFullSize(sz);
			}
		}
		finally {
			sizeQueue.Release();
		}
		PackObjectSizeIndexWriter iw = PackObjectSizeIndexWriter.CreateWriter(objIdxStream, config.GetMinBytesForObjSizeIndex());
		// All indexed objects because their positions must match primary index order
		iw.Write(SortByName());
		stats.timeWriting += JavaSystem.CurrentTimeMillis() - writeStart;
	}

	/*
	 * Whether the writer will write a reverse index file. The configuration
	 * flag must be on and the writer must be able to write corresponding
	 * forward index.
	 *
	 * @return whether the writer will write a reverse index file
	 */
	public virtual bool IsReverseIndexEnabled() {
		// Only write the reverse index if the writer is configured to and the
		// forward index that it would correspond to will be written.
		return config.IsWriteReverseIndex() && !IsIndexDisabled();
	}

	/*
	 * Write the pack's reverse index file to the output stream.
	 *
	 * @param stream
	 *            where to write the file contents to
	 * @throws IOException
	 *             if writing to the stream fails
	 */
	public virtual void WriteReverseIndex(OutputStream stream) {
		if (!IsReverseIndexEnabled()) {
			return;
		}
		long writeStart = JavaSystem.CurrentTimeMillis();
		PackReverseIndexWriter writer = PackReverseIndexWriter.CreateWriter(stream);
		writer.Write(SortByName(), packcsum);
		stats.timeWriting += JavaSystem.CurrentTimeMillis() - writeStart;
	}

	/*
	 * Create a bitmap index file to match the pack file just written.
	 * <p>
	 * Called after {@link #prepareBitmapIndex(ProgressMonitor)}.
	 *
	 * @param bitmapIndexWriter
	 *            a writer to store the bitmap index in this object database
	 * @throws java.io.IOException
	 *             the index data could not be written using the supplied writer
	 */
	public virtual void WriteBitmapIndex(PackBitmapIndexWriter bitmapIndexWriter) {
		if (writeBitmaps == null) {
			throw new System.IO.IOException(JGitText.Get().bitmapsMustBePrepared);
		}
		long writeStart = JavaSystem.CurrentTimeMillis();
		bitmapIndexWriter.Write(writeBitmaps, packcsum);
		stats.timeWriting += JavaSystem.CurrentTimeMillis() - writeStart;
	}

	private List<ObjectToPack> SortByName() {
		if (sortedByName == null) {
			int cnt = 0;
			cnt += objectsLists[Constants.OBJ_COMMIT].Size();
			cnt += objectsLists[Constants.OBJ_TREE].Size();
			cnt += objectsLists[Constants.OBJ_BLOB].Size();
			cnt += objectsLists[Constants.OBJ_TAG].Size();
			sortedByName = new global::NGit.Util.BlockList<ObjectToPack>(cnt);
			sortedByName.AddAll(objectsLists[Constants.OBJ_COMMIT]);
			sortedByName.AddAll(objectsLists[Constants.OBJ_TREE]);
			sortedByName.AddAll(objectsLists[Constants.OBJ_BLOB]);
			sortedByName.AddAll(objectsLists[Constants.OBJ_TAG]);
			Collections.Sort<ObjectToPack>(sortedByName);
		}
		return sortedByName;
	}

	private void BeginPhase(PackWriter.PackingPhase phase, ProgressMonitor monitor, long cnt) {
		state.phase = phase;
		string task;
		switch (phase.Ordinal()) {
		case 0 /* COUNTING */:
			task = JGitText.Get().countingObjects;
			break;
		case 1 /* GETTING_SIZES */:
			task = JGitText.Get().searchForSizes;
			break;
		case 2 /* FINDING_SOURCES */:
			task = JGitText.Get().searchForReuse;
			break;
		case 3 /* COMPRESSING */:
			task = JGitText.Get().compressingObjects;
			break;
		case 4 /* WRITING */:
			task = JGitText.Get().writingObjects;
			break;
		case 5 /* BUILDING_BITMAPS */:
			task = JGitText.Get().buildingBitmaps;
			break;
		default:
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().illegalPackingPhase, phase));
		}
		monitor.BeginTask(task, (int)cnt);
	}

	private void EndPhase(ProgressMonitor monitor) {
		monitor.EndTask();
	}

	/*
	 * Write the prepared pack to the supplied stream.
	 * <p>
	 * Called after
	 * {@link #preparePack(ProgressMonitor, ObjectWalk, Set, Set, Set)} or
	 * {@link #preparePack(ProgressMonitor, Set, Set)}.
	 * <p>
	 * Performs delta search if enabled and writes the pack stream.
	 * <p>
	 * All reused objects data checksum (Adler32/CRC32) is computed and
	 * validated against existing checksum.
	 *
	 * @param compressMonitor
	 *            progress monitor to report object compression work.
	 * @param writeMonitor
	 *            progress monitor to report the number of objects written.
	 * @param packStream
	 *            output stream of pack data. The stream should be buffered by
	 *            the caller. The caller is responsible for closing the stream.
	 * @throws java.io.IOException
	 *             an error occurred reading a local object's data to include in
	 *             the pack, or writing compressed object data to the output
	 *             stream.
	 * @throws WriteAbortedException
	 *             the write operation is aborted by
	 *             {@link org.eclipse.jgit.transport.ObjectCountCallback} .
	 */
	public virtual void WritePack(ProgressMonitor compressMonitor, ProgressMonitor writeMonitor, OutputStream packStream) {
		if (compressMonitor == null) {
			compressMonitor = NullProgressMonitor.INSTANCE;
		}
		if (writeMonitor == null) {
			writeMonitor = NullProgressMonitor.INSTANCE;
		}
		excludeInPacks = null;
		excludeInPackLast = null;
		bool needSearchForReuse = reuseSupport != null && (reuseDeltas || config.IsReuseObjects() || !cachedPacks.IsEmpty());
		if (compressMonitor is BatchingProgressMonitor) {
			long delay = 1000;
			if (needSearchForReuse && config.IsDeltaCompress()) {
				delay = 500;
			}
			((BatchingProgressMonitor)compressMonitor).SetDelayStart(delay, TimeUnit.MILLISECONDS);
		}
		if (needSearchForReuse) {
			SearchForReuse(compressMonitor);
		}
		if (config.IsDeltaCompress()) {
			SearchForDeltas(compressMonitor);
		}
		crc32 = new CRC32();
		PackOutputStream @out = new PackOutputStream(writeMonitor, IsIndexDisabled() ? packStream : new CheckedOutputStream(packStream, crc32), this);
		long objCnt = packfileUriConfig == null ? GetObjectCount() : GetUnoffloadedObjectCount();
		stats.totalObjects = objCnt;
		if (callback != null) {
			callback.SetObjectCount(objCnt);
		}
		BeginPhase(PackWriter.PackingPhase.WRITING, writeMonitor, objCnt);
		long writeStart = JavaSystem.CurrentTimeMillis();
		try {
			List<CachedPack> unwrittenCachedPacks;
			if (packfileUriConfig != null) {
				unwrittenCachedPacks = new ArrayList<CachedPack>();
				CachedPackUriProvider p = packfileUriConfig.cachedPackUriProvider;
				PacketLineOut o = packfileUriConfig.pckOut;
				o.WriteString("packfile-uris\n");
				//$NON-NLS-1$
				foreach (CachedPack pack in cachedPacks) {
					CachedPackUriProvider.PackInfo packInfo = p.GetInfo(pack, packfileUriConfig.protocolsSupported);
					if (packInfo != null) {
						o.WriteString(packInfo.GetHash() + ' ' + packInfo.GetUri() + '\n');
						stats.offloadedPackfiles += 1;
						stats.offloadedPackfileSize += packInfo.GetSize();
					}
					else {
						unwrittenCachedPacks.Add(pack);
					}
				}
				packfileUriConfig.pckOut.WriteDelim();
				packfileUriConfig.pckOut.WriteString("packfile\n");
				//$NON-NLS-1$
			}
			else {
				unwrittenCachedPacks = cachedPacks;
			}
			@out.WriteFileHeader(PACK_VERSION_GENERATED, objCnt);
			@out.Flush();
			WriteObjects(@out);
			if (!edgeObjects.IsEmpty() || !cachedPacks.IsEmpty()) {
				foreach (PackStatistics.ObjectType.Accumulator typeStat in stats.objectTypes) {
					if (typeStat == null) {
						continue;
					}
					stats.thinPackBytes += typeStat.bytes;
				}
			}
			stats.reusedPacks = Collections.UnmodifiableList<CachedPack>(cachedPacks);
			foreach (CachedPack pack in unwrittenCachedPacks) {
				long deltaCnt = pack.GetDeltaCount();
				stats.reusedObjects += pack.GetObjectCount();
				stats.reusedDeltas += deltaCnt;
				stats.totalDeltas += deltaCnt;
				reuseSupport.CopyPackAsIs(@out, pack);
			}
			WriteChecksum(@out);
			@out.Flush();
		}
		finally {
			stats.timeWriting = JavaSystem.CurrentTimeMillis() - writeStart;
			stats.depth = depth;
			foreach (PackStatistics.ObjectType.Accumulator typeStat in stats.objectTypes) {
				if (typeStat == null) {
					continue;
				}
				typeStat.cntDeltas += typeStat.reusedDeltas;
				stats.reusedObjects += typeStat.reusedObjects;
				stats.reusedDeltas += typeStat.reusedDeltas;
				stats.totalDeltas += typeStat.cntDeltas;
			}
		}
		stats.totalBytes = @out.Length();
		reader.Close();
		EndPhase(writeMonitor);
	}

	/*
	 * Get statistics of what this PackWriter did in order to create the final
	 * pack stream.
	 *
	 * @return description of what this PackWriter did in order to create the
	 *         final pack stream. This should only be invoked after the calls to
	 *         create the pack/index/bitmap have completed.
	 */
	public virtual PackStatistics GetStatistics() {
		return new PackStatistics(stats);
	}

	/*
	 * Get snapshot of the current state of this PackWriter.
	 *
	 * @return snapshot of the current state of this PackWriter.
	 */
	public virtual PackWriter.State GetState() {
		return state.Snapshot();
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Release all resources used by this writer.
	 */
	public virtual void Close() {
		reader.Close();
		if (myDeflater != null) {
			myDeflater.End();
			myDeflater = null;
		}
		instances.Remove(selfRef);
	}

	private void SearchForReuse(ProgressMonitor monitor) {
		long cnt = 0;
		cnt += objectsLists[Constants.OBJ_COMMIT].Size();
		cnt += objectsLists[Constants.OBJ_TREE].Size();
		cnt += objectsLists[Constants.OBJ_BLOB].Size();
		cnt += objectsLists[Constants.OBJ_TAG].Size();
		long start = JavaSystem.CurrentTimeMillis();
		searchForReuseStartTimeEpoc = start;
		BeginPhase(PackWriter.PackingPhase.FINDING_SOURCES, monitor, cnt);
		if (cnt <= 4096) {
			// For small object counts, do everything as one list.
			global::NGit.Util.BlockList<ObjectToPack> tmp = new global::NGit.Util.BlockList<ObjectToPack>((int)cnt);
			tmp.AddAll(objectsLists[Constants.OBJ_TAG]);
			tmp.AddAll(objectsLists[Constants.OBJ_COMMIT]);
			tmp.AddAll(objectsLists[Constants.OBJ_TREE]);
			tmp.AddAll(objectsLists[Constants.OBJ_BLOB]);
			SearchForReuse(monitor, tmp);
			if (pruneCurrentObjectList) {
				// If the list was pruned, we need to re-prune the main lists.
				PruneEdgesFromObjectList(objectsLists[Constants.OBJ_COMMIT]);
				PruneEdgesFromObjectList(objectsLists[Constants.OBJ_TREE]);
				PruneEdgesFromObjectList(objectsLists[Constants.OBJ_BLOB]);
				PruneEdgesFromObjectList(objectsLists[Constants.OBJ_TAG]);
			}
		}
		else {
			SearchForReuse(monitor, objectsLists[Constants.OBJ_TAG]);
			SearchForReuse(monitor, objectsLists[Constants.OBJ_COMMIT]);
			SearchForReuse(monitor, objectsLists[Constants.OBJ_TREE]);
			SearchForReuse(monitor, objectsLists[Constants.OBJ_BLOB]);
		}
		EndPhase(monitor);
		stats.timeSearchingForReuse = JavaSystem.CurrentTimeMillis() - start;
		if (config.IsReuseDeltas() && config.GetCutDeltaChains()) {
			CutDeltaChains(objectsLists[Constants.OBJ_TREE]);
			CutDeltaChains(objectsLists[Constants.OBJ_BLOB]);
		}
	}

	private void SearchForReuse(ProgressMonitor monitor, List<ObjectToPack> list) {
		pruneCurrentObjectList = false;
		reuseSupport.SelectObjectRepresentation(this, monitor, list);
		if (pruneCurrentObjectList) {
			PruneEdgesFromObjectList(list);
		}
	}

	private void CutDeltaChains(global::NGit.Util.BlockList<ObjectToPack> list) {
		int max = config.GetMaxDeltaDepth();
		for (int idx = list.Size() - 1; idx >= 0; idx--) {
			int d = 0;
			ObjectToPack b = list.Get(idx).GetDeltaBase();
			while (b != null) {
				if (d < b.GetChainLength()) {
					break;
				}
				b.SetChainLength(++d);
				if (d >= max && b.IsDeltaRepresentation()) {
					ReselectNonDelta(b);
					break;
				}
				b = b.GetDeltaBase();
			}
		}
		if (config.IsDeltaCompress()) {
			foreach (ObjectToPack otp in list) {
				otp.ClearChainLength();
			}
		}
	}

	private void SearchForDeltas(ProgressMonitor monitor) {
		// Commits and annotated tags tend to have too many differences to
		// really benefit from delta compression. Consequently just don't
		// bother examining those types here.
		//
		ObjectToPack[] list = new ObjectToPack[objectsLists[Constants.OBJ_TREE].Size() + objectsLists[Constants.OBJ_BLOB].Size() + edgeObjects.Size()];
		int cnt = 0;
		cnt = FindObjectsNeedingDelta(list, cnt, Constants.OBJ_TREE);
		cnt = FindObjectsNeedingDelta(list, cnt, Constants.OBJ_BLOB);
		if (cnt == 0) {
			return;
		}
		int nonEdgeCnt = cnt;
		// Queue up any edge objects that we might delta against.  We won't
		// be sending these as we assume the other side has them, but we need
		// them in the search phase below.
		//
		foreach (ObjectToPack eo in edgeObjects) {
			eo.SetWeight(0);
			list[cnt++] = eo;
		}
		// Compute the sizes of the objects so we can do a proper sort.
		// We let the reader skip missing objects if it chooses. For
		// some readers this can be a huge win. We detect missing objects
		// by having set the weights above to 0 and allowing the delta
		// search code to discover the missing object and skip over it, or
		// abort with an exception if we actually had to have it.
		//
		long sizingStart = JavaSystem.CurrentTimeMillis();
		BeginPhase(PackWriter.PackingPhase.GETTING_SIZES, monitor, cnt);
		global::NGit.AsyncObjectSizeQueue<ObjectToPack> sizeQueue = reader.GetObjectSize<ObjectToPack>(Arrays.AsList<ObjectToPack>(list).SubList(0, cnt), false);
		try {
			long limit = JavaMath.Min(config.GetBigFileThreshold(), Integer.MAX_VALUE);
			for (; ; ) {
				try {
					if (!sizeQueue.Next()) {
						break;
					}
				}
				catch (MissingObjectException notFound) {
					monitor.Update(1);
					if (ignoreMissingUninteresting) {
						ObjectToPack otp = sizeQueue.GetCurrent();
						if (otp != null && otp.IsEdge()) {
							otp.SetDoNotDelta();
							continue;
						}
						otp = objectsMap.Get(notFound.GetObjectId());
						if (otp != null && otp.IsEdge()) {
							otp.SetDoNotDelta();
							continue;
						}
					}
					throw notFound;
				}
				ObjectToPack otp_1 = sizeQueue.GetCurrent();
				if (otp_1 == null) {
					otp_1 = objectsMap.Get(sizeQueue.GetObjectId());
				}
				long sz = sizeQueue.GetSize();
				if (DeltaIndex.BLKSZ < sz && sz < limit) {
					otp_1.SetWeight((int)sz);
				}
				else {
					otp_1.SetDoNotDelta();
				}
				// too small, or too big
				monitor.Update(1);
			}
		}
		finally {
			sizeQueue.Release();
		}
		EndPhase(monitor);
		stats.timeSearchingForSizes = JavaSystem.CurrentTimeMillis() - sizingStart;
		// Sort the objects by path hash so like files are near each other,
		// and then by size descending so that bigger files are first. This
		// applies "Linus' Law" which states that newer files tend to be the
		// bigger ones, because source files grow and hardly ever shrink.
		//
		Arrays.Sort<ObjectToPack>(list, 0, cnt, new ComparatorLambda<ObjectToPack>((a, b) => {
			int cmp = (a.IsDoNotDelta() ? 1 : 0) - (b.IsDoNotDelta() ? 1 : 0);
			if (cmp != 0) {
				return cmp;
			}
			cmp = a.GetType() - b.GetType();
			if (cmp != 0) {
				return cmp;
			}
			cmp = (a.GetPathHash() >>> 1) - (b.GetPathHash() >>> 1);
			if (cmp != 0) {
				return cmp;
			}
			cmp = (a.GetPathHash() & 1) - (b.GetPathHash() & 1);
			if (cmp != 0) {
				return cmp;
			}
			cmp = (a.IsEdge() ? 0 : 1) - (b.IsEdge() ? 0 : 1);
			if (cmp != 0) {
				return cmp;
			}
			return b.GetWeight() - a.GetWeight();
		}));
		// Above we stored the objects we cannot delta onto the end.
		// Remove them from the list so we don't waste time on them.
		while (0 < cnt && list[cnt - 1].IsDoNotDelta()) {
			if (!list[cnt - 1].IsEdge()) {
				nonEdgeCnt--;
			}
			cnt--;
		}
		if (cnt == 0) {
			return;
		}
		long searchStart = JavaSystem.CurrentTimeMillis();
		SearchForDeltas(monitor, list, cnt);
		stats.deltaSearchNonEdgeObjects = nonEdgeCnt;
		stats.timeCompressing = JavaSystem.CurrentTimeMillis() - searchStart;
		for (int i = 0; i < cnt; i++) {
			if (!list[i].IsEdge() && list[i].IsDeltaRepresentation()) {
				stats.deltasFound++;
			}
		}
	}

	private int FindObjectsNeedingDelta(ObjectToPack[] list, int cnt, int type) {
		foreach (ObjectToPack otp in objectsLists[type]) {
			if (otp.IsDoNotDelta()) {
				continue;
			}
			if (otp.IsDeltaRepresentation()) {
				continue;
			}
			otp.SetWeight(0);
			list[cnt++] = otp;
		}
		return cnt;
	}

	private void ReselectNonDelta(ObjectToPack otp) {
		otp.ClearDeltaBase();
		otp.ClearReuseAsIs();
		bool old = reuseDeltas;
		reuseDeltas = false;
		reuseSupport.SelectObjectRepresentation(this, NullProgressMonitor.INSTANCE, Collections.Singleton<ObjectToPack>(otp));
		reuseDeltas = old;
	}

	private void SearchForDeltas(ProgressMonitor monitor, ObjectToPack[] list, int cnt) {
		int threads = config.GetThreads();
		if (threads == 0) {
			threads = Runtime.GetRuntime().AvailableProcessors();
		}
		if (threads <= 1 || cnt <= config.GetDeltaSearchWindowSize()) {
			SingleThreadDeltaSearch(monitor, list, cnt);
		}
		else {
			ParallelDeltaSearch(monitor, list, cnt, threads);
		}
	}

	private void SingleThreadDeltaSearch(ProgressMonitor monitor, ObjectToPack[] list, int cnt) {
		long totalWeight = 0;
		for (int i = 0; i < cnt; i++) {
			ObjectToPack o = list[i];
			totalWeight += DeltaTask.GetAdjustedWeight(o);
		}
		long bytesPerUnit = 1;
		while (DeltaTask.MAX_METER <= (totalWeight / bytesPerUnit)) {
			bytesPerUnit <<= 10;
		}
		int cost = (int)(totalWeight / bytesPerUnit);
		if (totalWeight % bytesPerUnit != 0) {
			cost++;
		}
		BeginPhase(PackWriter.PackingPhase.COMPRESSING, monitor, cost);
		(new DeltaWindow(config, new DeltaCache(config), reader, monitor, bytesPerUnit, list, 0, cnt)).Search();
		EndPhase(monitor);
	}

	private void ParallelDeltaSearch(ProgressMonitor monitor, ObjectToPack[] list, int cnt, int threads) {
		DeltaCache dc = new ThreadSafeDeltaCache(config);
		ThreadSafeProgressMonitor pm = new ThreadSafeProgressMonitor(monitor);
		DeltaTask.Block taskBlock = new DeltaTask.Block(threads, config, reader, dc, pm, list, 0, cnt);
		taskBlock.PartitionTasks();
		BeginPhase(PackWriter.PackingPhase.COMPRESSING, monitor, taskBlock.Cost());
		pm.StartWorkers(taskBlock.tasks.Size());
		Executor executor = config.GetExecutor();
		List<System.Exception> errors = Collections.SynchronizedList<System.Exception>(new ArrayList<System.Exception>(threads));
		if (executor is ExecutorService) {
			// Caller supplied us a service, use it directly.
			RunTasks((ExecutorService)executor, pm, taskBlock, errors);
		}
		else if (executor == null) {
			// Caller didn't give us a way to run the tasks, spawn up a
			// temporary thread pool and make sure it tears down cleanly.
			ExecutorService pool = Executors.NewFixedThreadPool(threads);
			System.Exception e1 = null;
			try {
				RunTasks(pool, pm, taskBlock, errors);
			}
			catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
				e1 = e;
			}
			finally {
				pool.Shutdown();
				for (; ; ) {
					try {
						if (pool.AwaitTermination(60, TimeUnit.SECONDS)) {
							break;
						}
					}
					catch (System.Threading.ThreadInterruptedException e) {
						if (e1 != null) {
							e.AddSuppressed(e1);
						}
						throw new System.IO.IOException(JGitText.Get().packingCancelledDuringObjectsWriting, e);
					}
					catch (System.Exception e) {
						if (e1 != null) {
							e.AddSuppressed(e1);
						}
						throw e;
					}
				}
			}
		}
		else {
			// The caller gave us an executor, but it might not do
			// asynchronous execution.  Wrap everything and hope it
			// can schedule these for us.
			foreach (DeltaTask task in taskBlock.tasks) {
				executor.Execute(new RunnableLambda(() => {
					try {
						task.Call();
					}
					catch (System.Exception failure) {
						errors.Add(failure);
					}
				}));
			}
			try {
				pm.WaitForCompletion();
			}
			catch (System.Threading.ThreadInterruptedException ie) {
				// We can't abort the other tasks as we have no handle.
				// Cross our fingers and just break out anyway.
				//
				throw new System.IO.IOException(JGitText.Get().packingCancelledDuringObjectsWriting, ie);
			}
		}
		// If any task threw an error, try to report it back as
		// though we weren't using a threaded search algorithm.
		//
		if (!errors.IsEmpty()) {
			System.Exception err = errors.Get(0);
			if (Sharpen.Throwables.IsError(err)) {
				throw (System.Exception)err;
			}
			if (Sharpen.Throwables.IsRuntime(err)) {
				throw (System.Exception)err;
			}
			if (err is System.IO.IOException) {
				throw (System.IO.IOException)err;
			}
			throw new System.IO.IOException(err.Message, err);
		}
		EndPhase(monitor);
	}

	private static void RunTasks(ExecutorService pool, ThreadSafeProgressMonitor pm, DeltaTask.Block tb, List<System.Exception> errors) {
		List<Future<object>> futures = new ArrayList<Future<object>>(tb.tasks.Size());
		foreach (DeltaTask task in tb.tasks) {
			futures.Add(pool.Submit<object>(task));
		}
		try {
			pm.WaitForCompletion();
			foreach (Future<object> f in futures) {
				try {
					f.Get();
				}
				catch (ExecutionException failed) {
					errors.Add(failed.GetCause());
				}
			}
		}
		catch (System.Threading.ThreadInterruptedException ie) {
			foreach (Future<object> f in futures) {
				f.Cancel(true);
			}
			throw new System.IO.IOException(JGitText.Get().packingCancelledDuringObjectsWriting, ie);
		}
	}

	private void WriteObjects(PackOutputStream @out) {
		WriteObjects(@out, objectsLists[Constants.OBJ_COMMIT]);
		WriteObjects(@out, objectsLists[Constants.OBJ_TAG]);
		WriteObjects(@out, objectsLists[Constants.OBJ_TREE]);
		WriteObjects(@out, objectsLists[Constants.OBJ_BLOB]);
	}

	private void WriteObjects(PackOutputStream @out, List<ObjectToPack> list) {
		if (list.IsEmpty()) {
			return;
		}
		typeStats = stats.objectTypes[list.Get(0).GetType()];
		long beginOffset = @out.Length();
		if (reuseSupport != null) {
			reuseSupport.WriteObjects(@out, list);
		}
		else {
			foreach (ObjectToPack otp in list) {
				@out.WriteObject(otp);
			}
		}
		typeStats.bytes += @out.Length() - beginOffset;
		typeStats.cntObjects = list.Size();
	}

	internal virtual void WriteObject(PackOutputStream @out, ObjectToPack otp) {
		if (!otp.IsWritten()) {
			WriteObjectImpl(@out, otp);
		}
	}

	private void WriteObjectImpl(PackOutputStream @out, ObjectToPack otp) {
		if (otp.WantWrite()) {
			// A cycle exists in this delta chain. This should only occur if a
			// selected object representation disappeared during writing
			// (for example due to a concurrent repack) and a different base
			// was chosen, forcing a cycle. Select something other than a
			// delta, and write this object.
			ReselectNonDelta(otp);
		}
		otp.MarkWantWrite();
		while (otp.IsReuseAsIs()) {
			WriteBase(@out, otp.GetDeltaBase());
			if (otp.IsWritten()) {
				return;
			}
			// Delta chain cycle caused this to write already.
			crc32.Reset();
			otp.SetOffset(@out.Length());
			try {
				reuseSupport.CopyObjectAsIs(@out, otp, reuseValidate);
				@out.EndObject();
				otp.SetCRC((int)crc32.GetValue());
				typeStats.reusedObjects++;
				if (otp.IsDeltaRepresentation()) {
					typeStats.reusedDeltas++;
					typeStats.deltaBytes += @out.Length() - otp.GetOffset();
				}
				return;
			}
			catch (StoredObjectRepresentationNotAvailableException gone) {
				if (otp.GetOffset() == @out.Length()) {
					otp.SetOffset(0);
					otp.ClearDeltaBase();
					otp.ClearReuseAsIs();
					reuseSupport.SelectObjectRepresentation(this, NullProgressMonitor.INSTANCE, Collections.Singleton<ObjectToPack>(otp));
					continue;
				}
				// Object writing already started, we cannot recover.
				//
				CorruptObjectException coe;
				coe = new CorruptObjectException(otp, "");
				//$NON-NLS-1$
				coe.InitCause(gone);
				throw coe;
			}
		}
		// If we reached here, reuse wasn't possible.
		//
		if (otp.IsDeltaRepresentation()) {
			WriteDeltaObjectDeflate(@out, otp);
		}
		else {
			WriteWholeObjectDeflate(@out, otp);
		}
		@out.EndObject();
		otp.SetCRC((int)crc32.GetValue());
	}

	private void WriteBase(PackOutputStream @out, ObjectToPack @base) {
		if (@base != null && !@base.IsWritten() && !@base.IsEdge()) {
			WriteObjectImpl(@out, @base);
		}
	}

	private void WriteWholeObjectDeflate(PackOutputStream @out, ObjectToPack otp) {
		global::Sharpen.Deflater deflater = Deflater();
		ObjectLoader ldr = reader.Open(otp, otp.GetType());
		crc32.Reset();
		otp.SetOffset(@out.Length());
		@out.WriteHeader(otp, ldr.GetSize());
		deflater.Reset();
		DeflaterOutputStream dst = new DeflaterOutputStream(@out, deflater);
		ldr.CopyTo(dst);
		dst.Finish();
	}

	private void WriteDeltaObjectDeflate(PackOutputStream @out, ObjectToPack otp) {
		WriteBase(@out, otp.GetDeltaBase());
		crc32.Reset();
		otp.SetOffset(@out.Length());
		DeltaCache.Ref @ref = otp.PopCachedDelta();
		if (@ref != null) {
			byte[] zbuf = @ref.Get();
			if (zbuf != null) {
				@out.WriteHeader(otp, otp.GetCachedSize());
				@out.Write(zbuf);
				typeStats.cntDeltas++;
				typeStats.deltaBytes += @out.Length() - otp.GetOffset();
				return;
			}
		}
		using (TemporaryBuffer.Heap delta = Delta(otp))
		{
			@out.WriteHeader(otp, delta.Length());
			global::Sharpen.Deflater deflater = Deflater();
			deflater.Reset();
			DeflaterOutputStream dst = new DeflaterOutputStream(@out, deflater);
			delta.WriteTo(dst, null);
			dst.Finish();
		}
		typeStats.cntDeltas++;
		typeStats.deltaBytes += @out.Length() - otp.GetOffset();
	}

	private TemporaryBuffer.Heap Delta(ObjectToPack otp) {
		DeltaIndex index = new DeltaIndex(Buffer(otp.GetDeltaBaseId()));
		byte[] res = Buffer(otp);
		// We never would have proposed this pair if the delta would be
		// larger than the unpacked version of the object. So using it
		// as our buffer limit is valid: we will never reach it.
		//
		TemporaryBuffer.Heap delta = new TemporaryBuffer.Heap(res.Length);
		index.Encode(delta, res);
		return delta;
	}

	private byte[] Buffer(AnyObjectId objId) {
		return Buffer(config, reader, objId);
	}

	internal static byte[] Buffer(PackConfig config, ObjectReader or, AnyObjectId objId) {
		// PackWriter should have already pruned objects that
		// are above the big file threshold, so our chances of
		// the object being below it are very good. We really
		// shouldn't be here, unless the implementation is odd.
		return or.Open(objId).GetCachedBytes(config.GetBigFileThreshold());
	}

	private global::Sharpen.Deflater Deflater() {
		if (myDeflater == null) {
			myDeflater = new global::Sharpen.Deflater(config.GetCompressionLevel());
		}
		return myDeflater;
	}

	private void WriteChecksum(PackOutputStream @out) {
		packcsum = @out.GetDigest();
		@out.Write(packcsum);
	}

	private void FindObjectsToPack<T0_, T1_, T2_>(ProgressMonitor countingMonitor, ObjectWalk walker, Set<T0_> want, Set<T1_> have, Set<T2_> noBitmaps) where T0_ : ObjectId where T1_ : ObjectId where T2_ : ObjectId {
		long countingStart = JavaSystem.CurrentTimeMillis();
		BeginPhase(PackWriter.PackingPhase.COUNTING, countingMonitor, ProgressMonitor.UNKNOWN);
		stats.interestingObjects = Collections.UnmodifiableSet<ObjectId>(new HashSet<ObjectId>(Collections.ListOf<ObjectId>(want)));
		stats.uninterestingObjects = Collections.UnmodifiableSet<ObjectId>(new HashSet<ObjectId>(Collections.ListOf<ObjectId>(have)));
		excludeFromBitmapSelection = Collections.SetOf<ObjectId>(noBitmaps);
		canBuildBitmaps = config.IsBuildBitmaps() && !shallowPack && have.IsEmpty() && createBitmaps;
		if (!shallowPack && useBitmaps) {
			BitmapIndex bitmapIndex = reader.GetBitmapIndex();
			if (bitmapIndex != null) {
				BitmapWalker bitmapWalker = new BitmapWalker(walker, bitmapIndex, countingMonitor);
				FindObjectsToPackUsingBitmaps(bitmapWalker, want, have);
				EndPhase(countingMonitor);
				stats.timeCounting = JavaSystem.CurrentTimeMillis() - countingStart;
				stats.bitmapIndexMisses = bitmapWalker.GetCountOfBitmapIndexMisses();
				return;
			}
		}
		List<ObjectId> all = new ArrayList<ObjectId>(want.Size() + have.Size());
		all.AddAll(want);
		all.AddAll(have);
		RevFlag include = walker.NewFlag("include");
		//$NON-NLS-1$
		RevFlag added = walker.NewFlag("added");
		//$NON-NLS-1$
		walker.Carry(include);
		int haveEst = have.Size();
		if (have.IsEmpty()) {
			walker.Sort(RevSort.COMMIT_TIME_DESC);
		}
		else {
			walker.Sort(RevSort.TOPO);
			if (thin) {
				walker.Sort(RevSort.BOUNDARY, true);
			}
		}
		List<RevObject> wantObjs = new ArrayList<RevObject>(want.Size());
		List<RevObject> haveObjs = new ArrayList<RevObject>(haveEst);
		List<RevTag> wantTags = new ArrayList<RevTag>(want.Size());
		// Retrieve the RevWalk's versions of "want" and "have" objects to
		// maintain any state previously set in the RevWalk.
		AsyncRevObjectQueue q = walker.ParseAny<ObjectId>(all, true);
		try {
			for (; ; ) {
				try {
					RevObject o = q.Next();
					if (o == null) {
						break;
					}
					if (have.Contains(o)) {
						haveObjs.Add(o);
					}
					if (want.Contains(o)) {
						o.Add(include);
						wantObjs.Add(o);
						if (o is RevTag) {
							wantTags.Add((RevTag)o);
						}
					}
				}
				catch (MissingObjectException e) {
					if (ignoreMissingUninteresting && have.Contains(e.GetObjectId())) {
						continue;
					}
					throw e;
				}
			}
		}
		finally {
			q.Release();
		}
		if (!wantTags.IsEmpty()) {
			all = new ArrayList<ObjectId>(wantTags.Size());
			foreach (RevTag tag in wantTags) {
				all.Add(tag.GetObject());
			}
			q = walker.ParseAny<ObjectId>(all, true);
			try {
				while (q.Next() != null) {
					// Just need to pop the queue item to parse the object.
				}
			}
			finally {
				q.Release();
			}
		}
		if (walker is DepthWalk.ObjectWalk) {
			DepthWalk.ObjectWalk depthWalk = (DepthWalk.ObjectWalk)walker;
			foreach (RevObject obj in wantObjs) {
				depthWalk.MarkRoot(obj);
			}
			// Mark the tree objects associated with "have" commits as
			// uninteresting to avoid writing redundant blobs. A normal RevWalk
			// lazily propagates the "uninteresting" state from a commit to its
			// tree during the walk, but DepthWalks can terminate early so
			// preemptively propagate that state here.
			foreach (RevObject obj in haveObjs) {
				if (obj is RevCommit) {
					RevTree t = ((RevCommit)obj).GetTree();
					depthWalk.MarkUninteresting(t);
				}
			}
			if (unshallowObjects != null) {
				foreach (ObjectId id in unshallowObjects) {
					depthWalk.MarkUnshallow(walker.ParseAny(id));
				}
			}
		}
		else {
			foreach (RevObject obj in wantObjs) {
				walker.MarkStart(obj);
			}
		}
		foreach (RevObject obj in haveObjs) {
			walker.MarkUninteresting(obj);
		}
		int maxBases = config.GetDeltaSearchWindowSize();
		Set<RevTree> baseTrees = new HashSet<RevTree>();
		global::NGit.Util.BlockList<RevCommit> commits = new global::NGit.Util.BlockList<RevCommit>();
		Set<ObjectId> roots = new HashSet<ObjectId>();
		RevCommit c;
		while ((c = walker.Next()) != null) {
			if (Exclude(c)) {
				continue;
			}
			if (c.Has(RevFlag.UNINTERESTING)) {
				if (baseTrees.Size() <= maxBases) {
					baseTrees.Add(c.GetTree());
				}
				continue;
			}
			commits.Add(c);
			if (c.GetParentCount() == 0) {
				roots.Add(c.Copy());
			}
			countingMonitor.Update(1);
		}
		stats.rootCommits = Collections.UnmodifiableSet<ObjectId>(roots);
		if (shallowPack) {
			foreach (RevCommit cmit in commits) {
				AddObject(cmit, 0);
			}
		}
		else {
			int commitCnt = 0;
			bool putTagTargets = false;
			foreach (RevCommit cmit in commits) {
				if (!cmit.Has(added)) {
					cmit.Add(added);
					AddObject(cmit, 0);
					commitCnt++;
				}
				for (int i = 0; i < cmit.GetParentCount(); i++) {
					RevCommit p = cmit.GetParent(i);
					if (!p.Has(added) && !p.Has(RevFlag.UNINTERESTING) && !Exclude(p)) {
						p.Add(added);
						AddObject(p, 0);
						commitCnt++;
					}
				}
				if (!putTagTargets && 4096 < commitCnt) {
					foreach (ObjectId id in tagTargets) {
						RevObject obj = walker.LookupOrNull(id);
						if (obj is RevCommit && obj.Has(include) && !obj.Has(RevFlag.UNINTERESTING) && !obj.Has(added)) {
							obj.Add(added);
							AddObject(obj, 0);
						}
					}
					putTagTargets = true;
				}
			}
		}
		commits = null;
		if (thin && !baseTrees.IsEmpty()) {
			BaseSearch bases = new BaseSearch(countingMonitor, baseTrees, objectsMap, edgeObjects, reader);
			RevObject o;
			while ((o = walker.NextObject()) != null) {
				if (o.Has(RevFlag.UNINTERESTING)) {
					continue;
				}
				if (Exclude(o)) {
					continue;
				}
				int pathHash = walker.GetPathHashCode();
				byte[] pathBuf = walker.GetPathBuffer();
				int pathLen = walker.GetPathLength();
				bases.AddBase(o.GetType(), pathBuf, pathLen, pathHash);
				if (!DepthSkip(o, walker)) {
					FilterAndAddObject(o, o.GetType(), pathHash, want);
				}
				countingMonitor.Update(1);
			}
		}
		else {
			RevObject o;
			while ((o = walker.NextObject()) != null) {
				if (o.Has(RevFlag.UNINTERESTING)) {
					continue;
				}
				if (Exclude(o)) {
					continue;
				}
				if (!DepthSkip(o, walker)) {
					FilterAndAddObject(o, o.GetType(), walker.GetPathHashCode(), want);
				}
				countingMonitor.Update(1);
			}
		}
		foreach (CachedPack pack in cachedPacks) {
			countingMonitor.Update((int)pack.GetObjectCount());
		}
		EndPhase(countingMonitor);
		stats.timeCounting = JavaSystem.CurrentTimeMillis() - countingStart;
		stats.bitmapIndexMisses = -1;
	}

	private void FindObjectsToPackUsingBitmaps<T0_, T1_>(BitmapWalker bitmapWalker, Set<T0_> want, Set<T1_> have) where T0_ : ObjectId where T1_ : ObjectId {
		BitmapIndex.BitmapBuilder haveBitmap = bitmapWalker.FindObjects(have, null, true);
		BitmapIndex.BitmapBuilder wantBitmap = bitmapWalker.FindObjects(want, haveBitmap, false);
		BitmapIndex.BitmapBuilder needBitmap = wantBitmap.AndNot(haveBitmap);
		if (useCachedPacks && reuseSupport != null && !reuseValidate && (excludeInPacks == null || excludeInPacks.Length == 0)) {
			cachedPacks.AddAll(reuseSupport.GetCachedPacksAndUpdate(needBitmap));
		}
		foreach (BitmapObject obj in needBitmap) {
			ObjectId objectId = obj.GetObjectId();
			if (Exclude(objectId)) {
				needBitmap.Remove(objectId);
				continue;
			}
			FilterAndAddObject(objectId, obj.GetType(), 0, want);
		}
		if (thin) {
			haveObjects = haveBitmap;
		}
	}

	private static void PruneEdgesFromObjectList(List<ObjectToPack> list) {
		int size = list.Size();
		int src = 0;
		int dst = 0;
		for (; src < size; src++) {
			ObjectToPack obj = list.Get(src);
			if (obj.IsEdge()) {
				continue;
			}
			if (dst != src) {
				list.Set(dst, obj);
			}
			dst++;
		}
		while (dst < list.Size()) {
			list.Remove(list.Size() - 1);
		}
	}

	/*
	 * Include one object to the output file.
	 * <p>
	 * Objects are written in the order they are added. If the same object is
	 * added twice, it may be written twice, creating a larger than necessary
	 * file.
	 *
	 * @param object
	 *            the object to add.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             the object is an unsupported type.
	 */
	public virtual void AddObject(RevObject @object) {
		if (!Exclude(@object)) {
			AddObject(@object, 0);
		}
	}

	private void AddObject(RevObject @object, int pathHashCode) {
		AddObject(@object, @object.GetType(), pathHashCode);
	}

	private void AddObject(AnyObjectId src, int type, int pathHashCode) {
		ObjectToPack otp;
		if (reuseSupport != null) {
			otp = reuseSupport.NewObjectToPack(src, type);
		}
		else {
			otp = new ObjectToPack(src, type);
		}
		otp.SetPathHash(pathHashCode);
		objectsLists[type].Add(otp);
		objectsMap.Add<ObjectToPack>(otp);
	}

	/*
	 * Determines if the object should be omitted from the pack as a result of
	 * its depth (probably because of the tree:&lt;depth&gt; filter).
	 * <p>
	 * Causes {@code walker} to skip traversing the current tree, which ought to
	 * have just started traversal, assuming this method is called as soon as a
	 * new depth is reached.
	 * <p>
	 * This method increments the {@code treesTraversed} statistic.
	 *
	 * @param obj
	 *            the object to check whether it should be omitted.
	 * @param walker
	 *            the walker being used for traveresal.
	 * @return whether the given object should be skipped.
	 */
	private bool DepthSkip(RevObject obj, ObjectWalk walker) {
		long treeDepth = walker.GetTreeDepth();
		// Check if this object needs to be rejected because it is a tree or
		// blob that is too deep from the root tree.
		// A blob is considered one level deeper than the tree that contains it.
		if (obj.GetType() == Constants.OBJ_BLOB) {
			treeDepth++;
		}
		else {
			stats.treesTraversed++;
		}
		if (filterSpec.GetTreeDepthLimit() < 0 || treeDepth <= filterSpec.GetTreeDepthLimit()) {
			return false;
		}
		walker.SkipTree();
		return true;
	}

	// Adds the given object as an object to be packed, first performing
	// filtering on blobs at or exceeding a given size.
	private void FilterAndAddObject<T0_>(AnyObjectId src, int type, int pathHashCode, Set<T0_> want) where T0_ : AnyObjectId {
		// Cheaper checks first
		if (!filterSpec.AllowsType(type) && !want.Contains(src)) {
			return;
		}
		long blobLimit = filterSpec.GetBlobLimit();
		if (blobLimit >= 0 && type == Constants.OBJ_BLOB && !want.Contains(src) && !reader.IsNotLargerThan(src, Constants.OBJ_BLOB, blobLimit)) {
			return;
		}
		AddObject(src, type, pathHashCode);
	}

	private bool Exclude(AnyObjectId objectId) {
		if (excludeInPacks == null) {
			return false;
		}
		if (excludeInPackLast.Contains(objectId)) {
			return true;
		}
		foreach (ObjectIdSet idx in excludeInPacks) {
			if (idx.Contains(objectId)) {
				excludeInPackLast = idx;
				return true;
			}
		}
		return false;
	}

	/*
	 * Select an object representation for this writer.
	 * <p>
	 * An {@link org.eclipse.jgit.lib.ObjectReader} implementation should invoke
	 * this method once for each representation available for an object, to
	 * allow the writer to find the most suitable one for the output.
	 *
	 * This method tries to take a very simple approach to avoiding delta chains
	 * during object reuse by selecting from the oldest pack that contains them.
	 * This helps select many objects from the same pack which helps make good
	 * use of any WindowCache caching, and it helps prevent cycles because a
	 * pack must not have a cycle in the delta chain. If both objects A and B
	 * are chosen out of the same source pack then there cannot be an A->B->A
	 * cycle.
	 *
	 * The oldest pack is also the most likely to have the smallest deltas. It
	 * generally is the biggest pack in the system and probably came from the
	 * clone (or last GC) of this repository, where all objects were previously
	 * considered and packed tightly together. If an object appears again (for
	 * example due to a revert and a push into this repository) the newer copy
	 * won't be nearly as small as the older delta version of it, even if the
	 * newer one is also itself a delta.
	 *
	 * Thus this method is optimized for being called in an order that presumes
	 * that earlier representations are better than later ones, and it expects
	 * representations from older pack files to be tested first, and it will
	 * shortcut any searching once it is satisfied with the selected
	 * representation. Perhaps ideally representation testing ordering should be
	 * based on packfile object count instead of age since file age can be
	 * altered, and be deceiving for other reasons. Perhaps the presence of a
	 * bitmap file for a pack file should prioritize it to be tested even
	 * earlier than object count?
	 *
	 * @param otp
	 *            the object being packed.
	 * @param next
	 *            the next available representation from the repository.
	 * @return whether the search should continue in the hopes of finding a
	 *         better representation
	 */
	public virtual bool Select(ObjectToPack otp, StoredObjectRepresentation next) {
		int nFmt = next.GetFormat();
		if (!cachedPacks.IsEmpty()) {
			if (otp.IsEdge()) {
				return false;
			}
			if (nFmt == StoredObjectRepresentation.PACK_WHOLE || nFmt == StoredObjectRepresentation.PACK_DELTA) {
				foreach (CachedPack pack in cachedPacks) {
					if (pack.HasObject(otp, next)) {
						otp.SetEdge();
						otp.ClearDeltaBase();
						otp.ClearReuseAsIs();
						pruneCurrentObjectList = true;
						return false;
					}
				}
			}
		}
		if (nFmt == StoredObjectRepresentation.PACK_DELTA && reuseDeltas && ReuseDeltaFor(otp)) {
			ObjectId baseId = next.GetDeltaBase();
			ObjectToPack ptr = objectsMap.Get(baseId);
			if (ptr != null && !ptr.IsEdge()) {
				return UseDelta(otp, next, ptr);
			}
			if (thin && Have(ptr, baseId)) {
				return UseDelta(otp, next, baseId);
			}
			otp.ClearDeltaBase();
			otp.ClearReuseAsIs();
		}
		else if (nFmt == StoredObjectRepresentation.PACK_WHOLE && config.IsReuseObjects()) {
			int nWeight = next.GetWeight();
			if (otp.IsReuseAsIs() && !otp.IsDeltaRepresentation()) {
				// We've chosen another PACK_WHOLE format for this object,
				// choose the one that has the smaller compressed size.
				//
				if (otp.GetWeight() < nWeight) {
					return true;
				}
			}
			otp.ClearDeltaBase();
			otp.SetReuseAsIs();
			otp.SetWeight(nWeight);
		}
		else {
			otp.ClearDeltaBase();
			otp.ClearReuseAsIs();
		}
		otp.SetDeltaAttempted(reuseDeltas && next.WasDeltaAttempted());
		otp.Select(next);
		return true;
	}

	private bool UseDelta(ObjectToPack otp, StoredObjectRepresentation rep, ObjectId @base) {
		otp.SetDeltaBase(@base);
		otp.SetReuseAsIs();
		otp.SetDeltaAttempted(reuseDeltas && rep.WasDeltaAttempted());
		otp.Select(rep);
		return false;
	}

	private bool Have(ObjectToPack ptr, AnyObjectId objectId) {
		return (ptr != null && ptr.IsEdge()) || (haveObjects != null && haveObjects.Contains(objectId));
	}

	/*
	 * Prepares the bitmaps to be written to the bitmap index file.
	 * <p>
	 * Bitmaps can be used to speed up fetches and clones by storing the entire
	 * object graph at selected commits. Writing a bitmap index is an optional
	 * feature that not all pack users may require.
	 * <p>
	 * Called after {@link #writeIndex(PackIndexWriter)}.
	 * <p>
	 * To reduce memory internal state is cleared during this method, rendering
	 * the PackWriter instance useless for anything further than a call to write
	 * out the new bitmaps with
	 * {@link #writeBitmapIndex(PackBitmapIndexWriter)}.
	 *
	 * @param pm
	 *            progress monitor to report bitmap building work.
	 * @return whether a bitmap index may be written.
	 * @throws java.io.IOException
	 *             when some I/O problem occur during reading objects.
	 */
	public virtual bool PrepareBitmapIndex(ProgressMonitor pm) {
		if (!canBuildBitmaps || GetObjectCount() > Integer.MAX_VALUE || !cachedPacks.IsEmpty()) {
			return false;
		}
		if (pm == null) {
			pm = NullProgressMonitor.INSTANCE;
		}
		int numCommits = objectsLists[Constants.OBJ_COMMIT].Size();
		List<ObjectToPack> byName = SortByName();
		// Reset sortedByName before the array that it points to is mutated by
		// PackBitmapIndexBuilder, to prevent other methods referencing the
		// mutated array afterwards.
		sortedByName = null;
		objectsLists = null;
		objectsMap = null;
		writeBitmaps = new PackBitmapIndexBuilder(byName);
		// Allow byName to be GC'd if JVM GC runs before the end of the method.
		byName = null;
		PackBitmapCalculator bitmapWrite = new PackBitmapCalculator(config);
		bitmapWrite.Calculate(reader, pm, numCommits, stats.interestingObjects, excludeFromBitmapSelection, writeBitmaps);
		return true;
	}

	private bool ReuseDeltaFor(ObjectToPack otp) {
		int type = otp.GetType();
		if ((type & 2) != 0) {
			return true;
		}
		if (type == Constants.OBJ_COMMIT) {
			return reuseDeltaCommits;
		}
		if (type == Constants.OBJ_TAG) {
			return false;
		}
		return true;
	}

	internal class MutableState {
		/* Estimated size of a single ObjectToPack instance. */
		// Assume 64-bit pointers, since this is just an estimate.
		internal const long OBJECT_TO_PACK_SIZE = (2 * 8) + (2 * 8) + (2 * 8) + (8 + 8) + 8 + 40 + 8;

		// Reference in BlockList
		internal readonly long totalDeltaSearchBytes;

		internal volatile PackWriter.PackingPhase phase;

		internal MutableState(PackWriter outer_) {
			this.outer_ = outer_;
			phase = PackWriter.PackingPhase.COUNTING;
			if (outer_.config.IsDeltaCompress()) {
				int threads = outer_.config.GetThreads();
				if (threads <= 0) {
					threads = Runtime.GetRuntime().AvailableProcessors();
				}
				totalDeltaSearchBytes = (threads * outer_.config.GetDeltaSearchMemoryLimit()) + outer_.config.GetBigFileThreshold();
			}
			else {
				totalDeltaSearchBytes = 0;
			}
		}

		internal virtual PackWriter.State Snapshot() {
			long objCnt = 0;
			global::NGit.Util.BlockList<ObjectToPack>[] lists = outer_.objectsLists;
			if (lists != null) {
				objCnt += lists[Constants.OBJ_COMMIT].Size();
				objCnt += lists[Constants.OBJ_TREE].Size();
				objCnt += lists[Constants.OBJ_BLOB].Size();
				objCnt += lists[Constants.OBJ_TAG].Size();
				// Exclude CachedPacks.
			}
			long bytesUsed = OBJECT_TO_PACK_SIZE * objCnt;
			PackWriter.PackingPhase curr = phase;
			if (curr == PackWriter.PackingPhase.COMPRESSING) {
				bytesUsed += totalDeltaSearchBytes;
			}
			return new PackWriter.State(this.outer_, curr, bytesUsed);
		}

		internal readonly PackWriter outer_;
	}

	/* Possible states that a PackWriter can be in. */
	public class PackingPhase : Sharpen.Enum {
		/* Counting objects phase. */
		public static readonly PackingPhase COUNTING = (PackingPhase)new PackingPhase().Init("COUNTING", 0);

		/* Getting sizes phase. */
		public static readonly PackingPhase GETTING_SIZES = (PackingPhase)new PackingPhase().Init("GETTING_SIZES", 1);

		/* Finding sources phase. */
		public static readonly PackingPhase FINDING_SOURCES = (PackingPhase)new PackingPhase().Init("FINDING_SOURCES", 2);

		/* Compressing objects phase. */
		public static readonly PackingPhase COMPRESSING = (PackingPhase)new PackingPhase().Init("COMPRESSING", 3);

		/* Writing objects phase. */
		public static readonly PackingPhase WRITING = (PackingPhase)new PackingPhase().Init("WRITING", 4);

		/* Building bitmaps phase. */
		public static readonly PackingPhase BUILDING_BITMAPS = (PackingPhase)new PackingPhase().Init("BUILDING_BITMAPS", 5);

		private static readonly PackingPhase[] values_ = { COUNTING, GETTING_SIZES, FINDING_SOURCES, COMPRESSING, WRITING, BUILDING_BITMAPS };

		public static PackingPhase[] Values() {
			return (PackingPhase[])values_.Clone();
		}

		public static PackingPhase ValueOf(string name) {
			return (PackingPhase)Sharpen.Enum.ValueOf(typeof(PackingPhase), name);
		}
	}

	/* Summary of the current state of a PackWriter. */
	public class State {
		internal readonly PackWriter.PackingPhase phase;

		internal readonly long bytesUsed;

		internal State(PackWriter outer_, PackWriter.PackingPhase phase, long bytesUsed) {
			this.outer_ = outer_;
			this.phase = phase;
			this.bytesUsed = bytesUsed;
		}

		/*
		 * Get pack config
		 *
		 * @return the PackConfig used to build the writer.
		 */
		public virtual PackConfig GetConfig() {
			return outer_.config;
		}

		/*
		 * Get packing phase
		 *
		 * @return the current phase of the writer.
		 */
		public virtual PackWriter.PackingPhase GetPhase() {
			return phase;
		}

		/*
		 * Get estimate of memory by the writer
		 *
		 * @return an estimate of the total memory used by the writer.
		 */
		public virtual long EstimateBytesUsed() {
			return bytesUsed;
		}

		public override string ToString() {
			return "PackWriter.State[" + phase + ", memory=" + bytesUsed + "]";
		}

		internal readonly PackWriter outer_;
	}

	/*
	 * Configuration related to the packfile URI feature.
	 *
	 * @since 5.5
	 */
	public class PackfileUriConfig {
		internal readonly PacketLineOut pckOut;

		internal readonly Collection<string> protocolsSupported;

		internal readonly CachedPackUriProvider cachedPackUriProvider;

		/*
		 * @param pckOut where to write "packfile-uri" lines to (should
		 *     output to the same stream as the one passed to
		 *     PackWriter#writePack)
		 * @param protocolsSupported list of protocols supported (e.g. "https")
		 * @param cachedPackUriProvider provider of URIs corresponding
		 *     to cached packs
		 * @since 5.5
		 */
		public PackfileUriConfig(PacketLineOut pckOut, Collection<string> protocolsSupported, CachedPackUriProvider cachedPackUriProvider) {
			this.pckOut = pckOut;
			this.protocolsSupported = protocolsSupported;
			this.cachedPackUriProvider = cachedPackUriProvider;
		}
	}

	private void Init_() {
		{
			objectsLists[Constants.OBJ_COMMIT] = new global::NGit.Util.BlockList<ObjectToPack>();
			objectsLists[Constants.OBJ_TREE] = new global::NGit.Util.BlockList<ObjectToPack>();
			objectsLists[Constants.OBJ_BLOB] = new global::NGit.Util.BlockList<ObjectToPack>();
			objectsLists[Constants.OBJ_TAG] = new global::NGit.Util.BlockList<ObjectToPack>();
		}
	}
}
