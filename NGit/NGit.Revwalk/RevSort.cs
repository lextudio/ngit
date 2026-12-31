/*
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;

/// <summary>
/// Sorting strategies supported by <see cref="RevWalk"/> and
/// <see cref="ObjectWalk"/>.
/// </summary>
public class RevSort : Sharpen.Enum {
	/// <summary>No specific sorting is requested.</summary>
	/// <remarks>
	/// Applications should not rely upon the ordering produced by this strategy.
	/// Any ordering in the output is caused by low level implementation details
	/// and may change without notice.
	/// </remarks>
	[Sharpen.JavaName("NONE")] public static readonly RevSort None = (RevSort)new RevSort().Init("NONE", 0);

	/// <summary>Sort by commit time, descending (newest first, oldest last).</summary>
	/// <remarks>This strategy can be combined with <see cref="RevSort.Topo"/>.</remarks>
	[Sharpen.JavaName("COMMIT_TIME_DESC")] public static readonly RevSort CommitTimeDesc = (RevSort)new RevSort().Init("COMMIT_TIME_DESC", 1);

	/// <summary>Topological sorting (all children before parents).</summary>
	/// <remarks>This strategy can be combined with <see cref="RevSort.CommitTimeDesc"/>.</remarks>
	[Sharpen.JavaName("TOPO")] public static readonly RevSort Topo = (RevSort)new RevSort().Init("TOPO", 2);

	/// <summary>
	/// Topological sorting (all children before parents) without intermixing
	/// lines of history.
	/// </summary>
	/// <remarks>
	/// This behavior more closely resembles C Git's git-log --topo-order than
	/// <see cref="RevSort.Topo"/>. See C Git's topo-order <see href="https://git-scm.com/docs/git-log#Documentation/git-log.txt---topo-order">description</see>.
	/// </remarks>
	[Sharpen.JavaName("TOPO_KEEP_BRANCH_TOGETHER")] public static readonly RevSort TopoKeepBranchTogether = (RevSort)new RevSort().Init("TOPO_KEEP_BRANCH_TOGETHER", 3);

	/// <summary>Flip the output into the reverse ordering.</summary>
	/// <remarks>
	/// This strategy can be combined with the others described by this type as
	/// it is usually performed at the very end.
	/// </remarks>
	[Sharpen.JavaName("REVERSE")] public static readonly RevSort Reverse = (RevSort)new RevSort().Init("REVERSE", 4);

	/// <summary>
	/// Include <see cref="RevFlag.Uninteresting"/> boundary commits after all others.
	/// In <see cref="ObjectWalk"/>, objects associated with such commits (trees,
	/// blobs), and all other objects marked explicitly as UNINTERESTING are also
	/// included.
	/// </summary>
	/// <remarks>
	/// A boundary commit is a UNINTERESTING parent of an interesting commit that
	/// was previously output.
	/// </remarks>
	[Sharpen.JavaName("BOUNDARY")] public static readonly RevSort Boundary = (RevSort)new RevSort().Init("BOUNDARY", 5);

	private static readonly RevSort[] values_ = { None, CommitTimeDesc, Topo, TopoKeepBranchTogether, Reverse, Boundary };

	public static RevSort[] Values() {
		return (RevSort[])values_.Clone();
	}

	public static RevSort ValueOf(string name) {
		return (RevSort)Sharpen.Enum.ValueOf(typeof(RevSort), name);
	}
}
