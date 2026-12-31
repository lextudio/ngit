/*
 * Copyright (C) 2024, GerritForge Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Midx;

using Sharpen;
using Constants = NGit.Constants;
using IO = NGit.Util.IO;
using JGitText = NGit.Internal.JGitText;
using NB = NGit.Util.NB;
using SilentFileInputStream = NGit.Util.Io.SilentFileInputStream;

/// <summary>The loader returns the representation of the MultiPackIndex file content.</summary>
public class MultiPackIndexLoader {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(MultiPackIndexLoader));

	/// <summary>Open an existing MultiPackIndex file for reading.</summary>
	/// <param name="midxFile">existing multi-pack-index to read.</param>
	/// <returns>a copy of the multi-pack-index file in memory</returns>
	/// <exception cref="System.IO.FileNotFoundException">the file does not exist.</exception>
	/// <exception cref="MultiPackIndexLoader.MultiPackIndexFormatException">MultiPackIndex file's format is different from we expected.</exception>
	/// <exception cref="System.IO.IOException">
	/// the file exists but could not be read due to security errors
	///             or unexpected data corruption.
	/// </exception>
	/// <remarks>
	/// The format of the file will be automatically detected and a proper access
	/// implementation for that format will be constructed and returned to the
	/// caller. The file may or may not be held open by the returned instance.
	/// </remarks>
	public static MultiPackIndex Open(File midxFile) {
		using (SilentFileInputStream fd = new SilentFileInputStream(midxFile))
		using (InputStream @in = new BufferedInputStream(fd))
		{
			try {
				return Read(@in);
			}
			catch (MultiPackIndexLoader.MultiPackIndexFormatException fe) {
				throw fe;
			}
			catch (System.IO.IOException ioe) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unreadableMIDX, midxFile.GetAbsolutePath()), ioe);
			}
		}
	}

	/// <summary>Read an existing MultiPackIndex file from a buffered stream.</summary>
	/// <param name="fd">
	/// stream to read the multipack-index file from. The stream must be
	///            buffered as some small IOs are performed against the stream.
	///            The caller is responsible for closing the stream.
	/// </param>
	/// <returns>a copy of the MultiPackIndex file in memory</returns>
	/// <exception cref="MultiPackIndexLoader.MultiPackIndexFormatException">
	/// the MultiPackIndex file's format is different from we
	///             expected.
	/// </exception>
	/// <exception cref="System.IO.IOException">the stream cannot be read.</exception>
	/// <remarks>
	/// The format of the file will be automatically detected and a proper access
	/// implementation for that format will be constructed and returned to the
	/// caller. The file may or may not be held open by the returned instance.
	/// </remarks>
	public static MultiPackIndex Read(InputStream fd) {
		byte[] hdr = new byte[12];
		IO.ReadFully(fd, hdr, 0, hdr.Length);
		int magic = NB.DecodeInt32(hdr, 0);
		if (magic != MultiPackIndexConstants.MIDX_SIGNATURE) {
			throw new MultiPackIndexLoader.MultiPackIndexFormatException(JGitText.Get().notAMIDX);
		}
		// Check MultiPackIndex version
		int v = (sbyte)hdr[4];
		if (v != 1) {
			throw new MultiPackIndexLoader.MultiPackIndexFormatException(MessageFormat.Format(JGitText.Get().unsupportedMIDXVersion, Integer.ValueOf(v)));
		}
		// Read the object Id version (1 byte)
		// 1 => SHA-1
		// 2 => SHA-256
		// TODO: If the hash type does not match the repository's hash
		// algorithm,
		// the multi-pack-index file should be ignored with a warning
		// presented to the user.
		int commitIdVersion = (sbyte)hdr[5];
		if (commitIdVersion != 1) {
			throw new MultiPackIndexLoader.MultiPackIndexFormatException(JGitText.Get().incorrectOBJECT_ID_LENGTH);
		}
		// Read the number of "chunkOffsets" (1 byte)
		int chunkCount = (sbyte)hdr[6];
		// Read the number of multi-pack-index files (1 byte)
		// This value is currently always zero.
		// TODO populate this
		// int numberOfMultiPackIndexFiles = hdr[7];
		// Number of packfiles (4 bytes)
		int packCount = NB.DecodeInt32(hdr, 8);
		byte[] lookupBuffer = new byte[MultiPackIndexConstants.CHUNK_LOOKUP_WIDTH * (chunkCount + 1)];
		IO.ReadFully(fd, lookupBuffer, 0, lookupBuffer.Length);
		List<MultiPackIndexLoader.ChunkSegment> chunks = new ArrayList<MultiPackIndexLoader.ChunkSegment>(chunkCount + 1);
		for (int i = 0; i <= chunkCount; i++) {
			// chunks[chunkCount] is just a marker, in order to record the
			// length of the last chunk.
			int id = NB.DecodeInt32(lookupBuffer, i * 12);
			long offset = NB.DecodeInt64(lookupBuffer, i * 12 + 4);
			chunks.Add(new MultiPackIndexLoader.ChunkSegment(id, offset));
		}
		MultiPackIndexLoader.MultiPackIndexBuilder builder = MultiPackIndexLoader.MultiPackIndexBuilder.Builder();
		builder.SetPackCount(packCount);
		byte[] pendingOidLookup = null;
		for (int i = 0; i < chunkCount; i++) {
			long chunkOffset = chunks.Get(i).offset;
			int chunkId = chunks.Get(i).id;
			long len = chunks.Get(i + 1).offset - chunkOffset;
			switch (chunkId) {
			case MultiPackIndexConstants.MIDX_CHUNKID_OIDFANOUT:
				builder.AddOidFanout(ReadChunk(fd, chunkId, len));
				if (pendingOidLookup != null) {
					builder.AddOidLookUp(ReadOidLookupBuckets(new ByteArrayInputStream(pendingOidLookup), builder.OidBucketFanout, builder.HashLength, MultiPackIndexConstants.MIDX_CHUNKID_OIDLOOKUP, pendingOidLookup.Length));
					pendingOidLookup = null;
				}
				break;
			case MultiPackIndexConstants.MIDX_CHUNKID_OIDLOOKUP:
				if (builder.HasOidFanout()) {
					builder.AddOidLookUp(ReadOidLookupBuckets(fd, builder.OidBucketFanout, builder.HashLength, chunkId, len));
				}
				else {
					// OIDF has not been seen yet (the spec allows chunks in any
					// order, though CGit and JGit write OIDF before OIDL). Keep
					// the flat chunk temporarily until OIDF arrives.
					if (pendingOidLookup != null) {
						throw new MultiPackIndexLoader.MultiPackIndexFormatException(MessageFormat.Format(JGitText.Get().midxChunkRepeated, Integer.ToHexString(chunkId)));
					}
					pendingOidLookup = ReadChunk(fd, chunkId, len);
				}
				break;
			case MultiPackIndexConstants.MIDX_CHUNKID_PACKNAMES:
				builder.AddPackNames(ReadChunk(fd, chunkId, len));
				break;
			case MultiPackIndexConstants.MIDX_CHUNKID_BITMAPPEDPACKS:
				builder.AddBitmappedPacks(ReadChunk(fd, chunkId, len));
				break;
			case MultiPackIndexConstants.MIDX_CHUNKID_OBJECTOFFSETS:
				builder.AddObjectOffsets(ReadChunk(fd, chunkId, len));
				break;
			case MultiPackIndexConstants.MIDX_CHUNKID_LARGEOFFSETS:
				builder.AddObjectLargeOffsets(ReadChunk(fd, chunkId, len));
				break;
			case MultiPackIndexConstants.MIDX_CHUNKID_REVINDEX:
				builder.AddReverseIndex(ReadChunk(fd, chunkId, len));
				break;
			default:
				LOG.Warn(MessageFormat.Format(JGitText.Get().midxChunkUnknown, Integer.ToHexString(chunkId)));
				IO.SkipFully(fd, len);
				break;
			}
		}
		byte[] checksum = new byte[20];
		IO.ReadFully(fd, checksum, 0, 20);
		builder.AddChecksum(checksum);
		return builder.Build();
	}

	private static byte[] ReadChunk(InputStream fd, int chunkId, long len) {
		if (len > Integer.MAX_VALUE - 8) {
			// http://stackoverflow.com/a/8381338
			throw new MultiPackIndexLoader.MultiPackIndexFormatException(MessageFormat.Format(JGitText.Get().midxChunkTooBig, Integer.ValueOf(chunkId), Long.ValueOf(len)));
		}
		byte[] buffer = new byte[(int)len];
		IO.ReadFully(fd, buffer, 0, buffer.Length);
		return buffer;
	}

	private static byte[][] ReadOidLookupBuckets(InputStream fd, int[] fanoutTable, int hashLen, int chunkId, long len) {
		long expectedLen = (long)fanoutTable[255] * hashLen;
		if (expectedLen != len) {
			throw new MultiPackIndexLoader.MultiPackIndexFormatException(MessageFormat.Format(JGitText.Get().expectedGot, Long.ValueOf(expectedLen), Long.ValueOf(len)));
		}
		byte[][] buckets = new byte[256][];
		int prev = 0;
		for (int b = 0; b < 256; b++) {
			int count = fanoutTable[b] - prev;
			long bucketLen = (long)count * hashLen;
			if (bucketLen > Integer.MAX_VALUE - 8) {
				throw new MultiPackIndexLoader.MultiPackIndexFormatException(MessageFormat.Format(JGitText.Get().midxChunkTooBig, Integer.ValueOf(chunkId), Long.ValueOf(bucketLen)));
			}
			if (bucketLen == 0) {
				buckets[b] = MultiPackIndexV1.EMPTY_BUCKET;
			}
			else {
				byte[] bucket = new byte[(int)bucketLen];
				IO.ReadFully(fd, bucket, 0, bucket.Length);
				buckets[b] = bucket;
			}
			prev = fanoutTable[b];
		}
		return buckets;
	}

	internal sealed class ChunkSegment {
		internal readonly int id;

		internal readonly long offset;

		internal ChunkSegment(int id, long offset) {
			this.id = id;
			this.offset = offset;
		}

		/// <returns>id</returns>
		public int Id() {
			return id;
		}

		/// <returns>offset</returns>
		public long Offset() {
			return offset;
		}

		public override bool Equals(object o) {
			if (!(o is MultiPackIndexLoader.ChunkSegment)) {
				return false;
			}
			MultiPackIndexLoader.ChunkSegment other = (MultiPackIndexLoader.ChunkSegment)o;
			return true && Objects.Equals(id, other.id) && Objects.Equals(offset, other.offset);
		}

		public override int GetHashCode() {
			return Objects.Hash(id, offset);
		}

		public override string ToString() {
			return "ChunkSegment[" + "id=" + id + ", offset=" + offset + "]";
		}
	}

	/// <summary>Accumulate byte[] of the different chunks, to build a multipack index</summary>
	// Visible for testing
	internal class MultiPackIndexBuilder {
		internal readonly int hashLength;

		internal int packCount;

		internal int[] oidBucketFanout;

		internal byte[][] oidBuckets;

		internal string[] packNames;

		internal byte[] bitmappedPackfiles;

		internal byte[] objectOffsets;

		// Optional
		internal byte[] largeObjectOffsets;

		// Optional
		internal byte[] bitmapPackOrder;

		internal byte[] checksum;

		internal MultiPackIndexBuilder(int hashLength) {
			this.hashLength = hashLength;
		}

		/// <summary>Create builder</summary>
		/// <returns>A builder of <see cref="MultiPackIndex"/>.</returns>
		internal static MultiPackIndexLoader.MultiPackIndexBuilder Builder() {
			return new MultiPackIndexLoader.MultiPackIndexBuilder(Constants.OBJECT_ID_LENGTH);
		}

		internal virtual MultiPackIndexLoader.MultiPackIndexBuilder SetPackCount(int packCount) {
			this.packCount = packCount;
			return this;
		}

		internal virtual MultiPackIndexLoader.MultiPackIndexBuilder AddOidFanout(byte[] buffer) {
			AssertChunkNotSeenYet(oidBucketFanout, MultiPackIndexConstants.MIDX_CHUNKID_OIDFANOUT);
			oidBucketFanout = MultiPackIndexV1.ParseFanoutTable(buffer);
			return this;
		}

		internal virtual bool HasOidFanout() {
			return oidBucketFanout != null;
		}

		internal virtual int HashLength => hashLength;

		internal virtual int[] OidBucketFanout => oidBucketFanout;

		internal virtual MultiPackIndexLoader.MultiPackIndexBuilder AddOidLookUp(byte[][] buckets) {
			AssertChunkNotSeenYet(oidBuckets, MultiPackIndexConstants.MIDX_CHUNKID_OIDLOOKUP);
			oidBuckets = buckets;
			return this;
		}

		internal virtual MultiPackIndexLoader.MultiPackIndexBuilder AddPackNames(byte[] buffer) {
			AssertChunkNotSeenYet(packNames, MultiPackIndexConstants.MIDX_CHUNKID_PACKNAMES);
			packNames = (Strings.New(buffer, StandardCharsets.UTF_8)).SplitRegex("\u0000");
			//$NON-NLS-1$
			return this;
		}

		internal virtual MultiPackIndexLoader.MultiPackIndexBuilder AddBitmappedPacks(byte[] buffer) {
			AssertChunkNotSeenYet(bitmappedPackfiles, MultiPackIndexConstants.MIDX_CHUNKID_BITMAPPEDPACKS);
			bitmappedPackfiles = buffer;
			return this;
		}

		internal virtual MultiPackIndexLoader.MultiPackIndexBuilder AddObjectOffsets(byte[] buffer) {
			AssertChunkNotSeenYet(objectOffsets, MultiPackIndexConstants.MIDX_CHUNKID_OBJECTOFFSETS);
			objectOffsets = buffer;
			return this;
		}

		internal virtual MultiPackIndexLoader.MultiPackIndexBuilder AddObjectLargeOffsets(byte[] buffer) {
			AssertChunkNotSeenYet(largeObjectOffsets, MultiPackIndexConstants.MIDX_CHUNKID_LARGEOFFSETS);
			largeObjectOffsets = buffer;
			return this;
		}

		internal virtual MultiPackIndexLoader.MultiPackIndexBuilder AddReverseIndex(byte[] buffer) {
			AssertChunkNotSeenYet(bitmapPackOrder, MultiPackIndexConstants.MIDX_CHUNKID_REVINDEX);
			bitmapPackOrder = buffer;
			return this;
		}

		internal virtual MultiPackIndex Build() {
			AssertChunkNotNull(oidBucketFanout, MultiPackIndexConstants.MIDX_CHUNKID_OIDFANOUT);
			AssertChunkNotNull(oidBuckets, MultiPackIndexConstants.MIDX_CHUNKID_OIDLOOKUP);
			AssertChunkNotNull(packNames, MultiPackIndexConstants.MIDX_CHUNKID_PACKNAMES);
			AssertChunkNotNull(objectOffsets, MultiPackIndexConstants.MIDX_CHUNKID_OBJECTOFFSETS);
			AssertPackCounts(packCount, packNames.Length);
			return new MultiPackIndexV1(hashLength, oidBucketFanout, oidBuckets, packNames, bitmappedPackfiles, objectOffsets, largeObjectOffsets, bitmapPackOrder, checksum);
		}

		internal static void AssertChunkNotNull(object @object, int chunkId) {
			if (@object == null) {
				throw new MultiPackIndexLoader.MultiPackIndexFormatException(MessageFormat.Format(JGitText.Get().midxChunkNeeded, Integer.ToHexString(chunkId)));
			}
		}

		internal static void AssertChunkNotSeenYet(object @object, int chunkId) {
			if (@object != null) {
				throw new MultiPackIndexLoader.MultiPackIndexFormatException(MessageFormat.Format(JGitText.Get().midxChunkRepeated, Integer.ToHexString(chunkId)));
			}
		}

		internal static void AssertPackCounts(int headerCount, int packfileNamesCount) {
			if (headerCount != packfileNamesCount) {
				throw new MultiPackIndexLoader.MultiPackIndexFormatException(MessageFormat.Format(JGitText.Get().multiPackIndexPackCountMismatch, Integer.ValueOf(headerCount), Integer.ValueOf(packfileNamesCount)));
			}
		}

		public virtual void AddChecksum(byte[] checksum) {
			this.checksum = checksum;
		}
	}

	/// <summary>Thrown when a MultiPackIndex file's format is different from we expected</summary>
	public class MultiPackIndexFormatException : System.IO.IOException {
		/// <summary>Construct an exception.</summary>
		/// <param name="why">description of the type of error.</param>
		internal MultiPackIndexFormatException(string why) : base(why) {
		}
	}
}
