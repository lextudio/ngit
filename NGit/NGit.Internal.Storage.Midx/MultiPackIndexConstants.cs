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

internal class MultiPackIndexConstants {
	[Sharpen.JavaName("MIDX_SIGNATURE")] internal const int MidxSignature = 0x4d494458;

	/* MIDX */
	[Sharpen.JavaName("MIDX_VERSION")] internal const byte MidxVersion = 1;

	/// <summary>We infer the length of object IDs (OIDs) from this value:</summary>
	/// <remarks>
	/// <code>
	/// 1 =&gt; SHA-1
	/// 2 =&gt; SHA-256
	/// </code>
	/// </remarks>
	[Sharpen.JavaName("OID_HASH_VERSION")] internal const byte OidHashVersion = 1;

	[Sharpen.JavaName("MULTIPACK_INDEX_FANOUT_SIZE")] internal const int MultipackIndexFanoutSize = 4 * 256;

	/// <summary>
	/// First 4 bytes describe the chunk id. Value 0 is a terminating label.
	/// Other 8 bytes provide the byte-offset in current file for chunk to start.
	/// </summary>
	[Sharpen.JavaName("CHUNK_LOOKUP_WIDTH")] internal const int ChunkLookupWidth = 12;

	/// <summary>"PNAM" chunk</summary>
	[Sharpen.JavaName("MIDX_CHUNKID_PACKNAMES")] internal const int MidxChunkidPacknames = 0x504e414d;

	/// <summary>"OIDF" chunk</summary>
	[Sharpen.JavaName("MIDX_CHUNKID_OIDFANOUT")] internal const int MidxChunkidOidfanout = 0x4f494446;

	/// <summary>"OIDL" chunk</summary>
	[Sharpen.JavaName("MIDX_CHUNKID_OIDLOOKUP")] internal const int MidxChunkidOidlookup = 0x4f49444c;

	/// <summary>"OOFF" chunk</summary>
	[Sharpen.JavaName("MIDX_CHUNKID_OBJECTOFFSETS")] internal const int MidxChunkidObjectoffsets = 0x4f4f4646;

	/// <summary>"LOFF" chunk</summary>
	[Sharpen.JavaName("MIDX_CHUNKID_LARGEOFFSETS")] internal const int MidxChunkidLargeoffsets = 0x4c4f4646;

	/// <summary>"RIDX" chunk</summary>
	[Sharpen.JavaName("MIDX_CHUNKID_REVINDEX")] internal const int MidxChunkidRevindex = 0x52494458;

	/// <summary>"BTMP" chunk</summary>
	[Sharpen.JavaName("MIDX_CHUNKID_BITMAPPEDPACKS")] internal const int MidxChunkidBitmappedpacks = 0x42544D50;

	private MultiPackIndexConstants() {
	}
}
