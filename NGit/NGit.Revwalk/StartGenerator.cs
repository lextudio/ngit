/*
 * Copyright (C) 2008-2009, Google Inc.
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
using AndRevFilter = NGit.Revwalk.Filter.AndRevFilter;
using JGitText = NGit.Internal.JGitText;
using RevFilter = NGit.Revwalk.Filter.RevFilter;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;

/// <summary>Initial RevWalk generator that bootstraps a new walk.</summary>
/// <remarks>
/// Initially RevWalk starts with this generator as its chosen implementation.
/// The first request for a RevCommit from the RevWalk instance calls to our
/// <c>next()</c> method, and we replace ourselves with the best Generator
/// implementation available based upon the current RevWalk configuration.
/// </remarks>
internal class StartGenerator : Generator {
	private readonly RevWalk walker;

	internal StartGenerator(RevWalk w) : base(w.IsFirstParent) {
		walker = w;
	}

	internal override int OutputType() {
		return 0;
	}

	public override RevCommit Next() {
		Generator g;
		RevWalk w = walker;
		RevFilter rf = w.RevFilter;
		TreeFilter tf = w.TreeFilter;
		AbstractRevQueue q = walker.queue;
		if (rf == RevFilter.MERGE_BASE) {
			// Computing for merge bases is a special case and does not
			// use the bulk of the generator pipeline.
			//
			if (tf != TreeFilter.ALL) {
				throw new System.InvalidOperationException(MessageFormat.Format(JGitText.Get().cannotCombineTreeFilterWithRevFilter, tf, rf));
			}
			if (w.IsFirstParent) {
				throw new System.InvalidOperationException(JGitText.Get().cannotFindMergeBaseUsingFirstParent);
			}
			MergeBaseGenerator mbg = new MergeBaseGenerator(w);
			walker.pending = mbg;
			walker.queue = AbstractRevQueue.EMPTY_QUEUE;
			mbg.Init(q);
			return mbg.Next();
		}
		bool uninteresting = q.AnybodyHasFlag(RevWalk.UNINTERESTING);
		bool boundary = walker.HasRevSort(RevSort.BOUNDARY);
		if (!boundary && walker is ObjectWalk) {
			// The object walker requires boundary support to color
			// trees and blobs at the boundary uninteresting so it
			// does not produce those in the result.
			//
			boundary = true;
		}
		if (boundary && !uninteresting) {
			// If we were not fed uninteresting commits we will never
			// construct a boundary. There is no reason to include the
			// extra overhead associated with that in our pipeline.
			//
			boundary = false;
		}
		DateRevQueue pending;
		int pendingOutputType = 0;
		if (q is DateRevQueue) {
			pending = (DateRevQueue)q;
		}
		else {
			pending = RevWalk.NewDateRevQueue(q);
		}
		if (tf != TreeFilter.ALL) {
			int rewriteFlag;
			if (w.RewriteParents) {
				pendingOutputType |= Generator.HAS_REWRITE | Generator.NEEDS_REWRITE;
				rewriteFlag = RevWalk.REWRITE;
			}
			else {
				rewriteFlag = 0;
			}
			rf = AndRevFilter.Create(new TreeRevFilter(w, tf, rewriteFlag), rf);
		}
		walker.queue = q;
		if (walker.HasRevSort(RevSort.TOPO) && walker.HasRevSort(RevSort.TOPO_KEEP_BRANCH_TOGETHER)) {
			throw new System.InvalidOperationException(JGitText.Get().cannotCombineTopoSortWithTopoKeepBranchTogetherSort);
		}
		if (walker is DepthWalk) {
			DepthWalk dw = (DepthWalk)walker;
			g = new DepthGenerator(dw, pending);
		}
		else {
			// Because the boundary generator may produce uninteresting
			// commits we cannot allow the pending generator to dispose
			// of them early.
			//
			bool canDispose = !walker.HasRevSort(RevSort.BOUNDARY);
			g = new PendingGenerator(w, pending, rf, pendingOutputType, canDispose);
		}
		if ((g.OutputType() & Generator.NEEDS_REWRITE) != 0) {
			g = new RewriteGenerator(g);
		}
		if (walker.HasRevSort(RevSort.TOPO) && (g.OutputType() & Generator.SORT_TOPO) == 0) {
			g = new TopoSortGenerator(g);
		}
		else if (walker.HasRevSort(RevSort.TOPO_KEEP_BRANCH_TOGETHER) && (g.OutputType() & Generator.SORT_TOPO) == 0) {
			g = new TopoNonIntermixSortGenerator(g);
		}
		if (walker.HasRevSort(RevSort.REVERSE)) {
			g = new LIFORevQueue(g);
		}
		if (boundary) {
			g = new BoundaryGenerator(w, g);
		}
		else if (uninteresting) {
			// Try to protect ourselves from uninteresting commits producing
			// due to clock skew in the commit time stamps. Delay such that
			// we have a chance at coloring enough of the graph correctly,
			// and then strip any UNINTERESTING nodes that may have leaked
			// through early.
			//
			if (pending.Peek() != null) {
				g = new DelayRevQueue(g);
			}
			g = new FixUninterestingGenerator(g);
		}
		w.pending = g;
		return g.Next();
	}
}
