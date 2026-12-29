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
using JGitText = NGit.Internal.JGitText;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;

/*
 * Represent the collection of {@link CommitData}.
 */
internal class GraphCommitData {
	private static readonly int[] NO_PARENTS = new int[] {  };

	private readonly byte[] data;

	private readonly byte[] extraList;

	private readonly int hashLength;

	private readonly int commitDataLength;

	/*
	 * Initialize the GraphCommitData.
	 *
	 * @param hashLength
	 *            length of object hash.
	 * @param commitData
	 *            content of CommitData Chunk.
	 * @param extraList
	 *            content of Extra Edge List Chunk.
	 */
	internal GraphCommitData(int hashLength, byte[] commitData, byte[] extraList) {
		this.data = commitData;
		this.extraList = extraList;
		this.hashLength = hashLength;
		this.commitDataLength = hashLength + CommitGraphConstants.COMMIT_DATA_WIDTH;
	}

	/*
	 * Get the metadata of a commit。
	 *
	 * @param graphPos
	 *            the position in the commit-graph of the object.
	 * @return the metadata of a commit or null if not found.
	 */
	internal virtual CommitGraph.CommitData GetCommitData(int graphPos) {
		int dataIdx = commitDataLength * graphPos;
		// parse tree
		ObjectId tree = ObjectId.FromRaw(data, dataIdx);
		// parse date
		long dateHigh = NB.DecodeUInt32(data, dataIdx + hashLength + 8) & 0x3;
		long dateLow = NB.DecodeUInt32(data, dataIdx + hashLength + 12);
		long commitTime = dateHigh << 32 | dateLow;
		// parse generation
		int generation = NB.DecodeInt32(data, dataIdx + hashLength + 8) >> 2;
		// parse first parent
		int parent1 = NB.DecodeInt32(data, dataIdx + hashLength);
		if (parent1 == CommitGraphConstants.GRAPH_NO_PARENT) {
			return new GraphCommitData.CommitDataImpl(tree, NO_PARENTS, commitTime, generation);
		}
		// parse second parent
		int parent2 = NB.DecodeInt32(data, dataIdx + hashLength + 4);
		if (parent2 == CommitGraphConstants.GRAPH_NO_PARENT) {
			return new GraphCommitData.CommitDataImpl(tree, new int[] { parent1 }, commitTime, generation);
		}
		if ((parent2 & CommitGraphConstants.GRAPH_EXTRA_EDGES_NEEDED) == 0) {
			return new GraphCommitData.CommitDataImpl(tree, new int[] { parent1, parent2 }, commitTime, generation);
		}
		// parse parents for octopus merge
		return new GraphCommitData.CommitDataImpl(tree, FindParentsForOctopusMerge(parent1, parent2 & CommitGraphConstants.GRAPH_EDGE_LAST_MASK), commitTime, generation);
	}

	private int[] FindParentsForOctopusMerge(int parent1, int extraEdgePos) {
		int maxOffset = extraList.Length - 4;
		int offset = extraEdgePos * 4;
		if (offset < 0 || offset > maxOffset) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidExtraEdgeListPosition, Integer.ValueOf(extraEdgePos)));
		}
		int[] pList = new int[32];
		pList[0] = parent1;
		int count = 1;
		int parentPosition;
		for (; offset <= maxOffset; offset += 4) {
			if (count >= pList.Length) {
				// expand the pList
				pList = Arrays.CopyOf(pList, pList.Length + 32);
			}
			parentPosition = NB.DecodeInt32(extraList, offset);
			if ((parentPosition & CommitGraphConstants.GRAPH_LAST_EDGE) != 0) {
				pList[count++] = parentPosition & CommitGraphConstants.GRAPH_EDGE_LAST_MASK;
				break;
			}
			pList[count++] = parentPosition;
		}
		return Arrays.CopyOf(pList, count);
	}

	internal class CommitDataImpl : CommitGraph.CommitData {
		internal readonly ObjectId tree;

		internal readonly int[] parents;

		internal readonly long commitTime;

		internal readonly int generation;

		public CommitDataImpl(ObjectId tree, int[] parents, long commitTime, int generation) {
			this.tree = tree;
			this.parents = parents;
			this.commitTime = commitTime;
			this.generation = generation;
		}

		public virtual ObjectId GetTree() {
			return tree;
		}

		public virtual int[] GetParents() {
			return parents;
		}

		public virtual long GetCommitTime() {
			return commitTime;
		}

		public virtual int GetGeneration() {
			return generation;
		}
	}
}
