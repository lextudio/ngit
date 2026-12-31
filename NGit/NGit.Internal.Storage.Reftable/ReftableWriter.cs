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

/// <summary>Writes a reftable formatted file.</summary>
/// <remarks>
/// A reftable can be written in a streaming fashion, provided the caller sorts
/// all references. A
/// <see cref="ReftableWriter"/> is
/// single-use, and not thread-safe.
/// </remarks>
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

	/// <summary>Initialize a writer with a default configuration.</summary>
	/// <param name="os">output stream.</param>
	public ReftableWriter(OutputStream os) : this(new ReftableConfig(), os) {
		lastRef = null;
		lastLog = null;
	}

	/// <summary>Initialize a writer with a configuration.</summary>
	/// <param name="cfg">configuration for the writer</param>
	/// <param name="os">output stream.</param>
	public ReftableWriter(ReftableConfig cfg, OutputStream os) {
		config = cfg;
		outputStream = os;
	}

	/// <summary>Set configuration for the writer.</summary>
	/// <param name="cfg">configuration for the writer.</param>
	/// <returns><c>this</c></returns>
	public virtual ReftableWriter SetConfig(ReftableConfig cfg) {
		this.config = cfg != null ? cfg : new ReftableConfig();
		return this;
	}

	/// <summary>
	/// Set the minimum update index for log entries that appear in this
	/// reftable.
	/// </summary>
	/// <param name="min">
	/// the minimum update index for log entries that appear in this
	///            reftable. This should be 1 higher than the prior reftable's
	///            <c>maxUpdateIndex</c> if this table will be used in a stack.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual ReftableWriter SetMinUpdateIndex(long min) {
		minUpdateIndex = min;
		return this;
	}

	/// <summary>
	/// Set the maximum update index for log entries that appear in this
	/// reftable.
	/// </summary>
	/// <param name="max">
	/// the maximum update index for log entries that appear in this
	///            reftable. This should be at least 1 higher than the prior
	///            reftable's <c>maxUpdateIndex</c> if this table will be used
	///            in a stack.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual ReftableWriter SetMaxUpdateIndex(long max) {
		maxUpdateIndex = max;
		return this;
	}

	/// <summary>
	/// Begin writing the reftable. Should be called only once. Call this
	/// if a stream was passed to the constructor.
	/// </summary>
	/// <returns><c>this</c></returns>
	public virtual ReftableWriter Begin() {
		if (@out != null) {
			throw new System.InvalidOperationException("begin() called twice.");
			//$NON-NLS-1$
		}
		refBlockSize = config.RefBlockSize;
		logBlockSize = config.LogBlockSize;
		restartInterval = config.RestartInterval;
		maxIndexLevels = config.MaxIndexLevels;
		alignBlocks = config.IsAlignBlocks;
		indexObjects = config.IsIndexObjects;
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

	/// <summary>
	/// Sort a collection of references and write them to the reftable.
	/// The input refs may not have duplicate names.
	/// </summary>
	/// <param name="refsToPack">references to sort and write.</param>
	/// <returns><c>this</c></returns>
	/// <exception cref="System.IO.IOException">if reftable cannot be written.</exception>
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

	/// <summary>Write one reference to the reftable.</summary>
	/// <param name="ref">the reference to store.</param>
	/// <exception cref="System.IO.IOException">if reftable cannot be written.</exception>
	/// <remarks>References must be passed in sorted order.</remarks>
	public virtual void WriteRef(Ref @ref) {
		WriteRef(@ref, maxUpdateIndex);
	}

	/// <summary>Write one reference to the reftable.</summary>
	/// <param name="ref">the reference to store.</param>
	/// <param name="updateIndex">
	/// the updateIndex that modified this reference. Must be
	///            <c>&gt;= minUpdateIndex</c> for this file.
	/// </param>
	/// <exception cref="System.IO.IOException">if reftable cannot be written.</exception>
	/// <remarks>References must be passed in sorted order.</remarks>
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
		if (indexObjects && !@ref.IsSymbolic) {
			IndexId(@ref.ObjectId, blockPos);
			IndexId(@ref.PeeledObjectId, blockPos);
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

	/// <summary>Write one reflog entry to the reftable.</summary>
	/// <param name="ref">name of the reference.</param>
	/// <param name="updateIndex">
	/// identifier of the transaction that created the log record. The
	///            <c>updateIndex</c> must be unique within the scope of
	///            <c>ref</c>, and must be within the bounds defined by
	///            <c>minUpdateIndex &lt;= updateIndex &lt;= maxUpdateIndex</c>.
	/// </param>
	/// <param name="who">committer of the reflog entry.</param>
	/// <param name="oldId">
	/// prior id; pass <see cref="ObjectId.ZeroId"/>
	///            for creations.
	/// </param>
	/// <param name="newId">
	/// new id; pass <see cref="ObjectId.ZeroId"/>
	///            for deletions.
	/// </param>
	/// <param name="message">optional message (may be null).</param>
	/// <exception cref="System.IO.IOException">if reftable cannot be written.</exception>
	/// <remarks>
	/// Reflog entries must be written in reference name and descending
	/// <c>updateIndex</c> (highest first) order.
	/// </remarks>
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

	/// <summary>Record deletion of one reflog entry in this reftable.</summary>
	/// <param name="ref">the ref to delete (hide) a reflog entry from.</param>
	/// <param name="updateIndex">the update index that must be hidden.</param>
	/// <exception cref="System.IO.IOException">if reftable cannot be written.</exception>
	/// <remarks>
	/// <para>
	/// The deletion can shadow an entry stored in a lower table in the stack.
	/// This is useful for <c>refs/stash</c> and dropping an entry from its
	/// reflog.
	/// </para><para>
	/// Deletion must be properly interleaved in sorted updateIndex order with
	/// any other logs written by
	/// <see cref="ReftableWriter.WriteLog"/>.</para>
	/// </remarks>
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

	/// <summary>Get an estimate of the current size in bytes of the reftable</summary>
	/// <returns>
	/// an estimate of the current size in bytes of the reftable, if it
	///         was finished right now. Estimate is only accurate if
	///         <see cref="ReftableConfig.IsIndexObjects"/>
	///         is <c>false</c> and
	///         <see cref="ReftableConfig.MaxIndexLevels"/>
	///         is <c>1</c>.
	/// </returns>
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

	/// <summary>Finish writing the reftable by writing its trailer.</summary>
	/// <returns><c>this</c></returns>
	/// <exception cref="System.IO.IOException">if reftable cannot be written.</exception>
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
			if (indexObjects && !obj2ref.IsEmpty && refs.idx.bytes > 0) {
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

	/// <summary>Get statistics of the last written reftable.</summary>
	/// <returns>statistics of the last written reftable.</returns>
	public virtual ReftableWriter.Stats GetStats() {
		return stats;
	}

	/// <summary>Statistics about a written reftable.</summary>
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

		/// <summary>Get ref block size</summary>
		/// <returns>number of bytes in a ref block.</returns>
		public virtual int RefBlockSize() {
			return refBlockSize;
		}

		/// <summary>Get log block size</summary>
		/// <returns>number of bytes to compress into a log block.</returns>
		public virtual int LogBlockSize() {
			return logBlockSize;
		}

		/// <summary>Get restart interval</summary>
		/// <returns>number of references between binary search markers.</returns>
		public virtual int RestartInterval() {
			return restartInterval;
		}

		/// <summary>Get smallest update index</summary>
		/// <returns>smallest update index contained in this reftable.</returns>
		public virtual long MinUpdateIndex() {
			return minUpdateIndex;
		}

		/// <summary>Get largest updated index</summary>
		/// <returns>largest update index contained in this reftable.</returns>
		public virtual long MaxUpdateIndex() {
			return maxUpdateIndex;
		}

		/// <summary>Get number of refs</summary>
		/// <returns>total number of references in the reftable.</returns>
		public virtual long RefCount() {
			return refCnt;
		}

		/// <summary>Get number of unique objects</summary>
		/// <returns>number of unique objects in the reftable.</returns>
		public virtual long ObjCount() {
			return objCnt;
		}

		/// <summary>Get number of log records</summary>
		/// <returns>total number of log records in the reftable.</returns>
		public virtual long LogCount() {
			return logCnt;
		}

		/// <summary>Get number of bytes for references</summary>
		/// <returns>number of bytes for references, including ref index.</returns>
		public virtual long RefBytes() {
			return refBytes;
		}

		/// <summary>Get number of bytes for objects</summary>
		/// <returns>number of bytes for objects, including object index.</returns>
		public virtual long ObjBytes() {
			return objBytes;
		}

		/// <summary>Get number of bytes for log</summary>
		/// <returns>number of bytes for log, including log index.</returns>
		public virtual long LogBytes() {
			return logBytes;
		}

		/// <summary>Get total number of bytes</summary>
		/// <returns>total number of bytes in the reftable.</returns>
		public virtual long TotalBytes() {
			return totalBytes;
		}

		/// <summary>Get number of padding bytes</summary>
		/// <returns>bytes of padding used to maintain block alignment.</returns>
		public virtual long PaddingBytes() {
			return paddingUsed;
		}

		/// <summary>Get size of ref index</summary>
		/// <returns>number of bytes in the ref index; 0 if no index was used.</returns>
		public virtual int RefIndexSize() {
			return refIndexSize;
		}

		/// <summary>Get number of ref index levels</summary>
		/// <returns>number of levels in the ref index.</returns>
		public virtual int RefIndexLevels() {
			return refIndexLevels;
		}

		/// <summary>Get size of object index</summary>
		/// <returns>number of bytes in the object index; 0 if no index.</returns>
		public virtual int ObjIndexSize() {
			return objIndexSize;
		}

		/// <summary>Get number of levels in object index</summary>
		/// <returns>number of levels in the object index.</returns>
		public virtual int ObjIndexLevels() {
			return objIndexLevels;
		}

		/// <summary>
		/// Get number of bytes required to uniquely identify all objects in the
		/// reftable
		/// </summary>
		/// <returns>
		/// number of bytes required to uniquely identify all objects in
		///         the reftable. Unique abbreviations in hex would be
		///         <c>2 * objIdLength()</c>.
		/// </returns>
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
