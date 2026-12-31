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
using BasePackIndexWriter = NGit.Internal.Storage.File.BasePackIndexWriter;
using BatchingProgressMonitor = NGit.BatchingProgressMonitor;
using BitmapObject = NGit.BitmapObject;
using BitmapWalker = NGit.Revwalk.BitmapWalker;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using FilterSpec = NGit.Transport.FilterSpec;
using IAsyncRevObjectQueue = NGit.Revwalk.IAsyncRevObjectQueue;
using IBitmapIndex = NGit.IBitmapIndex;
using IDepthWalk = NGit.Revwalk.IDepthWalk;
using IObjectCountCallback = NGit.Transport.IObjectCountCallback;
using IObjectIdSet = NGit.IObjectIdSet;
using IProgressMonitor = NGit.IProgressMonitor;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using PackBitmapIndexBuilder = NGit.Internal.Storage.File.PackBitmapIndexBuilder;
using PackConfig = NGit.Storage.Pack.PackConfig;
using PackObjectSizeIndexWriter = NGit.Internal.Storage.File.PackObjectSizeIndexWriter;
using PackReverseIndexWriter = NGit.Internal.Storage.File.PackReverseIndexWriter;
using PackStatistics = NGit.Storage.Pack.PackStatistics;
using PacketLineOut = NGit.Transport.PacketLineOut;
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
using WriteAbortedException = NGit.Transport.WriteAbortedException;

/// <summary>
/// PackWriter class is responsible for generating pack files from specified set
/// of objects from repository. This implementation produce pack files in format
/// version 2.
/// </summary>
/// <remarks>
/// <para>
/// Source of objects may be specified in two ways:
/// </para><list type="bullet">
/// <item><description>(usually) by providing sets of interesting and uninteresting objects in
/// repository - all interesting objects and their ancestors except uninteresting
/// objects and their ancestors will be included in pack, or</description></item>
/// <item><description>by providing iterator of <see cref="RevObject"/>
/// specifying exact list and order of objects in pack</description></item>
/// </list>
/// <para>
/// Typical usage consists of creating an instance, configuring options,
/// preparing the list of objects by calling <see cref="PackWriter.PreparePack"/> or
/// <see cref="PackWriter.PreparePack"/>, and streaming with
/// <see cref="PackWriter.WritePack"/>. If the
/// pack is being stored as a file the matching index can be written out after
/// writing the pack by <see cref="PackWriter.WriteIndex"/>. An optional bitmap
/// index can be made by calling <see cref="PackWriter.PrepareBitmapIndex"/>
/// followed by <see cref="PackWriter.WriteBitmapIndex"/>.
/// </para>
/// <para>
/// Class provide set of configurable options and
/// <see cref="IProgressMonitor"/> support, as operations may take
/// a long time for big repositories. Deltas searching algorithm is NOT
/// IMPLEMENTED yet - this implementation relies only on deltas and objects
/// reuse.
/// </para>
/// <para>
/// This class is not thread safe. It is intended to be used in one thread as a
/// single pass to produce one pack. Invoking methods multiple times or out of
/// order is not supported as internal data structures are destroyed during
/// certain phases to save memory when packing large repositories.
/// </para>
/// </remarks>
public class PackWriter : AutoCloseable {
	[Sharpen.JavaName("PACK_VERSION_GENERATED")] private const int PackVersionGenerated = 2;

	/// <summary>Empty set of objects for <c>preparePack()</c>.</summary>
	[Sharpen.JavaName("NONE")] public static readonly Set<ObjectId> None = Collections.EmptySet<ObjectId>();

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

	/// <summary>Get all allocated, non-released PackWriters instances.</summary>
	/// <returns>all allocated, non-released PackWriters instances.</returns>
	public static Iterable<PackWriter> GetInstances() {
		return new IterableLambda<PackWriter>(() => InstancesIterable());
	}

	internal global::NGit.Util.BlockList<ObjectToPack>[] objectsLists = new global::NGit.Util.BlockList<ObjectToPack>[Constants.ObjTag + 1];

	private global::NGit.ObjectIdOwnerMap<ObjectToPack> objectsMap = new global::NGit.ObjectIdOwnerMap<ObjectToPack>();

	// edge objects for thin packs
	private List<ObjectToPack> edgeObjects = new global::NGit.Util.BlockList<ObjectToPack>();

	// Objects the client is known to have already.
	private IBitmapIndex.IBitmapBuilder haveObjects;

	private List<CachedPack> cachedPacks = new ArrayList<CachedPack>(2);

	private Set<ObjectId> tagTargets = None;

	private Set<ObjectId> excludeFromBitmapSelection = None;

	private IObjectIdSet[] excludeInPacks;

	private IObjectIdSet excludeInPackLast;

	private global::Sharpen.Deflater myDeflater;

	private readonly ObjectReader reader;

	/// <summary><c>reader</c> recast to the reuse interface, if it supports it.</summary>
	private readonly IObjectReuseAsIs reuseSupport;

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

	private IObjectCountCallback callback;

	private FilterSpec filterSpec = FilterSpec.NoFilter;

	private PackWriter.PackfileUriConfig packfileUriConfig;

	/// <summary>Create writer for specified repository.</summary>
	/// <param name="repo">repository where objects are stored.</param>
	/// <remarks>
	/// Objects for packing are specified in <see cref="PackWriter.PreparePack"/> or
	/// <see cref="PackWriter.PreparePack"/>.
	/// </remarks>
	public PackWriter(Repository repo) : this(repo, repo.NewObjectReader()) {
	}

	/// <summary>Create writer for specified repository.</summary>
	/// <param name="repo">repository where objects are stored.</param>
	/// <param name="reader">reader to read from the repository with.</param>
	/// <remarks>
	/// Objects for packing are specified in <see cref="PackWriter.PreparePack"/> or
	/// <see cref="PackWriter.PreparePack"/>.
	/// </remarks>
	public PackWriter(Repository repo, ObjectReader reader) : this(new PackConfig(repo), reader) {
	}

	/// <summary>Create writer with a specified configuration.</summary>
	/// <param name="config">configuration for the pack writer.</param>
	/// <param name="reader">reader to read from the repository with.</param>
	/// <remarks>
	/// Objects for packing are specified in <see cref="PackWriter.PreparePack"/> or
	/// <see cref="PackWriter.PreparePack"/>.
	/// </remarks>
	public PackWriter(PackConfig config, ObjectReader reader) : this(config, reader, null) {
	}

	/// <summary>Create writer with a specified configuration.</summary>
	/// <param name="config">configuration for the pack writer.</param>
	/// <param name="reader">reader to read from the repository with.</param>
	/// <param name="statsAccumulator">accumulator for statics</param>
	/// <remarks>
	/// Objects for packing are specified in <see cref="PackWriter.PreparePack"/> or
	/// <see cref="PackWriter.PreparePack"/>.
	/// </remarks>
	public PackWriter(PackConfig config, ObjectReader reader, PackStatistics.Accumulator statsAccumulator) {
		Init_();
		this.config = config;
		this.reader = reader;
		if (reader is IObjectReuseAsIs) {
			reuseSupport = ((IObjectReuseAsIs)reader);
		}
		else {
			reuseSupport = null;
		}
		deltaBaseAsOffset = config.IsDeltaBaseAsOffset;
		reuseDeltas = config.IsReuseDeltas;
		searchForReuseTimeout = config.SearchForReuseTimeout;
		reuseValidate = true;
		// be paranoid by default
		stats = statsAccumulator != null ? statsAccumulator : new PackStatistics.Accumulator();
		state = new PackWriter.MutableState(this);
		selfRef = new WeakReference<PackWriter>(this);
		instances.Put(selfRef, Boolean.TRUE);
	}

	/// <summary>Set the <c>ObjectCountCallback</c>.</summary>
	/// <param name="callback">the callback to set</param>
	/// <returns>this object for chaining.</returns>
	/// <remarks>
	/// It should be set before calling
	/// <see cref="PackWriter.WritePack"/>.
	/// </remarks>
	public virtual PackWriter SetObjectCountCallback(IObjectCountCallback callback) {
		this.callback = callback;
		return this;
	}

	/// <summary>Records the set of shallow commits in the client.</summary>
	/// <param name="clientShallowCommits">the shallow commits in the client</param>
	public virtual void SetClientShallowCommits(Set<ObjectId> clientShallowCommits) {
		stats.clientShallowCommits = Collections.UnmodifiableSet<ObjectId>(new HashSet<ObjectId>(clientShallowCommits));
	}

	/// <summary>
	/// Check whether writer can store delta base as an offset (new style
	/// reducing pack size) or should store it as an object id (legacy style,
	/// compatible with old readers).
	///
	/// Default setting: <c>PackConfig#DEFAULT_DELTA_BASE_AS_OFFSET</c>
	/// </summary>
	/// <value>
	/// true if delta base is stored as an offset; false if it is stored
	///         as an object id.
	/// </value>
	public virtual bool IsDeltaBaseAsOffset {
		get {
			return deltaBaseAsOffset;
		}
		set {
			this.deltaBaseAsOffset = value;
		}
	}

	/// <summary>
	/// Check whether the search for reuse phase is taking too long. This could
	/// be the case when the number of objects and pack files is high and the
	/// system is under pressure. If that's the case and
	/// checkSearchForReuseTimeout is true abort the search.
	/// </summary>
	/// <exception cref="SearchForReuseTimeout">if the search for reuse is taking too long.</exception>
	public virtual void CheckSearchForReuseTimeout() {
		if (checkSearchForReuseTimeout && Duration.OfMillis(JavaSystem.CurrentTimeMillis() - searchForReuseStartTimeEpoc).CompareTo(searchForReuseTimeout) > 0) {
			throw new SearchForReuseTimeout(searchForReuseTimeout);
		}
	}

	/// <summary>
	/// Set the writer to check for long search for reuse, exceeding the timeout.
	/// Selecting an object representation can be an expensive operation. It is
	/// possible to set a max search for reuse time (see
	/// PackConfig#CONFIG_KEY_SEARCH_FOR_REUSE_TIMEOUT for more details).
	///
	/// However some operations, i.e.: GC, need to find the best candidate
	/// regardless how much time the operation will need to finish.
	///
	/// This method enables the search for reuse timeout check, otherwise
	/// disabled.
	/// </summary>
	public virtual void EnableSearchForReuseTimeout() {
		this.checkSearchForReuseTimeout = true;
	}

	/// <summary>Check if the writer will reuse commits that are already stored as deltas.</summary>
	/// <value>
	/// true if the writer would reuse commits stored as deltas, assuming
	///         delta reuse is already enabled.
	/// </value>
	public virtual bool IsReuseDeltaCommits {
		get {
			return reuseDeltaCommits;
		}
		set {
			reuseDeltaCommits = value;
		}
	}

	/// <summary>Check if the writer validates objects before copying them.</summary>
	/// <value>
	/// true if validation is enabled; false if the reader will handle
	///         object validation as a side-effect of it consuming the output.
	/// </value>
	public virtual bool IsReuseValidatingObjects {
		get {
			return reuseValidate;
		}
		set {
			reuseValidate = value;
		}
	}

	/// <summary>Whether this writer is producing a thin pack.</summary>
	/// <value>true if this writer is producing a thin pack.</value>
	public virtual bool IsThin {
		get {
			return thin;
		}
		set {
			thin = value;
		}
	}

	/// <summary>Whether to reuse cached packs.</summary>
	/// <value>
	/// <c>true</c> to reuse cached packs. If true index creation isn't
	///         available.
	/// </value>
	public virtual bool UseCachedPacks {
		get {
			return useCachedPacks;
		}
		set {
			useCachedPacks = value;
		}
	}

	/// <summary>Whether to use bitmaps</summary>
	/// <value><c>true</c> to use bitmaps for ObjectWalks, if available.</value>
	public virtual bool UseBitmaps {
		get {
			return useBitmaps;
		}
		set {
			this.useBitmaps = value;
		}
	}

	/// <summary>Whether the bitmap file is to be created by this PackWriter.</summary>
	/// <value>
	/// <c>true</c> if the bitmap file is to be created by this
	///         PackWriter.
	/// </value>
	public virtual bool CreateBitmaps {
		get {
			return createBitmaps;
		}
		set {
			this.createBitmaps = value;
		}
	}

	/// <summary>Whether the index file cannot be created by this PackWriter.</summary>
	/// <returns>
	/// <c>true</c> if the index file cannot be created by this
	///         PackWriter.
	/// </returns>
	public virtual bool IsIndexDisabled() {
		return indexDisabled || !cachedPacks.IsEmpty();
	}

	/// <summary>Whether to disable creation of the index file.</summary>
	/// <param name="noIndex"><c>true</c> to disable creation of the index file.</param>
	public virtual void SetIndexDisabled(bool noIndex) {
		this.indexDisabled = noIndex;
	}

	/// <summary>Whether to ignore missing uninteresting objects</summary>
	/// <value>
	/// <c>true</c> to ignore objects that are uninteresting and also
	///         not found on local disk; false to throw a
	///         <see cref="MissingObjectException"/> out of
	///         <see cref="PackWriter.PreparePack"/> if an
	///         uninteresting object is not in the source repository. By default,
	///         true, permitting gracefully ignoring of uninteresting objects.
	/// </value>
	public virtual bool IgnoreMissingUninteresting {
		get {
			return ignoreMissingUninteresting;
		}
		set {
			ignoreMissingUninteresting = value;
		}
	}

	/// <summary>Set the tag targets that should be hoisted earlier during packing.</summary>
	/// <param name="objects">objects that annotated tags point at.</param>
	/// <remarks>
	/// Callers may put objects into this set before invoking any of the
	/// preparePack methods to influence where an annotated tag's target is
	/// stored within the resulting pack. Typically these will be clustered
	/// together, and hoisted earlier in the file even if they are ancient
	/// revisions, allowing readers to find tag targets with better locality.
	/// </remarks>
	public virtual void SetTagTargets(Set<ObjectId> objects) {
		tagTargets = objects;
	}

	/// <summary>Configure this pack for a shallow clone.</summary>
	/// <param name="depth">
	/// maximum depth of history to return. 1 means return only the
	///            "wants".
	/// </param>
	/// <param name="unshallow">
	/// objects which used to be shallow on the client, but are being
	///            extended as part of this fetch
	/// </param>
	public virtual void SetShallowPack<T0_>(int depth, Collection<T0_> unshallow) where T0_ : ObjectId {
		this.shallowPack = true;
		this.depth = depth;
		this.unshallowObjects = Collections.ListOf<ObjectId>(unshallow);
	}

	/// <summary>Set filter spec</summary>
	/// <param name="filter">
	/// the filter which indicates what and what not this writer
	///            should include
	/// </param>
	public virtual void SetFilterSpec(FilterSpec filter) {
		filterSpec = Objects.RequireNonNull<FilterSpec>(filter);
	}

	/// <summary>Set packfile URI config</summary>
	/// <param name="config">configuration related to packfile URIs</param>
	public virtual void SetPackfileUriConfig(PackWriter.PackfileUriConfig config) {
		packfileUriConfig = config;
	}

	/// <summary>Returns objects number in a pack file that was created by this writer.</summary>
	/// <value>number of objects in pack.</value>
	/// <exception cref="System.IO.IOException">a cached pack cannot supply its object count.</exception>
	public virtual long ObjectCount {
		get {
			if (stats.totalObjects == 0) {
				long objCnt = 0;
				objCnt += objectsLists[Constants.ObjCommit].Size();
				objCnt += objectsLists[Constants.ObjTree].Size();
				objCnt += objectsLists[Constants.ObjBlob].Size();
				objCnt += objectsLists[Constants.ObjTag].Size();
				foreach (CachedPack pack in cachedPacks) {
					objCnt += pack.ObjectCount;
				}
				return objCnt;
			}
			return stats.totalObjects;
		}
	}

	private long UnoffloadedObjectCount {
		get {
			long objCnt = 0;
			objCnt += objectsLists[Constants.ObjCommit].Size();
			objCnt += objectsLists[Constants.ObjTree].Size();
			objCnt += objectsLists[Constants.ObjBlob].Size();
			objCnt += objectsLists[Constants.ObjTag].Size();
			foreach (CachedPack pack in cachedPacks) {
				ICachedPackUriProvider.PackInfo packInfo = packfileUriConfig.cachedPackUriProvider.GetInfo(pack, packfileUriConfig.protocolsSupported);
				if (packInfo == null) {
					objCnt += pack.ObjectCount;
				}
			}
			return objCnt;
		}
	}

	internal sealed class Entry_2 : global::NGit.ObjectIdOwnerMap.Entry {
		internal Entry_2(PackWriter outer_, AnyObjectId base0_) : base(base0_) {
			this.outer_ = outer_;
		}

		internal readonly PackWriter outer_;
	}

	/// <summary>Returns the object ids in the pack file that was created by this writer.</summary>
	/// <returns>set of objects in pack.</returns>
	/// <exception cref="System.IO.IOException">a cached pack cannot supply its object ids.</exception>
	/// <remarks>
	/// This method can only be invoked after
	/// <see cref="PackWriter.WritePack"/> has
	/// been invoked and completed successfully.
	/// </remarks>
	public virtual global::NGit.ObjectIdOwnerMap<global::NGit.ObjectIdOwnerMap.Entry> GetObjectSet() {
		if (!cachedPacks.IsEmpty()) {
			throw new System.IO.IOException(JGitText.Get().cachedPacksPreventsListingObjects);
		}
		if (writeBitmaps != null) {
			return writeBitmaps.ObjectSet;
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

	/// <summary>Add a pack index whose contents should be excluded from the result.</summary>
	/// <param name="idx">objects in this index will not be in the output pack.</param>
	public virtual void ExcludeObjects(IObjectIdSet idx) {
		if (excludeInPacks == null) {
			excludeInPacks = new IObjectIdSet[] { idx };
			excludeInPackLast = idx;
		}
		else {
			int cnt = excludeInPacks.Length;
			IObjectIdSet[] newList = new IObjectIdSet[cnt + 1];
			JavaSystem.Arraycopy(excludeInPacks, 0, newList, 0, cnt);
			newList[cnt] = idx;
			excludeInPacks = newList;
		}
	}

	/// <summary>Prepare the list of objects to be written to the pack stream.</summary>
	/// <param name="objectsSource">
	/// iterator of object to store in a pack; order of objects within
	///            each type is important, ordering by type is not needed;
	///            allowed types for objects are
	///            <see cref="Constants.ObjCommit"/>,
	///            <see cref="Constants.ObjTree"/>,
	///            <see cref="Constants.ObjBlob"/> and
	///            <see cref="Constants.ObjTag"/>; objects
	///            returned by iterator may be later reused by caller as object
	///            id and type are internally copied in each iteration.
	/// </param>
	/// <exception cref="System.IO.IOException">when some I/O problem occur during reading objects.</exception>
	/// <remarks>
	/// Iterator exactly determines which objects are included in a pack
	/// and order they appear in pack (except that objects order by type is not
	/// needed at input). This order should conform general rules of ordering
	/// objects in git - by recency and path (type and delta-base first is
	/// internally secured) and responsibility for guaranteeing this order is on
	/// a caller side. Iterator must return each id of object to write exactly
	/// once.
	/// </remarks>
	public virtual void PreparePack(Iterator<RevObject> objectsSource) {
		while (objectsSource.HasNext()) {
			AddObject(objectsSource.Next());
		}
	}

	/// <summary>Prepare the list of objects to be written to the pack stream.</summary>
	/// <param name="c">cached packs to be written.</param>
	/// <remarks>PackWriter will concat and write out the specified packs as-is.</remarks>
	public virtual void PreparePack<T0_>(Collection<T0_> c) where T0_ : CachedPack {
		cachedPacks.AddAll(c);
	}

	/// <summary>Prepare the list of objects to be written to the pack stream.</summary>
	/// <param name="countingMonitor">progress during object enumeration.</param>
	/// <param name="want">
	/// collection of objects to be marked as interesting (start
	///            points of graph traversal). Must not be <c>null</c>.
	/// </param>
	/// <param name="have">
	/// collection of objects to be marked as uninteresting (end
	///            points of graph traversal). Pass <see cref="PackWriter.None"/> if all objects
	///            reachable from <c>want</c> are desired, such as when serving
	///            a clone.
	/// </param>
	/// <exception cref="System.IO.IOException">when some I/O problem occur during reading objects.</exception>
	/// <remarks>
	/// Basing on these 2 sets, another set of objects to put in a pack file is
	/// created: this set consists of all objects reachable (ancestors) from
	/// interesting objects, except uninteresting objects and their ancestors.
	/// This method uses class <see cref="global::NGit.Revwalk.ObjectWalk"/>
	/// extensively to find out that appropriate set of output objects and their
	/// optimal order in output pack. Order is consistent with general git
	/// in-pack rules: sort by object type, recency, path and delta-base first.
	/// </remarks>
	public virtual void PreparePack<T0_, T1_>(IProgressMonitor countingMonitor, Set<T0_> want, Set<T1_> have) where T0_ : ObjectId where T1_ : ObjectId {
		PreparePack(countingMonitor, want, have, None, None);
	}

	/// <summary>Prepare the list of objects to be written to the pack stream.</summary>
	/// <param name="countingMonitor">progress during object enumeration.</param>
	/// <param name="want">
	/// objects of interest, ancestors of which will be included in
	///            the pack. Must not be <c>null</c>.
	/// </param>
	/// <param name="have">
	/// objects whose ancestors (up to and including <c>shallow</c>
	///            commits) do not need to be included in the pack because they
	///            are already available from elsewhere. Must not be
	///            <c>null</c>.
	/// </param>
	/// <param name="shallow">
	/// commits indicating the boundary of the history marked with
	///            <c>have</c>. Shallow commits have parents but those parents
	///            are considered not to be already available. Parents of
	///            <c>shallow</c> commits and earlier generations will be
	///            included in the pack if requested by <c>want</c>. Must not be
	///            <c>null</c>.
	/// </param>
	/// <exception cref="System.IO.IOException">an I/O problem occurred while reading objects.</exception>
	/// <remarks>
	/// Like <see cref="PackWriter.PreparePack"/> but also allows
	/// specifying commits that should not be walked past ("shallow" commits).
	/// The caller is responsible for filtering out commits that should not be
	/// shallow any more ("unshallow" commits as in <see cref="PackWriter.SetShallowPack"/>) from
	/// the shallow set.
	/// </remarks>
	public virtual void PreparePack<T0_, T1_, T2_>(IProgressMonitor countingMonitor, Set<T0_> want, Set<T1_> have, Set<T2_> shallow) where T0_ : ObjectId where T1_ : ObjectId where T2_ : ObjectId {
		PreparePack(countingMonitor, want, have, shallow, None);
	}

	/// <summary>Prepare the list of objects to be written to the pack stream.</summary>
	/// <param name="countingMonitor">progress during object enumeration.</param>
	/// <param name="want">
	/// objects of interest, ancestors of which will be included in
	///            the pack. Must not be <c>null</c>.
	/// </param>
	/// <param name="have">
	/// objects whose ancestors (up to and including <c>shallow</c>
	///            commits) do not need to be included in the pack because they
	///            are already available from elsewhere. Must not be
	///            <c>null</c>.
	/// </param>
	/// <param name="shallow">
	/// commits indicating the boundary of the history marked with
	///            <c>have</c>. Shallow commits have parents but those parents
	///            are considered not to be already available. Parents of
	///            <c>shallow</c> commits and earlier generations will be
	///            included in the pack if requested by <c>want</c>. Must not be
	///            <c>null</c>.
	/// </param>
	/// <param name="noBitmaps">
	/// collection of objects to be excluded from bitmap commit
	///            selection.
	/// </param>
	/// <exception cref="System.IO.IOException">an I/O problem occurred while reading objects.</exception>
	/// <remarks>
	/// Like <see cref="PackWriter.PreparePack"/> but also allows
	/// specifying commits that should not be walked past ("shallow" commits).
	/// The caller is responsible for filtering out commits that should not be
	/// shallow any more ("unshallow" commits as in <see cref="PackWriter.SetShallowPack"/>) from
	/// the shallow set.
	/// </remarks>
	public virtual void PreparePack<T0_, T1_, T2_, T3_>(IProgressMonitor countingMonitor, Set<T0_> want, Set<T1_> have, Set<T2_> shallow, Set<T3_> noBitmaps) where T0_ : ObjectId where T1_ : ObjectId where T2_ : ObjectId where T3_ : ObjectId {
		using (global::NGit.Revwalk.ObjectWalk ow = ObjectWalk)
		{
			ow.AssumeShallow(shallow);
			PreparePack(countingMonitor, ow, want, have, noBitmaps);
		}
	}

	private global::NGit.Revwalk.ObjectWalk ObjectWalk => shallowPack ? new IDepthWalk.ObjectWalk(reader, depth - 1) : new global::NGit.Revwalk.ObjectWalk(reader);

	/// <summary>
	/// A visitation policy which uses the depth at which the object is seen to
	/// decide if re-traversal is necessary. In particular, if the object has
	/// already been visited at this depth or shallower, it is not necessary to
	/// re-visit at this depth.
	/// </summary>
	internal class DepthAwareVisitationPolicy : global::NGit.Revwalk.ObjectWalk.IVisitationPolicy {
		internal readonly Map<ObjectId, int?> lowestDepthVisited = new HashMap<ObjectId, int?>();

		internal readonly global::NGit.Revwalk.ObjectWalk walk;

		internal DepthAwareVisitationPolicy(global::NGit.Revwalk.ObjectWalk walk) {
			this.walk = Objects.RequireNonNull<global::NGit.Revwalk.ObjectWalk>(walk);
		}

		public virtual bool ShouldVisit(RevObject o) {
			int? lastDepth = lowestDepthVisited.Get(o);
			if (lastDepth == null) {
				return true;
			}
			return walk.TreeDepth < lastDepth.IntValue();
		}

		public virtual void Visited(RevObject o) {
			lowestDepthVisited.Put(o, Integer.ValueOf(walk.TreeDepth));
		}
	}

	/// <summary>Prepare the list of objects to be written to the pack stream.</summary>
	/// <param name="countingMonitor">progress during object enumeration.</param>
	/// <param name="walk">ObjectWalk to perform enumeration.</param>
	/// <param name="interestingObjects">
	/// collection of objects to be marked as interesting (start
	///            points of graph traversal). Must not be <c>null</c>.
	/// </param>
	/// <param name="uninterestingObjects">
	/// collection of objects to be marked as uninteresting (end
	///            points of graph traversal). Pass <see cref="PackWriter.None"/> if all objects
	///            reachable from <c>want</c> are desired, such as when serving
	///            a clone.
	/// </param>
	/// <param name="noBitmaps">
	/// collection of objects to be excluded from bitmap commit
	///            selection.
	/// </param>
	/// <exception cref="System.IO.IOException">when some I/O problem occur during reading objects.</exception>
	/// <remarks>
	/// Basing on these 2 sets, another set of objects to put in a pack file is
	/// created: this set consists of all objects reachable (ancestors) from
	/// interesting objects, except uninteresting objects and their ancestors.
	/// This method uses class <see cref="global::NGit.Revwalk.ObjectWalk"/>
	/// extensively to find out that appropriate set of output objects and their
	/// optimal order in output pack. Order is consistent with general git
	/// in-pack rules: sort by object type, recency, path and delta-base first.
	/// </remarks>
	public virtual void PreparePack<T0_, T1_, T2_>(IProgressMonitor countingMonitor, global::NGit.Revwalk.ObjectWalk walk, Set<T0_> interestingObjects, Set<T1_> uninterestingObjects, Set<T2_> noBitmaps) where T0_ : ObjectId where T1_ : ObjectId where T2_ : ObjectId {
		if (countingMonitor == null) {
			countingMonitor = NullProgressMonitor.Instance;
		}
		if (shallowPack && !(walk is IDepthWalk.ObjectWalk)) {
			throw new System.ArgumentException(JGitText.Get().shallowPacksRequireDepthWalk);
		}
		if (filterSpec.TreeDepthLimit >= 0) {
			walk.SetVisitationPolicy(new PackWriter.DepthAwareVisitationPolicy(walk));
		}
		FindObjectsToPack(countingMonitor, walk, interestingObjects, uninterestingObjects, noBitmaps);
	}

	/// <summary>Determine if the pack file will contain the requested object.</summary>
	/// <param name="id">the object to test the existence of.</param>
	/// <returns>true if the object will appear in the output pack file.</returns>
	/// <exception cref="System.IO.IOException">a cached pack cannot be examined.</exception>
	public virtual bool WillInclude(AnyObjectId id) {
		ObjectToPack obj = objectsMap.Get(id);
		return obj != null && !obj.IsEdge;
	}

	/// <summary>Lookup the ObjectToPack object for a given ObjectId.</summary>
	/// <param name="id">the object to find in the pack.</param>
	/// <returns>the object we are packing, or null.</returns>
	public virtual ObjectToPack Get(AnyObjectId id) {
		ObjectToPack obj = objectsMap.Get(id);
		return obj != null && !obj.IsEdge ? obj : null;
	}

	/// <summary>
	/// Computes SHA-1 of lexicographically sorted objects ids written in this
	/// pack, as used to name a pack file in repository.
	/// </summary>
	/// <returns>ObjectId representing SHA-1 name of a pack that was created.</returns>
	public virtual ObjectId ComputeName() {
		byte[] buf = new byte[Constants.ObjectIdLength];
		MessageDigest md = Constants.NewMessageDigest();
		foreach (ObjectToPack otp in SortByName()) {
			otp.CopyRawTo(buf, 0);
			md.Update(buf, 0, Constants.ObjectIdLength);
		}
		return ObjectId.FromRaw(md.Digest());
	}

	/// <summary>Returns the index format version that will be written.</summary>
	/// <value>the index format version.</value>
	/// <remarks>
	/// This method can only be invoked after
	/// <see cref="PackWriter.WritePack"/> has
	/// been invoked and completed successfully.
	/// </remarks>
	public virtual int IndexVersion {
		get {
			int indexVersion = config.IndexVersion;
			if (indexVersion <= 0) {
				foreach (global::NGit.Util.BlockList<ObjectToPack> objs in objectsLists) {
					indexVersion = JavaMath.Max(indexVersion, BasePackIndexWriter.OldestPossibleFormat(objs));
				}
			}
			return indexVersion;
		}
	}

	/// <summary>Create an index file to match the pack file just written.</summary>
	/// <param name="indexStream">
	/// output for the index data. Caller is responsible for closing
	///            this stream.
	/// </param>
	/// <exception cref="System.IO.IOException">the index data could not be written to the supplied stream.</exception>
	/// <remarks>
	/// <para>
	/// Called after
	/// <see cref="PackWriter.WritePack"/>.
	/// </para><para>
	/// Writing an index is only required for local pack storage. Packs sent on
	/// the network do not need to create an index.</para>
	/// </remarks>
	public virtual void WriteIndex(OutputStream indexStream) {
		WriteIndex(BasePackIndexWriter.CreateVersion(indexStream, IndexVersion));
	}

	/// <summary>Create an index file to match the pack file just written.</summary>
	/// <param name="iw">an <see cref="IPackIndexWriter"/> instance to write the index</param>
	/// <exception cref="System.IO.IOException">the index data could not be written to the supplied stream.</exception>
	/// <remarks>
	/// <para>
	/// Called after
	/// <see cref="PackWriter.WritePack"/>.
	/// </para><para>
	/// Writing an index is only required for local pack storage. Packs sent on
	/// the network do not need to create an index.</para>
	/// </remarks>
	public virtual void WriteIndex(IPackIndexWriter iw) {
		if (IsIndexDisabled()) {
			throw new System.IO.IOException(JGitText.Get().cachedPacksPreventsIndexCreation);
		}
		long writeStart = JavaSystem.CurrentTimeMillis();
		iw.Write(SortByName(), packcsum);
		stats.timeWriting += JavaSystem.CurrentTimeMillis() - writeStart;
	}

	/// <summary>
	/// Create an object size index file for the contents of the pack file just
	/// written.
	/// </summary>
	/// <param name="objIdxStream">
	/// output for the object size index data. Caller is responsible
	///            for closing this stream.
	/// </param>
	/// <exception cref="System.IO.IOException">errors while writing</exception>
	/// <remarks>
	/// <para>
	/// Called after
	/// <see cref="PackWriter.WritePack"/> that
	/// populates the list of objects to pack and before
	/// <see cref="PackWriter.WriteBitmapIndex"/> that destroys it.
	/// </para><para>
	/// Writing this index is only required for local pack storage. Packs sent on
	/// the network do not need to create an object size index.</para>
	/// </remarks>
	public virtual void WriteObjectSizeIndex(OutputStream objIdxStream) {
		if (config.MinBytesForObjSizeIndex < 0) {
			return;
		}
		long writeStart = JavaSystem.CurrentTimeMillis();
		// We only need to populate the size of blobs
		global::NGit.IAsyncObjectSizeQueue<ObjectToPack> sizeQueue = reader.GetObjectSize<ObjectToPack>(objectsLists[Constants.ObjBlob], false);
		try {
			while (sizeQueue.Next()) {
				ObjectToPack otp = sizeQueue.Current;
				long sz = sizeQueue.Size;
				otp.FullSize = sz;
			}
		}
		finally {
			sizeQueue.Release();
		}
		PackObjectSizeIndexWriter iw = PackObjectSizeIndexWriter.CreateWriter(objIdxStream, config.MinBytesForObjSizeIndex);
		// All indexed objects because their positions must match primary index order
		iw.Write(SortByName());
		stats.timeWriting += JavaSystem.CurrentTimeMillis() - writeStart;
	}

	/// <summary>
	/// Whether the writer will write a reverse index file. The configuration
	/// flag must be on and the writer must be able to write corresponding
	/// forward index.
	/// </summary>
	/// <returns>whether the writer will write a reverse index file</returns>
	public virtual bool IsReverseIndexEnabled() {
		// Only write the reverse index if the writer is configured to and the
		// forward index that it would correspond to will be written.
		return config.WriteReverseIndex && !IsIndexDisabled();
	}

	/// <summary>Write the pack's reverse index file to the output stream.</summary>
	/// <param name="stream">where to write the file contents to</param>
	/// <exception cref="System.IO.IOException">if writing to the stream fails</exception>
	public virtual void WriteReverseIndex(OutputStream stream) {
		if (!IsReverseIndexEnabled()) {
			return;
		}
		long writeStart = JavaSystem.CurrentTimeMillis();
		PackReverseIndexWriter writer = PackReverseIndexWriter.CreateWriter(stream);
		writer.Write(SortByName(), packcsum);
		stats.timeWriting += JavaSystem.CurrentTimeMillis() - writeStart;
	}

	/// <summary>Create a bitmap index file to match the pack file just written.</summary>
	/// <param name="bitmapIndexWriter">a writer to store the bitmap index in this object database</param>
	/// <exception cref="System.IO.IOException">the index data could not be written using the supplied writer</exception>
	/// <remarks>Called after <see cref="PackWriter.PrepareBitmapIndex"/>.</remarks>
	public virtual void WriteBitmapIndex(IPackBitmapIndexWriter bitmapIndexWriter) {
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
			cnt += objectsLists[Constants.ObjCommit].Size();
			cnt += objectsLists[Constants.ObjTree].Size();
			cnt += objectsLists[Constants.ObjBlob].Size();
			cnt += objectsLists[Constants.ObjTag].Size();
			sortedByName = new global::NGit.Util.BlockList<ObjectToPack>(cnt);
			sortedByName.AddAll(objectsLists[Constants.ObjCommit]);
			sortedByName.AddAll(objectsLists[Constants.ObjTree]);
			sortedByName.AddAll(objectsLists[Constants.ObjBlob]);
			sortedByName.AddAll(objectsLists[Constants.ObjTag]);
			Collections.Sort<ObjectToPack>(sortedByName);
		}
		return sortedByName;
	}

	private void BeginPhase(PackWriter.PackingPhase phase, IProgressMonitor monitor, long cnt) {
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

	private void EndPhase(IProgressMonitor monitor) {
		monitor.EndTask();
	}

	/// <summary>Write the prepared pack to the supplied stream.</summary>
	/// <param name="compressMonitor">progress monitor to report object compression work.</param>
	/// <param name="writeMonitor">progress monitor to report the number of objects written.</param>
	/// <param name="packStream">
	/// output stream of pack data. The stream should be buffered by
	///            the caller. The caller is responsible for closing the stream.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// an error occurred reading a local object's data to include in
	///             the pack, or writing compressed object data to the output
	///             stream.
	/// </exception>
	/// <exception cref="WriteAbortedException">
	/// the write operation is aborted by
	///             <see cref="IObjectCountCallback"/> .
	/// </exception>
	/// <remarks>
	/// <para>
	/// Called after
	/// <see cref="PackWriter.PreparePack"/> or
	/// <see cref="PackWriter.PreparePack"/>.
	/// </para><para>
	/// Performs delta search if enabled and writes the pack stream.
	/// </para><para>
	/// All reused objects data checksum (Adler32/CRC32) is computed and
	/// validated against existing checksum.</para>
	/// </remarks>
	public virtual void WritePack(IProgressMonitor compressMonitor, IProgressMonitor writeMonitor, OutputStream packStream) {
		if (compressMonitor == null) {
			compressMonitor = NullProgressMonitor.Instance;
		}
		if (writeMonitor == null) {
			writeMonitor = NullProgressMonitor.Instance;
		}
		excludeInPacks = null;
		excludeInPackLast = null;
		bool needSearchForReuse = reuseSupport != null && (reuseDeltas || config.IsReuseObjects || !cachedPacks.IsEmpty());
		if (compressMonitor is BatchingProgressMonitor) {
			long delay = 1000;
			if (needSearchForReuse && config.IsDeltaCompress) {
				delay = 500;
			}
			((BatchingProgressMonitor)compressMonitor).SetDelayStart(delay, TimeUnit.MILLISECONDS);
		}
		if (needSearchForReuse) {
			SearchForReuse(compressMonitor);
		}
		if (config.IsDeltaCompress) {
			SearchForDeltas(compressMonitor);
		}
		crc32 = new CRC32();
		PackOutputStream @out = new PackOutputStream(writeMonitor, IsIndexDisabled() ? packStream : new CheckedOutputStream(packStream, crc32), this);
		long objCnt = packfileUriConfig == null ? ObjectCount : UnoffloadedObjectCount;
		stats.totalObjects = objCnt;
		if (callback != null) {
			callback.SetObjectCount(objCnt);
		}
		BeginPhase(PackWriter.PackingPhase.Writing, writeMonitor, objCnt);
		long writeStart = JavaSystem.CurrentTimeMillis();
		try {
			List<CachedPack> unwrittenCachedPacks;
			if (packfileUriConfig != null) {
				unwrittenCachedPacks = new ArrayList<CachedPack>();
				ICachedPackUriProvider p = packfileUriConfig.cachedPackUriProvider;
				PacketLineOut o = packfileUriConfig.pckOut;
				o.WriteString("packfile-uris\n");
				//$NON-NLS-1$
				foreach (CachedPack pack in cachedPacks) {
					ICachedPackUriProvider.PackInfo packInfo = p.GetInfo(pack, packfileUriConfig.protocolsSupported);
					if (packInfo != null) {
						o.WriteString(packInfo.Hash + ' ' + packInfo.Uri + '\n');
						stats.offloadedPackfiles += 1;
						stats.offloadedPackfileSize += packInfo.Size;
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
			@out.WriteFileHeader(PackVersionGenerated, objCnt);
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
				long deltaCnt = pack.DeltaCount;
				stats.reusedObjects += pack.ObjectCount;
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

	/// <summary>
	/// Get statistics of what this PackWriter did in order to create the final
	/// pack stream.
	/// </summary>
	/// <value>
	/// description of what this PackWriter did in order to create the
	///         final pack stream. This should only be invoked after the calls to
	///         create the pack/index/bitmap have completed.
	/// </value>
	public virtual PackStatistics Statistics => new PackStatistics(stats);

	/// <summary>Get snapshot of the current state of this PackWriter.</summary>
	/// <returns>snapshot of the current state of this PackWriter.</returns>
	public virtual PackWriter.State GetState() {
		return state.Snapshot();
	}

	/// <summary>Release all resources used by this writer.</summary>
	public virtual void Close() {
		reader.Close();
		if (myDeflater != null) {
			myDeflater.End();
			myDeflater = null;
		}
		instances.Remove(selfRef);
	}

	private void SearchForReuse(IProgressMonitor monitor) {
		long cnt = 0;
		cnt += objectsLists[Constants.ObjCommit].Size();
		cnt += objectsLists[Constants.ObjTree].Size();
		cnt += objectsLists[Constants.ObjBlob].Size();
		cnt += objectsLists[Constants.ObjTag].Size();
		long start = JavaSystem.CurrentTimeMillis();
		searchForReuseStartTimeEpoc = start;
		BeginPhase(PackWriter.PackingPhase.FindingSources, monitor, cnt);
		if (cnt <= 4096) {
			// For small object counts, do everything as one list.
			global::NGit.Util.BlockList<ObjectToPack> tmp = new global::NGit.Util.BlockList<ObjectToPack>((int)cnt);
			tmp.AddAll(objectsLists[Constants.ObjTag]);
			tmp.AddAll(objectsLists[Constants.ObjCommit]);
			tmp.AddAll(objectsLists[Constants.ObjTree]);
			tmp.AddAll(objectsLists[Constants.ObjBlob]);
			SearchForReuse(monitor, tmp);
			if (pruneCurrentObjectList) {
				// If the list was pruned, we need to re-prune the main lists.
				PruneEdgesFromObjectList(objectsLists[Constants.ObjCommit]);
				PruneEdgesFromObjectList(objectsLists[Constants.ObjTree]);
				PruneEdgesFromObjectList(objectsLists[Constants.ObjBlob]);
				PruneEdgesFromObjectList(objectsLists[Constants.ObjTag]);
			}
		}
		else {
			SearchForReuse(monitor, objectsLists[Constants.ObjTag]);
			SearchForReuse(monitor, objectsLists[Constants.ObjCommit]);
			SearchForReuse(monitor, objectsLists[Constants.ObjTree]);
			SearchForReuse(monitor, objectsLists[Constants.ObjBlob]);
		}
		EndPhase(monitor);
		stats.timeSearchingForReuse = JavaSystem.CurrentTimeMillis() - start;
		if (config.IsReuseDeltas && config.CutDeltaChains) {
			CutDeltaChains(objectsLists[Constants.ObjTree]);
			CutDeltaChains(objectsLists[Constants.ObjBlob]);
		}
	}

	private void SearchForReuse(IProgressMonitor monitor, List<ObjectToPack> list) {
		pruneCurrentObjectList = false;
		reuseSupport.SelectObjectRepresentation(this, monitor, list);
		if (pruneCurrentObjectList) {
			PruneEdgesFromObjectList(list);
		}
	}

	private void CutDeltaChains(global::NGit.Util.BlockList<ObjectToPack> list) {
		int max = config.MaxDeltaDepth;
		for (int idx = list.Size() - 1; idx >= 0; idx--) {
			int d = 0;
			ObjectToPack b = list.Get(idx).DeltaBase;
			while (b != null) {
				if (d < b.ChainLength) {
					break;
				}
				b.ChainLength = ++d;
				if (d >= max && b.IsDeltaRepresentation) {
					ReselectNonDelta(b);
					break;
				}
				b = b.DeltaBase;
			}
		}
		if (config.IsDeltaCompress) {
			foreach (ObjectToPack otp in list) {
				otp.ClearChainLength();
			}
		}
	}

	private void SearchForDeltas(IProgressMonitor monitor) {
		// Commits and annotated tags tend to have too many differences to
		// really benefit from delta compression. Consequently just don't
		// bother examining those types here.
		//
		ObjectToPack[] list = new ObjectToPack[objectsLists[Constants.ObjTree].Size() + objectsLists[Constants.ObjBlob].Size() + edgeObjects.Size()];
		int cnt = 0;
		cnt = FindObjectsNeedingDelta(list, cnt, Constants.ObjTree);
		cnt = FindObjectsNeedingDelta(list, cnt, Constants.ObjBlob);
		if (cnt == 0) {
			return;
		}
		int nonEdgeCnt = cnt;
		// Queue up any edge objects that we might delta against.  We won't
		// be sending these as we assume the other side has them, but we need
		// them in the search phase below.
		//
		foreach (ObjectToPack eo in edgeObjects) {
			eo.Weight = 0;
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
		BeginPhase(PackWriter.PackingPhase.GettingSizes, monitor, cnt);
		global::NGit.IAsyncObjectSizeQueue<ObjectToPack> sizeQueue = reader.GetObjectSize<ObjectToPack>(Arrays.AsList<ObjectToPack>(list).SubList(0, cnt), false);
		try {
			long limit = JavaMath.Min(config.BigFileThreshold, Integer.MAX_VALUE);
			for (; ; ) {
				try {
					if (!sizeQueue.Next()) {
						break;
					}
				}
				catch (MissingObjectException notFound) {
					monitor.Update(1);
					if (ignoreMissingUninteresting) {
						ObjectToPack otp = sizeQueue.Current;
						if (otp != null && otp.IsEdge) {
							otp.SetDoNotDelta();
							continue;
						}
						otp = objectsMap.Get(notFound.ObjectId);
						if (otp != null && otp.IsEdge) {
							otp.SetDoNotDelta();
							continue;
						}
					}
					throw notFound;
				}
				ObjectToPack otp_1 = sizeQueue.Current;
				if (otp_1 == null) {
					otp_1 = objectsMap.Get(sizeQueue.ObjectId);
				}
				long sz = sizeQueue.Size;
				if (DeltaIndex.Blksz < sz && sz < limit) {
					otp_1.Weight = (int)sz;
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
			int cmp = (a.IsDoNotDelta ? 1 : 0) - (b.IsDoNotDelta ? 1 : 0);
			if (cmp != 0) {
				return cmp;
			}
			cmp = a.Type - b.Type;
			if (cmp != 0) {
				return cmp;
			}
			cmp = (a.PathHash >>> 1) - (b.PathHash >>> 1);
			if (cmp != 0) {
				return cmp;
			}
			cmp = (a.PathHash & 1) - (b.PathHash & 1);
			if (cmp != 0) {
				return cmp;
			}
			cmp = (a.IsEdge ? 0 : 1) - (b.IsEdge ? 0 : 1);
			if (cmp != 0) {
				return cmp;
			}
			return b.Weight - a.Weight;
		}));
		// Above we stored the objects we cannot delta onto the end.
		// Remove them from the list so we don't waste time on them.
		while (0 < cnt && list[cnt - 1].IsDoNotDelta) {
			if (!list[cnt - 1].IsEdge) {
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
			if (!list[i].IsEdge && list[i].IsDeltaRepresentation) {
				stats.deltasFound++;
			}
		}
	}

	private int FindObjectsNeedingDelta(ObjectToPack[] list, int cnt, int type) {
		foreach (ObjectToPack otp in objectsLists[type]) {
			if (otp.IsDoNotDelta) {
				continue;
			}
			if (otp.IsDeltaRepresentation) {
				continue;
			}
			otp.Weight = 0;
			list[cnt++] = otp;
		}
		return cnt;
	}

	private void ReselectNonDelta(ObjectToPack otp) {
		otp.ClearDeltaBase();
		otp.ClearReuseAsIs();
		bool old = reuseDeltas;
		reuseDeltas = false;
		reuseSupport.SelectObjectRepresentation(this, NullProgressMonitor.Instance, Collections.Singleton<ObjectToPack>(otp));
		reuseDeltas = old;
	}

	private void SearchForDeltas(IProgressMonitor monitor, ObjectToPack[] list, int cnt) {
		int threads = config.Threads;
		if (threads == 0) {
			threads = Runtime.GetRuntime().AvailableProcessors();
		}
		if (threads <= 1 || cnt <= config.DeltaSearchWindowSize) {
			SingleThreadDeltaSearch(monitor, list, cnt);
		}
		else {
			ParallelDeltaSearch(monitor, list, cnt, threads);
		}
	}

	private void SingleThreadDeltaSearch(IProgressMonitor monitor, ObjectToPack[] list, int cnt) {
		long totalWeight = 0;
		for (int i = 0; i < cnt; i++) {
			ObjectToPack o = list[i];
			totalWeight += DeltaTask.GetAdjustedWeight(o);
		}
		long bytesPerUnit = 1;
		while (DeltaTask.MaxMeter <= (totalWeight / bytesPerUnit)) {
			bytesPerUnit <<= 10;
		}
		int cost = (int)(totalWeight / bytesPerUnit);
		if (totalWeight % bytesPerUnit != 0) {
			cost++;
		}
		BeginPhase(PackWriter.PackingPhase.Compressing, monitor, cost);
		(new DeltaWindow(config, new DeltaCache(config), reader, monitor, bytesPerUnit, list, 0, cnt)).Search();
		EndPhase(monitor);
	}

	private void ParallelDeltaSearch(IProgressMonitor monitor, ObjectToPack[] list, int cnt, int threads) {
		DeltaCache dc = new ThreadSafeDeltaCache(config);
		ThreadSafeProgressMonitor pm = new ThreadSafeProgressMonitor(monitor);
		DeltaTask.Block taskBlock = new DeltaTask.Block(threads, config, reader, dc, pm, list, 0, cnt);
		taskBlock.PartitionTasks();
		BeginPhase(PackWriter.PackingPhase.Compressing, monitor, taskBlock.Cost());
		pm.StartWorkers(taskBlock.tasks.Size());
		Executor executor = config.Executor;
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
			foreach (var f in futures) {
				try {
					f.Get();
				}
				catch (ExecutionException failed) {
					errors.Add(failed.GetCause());
				}
			}
		}
		catch (System.Threading.ThreadInterruptedException ie) {
			foreach (var f in futures) {
				f.Cancel(true);
			}
			throw new System.IO.IOException(JGitText.Get().packingCancelledDuringObjectsWriting, ie);
		}
	}

	private void WriteObjects(PackOutputStream @out) {
		WriteObjects(@out, objectsLists[Constants.ObjCommit]);
		WriteObjects(@out, objectsLists[Constants.ObjTag]);
		WriteObjects(@out, objectsLists[Constants.ObjTree]);
		WriteObjects(@out, objectsLists[Constants.ObjBlob]);
	}

	private void WriteObjects(PackOutputStream @out, List<ObjectToPack> list) {
		if (list.IsEmpty()) {
			return;
		}
		typeStats = stats.objectTypes[list.Get(0).Type];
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
		if (!otp.IsWritten) {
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
		while (otp.IsReuseAsIs) {
			WriteBase(@out, otp.DeltaBase);
			if (otp.IsWritten) {
				return;
			}
			// Delta chain cycle caused this to write already.
			crc32.Reset();
			otp.Offset = @out.Length();
			try {
				reuseSupport.CopyObjectAsIs(@out, otp, reuseValidate);
				@out.EndObject();
				otp.CRC = (int)crc32.GetValue();
				typeStats.reusedObjects++;
				if (otp.IsDeltaRepresentation) {
					typeStats.reusedDeltas++;
					typeStats.deltaBytes += @out.Length() - otp.Offset;
				}
				return;
			}
			catch (StoredObjectRepresentationNotAvailableException gone) {
				if (otp.Offset == @out.Length()) {
					otp.Offset = 0;
					otp.ClearDeltaBase();
					otp.ClearReuseAsIs();
					reuseSupport.SelectObjectRepresentation(this, NullProgressMonitor.Instance, Collections.Singleton<ObjectToPack>(otp));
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
		if (otp.IsDeltaRepresentation) {
			WriteDeltaObjectDeflate(@out, otp);
		}
		else {
			WriteWholeObjectDeflate(@out, otp);
		}
		@out.EndObject();
		otp.CRC = (int)crc32.GetValue();
	}

	private void WriteBase(PackOutputStream @out, ObjectToPack @base) {
		if (@base != null && !@base.IsWritten && !@base.IsEdge) {
			WriteObjectImpl(@out, @base);
		}
	}

	private void WriteWholeObjectDeflate(PackOutputStream @out, ObjectToPack otp) {
		global::Sharpen.Deflater deflater = Deflater();
		ObjectLoader ldr = reader.Open(otp, otp.Type);
		crc32.Reset();
		otp.Offset = @out.Length();
		@out.WriteHeader(otp, ldr.Size);
		deflater.Reset();
		DeflaterOutputStream dst = new DeflaterOutputStream(@out, deflater);
		ldr.CopyTo(dst);
		dst.Finish();
	}

	private void WriteDeltaObjectDeflate(PackOutputStream @out, ObjectToPack otp) {
		WriteBase(@out, otp.DeltaBase);
		crc32.Reset();
		otp.Offset = @out.Length();
		DeltaCache.Ref @ref = otp.PopCachedDelta();
		if (@ref != null) {
			byte[] zbuf = @ref.Get();
			if (zbuf != null) {
				@out.WriteHeader(otp, otp.CachedSize);
				@out.Write(zbuf);
				typeStats.cntDeltas++;
				typeStats.deltaBytes += @out.Length() - otp.Offset;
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
		typeStats.deltaBytes += @out.Length() - otp.Offset;
	}

	private TemporaryBuffer.Heap Delta(ObjectToPack otp) {
		DeltaIndex index = new DeltaIndex(Buffer(otp.DeltaBaseId));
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
		return or.Open(objId).GetCachedBytes(config.BigFileThreshold);
	}

	private global::Sharpen.Deflater Deflater() {
		if (myDeflater == null) {
			myDeflater = new global::Sharpen.Deflater(config.CompressionLevel);
		}
		return myDeflater;
	}

	private void WriteChecksum(PackOutputStream @out) {
		packcsum = @out.Digest;
		@out.Write(packcsum);
	}

	private void FindObjectsToPack<T0_, T1_, T2_>(IProgressMonitor countingMonitor, global::NGit.Revwalk.ObjectWalk walker, Set<T0_> want, Set<T1_> have, Set<T2_> noBitmaps) where T0_ : ObjectId where T1_ : ObjectId where T2_ : ObjectId {
		long countingStart = JavaSystem.CurrentTimeMillis();
		BeginPhase(PackWriter.PackingPhase.Counting, countingMonitor, IProgressMonitor.Unknown);
		stats.interestingObjects = Collections.UnmodifiableSet<ObjectId>(new HashSet<ObjectId>(Collections.ListOf<ObjectId>(want)));
		stats.uninterestingObjects = Collections.UnmodifiableSet<ObjectId>(new HashSet<ObjectId>(Collections.ListOf<ObjectId>(have)));
		excludeFromBitmapSelection = Collections.SetOf<ObjectId>(noBitmaps);
		canBuildBitmaps = config.BuildBitmaps && !shallowPack && have.IsEmpty() && createBitmaps;
		if (!shallowPack && useBitmaps) {
			IBitmapIndex bitmapIndex = reader.BitmapIndex;
			if (bitmapIndex != null) {
				BitmapWalker bitmapWalker = new BitmapWalker(walker, bitmapIndex, countingMonitor);
				FindObjectsToPackUsingBitmaps(bitmapWalker, want, have);
				EndPhase(countingMonitor);
				stats.timeCounting = JavaSystem.CurrentTimeMillis() - countingStart;
				stats.bitmapIndexMisses = bitmapWalker.CountOfBitmapIndexMisses;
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
			walker.Sort(RevSort.CommitTimeDesc);
		}
		else {
			walker.Sort(RevSort.Topo);
			if (thin) {
				walker.Sort(RevSort.Boundary, true);
			}
		}
		List<RevObject> wantObjs = new ArrayList<RevObject>(want.Size());
		List<RevObject> haveObjs = new ArrayList<RevObject>(haveEst);
		List<RevTag> wantTags = new ArrayList<RevTag>(want.Size());
		// Retrieve the RevWalk's versions of "want" and "have" objects to
		// maintain any state previously set in the RevWalk.
		IAsyncRevObjectQueue q = walker.ParseAny<ObjectId>(all, true);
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
					if (ignoreMissingUninteresting && have.Contains(e.ObjectId)) {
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
				all.Add(tag.Object);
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
		if (walker is IDepthWalk.ObjectWalk) {
			IDepthWalk.ObjectWalk depthWalk = (IDepthWalk.ObjectWalk)walker;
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
					RevTree t = ((RevCommit)obj).Tree;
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
		int maxBases = config.DeltaSearchWindowSize;
		Set<RevTree> baseTrees = new HashSet<RevTree>();
		global::NGit.Util.BlockList<RevCommit> commits = new global::NGit.Util.BlockList<RevCommit>();
		Set<ObjectId> roots = new HashSet<ObjectId>();
		RevCommit c;
		while ((c = walker.Next()) != null) {
			if (Exclude(c)) {
				continue;
			}
			if (c.Has(RevFlag.Uninteresting)) {
				if (baseTrees.Size() <= maxBases) {
					baseTrees.Add(c.Tree);
				}
				continue;
			}
			commits.Add(c);
			if (c.ParentCount == 0) {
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
				for (int i = 0; i < cmit.ParentCount; i++) {
					RevCommit p = cmit.GetParent(i);
					if (!p.Has(added) && !p.Has(RevFlag.Uninteresting) && !Exclude(p)) {
						p.Add(added);
						AddObject(p, 0);
						commitCnt++;
					}
				}
				if (!putTagTargets && 4096 < commitCnt) {
					foreach (ObjectId id in tagTargets) {
						RevObject obj = walker.LookupOrNull(id);
						if (obj is RevCommit && obj.Has(include) && !obj.Has(RevFlag.Uninteresting) && !obj.Has(added)) {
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
				if (o.Has(RevFlag.Uninteresting)) {
					continue;
				}
				if (Exclude(o)) {
					continue;
				}
				int pathHash = walker.PathHashCode;
				byte[] pathBuf = walker.PathBuffer;
				int pathLen = walker.PathLength;
				bases.AddBase(o.Type, pathBuf, pathLen, pathHash);
				if (!DepthSkip(o, walker)) {
					FilterAndAddObject(o, o.Type, pathHash, want);
				}
				countingMonitor.Update(1);
			}
		}
		else {
			RevObject o;
			while ((o = walker.NextObject()) != null) {
				if (o.Has(RevFlag.Uninteresting)) {
					continue;
				}
				if (Exclude(o)) {
					continue;
				}
				if (!DepthSkip(o, walker)) {
					FilterAndAddObject(o, o.Type, walker.PathHashCode, want);
				}
				countingMonitor.Update(1);
			}
		}
		foreach (CachedPack pack in cachedPacks) {
			countingMonitor.Update((int)pack.ObjectCount);
		}
		EndPhase(countingMonitor);
		stats.timeCounting = JavaSystem.CurrentTimeMillis() - countingStart;
		stats.bitmapIndexMisses = -1;
	}

	private void FindObjectsToPackUsingBitmaps<T0_, T1_>(BitmapWalker bitmapWalker, Set<T0_> want, Set<T1_> have) where T0_ : ObjectId where T1_ : ObjectId {
		IBitmapIndex.IBitmapBuilder haveBitmap = bitmapWalker.FindObjects(have, null, true);
		IBitmapIndex.IBitmapBuilder wantBitmap = bitmapWalker.FindObjects(want, haveBitmap, false);
		IBitmapIndex.IBitmapBuilder needBitmap = wantBitmap.AndNot(haveBitmap);
		if (useCachedPacks && reuseSupport != null && !reuseValidate && (excludeInPacks == null || excludeInPacks.Length == 0)) {
			cachedPacks.AddAll(reuseSupport.GetCachedPacksAndUpdate(needBitmap));
		}
		foreach (BitmapObject obj in needBitmap) {
			ObjectId objectId = obj.ObjectId;
			if (Exclude(objectId)) {
				needBitmap.Remove(objectId);
				continue;
			}
			FilterAndAddObject(objectId, obj.Type, 0, want);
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
			if (obj.IsEdge) {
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

	/// <summary>Include one object to the output file.</summary>
	/// <param name="object">the object to add.</param>
	/// <exception cref="IncorrectObjectTypeException">the object is an unsupported type.</exception>
	/// <remarks>
	/// Objects are written in the order they are added. If the same object is
	/// added twice, it may be written twice, creating a larger than necessary
	/// file.
	/// </remarks>
	public virtual void AddObject(RevObject @object) {
		if (!Exclude(@object)) {
			AddObject(@object, 0);
		}
	}

	private void AddObject(RevObject @object, int pathHashCode) {
		AddObject(@object, @object.Type, pathHashCode);
	}

	private void AddObject(AnyObjectId src, int type, int pathHashCode) {
		ObjectToPack otp;
		if (reuseSupport != null) {
			otp = reuseSupport.NewObjectToPack(src, type);
		}
		else {
			otp = new ObjectToPack(src, type);
		}
		otp.PathHash = pathHashCode;
		objectsLists[type].Add(otp);
		objectsMap.Add<ObjectToPack>(otp);
	}

	/// <summary>
	/// Determines if the object should be omitted from the pack as a result of
	/// its depth (probably because of the tree:&lt;depth&gt; filter).
	/// </summary>
	/// <param name="obj">the object to check whether it should be omitted.</param>
	/// <param name="walker">the walker being used for traveresal.</param>
	/// <returns>whether the given object should be skipped.</returns>
	/// <remarks>
	/// <para>
	/// Causes <c>walker</c> to skip traversing the current tree, which ought to
	/// have just started traversal, assuming this method is called as soon as a
	/// new depth is reached.
	/// </para><para>
	/// This method increments the <c>treesTraversed</c> statistic.</para>
	/// </remarks>
	private bool DepthSkip(RevObject obj, global::NGit.Revwalk.ObjectWalk walker) {
		long treeDepth = walker.TreeDepth;
		// Check if this object needs to be rejected because it is a tree or
		// blob that is too deep from the root tree.
		// A blob is considered one level deeper than the tree that contains it.
		if (obj.Type == Constants.ObjBlob) {
			treeDepth++;
		}
		else {
			stats.treesTraversed++;
		}
		if (filterSpec.TreeDepthLimit < 0 || treeDepth <= filterSpec.TreeDepthLimit) {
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
		long blobLimit = filterSpec.BlobLimit;
		if (blobLimit >= 0 && type == Constants.ObjBlob && !want.Contains(src) && !reader.IsNotLargerThan(src, Constants.ObjBlob, blobLimit)) {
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
		foreach (IObjectIdSet idx in excludeInPacks) {
			if (idx.Contains(objectId)) {
				excludeInPackLast = idx;
				return true;
			}
		}
		return false;
	}

	/// <summary>Select an object representation for this writer.</summary>
	/// <param name="otp">the object being packed.</param>
	/// <param name="next">the next available representation from the repository.</param>
	/// <returns>
	/// whether the search should continue in the hopes of finding a
	///         better representation
	/// </returns>
	/// <remarks>
	/// An <see cref="ObjectReader"/> implementation should invoke
	/// this method once for each representation available for an object, to
	/// allow the writer to find the most suitable one for the output.
	///
	/// This method tries to take a very simple approach to avoiding delta chains
	/// during object reuse by selecting from the oldest pack that contains them.
	/// This helps select many objects from the same pack which helps make good
	/// use of any WindowCache caching, and it helps prevent cycles because a
	/// pack must not have a cycle in the delta chain. If both objects A and B
	/// are chosen out of the same source pack then there cannot be an A-&gt;B-&gt;A
	/// cycle.
	///
	/// The oldest pack is also the most likely to have the smallest deltas. It
	/// generally is the biggest pack in the system and probably came from the
	/// clone (or last GC) of this repository, where all objects were previously
	/// considered and packed tightly together. If an object appears again (for
	/// example due to a revert and a push into this repository) the newer copy
	/// won't be nearly as small as the older delta version of it, even if the
	/// newer one is also itself a delta.
	///
	/// Thus this method is optimized for being called in an order that presumes
	/// that earlier representations are better than later ones, and it expects
	/// representations from older pack files to be tested first, and it will
	/// shortcut any searching once it is satisfied with the selected
	/// representation. Perhaps ideally representation testing ordering should be
	/// based on packfile object count instead of age since file age can be
	/// altered, and be deceiving for other reasons. Perhaps the presence of a
	/// bitmap file for a pack file should prioritize it to be tested even
	/// earlier than object count?
	/// </remarks>
	public virtual bool Select(ObjectToPack otp, StoredObjectRepresentation next) {
		int nFmt = next.Format;
		if (!cachedPacks.IsEmpty()) {
			if (otp.IsEdge) {
				return false;
			}
			if (nFmt == StoredObjectRepresentation.PackWhole || nFmt == StoredObjectRepresentation.PackDelta) {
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
		if (nFmt == StoredObjectRepresentation.PackDelta && reuseDeltas && ReuseDeltaFor(otp)) {
			ObjectId baseId = next.DeltaBase;
			ObjectToPack ptr = objectsMap.Get(baseId);
			if (ptr != null && !ptr.IsEdge) {
				return UseDelta(otp, next, ptr);
			}
			if (thin && Have(ptr, baseId)) {
				return UseDelta(otp, next, baseId);
			}
			otp.ClearDeltaBase();
			otp.ClearReuseAsIs();
		}
		else if (nFmt == StoredObjectRepresentation.PackWhole && config.IsReuseObjects) {
			int nWeight = next.Weight;
			if (otp.IsReuseAsIs && !otp.IsDeltaRepresentation) {
				// We've chosen another PACK_WHOLE format for this object,
				// choose the one that has the smaller compressed size.
				//
				if (otp.Weight < nWeight) {
					return true;
				}
			}
			otp.ClearDeltaBase();
			otp.SetReuseAsIs();
			otp.Weight = nWeight;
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
		return (ptr != null && ptr.IsEdge) || (haveObjects != null && haveObjects.Contains(objectId));
	}

	/// <summary>Prepares the bitmaps to be written to the bitmap index file.</summary>
	/// <param name="pm">progress monitor to report bitmap building work.</param>
	/// <returns>whether a bitmap index may be written.</returns>
	/// <exception cref="System.IO.IOException">when some I/O problem occur during reading objects.</exception>
	/// <remarks>
	/// <para>
	/// Bitmaps can be used to speed up fetches and clones by storing the entire
	/// object graph at selected commits. Writing a bitmap index is an optional
	/// feature that not all pack users may require.
	/// </para><para>
	/// Called after <see cref="PackWriter.WriteIndex"/>.
	/// </para><para>
	/// To reduce memory internal state is cleared during this method, rendering
	/// the PackWriter instance useless for anything further than a call to write
	/// out the new bitmaps with
	/// <see cref="PackWriter.WriteBitmapIndex"/>.</para>
	/// </remarks>
	public virtual bool PrepareBitmapIndex(IProgressMonitor pm) {
		if (!canBuildBitmaps || ObjectCount > Integer.MAX_VALUE || !cachedPacks.IsEmpty()) {
			return false;
		}
		if (pm == null) {
			pm = NullProgressMonitor.Instance;
		}
		int numCommits = objectsLists[Constants.ObjCommit].Size();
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
		int type = otp.Type;
		if ((type & 2) != 0) {
			return true;
		}
		if (type == Constants.ObjCommit) {
			return reuseDeltaCommits;
		}
		if (type == Constants.ObjTag) {
			return false;
		}
		return true;
	}

	internal class MutableState {
		/// <summary>Estimated size of a single ObjectToPack instance.</summary>
		// Assume 64-bit pointers, since this is just an estimate.
		[Sharpen.JavaName("OBJECT_TO_PACK_SIZE")] internal const long ObjectToPackSize = (2 * 8) + (2 * 8) + (2 * 8) + (8 + 8) + 8 + 40 + 8;

		// Reference in BlockList
		internal readonly long totalDeltaSearchBytes;

		internal volatile PackWriter.PackingPhase phase;

		internal MutableState(PackWriter outer_) {
			this.outer_ = outer_;
			phase = PackWriter.PackingPhase.Counting;
			if (outer_.config.IsDeltaCompress) {
				int threads = outer_.config.Threads;
				if (threads <= 0) {
					threads = Runtime.GetRuntime().AvailableProcessors();
				}
				totalDeltaSearchBytes = (threads * outer_.config.DeltaSearchMemoryLimit) + outer_.config.BigFileThreshold;
			}
			else {
				totalDeltaSearchBytes = 0;
			}
		}

		internal virtual PackWriter.State Snapshot() {
			long objCnt = 0;
			global::NGit.Util.BlockList<ObjectToPack>[] lists = outer_.objectsLists;
			if (lists != null) {
				objCnt += lists[Constants.ObjCommit].Size();
				objCnt += lists[Constants.ObjTree].Size();
				objCnt += lists[Constants.ObjBlob].Size();
				objCnt += lists[Constants.ObjTag].Size();
				// Exclude CachedPacks.
			}
			long bytesUsed = ObjectToPackSize * objCnt;
			PackWriter.PackingPhase curr = phase;
			if (curr == PackWriter.PackingPhase.Compressing) {
				bytesUsed += totalDeltaSearchBytes;
			}
			return new PackWriter.State(this.outer_, curr, bytesUsed);
		}

		internal readonly PackWriter outer_;
	}

	/// <summary>Possible states that a PackWriter can be in.</summary>
	public class PackingPhase : Sharpen.Enum {
		/// <summary>Counting objects phase.</summary>
		[Sharpen.JavaName("COUNTING")] public static readonly PackingPhase Counting = (PackingPhase)new PackingPhase().Init("COUNTING", 0);

		/// <summary>Getting sizes phase.</summary>
		[Sharpen.JavaName("GETTING_SIZES")] public static readonly PackingPhase GettingSizes = (PackingPhase)new PackingPhase().Init("GETTING_SIZES", 1);

		/// <summary>Finding sources phase.</summary>
		[Sharpen.JavaName("FINDING_SOURCES")] public static readonly PackingPhase FindingSources = (PackingPhase)new PackingPhase().Init("FINDING_SOURCES", 2);

		/// <summary>Compressing objects phase.</summary>
		[Sharpen.JavaName("COMPRESSING")] public static readonly PackingPhase Compressing = (PackingPhase)new PackingPhase().Init("COMPRESSING", 3);

		/// <summary>Writing objects phase.</summary>
		[Sharpen.JavaName("WRITING")] public static readonly PackingPhase Writing = (PackingPhase)new PackingPhase().Init("WRITING", 4);

		/// <summary>Building bitmaps phase.</summary>
		[Sharpen.JavaName("BUILDING_BITMAPS")] public static readonly PackingPhase BuildingBitmaps = (PackingPhase)new PackingPhase().Init("BUILDING_BITMAPS", 5);

		private static readonly PackingPhase[] values_ = { Counting, GettingSizes, FindingSources, Compressing, Writing, BuildingBitmaps };

		public static PackingPhase[] Values() {
			return (PackingPhase[])values_.Clone();
		}

		public static PackingPhase ValueOf(string name) {
			return (PackingPhase)Sharpen.Enum.ValueOf(typeof(PackingPhase), name);
		}
	}

	/// <summary>Summary of the current state of a PackWriter.</summary>
	public class State {
		internal readonly PackWriter.PackingPhase phase;

		internal readonly long bytesUsed;

		internal State(PackWriter outer_, PackWriter.PackingPhase phase, long bytesUsed) {
			this.outer_ = outer_;
			this.phase = phase;
			this.bytesUsed = bytesUsed;
		}

		/// <summary>Get pack config</summary>
		/// <value>the PackConfig used to build the writer.</value>
		public virtual PackConfig Config => outer_.config;

		/// <summary>Get packing phase</summary>
		/// <value>the current phase of the writer.</value>
		public virtual PackWriter.PackingPhase Phase => phase;

		/// <summary>Get estimate of memory by the writer</summary>
		/// <returns>an estimate of the total memory used by the writer.</returns>
		public virtual long EstimateBytesUsed() {
			return bytesUsed;
		}

		public override string ToString() {
			return "PackWriter.State[" + phase + ", memory=" + bytesUsed + "]";
		}

		internal readonly PackWriter outer_;
	}

	/// <summary>Configuration related to the packfile URI feature.</summary>
	public class PackfileUriConfig {
		internal readonly PacketLineOut pckOut;

		internal readonly Collection<string> protocolsSupported;

		internal readonly ICachedPackUriProvider cachedPackUriProvider;

		/// <param name="pckOut">
		/// where to write "packfile-uri" lines to (should
		///     output to the same stream as the one passed to
		///     PackWriter#writePack)
		/// </param>
		/// <param name="protocolsSupported">list of protocols supported (e.g. "https")</param>
		/// <param name="cachedPackUriProvider">
		/// provider of URIs corresponding
		///     to cached packs
		/// </param>
		public PackfileUriConfig(PacketLineOut pckOut, Collection<string> protocolsSupported, ICachedPackUriProvider cachedPackUriProvider) {
			this.pckOut = pckOut;
			this.protocolsSupported = protocolsSupported;
			this.cachedPackUriProvider = cachedPackUriProvider;
		}
	}

	private void Init_() {
		{
			objectsLists[Constants.ObjCommit] = new global::NGit.Util.BlockList<ObjectToPack>();
			objectsLists[Constants.ObjTree] = new global::NGit.Util.BlockList<ObjectToPack>();
			objectsLists[Constants.ObjBlob] = new global::NGit.Util.BlockList<ObjectToPack>();
			objectsLists[Constants.ObjTag] = new global::NGit.Util.BlockList<ObjectToPack>();
		}
	}
}
