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
	internal const int MIDX_SIGNATURE = 0x4d494458;

	/* MIDX */
	internal const byte MIDX_VERSION = 1;

	/// <summary>We infer the length of object IDs (OIDs) from this value:</summary>
	/// <remarks>
	/// <code>
	/// 1 =&gt; SHA-1
	/// 2 =&gt; SHA-256
	/// </code>
	/// </remarks>
	internal const byte OID_HASH_VERSION = 1;

	internal const int MULTIPACK_INDEX_FANOUT_SIZE = 4 * 256;

	/// <summary>
	/// First 4 bytes describe the chunk id. Value 0 is a terminating label.
	/// Other 8 bytes provide the byte-offset in current file for chunk to start.
	/// </summary>
	internal const int CHUNK_LOOKUP_WIDTH = 12;

	/// <summary>"PNAM" chunk</summary>
	internal const int MIDX_CHUNKID_PACKNAMES = 0x504e414d;

	/// <summary>"OIDF" chunk</summary>
	internal const int MIDX_CHUNKID_OIDFANOUT = 0x4f494446;

	/// <summary>"OIDL" chunk</summary>
	internal const int MIDX_CHUNKID_OIDLOOKUP = 0x4f49444c;

	/// <summary>"OOFF" chunk</summary>
	internal const int MIDX_CHUNKID_OBJECTOFFSETS = 0x4f4f4646;

	/// <summary>"LOFF" chunk</summary>
	internal const int MIDX_CHUNKID_LARGEOFFSETS = 0x4c4f4646;

	/// <summary>"RIDX" chunk</summary>
	internal const int MIDX_CHUNKID_REVINDEX = 0x52494458;

	/// <summary>"BTMP" chunk</summary>
	internal const int MIDX_CHUNKID_BITMAPPEDPACKS = 0x42544D50;

	private MultiPackIndexConstants() {
	}
}
