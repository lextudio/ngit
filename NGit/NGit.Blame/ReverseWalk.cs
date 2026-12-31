/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Blame;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;

internal sealed class ReverseWalk : RevWalk {
	internal ReverseWalk(Repository repo) : base(repo) {
	}

	public override ReverseWalk.ReverseCommit Next() {
		ReverseWalk.ReverseCommit c = (ReverseWalk.ReverseCommit)base.Next();
		if (c == null) {
			return null;
		}
		for (int pIdx = 0; pIdx < c.ParentCount; pIdx++) {
			((ReverseWalk.ReverseCommit)c.GetParent(pIdx)).AddChild(c);
		}
		return c;
	}

	protected internal override RevCommit CreateCommit(AnyObjectId id, int graphPos) {
		return new ReverseWalk.ReverseCommit(id, graphPos);
	}

	internal sealed class ReverseCommit : RevCommit {
		[Sharpen.JavaName("NO_CHILDREN")] internal static readonly ReverseWalk.ReverseCommit[] NoChildren = new ReverseWalk.ReverseCommit[] {  };

		internal ReverseWalk.ReverseCommit[] children = NoChildren;

		internal ReverseCommit(AnyObjectId id, int graphPosition) : base(id, graphPosition) {
		}

		internal void AddChild(ReverseWalk.ReverseCommit c) {
			// Always put the most recent child onto the front of the list.
			// This works correctly because our ReverseWalk parent (above)
			// runs in COMMIT_TIME_DESC order. Older commits will be popped
			// later and should go in front of the children list so they are
			// visited first by BlameGenerator when considering candidates.
			int cnt = children.Length;
			switch (cnt) {
			case 0:
				children = new ReverseWalk.ReverseCommit[] { c };
				break;
			case 1:
				children = new ReverseWalk.ReverseCommit[] { c, children[0] };
				break;
			default:
				ReverseWalk.ReverseCommit[] n = new ReverseWalk.ReverseCommit[1 + cnt];
				n[0] = c;
				JavaSystem.Arraycopy(children, 0, n, 1, cnt);
				children = n;
				break;
			}
		}

		internal int ChildCount => children.Length;

		internal ReverseWalk.ReverseCommit GetChild(int nth) {
			return children[nth];
		}
	}
}
