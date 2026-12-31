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
using JGitText = NGit.Internal.JGitText;
using RevFilter = NGit.Revwalk.Filter.RevFilter;

/// <summary>Computes the merge base(s) of the starting commits.</summary>
/// <remarks>
/// <para>
/// This generator is selected if the RevFilter is only
/// <see cref="RevFilter.MERGE_BASE"/>.
/// </para><para>
/// To compute the merge base we assign a temporary flag to each of the starting
/// commits. The maximum number of starting commits is bounded by the number of
/// free flags available in the RevWalk when the generator is initialized. These
/// flags will be automatically released on the next reset of the RevWalk, but
/// not until then, as they are assigned to commits throughout the history.
/// </para><para>
/// Several internal flags are reused here for a different purpose, but this
/// should not have any impact as this generator should be run alone, and without
/// any other generators wrapped around it.</para>
/// </remarks>
internal class MergeBaseGenerator : Generator {
	private const int PARSED = RevWalk.PARSED;

	private const int IN_PENDING = RevWalk.SEEN;

	private const int POPPED = RevWalk.TEMP_MARK;

	private const int MERGE_BASE = RevWalk.REWRITE;

	private readonly RevWalk walker;

	private readonly DateRevQueue pending;

	private int branchMask;

	private int recarryTest;

	private int recarryMask;

	private int mergeBaseAncestor = -1;

	private ArrayDeque<RevCommit> ret = new ArrayDeque<RevCommit>();

	private MergeBaseGenerator.CarryStack stack;

	internal MergeBaseGenerator(RevWalk w) : base(w.IsFirstParent) {
		walker = w;
		pending = new DateRevQueue(firstParent);
	}

	internal virtual void Init(AbstractRevQueue p) {
		try {
			for (; ; ) {
				RevCommit c = p.Next();
				if (c == null) {
					break;
				}
				Add(c);
			}
			// Setup the condition used by carryOntoOne to detect a late
			// merge base and produce it on the next round.
			//
			recarryTest = branchMask | POPPED;
			recarryMask = branchMask | POPPED | MERGE_BASE;
			mergeBaseAncestor = walker.AllocFlag();
			for (; ; ) {
				RevCommit c = _next();
				if (c == null) {
					break;
				}
				ret.Add(c);
			}
		}
		finally {
			// Always free the flags immediately. This ensures the flags
			// will be available for reuse when the walk resets.
			//
			walker.FreeFlag(branchMask | mergeBaseAncestor);
		}
	}

	private void Add(RevCommit c) {
		int flag = walker.AllocFlag();
		branchMask |= flag;
		if ((c.flags & branchMask) != 0) {
			// This should never happen. RevWalk ensures we get a
			// commit admitted to the initial queue only once. If
			// we see this marks aren't correctly erased.
			//
			throw new System.InvalidOperationException(MessageFormat.Format(JGitText.Get().staleRevFlagsOn, c.Name()));
		}
		c.flags |= flag;
		pending.Add(c);
	}

	internal override int OutputType() {
		return 0;
	}

	private RevCommit _next() {
		for (; ; ) {
			RevCommit c = pending.Next();
			if (c == null) {
				return null;
			}
			foreach (RevCommit p in c.Parents) {
				if ((p.flags & IN_PENDING) != 0) {
					continue;
				}
				if ((p.flags & PARSED) == 0) {
					p.ParseHeaders(walker);
				}
				p.flags |= IN_PENDING;
				pending.Add(p);
			}
			int carry = c.flags & branchMask;
			bool mb = carry == branchMask;
			if (mb) {
				// If we are a merge base make sure our ancestors are
				// also flagged as being popped, so that they do not
				// generate to the caller.
				//
				carry |= MERGE_BASE | mergeBaseAncestor;
			}
			CarryOntoHistory(c, carry);
			if ((c.flags & MERGE_BASE) != 0) {
				// This commit is an ancestor of a merge base we already
				// popped back to the caller. If everyone in pending is
				// that way we are done traversing; if not we just need
				// to move to the next available commit and try again.
				//
				if (pending.EverbodyHasFlag(MERGE_BASE)) {
					return null;
				}
				continue;
			}
			c.flags |= POPPED;
			if (mb) {
				c.flags |= MERGE_BASE;
				return c;
			}
		}
	}

	public override RevCommit Next() {
		while (!ret.IsEmpty()) {
			RevCommit commit = ret.Remove();
			if ((commit.flags & mergeBaseAncestor) == 0) {
				return commit;
			}
		}
		return null;
	}

	private void CarryOntoHistory(RevCommit c, int carry) {
		stack = null;
		for (; ; ) {
			CarryOntoHistoryInnerLoop(c, carry);
			if (stack == null) {
				break;
			}
			c = stack.c;
			carry = stack.carry;
			stack = stack.prev;
		}
	}

	private void CarryOntoHistoryInnerLoop(RevCommit c, int carry) {
		for (; ; ) {
			RevCommit[] parents = c.Parents;
			if (parents == null || parents.Length == 0) {
				break;
			}
			int e = parents.Length - 1;
			for (int i = 0; i < e; i++) {
				RevCommit p = parents[i];
				if (CarryOntoOne(p, carry) == CONTINUE) {
					// Walking p will be required, buffer p on stack.
					stack = new MergeBaseGenerator.CarryStack(stack, p, carry);
				}
				// For other results from carryOntoOne:
				// HAVE_ALL: p has all bits, do nothing to skip that path.
				// CONTINUE_ON_STACK: callee pushed StackElement for p.
			}
			c = parents[e];
			if (CarryOntoOne(c, carry) != CONTINUE) {
				break;
			}
		}
	}

	private const int CONTINUE = 0;

	private const int HAVE_ALL = 1;

	private const int CONTINUE_ON_STACK = 2;

	private int CarryOntoOne(RevCommit p, int carry) {
		// If we already had all carried flags, our parents do too.
		// Return HAVE_ALL to stop caller from running down this leg
		// of the revision graph any further.
		//
		// Otherwise return CONTINUE to ask the caller to walk history.
		int rc = (p.flags & carry) == carry ? HAVE_ALL : CONTINUE;
		p.flags |= carry;
		if ((p.flags & recarryMask) == recarryTest) {
			// We were popped without being a merge base, but we just got
			// voted to be one. Inject ourselves back at the front of the
			// pending queue and tell all of our ancestors they are within
			// the merge base now.
			p.flags &= ~POPPED;
			pending.Add(p);
			stack = new MergeBaseGenerator.CarryStack(stack, p, branchMask | MERGE_BASE);
			return CONTINUE_ON_STACK;
		}
		return rc;
	}

	internal class CarryStack {
		internal readonly MergeBaseGenerator.CarryStack prev;

		internal readonly RevCommit c;

		internal readonly int carry;

		internal CarryStack(MergeBaseGenerator.CarryStack prev, RevCommit c, int carry) {
			this.prev = prev;
			this.c = c;
			this.carry = carry;
		}
	}
}
