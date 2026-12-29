/*
 * Copyright (C) 2008, 2009, Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2010, Matthias Sohn <matthias.sohn@sap.com>
 * Copyright (C) 2010, 2020, Christian Halstrick <christian.halstrick@sap.com> and others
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
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using FileMode = NGit.FileMode;
using IO = NGit.Util.IO;
using JGitText = NGit.Internal.JGitText;
using MutableInteger = NGit.Util.MutableInteger;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;
using SystemReader = NGit.Util.SystemReader;

/*
 * A single file (or stage of a file) in a
 * {@link org.eclipse.jgit.dircache.DirCache}.
 * <p>
 * An entry represents exactly one stage of a file. If a file path is unmerged
 * then multiple DirCacheEntry instances may appear for the same path name.
 */
public class DirCacheEntry {
	private static readonly byte[] nullpad = new byte[8];

	/* The standard (fully merged) stage for an entry. */
	public const int STAGE_0 = 0;

	/* The base tree revision for an entry. */
	public const int STAGE_1 = 1;

	/* The first tree revision (usually called "ours"). */
	public const int STAGE_2 = 2;

	/* The second tree revision (usually called "theirs"). */
	public const int STAGE_3 = 3;

	private const int P_CTIME = 0;

	// private static final int P_CTIME_NSEC = 4;
	private const int P_MTIME = 8;

	// private static final int P_MTIME_NSEC = 12;
	// private static final int P_DEV = 16;
	// private static final int P_INO = 20;
	private const int P_MODE = 24;

	// private static final int P_UID = 28;
	// private static final int P_GID = 32;
	private const int P_SIZE = 36;

	private const int P_OBJECTID = 40;

	private const int P_FLAGS = 60;

	private const int P_FLAGS2 = 62;

	/* Mask applied to data in {@link #P_FLAGS} to get the name length. */
	private const int NAME_MASK = 0xfff;

	private const int INTENT_TO_ADD = 0x20000000;

	private const int SKIP_WORKTREE = 0x40000000;

	private const int EXTENDED_FLAGS = (INTENT_TO_ADD | SKIP_WORKTREE);

	private const int INFO_LEN = 62;

	private const int INFO_LEN_EXTENDED = 64;

	private const int EXTENDED = 0x40;

	private const int ASSUME_VALID = 0x80;

	/* In-core flag signaling that the entry should be considered as modified. */
	private const int UPDATE_NEEDED = 0x1;

	/* (Possibly shared) header information storage. */
	private readonly byte[] info;

	/* First location within {@link #info} where our header starts. */
	private readonly int infoOffset;

	/* Our encoded path name, from the root of the repository. */
	internal readonly byte[] path;

	/* Flags which are never stored to disk. */
	private byte inCoreFlags;

	internal DirCacheEntry(byte[] sharedInfo, MutableInteger infoAt, InputStream @in, MessageDigest md, Instant smudge, DirCache.DirCacheVersion version, DirCacheEntry previous) {
		info = sharedInfo;
		infoOffset = infoAt.value;
		IO.ReadFully(@in, info, infoOffset, INFO_LEN);
		int len;
		if (IsExtended()) {
			len = INFO_LEN_EXTENDED;
			IO.ReadFully(@in, info, infoOffset + INFO_LEN, INFO_LEN_EXTENDED - INFO_LEN);
			if ((GetExtendedFlags() & ~EXTENDED_FLAGS) != 0) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().DIRCUnrecognizedExtendedFlags, Strings.ValueOf(GetExtendedFlags())));
			}
		}
		else {
			len = INFO_LEN;
		}
		infoAt.value += len;
		md.Update(info, infoOffset, len);
		int toRemove = 0;
		if (version == DirCache.DirCacheVersion.DIRC_VERSION_PATHCOMPRESS) {
			// Read variable int and update digest
			int b = @in.Read();
			md.Update((byte)b);
			toRemove = b & 0x7F;
			while ((b & 0x80) != 0) {
				toRemove++;
				b = @in.Read();
				md.Update((byte)b);
				toRemove = (toRemove << 7) | (b & 0x7F);
			}
			if (toRemove < 0 || (previous != null && toRemove > previous.path.Length)) {
				if (previous == null) {
					throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().DIRCCorruptLengthFirst, Integer.ValueOf(toRemove)));
				}
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().DIRCCorruptLength, Integer.ValueOf(toRemove), previous.GetPathString()));
			}
		}
		int pathLen = NB.DecodeUInt16(info, infoOffset + P_FLAGS) & NAME_MASK;
		int skipped = 0;
		if (pathLen < NAME_MASK) {
			path = new byte[pathLen];
			if (version == DirCache.DirCacheVersion.DIRC_VERSION_PATHCOMPRESS && previous != null) {
				JavaSystem.Arraycopy(previous.path, 0, path, 0, previous.path.Length - toRemove);
				IO.ReadFully(@in, path, previous.path.Length - toRemove, pathLen - (previous.path.Length - toRemove));
				md.Update(path, previous.path.Length - toRemove, pathLen - (previous.path.Length - toRemove));
				pathLen = pathLen - (previous.path.Length - toRemove);
			}
			else {
				IO.ReadFully(@in, path, 0, pathLen);
				md.Update(path, 0, pathLen);
			}
		}
		else if (version != DirCache.DirCacheVersion.DIRC_VERSION_PATHCOMPRESS || previous == null || toRemove == previous.path.Length) {
			ByteArrayOutputStream tmp = new ByteArrayOutputStream();
			byte[] buf = new byte[NAME_MASK];
			IO.ReadFully(@in, buf, 0, NAME_MASK);
			tmp.Write(buf);
			ReadNulTerminatedString(@in, tmp);
			path = tmp.ToByteArray();
			pathLen = path.Length;
			md.Update(path, 0, pathLen);
			skipped = 1;
			// we already skipped 1 '\0' in readNulTerminatedString
			md.Update(unchecked((byte)(0)));
		}
		else {
			ByteArrayOutputStream tmp = new ByteArrayOutputStream();
			tmp.Write(previous.path, 0, previous.path.Length - toRemove);
			pathLen = ReadNulTerminatedString(@in, tmp);
			path = tmp.ToByteArray();
			md.Update(path, previous.path.Length - toRemove, pathLen);
			skipped = 1;
			// we already skipped 1 '\0' in readNulTerminatedString
			md.Update(unchecked((byte)(0)));
		}
		try {
			CheckPath(path);
		}
		catch (InvalidPathException e) {
			CorruptObjectException p = new CorruptObjectException(e.Message);
			if (e.GetCause() != null) {
				p.InitCause(e.GetCause());
			}
			throw p;
		}
		if (version == DirCache.DirCacheVersion.DIRC_VERSION_PATHCOMPRESS) {
			if (skipped == 0) {
				int b = @in.Read();
				if (b < 0) {
					throw new System.IO.EndOfStreamException(JGitText.Get().shortReadOfBlock);
				}
				md.Update((byte)b);
			}
		}
		else {
			// Index records are padded out to the next 8 byte alignment
			// for historical reasons related to how C Git read the files.
			//
			int actLen = len + pathLen;
			int expLen = (actLen + 8) & ~7;
			int padLen = expLen - actLen - skipped;
			if (padLen > 0) {
				IO.SkipFully(@in, padLen);
				md.Update(nullpad, 0, padLen);
			}
		}
		if (MightBeRacilyClean(smudge)) {
			SmudgeRacilyClean();
		}
	}

	/*
	 * Create an empty entry at stage 0.
	 *
	 * @param newPath
	 *            name of the cache entry.
	 * @throws java.lang.IllegalArgumentException
	 *             If the path starts or ends with "/", or contains "//" either
	 *             "\0". These sequences are not permitted in a git tree object
	 *             or DirCache file.
	 */
	public DirCacheEntry(string newPath) : this(Constants.Encode(newPath), STAGE_0) {
	}

	/*
	 * Create an empty entry at the specified stage.
	 *
	 * @param newPath
	 *            name of the cache entry.
	 * @param stage
	 *            the stage index of the new entry.
	 * @throws java.lang.IllegalArgumentException
	 *             If the path starts or ends with "/", or contains "//" either
	 *             "\0". These sequences are not permitted in a git tree object
	 *             or DirCache file.  Or if {@code stage} is outside of the
	 *             range 0..3, inclusive.
	 */
	public DirCacheEntry(string newPath, int stage) : this(Constants.Encode(newPath), stage) {
	}

	/*
	 * Create an empty entry at stage 0.
	 *
	 * @param newPath
	 *            name of the cache entry, in the standard encoding.
	 * @throws java.lang.IllegalArgumentException
	 *             If the path starts or ends with "/", or contains "//" either
	 *             "\0". These sequences are not permitted in a git tree object
	 *             or DirCache file.
	 */
	public DirCacheEntry(byte[] newPath) : this(newPath, STAGE_0) {
	}

	/*
	 * Create an empty entry at the specified stage.
	 *
	 * @param path
	 *            name of the cache entry, in the standard encoding.
	 * @param stage
	 *            the stage index of the new entry.
	 * @throws java.lang.IllegalArgumentException
	 *             If the path starts or ends with "/", or contains "//" either
	 *             "\0". These sequences are not permitted in a git tree object
	 *             or DirCache file.  Or if {@code stage} is outside of the
	 *             range 0..3, inclusive.
	 */
	public DirCacheEntry(byte[] path, int stage) {
		CheckPath(path);
		if (stage < 0 || 3 < stage) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidStageForPath, stage, ToString(path)));
		}
		info = new byte[INFO_LEN];
		infoOffset = 0;
		this.path = path;
		int flags = ((stage & 0x3) << 12);
		if (path.Length < NAME_MASK) {
			flags |= path.Length;
		}
		else {
			flags |= NAME_MASK;
		}
		NB.EncodeInt16(info, infoOffset + P_FLAGS, flags);
	}

	/*
	 * Duplicate DirCacheEntry with same path and copied info.
	 * <p>
	 * The same path buffer is reused (avoiding copying), however a new info
	 * buffer is created and its contents are copied.
	 *
	 * @param src
	 *            entry to clone.
	 * @since 4.2
	 */
	public DirCacheEntry(DirCacheEntry src) {
		path = src.path;
		info = new byte[INFO_LEN];
		infoOffset = 0;
		JavaSystem.Arraycopy(src.info, src.infoOffset, info, 0, INFO_LEN);
	}

	private DirCacheEntry(byte[] path, byte[] info) {
		this.path = path;
		this.info = info;
		infoOffset = 0;
	}

	private int ReadNulTerminatedString(InputStream @in, OutputStream @out) {
		int n = 0;
		for (; ; ) {
			int c = @in.Read();
			if (c < 0) {
				throw new System.IO.EndOfStreamException(JGitText.Get().shortReadOfBlock);
			}
			if (c == 0) {
				break;
			}
			@out.Write(c);
			n++;
		}
		return n;
	}

	internal virtual void Write(OutputStream os, DirCache.DirCacheVersion version, DirCacheEntry previous) {
		int len = IsExtended() ? INFO_LEN_EXTENDED : INFO_LEN;
		if (version != DirCache.DirCacheVersion.DIRC_VERSION_PATHCOMPRESS) {
			os.Write(info, infoOffset, len);
			os.Write(path, 0, path.Length);
			// Index records are padded out to the next 8 byte alignment
			// for historical reasons related to how C Git read the files.
			//
			int entryLen = len + path.Length;
			int expLen = (entryLen + 8) & ~7;
			if (entryLen != expLen) {
				os.Write(nullpad, 0, expLen - entryLen);
			}
		}
		else {
			int pathCommon = 0;
			int toRemove;
			if (previous != null) {
				// Figure out common prefix
				int pathLen = JavaMath.Min(path.Length, previous.path.Length);
				while (pathCommon < pathLen && path[pathCommon] == previous.path[pathCommon]) {
					pathCommon++;
				}
				toRemove = previous.path.Length - pathCommon;
			}
			else {
				toRemove = 0;
			}
			byte[] tmp = new byte[16];
			int n = tmp.Length;
			tmp[--n] = (byte)(toRemove & 0x7F);
			while ((toRemove >>>= 7) != 0) {
				tmp[--n] = (byte)(0x80 | (--toRemove & 0x7F));
			}
			os.Write(info, infoOffset, len);
			os.Write(tmp, n, tmp.Length - n);
			os.Write(path, pathCommon, path.Length - pathCommon);
			os.Write(0);
		}
	}

	/*
	 * Create an entry that says only that a file will be added.
	 *
	 * @param path
	 *            path of the file
	 * @return the entry, with the id of an empty blob
	 */
	public static DirCacheEntry CreateIntentToAdd(string path) {
		DirCacheEntry entry = new DirCacheEntry(path);
		byte[] info = new byte[INFO_LEN_EXTENDED];
		JavaSystem.Arraycopy(entry.info, 0, info, 0, INFO_LEN);
		info[P_FLAGS] |= unchecked((byte)EXTENDED);
		NB.EncodeInt16(info, P_FLAGS2, INTENT_TO_ADD >>> 16);
		DirCacheEntry result = new DirCacheEntry(entry.path, info);
		result.SetFileMode(FileMode.REGULAR_FILE);
		result.SetObjectId(Constants.EMPTY_BLOB_ID);
		return result;
	}

	/*
	 * Is it possible for this entry to be accidentally assumed clean?
	 * <p>
	 * The "racy git" problem happens when a work file can be updated faster
	 * than the filesystem records file modification timestamps. It is possible
	 * for an application to edit a work file, update the index, then edit it
	 * again before the filesystem will give the work file a new modification
	 * timestamp. This method tests to see if file was written out at the same
	 * time as the index.
	 *
	 * @param smudge
	 *            index's last modified time.
	 * @return true if extra careful checks should be used.
	 * @since 5.1.9
	 */
	public bool MightBeRacilyClean(Instant smudge) {
		// If the index has a modification time then it came from disk
		// and was not generated from scratch in memory. In such cases
		// the entry is 'racily clean' if the entry's cached modification
		// time is equal to or later than the index modification time. In
		// such cases the work file is too close to the index to tell if
		// it is clean or not based on the modification time alone.
		//
		int @base = infoOffset + P_MTIME;
		int entryMtimeSec = NB.DecodeInt32(info, @base);
		int smudgeSec = (int)smudge.GetEpochSecond();
		if (smudgeSec != 0) {
			if (smudgeSec < entryMtimeSec) {
				return true;
			}
			else if (smudgeSec == entryMtimeSec) {
				return smudge.GetNano() <= NB.DecodeInt32(info, @base + 4);
			}
		}
		return false;
	}

	/*
	 * Force this entry to no longer match its working tree file.
	 * <p>
	 * This avoids the "racy git" problem by making this index entry no longer
	 * match the file in the working directory. Later git will be forced to
	 * compare the file content to ensure the file matches the working tree.
	 */
	public void SmudgeRacilyClean() {
		// To mark an entry racily clean we set its length to 0 (like native git
		// does). Entries which are not racily clean and have zero length can be
		// distinguished from racily clean entries by checking P_OBJECTID
		// against the SHA1 of empty content. When length is 0 and P_OBJECTID is
		// different from SHA1 of empty content we know the entry is marked
		// racily clean
		int @base = infoOffset + P_SIZE;
		Arrays.Fill(info, @base, @base + 4, unchecked((byte)(0)));
	}

	/*
	 * Check whether this entry has been smudged or not
	 * <p>
	 * If a blob has length 0 we know its id, see
	 * {@link org.eclipse.jgit.lib.Constants#EMPTY_BLOB_ID}. If an entry has
	 * length 0 and an ID different from the one for empty blob we know this
	 * entry was smudged.
	 *
	 * @return <code>true</code> if the entry is smudged, <code>false</code>
	 *         otherwise
	 */
	public bool IsSmudged() {
		int @base = infoOffset + P_OBJECTID;
		return (GetLength() == 0) && !FileMode.GITLINK.Equals(GetFileMode()) && (Constants.EMPTY_BLOB_ID.CompareTo(info, @base) != 0);
	}

	internal byte[] IdBuffer() {
		return info;
	}

	internal int IdOffset() {
		return infoOffset + P_OBJECTID;
	}

	/*
	 * Is this entry always thought to be unmodified?
	 * <p>
	 * Most entries in the index do not have this flag set. Users may however
	 * set them on if the file system stat() costs are too high on this working
	 * directory, such as on NFS or SMB volumes.
	 *
	 * @return true if we must assume the entry is unmodified.
	 */
	public virtual bool IsAssumeValid() {
		return (info[infoOffset + P_FLAGS] & ASSUME_VALID) != 0;
	}

	/*
	 * Set the assume valid flag for this entry,
	 *
	 * @param assume
	 *            true to ignore apparent modifications; false to look at last
	 *            modified to detect file modifications.
	 */
	public virtual void SetAssumeValid(bool assume) {
		if (assume) {
			info[infoOffset + P_FLAGS] |= unchecked((byte)ASSUME_VALID);
		}
		else {
			info[infoOffset + P_FLAGS] &= unchecked((byte)(~ASSUME_VALID));
		}
	}

	/*
	 * Whether this entry should be checked for changes
	 *
	 * @return {@code true} if this entry should be checked for changes
	 */
	public virtual bool IsUpdateNeeded() {
		return (inCoreFlags & UPDATE_NEEDED) != 0;
	}

	/*
	 * Set whether this entry must be checked for changes
	 *
	 * @param updateNeeded
	 *            whether this entry must be checked for changes
	 */
	public virtual void SetUpdateNeeded(bool updateNeeded) {
		if (updateNeeded) {
			inCoreFlags |= unchecked((byte)UPDATE_NEEDED);
		}
		else {
			inCoreFlags &= unchecked((byte)(~UPDATE_NEEDED));
		}
	}

	/*
	 * Get the stage of this entry.
	 * <p>
	 * Entries have one of 4 possible stages: 0-3.
	 *
	 * @return the stage of this entry.
	 */
	public virtual int GetStage() {
		return ((sbyte)info[infoOffset + P_FLAGS] >>> 4) & 0x3;
	}

	/*
	 * Sets the stage of an entry.
	 *
	 * @param stage
	 *            to set, in the range [0..3]
	 * @throws IllegalArgumentException
	 *             if the stage is outside the range [0..3]
	 * @since 5.10
	 */
	public virtual void SetStage(int stage) {
		if ((stage & ~0x3) != 0) {
			throw new System.ArgumentException("Invalid stage, must be in range [0..3]");
			//$NON-NLS-1$
		}
		byte flags = info[infoOffset + P_FLAGS];
		info[infoOffset + P_FLAGS] = (byte)((flags & 0xCF) | (stage << 4));
	}

	/*
	 * Returns whether this entry should be skipped from the working tree.
	 *
	 * @return true if this entry should be skipepd.
	 */
	public virtual bool IsSkipWorkTree() {
		return (GetExtendedFlags() & SKIP_WORKTREE) != 0;
	}

	/*
	 * Returns whether this entry is intent to be added to the Index.
	 *
	 * @return true if this entry is intent to add.
	 */
	public virtual bool IsIntentToAdd() {
		return (GetExtendedFlags() & INTENT_TO_ADD) != 0;
	}

	/*
	 * Returns whether this entry is in the fully-merged stage (0).
	 *
	 * @return true if this entry is merged
	 * @since 2.2
	 */
	public virtual bool IsMerged() {
		return GetStage() == STAGE_0;
	}

	/*
	 * Obtain the raw {@link org.eclipse.jgit.lib.FileMode} bits for this entry.
	 *
	 * @return mode bits for the entry.
	 * @see FileMode#fromBits(int)
	 */
	public virtual int GetRawMode() {
		return NB.DecodeInt32(info, infoOffset + P_MODE);
	}

	/*
	 * Obtain the {@link org.eclipse.jgit.lib.FileMode} for this entry.
	 *
	 * @return the file mode singleton for this entry.
	 */
	public virtual FileMode GetFileMode() {
		return FileMode.FromBits(GetRawMode());
	}

	/*
	 * Set the file mode for this entry.
	 *
	 * @param mode
	 *            the new mode constant.
	 * @throws java.lang.IllegalArgumentException
	 *             If {@code mode} is
	 *             {@link org.eclipse.jgit.lib.FileMode#MISSING},
	 *             {@link org.eclipse.jgit.lib.FileMode#TREE}, or any other type
	 *             code not permitted in a tree object.
	 */
	public virtual void SetFileMode(FileMode mode) {
		switch (mode.GetBits() & FileMode.TYPE_MASK) {
		case FileMode.TYPE_MISSING:
		case FileMode.TYPE_TREE:
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidModeForPath, mode, GetPathString()));
		}
		NB.EncodeInt32(info, infoOffset + P_MODE, mode.GetBits());
	}

	internal virtual void SetFileMode(int mode) {
		NB.EncodeInt32(info, infoOffset + P_MODE, mode);
	}

	/*
	 * Get the cached creation time of this file, in milliseconds.
	 *
	 * @return cached creation time of this file, in milliseconds since the
	 *         Java epoch (midnight Jan 1, 1970 UTC).
	 */
	public virtual long GetCreationTime() {
		return DecodeTS(P_CTIME);
	}

	/*
	 * Set the cached creation time of this file, using milliseconds.
	 *
	 * @param when
	 *            new cached creation time of the file, in milliseconds.
	 */
	public virtual void SetCreationTime(long when) {
		EncodeTS(P_CTIME, when);
	}

	/*
	 * Get the cached last modification date of this file.
	 * <p>
	 * One of the indicators that the file has been modified by an application
	 * changing the working tree is if the last modification time for the file
	 * differs from the time stored in this entry.
	 *
	 * @return last modification time of this file.
	 * @since 5.1.9
	 */
	public virtual Instant GetLastModifiedInstant() {
		return DecodeTSInstant(P_MTIME);
	}

	/*
	 * Set the cached last modification date of this file.
	 *
	 * @param when
	 *            new cached modification date of the file.
	 * @since 5.1.9
	 */
	public virtual void SetLastModified(Instant when) {
		EncodeTS(P_MTIME, when);
	}

	/*
	 * Get the cached size (mod 4 GB) (in bytes) of this file.
	 * <p>
	 * One of the indicators that the file has been modified by an application
	 * changing the working tree is if the size of the file (in bytes) differs
	 * from the size stored in this entry.
	 * <p>
	 * Note that this is the length of the file in the working directory, which
	 * may differ from the size of the decompressed blob if work tree filters
	 * are being used, such as LF&lt;-&gt;CRLF conversion.
	 * <p>
	 * Note also that for very large files, this is the size of the on-disk file
	 * truncated to 32 bits, i.e. modulo 4294967296. If that value is larger
	 * than 2GB, it will appear negative.
	 *
	 * @return cached size of the working directory file, in bytes.
	 */
	public virtual int GetLength() {
		return NB.DecodeInt32(info, infoOffset + P_SIZE);
	}

	/*
	 * Set the cached size (in bytes) of this file.
	 *
	 * @param sz
	 *            new cached size of the file, as bytes. If the file is larger
	 *            than 2G, cast it to (int) before calling this method.
	 */
	public virtual void SetLength(int sz) {
		NB.EncodeInt32(info, infoOffset + P_SIZE, sz);
	}

	/*
	 * Set the cached size (in bytes) of this file.
	 *
	 * @param sz
	 *            new cached size of the file, as bytes.
	 */
	public virtual void SetLength(long sz) {
		SetLength((int)sz);
	}

	/*
	 * Obtain the ObjectId for the entry.
	 * <p>
	 * Using this method to compare ObjectId values between entries is
	 * inefficient as it causes memory allocation.
	 *
	 * @return object identifier for the entry.
	 */
	public virtual ObjectId GetObjectId() {
		return ObjectId.FromRaw(IdBuffer(), IdOffset());
	}

	/*
	 * Set the ObjectId for the entry.
	 *
	 * @param id
	 *            new object identifier for the entry. May be
	 *            {@link org.eclipse.jgit.lib.ObjectId#zeroId()} to remove the
	 *            current identifier.
	 */
	public virtual void SetObjectId(AnyObjectId id) {
		id.CopyRawTo(IdBuffer(), IdOffset());
	}

	/*
	 * Set the ObjectId for the entry from the raw binary representation.
	 *
	 * @param bs
	 *            the raw byte buffer to read from. At least 20 bytes after p
	 *            must be available within this byte array.
	 * @param p
	 *            position to read the first byte of data from.
	 */
	public virtual void SetObjectIdFromRaw(byte[] bs, int p) {
		int n = Constants.OBJECT_ID_LENGTH;
		JavaSystem.Arraycopy(bs, p, IdBuffer(), IdOffset(), n);
	}

	/*
	 * Get the entry's complete path.
	 * <p>
	 * This method is not very efficient and is primarily meant for debugging
	 * and final output generation. Applications should try to avoid calling it,
	 * and if invoked do so only once per interesting entry, where the name is
	 * absolutely required for correct function.
	 *
	 * @return complete path of the entry, from the root of the repository. If
	 *         the entry is in a subtree there will be at least one '/' in the
	 *         returned string.
	 */
	public virtual string GetPathString() {
		return ToString(path);
	}

	/*
	 * Get a copy of the entry's raw path bytes.
	 *
	 * @return raw path bytes.
	 * @since 3.4
	 */
	public virtual byte[] GetRawPath() {
		return ((byte[])path.Clone());
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Use for debugging only !
	 */
	public override string ToString() {
		return GetFileMode() + " " + GetLength() + " " + GetLastModifiedInstant() + " " + GetObjectId() + " " + GetStage() + " " + GetPathString() + "\n";
	}

	/*
	 * Copy the ObjectId and other meta fields from an existing entry.
	 * <p>
	 * This method copies everything except the path from one entry to another,
	 * supporting renaming.
	 *
	 * @param src
	 *            the entry to copy ObjectId and meta fields from.
	 */
	public virtual void CopyMetaData(DirCacheEntry src) {
		CopyMetaData(src, false);
	}

	/*
	 * Copy the ObjectId and other meta fields from an existing entry.
	 * <p>
	 * This method copies everything except the path and possibly stage from one
	 * entry to another, supporting renaming.
	 *
	 * @param src
	 *            the entry to copy ObjectId and meta fields from.
	 * @param keepStage
	 *            if true, the stage attribute will not be copied
	 */
	internal virtual void CopyMetaData(DirCacheEntry src, bool keepStage) {
		int origflags = NB.DecodeUInt16(info, infoOffset + P_FLAGS);
		int newflags = NB.DecodeUInt16(src.info, src.infoOffset + P_FLAGS);
		JavaSystem.Arraycopy(src.info, src.infoOffset, info, infoOffset, INFO_LEN);
		int pLen = origflags & NAME_MASK;
		int SHIFTED_STAGE_MASK = 0x3 << 12;
		int pStageShifted;
		if (keepStage) {
			pStageShifted = origflags & SHIFTED_STAGE_MASK;
		}
		else {
			pStageShifted = newflags & SHIFTED_STAGE_MASK;
		}
		NB.EncodeInt16(info, infoOffset + P_FLAGS, pStageShifted | pLen | (newflags & ~NAME_MASK & ~SHIFTED_STAGE_MASK));
	}

	/*
	 * Whether the entry contains extended flags
	 *
	 * @return true if the entry contains extended flags.
	 */
	internal virtual bool IsExtended() {
		return (info[infoOffset + P_FLAGS] & EXTENDED) != 0;
	}

	private long DecodeTS(int pIdx) {
		int @base = infoOffset + pIdx;
		int sec = NB.DecodeInt32(info, @base);
		int ms = NB.DecodeInt32(info, @base + 4) / 1000000;
		return 1000L * sec + ms;
	}

	private Instant DecodeTSInstant(int pIdx) {
		int @base = infoOffset + pIdx;
		int sec = NB.DecodeInt32(info, @base);
		int nano = NB.DecodeInt32(info, @base + 4);
		return Instant.OfEpochSecond(sec, nano);
	}

	private void EncodeTS(int pIdx, long when) {
		int @base = infoOffset + pIdx;
		NB.EncodeInt32(info, @base, (int)(when / 1000));
		NB.EncodeInt32(info, @base + 4, ((int)(when % 1000)) * 1000000);
	}

	private void EncodeTS(int pIdx, Instant when) {
		int @base = infoOffset + pIdx;
		NB.EncodeInt32(info, @base, (int)when.GetEpochSecond());
		NB.EncodeInt32(info, @base + 4, when.GetNano());
	}

	private int GetExtendedFlags() {
		if (IsExtended()) {
			return NB.DecodeUInt16(info, infoOffset + P_FLAGS2) << 16;
		}
		return 0;
	}

	private static void CheckPath(byte[] path) {
		try {
			SystemReader.GetInstance().CheckPath(path);
		}
		catch (CorruptObjectException e) {
			InvalidPathException p = new InvalidPathException(ToString(path));
			p.InitCause(e);
			throw p;
		}
	}

	internal static string ToString(byte[] path) {
		return StandardCharsets.UTF_8.Decode(ByteBuffer.Wrap(path)).ToString();
	}

	internal static int GetMaximumInfoLength(bool extended) {
		return extended ? INFO_LEN_EXTENDED : INFO_LEN;
	}
}
