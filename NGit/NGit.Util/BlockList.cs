/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;

/// <summary>Random access list that allocates entries in blocks.</summary>
/// <typeparam name="T">type of list element.</typeparam>
/// <remarks>
/// <para>
/// Unlike <c>java.util.ArrayList</c>, this type does not need to reallocate the
/// internal array in order to expand the capacity of the list. Access to any
/// element is constant time, but requires two array lookups instead of one.
/// </para><para>
/// To handle common usages, <c>add(Object)</c> and <c>iterator()</c> use
/// internal code paths to amortize out the second array lookup, making addition
/// and simple iteration closer to one array operation per element processed.
/// </para><para>
/// Similar to <c>ArrayList</c>, adding or removing from any position except the
/// end of the list requires O(N) time to copy all elements between the
/// modification point and the end of the list. Applications are strongly
/// encouraged to not use this access pattern with this list implementation.</para>
/// </remarks>
public class BlockList<T> : AbstractList<T> {
	internal T[][] directory;

	internal int size;

	internal int tailDirIdx;

	internal int tailBlkIdx;

	internal T[] tailBlock;

	/// <summary>Initialize an empty list.</summary>
	public BlockList() {
		directory = BlockList.NewDirectory<T>(256);
		directory[0] = BlockList.NewBlock<T>();
		tailBlock = directory[0];
	}

	/// <summary>Initialize an empty list with an expected capacity.</summary>
	/// <param name="capacity">number of elements expected to be in the list.</param>
	public BlockList(int capacity) {
		int dirSize = BlockList.ToDirectoryIndex(capacity);
		if ((capacity & BlockList.BlockMask) != 0 || dirSize == 0) {
			dirSize++;
		}
		directory = BlockList.NewDirectory<T>(dirSize);
		directory[0] = BlockList.NewBlock<T>();
		tailBlock = directory[0];
	}

	public override int Size() {
		return size;
	}

	public override void Clear() {
		foreach (T[] block in directory) {
			if (block != null) {
				Arrays.Fill(block, default);
			}
		}
		size = 0;
		tailDirIdx = 0;
		tailBlkIdx = 0;
		tailBlock = directory[0];
	}

	public override T Get(int index) {
		if (index < 0 || size <= index) {
			throw new System.IndexOutOfRangeException(Strings.ValueOf(index));
		}
		return directory[BlockList.ToDirectoryIndex(index)][BlockList.ToBlockIndex(index)];
	}

	public override T Set(int index, T element) {
		if (index < 0 || size <= index) {
			throw new System.IndexOutOfRangeException(Strings.ValueOf(index));
		}
		T[] blockRef = directory[BlockList.ToDirectoryIndex(index)];
		int blockIdx = BlockList.ToBlockIndex(index);
		T old = blockRef[blockIdx];
		blockRef[blockIdx] = element;
		return old;
	}

	/// <summary>Quickly append all elements of another BlockList.</summary>
	/// <param name="src">the list to copy elements from.</param>
	public virtual void AddAll(BlockList<T> src) {
		if (src.size == 0) {
			return;
		}
		int srcDirIdx = 0;
		for (; srcDirIdx < src.tailDirIdx; srcDirIdx++) {
			AddAll(src.directory[srcDirIdx], 0, BlockList.BlockSize);
		}
		if (src.tailBlkIdx != 0) {
			AddAll(src.tailBlock, 0, src.tailBlkIdx);
		}
	}

	/// <summary>Quickly append all elements from an array.</summary>
	/// <param name="src">the source array.</param>
	/// <param name="srcIdx">first index to copy.</param>
	/// <param name="srcCnt">number of elements to copy.</param>
	public virtual void AddAll(T[] src, int srcIdx, int srcCnt) {
		while (0 < srcCnt) {
			int i = tailBlkIdx;
			int n = JavaMath.Min(srcCnt, BlockList.BlockSize - i);
			if (n == 0) {
				// Our tail is full, expand by one.
				Add(src[srcIdx++]);
				srcCnt--;
				continue;
			}
			JavaSystem.Arraycopy(src, srcIdx, tailBlock, i, n);
			tailBlkIdx += n;
			size += n;
			srcIdx += n;
			srcCnt -= n;
		}
	}

	public override bool Add(T element) {
		int i = tailBlkIdx;
		if (i < BlockList.BlockSize) {
			// Fast-path: Append to current tail block.
			tailBlock[i] = element;
			tailBlkIdx = i + 1;
			size++;
			return true;
		}
		// Slow path: Move to the next block, expanding if necessary.
		if (++tailDirIdx == directory.Length) {
			T[][] newDir = BlockList.NewDirectory<T>(directory.Length << 1);
			JavaSystem.Arraycopy(directory, 0, newDir, 0, directory.Length);
			directory = newDir;
		}
		T[] blockRef = directory[tailDirIdx];
		if (blockRef == null) {
			blockRef = BlockList.NewBlock<T>();
			directory[tailDirIdx] = blockRef;
		}
		blockRef[0] = element;
		tailBlock = blockRef;
		tailBlkIdx = 1;
		size++;
		return true;
	}

	public override void Add(int index, T element) {
		if (index == size) {
			// Fast-path: append onto the end of the list.
			Add(element);
		}
		else if (index < 0 || size < index) {
			throw new System.IndexOutOfRangeException(Strings.ValueOf(index));
		}
		else {
			// Slow-path: the list needs to expand and insert.
			// Do this the naive way, callers shouldn't abuse
			// this class by entering this code path.
			//
			Add(default);
			// expand the list by one
			for (int oldIdx = size - 2; index <= oldIdx; oldIdx--) {
				Set(oldIdx + 1, Get(oldIdx));
			}
			Set(index, element);
		}
	}

	public override T Remove(int index) {
		if (index == size - 1) {
			// Fast-path: remove the last element.
			T[] blockRef = directory[BlockList.ToDirectoryIndex(index)];
			int blockIdx = BlockList.ToBlockIndex(index);
			T old = blockRef[blockIdx];
			blockRef[blockIdx] = default;
			size--;
			if (0 < tailBlkIdx) {
				tailBlkIdx--;
			}
			else {
				ResetTailBlock();
			}
			return old;
		}
		else if (index < 0 || size <= index) {
			throw new System.IndexOutOfRangeException(Strings.ValueOf(index));
		}
		else {
			// Slow-path: the list needs to contract and remove.
			// Do this the naive way, callers shouldn't abuse
			// this class by entering this code path.
			//
			T old = Get(index);
			for (; index < size - 1; index++) {
				Set(index, Get(index + 1));
			}
			Set(size - 1, default);
			size--;
			ResetTailBlock();
			return old;
		}
	}

	internal void ResetTailBlock() {
		tailDirIdx = BlockList.ToDirectoryIndex(size);
		tailBlkIdx = BlockList.ToBlockIndex(size);
		tailBlock = directory[tailDirIdx];
	}

	public override global::Sharpen.Iterator<T> Iterator() {
		return new BlockList<T>.MyIterator(this);
	}

	internal class MyIterator : global::Sharpen.Iterator<T> {
		internal int index;

		internal int dirIdx;

		internal int blkIdx;

		internal T[] block;

		public virtual bool HasNext() {
			return index < outer_.size;
		}

		public virtual T Next() {
			if (outer_.size <= index) {
				throw new NoSuchElementException();
			}
			T res = block[blkIdx];
			if (++blkIdx == BlockList.BlockSize) {
				if (++dirIdx < outer_.directory.Length) {
					block = outer_.directory[dirIdx];
				}
				else {
					block = null;
				}
				blkIdx = 0;
			}
			index++;
			return res;
		}

		public virtual void Remove() {
			if (index == 0) {
				throw new System.InvalidOperationException();
			}
			this.outer_.Remove(--index);
			dirIdx = BlockList.ToDirectoryIndex(index);
			blkIdx = BlockList.ToBlockIndex(index);
			block = outer_.directory[dirIdx];
		}

		public MyIterator(BlockList<T> outer_) {
			this.outer_ = outer_;
			Init_();
		}

		private void Init_() {
			block = outer_.directory[0];
		}

		internal readonly BlockList<T> outer_;
	}
}

public static class BlockList {
	[Sharpen.JavaName("BLOCK_BITS")] internal const int BlockBits = 10;

	[Sharpen.JavaName("BLOCK_SIZE")] internal const int BlockSize = 1 << BlockList.BlockBits;

	[Sharpen.JavaName("BLOCK_MASK")] internal const int BlockMask = BlockList.BlockSize - 1;

	internal static int ToDirectoryIndex(int index) {
		return index >>> BlockList.BlockBits;
	}

	internal static int ToBlockIndex(int index) {
		return index & BlockList.BlockMask;
	}

	internal static T[][] NewDirectory<T>(int size) {
		return new T[size][];
	}

	internal static T[] NewBlock<T>() {
		return new T[BlockList.BlockSize];
	}
}
