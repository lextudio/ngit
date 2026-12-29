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

/* Sorts commits in topological order. */
internal class TopoSortGenerator : Generator {
	private const int TOPO_DELAY = RevWalk.TOPO_DELAY;

	private readonly FIFORevQueue pending;

	private readonly int outputType;

	/*
	 * Create a new sorter and completely spin the generator.
	 * <p>
	 * When the constructor completes the supplied generator will have no
	 * commits remaining, as all of the commits will be held inside of this
	 * generator's internal buffer.
	 *
	 * @param s
	 *            generator to pull all commits out of, and into this buffer.
	 * @throws MissingObjectException
	 *             if an object is missing
	 * @throws IncorrectObjectTypeException
	 *             if an object has an unexpected type
	 * @throws IOException
	 *             if an IO error occurred
	 */
	internal TopoSortGenerator(Generator s) : base(s.firstParent) {
		pending = new FIFORevQueue(firstParent);
		outputType = s.OutputType() | Generator.SORT_TOPO;
		s.ShareFreeList(pending);
		for (; ; ) {
			RevCommit c = s.Next();
			if (c == null) {
				break;
			}
			foreach (RevCommit p in c.GetParents()) {
				if (!p.Has(RevFlag.UNSHALLOW)) {
					p.inDegree++;
				}
				if (firstParent) {
					break;
				}
			}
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
				c.flags |= TOPO_DELAY;
				continue;
			}
			// All of our children have already produced,
			// so it is OK for us to produce now as well.
			//
			foreach (RevCommit p in c.GetParents()) {
				if (--p.inDegree == 0 && (p.flags & TOPO_DELAY) != 0) {
					// This parent tried to come before us, but we are
					// his last child. unpop the parent so it goes right
					// behind this child.
					//
					p.flags &= ~TOPO_DELAY;
					pending.Unpop(p);
				}
				if (firstParent) {
					break;
				}
			}
			return c;
		}
	}
}
