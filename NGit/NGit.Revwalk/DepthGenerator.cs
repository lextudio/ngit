/*
 * Copyright (C) 2010, Garmin International
 * Copyright (C) 2010, Matt Fischer <matt.fischer@garmin.com> and others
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
using ObjectId = NGit.ObjectId;

/// <summary>Only produce commits which are below a specified depth.</summary>
/// <seealso cref="IDepthWalk"/>
internal class DepthGenerator : Generator {
	private readonly FIFORevQueue pending;

	private readonly int depth;

	private readonly int deepenSince;

	private readonly RevWalk walk;

	/// <summary>
	/// Commits which the normal framework has marked as UNINTERESTING,
	/// but which we now care about again.  This happens if a client is
	/// extending a shallow checkout to become deeper--the new commits at
	/// the bottom of the graph need to be sent, even though they are
	/// below other commits which the client already has.
	/// </summary>
	private readonly RevFlag REINTERESTING;

	/// <summary>Commits reachable from commits that the client specified using --shallow-exclude.</summary>
	private readonly RevFlag DEEPEN_NOT;

	/// <param name="w">walk used for depth filtering</param>
	/// <param name="s">Parent generator</param>
	/// <exception cref="MissingObjectException">if an object is missing</exception>
	/// <exception cref="IncorrectObjectTypeException">if an object has an unexpected type</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	internal DepthGenerator(IDepthWalk w, Generator s) : base(s.firstParent) {
		pending = new FIFORevQueue(firstParent);
		walk = (RevWalk)w;
		this.depth = w.Depth;
		this.deepenSince = w.DeepenSince;
		this.REINTERESTING = w.ReinterestingFlag;
		this.DEEPEN_NOT = w.DeepenNotFlag;
		s.ShareFreeList(pending);
		// Begin by sucking out all of the source's commits, and
		// adding them to the pending queue
		FIFORevQueue unshallowCommits = new FIFORevQueue();
		for (; ; ) {
			RevCommit c = s.Next();
			if (c == null) {
				break;
			}
			if (c.Has(RevFlag.Unshallow)) {
				unshallowCommits.Add(c);
			}
			else if (((IDepthWalk.Commit)c).Depth == 0) {
				pending.Add(c);
			}
		}
		// Move unshallow commits to the front so that the REINTERESTING flag
		// carry over code is executed first.
		for (; ; ) {
			RevCommit c = unshallowCommits.Next();
			if (c == null) {
				break;
			}
			pending.Unpop(c);
		}
		// Mark DEEPEN_NOT on all deepen-not commits and their ancestors.
		// TODO(jonathantanmy): This implementation is somewhat
		// inefficient in that any "deepen-not <ref>" in the request
		// results in all commits reachable from that ref being parsed
		// and marked, even if the commit topology is such that it is
		// not necessary.
		foreach (ObjectId oid in w.DeepenNots) {
			RevCommit c;
			try {
				c = walk.ParseCommit(oid);
			}
			catch (IncorrectObjectTypeException notCommit) {
				// The C Git implementation silently tolerates
				// non-commits, so do the same here.
				continue;
			}
			FIFORevQueue queue = new FIFORevQueue();
			queue.Add(c);
			while ((c = queue.Next()) != null) {
				if (c.Has(DEEPEN_NOT)) {
					continue;
				}
				walk.ParseHeaders(c);
				c.Add(DEEPEN_NOT);
				foreach (RevCommit p in c.Parents) {
					queue.Add(p);
				}
			}
		}
	}

	internal override int OutputType() {
		return pending.OutputType() | Generator.HasUninteresting;
	}

	public override void ShareFreeList(BlockRevQueue q) {
		pending.ShareFreeList(q);
	}

	public override RevCommit Next() {
		// Perform a breadth-first descent into the commit graph,
		// marking depths as we go.  This means that if a commit is
		// reachable by more than one route, we are guaranteed to
		// arrive by the shortest route first.
		for (; ; ) {
			IDepthWalk.Commit c = (IDepthWalk.Commit)pending.Next();
			if (c == null) {
				return null;
			}
			if ((c.flags & RevWalk.Parsed) == 0) {
				c.ParseHeaders(walk);
			}
			if (c.CommitTime < deepenSince) {
				continue;
			}
			if (c.Has(DEEPEN_NOT)) {
				continue;
			}
			int newDepth = c.depth + 1;
			int n = c.ParentCount;
			for (int i = 0; i < n; i++) {
				if (firstParent && i > 0) {
					break;
				}
				RevCommit p = c.GetParent(i);
				IDepthWalk.Commit dp = (IDepthWalk.Commit)p;
				// If no depth has been assigned to this commit, assign
				// it now.  Since we arrive by the shortest route first,
				// this depth is guaranteed to be the smallest value that
				// any path could produce.
				if (dp.depth == -1) {
					bool failsDeepenSince = false;
					if (deepenSince != 0) {
						if ((p.flags & RevWalk.Parsed) == 0) {
							p.ParseHeaders(walk);
						}
						failsDeepenSince = p.CommitTime < deepenSince;
					}
					dp.depth = newDepth;
					// If the parent is not too deep and was not excluded, add
					// it to the queue so that we can produce it later
					if (newDepth <= depth && !failsDeepenSince && !p.Has(DEEPEN_NOT)) {
						pending.Add(p);
					}
					else {
						dp.makesChildBoundary = true;
					}
				}
				if (dp.makesChildBoundary) {
					c.isBoundary = true;
				}
				// If the current commit has become unshallowed, everything
				// below us is new to the client.  Mark its parent as
				// re-interesting, and carry that flag downward to all
				// of its ancestors.
				if (c.Has(RevFlag.Unshallow) || c.Has(REINTERESTING)) {
					p.Add(REINTERESTING);
					p.flags &= ~RevWalk.Uninteresting;
				}
			}
			bool produce = true;
			// Unshallow commits are uninteresting, but still need to be sent
			// up to the PackWriter so that it will exclude objects correctly.
			// All other uninteresting commits should be omitted.
			if ((c.flags & RevWalk.Uninteresting) != 0 && !c.Has(RevFlag.Unshallow)) {
				produce = false;
			}
			if (c.CommitTime < deepenSince) {
				produce = false;
			}
			if (produce) {
				return c;
			}
		}
	}
}
