/*
 * Copyright (C) 2008, 2010, Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2011, 2020, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Dircache;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using FS = NGit.Util.FS;
using FileSnapshot = NGit.Internal.Storage.File.FileSnapshot;
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using IIndexChangedListener = NGit.Events.IIndexChangedListener;
using IO = NGit.Util.IO;
using IndexChangedEvent = NGit.Events.IndexChangedEvent;
using IndexReadException = NGit.Errors.IndexReadException;
using JGitText = NGit.Internal.JGitText;
using LockFailedException = NGit.Errors.LockFailedException;
using LockFile = NGit.Internal.Storage.File.LockFile;
using MutableInteger = NGit.Util.MutableInteger;
using NB = NGit.Util.NB;
using NullMessageDigest = NGit.Internal.Storage.Io.NullMessageDigest;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectReader = NGit.ObjectReader;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using Repository = NGit.Repository;
using SilentFileInputStream = NGit.Util.Io.SilentFileInputStream;
using TemporaryBuffer = NGit.Util.TemporaryBuffer;
using TreeWalk = NGit.Treewalk.TreeWalk;
using UnmergedPathException = NGit.Errors.UnmergedPathException;

/// <summary>Support for the Git dircache (aka index file).</summary>
/// <remarks>
/// <para>
/// The index file keeps track of which objects are currently checked out in the
/// working directory, and the last modified time of those working files. Changes
/// in the working directory can be detected by comparing the modification times
/// to the cached modification time within the index file.
/// </para><para>
/// Index files are also used during merges, where the merge happens within the
/// index file first, and the working directory is updated as a post-merge step.
/// Conflicts are stored in the index file to allow tool (and human) based
/// resolutions to be easily performed.</para>
/// </remarks>
public class DirCache {
	[Sharpen.JavaName("SIG_DIRC")] private static readonly byte[] SigDirc = new byte[] { unchecked((byte)('D')), unchecked((byte)('I')), unchecked((byte)('R')), unchecked((byte)('C')) };

	[Sharpen.JavaName("EXT_TREE")] private const int ExtTree = 0x54524545;

	[Sharpen.JavaName("NO_ENTRIES")] private static readonly DirCacheEntry[] NoEntries = new DirCacheEntry[] {  };

	[Sharpen.JavaName("NO_CHECKSUM")] private static readonly byte[] NoChecksum = new byte[] {  };

	[Sharpen.JavaName("ENT_CMP")] internal static readonly Comparator<DirCacheEntry> EntCmp = new ComparatorLambda<DirCacheEntry>((o1, o2) => {
		int cr = Cmp(o1, o2);
		if (cr != 0) {
			return cr;
		}
		return o1.Stage - o2.Stage;
	});

	internal static int Cmp(DirCacheEntry a, DirCacheEntry b) {
		return Cmp(a.path, a.path.Length, b);
	}

	internal static int Cmp(byte[] aPath, int aLen, DirCacheEntry b) {
		return Cmp(aPath, aLen, b.path, b.path.Length);
	}

	internal static int Cmp(byte[] aPath, int aLen, byte[] bPath, int bLen) {
		for (int cPos = 0; cPos < aLen && cPos < bLen; cPos++) {
			int cmp = (aPath[cPos] & 0xff) - (bPath[cPos] & 0xff);
			if (cmp != 0) {
				return cmp;
			}
		}
		return aLen - bLen;
	}

	/// <summary>Create a new empty index which is never stored on disk.</summary>
	/// <returns>
	/// an empty cache which has no backing store file. The cache may not
	///         be read or written, but it may be queried and updated (in
	///         memory).
	/// </returns>
	public static DirCache NewInCore() {
		return new DirCache(null, null);
	}

	/// <summary>Create a new in memory index read from the contents of a tree.</summary>
	/// <param name="reader">reader to access the tree objects from a repository.</param>
	/// <param name="treeId">tree to read. Must identify a tree, not a tree-ish.</param>
	/// <returns>
	/// a new cache which has no backing store file, but contains the
	///         contents of <c>treeId</c>.
	/// </returns>
	/// <exception cref="System.IO.IOException">one or more trees not available from the ObjectReader.</exception>
	public static DirCache Read(ObjectReader reader, AnyObjectId treeId) {
		DirCache d = NewInCore();
		DirCacheBuilder b = d.Builder();
		b.AddTree(null, DirCacheEntry.Stage0, reader, treeId);
		b.Finish();
		return d;
	}

	/// <summary>Create a new in-core index representation and read an index from disk.</summary>
	/// <param name="repository">repository containing the index to read</param>
	/// <returns>
	/// a cache representing the contents of the specified index file (if
	///         it exists) or an empty cache if the file does not exist.
	/// </returns>
	/// <exception cref="System.IO.IOException">the index file is present but could not be read.</exception>
	/// <exception cref="CorruptObjectException">
	/// the index file is using a format or extension that this
	///             library does not support.
	/// </exception>
	/// <remarks>
	/// The new index will be read before it is returned to the caller. Read
	/// failures are reported as exceptions and therefore prevent the method from
	/// returning a partially populated index.
	/// </remarks>
	public static DirCache Read(Repository repository) {
		DirCache c = Read(repository.IndexFile, repository.FS);
		c.repository = repository;
		return c;
	}

	/// <summary>Create a new in-core index representation and read an index from disk.</summary>
	/// <param name="indexLocation">location of the index file on disk.</param>
	/// <param name="fs">
	/// the file system abstraction which will be necessary to perform
	///            certain file system operations.
	/// </param>
	/// <returns>
	/// a cache representing the contents of the specified index file (if
	///         it exists) or an empty cache if the file does not exist.
	/// </returns>
	/// <exception cref="System.IO.IOException">the index file is present but could not be read.</exception>
	/// <exception cref="CorruptObjectException">
	/// the index file is using a format or extension that this
	///             library does not support.
	/// </exception>
	/// <remarks>
	/// The new index will be read before it is returned to the caller. Read
	/// failures are reported as exceptions and therefore prevent the method from
	/// returning a partially populated index.
	/// </remarks>
	public static DirCache Read(File indexLocation, FS fs) {
		DirCache c = new DirCache(indexLocation, fs);
		c.Read();
		return c;
	}

	/// <summary>Create a new in-core index representation, lock it, and read from disk.</summary>
	/// <param name="indexLocation">location of the index file on disk.</param>
	/// <param name="fs">
	/// the file system abstraction which will be necessary to perform
	///            certain file system operations.
	/// </param>
	/// <returns>
	/// a cache representing the contents of the specified index file (if
	///         it exists) or an empty cache if the file does not exist.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// the index file is present but could not be read, or the lock
	///             could not be obtained.
	/// </exception>
	/// <exception cref="CorruptObjectException">
	/// the index file is using a format or extension that this
	///             library does not support.
	/// </exception>
	/// <remarks>
	/// The new index will be locked and then read before it is returned to the
	/// caller. Read failures are reported as exceptions and therefore prevent
	/// the method from returning a partially populated index. On read failure,
	/// the lock is released.
	/// </remarks>
	public static DirCache Lock(File indexLocation, FS fs) {
		DirCache c = new DirCache(indexLocation, fs);
		if (!c.Lock()) {
			throw new LockFailedException(indexLocation);
		}
		try {
			c.Read();
		}
		catch (System.IO.IOException e) {
			c.Unlock();
			throw e;
		}
		catch (System.Exception e) when (Sharpen.Throwables.IsRuntime(e)) {
			c.Unlock();
			throw e;
		}
		catch (System.Exception e) when (Sharpen.Throwables.IsError(e)) {
			c.Unlock();
			throw e;
		}
		return c;
	}

	/// <summary>Create a new in-core index representation, lock it, and read from disk.</summary>
	/// <param name="repository">repository containing the index to lock and read</param>
	/// <param name="indexChangedListener">listener to be informed when DirCache is committed</param>
	/// <returns>
	/// a cache representing the contents of the specified index file (if
	///         it exists) or an empty cache if the file does not exist.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// the index file is present but could not be read, or the lock
	///             could not be obtained.
	/// </exception>
	/// <exception cref="CorruptObjectException">
	/// the index file is using a format or extension that this
	///             library does not support.
	/// </exception>
	/// <remarks>
	/// The new index will be locked and then read before it is returned to the
	/// caller. Read failures are reported as exceptions and therefore prevent
	/// the method from returning a partially populated index. On read failure,
	/// the lock is released.
	/// </remarks>
	public static DirCache Lock(Repository repository, IIndexChangedListener indexChangedListener) {
		DirCache c = Lock(repository.IndexFile, repository.FS, indexChangedListener);
		c.repository = repository;
		return c;
	}

	/// <summary>Create a new in-core index representation, lock it, and read from disk.</summary>
	/// <param name="indexLocation">location of the index file on disk.</param>
	/// <param name="fs">
	/// the file system abstraction which will be necessary to perform
	///            certain file system operations.
	/// </param>
	/// <param name="indexChangedListener">listener to be informed when DirCache is committed</param>
	/// <returns>
	/// a cache representing the contents of the specified index file (if
	///         it exists) or an empty cache if the file does not exist.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// the index file is present but could not be read, or the lock
	///             could not be obtained.
	/// </exception>
	/// <exception cref="CorruptObjectException">
	/// the index file is using a format or extension that this
	///             library does not support.
	/// </exception>
	/// <remarks>
	/// The new index will be locked and then read before it is returned to the
	/// caller. Read failures are reported as exceptions and therefore prevent
	/// the method from returning a partially populated index. On read failure,
	/// the lock is released.
	/// </remarks>
	public static DirCache Lock(File indexLocation, FS fs, IIndexChangedListener indexChangedListener) {
		DirCache c = Lock(indexLocation, fs);
		c.RegisterIndexChangedListener(indexChangedListener);
		return c;
	}

	/// <summary>Location of the current version of the index file.</summary>
	private readonly File liveFile;

	/// <summary>Individual file index entries, sorted by path name.</summary>
	private DirCacheEntry[] sortedEntries;

	/// <summary>Number of positions within <c>sortedEntries</c> that are valid.</summary>
	private int entryCnt;

	/// <summary>Cache tree for this index; null if the cache tree is not available.</summary>
	private DirCacheTree tree;

	/// <summary>Our active lock (if we hold it); null if we don't have it locked.</summary>
	private LockFile myLock;

	/// <summary>Keep track of whether the index has changed or not</summary>
	private FileSnapshot snapshot;

	/// <summary>index checksum when index was read from disk</summary>
	private byte[] readIndexChecksum;

	/// <summary>index checksum when index was written to disk</summary>
	private byte[] writeIndexChecksum;

	/// <summary>listener to be informed on commit</summary>
	private IIndexChangedListener indexChangedListener;

	/// <summary>Repository containing this index</summary>
	private Repository repository;

	/// <summary>If we read this index from disk, the original format.</summary>
	private DirCache.DirCacheVersion version;

	/// <summary>Whether to skip computing and checking the index checksum</summary>
	private bool skipHash;

	/// <summary>Create a new in-core index representation.</summary>
	/// <param name="indexLocation">location of the index file on disk.</param>
	/// <param name="fs">
	/// the file system abstraction which will be necessary to perform
	///            certain file system operations.
	/// </param>
	/// <remarks>
	/// The new index will be empty. Callers may wish to read from the on disk
	/// file first with <see cref="DirCache.Read"/>.
	/// </remarks>
	public DirCache(File indexLocation, FS fs) {
		liveFile = indexLocation;
		Clear();
	}

	/// <summary>Create a new builder to update this cache.</summary>
	/// <returns>a new builder instance for this cache.</returns>
	/// <remarks>
	/// Callers should add all entries to the builder, then use
	/// <see cref="DirCacheBuilder.Finish"/> to update this
	/// instance.
	/// </remarks>
	public virtual DirCacheBuilder Builder() {
		return new DirCacheBuilder(this, entryCnt + 16);
	}

	/// <summary>Create a new editor to recreate this cache.</summary>
	/// <returns>a new builder instance for this cache.</returns>
	/// <remarks>
	/// Callers should add commands to the editor, then use
	/// <see cref="DirCacheEditor.Finish"/> to update this
	/// instance.
	/// </remarks>
	public virtual DirCacheEditor Editor() {
		return new DirCacheEditor(this, entryCnt + 16);
	}

	internal virtual DirCache.DirCacheVersion Version => version;

	internal virtual void Replace(DirCacheEntry[] e, int cnt) {
		sortedEntries = e;
		entryCnt = cnt;
		tree = null;
	}

	/// <summary>Read the index from disk, if it has changed on disk.</summary>
	/// <exception cref="System.IO.IOException">
	/// the index file is present but could not be read. This
	///             DirCache instance may not be populated correctly.
	/// </exception>
	/// <exception cref="CorruptObjectException">
	/// the index file is using a format or extension that this
	///             library does not support.
	/// </exception>
	/// <remarks>
	/// This method tries to avoid loading the index if it has not changed since
	/// the last time we consulted it. A missing index file will be treated as
	/// though it were present but had no file entries in it.
	/// </remarks>
	public virtual void Read() {
		if (liveFile == null) {
			throw new System.IO.IOException(JGitText.Get().dirCacheDoesNotHaveABackingFile);
		}
		if (!liveFile.Exists()) {
			Clear();
		}
		else if (snapshot == null || snapshot.IsModified(liveFile)) {
			try {
				using (SilentFileInputStream inStream = new SilentFileInputStream(liveFile))
				{
					Clear();
					ReadFrom(inStream);
				}
			}
			catch (System.IO.FileNotFoundException fnfe) {
				if (liveFile.Exists()) {
					// Panic: the index file exists but we can't read it
					throw new IndexReadException(MessageFormat.Format(JGitText.Get().cannotReadIndex, liveFile.GetAbsolutePath(), fnfe));
				}
				// Someone must have deleted it between our exists test
				// and actually opening the path. That's fine, its empty.
				//
				Clear();
			}
			snapshot = FileSnapshot.Save(liveFile);
		}
	}

	/// <summary>Whether the memory state differs from the index file</summary>
	/// <value><c>true</c> if the memory state differs from the index file</value>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual bool IsOutdated {
		get {
			if (liveFile == null || !liveFile.Exists()) {
				return false;
			}
			return snapshot == null || snapshot.IsModified(liveFile);
		}
	}

	/// <summary>Empty this index, removing all entries.</summary>
	public virtual void Clear() {
		snapshot = null;
		sortedEntries = NoEntries;
		entryCnt = 0;
		tree = null;
		readIndexChecksum = NoChecksum;
	}

	private void ReadFrom(InputStream inStream) {
		BufferedInputStream @in = new BufferedInputStream(inStream);
		ReadConfig();
		MessageDigest md = NewMessageDigest();
		// Read the index header and verify we understand it.
		//
		byte[] hdr = new byte[20];
		IO.ReadFully(@in, hdr, 0, 12);
		md.Update(hdr, 0, 12);
		if (!Is_DIRC(hdr)) {
			throw new CorruptObjectException(JGitText.Get().notADIRCFile);
		}
		int versionCode = NB.DecodeInt32(hdr, 4);
		DirCache.DirCacheVersion ver = DirCache.DirCacheVersion.FromInt(versionCode);
		if (ver == null) {
			throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().unknownDIRCVersion, Integer.ValueOf(versionCode)));
		}
		bool extended = false;
		switch (ver.Ordinal()) {
		case 0 /* DIRC_VERSION_MINIMUM */:
			break;
		case 1 /* DIRC_VERSION_EXTENDED */:
		case 2 /* DIRC_VERSION_PATHCOMPRESS */:
			extended = true;
			break;
		default:
			throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().unknownDIRCVersion, ver));
		}
		version = ver;
		entryCnt = NB.DecodeInt32(hdr, 8);
		if (entryCnt < 0) {
			throw new CorruptObjectException(JGitText.Get().DIRCHasTooManyEntries);
		}
		snapshot = FileSnapshot.Save(liveFile);
		Instant smudge = snapshot.LastModifiedInstant();
		// Load the individual file entries.
		//
		int infoLength = DirCacheEntry.GetMaximumInfoLength(extended);
		byte[] infos = new byte[infoLength * entryCnt];
		sortedEntries = new DirCacheEntry[entryCnt];
		MutableInteger infoAt = new MutableInteger();
		for (int i = 0; i < entryCnt; i++) {
			sortedEntries[i] = new DirCacheEntry(infos, infoAt, @in, md, smudge, version, i == 0 ? null : sortedEntries[i - 1]);
		}
		// After the file entries are index extensions, and then a footer.
		//
		for (; ; ) {
			@in.Mark(21);
			IO.ReadFully(@in, hdr, 0, 20);
			if (@in.Read() < 0) {
				// No extensions present; the file ended where we expected.
				//
				break;
			}
			@in.Reset();
			md.Update(hdr, 0, 8);
			IO.SkipFully(@in, 8);
			long sz = NB.DecodeUInt32(hdr, 4);
			switch (NB.DecodeInt32(hdr, 0)) {
			case ExtTree:
				{
					if (Integer.MAX_VALUE < sz) {
						throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().DIRCExtensionIsTooLargeAt, FormatExtensionName(hdr), Long.ValueOf(sz)));
					}
					byte[] raw = new byte[(int)sz];
					IO.ReadFully(@in, raw, 0, raw.Length);
					md.Update(raw, 0, raw.Length);
					tree = new DirCacheTree(raw, new MutableInteger(), null);
					break;
				}
			default:
				if ((sbyte)hdr[0] >= 'A' && (sbyte)hdr[0] <= 'Z') {
					// The extension is optional and is here only as
					// a performance optimization. Since we do not
					// understand it, we can safely skip past it, after
					// we include its data in our checksum.
					//
					SkipOptionalExtension(@in, md, hdr, sz);
				}
				else {
					// The extension is not an optimization and is
					// _required_ to understand this index format.
					// Since we did not trap it above we must abort.
					//
					throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().DIRCExtensionNotSupportedByThisVersion, FormatExtensionName(hdr)));
				}
				break;
			}
		}
		readIndexChecksum = md.Digest();
		if (!(skipHash || Arrays.Equals(readIndexChecksum, hdr) || Arrays.Equals(NullMessageDigest.GetInstance().Digest(), hdr))) {
			throw new CorruptObjectException(JGitText.Get().DIRCChecksumMismatch);
		}
	}

	private void SkipOptionalExtension(InputStream @in, MessageDigest md, byte[] hdr, long sz) {
		byte[] b = new byte[4096];
		while (0 < sz) {
			int n = @in.Read(b, 0, (int)JavaMath.Min(b.Length, sz));
			if (n < 0) {
				throw new System.IO.EndOfStreamException(MessageFormat.Format(JGitText.Get().shortReadOfOptionalDIRCExtensionExpectedAnotherBytes, FormatExtensionName(hdr), Long.ValueOf(sz)));
			}
			md.Update(b, 0, n);
			sz -= n;
		}
	}

	private static string FormatExtensionName(byte[] hdr) {
		return "'" + Strings.New(hdr, 0, 4, StandardCharsets.ISO_8859_1) + "'";
		//$NON-NLS-1$ //$NON-NLS-2$
	}

	private static bool Is_DIRC(byte[] hdr) {
		if (hdr.Length < SigDirc.Length) {
			return false;
		}
		for (int i = 0; i < SigDirc.Length; i++) {
			if (hdr[i] != SigDirc[i]) {
				return false;
			}
		}
		return true;
	}

	/// <summary>Try to establish an update lock on the cache file.</summary>
	/// <returns>
	/// true if the lock is now held by the caller; false if it is held
	///         by someone else.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// the output file could not be created. The caller does not
	///             hold the lock.
	/// </exception>
	public virtual bool Lock() {
		if (liveFile == null) {
			throw new System.IO.IOException(JGitText.Get().dirCacheDoesNotHaveABackingFile);
		}
		LockFile tmp = new LockFile(liveFile);
		if (tmp.Lock()) {
			tmp.SetNeedStatInformation(true);
			myLock = tmp;
			return true;
		}
		return false;
	}

	/// <summary>Write the entry records from memory to disk.</summary>
	/// <exception cref="System.IO.IOException">
	/// the output file could not be created. The caller no longer
	///             holds the lock.
	/// </exception>
	/// <remarks>
	/// <para>
	/// The cache must be locked first by calling <see cref="DirCache.Lock"/> and receiving
	/// true as the return value. Applications are encouraged to lock the index,
	/// then invoke <see cref="DirCache.Read"/> to ensure the in-memory data is current,
	/// prior to updating the in-memory entries.
	/// </para><para>
	/// Once written the lock is closed and must be either committed with
	/// <see cref="DirCache.Commit"/> or rolled back with <see cref="DirCache.Unlock"/>.</para>
	/// </remarks>
	public virtual void Write() {
		LockFile tmp = myLock;
		RequireLocked(tmp);
		try {
			using (OutputStream o = tmp.GetOutputStream())
			using (OutputStream bo = new BufferedOutputStream(o))
			{
				WriteTo(liveFile.GetParentFile(), bo);
			}
		}
		catch (System.IO.IOException err) {
			tmp.Unlock();
			throw err;
		}
		catch (System.Exception err) when (Sharpen.Throwables.IsRuntime(err)) {
			tmp.Unlock();
			throw err;
		}
		catch (System.Exception err) when (Sharpen.Throwables.IsError(err)) {
			tmp.Unlock();
			throw err;
		}
	}

	internal virtual void WriteTo(File dir, OutputStream os) {
		ReadConfig();
		MessageDigest foot = NewMessageDigest();
		DigestOutputStream dos = new DigestOutputStream(os, foot);
		if (version == null || version == DirCache.DirCacheVersion.DircVersionMinimum) {
			version = DirCache.DirCacheVersion.DircVersionMinimum;
			for (int i = 0; i < entryCnt; i++) {
				if (sortedEntries[i].IsExtended) {
					version = DirCache.DirCacheVersion.DircVersionExtended;
					break;
				}
			}
		}
		// Write the header.
		//
		byte[] tmp = new byte[128];
		JavaSystem.Arraycopy(SigDirc, 0, tmp, 0, SigDirc.Length);
		NB.EncodeInt32(tmp, 4, version.VersionCode);
		NB.EncodeInt32(tmp, 8, entryCnt);
		dos.Write(tmp, 0, 12);
		// Write the individual file entries.
		Instant smudge;
		if (myLock != null) {
			// For new files we need to smudge the index entry
			// if they have been modified "now". Ideally we'd
			// want the timestamp when we're done writing the index,
			// so we use the current timestamp as a approximation.
			myLock.CreateCommitSnapshot();
			snapshot = myLock.CommitSnapshot;
			smudge = snapshot.LastModifiedInstant();
		}
		else {
			// Used in unit tests only
			smudge = Instant.EPOCH;
		}
		// Check if tree is non-null here since calling updateSmudgedEntries
		// will automatically build it via creating a DirCacheIterator
		bool writeTree = tree != null;
		if (repository != null && entryCnt > 0) {
			UpdateSmudgedEntries();
		}
		for (int i = 0; i < entryCnt; i++) {
			DirCacheEntry e = sortedEntries[i];
			if (e.MightBeRacilyClean(smudge)) {
				e.SmudgeRacilyClean();
			}
			e.Write(dos, version, i == 0 ? null : sortedEntries[i - 1]);
		}
		if (writeTree) {
			TemporaryBuffer bb = new TemporaryBuffer.LocalFile(dir, 5 << 20);
			try {
				tree.Write(tmp, bb);
				bb.Close();
				NB.EncodeInt32(tmp, 0, ExtTree);
				NB.EncodeInt32(tmp, 4, (int)bb.Length());
				dos.Write(tmp, 0, 8);
				bb.WriteTo(dos, null);
			}
			finally {
				bb.Destroy();
			}
		}
		writeIndexChecksum = foot.Digest();
		os.Write(writeIndexChecksum);
		os.Close();
	}

	private void ReadConfig() {
		if (version == null && this.repository != null) {
			DirCache.DirCacheConfig config = repository.GetConfig().Get<DirCache.DirCacheConfig>(new Config.SectionParserLambda<DirCache.DirCacheConfig>((a0_) => new DirCache.DirCacheConfig(a0_)));
			version = config.IndexVersion;
			skipHash = config.IsSkipHash;
		}
	}

	private MessageDigest NewMessageDigest() {
		if (skipHash) {
			return NullMessageDigest.GetInstance();
		}
		return Constants.NewMessageDigest();
	}

	/// <summary>Commit this change and release the lock.</summary>
	/// <returns>
	/// true if the commit was successful and the file contains the new
	///         data; false if the commit failed and the file remains with the
	///         old data.
	/// </returns>
	/// <exception cref="System.InvalidOperationException">the lock is not held.</exception>
	/// <remarks>If this method fails (returns false) the lock is still released.</remarks>
	public virtual bool Commit() {
		LockFile tmp = myLock;
		RequireLocked(tmp);
		myLock = null;
		if (!tmp.Commit()) {
			return false;
		}
		snapshot = tmp.CommitSnapshot;
		if (indexChangedListener != null && !Arrays.Equals(readIndexChecksum, writeIndexChecksum)) {
			indexChangedListener.OnIndexChanged(new IndexChangedEvent(true));
		}
		return true;
	}

	private void RequireLocked(LockFile tmp) {
		if (liveFile == null) {
			throw new System.InvalidOperationException(JGitText.Get().dirCacheIsNotLocked);
		}
		if (tmp == null) {
			throw new System.InvalidOperationException(MessageFormat.Format(JGitText.Get().dirCacheFileIsNotLocked, liveFile.GetAbsolutePath()));
		}
	}

	/// <summary>Unlock this file and abort this change.</summary>
	/// <remarks>The temporary file (if created) is deleted before returning.</remarks>
	public virtual void Unlock() {
		LockFile tmp = myLock;
		if (tmp != null) {
			myLock = null;
			tmp.Unlock();
		}
	}

	/// <summary>
	/// Locate the position a path's entry is at in the index. For details refer
	/// to #findEntry(byte[], int).
	/// </summary>
	/// <param name="path">the path to search for.</param>
	/// <returns>
	/// if &gt;= 0 then the return value is the position of the entry in
	///         the index; pass to <see cref="DirCache.GetEntry"/> to obtain the entry
	///         information. If &lt; 0 the entry does not exist in the index.
	/// </returns>
	public virtual int FindEntry(string path) {
		byte[] p = Constants.Encode(path);
		return FindEntry(p, p.Length);
	}

	/// <summary>Locate the position a path's entry is at in the index.</summary>
	/// <param name="p">the byte array starting with the path to search for.</param>
	/// <param name="pLen">the length of the path in bytes</param>
	/// <returns>
	/// if &gt;= 0 then the return value is the position of the entry in
	///         the index; pass to <see cref="DirCache.GetEntry"/> to obtain the entry
	///         information. If &lt; 0 the entry does not exist in the index.
	/// </returns>
	/// <remarks>
	/// <para>
	/// If there is at least one entry in the index for this path the position of
	/// the lowest stage is returned. Subsequent stages can be identified by
	/// testing consecutive entries until the path differs.
	/// </para><para>
	/// If no path matches the entry -(position+1) is returned, where position is
	/// the location it would have gone within the index.</para>
	/// </remarks>
	public virtual int FindEntry(byte[] p, int pLen) {
		return FindEntry(0, p, pLen);
	}

	internal virtual int FindEntry(int low, byte[] p, int pLen) {
		int high = entryCnt;
		while (low < high) {
			int mid = (low + high) >>> 1;
			int cmp = Cmp(p, pLen, sortedEntries[mid]);
			if (cmp < 0) {
				high = mid;
			}
			else if (cmp == 0) {
				while (mid > 0 && Cmp(p, pLen, sortedEntries[mid - 1]) == 0) {
					mid--;
				}
				return mid;
			}
			else {
				low = mid + 1;
			}
		}
		return -(low + 1);
	}

	/// <summary>Determine the next index position past all entries with the same name.</summary>
	/// <param name="position">entry position of the path that should be skipped.</param>
	/// <returns>position of the next entry whose path is after the input.</returns>
	/// <remarks>
	/// As index entries are sorted by path name, then stage number, this method
	/// advances the supplied position to the first position in the index whose
	/// path name does not match the path name of the supplied position's entry.
	/// </remarks>
	public virtual int NextEntry(int position) {
		DirCacheEntry last = sortedEntries[position];
		int nextIdx = position + 1;
		while (nextIdx < entryCnt) {
			DirCacheEntry next = sortedEntries[nextIdx];
			if (Cmp(last, next) != 0) {
				break;
			}
			last = next;
			nextIdx++;
		}
		return nextIdx;
	}

	internal virtual int NextEntry(byte[] p, int pLen, int nextIdx) {
		while (nextIdx < entryCnt) {
			DirCacheEntry next = sortedEntries[nextIdx];
			if (!DirCacheTree.Peq(p, next.path, pLen)) {
				break;
			}
			nextIdx++;
		}
		return nextIdx;
	}

	/// <summary>Total number of file entries stored in the index.</summary>
	/// <value>number of entries available.</value>
	/// <seealso cref="DirCache.GetEntry"/>
	/// <remarks>
	/// <para>
	/// This count includes unmerged stages for a file entry if the file is
	/// currently conflicted in a merge. This means the total number of entries
	/// in the index may be up to 3 times larger than the number of files in the
	/// working directory.
	/// </para><para>
	/// Note that this value counts only files.</para>
	/// </remarks>
	public virtual int EntryCount => entryCnt;

	/// <summary>Get a specific entry.</summary>
	/// <param name="i">position of the entry to get.</param>
	/// <returns>the entry at position <c>i</c>.</returns>
	public virtual DirCacheEntry GetEntry(int i) {
		return sortedEntries[i];
	}

	/// <summary>Get a specific entry.</summary>
	/// <param name="path">the path to search for.</param>
	/// <returns>the entry for the given <c>path</c>.</returns>
	public virtual DirCacheEntry GetEntry(string path) {
		int i = FindEntry(path);
		return i < 0 ? null : sortedEntries[i];
	}

	/// <summary>Recursively get all entries within a subtree.</summary>
	/// <param name="path">the subtree path to get all entries within.</param>
	/// <returns>all entries recursively contained within the subtree.</returns>
	public virtual DirCacheEntry[] GetEntriesWithin(string path) {
		if (path.Length == 0) {
			DirCacheEntry[] r = new DirCacheEntry[entryCnt];
			JavaSystem.Arraycopy(sortedEntries, 0, r, 0, entryCnt);
			return r;
		}
		if (!path.EndsWithOrdinal("/")) {
			path += "/";
		}
		//$NON-NLS-1$
		byte[] p = Constants.Encode(path);
		int pLen = p.Length;
		int eIdx = FindEntry(p, pLen);
		if (eIdx < 0) {
			eIdx = -(eIdx + 1);
		}
		int lastIdx = NextEntry(p, pLen, eIdx);
		DirCacheEntry[] r_1 = new DirCacheEntry[lastIdx - eIdx];
		JavaSystem.Arraycopy(sortedEntries, eIdx, r_1, 0, r_1.Length);
		return r_1;
	}

	internal virtual void ToArray(int i, DirCacheEntry[] dst, int off, int cnt) {
		JavaSystem.Arraycopy(sortedEntries, i, dst, off, cnt);
	}

	/// <summary>Obtain (or build) the current cache tree structure.</summary>
	/// <param name="build">
	/// if true and the cache tree is not present in the index it will
	///            be generated and returned to the caller.
	/// </param>
	/// <returns>
	/// the cache tree; null if there is no current cache tree available
	///         and <c>build</c> was false.
	/// </returns>
	/// <remarks>
	/// This method can optionally recreate the cache tree, without flushing the
	/// tree objects themselves to disk.
	/// </remarks>
	public virtual DirCacheTree GetCacheTree(bool build) {
		if (build) {
			if (tree == null) {
				tree = new DirCacheTree();
			}
			tree.Validate(sortedEntries, entryCnt, 0, 0);
		}
		return tree;
	}

	/// <summary>Write all index trees to the object store, returning the root tree.</summary>
	/// <param name="ow">
	/// the writer to use when serializing to the store. The caller is
	///            responsible for flushing the inserter before trying to use the
	///            returned tree identity.
	/// </param>
	/// <returns>identity for the root tree.</returns>
	/// <exception cref="UnmergedPathException">
	/// one or more paths contain higher-order stages (stage &gt; 0),
	///             which cannot be stored in a tree object.
	/// </exception>
	/// <exception cref="System.InvalidOperationException">
	/// one or more paths contain an invalid mode which should never
	///             appear in a tree object.
	/// </exception>
	/// <exception cref="System.IO.IOException">an unexpected error occurred writing to the object store.</exception>
	public virtual ObjectId WriteTree(ObjectInserter ow) {
		return GetCacheTree(true).WriteTree(sortedEntries, 0, 0, ow);
	}

	/// <summary>Tells whether this index contains unmerged paths.</summary>
	/// <returns>
	/// <c>true</c> if this index contains unmerged paths. Means: at
	///         least one entry is of a stage different from 0. <c>false</c>
	///         will be returned if all entries are of stage 0.
	/// </returns>
	public virtual bool HasUnmergedPaths() {
		for (int i = 0; i < entryCnt; i++) {
			if (sortedEntries[i].Stage > 0) {
				return true;
			}
		}
		return false;
	}

	private void RegisterIndexChangedListener(IIndexChangedListener listener) {
		this.indexChangedListener = listener;
	}

	/// <summary>Update any smudged entries with information from the working tree.</summary>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private void UpdateSmudgedEntries() {
		List<string> paths = new ArrayList<string>(128);
		using (TreeWalk walk = new TreeWalk(repository))
		{
			walk.SetOperationType(TreeWalk.OperationType.CheckinOp);
			for (int i = 0; i < entryCnt; i++) {
				if (sortedEntries[i].IsSmudged()) {
					paths.Add(sortedEntries[i].PathString);
				}
			}
			if (paths.IsEmpty()) {
				return;
			}
			walk.Filter = PathFilterGroup.CreateFromStrings(paths);
			DirCacheIterator iIter = new DirCacheIterator(this);
			FileTreeIterator fIter = new FileTreeIterator(repository);
			walk.AddTree(iIter);
			walk.AddTree(fIter);
			fIter.SetDirCacheIterator(walk, 0);
			walk.IsRecursive = true;
			while (walk.Next()) {
				iIter = walk.GetTree<DirCacheIterator>(0, typeof(DirCacheIterator));
				if (iIter == null) {
					continue;
				}
				fIter = walk.GetTree<FileTreeIterator>(1, typeof(FileTreeIterator));
				if (fIter == null) {
					continue;
				}
				DirCacheEntry entry = iIter.DirCacheEntry;
				if (entry.IsSmudged() && iIter.IdEqual(fIter)) {
					entry.SetLength(fIter.EntryLength);
					entry.SetLastModified(fIter.EntryLastModifiedInstant);
				}
			}
		}
	}

	/// <summary>DirCache versions</summary>
	public class DirCacheVersion : Sharpen.Enum, Config.IConfigEnum {
		/// <summary>Minimum index version on-disk format that we support.</summary>
		[Sharpen.JavaName("DIRC_VERSION_MINIMUM")] public static readonly DirCacheVersion DircVersionMinimum = (DirCacheVersion)new DirCacheVersion(2).Init("DIRC_VERSION_MINIMUM", 0);

		/// <summary>Version 3 supports extended flags.</summary>
		[Sharpen.JavaName("DIRC_VERSION_EXTENDED")] public static readonly DirCacheVersion DircVersionExtended = (DirCacheVersion)new DirCacheVersion(3).Init("DIRC_VERSION_EXTENDED", 1);

		/// <summary>
		/// Version 4 adds very simple "path compression": it strips out the
		/// common prefix between the last entry written and the current entry.
		/// Instead of writing two entries with paths "foo/bar/baz/a.txt" and
		/// "foo/bar/baz/b.txt" it only writes "b.txt" for the second entry.
		/// </summary>
		/// <remarks>It is also not padded.</remarks>
		[Sharpen.JavaName("DIRC_VERSION_PATHCOMPRESS")] public static readonly DirCacheVersion DircVersionPathcompress = (DirCacheVersion)new DirCacheVersion(4).Init("DIRC_VERSION_PATHCOMPRESS", 2);

		private static readonly DirCacheVersion[] values_ = { DircVersionMinimum, DircVersionExtended, DircVersionPathcompress };

		public static DirCacheVersion[] Values() {
			return (DirCacheVersion[])values_.Clone();
		}

		public static DirCacheVersion ValueOf(string name) {
			return (DirCacheVersion)Sharpen.Enum.ValueOf(typeof(DirCacheVersion), name);
		}

		internal readonly int version;

		internal DirCacheVersion(int versionCode) {
			this.version = versionCode;
		}

		/// <summary>The version code for this version</summary>
		/// <value>the version code for this version</value>
		public virtual int VersionCode => version;

		public virtual string ToConfigValue() {
			return Integer.ToString(version);
		}

		public virtual bool MatchConfigValue(string @in) {
			try {
				return version == Integer.ParseInt(@in);
			}
			catch (NumberFormatException e) {
				return false;
			}
		}

		/// <summary>Create DirCacheVersion from integer value of the version code.</summary>
		/// <param name="val">integer value of the version code.</param>
		/// <returns>the DirCacheVersion instance of the version code.</returns>
		public static DirCache.DirCacheVersion FromInt(int val) {
			foreach (DirCache.DirCacheVersion v in Values()) {
				if (val == v.VersionCode) {
					return v;
				}
			}
			return null;
		}
	}

	internal class DirCacheConfig {
		internal readonly DirCache.DirCacheVersion indexVersion;

		internal readonly bool skipHash;

		public DirCacheConfig(Config cfg) {
			bool manyFiles = cfg.GetBoolean(ConfigConstants.ConfigFeatureSection, ConfigConstants.ConfigKeyManyfiles, false);
			indexVersion = cfg.GetEnum<DirCache.DirCacheVersion>(ConfigConstants.ConfigIndexSection, null, ConfigConstants.ConfigKeyVersion, manyFiles ? DirCache.DirCacheVersion.DircVersionPathcompress : DirCache.DirCacheVersion.DircVersionExtended);
			skipHash = cfg.GetBoolean(ConfigConstants.ConfigIndexSection, ConfigConstants.ConfigKeySkiphash, false);
		}

		public virtual DirCache.DirCacheVersion IndexVersion => indexVersion;

		public virtual bool IsSkipHash => skipHash;
	}
}
