/*
 * Copyright (C) 2020, Google LLC. and others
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

/// <summary>Sorts commits in topological order without intermixing lines of history.</summary>
internal class TopoNonIntermixSortGenerator : Generator {
	[Sharpen.JavaName("TOPO_QUEUED")] private const int TopoQueued = RevWalk.TopoQueued;

	private readonly FIFORevQueue pending;

	private readonly int outputType;

	/// <summary>Create a new sorter and completely spin the generator.</summary>
	/// <param name="s">generator to pull all commits out of, and into this buffer.</param>
	/// <exception cref="MissingObjectException">if an object is missing</exception>
	/// <exception cref="IncorrectObjectTypeException">if an object has an unexpected type</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// When the constructor completes the supplied generator will have no
	/// commits remaining, as all of the commits will be held inside of this
	/// generator's internal buffer.
	/// </remarks>
	internal TopoNonIntermixSortGenerator(Generator s) : base(s.firstParent) {
		pending = new FIFORevQueue(firstParent);
		outputType = s.OutputType() | Generator.SortTopo;
		s.ShareFreeList(pending);
		for (; ; ) {
			RevCommit c = s.Next();
			if (c == null) {
				break;
			}
			if ((c.flags & TopoQueued) == 0) {
				foreach (RevCommit p in c.Parents) {
					p.inDegree++;
					if (firstParent) {
						break;
					}
				}
			}
			c.flags |= TopoQueued;
			pending.Add(c);
		}
	}

	internal override int OutputType() {
		return outputType;
	}

	public override void ShareFreeList(BlockRevQueue q) {
		q.ShareFreeList(pending);
	}

	public override RevCommit Next() {
		for (; ; ) {
			RevCommit c = pending.Next();
			if (c == null) {
				return null;
			}
			if (c.inDegree > 0) {
				// At least one of our children is missing. We delay
				// production until all of our children are output.
				//
				continue;
			}
			if ((c.flags & TopoQueued) == 0) {
				// c is a parent that already produced or a parent that
				// was never in the priority queue and should never produce.
				//
				continue;
			}
			foreach (RevCommit p in c.Parents) {
				if (--p.inDegree == 0 && (p.flags & TopoQueued) != 0) {
					// The parent has no unproduced interesting children. unpop
					// the parent so it goes right behind this child. This means
					// that this parent commit may appear in "pending" more than
					// once, but this is safe since upon the second and
					// subsequent iterations with this commit, it will no longer
					// have TOPO_QUEUED set, and thus will be skipped.
					//
					pending.Unpop(p);
				}
				if (firstParent) {
					break;
				}
			}
			c.flags &= ~TopoQueued;
			return c;
		}
	}
}
