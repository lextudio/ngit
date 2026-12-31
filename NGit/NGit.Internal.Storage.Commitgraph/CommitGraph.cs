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
using Constants = NGit.Constants;
using ObjectId = NGit.ObjectId;

/// <summary>
/// The CommitGraph is a supplemental data structure that accelerates commit
/// graph walks.
/// </summary>
/// <remarks>
/// <para>
/// If a user downgrades or disables the <c>core.commitGraph</c> config
/// setting, then the existing object database is sufficient.
/// </para>
/// <para>
/// It stores the commit graph structure along with some extra metadata to speed
/// up graph walks. By listing commit OIDs in lexicographic order, we can
/// identify an integer position for each commit and refer to the parents of a
/// commit using those integer positions. We use binary search to find initial
/// commits and then use the integer positions for fast lookups during the walk.
/// </para>
/// </remarks>
[Sharpen.JavaName("CommitGraph")]
public interface ICommitGraph {
	internal sealed class CommitGraph_1 : ICommitGraph {
		internal CommitGraph_1() {
		}

		public int FindGraphPosition(AnyObjectId commit) {
			return -1;
		}

		public ICommitGraph.ICommitData GetCommitData(int graphPos) {
			return null;
		}

		public ObjectId GetObjectId(int graphPos) {
			return null;
		}

		public ChangedPathFilter GetChangedPathFilter(int graphPos) {
			return null;
		}

		public long CommitCnt => 0;
	}

	/// <summary>Empty <see cref="ICommitGraph"/> with no results.</summary>
	[Sharpen.JavaName("EMPTY")] public static readonly ICommitGraph Empty = new CommitGraph_1();

	/// <summary>Find the position in the commit-graph of the commit.</summary>
	/// <param name="commit">the commit for which the commit-graph position will be found.</param>
	/// <returns>the commit-graph position or -1 if the object was not found.</returns>
	/// <remarks>
	/// The position can only be used within the CommitGraph Instance you got it
	/// from. That's because the graph position of the same commit may be
	/// different in CommitGraph obtained at different times (eg., regenerated
	/// new commit-graph).
	/// </remarks>
	int FindGraphPosition(AnyObjectId commit);

	/// <summary>Get the metadata of a commit。</summary>
	/// <param name="graphPos">the position in the commit-graph of the object.</param>
	/// <returns>the metadata of a commit or null if it's not found.</returns>
	/// <remarks>
	/// <para>
	/// This function runs in time O(1).
	/// </para><para>
	/// In the process of commit history traversal,
	/// <see cref="ICommitGraph.ICommitData.Parents"/> makes us get the graphPos of the commit's
	/// parents in advance, so that we can avoid O(logN) lookup and use O(1)
	/// lookup instead.</para>
	/// </remarks>
	ICommitGraph.ICommitData GetCommitData(int graphPos);

	/// <summary>Get the object at the commit-graph position.</summary>
	/// <param name="graphPos">the position in the commit-graph of the object.</param>
	/// <returns>the ObjectId or null if it's not found.</returns>
	ObjectId GetObjectId(int graphPos);

	/// <summary>Get the changed path filter of the object at the commit-graph position.</summary>
	/// <param name="graphPos">the position in the commit-graph of the object.</param>
	/// <returns>the bloom filter or null if it's not found.</returns>
	ChangedPathFilter GetChangedPathFilter(int graphPos);

	/// <summary>Obtain the total number of commits described by this commit-graph.</summary>
	/// <value>number of commits in this commit-graph.</value>
	long CommitCnt { get; }

	/// <summary>Metadata of a commit in commit data chunk.</summary>
	[Sharpen.JavaName("CommitData")]
	public interface ICommitData {
		/// <summary>Get a reference to this commit's tree.</summary>
		/// <value>tree of this commit.</value>
		ObjectId Tree { get; }

		/// <summary>Obtain an array of all parents.</summary>
		/// <value>the array of parents.</value>
		/// <remarks>
		/// The method only provides the graph positions of parents in
		/// commit-graph, call <see cref="ICommitGraph.GetObjectId"/> to get the
		/// real objectId.
		/// </remarks>
		int[] Parents { get; }

		/// <summary>Time from the "committer" line.</summary>
		/// <value>the commit time in seconds since EPOCH.</value>
		long CommitTime { get; }

		/// <summary>Get the generation number (the distance from the root) of the commit.</summary>
		/// <value>
		/// the generation number or
		///         <see cref="Constants.CommitGenerationNotComputed"/>
		///         if the writer didn't calculate it.
		/// </value>
		int Generation { get; }
	}
}
