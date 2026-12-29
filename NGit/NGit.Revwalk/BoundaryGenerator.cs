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

internal class BoundaryGenerator : Generator {
	internal const int UNINTERESTING = RevWalk.UNINTERESTING;

	internal Generator g;

	internal BoundaryGenerator(RevWalk w, Generator s) : base(s.firstParent) {
		g = new BoundaryGenerator.InitialGenerator(this, w, s);
	}

	internal override int OutputType() {
		return g.OutputType() | Generator.HAS_UNINTERESTING;
	}

	public override void ShareFreeList(BlockRevQueue q) {
		g.ShareFreeList(q);
	}

	public override RevCommit Next() {
		return g.Next();
	}

	internal class InitialGenerator : Generator {
		internal const int PARSED = RevWalk.PARSED;

		internal const int DUPLICATE = RevWalk.TEMP_MARK;

		internal readonly RevWalk walk;

		internal readonly FIFORevQueue held;

		internal readonly Generator source;

		internal InitialGenerator(BoundaryGenerator outer_, RevWalk w, Generator s) : base(s.firstParent) {
			this.outer_ = outer_;
			walk = w;
			held = new FIFORevQueue(firstParent);
			source = s;
			source.ShareFreeList(held);
		}

		internal override int OutputType() {
			return source.OutputType();
		}

		public override void ShareFreeList(BlockRevQueue q) {
			q.ShareFreeList(held);
		}

		public override RevCommit Next() {
			RevCommit c = source.Next();
			if (c != null) {
				int n = c.GetParentCount();
				for (int i = 0; i < n; i++) {
					if (firstParent && i > 0) {
						break;
					}
					RevCommit p = c.GetParent(i);
					if ((p.flags & UNINTERESTING) != 0 && !p.Has(RevFlag.UNSHALLOW)) {
						held.Add(p);
					}
				}
				return c;
			}
			FIFORevQueue boundary = new FIFORevQueue(firstParent);
			boundary.ShareFreeList(held);
			for (; ; ) {
				c = held.Next();
				if (c == null) {
					break;
				}
				if ((c.flags & DUPLICATE) != 0) {
					continue;
				}
				if ((c.flags & PARSED) == 0) {
					c.ParseHeaders(walk);
				}
				c.flags |= DUPLICATE;
				boundary.Add(c);
			}
			boundary.RemoveFlag(DUPLICATE);
			outer_.g = boundary;
			return boundary.Next();
		}

		internal readonly BoundaryGenerator outer_;
	}
}
