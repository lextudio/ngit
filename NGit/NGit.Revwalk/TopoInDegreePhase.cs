/*
 * Copyright (c) 2026 Vector Informatik GmbH
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using Constants = NGit.Constants;

internal sealed class TopoInDegreePhase : TopoPhase {
	private readonly TopoExplorePhase explorePhase;

	private readonly AbstractCommitRewriter rewriter;

	private readonly RevFlag topoSeen;

	private readonly AbstractRevQueue ready;

	private int minGeneration = Constants.COMMIT_GENERATION_UNKNOWN;

	internal TopoInDegreePhase(RevWalk walker, TopoExplorePhase explorePhase, bool needsRewrite) : base(walker, "INDEGREE") {
		//$NON-NLS-1$
		this.explorePhase = explorePhase;
		this.rewriter = needsRewrite ? new TopoInDegreePhase.TopoRewriter(this) : null;
		this.topoSeen = walker.NewFlag("TOPO_SEEN");
		//$NON-NLS-1$
		this.ready = RevWalk.NewDateRevQueue(walker.IsFirstParent());
	}

	internal void Initialize(AbstractRevQueue p) {
		List<RevCommit> roots = new ArrayList<RevCommit>();
		for (RevCommit root = p.Next(); root != null; root = p.Next()) {
			roots.Add(root);
			CheckUpdateMinGeneration(root);
			explorePhase.Enqueue(root);
			Enqueue(root);
		}
		CalculateInDegrees(minGeneration);
		foreach (RevCommit root in roots) {
			CheckAddReady(root);
		}
	}

	internal void CalculateInDegrees(int cutoff) {
		RevCommit c;
		while ((c = TryRemove(cutoff)) != null) {
			// Only perform inDegree calculation on commits, whose history has
			// been rewritten
			c = RewriteIfNeeded(c);
			VisitChild(c);
		}
	}

	private RevCommit RewriteIfNeeded(RevCommit c) {
		explorePhase.Explore(c.GetEffectiveGeneration());
		if (rewriter != null) {
			return rewriter.RewriteParents(c);
		}
		return c;
	}

	private void VisitChild(RevCommit c) {
		foreach (RevCommit p in c.GetParents()) {
			if (p.Has(RevFlag.UNINTERESTING) || p.Has(RevFlag.UNSHALLOW)) {
				continue;
			}
			p.inDegree++;
			Enqueue(p);
			if (walker.IsFirstParent()) {
				break;
			}
		}
	}

	internal RevCommit NextReady() {
		RevCommit c = ready.Next();
		if (c == null) {
			return null;
		}
		Expand(c);
		return c;
	}

	internal override int GetAllocatedFlags() {
		return base.GetAllocatedFlags() | topoSeen.mask;
	}

	private void Expand(RevCommit c) {
		foreach (RevCommit p in c.GetParents()) {
			if (p.Has(RevFlag.UNINTERESTING)) {
				continue;
			}
			if (CheckUpdateMinGeneration(p)) {
				CalculateInDegrees(minGeneration);
			}
			p.inDegree--;
			CheckAddReady(p);
			if (walker.IsFirstParent()) {
				return;
			}
		}
	}

	private void CheckAddReady(RevCommit p) {
		if (p.inDegree == 0 && !p.Has(topoSeen)) {
			p.Add(topoSeen);
			ready.Add(p);
		}
	}

	private bool CheckUpdateMinGeneration(RevCommit c) {
		RevWalkUtils.EnsureHeadersParsed(c, walker);
		int generation = c.GetEffectiveGeneration();
		if (generation < minGeneration) {
			minGeneration = generation;
			return true;
		}
		return false;
	}

	internal class TopoRewriter : AbstractCommitRewriter {
		internal TopoRewriter(TopoInDegreePhase outer_) : base(outer_.walker.IsFirstParent()) {
			this.outer_ = outer_;
		}

		internal override void ApplyFilterToParents(RevCommit c) {
			foreach (RevCommit p in c.GetParents()) {
				if ((p.flags & RevWalk.TREE_REV_FILTER_APPLIED) == 0) {
					RevWalkUtils.EnsureHeadersParsed(p, outer_.walker);
					outer_.explorePhase.Explore(p.GetEffectiveGeneration());
				}
			}
		}

		internal readonly TopoInDegreePhase outer_;
	}
}
