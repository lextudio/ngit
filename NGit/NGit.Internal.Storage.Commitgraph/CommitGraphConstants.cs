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
	internal const int COMMIT_GRAPH_MAGIC = 0x43475048;

	/* "CGPH" */
	internal const int CHUNK_ID_OID_FANOUT = 0x4f494446;

	/* "OIDF" */
	internal const int CHUNK_ID_OID_LOOKUP = 0x4f49444c;

	/* "OIDL" */
	internal const int CHUNK_ID_COMMIT_DATA = 0x43444154;

	/* "CDAT" */
	internal const int CHUNK_ID_EXTRA_EDGE_LIST = 0x45444745;

	/* "EDGE" */
	internal const int CHUNK_ID_BLOOM_FILTER_INDEX = 0x42494458;

	/* "BIDX" */
	internal const int CHUNK_ID_BLOOM_FILTER_DATA = 0x42444154;

	/* "BDAT" */
	/// <summary>
	/// First 4 bytes describe the chunk id. Value 0 is a terminating label.
	/// Other 8 bytes provide the byte-offset in current file for chunk to start.
	/// </summary>
	internal const int CHUNK_LOOKUP_WIDTH = 12;

	/// <summary>
	/// First 8 bytes are for the positions of the first two parents of the ith
	/// commit. The next 8 bytes store the generation number of the commit and
	/// the commit time in seconds since EPOCH.
	/// </summary>
	internal const int COMMIT_DATA_WIDTH = 16;

	/// <summary>Mask to make the last edgeValue into position</summary>
	internal const int GRAPH_EDGE_LAST_MASK = 0x7fffffff;

	/// <summary>EdgeValue &amp; GRAPH_LAST_EDGE != 0 means it is the last edgeValue</summary>
	internal const int GRAPH_LAST_EDGE = unchecked((int)0x80000000);

	/// <summary>EdgeValue == GRAPH_NO_PARENT means it has no parents</summary>
	internal const int GRAPH_NO_PARENT = 0x70000000;

	/// <summary>
	/// EdgeValue &amp; GRAPH_EXTRA_EDGES_NEEDED != 0 means its other parents are
	/// in Chunk Extra Edge List
	/// </summary>
	internal const int GRAPH_EXTRA_EDGES_NEEDED = unchecked((int)0x80000000);
}
