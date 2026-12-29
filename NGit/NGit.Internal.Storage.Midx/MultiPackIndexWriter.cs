/*
 * Copyright (C) 2025, Google LLC
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Midx;

using Sharpen;
using Base64 = NGit.Util.Base64;
using CancellableDigestOutputStream = NGit.Internal.Storage.Io.CancellableDigestOutputStream;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using NB = NGit.Util.NB;
using ProgressMonitor = NGit.ProgressMonitor;

/*
 * Writes a collection of indexes as a multipack index.
 * <p>
 * See <a href=
 * "https://git-scm.com/docs/pack-format#_multi_pack_index_midx_files_have_the_following_format">multipack
 * index format spec</a>
 *
 * @since 7.2
 */
public class MultiPackIndexWriter {
	private const int LIMIT_31_BITS = unchecked((1 << 31) - 1);

	private const int MIDX_HEADER_SIZE = 12;

	/*
	 * Data about the written multipack index
	 *
	 * @param bytesWritten
	 *            byte-size of the multipack index
	 * @param objectCount
	 *            count objects in this midx (i.e. unique objects in the covered
	 *            packs)
	 * @param packNames
	 *            packNames
	 * @param checksum
	 *            checksum of the written midx
	 */
	public sealed class Result {
		internal readonly long bytesWritten;

		internal readonly int objectCount;

		internal readonly List<string> packNames;

		internal readonly string checksum;

		public Result(long bytesWritten, int objectCount, List<string> packNames, string checksum) {
			this.bytesWritten = bytesWritten;
			this.objectCount = objectCount;
			this.packNames = packNames;
			this.checksum = checksum;
		}

		/* @return bytesWritten */
		public long BytesWritten() {
			return bytesWritten;
		}

		/* @return objectCount */
		public int ObjectCount() {
			return objectCount;
		}

		/* @return packNames */
		public List<string> PackNames() {
			return packNames;
		}

		/* @return checksum */
		public string Checksum() {
			return checksum;
		}

		public override bool Equals(object o) {
			if (!(o is MultiPackIndexWriter.Result)) {
				return false;
			}
			MultiPackIndexWriter.Result other = (MultiPackIndexWriter.Result)o;
			return true && Objects.Equals(bytesWritten, other.bytesWritten) && Objects.Equals(objectCount, other.objectCount) && Objects.Equals(packNames, other.packNames) && Objects.Equals(checksum, other.checksum);
		}

		public override int GetHashCode() {
			return Objects.Hash(bytesWritten, objectCount, packNames, checksum);
		}

		public override string ToString() {
			return "Result[" + "bytesWritten=" + bytesWritten + ", objectCount=" + objectCount + ", packNames=" + packNames + ", checksum=" + checksum + "]";
		}
	}

	/*
	 * Writes the inputs in the multipack index format in the outputStream.
	 *
	 * @param monitor
	 *            progress monitor
	 * @param outputStream
	 *            stream to write the multipack index file
	 * @param data
	 *            a pack index merger with the data sources (in order) for this
	 *            midx
	 * @return data about the write (e.g. bytes written)
	 * @throws IOException
	 *             Error writing to the stream
	 */
	public virtual MultiPackIndexWriter.Result Write(ProgressMonitor monitor, OutputStream outputStream, PackIndexMerger data) {
		// List of chunks in the order they need to be written
		List<MultiPackIndexWriter.ChunkHeader> chunkHeaders = CreateChunkHeaders(data);
		long expectedSize = CalculateExpectedSize(chunkHeaders);
		try {
			using (CancellableDigestOutputStream @out = new CancellableDigestOutputStream(monitor, outputStream))
			{
				WriteHeader(@out, chunkHeaders.Size(), data.GetPackCount());
				WriteChunkLookup(@out, chunkHeaders);
				monitor.BeginTask("Writing midx chunks", chunkHeaders.Size());
				MultiPackIndexWriter.WriteContext ctx = new MultiPackIndexWriter.WriteContext(@out, data);
				foreach (MultiPackIndexWriter.ChunkHeader chunk in chunkHeaders) {
					chunk.writerFn.Write(ctx);
					monitor.Update(1);
				}
				monitor.EndTask();
				byte[] checksum = WriteCheckSum(@out);
				if (expectedSize != @out.Length()) {
					throw new System.InvalidOperationException(Strings.Format(JGitText.Get().multiPackIndexUnexpectedSize, Long.ValueOf(expectedSize), Long.ValueOf(@out.Length())));
				}
				return new MultiPackIndexWriter.Result(expectedSize, data.GetUniqueObjectCount(), data.GetPackNames(), Base64.EncodeBytes(checksum));
			}
		}
		catch (InterruptedIOException e) {
			throw new System.IO.IOException(JGitText.Get().multiPackIndexWritingCancelled, e);
		}
	}

	private static long CalculateExpectedSize(List<MultiPackIndexWriter.ChunkHeader> chunks) {
		int chunkLookup = (chunks.Size() + 1) * MultiPackIndexConstants.CHUNK_LOOKUP_WIDTH;
		long chunkContent = chunks.Stream().MapToLong(new ToLongFunctionLambda<MultiPackIndexWriter.ChunkHeader>((c) => c.size)).Sum();
		return 12 + chunkLookup + chunkContent + 20;
	}

	private List<MultiPackIndexWriter.ChunkHeader> CreateChunkHeaders(PackIndexMerger data) {
		List<MultiPackIndexWriter.ChunkHeader> chunkHeaders = new ArrayList<MultiPackIndexWriter.ChunkHeader>();
		chunkHeaders.Add(new MultiPackIndexWriter.ChunkHeader(MultiPackIndexConstants.MIDX_CHUNKID_OIDFANOUT, MultiPackIndexConstants.MULTIPACK_INDEX_FANOUT_SIZE, new MultiPackIndexWriter.ChunkWriterLambda((a0_) => this.WriteFanoutTable(a0_))));
		chunkHeaders.Add(new MultiPackIndexWriter.ChunkHeader(MultiPackIndexConstants.MIDX_CHUNKID_OIDLOOKUP, (long)data.GetUniqueObjectCount() * Constants.OBJECT_ID_LENGTH, new MultiPackIndexWriter.ChunkWriterLambda((a0_) => this.WriteOidLookUp(a0_))));
		chunkHeaders.Add(new MultiPackIndexWriter.ChunkHeader(MultiPackIndexConstants.MIDX_CHUNKID_OBJECTOFFSETS, 8L * data.GetUniqueObjectCount(), new MultiPackIndexWriter.ChunkWriterLambda((a0_) => this.WriteObjectOffsets(a0_))));
		if (data.NeedsLargeOffsetsChunk()) {
			chunkHeaders.Add(new MultiPackIndexWriter.ChunkHeader(MultiPackIndexConstants.MIDX_CHUNKID_LARGEOFFSETS, 8L * data.GetOffsetsOver31BitsCount(), new MultiPackIndexWriter.ChunkWriterLambda((a0_) => this.WriteObjectLargeOffsets(a0_))));
		}
		chunkHeaders.Add(new MultiPackIndexWriter.ChunkHeader(MultiPackIndexConstants.MIDX_CHUNKID_REVINDEX, 4L * data.GetUniqueObjectCount(), new MultiPackIndexWriter.ChunkWriterLambda((a0_) => this.WriteRidx(a0_))));
		chunkHeaders.Add(new MultiPackIndexWriter.ChunkHeader(MultiPackIndexConstants.MIDX_CHUNKID_BITMAPPEDPACKS, 8L * data.GetPackCount(), new MultiPackIndexWriter.ChunkWriterLambda((a0_) => this.WriteBitmappedPackfiles(a0_))));
		int packNamesSize = data.GetPackNames().Stream().MapToInt(new ToIntFunctionLambda<string>((a0_) => a0_.Length)).Map(new IntUnaryOperatorLambda((i) => i + 1)).Sum();
		chunkHeaders.Add(new MultiPackIndexWriter.ChunkHeader(MultiPackIndexConstants.MIDX_CHUNKID_PACKNAMES, packNamesSize, new MultiPackIndexWriter.ChunkWriterLambda((a0_) => this.WritePackfileNames(a0_))));
		return chunkHeaders;
	}

	/*
	 * Write the first 12 bytes of the multipack index.
	 * <p>
	 * These bytes include things like magic number, version, number of
	 * chunks...
	 *
	 * @param out
	 *            output stream to write
	 * @param numChunks
	 *            number of chunks this multipack index is going to have
	 * @param packCount
	 *            number of packs covered by this multipack index
	 * @throws IOException
	 *             error writing to the output stream
	 */
	private void WriteHeader(CancellableDigestOutputStream @out, int numChunks, int packCount) {
		byte[] headerBuffer = new byte[MIDX_HEADER_SIZE];
		NB.EncodeInt32(headerBuffer, 0, MultiPackIndexConstants.MIDX_SIGNATURE);
		byte[] buff = new byte[] { MultiPackIndexConstants.MIDX_VERSION, MultiPackIndexConstants.OID_HASH_VERSION, (byte)numChunks, unchecked((byte)(0)) };
		JavaSystem.Arraycopy(buff, 0, headerBuffer, 4, 4);
		NB.EncodeInt32(headerBuffer, 8, packCount);
		@out.Write(headerBuffer, 0, headerBuffer.Length);
		@out.Flush();
	}

	/*
	 * Write a table of "chunkId, start-offset", with a special value "0,
	 * end-of-previous_chunk", to mark the end.
	 *
	 * @param out
	 *            output stream to write
	 * @param chunkHeaders
	 *            list of chunks in the order they are expected to be written
	 * @throws IOException
	 *             error writing to the output stream
	 */
	private void WriteChunkLookup(CancellableDigestOutputStream @out, List<MultiPackIndexWriter.ChunkHeader> chunkHeaders) {
		// first chunk will start at header + this lookup block
		long chunkStart = MIDX_HEADER_SIZE + (long)(chunkHeaders.Size() + 1) * MultiPackIndexConstants.CHUNK_LOOKUP_WIDTH;
		byte[] chunkEntry = new byte[MultiPackIndexConstants.CHUNK_LOOKUP_WIDTH];
		foreach (MultiPackIndexWriter.ChunkHeader chunkHeader in chunkHeaders) {
			NB.EncodeInt32(chunkEntry, 0, chunkHeader.chunkId);
			NB.EncodeInt64(chunkEntry, 4, chunkStart);
			@out.Write(chunkEntry);
			chunkStart += chunkHeader.size;
		}
		// Terminating label for the block
		// (chunkid 0, offset where the next block would start)
		NB.EncodeInt32(chunkEntry, 0, 0);
		NB.EncodeInt64(chunkEntry, 4, chunkStart);
		@out.Write(chunkEntry);
	}

	/*
	 * Write the fanout table for the object ids
	 * <p>
	 * Table with 256 entries (one byte), where the ith entry, F[i], stores the
	 * number of OIDs with first byte at most i. Thus, F[255] stores the total
	 * number of objects.
	 *
	 * @param ctx
	 *            write context
	 * @throws IOException
	 *             error writing to the output stream
	 */
	private void WriteFanoutTable(MultiPackIndexWriter.WriteContext ctx) {
		byte[] tmp = new byte[4];
		int[] fanout = new int[256];
		Iterator<MultiPackIndex.MutableEntry> iterator = ctx.data.BySha1Iterator();
		while (iterator.HasNext()) {
			MultiPackIndex.MutableEntry e = iterator.Next();
			fanout[e.GetObjectId().GetFirstByte() & 0xff]++;
		}
		for (int i = 1; i < fanout.Length; i++) {
			fanout[i] += fanout[i - 1];
		}
		foreach (int n in fanout) {
			NB.EncodeInt32(tmp, 0, n);
			ctx.@out.Write(tmp, 0, 4);
		}
	}

	/*
	 * Write the OID lookup chunk
	 * <p>
	 * A list of OIDs in sha1 order.
	 *
	 * @param ctx
	 *            write context
	 * @throws IOException
	 *             error writing to the output stream
	 */
	private void WriteOidLookUp(MultiPackIndexWriter.WriteContext ctx) {
		byte[] tmp = new byte[Constants.OBJECT_ID_LENGTH];
		Iterator<MultiPackIndex.MutableEntry> iterator = ctx.data.BySha1Iterator();
		while (iterator.HasNext()) {
			MultiPackIndex.MutableEntry e = iterator.Next();
			e.GetObjectId().CopyRawTo(tmp, 0);
			ctx.@out.Write(tmp, 0, Constants.OBJECT_ID_LENGTH);
		}
	}

	/*
	 * Write the object offsets chunk
	 * <p>
	 * A list of offsets, parallel to the list of OIDs. If the offset is too
	 * large (see {@link #fitsIn31bits(long)}), this contains the position in
	 * the large offsets list (marked with a 1 in the most significant bit).
	 *
	 * @param ctx
	 *            write context
	 * @throws IOException
	 *             error writing to the output stream
	 */
	private void WriteObjectOffsets(MultiPackIndexWriter.WriteContext ctx) {
		byte[] entry = new byte[8];
		Iterator<MultiPackIndex.MutableEntry> iterator = ctx.data.BySha1Iterator();
		while (iterator.HasNext()) {
			MultiPackIndex.MutableEntry e = iterator.Next();
			NB.EncodeInt32(entry, 0, e.GetPackId());
			if (!ctx.data.NeedsLargeOffsetsChunk() || FitsIn31bits(e.GetOffset())) {
				NB.EncodeInt32(entry, 4, (int)e.GetOffset());
			}
			else {
				int offloadedPosition = ctx.largeOffsets.Append(e.GetOffset());
				NB.EncodeInt32(entry, 4, offloadedPosition | (1 << 31));
			}
			ctx.@out.Write(entry);
		}
	}

	/*
	 * Writes the reverse index chunk
	 * <p>
	 * This stores the position of the objects in the main index, ordered first
	 * by pack and then by offset
	 *
	 * @param ctx
	 *            write context
	 * @throws IOException
	 *             error writing to the output stream
	 */
	private void WriteRidx(MultiPackIndexWriter.WriteContext ctx) {
		int[] objsPerPack = ctx.data.GetObjectsPerPack();
		int packCount = objsPerPack.Length;
		long[][] packOffsets = new long[packCount][];
		int[][] packPositions = new int[packCount][];
		int[] cursors = new int[packCount];
		for (int i = 0; i < packCount; i++) {
			if (objsPerPack[i] > 0) {
				packOffsets[i] = new long[objsPerPack[i]];
				packPositions[i] = new int[objsPerPack[i]];
			}
		}
		Iterator<MultiPackIndex.MutableEntry> iterator = ctx.data.BySha1Iterator();
		int midxPosition = 0;
		while (iterator.HasNext()) {
			MultiPackIndex.MutableEntry e = iterator.Next();
			int packId = e.GetPackId();
			int idx = cursors[packId]++;
			packOffsets[packId][idx] = e.GetOffset();
			packPositions[packId][idx] = midxPosition++;
		}
		for (int i = 0; i < packCount; i++) {
			int count = cursors[i];
			if (count == 0) {
				continue;
			}
			long[] offsets = packOffsets[i];
			int[] positions = packPositions[i];
			SortByOffset(offsets, positions, count);
			byte[] ridxForPack = new byte[4 * count];
			for (int j = 0; j < count; j++) {
				NB.EncodeInt32(ridxForPack, j * 4, positions[j]);
			}
			ctx.@out.Write(ridxForPack);
			// Release per-pack sort buffers immediately.
			packOffsets[i] = null;
			packPositions[i] = null;
		}
	}

	private static void SortByOffset(long[] offsets, int[] positions, int len) {
		QuickSort(offsets, positions, 0, len - 1);
	}

	private static void QuickSort(long[] offsets, int[] positions, int low, int high) {
		while (low < high) {
			long pivot = offsets[(low + high) >>> 1];
			int i = low;
			int j = high;
			while (i <= j) {
				while (offsets[i] < pivot) {
					i++;
				}
				while (offsets[j] > pivot) {
					j--;
				}
				if (i <= j) {
					Swap(offsets, positions, i, j);
					i++;
					j--;
				}
			}
			// Recurse on the smaller partition to bound stack depth to O(log n).
			if (j - low < high - i) {
				if (low < j) {
					QuickSort(offsets, positions, low, j);
				}
				low = i;
			}
			else {
				if (i < high) {
					QuickSort(offsets, positions, i, high);
				}
				high = j;
			}
		}
	}

	private static void Swap(long[] offsets, int[] positions, int a, int b) {
		long tmpOff = offsets[a];
		offsets[a] = offsets[b];
		offsets[b] = tmpOff;
		int tmpPos = positions[a];
		positions[a] = positions[b];
		positions[b] = tmpPos;
	}

	private void WriteBitmappedPackfiles(MultiPackIndexWriter.WriteContext ctx) {
		int[] objsPerPack = ctx.data.GetObjectsPerPack();
		byte[] buffer = new byte[8 * objsPerPack.Length];
		int bufferPos = 0;
		int accruedBitmapPositions = 0;
		for (int pack = 0; pack < objsPerPack.Length; pack++) {
			NB.EncodeInt32(buffer, bufferPos, accruedBitmapPositions);
			NB.EncodeInt32(buffer, bufferPos + 4, objsPerPack[pack]);
			accruedBitmapPositions += objsPerPack[pack];
			bufferPos += 8;
		}
		ctx.@out.Write(buffer);
	}

	/*
	 * Write the large offset chunk
	 * <p>
	 * A list of large offsets (long). The regular offset chunk will point to a
	 * position here.
	 *
	 * @param ctx
	 *            writer context
	 * @throws IOException
	 *             error writing to the output stream
	 */
	private void WriteObjectLargeOffsets(MultiPackIndexWriter.WriteContext ctx) {
		ctx.@out.Write(ctx.largeOffsets.offsets, 0, ctx.largeOffsets.bytePosition);
	}

	/*
	 * Write the list of packfiles chunk
	 * <p>
	 * List of packfiles (in lexicographical order) with an \0 at the end
	 *
	 * @param ctx
	 *            writer context
	 * @throws IOException
	 *             error writing to the output stream
	 */
	private void WritePackfileNames(MultiPackIndexWriter.WriteContext ctx) {
		foreach (string packName in ctx.data.GetPackNames()) {
			// Spec doesn't talk about encoding.
			ctx.@out.Write(packName.GetBytes(StandardCharsets.UTF_8));
			ctx.@out.Write(0);
		}
	}

	/*
	 * Write final checksum of the data written to the stream
	 *
	 * @param out
	 *            output stream used to write
	 * @return the checksum (same value that is written as footer of the file)
	 * @throws IOException
	 *             error writing to the output stream
	 */
	private byte[] WriteCheckSum(CancellableDigestOutputStream @out) {
		byte[] checksum = @out.GetDigest();
		@out.Write(checksum);
		@out.Flush();
		return checksum;
	}

	/*
	 * If there is at least one offset value larger than 2^32-1, then the large
	 * offset chunk must exist, and offsets larger than 2^31-1 must be stored in
	 * it instead
	 *
	 * @param offset
	 *            object offset
	 *
	 * @return true if the offset fits in 31 bits
	 */
	private static bool FitsIn31bits(long offset) {
		return offset <= LIMIT_31_BITS;
	}

	internal class LargeOffsets {
		internal readonly byte[] offsets;

		internal int bytePosition;

		internal LargeOffsets(int largeOffsetsCount) {
			offsets = new byte[largeOffsetsCount * 8];
			bytePosition = 0;
		}

		/*
		 * Add an offset to the large offset chunk
		 *
		 * @param largeOffset
		 *            a large offset
		 * @return the position of the just inserted offset (as in number of
		 *         offsets, NOT in bytes)
		 */
		internal virtual int Append(long largeOffset) {
			int at = bytePosition;
			NB.EncodeInt64(offsets, at, largeOffset);
			bytePosition += 8;
			return at / 8;
		}
	}

	internal sealed class ChunkHeader {
		internal readonly int chunkId;

		internal readonly long size;

		internal readonly MultiPackIndexWriter.ChunkWriter writerFn;

		internal ChunkHeader(int chunkId, long size, MultiPackIndexWriter.ChunkWriter writerFn) {
			this.chunkId = chunkId;
			this.size = size;
			this.writerFn = writerFn;
		}

		/* @return chunkId */
		public int ChunkId() {
			return chunkId;
		}

		/* @return size */
		public long Size() {
			return size;
		}

		/* @return writerFn */
		public MultiPackIndexWriter.ChunkWriter WriterFn() {
			return writerFn;
		}

		public override bool Equals(object o) {
			if (!(o is MultiPackIndexWriter.ChunkHeader)) {
				return false;
			}
			MultiPackIndexWriter.ChunkHeader other = (MultiPackIndexWriter.ChunkHeader)o;
			return true && Objects.Equals(chunkId, other.chunkId) && Objects.Equals(size, other.size) && Objects.Equals(writerFn, other.writerFn);
		}

		public override int GetHashCode() {
			return Objects.Hash(chunkId, size, writerFn);
		}

		public override string ToString() {
			return "ChunkHeader[" + "chunkId=" + chunkId + ", size=" + size + ", writerFn=" + writerFn + "]";
		}
	}

	internal interface ChunkWriter {
		void Write(MultiPackIndexWriter.WriteContext ctx);
	}

	internal sealed class ChunkWriterLambda(System.Action<MultiPackIndexWriter.WriteContext> body) : ChunkWriter {
		public void Write(MultiPackIndexWriter.WriteContext a0) {
			body(a0);
		}
	}

	internal class WriteContext {
		internal readonly CancellableDigestOutputStream @out;

		internal readonly PackIndexMerger data;

		internal readonly MultiPackIndexWriter.LargeOffsets largeOffsets;

		internal WriteContext(CancellableDigestOutputStream @out, PackIndexMerger data) {
			this.@out = @out;
			this.data = data;
			this.largeOffsets = new MultiPackIndexWriter.LargeOffsets(data.GetOffsetsOver31BitsCount());
		}
	}
}
