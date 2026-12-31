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
using IProgressMonitor = NGit.IProgressMonitor;
using JGitText = NGit.Internal.JGitText;
using NB = NGit.Util.NB;

/// <summary>Writes a collection of indexes as a multipack index.</summary>
/// <remarks>
/// See <see href="https://git-scm.com/docs/pack-format#_multi_pack_index_midx_files_have_the_following_format">multipack
/// index format spec</see>
/// </remarks>
public class MultiPackIndexWriter {
	[Sharpen.JavaName("LIMIT_31_BITS")] private const int Limit31Bits = unchecked((1 << 31) - 1);

	[Sharpen.JavaName("MIDX_HEADER_SIZE")] private const int MidxHeaderSize = 12;

	/// <summary>Data about the written multipack index</summary>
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

		/// <returns>bytesWritten</returns>
		public long BytesWritten() {
			return bytesWritten;
		}

		/// <returns>objectCount</returns>
		public int ObjectCount() {
			return objectCount;
		}

		/// <returns>packNames</returns>
		public List<string> PackNames() {
			return packNames;
		}

		/// <returns>checksum</returns>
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

	/// <summary>Writes the inputs in the multipack index format in the outputStream.</summary>
	/// <param name="monitor">progress monitor</param>
	/// <param name="outputStream">stream to write the multipack index file</param>
	/// <param name="data">
	/// a pack index merger with the data sources (in order) for this
	///            midx
	/// </param>
	/// <returns>data about the write (e.g. bytes written)</returns>
	/// <exception cref="System.IO.IOException">Error writing to the stream</exception>
	public virtual MultiPackIndexWriter.Result Write(IProgressMonitor monitor, OutputStream outputStream, PackIndexMerger data) {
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
				return new MultiPackIndexWriter.Result(expectedSize, data.UniqueObjectCount, data.PackNames, Base64.EncodeBytes(checksum));
			}
		}
		catch (InterruptedIOException e) {
			throw new System.IO.IOException(JGitText.Get().multiPackIndexWritingCancelled, e);
		}
	}

	private static long CalculateExpectedSize(List<MultiPackIndexWriter.ChunkHeader> chunks) {
		int chunkLookup = (chunks.Size() + 1) * MultiPackIndexConstants.ChunkLookupWidth;
		long chunkContent = chunks.Stream().MapToLong(new ToLongFunctionLambda<MultiPackIndexWriter.ChunkHeader>((c) => c.size)).Sum();
		return 12 + chunkLookup + chunkContent + 20;
	}

	private List<MultiPackIndexWriter.ChunkHeader> CreateChunkHeaders(PackIndexMerger data) {
		List<MultiPackIndexWriter.ChunkHeader> chunkHeaders = new ArrayList<MultiPackIndexWriter.ChunkHeader>();
		chunkHeaders.Add(new MultiPackIndexWriter.ChunkHeader(MultiPackIndexConstants.MidxChunkidOidfanout, MultiPackIndexConstants.MultipackIndexFanoutSize, new MultiPackIndexWriter.ChunkWriterLambda((a0_) => this.WriteFanoutTable(a0_))));
		chunkHeaders.Add(new MultiPackIndexWriter.ChunkHeader(MultiPackIndexConstants.MidxChunkidOidlookup, (long)data.UniqueObjectCount * Constants.ObjectIdLength, new MultiPackIndexWriter.ChunkWriterLambda((a0_) => this.WriteOidLookUp(a0_))));
		chunkHeaders.Add(new MultiPackIndexWriter.ChunkHeader(MultiPackIndexConstants.MidxChunkidObjectoffsets, 8L * data.UniqueObjectCount, new MultiPackIndexWriter.ChunkWriterLambda((a0_) => this.WriteObjectOffsets(a0_))));
		if (data.NeedsLargeOffsetsChunk()) {
			chunkHeaders.Add(new MultiPackIndexWriter.ChunkHeader(MultiPackIndexConstants.MidxChunkidLargeoffsets, 8L * data.OffsetsOver31BitsCount, new MultiPackIndexWriter.ChunkWriterLambda((a0_) => this.WriteObjectLargeOffsets(a0_))));
		}
		chunkHeaders.Add(new MultiPackIndexWriter.ChunkHeader(MultiPackIndexConstants.MidxChunkidRevindex, 4L * data.UniqueObjectCount, new MultiPackIndexWriter.ChunkWriterLambda((a0_) => this.WriteRidx(a0_))));
		chunkHeaders.Add(new MultiPackIndexWriter.ChunkHeader(MultiPackIndexConstants.MidxChunkidBitmappedpacks, 8L * data.GetPackCount(), new MultiPackIndexWriter.ChunkWriterLambda((a0_) => this.WriteBitmappedPackfiles(a0_))));
		int packNamesSize = data.PackNames.Stream().MapToInt(new ToIntFunctionLambda<string>((a0_) => a0_.Length)).Map(new IntUnaryOperatorLambda((i) => i + 1)).Sum();
		chunkHeaders.Add(new MultiPackIndexWriter.ChunkHeader(MultiPackIndexConstants.MidxChunkidPacknames, packNamesSize, new MultiPackIndexWriter.ChunkWriterLambda((a0_) => this.WritePackfileNames(a0_))));
		return chunkHeaders;
	}

	/// <summary>Write the first 12 bytes of the multipack index.</summary>
	/// <param name="out">output stream to write</param>
	/// <param name="numChunks">number of chunks this multipack index is going to have</param>
	/// <param name="packCount">number of packs covered by this multipack index</param>
	/// <exception cref="System.IO.IOException">error writing to the output stream</exception>
	/// <remarks>
	/// These bytes include things like magic number, version, number of
	/// chunks...
	/// </remarks>
	private void WriteHeader(CancellableDigestOutputStream @out, int numChunks, int packCount) {
		byte[] headerBuffer = new byte[MidxHeaderSize];
		NB.EncodeInt32(headerBuffer, 0, MultiPackIndexConstants.MidxSignature);
		byte[] buff = new byte[] { MultiPackIndexConstants.MidxVersion, MultiPackIndexConstants.OidHashVersion, (byte)numChunks, unchecked((byte)(0)) };
		JavaSystem.Arraycopy(buff, 0, headerBuffer, 4, 4);
		NB.EncodeInt32(headerBuffer, 8, packCount);
		@out.Write(headerBuffer, 0, headerBuffer.Length);
		@out.Flush();
	}

	/// <summary>
	/// Write a table of "chunkId, start-offset", with a special value "0,
	/// end-of-previous_chunk", to mark the end.
	/// </summary>
	/// <param name="out">output stream to write</param>
	/// <param name="chunkHeaders">list of chunks in the order they are expected to be written</param>
	/// <exception cref="System.IO.IOException">error writing to the output stream</exception>
	private void WriteChunkLookup(CancellableDigestOutputStream @out, List<MultiPackIndexWriter.ChunkHeader> chunkHeaders) {
		// first chunk will start at header + this lookup block
		long chunkStart = MidxHeaderSize + (long)(chunkHeaders.Size() + 1) * MultiPackIndexConstants.ChunkLookupWidth;
		byte[] chunkEntry = new byte[MultiPackIndexConstants.ChunkLookupWidth];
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

	/// <summary>Write the fanout table for the object ids</summary>
	/// <param name="ctx">write context</param>
	/// <exception cref="System.IO.IOException">error writing to the output stream</exception>
	/// <remarks>
	/// Table with 256 entries (one byte), where the ith entry, F[i], stores the
	/// number of OIDs with first byte at most i. Thus, F[255] stores the total
	/// number of objects.
	/// </remarks>
	private void WriteFanoutTable(MultiPackIndexWriter.WriteContext ctx) {
		byte[] tmp = new byte[4];
		int[] fanout = new int[256];
		Iterator<IMultiPackIndex.MutableEntry> iterator = ctx.data.BySha1Iterator();
		while (iterator.HasNext()) {
			IMultiPackIndex.MutableEntry e = iterator.Next();
			fanout[e.ObjectId.FirstByte & 0xff]++;
		}
		for (int i = 1; i < fanout.Length; i++) {
			fanout[i] += fanout[i - 1];
		}
		foreach (int n in fanout) {
			NB.EncodeInt32(tmp, 0, n);
			ctx.@out.Write(tmp, 0, 4);
		}
	}

	/// <summary>Write the OID lookup chunk</summary>
	/// <param name="ctx">write context</param>
	/// <exception cref="System.IO.IOException">error writing to the output stream</exception>
	/// <remarks>A list of OIDs in sha1 order.</remarks>
	private void WriteOidLookUp(MultiPackIndexWriter.WriteContext ctx) {
		byte[] tmp = new byte[Constants.ObjectIdLength];
		Iterator<IMultiPackIndex.MutableEntry> iterator = ctx.data.BySha1Iterator();
		while (iterator.HasNext()) {
			IMultiPackIndex.MutableEntry e = iterator.Next();
			e.ObjectId.CopyRawTo(tmp, 0);
			ctx.@out.Write(tmp, 0, Constants.ObjectIdLength);
		}
	}

	/// <summary>Write the object offsets chunk</summary>
	/// <param name="ctx">write context</param>
	/// <exception cref="System.IO.IOException">error writing to the output stream</exception>
	/// <remarks>
	/// A list of offsets, parallel to the list of OIDs. If the offset is too
	/// large (see <c>fitsIn31bits(long)</c>), this contains the position in
	/// the large offsets list (marked with a 1 in the most significant bit).
	/// </remarks>
	private void WriteObjectOffsets(MultiPackIndexWriter.WriteContext ctx) {
		byte[] entry = new byte[8];
		Iterator<IMultiPackIndex.MutableEntry> iterator = ctx.data.BySha1Iterator();
		while (iterator.HasNext()) {
			IMultiPackIndex.MutableEntry e = iterator.Next();
			NB.EncodeInt32(entry, 0, e.PackId);
			if (!ctx.data.NeedsLargeOffsetsChunk() || FitsIn31bits(e.Offset)) {
				NB.EncodeInt32(entry, 4, (int)e.Offset);
			}
			else {
				int offloadedPosition = ctx.largeOffsets.Append(e.Offset);
				NB.EncodeInt32(entry, 4, offloadedPosition | (1 << 31));
			}
			ctx.@out.Write(entry);
		}
	}

	/// <summary>Writes the reverse index chunk</summary>
	/// <param name="ctx">write context</param>
	/// <exception cref="System.IO.IOException">error writing to the output stream</exception>
	/// <remarks>
	/// This stores the position of the objects in the main index, ordered first
	/// by pack and then by offset
	/// </remarks>
	private void WriteRidx(MultiPackIndexWriter.WriteContext ctx) {
		int[] objsPerPack = ctx.data.ObjectsPerPack;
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
		Iterator<IMultiPackIndex.MutableEntry> iterator = ctx.data.BySha1Iterator();
		int midxPosition = 0;
		while (iterator.HasNext()) {
			IMultiPackIndex.MutableEntry e = iterator.Next();
			int packId = e.PackId;
			int idx = cursors[packId]++;
			packOffsets[packId][idx] = e.Offset;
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
		int[] objsPerPack = ctx.data.ObjectsPerPack;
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

	/// <summary>Write the large offset chunk</summary>
	/// <param name="ctx">writer context</param>
	/// <exception cref="System.IO.IOException">error writing to the output stream</exception>
	/// <remarks>
	/// A list of large offsets (long). The regular offset chunk will point to a
	/// position here.
	/// </remarks>
	private void WriteObjectLargeOffsets(MultiPackIndexWriter.WriteContext ctx) {
		ctx.@out.Write(ctx.largeOffsets.offsets, 0, ctx.largeOffsets.bytePosition);
	}

	/// <summary>Write the list of packfiles chunk</summary>
	/// <param name="ctx">writer context</param>
	/// <exception cref="System.IO.IOException">error writing to the output stream</exception>
	/// <remarks>List of packfiles (in lexicographical order) with an \0 at the end</remarks>
	private void WritePackfileNames(MultiPackIndexWriter.WriteContext ctx) {
		foreach (string packName in ctx.data.PackNames) {
			// Spec doesn't talk about encoding.
			ctx.@out.Write(packName.GetBytes(StandardCharsets.UTF_8));
			ctx.@out.Write(0);
		}
	}

	/// <summary>Write final checksum of the data written to the stream</summary>
	/// <param name="out">output stream used to write</param>
	/// <returns>the checksum (same value that is written as footer of the file)</returns>
	/// <exception cref="System.IO.IOException">error writing to the output stream</exception>
	private byte[] WriteCheckSum(CancellableDigestOutputStream @out) {
		byte[] checksum = @out.Digest;
		@out.Write(checksum);
		@out.Flush();
		return checksum;
	}

	/// <summary>
	/// If there is at least one offset value larger than 2^32-1, then the large
	/// offset chunk must exist, and offsets larger than 2^31-1 must be stored in
	/// it instead
	/// </summary>
	/// <param name="offset">object offset</param>
	/// <returns>true if the offset fits in 31 bits</returns>
	private static bool FitsIn31bits(long offset) {
		return offset <= Limit31Bits;
	}

	internal class LargeOffsets {
		internal readonly byte[] offsets;

		internal int bytePosition;

		internal LargeOffsets(int largeOffsetsCount) {
			offsets = new byte[largeOffsetsCount * 8];
			bytePosition = 0;
		}

		/// <summary>Add an offset to the large offset chunk</summary>
		/// <param name="largeOffset">a large offset</param>
		/// <returns>
		/// the position of the just inserted offset (as in number of
		///         offsets, NOT in bytes)
		/// </returns>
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

		internal readonly MultiPackIndexWriter.IChunkWriter writerFn;

		internal ChunkHeader(int chunkId, long size, MultiPackIndexWriter.IChunkWriter writerFn) {
			this.chunkId = chunkId;
			this.size = size;
			this.writerFn = writerFn;
		}

		/// <returns>chunkId</returns>
		public int ChunkId() {
			return chunkId;
		}

		/// <returns>size</returns>
		public long Size() {
			return size;
		}

		/// <returns>writerFn</returns>
		public MultiPackIndexWriter.IChunkWriter WriterFn() {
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

	[Sharpen.JavaName("ChunkWriter")]
	internal interface IChunkWriter {
		void Write(MultiPackIndexWriter.WriteContext ctx);
	}

	internal sealed class ChunkWriterLambda(System.Action<MultiPackIndexWriter.WriteContext> body) : IChunkWriter {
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
			this.largeOffsets = new MultiPackIndexWriter.LargeOffsets(data.OffsetsOver31BitsCount);
		}
	}
}
