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

internal class BlockObjQueue {
	private BlockObjQueue.BlockFreeList free;

	private BlockObjQueue.Block head;

	private BlockObjQueue.Block tail;

	/// <summary>Create an empty queue.</summary>
	internal BlockObjQueue() {
		free = new BlockObjQueue.BlockFreeList();
	}

	internal virtual void Add(RevObject c) {
		BlockObjQueue.Block b = tail;
		if (b == null) {
			b = free.NewBlock();
			b.Add(c);
			head = b;
			tail = b;
			return;
		}
		else if (b.IsFull) {
			b = free.NewBlock();
			tail.next = b;
			tail = b;
		}
		b.Add(c);
	}

	internal virtual RevObject Next() {
		BlockObjQueue.Block b = head;
		if (b == null) {
			return null;
		}
		RevObject c = b.Pop();
		if (b.IsEmpty) {
			head = b.next;
			if (head == null) {
				tail = null;
			}
			free.FreeBlock(b);
		}
		return c;
	}

	internal sealed class BlockFreeList {
		internal BlockObjQueue.Block next;

		internal BlockObjQueue.Block NewBlock() {
			BlockObjQueue.Block b = next;
			if (b == null) {
				return new BlockObjQueue.Block();
			}
			next = b.next;
			b.Clear();
			return b;
		}

		internal void FreeBlock(BlockObjQueue.Block b) {
			b.next = next;
			next = b;
		}
	}

	internal sealed class Block {
		[Sharpen.JavaName("BLOCK_SIZE")] internal const int BlockSize = 256;

		/// <summary>Next block in our chain of blocks; null if we are the last.</summary>
		internal BlockObjQueue.Block next;

		/// <summary>Our table of queued objects.</summary>
		internal readonly RevObject[] objects = new RevObject[BlockSize];

		/// <summary>Next valid entry in <c>objects</c>.</summary>
		internal int headIndex;

		/// <summary>Next free entry in <c>objects</c> for addition at.</summary>
		internal int tailIndex;

		internal bool IsFull => tailIndex == BlockSize;

		internal bool IsEmpty => headIndex == tailIndex;

		internal void Add(RevObject c) {
			objects[tailIndex++] = c;
		}

		internal RevObject Pop() {
			return objects[headIndex++];
		}

		internal void Clear() {
			next = null;
			headIndex = 0;
			tailIndex = 0;
		}
	}
}
