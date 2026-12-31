/*
 * Copyright (C) 2008-2011, Google Inc.
 * Copyright (C) 2007-2008, Robin Rosenberg <robin.rosenberg@dewire.com>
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
using BatchingProgressMonitor = NGit.BatchingProgressMonitor;
using BinaryDelta = NGit.Internal.Storage.Pack.BinaryDelta;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using IBlobObjectChecker = NGit.IBlobObjectChecker;
using IO = NGit.Util.IO;
using IProgressMonitor = NGit.IProgressMonitor;
using InflaterCache = NGit.InflaterCache;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using MutableObjectId = NGit.MutableObjectId;
using NB = NGit.Util.NB;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectChecker = NGit.ObjectChecker;
using ObjectDatabase = NGit.ObjectDatabase;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using ObjectStream = NGit.ObjectStream;
using SHA1 = NGit.Util.Sha1.SHA1;
using TooLargeObjectInPackException = NGit.Errors.TooLargeObjectInPackException;

/// <summary>
/// Parses a pack stream and imports it for an
/// <see cref="ObjectInserter"/>.
/// </summary>
/// <remarks>
/// <para>
/// Applications can acquire an instance of a parser from ObjectInserter's
/// <see cref="ObjectInserter.NewPackParser"/>
/// method.
/// </para><para>
/// Implementations of <see cref="ObjectInserter"/> should
/// subclass this type and provide their own logic for the various <c>on*()</c>
/// event methods declared to be abstract.</para>
/// </remarks>
public abstract class PackParser {
	/// <summary>Size of the internal stream buffer.</summary>
	[Sharpen.JavaName("BUFFER_SIZE")] private const int BufferSize = 8192;

	/// <summary>Location data is being obtained from.</summary>
	public class Source : Sharpen.Enum {
		/// <summary>Data is read from the incoming stream.</summary>
		[Sharpen.JavaName("INPUT")] public static readonly Source Input = (Source)new Source().Init("INPUT", 0);

		/// <summary>Data is read back from the database's buffers.</summary>
		[Sharpen.JavaName("DATABASE")] public static readonly Source Database = (Source)new Source().Init("DATABASE", 1);

		private static readonly Source[] values_ = { Input, Database };

		public static Source[] Values() {
			return (Source[])values_.Clone();
		}

		public static Source ValueOf(string name) {
			return (Source)Sharpen.Enum.ValueOf(typeof(Source), name);
		}
	}

	/// <summary>Object database used for loading existing objects.</summary>
	private readonly ObjectDatabase objectDatabase;

	private PackParser.InflaterStream inflater;

	private byte[] tempBuffer;

	private byte[] hdrBuf;

	private readonly SHA1 objectHasher = SHA1.NewInstance();

	private readonly MutableObjectId tempObjectId;

	private InputStream @in;

	internal byte[] buf;

	/// <summary>Position in the input stream of <c>buf[0]</c>.</summary>
	private long bBase;

	private int bOffset;

	internal int bAvail;

	private ObjectChecker objCheck;

	private bool allowThin;

	private bool checkObjectCollisions;

	private bool needBaseObjectIds;

	private bool checkEofAfterPackFooter;

	private bool expectDataAfterPackFooter;

	private long expectedObjectCount;

	private PackedObjectInfo[] entries;

	/// <summary>Every object contained within the incoming pack.</summary>
	/// <remarks>
	/// This is a subset of <c>entries</c>, as thin packs can add additional
	/// objects to <c>entries</c> by copying already existing objects from the
	/// repository onto the end of the thin pack to make it self-contained.
	/// </remarks>
	private global::NGit.ObjectIdSubclassMap<ObjectId> newObjectIds;

	private int deltaCount;

	private int entryCount;

	private global::NGit.ObjectIdOwnerMap<PackParser.DeltaChain> baseById;

	/// <summary>Objects referenced by their name from deltas, that aren't in this pack.</summary>
	/// <remarks>
	/// This is the set of objects that were copied onto the end of this pack to
	/// make it complete. These objects were not transmitted by the remote peer,
	/// but instead were assumed to already exist in the local repository.
	/// </remarks>
	private global::NGit.ObjectIdSubclassMap<ObjectId> baseObjectIds;

	private global::NGit.Util.LongMap<PackParser.UnresolvedDelta> baseByPos;

	/// <summary>Objects need to be double-checked for collision after indexing.</summary>
	private global::NGit.Util.BlockList<PackedObjectInfo> collisionCheckObjs;

	private MessageDigest packDigest;

	private ObjectReader readCurs;

	/// <summary>Message to protect the pack data from garbage collection.</summary>
	private string lockMessage;

	/// <summary>Git object size limit</summary>
	private long maxObjectSizeLimit;

	private readonly global::NGit.Transport.ReceivedPackStatistics.Builder stats = new global::NGit.Transport.ReceivedPackStatistics.Builder();

	/// <summary>Initialize a pack parser.</summary>
	/// <param name="odb">database the parser will write its objects into.</param>
	/// <param name="src">the stream the parser will read.</param>
	protected internal PackParser(ObjectDatabase odb, InputStream src) {
		objectDatabase = odb.NewCachedDatabase();
		@in = src;
		inflater = new PackParser.InflaterStream(this);
		readCurs = objectDatabase.NewReader();
		buf = new byte[BufferSize];
		tempBuffer = new byte[BufferSize];
		hdrBuf = new byte[64];
		tempObjectId = new MutableObjectId();
		packDigest = Constants.NewMessageDigest();
		checkObjectCollisions = true;
	}

	/// <summary>Whether a thin pack (missing base objects) is permitted.</summary>
	/// <value><c>true</c> if a thin pack (missing base objects) is permitted.</value>
	public virtual bool AllowThin {
		get {
			return allowThin;
		}
		set {
			allowThin = value;
		}
	}

	/// <summary>Whether received objects are verified to prevent collisions.</summary>
	/// <value>if true received objects are verified to prevent collisions.</value>
	protected internal virtual bool CheckObjectCollisions {
		get {
			return checkObjectCollisions;
		}
		set {
			checkObjectCollisions = value;
		}
	}

	/// <summary>Configure this index pack instance to keep track of new objects.</summary>
	/// <param name="b"><c>true</c> to enable keeping track of new objects.</param>
	/// <remarks>
	/// By default an index pack doesn't save the new objects that were created
	/// when it was instantiated. Setting this flag to <c>true</c> allows the
	/// caller to use <see cref="PackParser.NewObjectIds"/> to retrieve that list.
	/// </remarks>
	public virtual void SetNeedNewObjectIds(bool b) {
		if (b) {
			newObjectIds = new global::NGit.ObjectIdSubclassMap<ObjectId>();
		}
		else {
			newObjectIds = null;
		}
	}

	/// <summary>Whether the parser is configured to keep track of new objects.</summary>
	/// <returns><c>true</c> if new objects are tracked, <c>false</c> otherwise.</returns>
	public virtual bool NeedNewObjectIds() {
		return newObjectIds != null;
	}

	/// <summary>
	/// Configure this index pack instance to keep track of the objects assumed
	/// for delta bases.
	/// </summary>
	/// <param name="b"><c>true</c> to enable keeping track of delta bases.</param>
	/// <remarks>
	/// By default an index pack doesn't save the objects that were used as delta
	/// bases. Setting this flag to <c>true</c> will allow the caller to use
	/// <see cref="PackParser.BaseObjectIds"/> to retrieve that list.
	/// </remarks>
	public virtual void SetNeedBaseObjectIds(bool b) {
		this.needBaseObjectIds = b;
	}

	/// <summary>Whether the EOF should be read from the input after the footer.</summary>
	/// <value>true if the EOF should be read from the input after the footer.</value>
	public virtual bool CheckEofAfterPackFooter {
		get {
			return checkEofAfterPackFooter;
		}
		set {
			checkEofAfterPackFooter = value;
		}
	}

	/// <summary>Whether there is data expected after the pack footer.</summary>
	/// <value>true if there is data expected after the pack footer.</value>
	public virtual bool ExpectDataAfterPackFooter {
		get {
			return expectDataAfterPackFooter;
		}
		set {
			expectDataAfterPackFooter = value;
		}
	}

	/// <summary>Get the new objects that were sent by the user</summary>
	/// <value>the new objects that were sent by the user</value>
	public virtual global::NGit.ObjectIdSubclassMap<ObjectId> NewObjectIds {
		get {
			if (newObjectIds != null) {
				return newObjectIds;
			}
			return new global::NGit.ObjectIdSubclassMap<ObjectId>();
		}
	}

	/// <summary>Get set of objects the incoming pack assumed for delta purposes</summary>
	/// <value>set of objects the incoming pack assumed for delta purposes</value>
	public virtual global::NGit.ObjectIdSubclassMap<ObjectId> BaseObjectIds {
		get {
			if (baseObjectIds != null) {
				return baseObjectIds;
			}
			return new global::NGit.ObjectIdSubclassMap<ObjectId>();
		}
	}

	/// <summary>Configure the checker used to validate received objects.</summary>
	/// <param name="oc">the checker instance; null to disable object checking.</param>
	/// <remarks>
	/// Usually object checking isn't necessary, as Git implementations only
	/// create valid objects in pack files. However, additional checking may be
	/// useful if processing data from an untrusted source.
	/// </remarks>
	public virtual void SetObjectChecker(ObjectChecker oc) {
		objCheck = oc;
	}

	/// <summary>Configure the checker used to validate received objects.</summary>
	/// <param name="on">true to enable the default checker; false to disable it.</param>
	/// <remarks>
	/// <para>
	/// Usually object checking isn't necessary, as Git implementations only
	/// create valid objects in pack files. However, additional checking may be
	/// useful if processing data from an untrusted source.
	/// </para><para>
	/// This is shorthand for:
	///
	/// <code>
	/// setObjectChecker(on ? new ObjectChecker() : null);
	/// </code></para>
	/// </remarks>
	public virtual void SetObjectChecking(bool on) {
		SetObjectChecker(on ? new ObjectChecker() : null);
	}

	/// <summary>Get the message to record with the pack lock.</summary>
	/// <value>the message to record with the pack lock.</value>
	public virtual string LockMessage {
		get {
			return lockMessage;
		}
		set {
			lockMessage = value;
		}
	}

	/// <summary>Set the maximum allowed Git object size.</summary>
	/// <param name="limit">the Git object size limit. If zero then there is not limit.</param>
	/// <remarks>
	/// If an object is larger than the given size the pack-parsing will throw an
	/// exception aborting the parsing.
	/// </remarks>
	public virtual void SetMaxObjectSizeLimit(long limit) {
		maxObjectSizeLimit = limit;
	}

	/// <summary>Get the number of objects in the stream.</summary>
	/// <value>number of objects parsed out of the stream.</value>
	/// <remarks>
	/// The object count is only available after <see cref="PackParser.Parse"/>
	/// has returned. The count may have been increased if the stream was a thin
	/// pack, and missing bases objects were appending onto it by the subclass.
	/// </remarks>
	public virtual int ObjectCount => entryCount;

	/// <summary>Get the information about the requested object.</summary>
	/// <param name="nth">
	/// index of the object in the stream. Must be between 0 and
	///            <see cref="PackParser.ObjectCount"/>-1.
	/// </param>
	/// <returns>the object information.</returns>
	/// <remarks>
	/// The object information is only available after
	/// <see cref="PackParser.Parse"/> has returned.
	/// </remarks>
	public virtual PackedObjectInfo GetObject(int nth) {
		return entries[nth];
	}

	/// <summary>Get all of the objects, sorted by their name.</summary>
	/// <param name="cmp">comparison function, if null objects are stored by ObjectId.</param>
	/// <returns>sorted list of objects in this pack stream.</returns>
	/// <remarks>
	/// <para>
	/// The object information is only available after
	/// <see cref="PackParser.Parse"/> has returned.
	/// </para><para>
	/// To maintain lower memory usage and good runtime performance, this method
	/// sorts the objects in-place and therefore impacts the ordering presented
	/// by <see cref="PackParser.GetObject"/>.</para>
	/// </remarks>
	public virtual List<PackedObjectInfo> GetSortedObjectList(Comparator<PackedObjectInfo> cmp) {
		Arrays.Sort<PackedObjectInfo>(entries, 0, entryCount, cmp);
		List<PackedObjectInfo> list = Arrays.AsList<PackedObjectInfo>(entries);
		if (entryCount < entries.Length) {
			list = list.SubList(0, entryCount);
		}
		return list;
	}

	/// <summary>Get the size of the newly created pack.</summary>
	/// <value>
	/// the pack size (including the index size) or -1 if the size cannot
	///         be determined
	/// </value>
	/// <remarks>
	/// This will also include the pack index size if an index was created. This
	/// method should only be called after pack parsing is finished.
	/// </remarks>
	public virtual long PackSize => -1;

	/// <summary>Returns the statistics of the parsed pack.</summary>
	/// <value><see cref="global::NGit.Transport.ReceivedPackStatistics"/></value>
	/// <remarks>This should only be called after pack parsing is finished.</remarks>
	public virtual global::NGit.Transport.ReceivedPackStatistics ReceivedPackStatistics => stats.Build();

	/// <summary>Parse the pack stream.</summary>
	/// <param name="progress">
	/// callback to provide progress feedback during parsing. If null,
	///            <see cref="NullProgressMonitor"/> will be used.
	/// </param>
	/// <returns>
	/// the pack lock, if one was requested by setting
	///         <see cref="PackParser.LockMessage"/>.
	/// </returns>
	/// <exception cref="System.IO.IOException">the stream is malformed, or contains corrupt objects.</exception>
	public IPackLock Parse(IProgressMonitor progress) {
		return Parse(progress, progress);
	}

	/// <summary>Parse the pack stream.</summary>
	/// <param name="receiving">
	/// receives progress feedback during the initial receiving
	///            objects phase. If null,
	///            <see cref="NullProgressMonitor"/> will be used.
	/// </param>
	/// <param name="resolving">receives progress feedback during the resolving objects phase.</param>
	/// <returns>
	/// the pack lock, if one was requested by setting
	///         <see cref="PackParser.LockMessage"/>.
	/// </returns>
	/// <exception cref="System.IO.IOException">the stream is malformed, or contains corrupt objects.</exception>
	public virtual IPackLock Parse(IProgressMonitor receiving, IProgressMonitor resolving) {
		if (receiving == null) {
			receiving = NullProgressMonitor.Instance;
		}
		if (resolving == null) {
			resolving = NullProgressMonitor.Instance;
		}
		if (receiving == resolving) {
			receiving.Start(2);
		}
		try {
			ReadPackHeader();
			entries = new PackedObjectInfo[(int)expectedObjectCount];
			baseById = new global::NGit.ObjectIdOwnerMap<PackParser.DeltaChain>();
			baseByPos = new global::NGit.Util.LongMap<PackParser.UnresolvedDelta>();
			collisionCheckObjs = new global::NGit.Util.BlockList<PackedObjectInfo>();
			receiving.BeginTask(JGitText.Get().receivingObjects, (int)expectedObjectCount);
			try {
				for (long done = 0; done < expectedObjectCount; done++) {
					IndexOneObject();
					receiving.Update(1);
					if (receiving.IsCancelled) {
						throw new System.IO.IOException(JGitText.Get().downloadCancelled);
					}
				}
				ReadPackFooter();
				EndInput();
			}
			finally {
				receiving.EndTask();
			}
			if (!collisionCheckObjs.IsEmpty()) {
				CheckObjectCollision();
			}
			if (deltaCount > 0) {
				ProcessDeltas(resolving);
			}
			packDigest = null;
			baseById = null;
			baseByPos = null;
		}
		finally {
			try {
				if (readCurs != null) {
					readCurs.Close();
				}
			}
			finally {
				readCurs = null;
			}
			try {
				inflater.Release();
			}
			finally {
				inflater = null;
			}
		}
		return null;
		// By default there is no locking.
	}

	private void ProcessDeltas(IProgressMonitor resolving) {
		if (resolving is BatchingProgressMonitor) {
			((BatchingProgressMonitor)resolving).SetDelayStart(1000, TimeUnit.MILLISECONDS);
		}
		resolving.BeginTask(JGitText.Get().resolvingDeltas, deltaCount);
		ResolveDeltas(resolving);
		if (entryCount < expectedObjectCount) {
			if (!AllowThin) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().packHasUnresolvedDeltas, Long.ValueOf(expectedObjectCount - entryCount)));
			}
			ResolveDeltasWithExternalBases(resolving);
			if (entryCount < expectedObjectCount) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().packHasUnresolvedDeltas, Long.ValueOf(expectedObjectCount - entryCount)));
			}
		}
		resolving.EndTask();
	}

	private void ResolveDeltas(IProgressMonitor progress) {
		int last = entryCount;
		for (int i = 0; i < last; i++) {
			ResolveDeltas(entries[i], progress);
			if (progress.IsCancelled) {
				throw new System.IO.IOException(JGitText.Get().downloadCancelledDuringIndexing);
			}
		}
	}

	private void ResolveDeltas(PackedObjectInfo oe, IProgressMonitor progress) {
		PackParser.UnresolvedDelta children = FirstChildOf(oe);
		if (children == null) {
			return;
		}
		PackParser.DeltaVisit visit = new PackParser.DeltaVisit();
		visit.nextChild = children;
		PackParser.ObjectTypeAndSize info = OpenDatabase(oe, new PackParser.ObjectTypeAndSize());
		switch (info.type) {
		case Constants.ObjCommit:
		case Constants.ObjTree:
		case Constants.ObjBlob:
		case Constants.ObjTag:
			visit.data = InflateAndReturn(PackParser.Source.Database, info.size);
			visit.id = oe;
			break;
		default:
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unknownObjectType, Integer.ValueOf(info.type)));
		}
		if (!CheckCRC(oe.CRC)) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().corruptionDetectedReReadingAt, Long.ValueOf(oe.Offset)));
		}
		ResolveDeltas(visit.Next(), info.type, info, progress);
	}

	private void ResolveDeltas(PackParser.DeltaVisit visit, int type, PackParser.ObjectTypeAndSize info, IProgressMonitor progress) {
		stats.AddDeltaObject(type);
		do {
			progress.Update(1);
			info = OpenDatabase(visit.delta, info);
			switch (info.type) {
			case Constants.ObjOfsDelta:
			case Constants.ObjRefDelta:
				break;
			default:
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unknownObjectType, Integer.ValueOf(info.type)));
			}
			byte[] delta = InflateAndReturn(PackParser.Source.Database, info.size);
			long finalSz = BinaryDelta.GetResultSize(delta);
			CheckIfTooLarge(type, finalSz);
			visit.data = BinaryDelta.Apply(visit.parent.data, delta);
			delta = null;
			if (!CheckCRC(visit.delta.crc)) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().corruptionDetectedReReadingAt, Long.ValueOf(visit.delta.position)));
			}
			SHA1 objectDigest = objectHasher.Reset();
			objectDigest.Update(Constants.EncodedTypeString(type));
			objectDigest.Update(unchecked((byte)(' ')));
			objectDigest.Update(Constants.EncodeASCII(visit.data.Length));
			objectDigest.Update(unchecked((byte)(0)));
			objectDigest.Update(visit.data);
			objectDigest.Digest(tempObjectId);
			VerifySafeObject(tempObjectId, type, visit.data);
			if (CheckObjectCollisions && readCurs.Has(tempObjectId)) {
				CheckObjectCollision(tempObjectId, type, visit.data, visit.delta.sizeBeforeInflating);
			}
			PackedObjectInfo oe;
			oe = NewInfo(tempObjectId, visit.delta, visit.parent.id);
			oe.FullSize = finalSz;
			oe.Offset = visit.delta.position;
			oe.SetType(type);
			OnInflatedObjectData(oe, type, visit.data);
			AddObjectAndTrack(oe);
			visit.id = oe;
			visit.nextChild = FirstChildOf(oe);
			visit = visit.Next();
		} while (visit != null);
	}

	private void CheckIfTooLarge(int typeCode, long size) {
		if (0 < maxObjectSizeLimit && maxObjectSizeLimit < size) {
			switch (typeCode) {
			case Constants.ObjCommit:
			case Constants.ObjTree:
			case Constants.ObjBlob:
			case Constants.ObjTag:
				throw new TooLargeObjectInPackException(size, maxObjectSizeLimit);
			case Constants.ObjOfsDelta:
			case Constants.ObjRefDelta:
				throw new TooLargeObjectInPackException(size, maxObjectSizeLimit);
			default:
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unknownObjectType, Integer.ValueOf(typeCode)));
			}
		}
		if (size > Integer.MAX_VALUE - 8) {
			throw new TooLargeObjectInPackException(size, Integer.MAX_VALUE - 8);
		}
	}

	/// <summary>Read the header of the current object.</summary>
	/// <param name="info">the info object to populate.</param>
	/// <returns><c>info</c>, after populating.</returns>
	/// <exception cref="System.IO.IOException">the size cannot be read.</exception>
	/// <remarks>
	/// <para>
	/// After the header has been parsed, this method automatically invokes
	/// <see cref="PackParser.OnObjectHeader"/> to allow the
	/// implementation to update its internal checksums for the bytes read.
	/// </para><para>
	/// When this method returns the database will be positioned on the first
	/// byte of the deflated data stream.</para>
	/// </remarks>
	protected internal virtual PackParser.ObjectTypeAndSize ReadObjectHeader(PackParser.ObjectTypeAndSize info) {
		int hdrPtr = 0;
		int c = ReadFrom(PackParser.Source.Database);
		hdrBuf[hdrPtr++] = (byte)c;
		info.type = (c >> 4) & 7;
		long sz = c & 15;
		int shift = 4;
		while ((c & 0x80) != 0) {
			c = ReadFrom(PackParser.Source.Database);
			hdrBuf[hdrPtr++] = (byte)c;
			sz += ((long)(c & 0x7f)) << shift;
			shift += 7;
		}
		info.size = sz;
		switch (info.type) {
		case Constants.ObjCommit:
		case Constants.ObjTree:
		case Constants.ObjBlob:
		case Constants.ObjTag:
			OnObjectHeader(PackParser.Source.Database, hdrBuf, 0, hdrPtr);
			break;
		case Constants.ObjOfsDelta:
			c = ReadFrom(PackParser.Source.Database);
			hdrBuf[hdrPtr++] = (byte)c;
			while ((c & 128) != 0) {
				c = ReadFrom(PackParser.Source.Database);
				hdrBuf[hdrPtr++] = (byte)c;
			}
			OnObjectHeader(PackParser.Source.Database, hdrBuf, 0, hdrPtr);
			break;
		case Constants.ObjRefDelta:
			JavaSystem.Arraycopy(buf, Fill(PackParser.Source.Database, 20), hdrBuf, hdrPtr, 20);
			hdrPtr += 20;
			Use(20);
			OnObjectHeader(PackParser.Source.Database, hdrBuf, 0, hdrPtr);
			break;
		default:
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unknownObjectType, Integer.ValueOf(info.type)));
		}
		return info;
	}

	private PackParser.UnresolvedDelta RemoveBaseById(AnyObjectId id) {
		PackParser.DeltaChain d = baseById.Get(id);
		return d != null ? d.Remove() : null;
	}

	private static PackParser.UnresolvedDelta Reverse(PackParser.UnresolvedDelta c) {
		PackParser.UnresolvedDelta tail = null;
		while (c != null) {
			PackParser.UnresolvedDelta n = c.next;
			c.next = tail;
			tail = c;
			c = n;
		}
		return tail;
	}

	private PackParser.UnresolvedDelta FirstChildOf(PackedObjectInfo oe) {
		PackParser.UnresolvedDelta a = Reverse(RemoveBaseById(oe));
		PackParser.UnresolvedDelta b = Reverse(baseByPos.Remove(oe.Offset));
		if (a == null) {
			return b;
		}
		if (b == null) {
			return a;
		}
		PackParser.UnresolvedDelta first = null;
		PackParser.UnresolvedDelta last = null;
		while (a != null || b != null) {
			PackParser.UnresolvedDelta curr;
			if (b == null || (a != null && a.position < b.position)) {
				curr = a;
				a = a.next;
			}
			else {
				curr = b;
				b = b.next;
			}
			if (last != null) {
				last.next = curr;
			}
			else {
				first = curr;
			}
			last = curr;
			curr.next = null;
		}
		return first;
	}

	private void ResolveDeltasWithExternalBases(IProgressMonitor progress) {
		GrowEntries(baseById.Size());
		if (needBaseObjectIds) {
			baseObjectIds = new global::NGit.ObjectIdSubclassMap<ObjectId>();
		}
		List<PackParser.DeltaChain> missing = new ArrayList<PackParser.DeltaChain>(64);
		foreach (PackParser.DeltaChain baseId in baseById) {
			if (baseId.head == null) {
				continue;
			}
			if (needBaseObjectIds) {
				baseObjectIds.Add<PackParser.DeltaChain>(baseId);
			}
			ObjectLoader ldr;
			try {
				ldr = readCurs.Open(baseId);
			}
			catch (MissingObjectException notFound) {
				missing.Add(baseId);
				continue;
			}
			PackParser.DeltaVisit visit = new PackParser.DeltaVisit();
			visit.data = ldr.GetCachedBytes(Integer.MAX_VALUE);
			visit.id = baseId;
			int typeCode = ldr.Type;
			PackedObjectInfo oe = NewInfo(baseId, null, null);
			oe.SetType(typeCode);
			oe.FullSize = ldr.Size;
			if (OnAppendBase(typeCode, visit.data, oe)) {
				entries[entryCount++] = oe;
			}
			visit.nextChild = FirstChildOf(oe);
			ResolveDeltas(visit.Next(), typeCode, new PackParser.ObjectTypeAndSize(), progress);
			if (progress.IsCancelled) {
				throw new System.IO.IOException(JGitText.Get().downloadCancelledDuringIndexing);
			}
		}
		foreach (PackParser.DeltaChain @base in missing) {
			if (@base.head != null) {
				throw new MissingObjectException(@base, "delta base");
			}
			//$NON-NLS-1$
		}
		OnEndThinPack();
	}

	private void GrowEntries(int extraObjects) {
		PackedObjectInfo[] ne;
		ne = new PackedObjectInfo[(int)expectedObjectCount + extraObjects];
		JavaSystem.Arraycopy(entries, 0, ne, 0, entryCount);
		entries = ne;
	}

	private void ReadPackHeader() {
		if (expectDataAfterPackFooter) {
			if (!@in.MarkSupported()) {
				throw new System.IO.IOException(JGitText.Get().inputStreamMustSupportMark);
			}
			@in.Mark(buf.Length);
		}
		int hdrln = Constants.PackSignature.Length + 4 + 4;
		int p = Fill(PackParser.Source.Input, hdrln);
		for (int k = 0; k < Constants.PackSignature.Length; k++) {
			if (buf[p + k] != Constants.PackSignature[k]) {
				throw new System.IO.IOException(JGitText.Get().notAPACKFile);
			}
		}
		long vers = NB.DecodeUInt32(buf, p + 4);
		if (vers != 2 && vers != 3) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unsupportedPackVersion, Long.ValueOf(vers)));
		}
		long objectCount = NB.DecodeUInt32(buf, p + 8);
		Use(hdrln);
		SetExpectedObjectCount(objectCount);
		OnPackHeader(objectCount);
	}

	private void ReadPackFooter() {
		Sync();
		byte[] actHash = packDigest.Digest();
		int c = Fill(PackParser.Source.Input, 20);
		byte[] srcHash = new byte[20];
		JavaSystem.Arraycopy(buf, c, srcHash, 0, 20);
		Use(20);
		if (bAvail != 0 && !expectDataAfterPackFooter) {
			throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().expectedEOFReceived, "\\x" + Integer.ToHexString(buf[bOffset] & 0xff)));
		}
		//$NON-NLS-1$
		if (CheckEofAfterPackFooter) {
			int eof = @in.Read();
			if (0 <= eof) {
				throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().expectedEOFReceived, "\\x" + Integer.ToHexString(eof)));
			}
			//$NON-NLS-1$
		}
		else if (bAvail > 0 && expectDataAfterPackFooter) {
			@in.Reset();
			IO.SkipFully(@in, bOffset);
		}
		if (!Arrays.Equals(actHash, srcHash)) {
			throw new CorruptObjectException(JGitText.Get().corruptObjectPackfileChecksumIncorrect);
		}
		OnPackFooter(srcHash);
	}

	// Cleanup all resources associated with our input parsing.
	private void EndInput() {
		stats.SetNumBytesRead(StreamPosition());
		@in = null;
	}

	// Read one entire object or delta from the input.
	private void IndexOneObject() {
		long streamPosition = StreamPosition();
		int hdrPtr = 0;
		int c = ReadFrom(PackParser.Source.Input);
		hdrBuf[hdrPtr++] = (byte)c;
		int typeCode = (c >> 4) & 7;
		long sz = c & 15;
		int shift = 4;
		while ((c & 0x80) != 0) {
			c = ReadFrom(PackParser.Source.Input);
			hdrBuf[hdrPtr++] = (byte)c;
			sz += ((long)(c & 0x7f)) << shift;
			shift += 7;
		}
		CheckIfTooLarge(typeCode, sz);
		switch (typeCode) {
		case Constants.ObjCommit:
		case Constants.ObjTree:
		case Constants.ObjBlob:
		case Constants.ObjTag:
			stats.AddWholeObject(typeCode);
			OnBeginWholeObject(streamPosition, typeCode, sz);
			OnObjectHeader(PackParser.Source.Input, hdrBuf, 0, hdrPtr);
			Whole(streamPosition, typeCode, sz);
			break;
		case Constants.ObjOfsDelta:
			{
				stats.AddOffsetDelta();
				c = ReadFrom(PackParser.Source.Input);
				hdrBuf[hdrPtr++] = (byte)c;
				long ofs = c & 127;
				while ((c & 128) != 0) {
					ofs += 1;
					c = ReadFrom(PackParser.Source.Input);
					hdrBuf[hdrPtr++] = (byte)c;
					ofs <<= 7;
					ofs += (c & 127);
				}
				long @base = streamPosition - ofs;
				OnBeginOfsDelta(streamPosition, @base, sz);
				OnObjectHeader(PackParser.Source.Input, hdrBuf, 0, hdrPtr);
				InflateAndSkip(PackParser.Source.Input, sz);
				PackParser.UnresolvedDelta n = OnEndDelta();
				n.position = streamPosition;
				n.next = baseByPos.Put(@base, n);
				n.sizeBeforeInflating = StreamPosition() - streamPosition;
				deltaCount++;
				break;
			}
		case Constants.ObjRefDelta:
			{
				stats.AddRefDelta();
				c = Fill(PackParser.Source.Input, 20);
				ObjectId @base = ObjectId.FromRaw(buf, c);
				JavaSystem.Arraycopy(buf, c, hdrBuf, hdrPtr, 20);
				hdrPtr += 20;
				Use(20);
				PackParser.DeltaChain r = baseById.Get(@base);
				if (r == null) {
					r = new PackParser.DeltaChain(@base);
					baseById.Add<PackParser.DeltaChain>(r);
				}
				OnBeginRefDelta(streamPosition, @base, sz);
				OnObjectHeader(PackParser.Source.Input, hdrBuf, 0, hdrPtr);
				InflateAndSkip(PackParser.Source.Input, sz);
				PackParser.UnresolvedDelta n = OnEndDelta();
				n.position = streamPosition;
				n.sizeBeforeInflating = StreamPosition() - streamPosition;
				r.Add(n);
				deltaCount++;
				break;
			}
		default:
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unknownObjectType, Integer.ValueOf(typeCode)));
		}
	}

	private void Whole(long pos, int type, long sz) {
		SHA1 objectDigest = objectHasher.Reset();
		objectDigest.Update(Constants.EncodedTypeString(type));
		objectDigest.Update(unchecked((byte)(' ')));
		objectDigest.Update(Constants.EncodeASCII(sz));
		objectDigest.Update(unchecked((byte)(0)));
		byte[] data;
		if (type == Constants.ObjBlob) {
			byte[] readBuffer = Buffer();
			IBlobObjectChecker checker = null;
			if (objCheck != null) {
				checker = objCheck.NewBlobObjectChecker(sz);
			}
			if (checker == null) {
				checker = IBlobObjectChecker.NullChecker;
			}
			long cnt = 0;
			using (InputStream inf = Inflate(PackParser.Source.Input, sz))
			{
				while (cnt < sz) {
					int r = inf.Read(readBuffer);
					if (r <= 0) {
						break;
					}
					objectDigest.Update(readBuffer, 0, r);
					checker.Update(readBuffer, 0, r);
					cnt += r;
				}
			}
			objectDigest.Digest(tempObjectId);
			checker.EndBlob(tempObjectId);
			data = null;
		}
		else {
			data = InflateAndReturn(PackParser.Source.Input, sz);
			objectDigest.Update(data);
			objectDigest.Digest(tempObjectId);
			VerifySafeObject(tempObjectId, type, data);
		}
		long sizeBeforeInflating = StreamPosition() - pos;
		PackedObjectInfo obj = NewInfo(tempObjectId, null, null);
		obj.Offset = pos;
		obj.SetType(type);
		obj.Size = sizeBeforeInflating;
		obj.FullSize = sz;
		OnEndWholeObject(obj);
		if (data != null) {
			OnInflatedObjectData(obj, type, data);
		}
		AddObjectAndTrack(obj);
		if (CheckObjectCollisions) {
			collisionCheckObjs.Add(obj);
		}
	}

	/// <summary>Verify the integrity of the object.</summary>
	/// <param name="id">identity of the object to be checked.</param>
	/// <param name="type">the type of the object.</param>
	/// <param name="data">raw content of the object.</param>
	/// <exception cref="CorruptObjectException">if a corrupt object was found</exception>
	protected internal virtual void VerifySafeObject(AnyObjectId id, int type, byte[] data) {
		if (objCheck != null) {
			try {
				objCheck.Check(id, type, data);
			}
			catch (CorruptObjectException e) {
				if (e.ErrorType != null) {
					throw e;
				}
				throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().invalidObject, Constants.TypeString(type), id.Name(), e.Message), e);
			}
		}
	}

	private void CheckObjectCollision() {
		foreach (PackedObjectInfo obj in collisionCheckObjs) {
			if (!readCurs.Has(obj)) {
				continue;
			}
			CheckObjectCollision(obj);
		}
	}

	private void CheckObjectCollision(PackedObjectInfo obj) {
		PackParser.ObjectTypeAndSize info = OpenDatabase(obj, new PackParser.ObjectTypeAndSize());
		byte[] readBuffer = Buffer();
		byte[] curBuffer = new byte[readBuffer.Length];
		long sz = info.size;
		try {
			using (ObjectStream cur = readCurs.Open(obj, info.type).OpenStream())
			{
				if (cur.Size != sz) {
					throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().collisionOn, obj.Name()));
				}
				using (InputStream pck = Inflate(PackParser.Source.Database, sz))
				{
					while (0 < sz) {
						int n = (int)JavaMath.Min(readBuffer.Length, sz);
						IO.ReadFully(cur, curBuffer, 0, n);
						IO.ReadFully(pck, readBuffer, 0, n);
						for (int i = 0; i < n; i++) {
							if (curBuffer[i] != readBuffer[i]) {
								throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().collisionOn, obj.Name()));
							}
						}
						sz -= n;
					}
				}
				stats.IncrementObjectsDuplicated();
				stats.IncrementNumBytesDuplicated(obj.Size);
			}
		}
		catch (MissingObjectException notLocal) {
			// This is OK, we don't have a copy of the object locally
			// but the API throws when we try to read it as usually it's
			// an error to read something that doesn't exist.
		}
	}

	private void CheckObjectCollision(AnyObjectId obj, int type, byte[] data, long sizeBeforeInflating) {
		try {
			ObjectLoader ldr = readCurs.Open(obj, type);
			byte[] existingData = ldr.GetCachedBytes(data.Length);
			if (!Arrays.Equals(data, existingData)) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().collisionOn, obj.Name()));
			}
			stats.IncrementObjectsDuplicated();
			stats.IncrementNumBytesDuplicated(sizeBeforeInflating);
		}
		catch (MissingObjectException notLocal) {
			// This is OK, we don't have a copy of the object locally
			// but the API throws when we try to read it as usually its
			// an error to read something that doesn't exist.
		}
	}

	/// <returns>current position of the input stream being parsed.</returns>
	private long StreamPosition() {
		return bBase + bOffset;
	}

	private PackParser.ObjectTypeAndSize OpenDatabase(PackedObjectInfo obj, PackParser.ObjectTypeAndSize info) {
		bOffset = 0;
		bAvail = 0;
		return SeekDatabase(obj, info);
	}

	private PackParser.ObjectTypeAndSize OpenDatabase(PackParser.UnresolvedDelta delta, PackParser.ObjectTypeAndSize info) {
		bOffset = 0;
		bAvail = 0;
		return SeekDatabase(delta, info);
	}

	// Consume exactly one byte from the buffer and return it.
	private int ReadFrom(PackParser.Source src) {
		if (bAvail == 0) {
			Fill(src, 1);
		}
		bAvail--;
		return buf[bOffset++] & 0xff;
	}

	// Consume cnt bytes from the buffer.
	internal virtual void Use(int cnt) {
		bOffset += cnt;
		bAvail -= cnt;
	}

	// Ensure at least need bytes are available in {@link #buf}.
	internal virtual int Fill(PackParser.Source src, int need) {
		while (bAvail < need) {
			int next = bOffset + bAvail;
			int free = buf.Length - next;
			if (free + bAvail < need) {
				switch (src.Ordinal()) {
				case 0 /* INPUT */:
					Sync();
					break;
				case 1 /* DATABASE */:
					if (bAvail > 0) {
						JavaSystem.Arraycopy(buf, bOffset, buf, 0, bAvail);
					}
					bOffset = 0;
					break;
				}
				next = bAvail;
				free = buf.Length - next;
			}
			switch (src.Ordinal()) {
			case 0 /* INPUT */:
				next = @in.Read(buf, next, free);
				break;
			case 1 /* DATABASE */:
				next = ReadDatabase(buf, next, free);
				break;
			}
			if (next <= 0) {
				throw new System.IO.EndOfStreamException(JGitText.Get().packfileIsTruncatedNoParam);
			}
			bAvail += next;
		}
		return bOffset;
	}

	// Store consumed bytes in {@link #buf} up to {@link #bOffset}.
	private void Sync() {
		packDigest.Update(buf, 0, bOffset);
		OnStoreStream(buf, 0, bOffset);
		if (expectDataAfterPackFooter) {
			if (bAvail > 0) {
				@in.Reset();
				IO.SkipFully(@in, bOffset);
				bAvail = 0;
			}
			@in.Mark(buf.Length);
		}
		else if (bAvail > 0) {
			JavaSystem.Arraycopy(buf, bOffset, buf, 0, bAvail);
		}
		bBase += bOffset;
		bOffset = 0;
	}

	/// <summary>Get a temporary byte array for use by the caller.</summary>
	/// <returns>a temporary byte array for use by the caller.</returns>
	protected internal virtual byte[] Buffer() {
		return tempBuffer;
	}

	/// <summary>Construct a PackedObjectInfo instance for this parser.</summary>
	/// <param name="id">identity of the object to be tracked.</param>
	/// <param name="delta">
	/// if the object was previously an unresolved delta, this is the
	///            delta object that was tracking it. Otherwise null.
	/// </param>
	/// <param name="deltaBase">
	/// if the object was previously an unresolved delta, this is the
	///            ObjectId of the base of the delta. The base may be outside of
	///            the pack stream if the stream was a thin-pack.
	/// </param>
	/// <returns>info object containing this object's data.</returns>
	protected internal virtual PackedObjectInfo NewInfo(AnyObjectId id, PackParser.UnresolvedDelta delta, ObjectId deltaBase) {
		PackedObjectInfo oe = new PackedObjectInfo(id);
		if (delta != null) {
			oe.CRC = delta.crc;
		}
		return oe;
	}

	/// <summary>Set the expected number of objects in the pack stream.</summary>
	/// <param name="expectedObjectCount">a long.</param>
	/// <remarks>
	/// <para>
	/// The object count in the pack header is not always correct for some Dfs
	/// pack files. e.g. INSERT pack always assume 1 object in the header since
	/// the actual object count is unknown when the pack is written.
	/// </para><para>
	/// If external implementation wants to overwrite the expectedObjectCount,
	/// they should call this method during <see cref="PackParser.OnPackHeader"/>.</para>
	/// </remarks>
	protected internal virtual void SetExpectedObjectCount(long expectedObjectCount) {
		this.expectedObjectCount = expectedObjectCount;
	}

	/// <summary>Store bytes received from the raw stream.</summary>
	/// <param name="raw">buffer to copy data out of.</param>
	/// <param name="pos">first offset within the buffer that is valid.</param>
	/// <param name="len">number of bytes in the buffer that are valid.</param>
	/// <exception cref="System.IO.IOException">the stream cannot be archived.</exception>
	/// <remarks>
	/// <para>
	/// This method is invoked during <see cref="PackParser.Parse"/> as data is
	/// consumed from the incoming stream. Implementors may use this event to
	/// archive the raw incoming stream to the destination repository in large
	/// chunks, without paying attention to object boundaries.
	/// </para><para>
	/// The only component of the pack not supplied to this method is the last 20
	/// bytes of the pack that comprise the trailing SHA-1 checksum. Those are
	/// passed to <see cref="PackParser.OnPackFooter"/>.</para>
	/// </remarks>
	protected internal abstract void OnStoreStream(byte[] raw, int pos, int len);

	/// <summary>Store (and/or checksum) an object header.</summary>
	/// <param name="src">where the data came from</param>
	/// <param name="raw">buffer to read data from.</param>
	/// <param name="pos">first offset within buffer that is valid.</param>
	/// <param name="len">number of bytes in buffer that are valid.</param>
	/// <exception cref="System.IO.IOException">the stream cannot be archived.</exception>
	/// <remarks>
	/// Invoked after any of the <c>onBegin()</c> events. The entire header is
	/// supplied in a single invocation, before any object data is supplied.
	/// </remarks>
	protected internal abstract void OnObjectHeader(PackParser.Source src, byte[] raw, int pos, int len);

	/// <summary>Store (and/or checksum) a portion of an object's data.</summary>
	/// <param name="src">where the data came from</param>
	/// <param name="raw">buffer to read data from.</param>
	/// <param name="pos">first offset within buffer that is valid.</param>
	/// <param name="len">number of bytes in buffer that are valid.</param>
	/// <exception cref="System.IO.IOException">the stream cannot be archived.</exception>
	/// <remarks>
	/// <para>
	/// This method may be invoked multiple times per object, depending on the
	/// size of the object, the size of the parser's internal read buffer, and
	/// the alignment of the object relative to the read buffer.
	/// </para><para>
	/// Invoked after <see cref="PackParser.OnObjectHeader"/>.</para>
	/// </remarks>
	protected internal abstract void OnObjectData(PackParser.Source src, byte[] raw, int pos, int len);

	/// <summary>Invoked for commits, trees, tags, and small blobs.</summary>
	/// <param name="obj">the object info, populated.</param>
	/// <param name="typeCode">the type of the object.</param>
	/// <param name="data">inflated data for the object.</param>
	/// <exception cref="System.IO.IOException">the object cannot be archived.</exception>
	protected internal abstract void OnInflatedObjectData(PackedObjectInfo obj, int typeCode, byte[] data);

	/// <summary>Provide the implementation with the original stream's pack header.</summary>
	/// <param name="objCnt">number of objects expected in the stream.</param>
	/// <exception cref="System.IO.IOException">the implementation refuses to work with this many objects.</exception>
	protected internal abstract void OnPackHeader(long objCnt);

	/// <summary>Provide the implementation with the original stream's pack footer.</summary>
	/// <param name="hash">
	/// the trailing 20 bytes of the pack, this is a SHA-1 checksum of
	///            all of the pack data.
	/// </param>
	/// <exception cref="System.IO.IOException">the stream cannot be archived.</exception>
	protected internal abstract void OnPackFooter(byte[] hash);

	/// <summary>Provide the implementation with a base that was outside of the pack.</summary>
	/// <param name="typeCode">type of the base object.</param>
	/// <param name="data">complete content of the base object.</param>
	/// <param name="info">
	/// packed object information for this base. Implementors must
	///            populate the CRC and offset members if returning true.
	/// </param>
	/// <returns>
	/// true if the <c>info</c> should be included in the object list
	///         returned by <see cref="PackParser.GetSortedObjectList"/>, false if it
	///         should not be included.
	/// </returns>
	/// <exception cref="System.IO.IOException">the base could not be included into the pack.</exception>
	/// <remarks>
	/// This event only occurs on a thin pack for base objects that were outside
	/// of the pack and came from the local repository. Usually an implementation
	/// uses this event to compress the base and append it onto the end of the
	/// pack, so the pack stays self-contained.
	/// </remarks>
	protected internal abstract bool OnAppendBase(int typeCode, byte[] data, PackedObjectInfo info);

	/// <summary>Event indicating a thin pack has been completely processed.</summary>
	/// <exception cref="System.IO.IOException">the pack cannot be archived.</exception>
	/// <remarks>
	/// This event is invoked only if a thin pack has delta references to objects
	/// external from the pack. The event is called after all of those deltas
	/// have been resolved.
	/// </remarks>
	protected internal abstract void OnEndThinPack();

	/// <summary>Reposition the database to re-read a previously stored object.</summary>
	/// <param name="obj">
	/// the object position to begin reading from. This is from
	///            <see cref="PackParser.NewInfo"/>.
	/// </param>
	/// <param name="info">object to populate with type and size.</param>
	/// <returns>the <c>info</c> object.</returns>
	/// <exception cref="System.IO.IOException">the database cannot reposition to this location.</exception>
	/// <remarks>
	/// If the database is computing CRC-32 checksums for object data, it should
	/// reset its internal CRC instance during this method call.
	/// </remarks>
	protected internal abstract PackParser.ObjectTypeAndSize SeekDatabase(PackedObjectInfo obj, PackParser.ObjectTypeAndSize info);

	/// <summary>Reposition the database to re-read a previously stored object.</summary>
	/// <param name="delta">
	/// the object position to begin reading from. This is an instance
	///            previously returned by <see cref="PackParser.OnEndDelta"/>.
	/// </param>
	/// <param name="info">object to populate with type and size.</param>
	/// <returns>the <c>info</c> object.</returns>
	/// <exception cref="System.IO.IOException">the database cannot reposition to this location.</exception>
	/// <remarks>
	/// If the database is computing CRC-32 checksums for object data, it should
	/// reset its internal CRC instance during this method call.
	/// </remarks>
	protected internal abstract PackParser.ObjectTypeAndSize SeekDatabase(PackParser.UnresolvedDelta delta, PackParser.ObjectTypeAndSize info);

	/// <summary>Read from the database's current position into the buffer.</summary>
	/// <param name="dst">the buffer to copy read data into.</param>
	/// <param name="pos">position within <c>dst</c> to start copying data into.</param>
	/// <param name="cnt">
	/// ideal target number of bytes to read. Actual read length may
	///            be shorter.
	/// </param>
	/// <returns>number of bytes stored.</returns>
	/// <exception cref="System.IO.IOException">the database cannot be accessed.</exception>
	protected internal abstract int ReadDatabase(byte[] dst, int pos, int cnt);

	/// <summary>Check the current CRC matches the expected value.</summary>
	/// <param name="oldCRC">
	/// the prior CRC that was recorded during the first scan of the
	///            object from the pack stream.
	/// </param>
	/// <returns>true if the CRC matches; false if it does not.</returns>
	/// <remarks>
	/// <para>
	/// This method is invoked when an object is read back in from the database
	/// and its data is used during delta resolution. The CRC is validated after
	/// the object has been fully read, allowing the parser to verify there was
	/// no silent data corruption.
	/// </para><para>
	/// Implementations are free to ignore this check by always returning true if
	/// they are performing other data integrity validations at a lower level.</para>
	/// </remarks>
	protected internal abstract bool CheckCRC(int oldCRC);

	/// <summary>Event notifying the start of an object stored whole (not as a delta).</summary>
	/// <param name="streamPosition">position of this object in the incoming stream.</param>
	/// <param name="type">
	/// type of the object; one of
	///            <see cref="Constants.ObjCommit"/>,
	///            <see cref="Constants.ObjTree"/>,
	///            <see cref="Constants.ObjBlob"/>, or
	///            <see cref="Constants.ObjTag"/>.
	/// </param>
	/// <param name="inflatedSize">
	/// size of the object when fully inflated. The size stored within
	///            the pack may be larger or smaller, and is not yet known.
	/// </param>
	/// <exception cref="System.IO.IOException">the object cannot be recorded.</exception>
	protected internal abstract void OnBeginWholeObject(long streamPosition, int type, long inflatedSize);

	/// <summary>Event notifying the current object.</summary>
	/// <param name="info">object information.</param>
	/// <exception cref="System.IO.IOException">the object cannot be recorded.</exception>
	protected internal abstract void OnEndWholeObject(PackedObjectInfo info);

	/// <summary>Event notifying start of a delta referencing its base by offset.</summary>
	/// <param name="deltaStreamPosition">position of this object in the incoming stream.</param>
	/// <param name="baseStreamPosition">
	/// position of the base object in the incoming stream. The base
	///            must be before the delta, therefore <c>baseStreamPosition
	///            &lt; deltaStreamPosition</c>. This is not the position
	///            returned by a prior end object event.
	/// </param>
	/// <param name="inflatedSize">
	/// size of the delta when fully inflated. The size stored within
	///            the pack may be larger or smaller, and is not yet known.
	/// </param>
	/// <exception cref="System.IO.IOException">the object cannot be recorded.</exception>
	protected internal abstract void OnBeginOfsDelta(long deltaStreamPosition, long baseStreamPosition, long inflatedSize);

	/// <summary>Event notifying start of a delta referencing its base by ObjectId.</summary>
	/// <param name="deltaStreamPosition">position of this object in the incoming stream.</param>
	/// <param name="baseId">
	/// name of the base object. This object may be later in the
	///            stream, or might not appear at all in the stream (in the case
	///            of a thin-pack).
	/// </param>
	/// <param name="inflatedSize">
	/// size of the delta when fully inflated. The size stored within
	///            the pack may be larger or smaller, and is not yet known.
	/// </param>
	/// <exception cref="System.IO.IOException">the object cannot be recorded.</exception>
	protected internal abstract void OnBeginRefDelta(long deltaStreamPosition, AnyObjectId baseId, long inflatedSize);

	/// <summary>Event notifying the current object.</summary>
	/// <returns>
	/// object information that must be populated with at least the
	///         offset.
	/// </returns>
	/// <exception cref="System.IO.IOException">the object cannot be recorded.</exception>
	protected internal virtual PackParser.UnresolvedDelta OnEndDelta() {
		return new PackParser.UnresolvedDelta();
	}

	/// <summary>Type and size information about an object in the database buffer.</summary>
	public class ObjectTypeAndSize {
		/// <summary>The type of the object.</summary>
		public int type;

		/// <summary>The inflated size of the object.</summary>
		public long size;
	}

	private void InflateAndSkip(PackParser.Source src, long inflatedSize) {
		using (InputStream inf = Inflate(src, inflatedSize))
		{
			IO.SkipFully(inf, inflatedSize);
		}
	}

	private byte[] InflateAndReturn(PackParser.Source src, long inflatedSize) {
		byte[] dst = new byte[(int)inflatedSize];
		using (InputStream inf = Inflate(src, inflatedSize))
		{
			IO.ReadFully(inf, dst, 0, dst.Length);
		}
		return dst;
	}

	private InputStream Inflate(PackParser.Source src, long inflatedSize) {
		inflater.Open(src, inflatedSize);
		return inflater;
	}

	internal class DeltaChain : global::NGit.ObjectIdOwnerMap.Entry {
		internal PackParser.UnresolvedDelta head;

		internal DeltaChain(AnyObjectId id) : base(id) {
		}

		internal virtual PackParser.UnresolvedDelta Remove() {
			PackParser.UnresolvedDelta r = head;
			if (r != null) {
				head = null;
			}
			return r;
		}

		internal virtual void Add(PackParser.UnresolvedDelta d) {
			d.next = head;
			head = d;
		}
	}

	/// <summary>Information about an unresolved delta in this pack stream.</summary>
	public class UnresolvedDelta {
		internal long position;

		internal int crc;

		internal PackParser.UnresolvedDelta next;

		internal long sizeBeforeInflating;

		/// <summary>Get offset within the input stream</summary>
		/// <value>offset within the input stream.</value>
		public virtual long Offset => position;

		/// <summary>Get the CRC-32 checksum of the stored delta data</summary>
		/// <value>the CRC-32 checksum of the stored delta data.</value>
		public virtual int CRC {
			get {
				return crc;
			}
			set {
				crc = value;
			}
		}
	}

	internal class DeltaVisit {
		internal readonly PackParser.UnresolvedDelta delta;

		internal ObjectId id;

		internal byte[] data;

		internal PackParser.DeltaVisit parent;

		internal PackParser.UnresolvedDelta nextChild;

		internal DeltaVisit() {
			this.delta = null;
			// At the root of the stack we have a base.
		}

		internal DeltaVisit(PackParser.DeltaVisit parent) {
			this.parent = parent;
			this.delta = parent.nextChild;
			parent.nextChild = delta.next;
		}

		internal virtual PackParser.DeltaVisit Next() {
			// If our parent has no more children, discard it.
			if (parent != null && parent.nextChild == null) {
				parent.data = null;
				parent = parent.parent;
			}
			if (nextChild != null) {
				return new PackParser.DeltaVisit(this);
			}
			// If we have no child ourselves, our parent must (if it exists),
			// due to the discard rule above. With no parent, we are done.
			if (parent != null) {
				return new PackParser.DeltaVisit(parent);
			}
			return null;
		}
	}

	private void AddObjectAndTrack(PackedObjectInfo oe) {
		entries[entryCount++] = oe;
		if (NeedNewObjectIds()) {
			newObjectIds.Add<PackedObjectInfo>(oe);
		}
	}

	internal class InflaterStream : InputStream {
		internal readonly Inflater inf;

		internal readonly byte[] skipBuffer;

		internal PackParser.Source src;

		internal long expectedSize;

		internal long actualSize;

		internal int p;

		internal InflaterStream(PackParser outer_) {
			this.outer_ = outer_;
			inf = InflaterCache.Get();
			skipBuffer = new byte[512];
		}

		internal virtual void Release() {
			inf.Reset();
			InflaterCache.Release(inf);
		}

		internal virtual void Open(PackParser.Source source, long inflatedSize) {
			src = source;
			expectedSize = inflatedSize;
			actualSize = 0;
			p = outer_.Fill(src, 1);
			inf.SetInput(outer_.buf, p, outer_.bAvail);
		}

		public override long Skip(long toSkip) {
			long n = 0;
			while (n < toSkip) {
				int cnt = (int)JavaMath.Min(skipBuffer.Length, toSkip - n);
				int r = Read(skipBuffer, 0, cnt);
				if (r <= 0) {
					break;
				}
				n += r;
			}
			return n;
		}

		public override int Read() {
			int n = Read(skipBuffer, 0, 1);
			return n == 1 ? skipBuffer[0] & 0xff : -1;
		}

		public override int Read(byte[] dst, int pos, int cnt) {
			try {
				int n = 0;
				while (n < cnt) {
					int r = inf.Inflate(dst, pos + n, cnt - n);
					n += r;
					if (inf.Finished()) {
						break;
					}
					if (inf.NeedsInput()) {
						outer_.OnObjectData(src, outer_.buf, p, outer_.bAvail);
						outer_.Use(outer_.bAvail);
						p = outer_.Fill(src, 1);
						inf.SetInput(outer_.buf, p, outer_.bAvail);
					}
					else if (r == 0) {
						throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().packfileCorruptionDetected, JGitText.Get().unknownZlibError));
					}
				}
				actualSize += n;
				return 0 < n ? n : -1;
			}
			catch (DataFormatException dfe) {
				throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().packfileCorruptionDetected, dfe.Message));
			}
		}

		public override void Close() {
			// We need to read here to enter the loop above and pump the
			// trailing checksum into the Inflater. It should return -1 as the
			// caller was supposed to consume all content.
			//
			if (Read(skipBuffer) != -1 || actualSize != expectedSize) {
				throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().packfileCorruptionDetected, JGitText.Get().wrongDecompressedLength));
			}
			int used = outer_.bAvail - inf.GetRemaining();
			if (0 < used) {
				outer_.OnObjectData(src, outer_.buf, p, used);
				outer_.Use(used);
			}
			inf.Reset();
		}

		internal readonly PackParser outer_;
	}
}
