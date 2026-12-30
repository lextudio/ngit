/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;

/*
 * IO statistics for a {@link org.eclipse.jgit.internal.storage.dfs.DfsReader}.
 */
public class DfsReaderIoStats {
	/* POJO to accumulate IO statistics. */
	public class Accumulator {
		/* Number of times the reader explicitly called scanPacks. */
		internal long scanPacks;

		/* Total number of cache hits for pack indexes. */
		internal long idxCacheHit;

		/* Total number of cache hits for reverse indexes. */
		internal long ridxCacheHit;

		/* Total number of cache hits for bitmap indexes. */
		internal long bitmapCacheHit;

		/* Total number of cache hits for commit graphs. */
		internal long commitGraphCacheHit;

		/* Total number of cache hits for object size indexes. */
		internal long objectSizeIndexCacheHit;

		/* Total number of complete pack indexes read into memory. */
		internal long readIdx;

		/* Total number of reverse indexes added into memory. */
		internal long readReverseIdx;

		/* Total number of complete bitmap indexes read into memory. */
		internal long readBitmap;

		/* Total number of complete commit graphs read into memory. */
		internal long readCommitGraph;

		/* Total number of object size indexes added into memory. */
		internal long readObjectSizeIndex;

		/* Total number of bytes read from pack indexes. */
		internal long readIdxBytes;

		/* Total number of bytes read from bitmap indexes. */
		internal long readBitmapIdxBytes;

		/* Total number of bytes read from commit graphs. */
		internal long readCommitGraphBytes;

		/* Total numer of bytes read from object size index */
		internal long readObjectSizeIndexBytes;

		/* Total microseconds spent reading pack indexes. */
		internal long readIdxMicros;

		/* Total microseconds spent creating reverse indexes. */
		internal long readReverseIdxMicros;

		/* Total microseconds spent reading bitmap indexes. */
		internal long readBitmapIdxMicros;

		/* Total microseconds spent creating commit graphs. */
		internal long readCommitGraphMicros;

		/* Total microseconds spent creating object size indexes */
		internal long readObjectSizeIndexMicros;

		/* Total number of block cache hits. */
		internal long blockCacheHit;

		/*
		 * Total number of discrete blocks actually read from pack file(s), that is,
		 * block cache misses.
		 */
		internal long readBlock;

		/*
		 * Total number of compressed bytes read during cache misses, as block sized
		 * units.
		 */
		internal long readBlockBytes;

		/* Total microseconds spent reading {@link #readBlock} blocks. */
		internal long readBlockMicros;

		/* Total number of bytes decompressed. */
		internal long inflatedBytes;

		/* Total microseconds spent inflating compressed bytes. */
		internal long inflationMicros;

		/* Count of queries for the size of an object via #isNotLargerThan */
		internal long isNotLargerThanCallCount;

		/* Object was below threshold in the object size index */
		internal long objectSizeIndexMiss;

		/* Object size found in the object size index */
		internal long objectSizeIndexHit;

		internal Accumulator() {
		}
	}

	private readonly DfsReaderIoStats.Accumulator stats;

	internal DfsReaderIoStats(DfsReaderIoStats.Accumulator stats) {
		this.stats = stats;
	}

	/*
	 * Get number of times the reader explicitly called scanPacks.
	 *
	 * @return number of times the reader explicitly called scanPacks.
	 */
	public virtual long GetScanPacks() {
		return stats.scanPacks;
	}

	/*
	 * Get total number of pack index cache hits.
	 *
	 * @return total number of pack index cache hits.
	 */
	public virtual long GetPackIndexCacheHits() {
		return stats.idxCacheHit;
	}

	/*
	 * Get total number of reverse index cache hits.
	 *
	 * @return total number of reverse index cache hits.
	 */
	public virtual long GetReverseIndexCacheHits() {
		return stats.ridxCacheHit;
	}

	/*
	 * Get total number of bitmap index cache hits.
	 *
	 * @return total number of bitmap index cache hits.
	 */
	public virtual long GetBitmapIndexCacheHits() {
		return stats.bitmapCacheHit;
	}

	/*
	 * Get total number of commit graph cache hits.
	 *
	 * @return total number of commit graph cache hits.
	 */
	public virtual long GetCommitGraphCacheHits() {
		return stats.commitGraphCacheHit;
	}

	/*
	 * Get total number of object size index cache hits.
	 *
	 * @return total number of object size index cache hits.
	 */
	public virtual long GetObjectSizeIndexCacheHits() {
		return stats.objectSizeIndexCacheHit;
	}

	/*
	 * Get total number of complete pack indexes read into memory.
	 *
	 * @return total number of complete pack indexes read into memory.
	 */
	public virtual long GetReadPackIndexCount() {
		return stats.readIdx;
	}

	/*
	 * Get total number of times the reverse index was computed.
	 *
	 * @return total number of reverse index was computed.
	 */
	public virtual long GetReadReverseIndexCount() {
		return stats.readReverseIdx;
	}

	/*
	 * Get total number of complete bitmap indexes read into memory.
	 *
	 * @return total number of complete bitmap indexes read into memory.
	 */
	public virtual long GetReadBitmapIndexCount() {
		return stats.readBitmap;
	}

	/*
	 * Get total number of times the commit graph read into memory.
	 *
	 * @return total number of commit graph read into memory.
	 */
	public virtual long GetReadCommitGraphCount() {
		return stats.readCommitGraph;
	}

	/*
	 * Get total number of complete object size indexes read into memory.
	 *
	 * @return total number of complete object size indexes read into memory.
	 */
	public virtual long GetReadObjectSizeIndexCount() {
		return stats.readObjectSizeIndex;
	}

	/*
	 * Get total number of bytes read from pack indexes.
	 *
	 * @return total number of bytes read from pack indexes.
	 */
	public virtual long GetReadIndexBytes() {
		return stats.readIdxBytes;
	}

	/*
	 * Get total number of bytes read from bitmap indexes.
	 *
	 * @return total number of bytes read from bitmap indexes.
	 */
	public virtual long GetReadBitmapIndexBytes() {
		return stats.readBitmapIdxBytes;
	}

	/*
	 * Get total number of bytes read from commit graphs.
	 *
	 * @return total number of bytes read from commit graphs.
	 */
	public virtual long GetCommitGraphBytes() {
		return stats.readCommitGraphBytes;
	}

	/*
	 * Get total number of bytes read from object size indexes.
	 *
	 * @return total number of bytes read from object size indexes.
	 */
	public virtual long GetObjectSizeIndexBytes() {
		return stats.readObjectSizeIndexBytes;
	}

	/*
	 * Get total microseconds spent reading pack indexes.
	 *
	 * @return total microseconds spent reading pack indexes.
	 */
	public virtual long GetReadIndexMicros() {
		return stats.readIdxMicros;
	}

	/*
	 * Get total microseconds spent creating reverse indexes.
	 *
	 * @return total microseconds spent creating reverse indexes.
	 */
	public virtual long GetReadReverseIndexMicros() {
		return stats.readReverseIdxMicros;
	}

	/*
	 * Get total microseconds spent reading bitmap indexes.
	 *
	 * @return total microseconds spent reading bitmap indexes.
	 */
	public virtual long GetReadBitmapIndexMicros() {
		return stats.readBitmapIdxMicros;
	}

	/*
	 * Get total microseconds spent reading commit graphs.
	 *
	 * @return total microseconds spent reading commit graphs.
	 */
	public virtual long GetReadCommitGraphMicros() {
		return stats.readCommitGraphMicros;
	}

	/*
	 * Get total microseconds spent reading object size indexes.
	 *
	 * @return total microseconds spent reading object size indexes.
	 */
	public virtual long GetReadObjectSizeIndexMicros() {
		return stats.readObjectSizeIndexMicros;
	}

	/*
	 * Get total number of block cache hits.
	 *
	 * @return total number of block cache hits.
	 */
	public virtual long GetBlockCacheHits() {
		return stats.blockCacheHit;
	}

	/*
	 * Get total number of discrete blocks actually read from pack file(s), that
	 * is, block cache misses.
	 *
	 * @return total number of discrete blocks read from pack file(s).
	 */
	public virtual long GetReadBlocksCount() {
		return stats.readBlock;
	}

	/*
	 * Get total number of compressed bytes read during cache misses, as block
	 * sized units.
	 *
	 * @return total number of compressed bytes read as block sized units.
	 */
	public virtual long GetReadBlocksBytes() {
		return stats.readBlockBytes;
	}

	/*
	 * Get total microseconds spent reading blocks during cache misses.
	 *
	 * @return total microseconds spent reading blocks.
	 */
	public virtual long GetReadBlocksMicros() {
		return stats.readBlockMicros;
	}

	/*
	 * Get total number of bytes decompressed.
	 *
	 * @return total number of bytes decompressed.
	 */
	public virtual long GetInflatedBytes() {
		return stats.inflatedBytes;
	}

	/*
	 * Get total microseconds spent inflating compressed bytes.
	 *
	 * @return total microseconds inflating compressed bytes.
	 */
	public virtual long GetInflationMicros() {
		return stats.inflationMicros;
	}

	/*
	 * Get count of invocations to
	 * {@link DfsReader#isNotLargerThan(AnyObjectId, int, long)}
	 * <p>
	 * Each call could use the object-size index or not.
	 *
	 * @return how many times the size of an object was checked with
	 *         {@link DfsReader#isNotLargerThan(AnyObjectId, int, long)}
	 */
	public virtual long GetIsNotLargerThanCallCount() {
		return stats.isNotLargerThanCallCount;
	}

	/*
	 * Get number of times the size of a blob was found in the object size
	 * index.
	 * <p>
	 * This counts only queries for blobs on packs with object size index.
	 *
	 * @return count of object size index hits
	 */
	public virtual long GetObjectSizeIndexHits() {
		return stats.objectSizeIndexHit;
	}

	/*
	 * Get number of times the size of an object was not found in the object
	 * size index. This usually means it was below the threshold.
	 * <p>
	 * This counts only queries for blobs on packs with object size index.
	 *
	 * @return count of object size index misses.
	 */
	public virtual long GetObjectSizeIndexMisses() {
		return stats.objectSizeIndexMiss;
	}
}
