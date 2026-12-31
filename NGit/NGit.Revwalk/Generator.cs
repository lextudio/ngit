/*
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
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using MissingObjectException = NGit.Errors.MissingObjectException;

/// <summary>Produces commits for RevWalk to return to applications.</summary>
/// <seealso cref="PendingGenerator"/>
/// <seealso cref="StartGenerator"/>
/// <remarks>
/// Implementations of this basic class provide the real work behind RevWalk.
/// Conceptually a Generator is an iterator or a queue, it returns commits until
/// there are no more relevant. Generators may be piped/stacked together to
/// create a more complex set of operations.
/// </remarks>
public abstract class Generator {
	/// <summary>Commits are sorted by commit date and time, descending.</summary>
	[Sharpen.JavaName("SORT_COMMIT_TIME_DESC")] internal const int SortCommitTimeDesc = 1 << 0;

	/// <summary>Output may have <c>RevWalk.REWRITE</c> marked on it.</summary>
	[Sharpen.JavaName("HAS_REWRITE")] internal const int HasRewrite = 1 << 1;

	/// <summary>Output needs <see cref="RewriteGenerator"/>.</summary>
	[Sharpen.JavaName("NEEDS_REWRITE")] internal const int NeedsRewrite = 1 << 2;

	/// <summary>Topological ordering is enforced (all children before parents).</summary>
	[Sharpen.JavaName("SORT_TOPO")] internal const int SortTopo = 1 << 3;

	/// <summary>Output may have <c>RevWalk.UNINTERESTING</c> marked on it.</summary>
	[Sharpen.JavaName("HAS_UNINTERESTING")] internal const int HasUninteresting = 1 << 4;

	protected internal readonly bool firstParent;

	protected internal Generator(bool firstParent) {
		this.firstParent = firstParent;
	}

	/// <summary>Connect the supplied queue to this generator's own free list (if any).</summary>
	/// <param name="q">another FIFO queue that wants to share our queue's free list.</param>
	public virtual void ShareFreeList(BlockRevQueue q) {
		// Do nothing by default.
	}

	/// <summary>Obtain flags describing the output behavior of this generator.</summary>
	/// <returns>
	/// one or more of the constants declared in this class, describing
	///         how this generator produces its results.
	/// </returns>
	internal abstract int OutputType();

	/// <summary>Return the next commit to the application, or the next generator.</summary>
	/// <returns>next available commit; null if no more are to be returned.</returns>
	/// <exception cref="MissingObjectException">if an object is missing</exception>
	/// <exception cref="IncorrectObjectTypeException">if an object has an unexpected type</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public abstract RevCommit Next();
}
