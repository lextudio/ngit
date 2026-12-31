/*
 * Copyright (C) 2022, Tencent.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Commitgraph;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using JGitText = NGit.Internal.JGitText;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;

/// <summary>The index which are used by the commit-graph to:</summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>Get the object in commit-graph by using a specific position.</description></item>
/// <item><description>Get the position of a specific object in commit-graph.</description></item>
/// </list>
/// </remarks>
internal class GraphObjectIndex {
	[Sharpen.JavaName("FANOUT")] private const int Fanout = 256;

	private readonly int hashLength;

	private readonly int[] fanoutTable;

	private readonly byte[] oidLookup;

	private readonly long commitCnt;

	/// <summary>Initialize the GraphObjectIndex.</summary>
	/// <param name="hashLength">length of object hash.</param>
	/// <param name="oidFanout">content of OID Fanout Chunk.</param>
	/// <param name="oidLookup">content of OID Lookup Chunk.</param>
	/// <exception cref="CommitGraphFormatException">commit-graph file's format is different from we expected.</exception>
	internal GraphObjectIndex(int hashLength, byte[] oidFanout, byte[] oidLookup) {
		this.hashLength = hashLength;
		this.oidLookup = oidLookup;
		int[] table = new int[Fanout];
		long uint32;
		for (int k = 0; k < table.Length; k++) {
			uint32 = NB.DecodeUInt32(oidFanout, k * 4);
			if (uint32 > Integer.MAX_VALUE) {
				throw new CommitGraphFormatException(JGitText.Get().commitGraphFileIsTooLargeForJgit);
			}
			table[k] = (int)uint32;
		}
		this.fanoutTable = table;
		this.commitCnt = table[Fanout - 1];
	}

	/// <summary>Find the position in the commit-graph of the specified id.</summary>
	/// <param name="id">the id for which the commit-graph position will be found.</param>
	/// <returns>the commit-graph position or -1 if the object was not found.</returns>
	internal virtual int FindGraphPosition(AnyObjectId id) {
		int levelOne = id.FirstByte;
		int high = fanoutTable[levelOne];
		int low = 0;
		if (levelOne > 0) {
			low = fanoutTable[levelOne - 1];
		}
		while (low < high) {
			int mid = (low + high) >>> 1;
			int pos = ObjIdOffset(mid);
			int cmp = id.CompareTo(oidLookup, pos);
			if (cmp < 0) {
				high = mid;
			}
			else if (cmp == 0) {
				return mid;
			}
			else {
				low = mid + 1;
			}
		}
		return -1;
	}

	/// <summary>Get the object at the commit-graph position.</summary>
	/// <param name="graphPos">the position in the commit-graph of the object.</param>
	/// <returns>the ObjectId or null if it's not found.</returns>
	internal virtual ObjectId GetObjectId(int graphPos) {
		if (graphPos < 0 || graphPos >= commitCnt) {
			return null;
		}
		return ObjectId.FromRaw(oidLookup, ObjIdOffset(graphPos));
	}

	internal virtual long CommitCnt => commitCnt;

	private int ObjIdOffset(int pos) {
		return hashLength * pos;
	}
}
