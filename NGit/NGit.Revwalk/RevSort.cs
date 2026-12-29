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

/*
 * Sorting strategies supported by {@link org.eclipse.jgit.revwalk.RevWalk} and
 * {@link org.eclipse.jgit.revwalk.ObjectWalk}.
 */
public class RevSort : Sharpen.Enum {
	/*
	 * No specific sorting is requested.
	 * <p>
	 * Applications should not rely upon the ordering produced by this strategy.
	 * Any ordering in the output is caused by low level implementation details
	 * and may change without notice.
	 */
	public static readonly RevSort NONE = (RevSort)new RevSort().Init("NONE", 0);

	/*
	 * Sort by commit time, descending (newest first, oldest last).
	 * <p>
	 * This strategy can be combined with {@link #TOPO}.
	 */
	public static readonly RevSort COMMIT_TIME_DESC = (RevSort)new RevSort().Init("COMMIT_TIME_DESC", 1);

	/*
	 * Topological sorting (all children before parents).
	 * <p>
	 * This strategy can be combined with {@link #COMMIT_TIME_DESC}.
	 */
	public static readonly RevSort TOPO = (RevSort)new RevSort().Init("TOPO", 2);

	/*
	 * Topological sorting (all children before parents) without intermixing
	 * lines of history.
	 * <p>
	 * This behavior more closely resembles C Git's git-log --topo-order than
	 * {@link #TOPO}. See C Git's topo-order <a href=
	 * "https://git-scm.com/docs/git-log#Documentation/git-log.txt---topo-order">description</a>.
	 *
	 * @since 5.8
	 */
	public static readonly RevSort TOPO_KEEP_BRANCH_TOGETHER = (RevSort)new RevSort().Init("TOPO_KEEP_BRANCH_TOGETHER", 3);

	/*
	 * Flip the output into the reverse ordering.
	 * <p>
	 * This strategy can be combined with the others described by this type as
	 * it is usually performed at the very end.
	 */
	public static readonly RevSort REVERSE = (RevSort)new RevSort().Init("REVERSE", 4);

	/*
	 * Include {@link RevFlag#UNINTERESTING} boundary commits after all others.
	 * In {@link ObjectWalk}, objects associated with such commits (trees,
	 * blobs), and all other objects marked explicitly as UNINTERESTING are also
	 * included.
	 * <p>
	 * A boundary commit is a UNINTERESTING parent of an interesting commit that
	 * was previously output.
	 */
	public static readonly RevSort BOUNDARY = (RevSort)new RevSort().Init("BOUNDARY", 5);

	private static readonly RevSort[] values_ = { NONE, COMMIT_TIME_DESC, TOPO, TOPO_KEEP_BRANCH_TOGETHER, REVERSE, BOUNDARY };

	public static RevSort[] Values() {
		return (RevSort[])values_.Clone();
	}

	public static RevSort ValueOf(string name) {
		return (RevSort)Sharpen.Enum.ValueOf(typeof(RevSort), name);
	}
}
