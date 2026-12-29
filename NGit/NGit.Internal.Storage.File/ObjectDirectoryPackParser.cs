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
namespace NGit.Internal.Storage.File;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using CoreConfig = NGit.CoreConfig;
using FileUtils = NGit.Util.FileUtils;
using JGitText = NGit.Internal.JGitText;
using LockFailedException = NGit.Errors.LockFailedException;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;
using PackConfig = NGit.Storage.Pack.PackConfig;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackIndexWriter = NGit.Internal.Storage.Pack.PackIndexWriter;
using PackLock = NGit.Transport.PackLock;
using PackParser = NGit.Transport.PackParser;
using PackedObjectInfo = NGit.Transport.PackedObjectInfo;
using ProgressMonitor = NGit.ProgressMonitor;

/*
 * Consumes a pack stream and stores as a pack file in
 * {@link org.eclipse.jgit.internal.storage.file.ObjectDirectory}.
 * <p>
 * To obtain an instance of a parser, applications should use
 * {@link org.eclipse.jgit.lib.ObjectInserter#newPackParser(InputStream)}.
 */
public class ObjectDirectoryPackParser : PackParser {
	private readonly FileObjectDatabase db;

	/* CRC-32 computation for objects that are appended onto the pack. */
	private readonly CRC32 crc;

	/* Running SHA-1 of any base objects appended after {@link #origEnd}. */
	private readonly MessageDigest tailDigest;

	/* Preferred format version of the pack-*.idx file to generate. */
	private int indexVersion;

	/* If true, pack with 0 objects will be stored. Usually these are deleted. */
	private bool keepEmpty;

	/* Path of the temporary file holding the pack data. */
	private File tmpPack;

	/*
	 * Path of the index created for the pack, to find objects quickly at read
	 * time.
	 */
	private File tmpIdx;

	/*
	 * Path of the object-size index created for the pack, to filter quickly
	 * objects by size in partial clones
	 */
	private File tmpObjectSizeIndex;

	/* Read/write handle to {@link #tmpPack} while it is being parsed. */
	private RandomAccessFile @out;

	/* Length of the original pack stream, before missing bases were appended. */
	private long origEnd;

	/* The original checksum of data up to {@link #origEnd}. */
	private byte[] origHash;

	/* Current end of the pack file. */
	private long packEnd;

	/* Checksum of the entire pack file. */
	private byte[] packHash;

	/* Compresses delta bases when completing a thin pack. */
	private Deflater def;

	/* The pack that was created, if parsing was successful. */
	private Pack newPack;

	private PackConfig pconfig;

	internal ObjectDirectoryPackParser(FileObjectDatabase odb, InputStream src) : base(odb, src) {
		this.db = odb;
		this.pconfig = new PackConfig(odb.GetConfig());
		this.crc = new CRC32();
		this.tailDigest = Constants.NewMessageDigest();
		indexVersion = db.GetConfig().Get<CoreConfig>(CoreConfig.KEY).GetPackIndexVersion();
	}

	/*
	 * Set the pack index file format version this instance will create.
	 *
	 * @param version
	 *            the version to write. The special version 0 designates the
	 *            oldest (most compatible) format available for the objects.
	 * @see BasePackIndexWriter
	 */
	public virtual void SetIndexVersion(int version) {
		indexVersion = version;
	}

	/*
	 * Configure this index pack instance to keep an empty pack.
	 * <p>
	 * By default an empty pack (a pack with no objects) is not kept, as doi so
	 * is completely pointless. With no objects in the pack there is no d stored
	 * by it, so the pack is unnecessary.
	 *
	 * @param empty
	 *            true to enable keeping an empty pack.
	 */
	public virtual void SetKeepEmpty(bool empty) {
		keepEmpty = empty;
	}

	/*
	 * Get the imported {@link org.eclipse.jgit.internal.storage.file.Pack}.
	 * <p>
	 * This method is supplied only to support testing; applications shouldn't
	 * be using it directly to access the imported data.
	 *
	 * @return the imported PackFile, if parsing was successful.
	 */
	public virtual Pack GetPack() {
		return newPack;
	}

	public override long GetPackSize() {
		if (newPack == null) {
			return base.GetPackSize();
		}
		File pack = newPack.GetPackFile();
		long size = pack.Length();
		string p = pack.GetAbsolutePath();
		string i = p.SubstringTo(0, p.Length - ".pack".Length) + ".idx";
		//$NON-NLS-1$ //$NON-NLS-2$
		File idx = new File(i);
		if (idx.IsFile()) {
			size += idx.Length();
		}
		return size;
	}

	public override PackLock Parse(ProgressMonitor receiving, ProgressMonitor resolving) {
		tmpPack = File.CreateTempFile("incoming_", ".pack", db.GetDirectory());
		//$NON-NLS-1$ //$NON-NLS-2$
		tmpIdx = new File(db.GetDirectory(), BaseName(tmpPack) + ".idx");
		//$NON-NLS-1$
		try {
			@out = new RandomAccessFile(tmpPack, "rw");
			//$NON-NLS-1$
			base.Parse(receiving, resolving);
			@out.Seek(packEnd);
			@out.Write(packHash);
			@out.GetChannel().Force(true);
			@out.Close();
			WriteIdx();
			tmpPack.SetReadOnly();
			tmpIdx.SetReadOnly();
			if (pconfig.IsWriteObjSizeIndex()) {
				tmpObjectSizeIndex = new File(db.GetDirectory(), BaseName(tmpPack) + PackExt.OBJECT_SIZE_INDEX.GetExtension());
				WriteObjectSizeIndex(pconfig.GetMinBytesForObjSizeIndex());
				tmpObjectSizeIndex.SetReadOnly();
			}
			return RenameAndOpenPack(GetLockMessage());
		}
		finally {
			if (def != null) {
				def.End();
			}
			try {
				if (@out != null && @out.GetChannel().IsOpen()) {
					@out.Close();
				}
			}
			catch (System.IO.IOException closeError) {
				// Ignored. We want to delete the file.
			}
			CleanupTemporaryFiles();
		}
	}

	protected internal override void OnPackHeader(long objectCount) {
		// Ignored, the count is not required.
	}

	protected internal override void OnBeginWholeObject(long streamPosition, int type, long inflatedSize) {
		crc.Reset();
	}

	protected internal override void OnEndWholeObject(PackedObjectInfo info) {
		info.SetCRC((int)crc.GetValue());
	}

	protected internal override void OnBeginOfsDelta(long streamPosition, long baseStreamPosition, long inflatedSize) {
		crc.Reset();
	}

	protected internal override void OnBeginRefDelta(long streamPosition, AnyObjectId baseId, long inflatedSize) {
		crc.Reset();
	}

	protected internal override PackParser.UnresolvedDelta OnEndDelta() {
		PackParser.UnresolvedDelta delta = new PackParser.UnresolvedDelta();
		delta.SetCRC((int)crc.GetValue());
		return delta;
	}

	protected internal override void OnInflatedObjectData(PackedObjectInfo obj, int typeCode, byte[] data) {
		// ObjectDirectory ignores this event.
	}

	protected internal override void OnObjectHeader(PackParser.Source src, byte[] raw, int pos, int len) {
		crc.Update(raw, pos, len);
	}

	protected internal override void OnObjectData(PackParser.Source src, byte[] raw, int pos, int len) {
		crc.Update(raw, pos, len);
	}

	protected internal override void OnStoreStream(byte[] raw, int pos, int len) {
		@out.Write(raw, pos, len);
	}

	protected internal override void OnPackFooter(byte[] hash) {
		packEnd = @out.GetFilePointer();
		origEnd = packEnd;
		origHash = hash;
		packHash = hash;
	}

	protected internal override PackParser.ObjectTypeAndSize SeekDatabase(PackParser.UnresolvedDelta delta, PackParser.ObjectTypeAndSize info) {
		@out.Seek(delta.GetOffset());
		crc.Reset();
		return ReadObjectHeader(info);
	}

	protected internal override PackParser.ObjectTypeAndSize SeekDatabase(PackedObjectInfo obj, PackParser.ObjectTypeAndSize info) {
		@out.Seek(obj.GetOffset());
		crc.Reset();
		return ReadObjectHeader(info);
	}

	protected internal override int ReadDatabase(byte[] dst, int pos, int cnt) {
		return @out.Read(dst, pos, cnt);
	}

	protected internal override bool CheckCRC(int oldCRC) {
		return oldCRC == (int)crc.GetValue();
	}

	private static string BaseName(File tmpPack) {
		string name = tmpPack.GetName();
		return name.SubstringTo(0, name.LastIndexOfOrdinal('.'));
	}

	private void CleanupTemporaryFiles() {
		if (tmpIdx != null && !tmpIdx.Delete() && tmpIdx.Exists()) {
			tmpIdx.DeleteOnExit();
		}
		if (tmpPack != null && !tmpPack.Delete() && tmpPack.Exists()) {
			tmpPack.DeleteOnExit();
		}
		if (tmpObjectSizeIndex != null && !tmpObjectSizeIndex.Delete() && tmpObjectSizeIndex.Exists()) {
			tmpPack.DeleteOnExit();
		}
	}

	protected internal override bool OnAppendBase(int typeCode, byte[] data, PackedObjectInfo info) {
		info.SetOffset(packEnd);
		byte[] buf = Buffer();
		int sz = data.Length;
		int len = 0;
		buf[len++] = (byte)((typeCode << 4) | (sz & 15));
		sz >>>= 4;
		while (sz > 0) {
			buf[len - 1] |= unchecked((byte)(0x80));
			buf[len++] = (byte)(sz & 0x7f);
			sz >>>= 7;
		}
		tailDigest.Update(buf, 0, len);
		crc.Reset();
		crc.Update(buf, 0, len);
		@out.Seek(packEnd);
		@out.Write(buf, 0, len);
		packEnd += len;
		if (def == null) {
			def = new Deflater(Deflater.DEFAULT_COMPRESSION, false);
		}
		else {
			def.Reset();
		}
		def.SetInput(data);
		def.Finish();
		while (!def.Finished()) {
			len = def.Deflate(buf);
			tailDigest.Update(buf, 0, len);
			crc.Update(buf, 0, len);
			@out.Write(buf, 0, len);
			packEnd += len;
		}
		info.SetCRC((int)crc.GetValue());
		return true;
	}

	protected internal override void OnEndThinPack() {
		byte[] buf = Buffer();
		MessageDigest origDigest = Constants.NewMessageDigest();
		MessageDigest tailDigest2 = Constants.NewMessageDigest();
		MessageDigest packDigest = Constants.NewMessageDigest();
		long origRemaining = origEnd;
		@out.Seek(0);
		@out.ReadFully(buf, 0, 12);
		origDigest.Update(buf, 0, 12);
		origRemaining -= 12;
		NB.EncodeInt32(buf, 8, GetObjectCount());
		@out.Seek(0);
		@out.Write(buf, 0, 12);
		packDigest.Update(buf, 0, 12);
		for (; ; ) {
			int n = @out.Read(buf);
			if (n < 0) {
				break;
			}
			if (origRemaining != 0) {
				int origCnt = (int)JavaMath.Min(n, origRemaining);
				origDigest.Update(buf, 0, origCnt);
				origRemaining -= origCnt;
				if (origRemaining == 0) {
					tailDigest2.Update(buf, origCnt, n - origCnt);
				}
			}
			else {
				tailDigest2.Update(buf, 0, n);
			}
			packDigest.Update(buf, 0, n);
		}
		if (!Arrays.Equals(origDigest.Digest(), origHash) || !Arrays.Equals(tailDigest2.Digest(), this.tailDigest.Digest())) {
			throw new System.IO.IOException(JGitText.Get().packCorruptedWhileWritingToFilesystem);
		}
		packHash = packDigest.Digest();
	}

	private void WriteIdx() {
		List<PackedObjectInfo> list = GetSortedObjectList(null);
		using (FileOutputStream os = new FileOutputStream(tmpIdx))
		{
			PackIndexWriter iw;
			if (indexVersion <= 0) {
				iw = BasePackIndexWriter.CreateOldestPossible(os, list);
			}
			else {
				iw = BasePackIndexWriter.CreateVersion(os, indexVersion);
			}
			iw.Write(list, packHash);
			os.GetChannel().Force(true);
		}
	}

	private void WriteObjectSizeIndex(int minSize) {
		using (FileOutputStream os = new FileOutputStream(tmpObjectSizeIndex))
		{
			PackObjectSizeIndexWriter iw = PackObjectSizeIndexWriter.CreateWriter(os, minSize);
			iw.Write(GetSortedObjectList(null));
			os.GetChannel().Force(true);
		}
	}

	private PackLock RenameAndOpenPack(string lockMessage) {
		if (!keepEmpty && GetObjectCount() == 0) {
			CleanupTemporaryFiles();
			return null;
		}
		MessageDigest d = Constants.NewMessageDigest();
		byte[] oeBytes = new byte[Constants.OBJECT_ID_LENGTH];
		for (int i = 0; i < GetObjectCount(); i++) {
			PackedObjectInfo oe = GetObject(i);
			oe.CopyRawTo(oeBytes, 0);
			d.Update(oeBytes);
		}
		ObjectId id = ObjectId.FromRaw(d.Digest());
		File packDir = new File(db.GetDirectory(), "pack");
		//$NON-NLS-1$
		PackFile finalPack = new PackFile(packDir, id, PackExt.PACK);
		PackFile finalIdx = finalPack.Create(PackExt.INDEX);
		PackLockImpl keep = new PackLockImpl(finalPack, db.GetFS());
		if (!packDir.Exists() && !packDir.Mkdir() && !packDir.Exists()) {
			// The objects/pack directory isn't present, and we are unable
			// to create it. There is no way to move this pack in.
			//
			CleanupTemporaryFiles();
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotCreateDirectory, packDir.GetAbsolutePath()));
		}
		if (finalPack.Exists()) {
			// If the pack is already present we should never replace it.
			//
			CleanupTemporaryFiles();
			return null;
		}
		if (lockMessage != null) {
			// If we have a reason to create a keep file for this pack, do
			// so, or fail fast and don't put the pack in place.
			//
			try {
				if (!keep.Lock(lockMessage)) {
					throw new LockFailedException(finalPack, MessageFormat.Format(JGitText.Get().cannotLockPackIn, finalPack));
				}
			}
			catch (System.IO.IOException e) {
				CleanupTemporaryFiles();
				throw e;
			}
		}
		try {
			FileUtils.Rename(tmpPack, finalPack, StandardCopyOption.ATOMIC_MOVE);
		}
		catch (System.IO.IOException e) {
			CleanupTemporaryFiles();
			keep.Unlock();
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotMovePackTo, finalPack), e);
		}
		try {
			FileUtils.Rename(tmpIdx, finalIdx, StandardCopyOption.ATOMIC_MOVE);
		}
		catch (System.IO.IOException e) {
			CleanupTemporaryFiles();
			keep.Unlock();
			if (!finalPack.Delete()) {
				finalPack.DeleteOnExit();
			}
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotMoveIndexTo, finalIdx), e);
		}
		if (pconfig.IsWriteObjSizeIndex() && tmpObjectSizeIndex != null) {
			PackFile finalObjectSizeIndex = finalPack.Create(PackExt.OBJECT_SIZE_INDEX);
			try {
				FileUtils.Rename(tmpObjectSizeIndex, finalObjectSizeIndex, StandardCopyOption.ATOMIC_MOVE);
			}
			catch (System.IO.IOException e) {
				CleanupTemporaryFiles();
				keep.Unlock();
				if (!finalPack.Delete()) {
					finalPack.DeleteOnExit();
				}
				if (!finalIdx.Delete()) {
					finalIdx.DeleteOnExit();
				}
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotMoveIndexTo, finalObjectSizeIndex), e);
			}
		}
		bool interrupted = false;
		try {
			FileSnapshot snapshot = FileSnapshot.Save(finalPack);
			if (pconfig.DoWaitPreventRacyPack(snapshot.Size())) {
				snapshot.WaitUntilNotRacy();
			}
		}
		catch (System.Threading.ThreadInterruptedException e) {
			interrupted = true;
		}
		try {
			newPack = db.OpenPack(finalPack);
		}
		catch (System.IO.IOException err) {
			keep.Unlock();
			if (finalPack.Exists()) {
				FileUtils.Delete(finalPack);
			}
			if (finalIdx.Exists()) {
				FileUtils.Delete(finalIdx);
			}
			throw err;
		}
		finally {
			if (interrupted) {
				// Re-set interrupted flag
				Thread.CurrentThread().Interrupt();
			}
		}
		return lockMessage != null ? keep : null;
	}
}
