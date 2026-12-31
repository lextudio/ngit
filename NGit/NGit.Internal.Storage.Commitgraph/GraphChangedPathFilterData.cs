/*
 * Copyright (C) 2023, Google LLC.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Commitgraph;

using Sharpen;
using NB = NGit.Util.NB;

/// <summary>Represents the BIDX and BDAT data found in a commit graph file.</summary>
internal class GraphChangedPathFilterData {
	[Sharpen.JavaName("BIDX_BYTES_PER_ENTRY")] private const int BidxBytesPerEntry = 4;

	[Sharpen.JavaName("BDAT_HEADER_BYTES")] private const int BdatHeaderBytes = 12;

	private readonly byte[] bloomFilterIndex;

	private readonly byte[] bloomFilterData;

	/// <summary>Initialize the GraphChangedPathFilterData.</summary>
	/// <param name="bloomFilterIndex">content of BIDX chunk, if it exists</param>
	/// <param name="bloomFilterData">content of BDAT chunk, if it exists</param>
	internal GraphChangedPathFilterData(byte[] bloomFilterIndex, byte[] bloomFilterData) {
		if ((bloomFilterIndex == null) != (bloomFilterData == null)) {
			bloomFilterIndex = null;
			bloomFilterData = null;
		}
		if (bloomFilterData != null && (NB.DecodeUInt32(bloomFilterData, 4) != ChangedPathFilter.PathHashCount || NB.DecodeUInt32(bloomFilterData, 8) != ChangedPathFilter.BitsPerEntry)) {
			bloomFilterIndex = null;
			bloomFilterData = null;
		}
		this.bloomFilterIndex = bloomFilterIndex;
		this.bloomFilterData = bloomFilterData;
	}

	internal virtual ChangedPathFilter GetChangedPathFilter(int graphPos) {
		if (bloomFilterIndex == null) {
			return null;
		}
		int priorCumul = graphPos == 0 ? 0 : NB.DecodeInt32(bloomFilterIndex, graphPos * BidxBytesPerEntry - BidxBytesPerEntry);
		int cumul = NB.DecodeInt32(bloomFilterIndex, graphPos * BidxBytesPerEntry);
		return ChangedPathFilter.FromFile(bloomFilterData, priorCumul + BdatHeaderBytes, cumul - priorCumul);
	}
}
