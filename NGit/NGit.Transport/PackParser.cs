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
using BlobObjectChecker = NGit.BlobObjectChecker;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using IO = NGit.Util.IO;
using InflaterCache = NGit.InflaterCache;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using MutableObjectId = NGit.MutableObjectId;
using NB = NGit.Util.NB;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectChecker = NGit.ObjectChecker;
using ObjectDatabase = NGit.ObjectDatabase;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using ObjectStream = NGit.ObjectStream;
using ProgressMonitor = NGit.ProgressMonitor;
using SHA1 = NGit.Util.Sha1.SHA1;
using TooLargeObjectInPackException = NGit.Errors.TooLargeObjectInPackException;

/*
 * Parses a pack stream and imports it for an
 * {@link org.eclipse.jgit.lib.ObjectInserter}.
 * <p>
 * Applications can acquire an instance of a parser from ObjectInserter's
 * {@link org.eclipse.jgit.lib.ObjectInserter#newPackParser(InputStream)}
 * method.
 * <p>
 * Implementations of {@link org.eclipse.jgit.lib.ObjectInserter} should
 * subclass this type and provide their own logic for the various {@code on*()}
 * event methods declared to be abstract.
 */
public abstract class PackParser {
	/* Size of the internal stream buffer. */
	private const int BUFFER_SIZE = 8192;

	/* Location data is being obtained from. */
	public class Source : Sharpen.Enum {
		/* Data is read from the incoming stream. */
		public static readonly Source INPUT = (Source)new Source().Init("INPUT", 0);

		/* Data is read back from the database's buffers. */
		public static readonly Source DATABASE = (Source)new Source().Init("DATABASE", 1);

		private static readonly Source[] values_ = { INPUT, DATABASE };

		public static Source[] Values() {
			return (Source[])values_.Clone();
		}

		public static Source ValueOf(string name) {
			return (Source)Sharpen.Enum.ValueOf(typeof(Source), name);
		}
	}

	/* Object database used for loading existing objects. */
	private readonly ObjectDatabase objectDatabase;

	private PackParser.InflaterStream inflater;

	private byte[] tempBuffer;

	private byte[] hdrBuf;

	private readonly SHA1 objectHasher = SHA1.NewInstance();

	private readonly MutableObjectId tempObjectId;

	private InputStream @in;

	internal byte[] buf;

	/* Position in the input stream of {@code buf[0]}. */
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

	/*
	 * Every object contained within the incoming pack.
	 * <p>
	 * This is a subset of {@link #entries}, as thin packs can add additional
	 * objects to {@code entries} by copying already existing objects from the
	 * repository onto the end of the thin pack to make it self-contained.
	 */
	private global::NGit.ObjectIdSubclassMap<ObjectId> newObjectIds;

	private int deltaCount;

	private int entryCount;

	private global::NGit.ObjectIdOwnerMap<PackParser.DeltaChain> baseById;

	/*
	 * Objects referenced by their name from deltas, that aren't in this pack.
	 * <p>
	 * This is the set of objects that were copied onto the end of this pack to
	 * make it complete. These objects were not transmitted by the remote peer,
	 * but instead were assumed to already exist in the local repository.
	 */
	private global::NGit.ObjectIdSubclassMap<ObjectId> baseObjectIds;

	private global::NGit.Util.LongMap<PackParser.UnresolvedDelta> baseByPos;

	/* Objects need to be double-checked for collision after indexing. */
	private global::NGit.Util.BlockList<PackedObjectInfo> collisionCheckObjs;

	private MessageDigest packDigest;

	private ObjectReader readCurs;

	/* Message to protect the pack data from garbage collection. */
	private string lockMessage;

	/* Git object size limit */
	private long maxObjectSizeLimit;

	private readonly ReceivedPackStatistics.Builder stats = new ReceivedPackStatistics.Builder();

	/*
	 * Initialize a pack parser.
	 *
	 * @param odb
	 *            database the parser will write its objects into.
	 * @param src
	 *            the stream the parser will read.
	 */
	protected internal PackParser(ObjectDatabase odb, InputStream src) {
		objectDatabase = odb.NewCachedDatabase();
		@in = src;
		inflater = new PackParser.InflaterStream(this);
		readCurs = objectDatabase.NewReader();
		buf = new byte[BUFFER_SIZE];
		tempBuffer = new byte[BUFFER_SIZE];
		hdrBuf = new byte[64];
		tempObjectId = new MutableObjectId();
		packDigest = Constants.NewMessageDigest();
		checkObjectCollisions = true;
	}

	/*
	 * Whether a thin pack (missing base objects) is permitted.
	 *
	 * @return {@code true} if a thin pack (missing base objects) is permitted.
	 */
	public virtual bool IsAllowThin() {
		return allowThin;
	}

	/*
	 * Configure this index pack instance to allow a thin pack.
	 * <p>
	 * Thin packs are sometimes used during network transfers to allow a delta
	 * to be sent without a base object. Such packs are not permitted on disk.
	 *
	 * @param allow
	 *            true to enable a thin pack.
	 */
	public virtual void SetAllowThin(bool allow) {
		allowThin = allow;
	}

	/*
	 * Whether received objects are verified to prevent collisions.
	 *
	 * @return if true received objects are verified to prevent collisions.
	 * @since 4.1
	 */
	protected internal virtual bool IsCheckObjectCollisions() {
		return checkObjectCollisions;
	}

	/*
	 * Enable checking for collisions with existing objects.
	 * <p>
	 * By default PackParser looks for each received object in the repository.
	 * If the object already exists, the existing object is compared
	 * byte-for-byte with the newly received copy to ensure they are identical.
	 * The receive is aborted with an exception if any byte differs. This check
	 * is necessary to prevent an evil attacker from supplying a replacement
	 * object into this repository in the event that a discovery enabling SHA-1
	 * collisions is made.
	 * <p>
	 * This check may be very costly to perform, and some repositories may have
	 * other ways to segregate newly received object data. The check is enabled
	 * by default, but can be explicitly disabled if the implementation can
	 * provide the same guarantee, or is willing to accept the risks associated
	 * with bypassing the check.
	 *
	 * @param check
	 *            true to enable collision checking (strongly encouraged).
	 * @since 4.1
	 */
	protected internal virtual void SetCheckObjectCollisions(bool check) {
		checkObjectCollisions = check;
	}

	/*
	 * Configure this index pack instance to keep track of new objects.
	 * <p>
	 * By default an index pack doesn't save the new objects that were created
	 * when it was instantiated. Setting this flag to {@code true} allows the
	 * caller to use {@link #getNewObjectIds()} to retrieve that list.
	 *
	 * @param b
	 *            {@code true} to enable keeping track of new objects.
	 */
	public virtual void SetNeedNewObjectIds(bool b) {
		if (b) {
			newObjectIds = new global::NGit.ObjectIdSubclassMap<ObjectId>();
		}
		else {
			newObjectIds = null;
		}
	}

	/*
	 * Whether the parser is configured to keep track of new objects.
	 *
	 * @return {@code true} if new objects are tracked, {@code false} otherwise.
	 * @since 7.7
	 */
	public virtual bool NeedNewObjectIds() {
		return newObjectIds != null;
	}

	/*
	 * Configure this index pack instance to keep track of the objects assumed
	 * for delta bases.
	 * <p>
	 * By default an index pack doesn't save the objects that were used as delta
	 * bases. Setting this flag to {@code true} will allow the caller to use
	 * {@link #getBaseObjectIds()} to retrieve that list.
	 *
	 * @param b
	 *            {@code true} to enable keeping track of delta bases.
	 */
	public virtual void SetNeedBaseObjectIds(bool b) {
		this.needBaseObjectIds = b;
	}

	/*
	 * Whether the EOF should be read from the input after the footer.
	 *
	 * @return true if the EOF should be read from the input after the footer.
	 */
	public virtual bool IsCheckEofAfterPackFooter() {
		return checkEofAfterPackFooter;
	}

	/*
	 * Ensure EOF is read from the input stream after the footer.
	 *
	 * @param b
	 *            true if the EOF should be read; false if it is not checked.
	 */
	public virtual void SetCheckEofAfterPackFooter(bool b) {
		checkEofAfterPackFooter = b;
	}

	/*
	 * Whether there is data expected after the pack footer.
	 *
	 * @return true if there is data expected after the pack footer.
	 */
	public virtual bool IsExpectDataAfterPackFooter() {
		return expectDataAfterPackFooter;
	}

	/*
	 * Set if there is additional data in InputStream after pack.
	 *
	 * @param e
	 *            true if there is additional data in InputStream after pack.
	 *            This requires the InputStream to support the mark and reset
	 *            functions.
	 */
	public virtual void SetExpectDataAfterPackFooter(bool e) {
		expectDataAfterPackFooter = e;
	}

	/*
	 * Get the new objects that were sent by the user
	 *
	 * @return the new objects that were sent by the user
	 */
	public virtual global::NGit.ObjectIdSubclassMap<ObjectId> GetNewObjectIds() {
		if (newObjectIds != null) {
			return newObjectIds;
		}
		return new global::NGit.ObjectIdSubclassMap<ObjectId>();
	}

	/*
	 * Get set of objects the incoming pack assumed for delta purposes
	 *
	 * @return set of objects the incoming pack assumed for delta purposes
	 */
	public virtual global::NGit.ObjectIdSubclassMap<ObjectId> GetBaseObjectIds() {
		if (baseObjectIds != null) {
			return baseObjectIds;
		}
		return new global::NGit.ObjectIdSubclassMap<ObjectId>();
	}

	/*
	 * Configure the checker used to validate received objects.
	 * <p>
	 * Usually object checking isn't necessary, as Git implementations only
	 * create valid objects in pack files. However, additional checking may be
	 * useful if processing data from an untrusted source.
	 *
	 * @param oc
	 *            the checker instance; null to disable object checking.
	 */
	public virtual void SetObjectChecker(ObjectChecker oc) {
		objCheck = oc;
	}

	/*
	 * Configure the checker used to validate received objects.
	 * <p>
	 * Usually object checking isn't necessary, as Git implementations only
	 * create valid objects in pack files. However, additional checking may be
	 * useful if processing data from an untrusted source.
	 * <p>
	 * This is shorthand for:
	 *
	 * <pre>
	 * setObjectChecker(on ? new ObjectChecker() : null);
	 * </pre>
	 *
	 * @param on
	 *            true to enable the default checker; false to disable it.
	 */
	public virtual void SetObjectChecking(bool on) {
		SetObjectChecker(on ? new ObjectChecker() : null);
	}

	/*
	 * Get the message to record with the pack lock.
	 *
	 * @return the message to record with the pack lock.
	 */
	public virtual string GetLockMessage() {
		return lockMessage;
	}

	/*
	 * Set the lock message for the incoming pack data.
	 *
	 * @param msg
	 *            if not null, the message to associate with the incoming data
	 *            while it is locked to prevent garbage collection.
	 */
	public virtual void SetLockMessage(string msg) {
		lockMessage = msg;
	}

	/*
	 * Set the maximum allowed Git object size.
	 * <p>
	 * If an object is larger than the given size the pack-parsing will throw an
	 * exception aborting the parsing.
	 *
	 * @param limit
	 *            the Git object size limit. If zero then there is not limit.
	 */
	public virtual void SetMaxObjectSizeLimit(long limit) {
		maxObjectSizeLimit = limit;
	}

	/*
	 * Get the number of objects in the stream.
	 * <p>
	 * The object count is only available after {@link #parse(ProgressMonitor)}
	 * has returned. The count may have been increased if the stream was a thin
	 * pack, and missing bases objects were appending onto it by the subclass.
	 *
	 * @return number of objects parsed out of the stream.
	 */
	public virtual int GetObjectCount() {
		return entryCount;
	}

	/*
	 * Get the information about the requested object.
	 * <p>
	 * The object information is only available after
	 * {@link #parse(ProgressMonitor)} has returned.
	 *
	 * @param nth
	 *            index of the object in the stream. Must be between 0 and
	 *            {@link #getObjectCount()}-1.
	 * @return the object information.
	 */
	public virtual PackedObjectInfo GetObject(int nth) {
		return entries[nth];
	}

	/*
	 * Get all of the objects, sorted by their name.
	 * <p>
	 * The object information is only available after
	 * {@link #parse(ProgressMonitor)} has returned.
	 * <p>
	 * To maintain lower memory usage and good runtime performance, this method
	 * sorts the objects in-place and therefore impacts the ordering presented
	 * by {@link #getObject(int)}.
	 *
	 * @param cmp
	 *            comparison function, if null objects are stored by ObjectId.
	 * @return sorted list of objects in this pack stream.
	 */
	public virtual List<PackedObjectInfo> GetSortedObjectList(Comparator<PackedObjectInfo> cmp) {
		Arrays.Sort<PackedObjectInfo>(entries, 0, entryCount, cmp);
		List<PackedObjectInfo> list = Arrays.AsList<PackedObjectInfo>(entries);
		if (entryCount < entries.Length) {
			list = list.SubList(0, entryCount);
		}
		return list;
	}

	/*
	 * Get the size of the newly created pack.
	 * <p>
	 * This will also include the pack index size if an index was created. This
	 * method should only be called after pack parsing is finished.
	 *
	 * @return the pack size (including the index size) or -1 if the size cannot
	 *         be determined
	 * @since 3.3
	 */
	public virtual long GetPackSize() {
		return -1;
	}

	/*
	 * Returns the statistics of the parsed pack.
	 * <p>
	 * This should only be called after pack parsing is finished.
	 *
	 * @return {@link org.eclipse.jgit.transport.ReceivedPackStatistics}
	 * @since 4.6
	 */
	public virtual ReceivedPackStatistics GetReceivedPackStatistics() {
		return stats.Build();
	}

	/*
	 * Parse the pack stream.
	 *
	 * @param progress
	 *            callback to provide progress feedback during parsing. If null,
	 *            {@link org.eclipse.jgit.lib.NullProgressMonitor} will be used.
	 * @return the pack lock, if one was requested by setting
	 *         {@link #setLockMessage(String)}.
	 * @throws java.io.IOException
	 *             the stream is malformed, or contains corrupt objects.
	 * @since 6.0
	 */
	public PackLock Parse(ProgressMonitor progress) {
		return Parse(progress, progress);
	}

	/*
	 * Parse the pack stream.
	 *
	 * @param receiving
	 *            receives progress feedback during the initial receiving
	 *            objects phase. If null,
	 *            {@link org.eclipse.jgit.lib.NullProgressMonitor} will be used.
	 * @param resolving
	 *            receives progress feedback during the resolving objects phase.
	 * @return the pack lock, if one was requested by setting
	 *         {@link #setLockMessage(String)}.
	 * @throws java.io.IOException
	 *             the stream is malformed, or contains corrupt objects.
	 * @since 6.0
	 */
	public virtual PackLock Parse(ProgressMonitor receiving, ProgressMonitor resolving) {
		if (receiving == null) {
			receiving = NullProgressMonitor.INSTANCE;
		}
		if (resolving == null) {
			resolving = NullProgressMonitor.INSTANCE;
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
					if (receiving.IsCancelled()) {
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

	private void ProcessDeltas(ProgressMonitor resolving) {
		if (resolving is BatchingProgressMonitor) {
			((BatchingProgressMonitor)resolving).SetDelayStart(1000, TimeUnit.MILLISECONDS);
		}
		resolving.BeginTask(JGitText.Get().resolvingDeltas, deltaCount);
		ResolveDeltas(resolving);
		if (entryCount < expectedObjectCount) {
			if (!IsAllowThin()) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().packHasUnresolvedDeltas, Long.ValueOf(expectedObjectCount - entryCount)));
			}
			ResolveDeltasWithExternalBases(resolving);
			if (entryCount < expectedObjectCount) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().packHasUnresolvedDeltas, Long.ValueOf(expectedObjectCount - entryCount)));
			}
		}
		resolving.EndTask();
	}

	private void ResolveDeltas(ProgressMonitor progress) {
		int last = entryCount;
		for (int i = 0; i < last; i++) {
			ResolveDeltas(entries[i], progress);
			if (progress.IsCancelled()) {
				throw new System.IO.IOException(JGitText.Get().downloadCancelledDuringIndexing);
			}
		}
	}

	private void ResolveDeltas(PackedObjectInfo oe, ProgressMonitor progress) {
		PackParser.UnresolvedDelta children = FirstChildOf(oe);
		if (children == null) {
			return;
		}
		PackParser.DeltaVisit visit = new PackParser.DeltaVisit();
		visit.nextChild = children;
		PackParser.ObjectTypeAndSize info = OpenDatabase(oe, new PackParser.ObjectTypeAndSize());
		switch (info.type) {
		case Constants.OBJ_COMMIT:
		case Constants.OBJ_TREE:
		case Constants.OBJ_BLOB:
		case Constants.OBJ_TAG:
			visit.data = InflateAndReturn(PackParser.Source.DATABASE, info.size);
			visit.id = oe;
			break;
		default:
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unknownObjectType, Integer.ValueOf(info.type)));
		}
		if (!CheckCRC(oe.GetCRC())) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().corruptionDetectedReReadingAt, Long.ValueOf(oe.GetOffset())));
		}
		ResolveDeltas(visit.Next(), info.type, info, progress);
	}

	private void ResolveDeltas(PackParser.DeltaVisit visit, int type, PackParser.ObjectTypeAndSize info, ProgressMonitor progress) {
		stats.AddDeltaObject(type);
		do {
			progress.Update(1);
			info = OpenDatabase(visit.delta, info);
			switch (info.type) {
			case Constants.OBJ_OFS_DELTA:
			case Constants.OBJ_REF_DELTA:
				break;
			default:
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unknownObjectType, Integer.ValueOf(info.type)));
			}
			byte[] delta = InflateAndReturn(PackParser.Source.DATABASE, info.size);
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
			if (IsCheckObjectCollisions() && readCurs.Has(tempObjectId)) {
				CheckObjectCollision(tempObjectId, type, visit.data, visit.delta.sizeBeforeInflating);
			}
			PackedObjectInfo oe;
			oe = NewInfo(tempObjectId, visit.delta, visit.parent.id);
			oe.SetFullSize(finalSz);
			oe.SetOffset(visit.delta.position);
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
			case Constants.OBJ_COMMIT:
			case Constants.OBJ_TREE:
			case Constants.OBJ_BLOB:
			case Constants.OBJ_TAG:
				throw new TooLargeObjectInPackException(size, maxObjectSizeLimit);
			case Constants.OBJ_OFS_DELTA:
			case Constants.OBJ_REF_DELTA:
				throw new TooLargeObjectInPackException(size, maxObjectSizeLimit);
			default:
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unknownObjectType, Integer.ValueOf(typeCode)));
			}
		}
		if (size > Integer.MAX_VALUE - 8) {
			throw new TooLargeObjectInPackException(size, Integer.MAX_VALUE - 8);
		}
	}

	/*
	 * Read the header of the current object.
	 * <p>
	 * After the header has been parsed, this method automatically invokes
	 * {@link #onObjectHeader(Source, byte[], int, int)} to allow the
	 * implementation to update its internal checksums for the bytes read.
	 * <p>
	 * When this method returns the database will be positioned on the first
	 * byte of the deflated data stream.
	 *
	 * @param info
	 *            the info object to populate.
	 * @return {@code info}, after populating.
	 * @throws java.io.IOException
	 *             the size cannot be read.
	 */
	protected internal virtual PackParser.ObjectTypeAndSize ReadObjectHeader(PackParser.ObjectTypeAndSize info) {
		int hdrPtr = 0;
		int c = ReadFrom(PackParser.Source.DATABASE);
		hdrBuf[hdrPtr++] = (byte)c;
		info.type = (c >> 4) & 7;
		long sz = c & 15;
		int shift = 4;
		while ((c & 0x80) != 0) {
			c = ReadFrom(PackParser.Source.DATABASE);
			hdrBuf[hdrPtr++] = (byte)c;
			sz += ((long)(c & 0x7f)) << shift;
			shift += 7;
		}
		info.size = sz;
		switch (info.type) {
		case Constants.OBJ_COMMIT:
		case Constants.OBJ_TREE:
		case Constants.OBJ_BLOB:
		case Constants.OBJ_TAG:
			OnObjectHeader(PackParser.Source.DATABASE, hdrBuf, 0, hdrPtr);
			break;
		case Constants.OBJ_OFS_DELTA:
			c = ReadFrom(PackParser.Source.DATABASE);
			hdrBuf[hdrPtr++] = (byte)c;
			while ((c & 128) != 0) {
				c = ReadFrom(PackParser.Source.DATABASE);
				hdrBuf[hdrPtr++] = (byte)c;
			}
			OnObjectHeader(PackParser.Source.DATABASE, hdrBuf, 0, hdrPtr);
			break;
		case Constants.OBJ_REF_DELTA:
			JavaSystem.Arraycopy(buf, Fill(PackParser.Source.DATABASE, 20), hdrBuf, hdrPtr, 20);
			hdrPtr += 20;
			Use(20);
			OnObjectHeader(PackParser.Source.DATABASE, hdrBuf, 0, hdrPtr);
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
		PackParser.UnresolvedDelta b = Reverse(baseByPos.Remove(oe.GetOffset()));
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

	private void ResolveDeltasWithExternalBases(ProgressMonitor progress) {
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
			int typeCode = ldr.GetType();
			PackedObjectInfo oe = NewInfo(baseId, null, null);
			oe.SetType(typeCode);
			oe.SetFullSize(ldr.GetSize());
			if (OnAppendBase(typeCode, visit.data, oe)) {
				entries[entryCount++] = oe;
			}
			visit.nextChild = FirstChildOf(oe);
			ResolveDeltas(visit.Next(), typeCode, new PackParser.ObjectTypeAndSize(), progress);
			if (progress.IsCancelled()) {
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
		int hdrln = Constants.PACK_SIGNATURE.Length + 4 + 4;
		int p = Fill(PackParser.Source.INPUT, hdrln);
		for (int k = 0; k < Constants.PACK_SIGNATURE.Length; k++) {
			if (buf[p + k] != Constants.PACK_SIGNATURE[k]) {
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
		int c = Fill(PackParser.Source.INPUT, 20);
		byte[] srcHash = new byte[20];
		JavaSystem.Arraycopy(buf, c, srcHash, 0, 20);
		Use(20);
		if (bAvail != 0 && !expectDataAfterPackFooter) {
			throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().expectedEOFReceived, "\\x" + Integer.ToHexString(buf[bOffset] & 0xff)));
		}
		//$NON-NLS-1$
		if (IsCheckEofAfterPackFooter()) {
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
		int c = ReadFrom(PackParser.Source.INPUT);
		hdrBuf[hdrPtr++] = (byte)c;
		int typeCode = (c >> 4) & 7;
		long sz = c & 15;
		int shift = 4;
		while ((c & 0x80) != 0) {
			c = ReadFrom(PackParser.Source.INPUT);
			hdrBuf[hdrPtr++] = (byte)c;
			sz += ((long)(c & 0x7f)) << shift;
			shift += 7;
		}
		CheckIfTooLarge(typeCode, sz);
		switch (typeCode) {
		case Constants.OBJ_COMMIT:
		case Constants.OBJ_TREE:
		case Constants.OBJ_BLOB:
		case Constants.OBJ_TAG:
			stats.AddWholeObject(typeCode);
			OnBeginWholeObject(streamPosition, typeCode, sz);
			OnObjectHeader(PackParser.Source.INPUT, hdrBuf, 0, hdrPtr);
			Whole(streamPosition, typeCode, sz);
			break;
		case Constants.OBJ_OFS_DELTA:
			{
				stats.AddOffsetDelta();
				c = ReadFrom(PackParser.Source.INPUT);
				hdrBuf[hdrPtr++] = (byte)c;
				long ofs = c & 127;
				while ((c & 128) != 0) {
					ofs += 1;
					c = ReadFrom(PackParser.Source.INPUT);
					hdrBuf[hdrPtr++] = (byte)c;
					ofs <<= 7;
					ofs += (c & 127);
				}
				long @base = streamPosition - ofs;
				OnBeginOfsDelta(streamPosition, @base, sz);
				OnObjectHeader(PackParser.Source.INPUT, hdrBuf, 0, hdrPtr);
				InflateAndSkip(PackParser.Source.INPUT, sz);
				PackParser.UnresolvedDelta n = OnEndDelta();
				n.position = streamPosition;
				n.next = baseByPos.Put(@base, n);
				n.sizeBeforeInflating = StreamPosition() - streamPosition;
				deltaCount++;
				break;
			}
		case Constants.OBJ_REF_DELTA:
			{
				stats.AddRefDelta();
				c = Fill(PackParser.Source.INPUT, 20);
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
				OnObjectHeader(PackParser.Source.INPUT, hdrBuf, 0, hdrPtr);
				InflateAndSkip(PackParser.Source.INPUT, sz);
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
		if (type == Constants.OBJ_BLOB) {
			byte[] readBuffer = Buffer();
			BlobObjectChecker checker = null;
			if (objCheck != null) {
				checker = objCheck.NewBlobObjectChecker(sz);
			}
			if (checker == null) {
				checker = BlobObjectChecker.NULL_CHECKER;
			}
			long cnt = 0;
			using (InputStream inf = Inflate(PackParser.Source.INPUT, sz))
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
			data = InflateAndReturn(PackParser.Source.INPUT, sz);
			objectDigest.Update(data);
			objectDigest.Digest(tempObjectId);
			VerifySafeObject(tempObjectId, type, data);
		}
		long sizeBeforeInflating = StreamPosition() - pos;
		PackedObjectInfo obj = NewInfo(tempObjectId, null, null);
		obj.SetOffset(pos);
		obj.SetType(type);
		obj.SetSize(sizeBeforeInflating);
		obj.SetFullSize(sz);
		OnEndWholeObject(obj);
		if (data != null) {
			OnInflatedObjectData(obj, type, data);
		}
		AddObjectAndTrack(obj);
		if (IsCheckObjectCollisions()) {
			collisionCheckObjs.Add(obj);
		}
	}

	/*
	 * Verify the integrity of the object.
	 *
	 * @param id
	 *            identity of the object to be checked.
	 * @param type
	 *            the type of the object.
	 * @param data
	 *            raw content of the object.
	 * @throws org.eclipse.jgit.errors.CorruptObjectException
	 *             if a corrupt object was found
	 * @since 4.9
	 */
	protected internal virtual void VerifySafeObject(AnyObjectId id, int type, byte[] data) {
		if (objCheck != null) {
			try {
				objCheck.Check(id, type, data);
			}
			catch (CorruptObjectException e) {
				if (e.GetErrorType() != null) {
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
				if (cur.GetSize() != sz) {
					throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().collisionOn, obj.Name()));
				}
				using (InputStream pck = Inflate(PackParser.Source.DATABASE, sz))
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
				stats.IncrementNumBytesDuplicated(obj.GetSize());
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

	/* @return current position of the input stream being parsed. */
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

	/*
	 * Get a temporary byte array for use by the caller.
	 *
	 * @return a temporary byte array for use by the caller.
	 */
	protected internal virtual byte[] Buffer() {
		return tempBuffer;
	}

	/*
	 * Construct a PackedObjectInfo instance for this parser.
	 *
	 * @param id
	 *            identity of the object to be tracked.
	 * @param delta
	 *            if the object was previously an unresolved delta, this is the
	 *            delta object that was tracking it. Otherwise null.
	 * @param deltaBase
	 *            if the object was previously an unresolved delta, this is the
	 *            ObjectId of the base of the delta. The base may be outside of
	 *            the pack stream if the stream was a thin-pack.
	 * @return info object containing this object's data.
	 */
	protected internal virtual PackedObjectInfo NewInfo(AnyObjectId id, PackParser.UnresolvedDelta delta, ObjectId deltaBase) {
		PackedObjectInfo oe = new PackedObjectInfo(id);
		if (delta != null) {
			oe.SetCRC(delta.crc);
		}
		return oe;
	}

	/*
	 * Set the expected number of objects in the pack stream.
	 * <p>
	 * The object count in the pack header is not always correct for some Dfs
	 * pack files. e.g. INSERT pack always assume 1 object in the header since
	 * the actual object count is unknown when the pack is written.
	 * <p>
	 * If external implementation wants to overwrite the expectedObjectCount,
	 * they should call this method during {@link #onPackHeader(long)}.
	 *
	 * @param expectedObjectCount a long.
	 * @since 4.9
	 */
	protected internal virtual void SetExpectedObjectCount(long expectedObjectCount) {
		this.expectedObjectCount = expectedObjectCount;
	}

	/*
	 * Store bytes received from the raw stream.
	 * <p>
	 * This method is invoked during {@link #parse(ProgressMonitor)} as data is
	 * consumed from the incoming stream. Implementors may use this event to
	 * archive the raw incoming stream to the destination repository in large
	 * chunks, without paying attention to object boundaries.
	 * <p>
	 * The only component of the pack not supplied to this method is the last 20
	 * bytes of the pack that comprise the trailing SHA-1 checksum. Those are
	 * passed to {@link #onPackFooter(byte[])}.
	 *
	 * @param raw
	 *            buffer to copy data out of.
	 * @param pos
	 *            first offset within the buffer that is valid.
	 * @param len
	 *            number of bytes in the buffer that are valid.
	 * @throws java.io.IOException
	 *             the stream cannot be archived.
	 */
	protected internal abstract void OnStoreStream(byte[] raw, int pos, int len);

	/*
	 * Store (and/or checksum) an object header.
	 * <p>
	 * Invoked after any of the {@code onBegin()} events. The entire header is
	 * supplied in a single invocation, before any object data is supplied.
	 *
	 * @param src
	 *            where the data came from
	 * @param raw
	 *            buffer to read data from.
	 * @param pos
	 *            first offset within buffer that is valid.
	 * @param len
	 *            number of bytes in buffer that are valid.
	 * @throws java.io.IOException
	 *             the stream cannot be archived.
	 */
	protected internal abstract void OnObjectHeader(PackParser.Source src, byte[] raw, int pos, int len);

	/*
	 * Store (and/or checksum) a portion of an object's data.
	 * <p>
	 * This method may be invoked multiple times per object, depending on the
	 * size of the object, the size of the parser's internal read buffer, and
	 * the alignment of the object relative to the read buffer.
	 * <p>
	 * Invoked after {@link #onObjectHeader(Source, byte[], int, int)}.
	 *
	 * @param src
	 *            where the data came from
	 * @param raw
	 *            buffer to read data from.
	 * @param pos
	 *            first offset within buffer that is valid.
	 * @param len
	 *            number of bytes in buffer that are valid.
	 * @throws java.io.IOException
	 *             the stream cannot be archived.
	 */
	protected internal abstract void OnObjectData(PackParser.Source src, byte[] raw, int pos, int len);

	/*
	 * Invoked for commits, trees, tags, and small blobs.
	 *
	 * @param obj
	 *            the object info, populated.
	 * @param typeCode
	 *            the type of the object.
	 * @param data
	 *            inflated data for the object.
	 * @throws java.io.IOException
	 *             the object cannot be archived.
	 */
	protected internal abstract void OnInflatedObjectData(PackedObjectInfo obj, int typeCode, byte[] data);

	/*
	 * Provide the implementation with the original stream's pack header.
	 *
	 * @param objCnt
	 *            number of objects expected in the stream.
	 * @throws java.io.IOException
	 *             the implementation refuses to work with this many objects.
	 */
	protected internal abstract void OnPackHeader(long objCnt);

	/*
	 * Provide the implementation with the original stream's pack footer.
	 *
	 * @param hash
	 *            the trailing 20 bytes of the pack, this is a SHA-1 checksum of
	 *            all of the pack data.
	 * @throws java.io.IOException
	 *             the stream cannot be archived.
	 */
	protected internal abstract void OnPackFooter(byte[] hash);

	/*
	 * Provide the implementation with a base that was outside of the pack.
	 * <p>
	 * This event only occurs on a thin pack for base objects that were outside
	 * of the pack and came from the local repository. Usually an implementation
	 * uses this event to compress the base and append it onto the end of the
	 * pack, so the pack stays self-contained.
	 *
	 * @param typeCode
	 *            type of the base object.
	 * @param data
	 *            complete content of the base object.
	 * @param info
	 *            packed object information for this base. Implementors must
	 *            populate the CRC and offset members if returning true.
	 * @return true if the {@code info} should be included in the object list
	 *         returned by {@link #getSortedObjectList(Comparator)}, false if it
	 *         should not be included.
	 * @throws java.io.IOException
	 *             the base could not be included into the pack.
	 */
	protected internal abstract bool OnAppendBase(int typeCode, byte[] data, PackedObjectInfo info);

	/*
	 * Event indicating a thin pack has been completely processed.
	 * <p>
	 * This event is invoked only if a thin pack has delta references to objects
	 * external from the pack. The event is called after all of those deltas
	 * have been resolved.
	 *
	 * @throws java.io.IOException
	 *             the pack cannot be archived.
	 */
	protected internal abstract void OnEndThinPack();

	/*
	 * Reposition the database to re-read a previously stored object.
	 * <p>
	 * If the database is computing CRC-32 checksums for object data, it should
	 * reset its internal CRC instance during this method call.
	 *
	 * @param obj
	 *            the object position to begin reading from. This is from
	 *            {@link #newInfo(AnyObjectId, UnresolvedDelta, ObjectId)}.
	 * @param info
	 *            object to populate with type and size.
	 * @return the {@code info} object.
	 * @throws java.io.IOException
	 *             the database cannot reposition to this location.
	 */
	protected internal abstract PackParser.ObjectTypeAndSize SeekDatabase(PackedObjectInfo obj, PackParser.ObjectTypeAndSize info);

	/*
	 * Reposition the database to re-read a previously stored object.
	 * <p>
	 * If the database is computing CRC-32 checksums for object data, it should
	 * reset its internal CRC instance during this method call.
	 *
	 * @param delta
	 *            the object position to begin reading from. This is an instance
	 *            previously returned by {@link #onEndDelta()}.
	 * @param info
	 *            object to populate with type and size.
	 * @return the {@code info} object.
	 * @throws java.io.IOException
	 *             the database cannot reposition to this location.
	 */
	protected internal abstract PackParser.ObjectTypeAndSize SeekDatabase(PackParser.UnresolvedDelta delta, PackParser.ObjectTypeAndSize info);

	/*
	 * Read from the database's current position into the buffer.
	 *
	 * @param dst
	 *            the buffer to copy read data into.
	 * @param pos
	 *            position within {@code dst} to start copying data into.
	 * @param cnt
	 *            ideal target number of bytes to read. Actual read length may
	 *            be shorter.
	 * @return number of bytes stored.
	 * @throws java.io.IOException
	 *             the database cannot be accessed.
	 */
	protected internal abstract int ReadDatabase(byte[] dst, int pos, int cnt);

	/*
	 * Check the current CRC matches the expected value.
	 * <p>
	 * This method is invoked when an object is read back in from the database
	 * and its data is used during delta resolution. The CRC is validated after
	 * the object has been fully read, allowing the parser to verify there was
	 * no silent data corruption.
	 * <p>
	 * Implementations are free to ignore this check by always returning true if
	 * they are performing other data integrity validations at a lower level.
	 *
	 * @param oldCRC
	 *            the prior CRC that was recorded during the first scan of the
	 *            object from the pack stream.
	 * @return true if the CRC matches; false if it does not.
	 */
	protected internal abstract bool CheckCRC(int oldCRC);

	/*
	 * Event notifying the start of an object stored whole (not as a delta).
	 *
	 * @param streamPosition
	 *            position of this object in the incoming stream.
	 * @param type
	 *            type of the object; one of
	 *            {@link org.eclipse.jgit.lib.Constants#OBJ_COMMIT},
	 *            {@link org.eclipse.jgit.lib.Constants#OBJ_TREE},
	 *            {@link org.eclipse.jgit.lib.Constants#OBJ_BLOB}, or
	 *            {@link org.eclipse.jgit.lib.Constants#OBJ_TAG}.
	 * @param inflatedSize
	 *            size of the object when fully inflated. The size stored within
	 *            the pack may be larger or smaller, and is not yet known.
	 * @throws java.io.IOException
	 *             the object cannot be recorded.
	 */
	protected internal abstract void OnBeginWholeObject(long streamPosition, int type, long inflatedSize);

	/*
	 * Event notifying the current object.
	 *
	 *@param info
	 *            object information.
	 * @throws java.io.IOException
	 *             the object cannot be recorded.
	 */
	protected internal abstract void OnEndWholeObject(PackedObjectInfo info);

	/*
	 * Event notifying start of a delta referencing its base by offset.
	 *
	 * @param deltaStreamPosition
	 *            position of this object in the incoming stream.
	 * @param baseStreamPosition
	 *            position of the base object in the incoming stream. The base
	 *            must be before the delta, therefore {@code baseStreamPosition
	 *            < deltaStreamPosition}. This is <b>not</b> the position
	 *            returned by a prior end object event.
	 * @param inflatedSize
	 *            size of the delta when fully inflated. The size stored within
	 *            the pack may be larger or smaller, and is not yet known.
	 * @throws java.io.IOException
	 *             the object cannot be recorded.
	 */
	protected internal abstract void OnBeginOfsDelta(long deltaStreamPosition, long baseStreamPosition, long inflatedSize);

	/*
	 * Event notifying start of a delta referencing its base by ObjectId.
	 *
	 * @param deltaStreamPosition
	 *            position of this object in the incoming stream.
	 * @param baseId
	 *            name of the base object. This object may be later in the
	 *            stream, or might not appear at all in the stream (in the case
	 *            of a thin-pack).
	 * @param inflatedSize
	 *            size of the delta when fully inflated. The size stored within
	 *            the pack may be larger or smaller, and is not yet known.
	 * @throws java.io.IOException
	 *             the object cannot be recorded.
	 */
	protected internal abstract void OnBeginRefDelta(long deltaStreamPosition, AnyObjectId baseId, long inflatedSize);

	/*
	 * Event notifying the current object.
	 *
	 *@return object information that must be populated with at least the
	 *         offset.
	 * @throws java.io.IOException
	 *             the object cannot be recorded.
	 */
	protected internal virtual PackParser.UnresolvedDelta OnEndDelta() {
		return new PackParser.UnresolvedDelta();
	}

	/* Type and size information about an object in the database buffer. */
	public class ObjectTypeAndSize {
		/* The type of the object. */
		public int type;

		/* The inflated size of the object. */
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

	/* Information about an unresolved delta in this pack stream. */
	public class UnresolvedDelta {
		internal long position;

		internal int crc;

		internal PackParser.UnresolvedDelta next;

		internal long sizeBeforeInflating;

		/*
		 * Get offset within the input stream
		 *
		 * @return offset within the input stream.
		 */
		public virtual long GetOffset() {
			return position;
		}

		/*
		 * Get the CRC-32 checksum of the stored delta data
		 *
		 * @return the CRC-32 checksum of the stored delta data.
		 */
		public virtual int GetCRC() {
			return crc;
		}

		/*
		 * Set the CRC-32 checksum of the stored delta data
		 *
		 * @param crc32
		 *            the CRC-32 checksum of the stored delta data.
		 */
		public virtual void SetCRC(int crc32) {
			crc = crc32;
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
