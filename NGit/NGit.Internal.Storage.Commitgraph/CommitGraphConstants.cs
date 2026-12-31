/*
 * Copyright (C) 2021, Tencent.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Commitgraph;

using Sharpen;

/// <summary>Constants relating to commit-graph.</summary>
internal class CommitGraphConstants {
	[Sharpen.JavaName("COMMIT_GRAPH_MAGIC")] internal const int CommitGraphMagic = 0x43475048;

	/* "CGPH" */
	[Sharpen.JavaName("CHUNK_ID_OID_FANOUT")] internal const int ChunkIdOidFanout = 0x4f494446;

	/* "OIDF" */
	[Sharpen.JavaName("CHUNK_ID_OID_LOOKUP")] internal const int ChunkIdOidLookup = 0x4f49444c;

	/* "OIDL" */
	[Sharpen.JavaName("CHUNK_ID_COMMIT_DATA")] internal const int ChunkIdCommitData = 0x43444154;

	/* "CDAT" */
	[Sharpen.JavaName("CHUNK_ID_EXTRA_EDGE_LIST")] internal const int ChunkIdExtraEdgeList = 0x45444745;

	/* "EDGE" */
	[Sharpen.JavaName("CHUNK_ID_BLOOM_FILTER_INDEX")] internal const int ChunkIdBloomFilterIndex = 0x42494458;

	/* "BIDX" */
	[Sharpen.JavaName("CHUNK_ID_BLOOM_FILTER_DATA")] internal const int ChunkIdBloomFilterData = 0x42444154;

	/* "BDAT" */
	/// <summary>
	/// First 4 bytes describe the chunk id. Value 0 is a terminating label.
	/// Other 8 bytes provide the byte-offset in current file for chunk to start.
	/// </summary>
	[Sharpen.JavaName("CHUNK_LOOKUP_WIDTH")] internal const int ChunkLookupWidth = 12;

	/// <summary>
	/// First 8 bytes are for the positions of the first two parents of the ith
	/// commit. The next 8 bytes store the generation number of the commit and
	/// the commit time in seconds since EPOCH.
	/// </summary>
	[Sharpen.JavaName("COMMIT_DATA_WIDTH")] internal const int CommitDataWidth = 16;

	/// <summary>Mask to make the last edgeValue into position</summary>
	[Sharpen.JavaName("GRAPH_EDGE_LAST_MASK")] internal const int GraphEdgeLastMask = 0x7fffffff;

	/// <summary>EdgeValue &amp; GRAPH_LAST_EDGE != 0 means it is the last edgeValue</summary>
	[Sharpen.JavaName("GRAPH_LAST_EDGE")] internal const int GraphLastEdge = unchecked((int)0x80000000);

	/// <summary>EdgeValue == GRAPH_NO_PARENT means it has no parents</summary>
	[Sharpen.JavaName("GRAPH_NO_PARENT")] internal const int GraphNoParent = 0x70000000;

	/// <summary>
	/// EdgeValue &amp; GRAPH_EXTRA_EDGES_NEEDED != 0 means its other parents are
	/// in Chunk Extra Edge List
	/// </summary>
	[Sharpen.JavaName("GRAPH_EXTRA_EDGES_NEEDED")] internal const int GraphExtraEdgesNeeded = unchecked((int)0x80000000);
}
