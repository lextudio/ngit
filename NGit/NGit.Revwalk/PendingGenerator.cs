/*
 * Copyright (C) 2009, Google Inc.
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
using ObjectId = NGit.ObjectId;
using RevFilter = NGit.Revwalk.Filter.RevFilter;
using StopWalkException = NGit.Errors.StopWalkException;

/// <summary>Default (and first pass) RevCommit Generator implementation for RevWalk.</summary>
/// <remarks>
/// This generator starts from a set of one or more commits and process them in
/// descending (newest to oldest) commit time order. Commits automatically cause
/// their parents to be enqueued for further processing, allowing the entire
/// commit graph to be walked. A <see cref="RevFilter"/> may be used to select a subset
/// of the commits and return them to the caller.
/// </remarks>
internal class PendingGenerator : Generator {
	[Sharpen.JavaName("PARSED")] private const int Parsed = RevWalk.Parsed;

	[Sharpen.JavaName("SEEN")] private const int Seen = RevWalk.Seen;

	[Sharpen.JavaName("UNINTERESTING")] private const int Uninteresting = RevWalk.Uninteresting;

	/// <summary>Number of additional commits to scan after we think we are done.</summary>
	/// <remarks>
	/// This small buffer of commits is scanned to ensure we didn't miss anything
	/// as a result of clock skew when the commits were made. We need to set our
	/// constant to 1 additional commit due to the use of a pre-increment
	/// operator when accessing the value.
	/// </remarks>
	[Sharpen.JavaName("OVER_SCAN")] internal const int OverScan = 5 + 1;

	/// <summary>A commit near the end of time, to initialize <c>last</c> with.</summary>
	[Sharpen.JavaName("INIT_LAST")] private static readonly RevCommit InitLast;

	private readonly RevWalk walker;

	private readonly DateRevQueue pending;

	private readonly RevFilter filter;

	private readonly int output;

	/// <summary>Last commit produced to the caller from <c>next()</c>.</summary>
	private RevCommit last = InitLast;

	/// <summary>Number of commits we have remaining in our over-scan allotment.</summary>
	/// <remarks>
	/// Only relevant if there are <c>UNINTERESTING</c> commits in the
	/// <c>pending</c> queue.
	/// </remarks>
	private int overScan = OverScan;

	private readonly bool canDispose;

	internal PendingGenerator(RevWalk w, DateRevQueue p, RevFilter f, int @out, bool canDispose) : base(w.IsFirstParent) {
		this.walker = w;
		this.pending = p;
		this.filter = f;
		this.output = @out;
		this.canDispose = canDispose;
	}

	internal override int OutputType() {
		return output | Generator.SortCommitTimeDesc;
	}

	public override RevCommit Next() {
		try {
			for (; ; ) {
				RevCommit c = pending.Next();
				if (c == null) {
					return null;
				}
				bool produce;
				bool hadBody = c.RawBuffer != null;
				if ((c.flags & Uninteresting) != 0) {
					produce = false;
				}
				else {
					if (filter.RequiresCommitBody() && !hadBody) {
						c.ParseBody(walker);
					}
					produce = filter.Include(walker, c);
				}
				int parentCount = c.ParentCount;
				for (int i = 0; i < parentCount; i++) {
					RevCommit p = c.GetParent(i);
					// If the commit is uninteresting, don't try to prune
					// parents because we want the maximal uninteresting set.
					if (firstParent && i > 0 && (c.flags & Uninteresting) == 0) {
						continue;
					}
					if ((p.flags & Seen) != 0) {
						continue;
					}
					if ((p.flags & Parsed) == 0) {
						p.ParseHeaders(walker);
					}
					p.flags |= Seen;
					pending.Add(p);
				}
				walker.CarryFlagsImpl(c);
				if ((c.flags & Uninteresting) != 0) {
					if (pending.EverbodyHasFlag(Uninteresting)) {
						RevCommit n = pending.Peek();
						if (n != null && n.commitTime >= last.commitTime) {
							// This is too close to call. The next commit we
							// would pop is dated after the last one produced.
							// We have to keep going to ensure that we carry
							// flags as much as necessary.
							//
							overScan = OverScan;
						}
						else if (--overScan == 0) {
							throw StopWalkException.Instance;
						}
					}
					else {
						overScan = OverScan;
					}
					if (canDispose && !hadBody) {
						c.DisposeBody();
					}
					continue;
				}
				if (produce) {
					return last = c;
				}
				else if (canDispose && !hadBody) {
					c.DisposeBody();
				}
			}
		}
		catch (StopWalkException swe) {
			pending.Clear();
			return null;
		}
	}

	static PendingGenerator() {
		{
			InitLast = new RevCommit(ObjectId.ZeroId());
			InitLast.commitTime = Integer.MAX_VALUE;
		}
	}
}
