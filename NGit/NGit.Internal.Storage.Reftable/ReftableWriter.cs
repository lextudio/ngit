/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Reftable;

using Sharpen;
using AbbreviatedObjectId = NGit.AbbreviatedObjectId;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using LongList = NGit.Util.LongList;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;
using PersonIdent = NGit.PersonIdent;
using Ref = NGit.Ref;

/*
 * Writes a reftable formatted file.
 * <p>
 * A reftable can be written in a streaming fashion, provided the caller sorts
 * all references. A
 * {@link org.eclipse.jgit.internal.storage.reftable.ReftableWriter} is
 * single-use, and not thread-safe.
 */
public class ReftableWriter {
	private ReftableConfig config;

	private int refBlockSize;

	private int logBlockSize;

	private int restartInterval;

	private int maxIndexLevels;

	private bool alignBlocks;

	private bool indexObjects;

	private long minUpdateIndex;

	private long maxUpdateIndex;

	private OutputStream outputStream;

	private ReftableOutputStream @out;

	private global::NGit.ObjectIdSubclassMap<ReftableWriter.RefList> obj2ref;

	private BlockWriter.Entry lastRef;

	private BlockWriter.Entry lastLog;

	private BlockWriter cur;

	private ReftableWriter.Section refs;

	private ReftableWriter.Section objs;

	private ReftableWriter.Section logs;

	private int objIdLen;

	private ReftableWriter.Stats stats;

	/*
	 * Initialize a writer with a default configuration.
	 *
	 * @param os
	 *            output stream.
	 */
	public ReftableWriter(OutputStream os) : this(new ReftableConfig(), os) {
		lastRef = null;
		lastLog = null;
	}

	/*
	 * Initialize a writer with a configuration.
	 *
	 * @param cfg
	 *            configuration for the writer
	 * @param os
	 *            output stream.
	 */
	public ReftableWriter(ReftableConfig cfg, OutputStream os) {
		config = cfg;
		outputStream = os;
	}

	/*
	 * Set configuration for the writer.
	 *
	 * @param cfg
	 *            configuration for the writer.
	 * @return {@code this}
	 */
	public virtual ReftableWriter SetConfig(ReftableConfig cfg) {
		this.config = cfg != null ? cfg : new ReftableConfig();
		return this;
	}

	/*
	 * Set the minimum update index for log entries that appear in this
	 * reftable.
	 *
	 * @param min
	 *            the minimum update index for log entries that appear in this
	 *            reftable. This should be 1 higher than the prior reftable's
	 *            {@code maxUpdateIndex} if this table will be used in a stack.
	 * @return {@code this}
	 */
	public virtual ReftableWriter SetMinUpdateIndex(long min) {
		minUpdateIndex = min;
		return this;
	}

	/*
	 * Set the maximum update index for log entries that appear in this
	 * reftable.
	 *
	 * @param max
	 *            the maximum update index for log entries that appear in this
	 *            reftable. This should be at least 1 higher than the prior
	 *            reftable's {@code maxUpdateIndex} if this table will be used
	 *            in a stack.
	 * @return {@code this}
	 */
	public virtual ReftableWriter SetMaxUpdateIndex(long max) {
		maxUpdateIndex = max;
		return this;
	}

	/*
	 * Begin writing the reftable. Should be called only once. Call this
	 * if a stream was passed to the constructor.
	 *
	 * @return {@code this}
	 */
	public virtual ReftableWriter Begin() {
		if (@out != null) {
			throw new System.InvalidOperationException("begin() called twice.");
			//$NON-NLS-1$
		}
		refBlockSize = config.GetRefBlockSize();
		logBlockSize = config.GetLogBlockSize();
		restartInterval = config.GetRestartInterval();
		maxIndexLevels = config.GetMaxIndexLevels();
		alignBlocks = config.IsAlignBlocks();
		indexObjects = config.IsIndexObjects();
		if (refBlockSize <= 0) {
			refBlockSize = 4 << 10;
		}
		else if (refBlockSize > ReftableConstants.MAX_BLOCK_SIZE) {
			throw new System.ArgumentException();
		}
		if (logBlockSize <= 0) {
			logBlockSize = 2 * refBlockSize;
		}
		if (restartInterval <= 0) {
			restartInterval = refBlockSize < (60 << 10) ? 16 : 64;
		}
		@out = new ReftableOutputStream(outputStream, refBlockSize, alignBlocks);
		refs = new ReftableWriter.Section(this, ReftableConstants.REF_BLOCK_TYPE);
		if (indexObjects) {
			obj2ref = new global::NGit.ObjectIdSubclassMap<ReftableWriter.RefList>();
		}
		WriteFileHeader();
		return this;
	}

	/*
	 * Sort a collection of references and write them to the reftable.
	 * The input refs may not have duplicate names.
	 *
	 * @param refsToPack
	 *            references to sort and write.
	 * @return {@code this}
	 * @throws java.io.IOException
	 *             if reftable cannot be written.
	 */
	public virtual ReftableWriter SortAndWriteRefs(Collection<Ref> refsToPack) {
		Iterator<BlockWriter.RefEntry> itr = refsToPack.Stream().Map<BlockWriter.RefEntry>(new FunctionLambda<Ref, BlockWriter.RefEntry>((r) => new BlockWriter.RefEntry(r, maxUpdateIndex - minUpdateIndex))).Sorted(new ComparatorLambda<BlockWriter.RefEntry>((a0_, a1_) => BlockWriter.Entry.Compare(a0_, a1_))).Iterator();
		BlockWriter.RefEntry last = null;
		while (itr.HasNext()) {
			BlockWriter.RefEntry entry = itr.Next();
			if (last != null && BlockWriter.Entry.Compare(last, entry) == 0) {
				ThrowIllegalEntry(last, entry);
			}
			long blockPos = refs.Write(entry);
			IndexRef(entry.@ref, blockPos);
			last = entry;
		}
		return this;
	}

	/*
	 * Write one reference to the reftable.
	 * <p>
	 * References must be passed in sorted order.
	 *
	 * @param ref
	 *            the reference to store.
	 * @throws java.io.IOException
	 *             if reftable cannot be written.
	 */
	public virtual void WriteRef(Ref @ref) {
		WriteRef(@ref, maxUpdateIndex);
	}

	/*
	 * Write one reference to the reftable.
	 * <p>
	 * References must be passed in sorted order.
	 *
	 * @param ref
	 *            the reference to store.
	 * @param updateIndex
	 *            the updateIndex that modified this reference. Must be
	 *            {@code >= minUpdateIndex} for this file.
	 * @throws java.io.IOException
	 *             if reftable cannot be written.
	 */
	public virtual void WriteRef(Ref @ref, long updateIndex) {
		if (updateIndex < minUpdateIndex) {
			throw new System.ArgumentException();
		}
		long d = updateIndex - minUpdateIndex;
		BlockWriter.RefEntry entry = new BlockWriter.RefEntry(@ref, d);
		if (lastRef != null && BlockWriter.Entry.Compare(lastRef, entry) >= 0) {
			ThrowIllegalEntry(lastRef, entry);
		}
		lastRef = entry;
		long blockPos = refs.Write(entry);
		IndexRef(@ref, blockPos);
	}

	private void ThrowIllegalEntry(BlockWriter.Entry last, BlockWriter.Entry now) {
		throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().reftableRecordsMustIncrease, Strings.New(last.key, StandardCharsets.UTF_8), Strings.New(now.key, StandardCharsets.UTF_8)));
	}

	private void IndexRef(Ref @ref, long blockPos) {
		if (indexObjects && !@ref.IsSymbolic()) {
			IndexId(@ref.GetObjectId(), blockPos);
			IndexId(@ref.GetPeeledObjectId(), blockPos);
		}
	}

	private void IndexId(ObjectId id, long blockPos) {
		if (id != null) {
			ReftableWriter.RefList l = obj2ref.Get(id);
			if (l == null) {
				l = new ReftableWriter.RefList(id);
				obj2ref.Add<ReftableWriter.RefList>(l);
			}
			l.AddBlock(blockPos);
		}
	}

	/*
	 * Write one reflog entry to the reftable.
	 * <p>
	 * Reflog entries must be written in reference name and descending
	 * {@code updateIndex} (highest first) order.
	 *
	 * @param ref
	 *            name of the reference.
	 * @param updateIndex
	 *            identifier of the transaction that created the log record. The
	 *            {@code updateIndex} must be unique within the scope of
	 *            {@code ref}, and must be within the bounds defined by
	 *            {@code minUpdateIndex <= updateIndex <= maxUpdateIndex}.
	 * @param who
	 *            committer of the reflog entry.
	 * @param oldId
	 *            prior id; pass {@link org.eclipse.jgit.lib.ObjectId#zeroId()}
	 *            for creations.
	 * @param newId
	 *            new id; pass {@link org.eclipse.jgit.lib.ObjectId#zeroId()}
	 *            for deletions.
	 * @param message
	 *            optional message (may be null).
	 * @throws java.io.IOException
	 *             if reftable cannot be written.
	 */
	public virtual void WriteLog(string @ref, long updateIndex, PersonIdent who, ObjectId oldId, ObjectId newId, string message) {
		string msg = message != null ? message : "";
		//$NON-NLS-1$
		BeginLog();
		BlockWriter.LogEntry entry = new BlockWriter.LogEntry(@ref, updateIndex, who, oldId, newId, msg);
		if (lastLog != null && BlockWriter.Entry.Compare(lastLog, entry) >= 0) {
			ThrowIllegalEntry(lastLog, entry);
		}
		lastLog = entry;
		logs.Write(entry);
	}

	/*
	 * Record deletion of one reflog entry in this reftable.
	 *
	 * <p>
	 * The deletion can shadow an entry stored in a lower table in the stack.
	 * This is useful for {@code refs/stash} and dropping an entry from its
	 * reflog.
	 * <p>
	 * Deletion must be properly interleaved in sorted updateIndex order with
	 * any other logs written by
	 * {@link #writeLog(String, long, PersonIdent, ObjectId, ObjectId, String)}.
	 *
	 * @param ref
	 *            the ref to delete (hide) a reflog entry from.
	 * @param updateIndex
	 *            the update index that must be hidden.
	 * @throws java.io.IOException
	 *             if reftable cannot be written.
	 */
	public virtual void DeleteLog(string @ref, long updateIndex) {
		BeginLog();
		logs.Write(new BlockWriter.DeleteLogEntry(@ref, updateIndex));
	}

	private void BeginLog() {
		if (logs == null) {
			FinishRefAndObjSections();
			// close prior ref blocks and their index, if present.
			@out.FlushFileHeader();
			@out.SetBlockSize(logBlockSize);
			logs = new ReftableWriter.Section(this, ReftableConstants.LOG_BLOCK_TYPE);
		}
	}

	/*
	 * Get an estimate of the current size in bytes of the reftable
	 *
	 * @return an estimate of the current size in bytes of the reftable, if it
	 *         was finished right now. Estimate is only accurate if
	 *         {@link org.eclipse.jgit.internal.storage.reftable.ReftableConfig#setIndexObjects(boolean)}
	 *         is {@code false} and
	 *         {@link org.eclipse.jgit.internal.storage.reftable.ReftableConfig#setMaxIndexLevels(int)}
	 *         is {@code 1}.
	 */
	public virtual long EstimateTotalBytes() {
		long bytes = @out.Size();
		if (bytes == 0) {
			bytes += ReftableConstants.FILE_HEADER_LEN;
		}
		if (cur != null) {
			long curBlockPos = @out.Size();
			int sz = cur.CurrentSize();
			bytes += sz;
			ReftableWriter.IndexBuilder idx = null;
			if (cur.BlockType() == ReftableConstants.REF_BLOCK_TYPE) {
				idx = refs.idx;
			}
			else if (cur.BlockType() == ReftableConstants.LOG_BLOCK_TYPE) {
				idx = logs.idx;
			}
			if (idx != null && ShouldHaveIndex(idx)) {
				if (idx == refs.idx) {
					bytes += @out.EstimatePadBetweenBlocks(sz);
				}
				bytes += idx.EstimateBytes(curBlockPos);
			}
		}
		bytes += ReftableConstants.FILE_FOOTER_LEN;
		return bytes;
	}

	/*
	 * Finish writing the reftable by writing its trailer.
	 *
	 * @return {@code this}
	 * @throws java.io.IOException
	 *             if reftable cannot be written.
	 */
	public virtual ReftableWriter Finish() {
		FinishRefAndObjSections();
		FinishLogSection();
		WriteFileFooter();
		@out.FinishFile();
		stats = new ReftableWriter.Stats(this, @out);
		@out = null;
		obj2ref = null;
		cur = null;
		refs = null;
		objs = null;
		logs = null;
		return this;
	}

	private void FinishRefAndObjSections() {
		if (cur != null && cur.BlockType() == ReftableConstants.REF_BLOCK_TYPE) {
			refs.FinishSectionMaybeWriteIndex();
			if (indexObjects && !obj2ref.IsEmpty() && refs.idx.bytes > 0) {
				WriteObjBlocks();
			}
			obj2ref = null;
		}
	}

	private void WriteObjBlocks() {
		List<ReftableWriter.RefList> sorted = SortById(obj2ref);
		obj2ref = null;
		objIdLen = ShortestUniqueAbbreviation(sorted);
		@out.PadBetweenBlocksToNextBlock();
		objs = new ReftableWriter.Section(this, ReftableConstants.OBJ_BLOCK_TYPE);
		objs.entryCnt = sorted.Size();
		foreach (ReftableWriter.RefList l in sorted) {
			objs.Write(new BlockWriter.ObjEntry(objIdLen, l, l.blockPos));
		}
		objs.FinishSectionMaybeWriteIndex();
	}

	private void FinishLogSection() {
		if (cur != null && cur.BlockType() == ReftableConstants.LOG_BLOCK_TYPE) {
			logs.FinishSectionMaybeWriteIndex();
		}
	}

	private bool ShouldHaveIndex(ReftableWriter.IndexBuilder idx) {
		int threshold;
		if (idx == refs.idx && alignBlocks) {
			threshold = 4;
		}
		else {
			threshold = 1;
		}
		return idx.entries.Size() + (cur != null ? 1 : 0) > threshold;
	}

	private void WriteFileHeader() {
		byte[] hdr = new byte[ReftableConstants.FILE_HEADER_LEN];
		EncodeHeader(hdr);
		@out.Write(hdr, 0, ReftableConstants.FILE_HEADER_LEN);
	}

	private void EncodeHeader(byte[] hdr) {
		JavaSystem.Arraycopy(ReftableConstants.FILE_HEADER_MAGIC, 0, hdr, 0, 4);
		int bs = alignBlocks ? refBlockSize : 0;
		NB.EncodeInt32(hdr, 4, ((sbyte)ReftableConstants.VERSION_1 << 24) | bs);
		NB.EncodeInt64(hdr, 8, minUpdateIndex);
		NB.EncodeInt64(hdr, 16, maxUpdateIndex);
	}

	private void WriteFileFooter() {
		int ftrLen = ReftableConstants.FILE_FOOTER_LEN;
		byte[] ftr = new byte[ftrLen];
		EncodeHeader(ftr);
		NB.EncodeInt64(ftr, 24, IndexPosition(refs));
		NB.EncodeInt64(ftr, 32, (FirstBlockPosition(objs) << 5) | objIdLen);
		NB.EncodeInt64(ftr, 40, IndexPosition(objs));
		NB.EncodeInt64(ftr, 48, FirstBlockPosition(logs));
		NB.EncodeInt64(ftr, 56, IndexPosition(logs));
		CRC32 crc = new CRC32();
		crc.Update(ftr, 0, ftrLen - 4);
		NB.EncodeInt32(ftr, ftrLen - 4, (int)crc.GetValue());
		@out.Write(ftr, 0, ftrLen);
	}

	private static long FirstBlockPosition(ReftableWriter.Section s) {
		return s != null ? s.firstBlockPosition : 0;
	}

	private static long IndexPosition(ReftableWriter.Section s) {
		return s != null && s.idx != null ? s.idx.rootPosition : 0;
	}

	/*
	 * Get statistics of the last written reftable.
	 *
	 * @return statistics of the last written reftable.
	 */
	public virtual ReftableWriter.Stats GetStats() {
		return stats;
	}

	/* Statistics about a written reftable. */
	public class Stats {
		internal readonly int refBlockSize;

		internal readonly int logBlockSize;

		internal readonly int restartInterval;

		internal readonly long minUpdateIndex;

		internal readonly long maxUpdateIndex;

		internal readonly long refCnt;

		internal readonly long objCnt;

		internal readonly int objIdLen;

		internal readonly long logCnt;

		internal readonly long refBytes;

		internal readonly long objBytes;

		internal readonly long logBytes;

		internal readonly long paddingUsed;

		internal readonly long totalBytes;

		internal readonly int refIndexSize;

		internal readonly int refIndexLevels;

		internal readonly int objIndexSize;

		internal readonly int objIndexLevels;

		internal Stats(ReftableWriter w, ReftableOutputStream o) {
			refBlockSize = w.refBlockSize;
			logBlockSize = w.logBlockSize;
			restartInterval = w.restartInterval;
			minUpdateIndex = w.minUpdateIndex;
			maxUpdateIndex = w.maxUpdateIndex;
			paddingUsed = o.PaddingUsed();
			totalBytes = o.Size();
			refCnt = w.refs.entryCnt;
			refBytes = w.refs.bytes;
			objCnt = w.objs != null ? w.objs.entryCnt : 0;
			objBytes = w.objs != null ? w.objs.bytes : 0;
			objIdLen = w.objIdLen;
			logCnt = w.logs != null ? w.logs.entryCnt : 0;
			logBytes = w.logs != null ? w.logs.bytes : 0;
			ReftableWriter.IndexBuilder refIdx = w.refs.idx;
			refIndexSize = refIdx.bytes;
			refIndexLevels = refIdx.levels;
			ReftableWriter.IndexBuilder objIdx = w.objs != null ? w.objs.idx : null;
			objIndexSize = objIdx != null ? objIdx.bytes : 0;
			objIndexLevels = objIdx != null ? objIdx.levels : 0;
		}

		/*
		 * Get ref block size
		 *
		 * @return number of bytes in a ref block.
		 */
		public virtual int RefBlockSize() {
			return refBlockSize;
		}

		/*
		 * Get log block size
		 *
		 * @return number of bytes to compress into a log block.
		 */
		public virtual int LogBlockSize() {
			return logBlockSize;
		}

		/*
		 * Get restart interval
		 *
		 * @return number of references between binary search markers.
		 */
		public virtual int RestartInterval() {
			return restartInterval;
		}

		/*
		 * Get smallest update index
		 *
		 * @return smallest update index contained in this reftable.
		 */
		public virtual long MinUpdateIndex() {
			return minUpdateIndex;
		}

		/*
		 * Get largest updated index
		 *
		 * @return largest update index contained in this reftable.
		 */
		public virtual long MaxUpdateIndex() {
			return maxUpdateIndex;
		}

		/*
		 * Get number of refs
		 *
		 * @return total number of references in the reftable.
		 */
		public virtual long RefCount() {
			return refCnt;
		}

		/*
		 * Get number of unique objects
		 *
		 * @return number of unique objects in the reftable.
		 */
		public virtual long ObjCount() {
			return objCnt;
		}

		/*
		 * Get number of log records
		 *
		 * @return total number of log records in the reftable.
		 */
		public virtual long LogCount() {
			return logCnt;
		}

		/*
		 * Get number of bytes for references
		 *
		 * @return number of bytes for references, including ref index.
		 */
		public virtual long RefBytes() {
			return refBytes;
		}

		/*
		 * Get number of bytes for objects
		 *
		 * @return number of bytes for objects, including object index.
		 */
		public virtual long ObjBytes() {
			return objBytes;
		}

		/*
		 * Get number of bytes for log
		 *
		 * @return number of bytes for log, including log index.
		 */
		public virtual long LogBytes() {
			return logBytes;
		}

		/*
		 * Get total number of bytes
		 *
		 * @return total number of bytes in the reftable.
		 */
		public virtual long TotalBytes() {
			return totalBytes;
		}

		/*
		 * Get number of padding bytes
		 *
		 * @return bytes of padding used to maintain block alignment.
		 */
		public virtual long PaddingBytes() {
			return paddingUsed;
		}

		/*
		 * Get size of ref index
		 *
		 * @return number of bytes in the ref index; 0 if no index was used.
		 */
		public virtual int RefIndexSize() {
			return refIndexSize;
		}

		/*
		 * Get number of ref index levels
		 *
		 * @return number of levels in the ref index.
		 */
		public virtual int RefIndexLevels() {
			return refIndexLevels;
		}

		/*
		 * Get size of object index
		 *
		 * @return number of bytes in the object index; 0 if no index.
		 */
		public virtual int ObjIndexSize() {
			return objIndexSize;
		}

		/*
		 * Get number of levels in object index
		 *
		 * @return number of levels in the object index.
		 */
		public virtual int ObjIndexLevels() {
			return objIndexLevels;
		}

		/*
		 * Get number of bytes required to uniquely identify all objects in the
		 * reftable
		 *
		 * @return number of bytes required to uniquely identify all objects in
		 *         the reftable. Unique abbreviations in hex would be
		 *         {@code 2 * objIdLength()}.
		 */
		public virtual int ObjIdLength() {
			return objIdLen;
		}
	}

	private static List<ReftableWriter.RefList> SortById(global::NGit.ObjectIdSubclassMap<ReftableWriter.RefList> m) {
		List<ReftableWriter.RefList> s = new ArrayList<ReftableWriter.RefList>(m.Size());
		foreach (ReftableWriter.RefList l in m) {
			s.Add(l);
		}
		Collections.Sort<ReftableWriter.RefList>(s);
		return s;
	}

	private static int ShortestUniqueAbbreviation(List<ReftableWriter.RefList> @in) {
		// Estimate minimum number of bytes necessary for unique abbreviations.
		int bytes = JavaMath.Max(2, (int)(JavaMath.Log(@in.Size()) / JavaMath.Log(8)));
		Set<AbbreviatedObjectId> tmp = new HashSet<AbbreviatedObjectId>((int)(@in.Size() * 0.75f));
		for (; ; ) {
			int hexLen = bytes * 2;
			foreach (ObjectId id in @in) {
				AbbreviatedObjectId a = id.Abbreviate(hexLen);
				if (!tmp.Add(a)) {
					if (++bytes >= Constants.OBJECT_ID_LENGTH) {
						return Constants.OBJECT_ID_LENGTH;
					}
					tmp.Clear();
					goto retry_continue;
				}
			}
			return bytes;
			retry_continue: ;
		}
	}

	internal class RefList : global::NGit.ObjectIdOwnerMap.Entry {
		internal readonly LongList blockPos = new LongList(2);

		internal RefList(AnyObjectId id) : base(id) {
		}

		internal virtual void AddBlock(long pos) {
			if (!blockPos.Contains(pos)) {
				blockPos.Add(pos);
			}
		}
	}

	internal class Section {
		internal readonly ReftableWriter.IndexBuilder idx;

		internal readonly long firstBlockPosition;

		internal long entryCnt;

		internal long bytes;

		internal Section(ReftableWriter outer_, byte keyType) {
			this.outer_ = outer_;
			idx = new ReftableWriter.IndexBuilder(this.outer_, keyType);
			firstBlockPosition = outer_.@out.Size();
		}

		internal virtual long Write(BlockWriter.Entry entry) {
			if (outer_.cur == null) {
				BeginBlock(entry);
			}
			else if (!outer_.cur.TryAdd(entry)) {
				FlushCurBlock();
				if (outer_.cur.PadBetweenBlocks()) {
					outer_.@out.PadBetweenBlocksToNextBlock();
				}
				BeginBlock(entry);
			}
			entryCnt++;
			return outer_.@out.Size();
		}

		internal void BeginBlock(BlockWriter.Entry entry) {
			byte blockType = entry.BlockType();
			int bs = outer_.@out.BytesAvailableInBlock();
			outer_.cur = new BlockWriter(blockType, idx.keyType, bs, outer_.restartInterval);
			outer_.cur.MustAdd(entry);
		}

		internal virtual void FlushCurBlock() {
			idx.entries.Add(new BlockWriter.IndexEntry(outer_.cur.LastKey(), outer_.@out.Size()));
			outer_.cur.WriteTo(outer_.@out);
		}

		internal virtual void FinishSectionMaybeWriteIndex() {
			FlushCurBlock();
			outer_.cur = null;
			if (outer_.ShouldHaveIndex(idx)) {
				idx.WriteIndex();
			}
			bytes = outer_.@out.Size() - firstBlockPosition;
		}

		internal readonly ReftableWriter outer_;
	}

	internal class IndexBuilder {
		internal readonly byte keyType;

		internal List<BlockWriter.IndexEntry> entries = new ArrayList<BlockWriter.IndexEntry>();

		internal long rootPosition;

		internal int bytes;

		internal int levels;

		internal IndexBuilder(ReftableWriter outer_, byte kt) {
			this.outer_ = outer_;
			keyType = kt;
		}

		internal virtual int EstimateBytes(long curBlockPos) {
			BlockWriter b = new BlockWriter(ReftableConstants.INDEX_BLOCK_TYPE, keyType, ReftableConstants.MAX_BLOCK_SIZE, JavaMath.Max(outer_.restartInterval, entries.Size() / ReftableConstants.MAX_RESTARTS));
			try {
				foreach (BlockWriter.Entry e in entries) {
					b.MustAdd(e);
				}
				if (outer_.cur != null) {
					b.MustAdd(new BlockWriter.IndexEntry(outer_.cur.LastKey(), curBlockPos));
				}
			}
			catch (BlockSizeTooSmallException e) {
				return b.CurrentSize();
			}
			return b.CurrentSize();
		}

		internal virtual void WriteIndex() {
			if (BlockWriter.PadBetweenBlocks(keyType)) {
				outer_.@out.PadBetweenBlocksToNextBlock();
			}
			long startPos = outer_.@out.Size();
			WriteMultiLevelIndex(entries);
			bytes = (int)(outer_.@out.Size() - startPos);
			entries = null;
		}

		internal void WriteMultiLevelIndex(List<BlockWriter.IndexEntry> keys) {
			levels = 1;
			while (outer_.maxIndexLevels == 0 || levels < outer_.maxIndexLevels) {
				keys = WriteOneLevel(keys);
				if (keys == null) {
					return;
				}
				levels++;
			}
			// When maxIndexLevels has restricted the writer, write one
			// index block with the entire remaining set of keys.
			BlockWriter b = new BlockWriter(ReftableConstants.INDEX_BLOCK_TYPE, keyType, ReftableConstants.MAX_BLOCK_SIZE, JavaMath.Max(outer_.restartInterval, keys.Size() / ReftableConstants.MAX_RESTARTS));
			foreach (BlockWriter.Entry e in keys) {
				b.MustAdd(e);
			}
			rootPosition = outer_.@out.Size();
			b.WriteTo(outer_.@out);
		}

		internal List<BlockWriter.IndexEntry> WriteOneLevel(List<BlockWriter.IndexEntry> keys) {
			ReftableWriter.Section thisLevel = new ReftableWriter.Section(this.outer_, keyType);
			foreach (BlockWriter.Entry e in keys) {
				thisLevel.Write(e);
			}
			if (!thisLevel.idx.entries.IsEmpty()) {
				thisLevel.FlushCurBlock();
				if (outer_.cur.PadBetweenBlocks()) {
					outer_.@out.PadBetweenBlocksToNextBlock();
				}
				outer_.cur = null;
				return thisLevel.idx.entries;
			}
			// The current block fit entire level; make it the root.
			rootPosition = outer_.@out.Size();
			outer_.cur.WriteTo(outer_.@out);
			outer_.cur = null;
			return null;
		}

		internal readonly ReftableWriter outer_;
	}
}
