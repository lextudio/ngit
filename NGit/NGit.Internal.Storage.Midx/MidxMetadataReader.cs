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
using Base64 = NGit.Util.Base64;
using IO = NGit.Util.IO;
using JGitText = NGit.Internal.JGitText;
using NB = NGit.Util.NB;
using SilentFileInputStream = NGit.Util.Io.SilentFileInputStream;

/*
 * Read only basic metadata from the midx without loading the whole file in
 * memory.
 * <p>
 * In some cases we need only a bit of information from the midx and we do not
 * need it yet fully loaded in memory. For example:
 * <ul>
 * <li>We need the checksum of the previous midx to delete its bitmaps</li>
 * <li>When opening the repo, we need the names of packs referenced by the midx
 * to check they exist</li>
 * </ul>
 */
public class MidxMetadataReader {
	private MidxMetadataReader() {
	}

	/*
	 * Metadata useful before loading the full midx
	 *
	 * @param packNames
	 *            list of packs in this midx (in midx order).
	 * @param checksumB64
	 *            checksum of the midx, encoded in Base64
	 * @param hasReverseIndex
	 *            whether the midx carries a reverse-index (RIDX) chunk, which a
	 *            midx bitmap needs to be resolvable
	 */
	public sealed class MidxMetadata {
		internal readonly List<string> packNames;

		internal readonly string checksumB64;

		internal readonly bool hasReverseIndex;

		public MidxMetadata(List<string> packNames, string checksumB64, bool hasReverseIndex) {
			this.packNames = packNames;
			this.checksumB64 = checksumB64;
			this.hasReverseIndex = hasReverseIndex;
		}

		/*
		 * Return the checksum as byte[]
		 *
		 * @return checksum in byte[] format
		 */
		public byte[] Checksum() {
			return Base64.Decode(checksumB64);
		}

		/* @return packNames */
		public List<string> PackNames() {
			return packNames;
		}

		/* @return checksumB64 */
		public string ChecksumB64() {
			return checksumB64;
		}

		/* @return hasReverseIndex */
		public bool HasReverseIndex() {
			return hasReverseIndex;
		}

		public override bool Equals(object o) {
			if (!(o is MidxMetadataReader.MidxMetadata)) {
				return false;
			}
			MidxMetadataReader.MidxMetadata other = (MidxMetadataReader.MidxMetadata)o;
			return true && Objects.Equals(packNames, other.packNames) && Objects.Equals(checksumB64, other.checksumB64) && Objects.Equals(hasReverseIndex, other.hasReverseIndex);
		}

		public override int GetHashCode() {
			return Objects.Hash(packNames, checksumB64, hasReverseIndex);
		}

		public override string ToString() {
			return "MidxMetadata[" + "packNames=" + packNames + ", checksumB64=" + checksumB64 + ", hasReverseIndex=" + Strings.Of(hasReverseIndex) + "]";
		}
	}

	/*
	 * Open an existing MultiPackIndex file and read its metadata
	 *
	 * @param midxFile
	 *            existing multi-pack-index to read.
	 * @return the metadata
	 * @throws FileNotFoundException
	 *             the file does not exist.
	 * @throws MultiPackIndexFormatException
	 *             MultiPackIndex file's format is different from we expected.
	 * @throws java.io.IOException
	 *             the file exists but could not be read due to security errors
	 *             or unexpected data corruption.
	 */
	public static MidxMetadataReader.MidxMetadata Read(File midxFile) {
		using (SilentFileInputStream fd = new SilentFileInputStream(midxFile))
		using (InputStream @in = new BufferedInputStream(fd))
		{
			try {
				return Read(@in);
			}
			catch (MidxMetadataReader.MultiPackIndexFormatException fe) {
				throw fe;
			}
			catch (System.IO.IOException ioe) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unreadableMIDX, midxFile.GetAbsolutePath()), ioe);
			}
		}
	}

	/*
	 * Read metadata from an existing MultiPackIndex from a buffered stream.
	 *
	 * @param fd
	 *            stream to read the multipack-index file from. The stream must
	 *            be buffered as some small IOs are performed against the
	 *            stream. The caller is responsible for closing the stream.
	 * @return the metadata
	 * @throws MultiPackIndexFormatException
	 *             the MultiPackIndex file's format is different from we
	 *             expected.
	 * @throws java.io.IOException
	 *             the stream cannot be read.
	 */
	public static MidxMetadataReader.MidxMetadata Read(InputStream fd) {
		byte[] hdr = new byte[12];
		IO.ReadFully(fd, hdr, 0, hdr.Length);
		int magic = NB.DecodeInt32(hdr, 0);
		if (magic != MultiPackIndexConstants.MIDX_SIGNATURE) {
			throw new MidxMetadataReader.MultiPackIndexFormatException(JGitText.Get().notAMIDX);
		}
		// Check MultiPackIndex version
		int v = (sbyte)hdr[4];
		if (v != 1) {
			throw new MidxMetadataReader.MultiPackIndexFormatException(MessageFormat.Format(JGitText.Get().unsupportedMIDXVersion, Integer.ValueOf(v)));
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
			throw new MidxMetadataReader.MultiPackIndexFormatException(JGitText.Get().incorrectOBJECT_ID_LENGTH);
		}
		// Read the number of "chunkOffsets" (1 byte)
		int chunkCount = (sbyte)hdr[6];
		// Read the number of multi-pack-index files (1 byte)
		// This value is currently always zero.
		// TODO populate this
		// int numberOfMultiPackIndexFiles = hdr[7];
		// Number of packfiles (4 bytes)
		int packCount = NB.DecodeInt32(hdr, 8);
		MidxMetadataReader.ChunkIndex chunkIndex = MidxMetadataReader.ChunkIndex.Read(fd, chunkCount);
		bool hasReverseIndex = chunkIndex.HasChunk(MultiPackIndexConstants.MIDX_CHUNKID_REVINDEX);
		int currentPos = hdr.Length + chunkIndex.GetBytesRead();
		long packNamesStart = chunkIndex.GetStartOffset(MultiPackIndexConstants.MIDX_CHUNKID_PACKNAMES);
		long packNamesEnd = chunkIndex.GetEndOffset(MultiPackIndexConstants.MIDX_CHUNKID_PACKNAMES);
		IO.SkipFully(fd, packNamesStart - currentPos);
		byte[] packNamesBuffer = new byte[(int)(packNamesEnd - packNamesStart)];
		IO.ReadFully(fd, packNamesBuffer);
		List<string> packNames = List.Of<string>((Strings.New(packNamesBuffer, StandardCharsets.UTF_8)).SplitRegex("\u0000"));
		if (packCount != packNames.Size()) {
			throw new MidxMetadataReader.MultiPackIndexFormatException(MessageFormat.Format(JGitText.Get().multiPackIndexPackCountMismatch, packCount, packNames.Size()));
		}
		// We should be at packNamesEnd
		long endLastChunk = chunkIndex.GetLastOffset();
		IO.SkipFully(fd, endLastChunk - packNamesEnd);
		byte[] checksum = new byte[20];
		IO.ReadFully(fd, checksum, 0, 20);
		return new MidxMetadataReader.MidxMetadata(packNames, Base64.EncodeBytes(checksum), hasReverseIndex);
	}

	internal sealed class ChunkIndex {
		internal readonly List<MidxMetadataReader.ChunkSegment> chunks;

		internal readonly int byteSize;

		internal static MidxMetadataReader.ChunkIndex Read(InputStream fd, int chunkCount) {
			byte[] lookupBuffer = new byte[MultiPackIndexConstants.CHUNK_LOOKUP_WIDTH * (chunkCount + 1)];
			IO.ReadFully(fd, lookupBuffer, 0, lookupBuffer.Length);
			List<MidxMetadataReader.ChunkSegment> chunks = new ArrayList<MidxMetadataReader.ChunkSegment>(chunkCount + 1);
			for (int i = 0; i <= chunkCount; i++) {
				// chunks[chunkCount] is just a marker, in order to record the
				// length of the last chunk.
				int id = NB.DecodeInt32(lookupBuffer, i * 12);
				long offset = NB.DecodeInt64(lookupBuffer, i * 12 + 4);
				chunks.Add(new MidxMetadataReader.ChunkSegment(id, offset));
			}
			return new MidxMetadataReader.ChunkIndex(chunks, lookupBuffer.Length);
		}

		internal ChunkIndex(List<MidxMetadataReader.ChunkSegment> chunks, int bytesRead) {
			this.chunks = chunks;
			this.byteSize = bytesRead;
		}

		/*
		 * Bytes read from the stream while reading the chunks
		 *
		 * @return number of bytes consumed from the stream
		 */
		internal int GetBytesRead() {
			return byteSize;
		}

		internal bool HasChunk(int chunkId) {
			foreach (MidxMetadataReader.ChunkSegment c in chunks) {
				if (c.Id() == chunkId) {
					return true;
				}
			}
			return false;
		}

		internal long GetStartOffset(int chunkId) {
			foreach (MidxMetadataReader.ChunkSegment c in chunks) {
				if (c.Id() == chunkId) {
					return c.Offset();
				}
			}
			throw new System.ArgumentException("Asking for unknown chunk");
			//$NON-NLS-1$
		}

		internal long GetEndOffset(int chunkId) {
			int pos = -1;
			for (int i = 0; i < chunks.Size(); i++) {
				if (chunks.Get(i).Id() == chunkId) {
					pos = i;
					break;
				}
			}
			if (pos == -1) {
				throw new System.ArgumentException("Asking for unknown chunk");
				//$NON-NLS-1$
			}
			return chunks.Get(pos + 1).Offset();
		}

		internal long GetLastOffset() {
			return chunks.Get(chunks.Size() - 1).Offset();
		}
	}

	internal sealed class ChunkSegment {
		internal readonly int id;

		internal readonly long offset;

		internal ChunkSegment(int id, long offset) {
			this.id = id;
			this.offset = offset;
		}

		/* @return id */
		public int Id() {
			return id;
		}

		/* @return offset */
		public long Offset() {
			return offset;
		}

		public override bool Equals(object o) {
			if (!(o is MidxMetadataReader.ChunkSegment)) {
				return false;
			}
			MidxMetadataReader.ChunkSegment other = (MidxMetadataReader.ChunkSegment)o;
			return true && Objects.Equals(id, other.id) && Objects.Equals(offset, other.offset);
		}

		public override int GetHashCode() {
			return Objects.Hash(id, offset);
		}

		public override string ToString() {
			return "ChunkSegment[" + "id=" + id + ", offset=" + offset + "]";
		}
	}

	/*
	 * Thrown if a MultiPackIndex doesn't have the expected file format
	 */
	public class MultiPackIndexFormatException : System.IO.IOException {
		/*
		 * Construct an exception.
		 *
		 * @param why
		 *            description of the type of error.
		 */
		internal MultiPackIndexFormatException(string why) : base(why) {
		}
	}
}
