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

/// <summary>IO statistics for a <see cref="DfsReader"/>.</summary>
public class DfsReaderIoStats {
	/// <summary>POJO to accumulate IO statistics.</summary>
	public class Accumulator {
		/// <summary>Number of times the reader explicitly called scanPacks.</summary>
		internal long scanPacks;

		/// <summary>Total number of cache hits for pack indexes.</summary>
		internal long idxCacheHit;

		/// <summary>Total number of cache hits for reverse indexes.</summary>
		internal long ridxCacheHit;

		/// <summary>Total number of cache hits for bitmap indexes.</summary>
		internal long bitmapCacheHit;

		/// <summary>Total number of cache hits for commit graphs.</summary>
		internal long commitGraphCacheHit;

		/// <summary>Total number of cache hits for object size indexes.</summary>
		internal long objectSizeIndexCacheHit;

		/// <summary>Total number of complete pack indexes read into memory.</summary>
		internal long readIdx;

		/// <summary>Total number of reverse indexes added into memory.</summary>
		internal long readReverseIdx;

		/// <summary>Total number of complete bitmap indexes read into memory.</summary>
		internal long readBitmap;

		/// <summary>Total number of complete commit graphs read into memory.</summary>
		internal long readCommitGraph;

		/// <summary>Total number of object size indexes added into memory.</summary>
		internal long readObjectSizeIndex;

		/// <summary>Total number of bytes read from pack indexes.</summary>
		internal long readIdxBytes;

		/// <summary>Total number of bytes read from bitmap indexes.</summary>
		internal long readBitmapIdxBytes;

		/// <summary>Total number of bytes read from commit graphs.</summary>
		internal long readCommitGraphBytes;

		/// <summary>Total numer of bytes read from object size index</summary>
		internal long readObjectSizeIndexBytes;

		/// <summary>Total microseconds spent reading pack indexes.</summary>
		internal long readIdxMicros;

		/// <summary>Total microseconds spent creating reverse indexes.</summary>
		internal long readReverseIdxMicros;

		/// <summary>Total microseconds spent reading bitmap indexes.</summary>
		internal long readBitmapIdxMicros;

		/// <summary>Total microseconds spent creating commit graphs.</summary>
		internal long readCommitGraphMicros;

		/// <summary>Total microseconds spent creating object size indexes</summary>
		internal long readObjectSizeIndexMicros;

		/// <summary>Total number of block cache hits.</summary>
		internal long blockCacheHit;

		/// <summary>
		/// Total number of discrete blocks actually read from pack file(s), that is,
		/// block cache misses.
		/// </summary>
		internal long readBlock;

		/// <summary>
		/// Total number of compressed bytes read during cache misses, as block sized
		/// units.
		/// </summary>
		internal long readBlockBytes;

		/// <summary>Total microseconds spent reading <c>readBlock</c> blocks.</summary>
		internal long readBlockMicros;

		/// <summary>Total number of bytes decompressed.</summary>
		internal long inflatedBytes;

		/// <summary>Total microseconds spent inflating compressed bytes.</summary>
		internal long inflationMicros;

		/// <summary>Count of queries for the size of an object via #isNotLargerThan</summary>
		internal long isNotLargerThanCallCount;

		/// <summary>Object was below threshold in the object size index</summary>
		internal long objectSizeIndexMiss;

		/// <summary>Object size found in the object size index</summary>
		internal long objectSizeIndexHit;

		internal Accumulator() {
		}
	}

	private readonly DfsReaderIoStats.Accumulator stats;

	internal DfsReaderIoStats(DfsReaderIoStats.Accumulator stats) {
		this.stats = stats;
	}

	/// <summary>Get number of times the reader explicitly called scanPacks.</summary>
	/// <value>number of times the reader explicitly called scanPacks.</value>
	public virtual long ScanPacks => stats.scanPacks;

	/// <summary>Get total number of pack index cache hits.</summary>
	/// <value>total number of pack index cache hits.</value>
	public virtual long PackIndexCacheHits => stats.idxCacheHit;

	/// <summary>Get total number of reverse index cache hits.</summary>
	/// <value>total number of reverse index cache hits.</value>
	public virtual long ReverseIndexCacheHits => stats.ridxCacheHit;

	/// <summary>Get total number of bitmap index cache hits.</summary>
	/// <value>total number of bitmap index cache hits.</value>
	public virtual long BitmapIndexCacheHits => stats.bitmapCacheHit;

	/// <summary>Get total number of commit graph cache hits.</summary>
	/// <value>total number of commit graph cache hits.</value>
	public virtual long CommitGraphCacheHits => stats.commitGraphCacheHit;

	/// <summary>Get total number of object size index cache hits.</summary>
	/// <value>total number of object size index cache hits.</value>
	public virtual long ObjectSizeIndexCacheHits => stats.objectSizeIndexCacheHit;

	/// <summary>Get total number of complete pack indexes read into memory.</summary>
	/// <value>total number of complete pack indexes read into memory.</value>
	public virtual long ReadPackIndexCount => stats.readIdx;

	/// <summary>Get total number of times the reverse index was computed.</summary>
	/// <value>total number of reverse index was computed.</value>
	public virtual long ReadReverseIndexCount => stats.readReverseIdx;

	/// <summary>Get total number of complete bitmap indexes read into memory.</summary>
	/// <value>total number of complete bitmap indexes read into memory.</value>
	public virtual long ReadBitmapIndexCount => stats.readBitmap;

	/// <summary>Get total number of times the commit graph read into memory.</summary>
	/// <value>total number of commit graph read into memory.</value>
	public virtual long ReadCommitGraphCount => stats.readCommitGraph;

	/// <summary>Get total number of complete object size indexes read into memory.</summary>
	/// <value>total number of complete object size indexes read into memory.</value>
	public virtual long ReadObjectSizeIndexCount => stats.readObjectSizeIndex;

	/// <summary>Get total number of bytes read from pack indexes.</summary>
	/// <value>total number of bytes read from pack indexes.</value>
	public virtual long ReadIndexBytes => stats.readIdxBytes;

	/// <summary>Get total number of bytes read from bitmap indexes.</summary>
	/// <value>total number of bytes read from bitmap indexes.</value>
	public virtual long ReadBitmapIndexBytes => stats.readBitmapIdxBytes;

	/// <summary>Get total number of bytes read from commit graphs.</summary>
	/// <value>total number of bytes read from commit graphs.</value>
	public virtual long CommitGraphBytes => stats.readCommitGraphBytes;

	/// <summary>Get total number of bytes read from object size indexes.</summary>
	/// <value>total number of bytes read from object size indexes.</value>
	public virtual long ObjectSizeIndexBytes => stats.readObjectSizeIndexBytes;

	/// <summary>Get total microseconds spent reading pack indexes.</summary>
	/// <value>total microseconds spent reading pack indexes.</value>
	public virtual long ReadIndexMicros => stats.readIdxMicros;

	/// <summary>Get total microseconds spent creating reverse indexes.</summary>
	/// <value>total microseconds spent creating reverse indexes.</value>
	public virtual long ReadReverseIndexMicros => stats.readReverseIdxMicros;

	/// <summary>Get total microseconds spent reading bitmap indexes.</summary>
	/// <value>total microseconds spent reading bitmap indexes.</value>
	public virtual long ReadBitmapIndexMicros => stats.readBitmapIdxMicros;

	/// <summary>Get total microseconds spent reading commit graphs.</summary>
	/// <value>total microseconds spent reading commit graphs.</value>
	public virtual long ReadCommitGraphMicros => stats.readCommitGraphMicros;

	/// <summary>Get total microseconds spent reading object size indexes.</summary>
	/// <value>total microseconds spent reading object size indexes.</value>
	public virtual long ReadObjectSizeIndexMicros => stats.readObjectSizeIndexMicros;

	/// <summary>Get total number of block cache hits.</summary>
	/// <value>total number of block cache hits.</value>
	public virtual long BlockCacheHits => stats.blockCacheHit;

	/// <summary>
	/// Get total number of discrete blocks actually read from pack file(s), that
	/// is, block cache misses.
	/// </summary>
	/// <value>total number of discrete blocks read from pack file(s).</value>
	public virtual long ReadBlocksCount => stats.readBlock;

	/// <summary>
	/// Get total number of compressed bytes read during cache misses, as block
	/// sized units.
	/// </summary>
	/// <value>total number of compressed bytes read as block sized units.</value>
	public virtual long ReadBlocksBytes => stats.readBlockBytes;

	/// <summary>Get total microseconds spent reading blocks during cache misses.</summary>
	/// <value>total microseconds spent reading blocks.</value>
	public virtual long ReadBlocksMicros => stats.readBlockMicros;

	/// <summary>Get total number of bytes decompressed.</summary>
	/// <value>total number of bytes decompressed.</value>
	public virtual long InflatedBytes => stats.inflatedBytes;

	/// <summary>Get total microseconds spent inflating compressed bytes.</summary>
	/// <value>total microseconds inflating compressed bytes.</value>
	public virtual long InflationMicros => stats.inflationMicros;

	/// <summary>
	/// Get count of invocations to
	/// <see cref="DfsReader.IsNotLargerThan"/>
	/// </summary>
	/// <value>
	/// how many times the size of an object was checked with
	///         <see cref="DfsReader.IsNotLargerThan"/>
	/// </value>
	/// <remarks>Each call could use the object-size index or not.</remarks>
	public virtual long IsNotLargerThanCallCount => stats.isNotLargerThanCallCount;

	/// <summary>
	/// Get number of times the size of a blob was found in the object size
	/// index.
	/// </summary>
	/// <value>count of object size index hits</value>
	/// <remarks>This counts only queries for blobs on packs with object size index.</remarks>
	public virtual long ObjectSizeIndexHits => stats.objectSizeIndexHit;

	/// <summary>
	/// Get number of times the size of an object was not found in the object
	/// size index. This usually means it was below the threshold.
	/// </summary>
	/// <value>count of object size index misses.</value>
	/// <remarks>This counts only queries for blobs on packs with object size index.</remarks>
	public virtual long ObjectSizeIndexMisses => stats.objectSizeIndexMiss;
}
