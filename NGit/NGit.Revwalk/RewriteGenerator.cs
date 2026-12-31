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

/// <summary>Replaces a RevCommit's parents until not colored with REWRITE.</summary>
/// <seealso cref="TreeRevFilter"/>
/// <remarks>
/// <para>
/// Before a RevCommit is returned to the caller its parents are updated to
/// create a dense DAG. Instead of reporting the actual parents as recorded when
/// the commit was created the returned commit will reflect the next closest
/// commit that matched the revision walker's filters.
/// </para><para>
/// This generator is the second phase of a path limited revision walk and
/// assumes it is receiving RevCommits from <see cref="TreeRevFilter"/>.</para>
/// </remarks>
internal class RewriteGenerator : Generator {
	private readonly Generator source;

	private readonly FIFORevQueue pending;

	private readonly AbstractCommitRewriter rewriter;

	internal RewriteGenerator(Generator s) : base(s.firstParent) {
		source = s;
		pending = new FIFORevQueue(s.firstParent);
		rewriter = new RewriteGenerator.PendingRewriter(this);
	}

	public override void ShareFreeList(BlockRevQueue q) {
		source.ShareFreeList(q);
	}

	internal override int OutputType() {
		return source.OutputType() & ~Generator.NEEDS_REWRITE;
	}

	public override RevCommit Next() {
		RevCommit c = pending.Next();
		if (c == null) {
			c = source.Next();
			if (c == null) {
				// We are done: Both the source generator and our internal list
				// are completely exhausted.
				return null;
			}
		}
		return rewriter.RewriteParents(c);
	}

	internal class PendingRewriter : AbstractCommitRewriter {
		internal PendingRewriter(RewriteGenerator outer_) : base(outer_.firstParent) {
			this.outer_ = outer_;
		}

		/// <summary>
		/// Makes sure that the <see cref="TreeRevFilter"/> has been applied to all
		/// parents of this commit by the previous <see cref="PendingGenerator"/>.
		/// </summary>
		/// <param name="c">given commit</param>
		/// <exception cref="MissingObjectException">if an object is missing</exception>
		/// <exception cref="IncorrectObjectTypeException">if an object has an unexpected type</exception>
		/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
		internal override void ApplyFilterToParents(RevCommit c) {
			foreach (RevCommit parent in c.Parents) {
				while ((parent.flags & RevWalk.TREE_REV_FILTER_APPLIED) == 0) {
					RevCommit n = outer_.source.Next();
					if (n != null) {
						outer_.pending.Add(n);
					}
					else {
						// Source generator is exhausted; filter has been
						// applied to all commits
						return;
					}
				}
			}
		}

		internal readonly RewriteGenerator outer_;
	}
}
