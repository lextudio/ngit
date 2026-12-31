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

internal abstract class AbstractCommitRewriter {
	/// <summary>For <c>cleanup(RevCommit[])</c> to remove duplicate parents.</summary>
	[Sharpen.JavaName("DUPLICATE")] private const int Duplicate = RevWalk.TempMark;

	private readonly bool firstParent;

	internal AbstractCommitRewriter(bool firstParent) {
		this.firstParent = firstParent;
	}

	/// <summary>
	/// Makes sure that the <see cref="TreeRevFilter"/> has been applied to all parents
	/// of this commit
	/// </summary>
	/// <param name="c">given commit</param>
	/// <exception cref="MissingObjectException">if an object is missing</exception>
	/// <exception cref="IncorrectObjectTypeException">if an object has an unexpected type</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	internal abstract void ApplyFilterToParents(RevCommit c);

	internal RevCommit RewriteParents(RevCommit c) {
		ApplyFilterToParents(c);
		bool rewrote = false;
		RevCommit[] pList = c.Parents;
		int nParents = pList.Length;
		for (int i = 0; i < nParents; i++) {
			RevCommit oldp = pList[i];
			RevCommit newp = Rewrite(oldp);
			if (firstParent) {
				if (newp == null) {
					c.parents = RevCommit.NoParents;
				}
				else {
					c.parents = new RevCommit[] { newp };
				}
				return c;
			}
			if (oldp != newp) {
				pList[i] = newp;
				rewrote = true;
			}
		}
		if (rewrote) {
			c.parents = Cleanup(pList);
		}
		return c;
	}

	private RevCommit Rewrite(RevCommit p) {
		while (true) {
			if (p.ParentCount > 1) {
				// This parent is a merge, so keep it.
				//
				return p;
			}
			if ((p.flags & RevWalk.Uninteresting) != 0) {
				// Retain uninteresting parents. They show where the
				// DAG was cut off because it wasn't interesting.
				//
				return p;
			}
			if ((p.flags & RevWalk.Rewrite) == 0) {
				// This parent was not eligible for rewriting. We
				// need to keep it in the DAG.
				//
				return p;
			}
			if (p.ParentCount == 0) {
				// We can't go back any further, other than to
				// just delete the parent entirely.
				//
				return null;
			}
			ApplyFilterToParents(p.GetParent(0));
			p = p.GetParent(0);
		}
	}

	private RevCommit[] Cleanup(RevCommit[] oldList) {
		// Remove any duplicate parents caused due to rewrites (e.g. a merge
		// with two sides that both simplified back into the merge base).
		// We also may have deleted a parent by marking it null.
		//
		int newCnt = 0;
		for (int o = 0; o < oldList.Length; o++) {
			RevCommit p = oldList[o];
			if (p == null) {
				continue;
			}
			if ((p.flags & Duplicate) != 0) {
				oldList[o] = null;
				continue;
			}
			p.flags |= Duplicate;
			newCnt++;
		}
		if (newCnt == oldList.Length) {
			foreach (RevCommit p in oldList) {
				p.flags &= ~Duplicate;
			}
			return oldList;
		}
		RevCommit[] newList = new RevCommit[newCnt];
		newCnt = 0;
		foreach (RevCommit p in oldList) {
			if (p != null) {
				newList[newCnt++] = p;
				p.flags &= ~Duplicate;
			}
		}
		return newList;
	}
}
