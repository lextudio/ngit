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

	/// <summary>Create an empty revision queue.</summary>
	/// <param name="firstParent">
	/// whether only first-parent links should be followed when
	///            walking
	/// </param>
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

	/// <summary>Reconfigure this queue to share the same free list as another.</summary>
	/// <param name="q">another FIFO queue that wants to share our queue's free list.</param>
	/// <remarks>
	/// <para>
	/// Multiple revision queues can be connected to the same free list, making
	/// it less expensive for applications to shuttle commits between them. This
	/// method arranges for the receiver to take from / return to the same free
	/// list as the supplied queue.
	/// </para><para>
	/// Free lists are not thread-safe. Applications must ensure that all queues
	/// sharing the same free list are doing so from only a single thread.</para>
	/// </remarks>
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
		[Sharpen.JavaName("BLOCK_SIZE")] internal const int BlockSize = 256;

		/// <summary>Next block in our chain of blocks; null if we are the last.</summary>
		internal BlockRevQueue.Block next;

		/// <summary>Our table of queued commits.</summary>
		internal readonly RevCommit[] commits = new RevCommit[BlockSize];

		/// <summary>Next valid entry in <c>commits</c>.</summary>
		internal int headIndex;

		/// <summary>Next free entry in <c>commits</c> for addition at.</summary>
		internal int tailIndex;

		internal bool IsFull => tailIndex == BlockSize;

		internal bool IsEmpty => headIndex == tailIndex;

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
			headIndex = tailIndex = BlockSize / 2;
		}

		internal void ResetToEnd() {
			headIndex = tailIndex = BlockSize;
		}
	}
}
