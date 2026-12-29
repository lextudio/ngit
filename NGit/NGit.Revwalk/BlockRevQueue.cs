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

public abstract class BlockRevQueue : AbstractRevQueue {
	protected internal BlockRevQueue.BlockFreeList free;

	/*
	 * Create an empty revision queue.
	 *
	 * @param firstParent
	 *            whether only first-parent links should be followed when
	 *            walking
	 */
	protected internal BlockRevQueue(bool firstParent) : base(firstParent) {
		free = new BlockRevQueue.BlockFreeList();
	}

	internal BlockRevQueue(Generator s) : base(s.firstParent) {
		free = new BlockRevQueue.BlockFreeList();
		outputType = s.OutputType();
		s.ShareFreeList(this);
		for (; ; ) {
			RevCommit c = s.Next();
			if (c == null) {
				break;
			}
			Add(c);
		}
	}

	/*
	 * Reconfigure this queue to share the same free list as another.
	 * <p>
	 * Multiple revision queues can be connected to the same free list, making
	 * it less expensive for applications to shuttle commits between them. This
	 * method arranges for the receiver to take from / return to the same free
	 * list as the supplied queue.
	 * <p>
	 * Free lists are not thread-safe. Applications must ensure that all queues
	 * sharing the same free list are doing so from only a single thread.
	 *
	 * @param q
	 *            another FIFO queue that wants to share our queue's free list.
	 *
	 * @see Generator#shareFreeList
	 */
	public override void ShareFreeList(BlockRevQueue q) {
		free = q.free;
	}

	protected internal sealed class BlockFreeList {
		internal BlockRevQueue.Block next;

		internal BlockRevQueue.Block NewBlock() {
			BlockRevQueue.Block b = next;
			if (b == null) {
				return new BlockRevQueue.Block();
			}
			next = b.next;
			b.Clear();
			return b;
		}

		internal void FreeBlock(BlockRevQueue.Block b) {
			b.next = next;
			next = b;
		}

		internal void Clear() {
			next = null;
		}
	}

	internal sealed class Block {
		internal const int BLOCK_SIZE = 256;

		/* Next block in our chain of blocks; null if we are the last. */
		internal BlockRevQueue.Block next;

		/* Our table of queued commits. */
		internal readonly RevCommit[] commits = new RevCommit[BLOCK_SIZE];

		/* Next valid entry in {@link #commits}. */
		internal int headIndex;

		/* Next free entry in {@link #commits} for addition at. */
		internal int tailIndex;

		internal bool IsFull() {
			return tailIndex == BLOCK_SIZE;
		}

		internal bool IsEmpty() {
			return headIndex == tailIndex;
		}

		internal bool CanUnpop() {
			return headIndex > 0;
		}

		internal void Add(RevCommit c) {
			commits[tailIndex++] = c;
		}

		internal void Unpop(RevCommit c) {
			commits[--headIndex] = c;
		}

		internal RevCommit Pop() {
			return commits[headIndex++];
		}

		internal RevCommit Peek() {
			return commits[headIndex];
		}

		internal void Clear() {
			next = null;
			headIndex = 0;
			tailIndex = 0;
		}

		internal void ResetToMiddle() {
			headIndex = tailIndex = BLOCK_SIZE / 2;
		}

		internal void ResetToEnd() {
			headIndex = tailIndex = BLOCK_SIZE;
		}
	}
}
