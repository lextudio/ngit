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

/// <summary>A queue of commits in LIFO order.</summary>
public class LIFORevQueue : BlockRevQueue {
	private BlockRevQueue.Block head;

	/// <summary>Create an empty LIFO queue.</summary>
	public LIFORevQueue() : base(false) {
	}

	internal LIFORevQueue(Generator s) : base(s) {
	}

	public override void Add(RevCommit c) {
		BlockRevQueue.Block b = head;
		if (b == null || !b.CanUnpop()) {
			b = free.NewBlock();
			b.ResetToEnd();
			b.next = head;
			head = b;
		}
		b.Unpop(c);
	}

	public override RevCommit Next() {
		BlockRevQueue.Block b = head;
		if (b == null) {
			return null;
		}
		RevCommit c = b.Pop();
		if (b.IsEmpty) {
			head = b.next;
			free.FreeBlock(b);
		}
		return c;
	}

	public override void Clear() {
		head = null;
		free.Clear();
	}

	internal override bool EverbodyHasFlag(int f) {
		for (BlockRevQueue.Block b = head; b != null; b = b.next) {
			for (int i = b.headIndex; i < b.tailIndex; i++) {
				if ((b.commits[i].flags & f) == 0) {
					return false;
				}
			}
		}
		return true;
	}

	internal override bool AnybodyHasFlag(int f) {
		for (BlockRevQueue.Block b = head; b != null; b = b.next) {
			for (int i = b.headIndex; i < b.tailIndex; i++) {
				if ((b.commits[i].flags & f) != 0) {
					return true;
				}
			}
		}
		return false;
	}

	public override string ToString() {
		StringBuilder s = new StringBuilder();
		for (BlockRevQueue.Block q = head; q != null; q = q.next) {
			for (int i = q.headIndex; i < q.tailIndex; i++) {
				AbstractRevQueue.Describe(s, q.commits[i]);
			}
		}
		return s.ToString();
	}
}
