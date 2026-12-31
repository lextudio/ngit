/*
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2009, Jonas Fonseca <fonseca@diku.dk>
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

/// <summary>An ordered list of <see cref="RevObject"/> subclasses.</summary>
/// <typeparam name="E">type of subclass of RevObject the list is storing.</typeparam>
public class RevObjectList<E> : AbstractList<E> where E : RevObject {
	/// <summary>Items stored in this list.</summary>
	/// <remarks>
	/// If <c>Block.shift</c> = 0 this block holds the list elements; otherwise
	/// it holds pointers to other <see cref="RevObjectList.Block"/> instances which use a shift that
	/// is <c>BLOCK_SHIFT</c> smaller.
	/// </remarks>
	protected internal RevObjectList.Block contents = new RevObjectList.Block(0);

	/// <summary>Current number of elements in the list.</summary>
	protected internal int size = 0;

	/// <summary>Create an empty object list.</summary>
	public RevObjectList() {
		// Initialized above.
	}

	public override void Add(int index, E element) {
		if (index != size) {
			throw new System.NotSupportedException(MessageFormat.Format(JGitText.Get().unsupportedOperationNotAddAtEnd, Integer.ValueOf(index)));
		}
		Set(index, element);
		size++;
	}

	public override E Set(int index, E element) {
		RevObjectList.Block s = contents;
		while (index >> s.shift >= RevObjectList.BlockSize) {
			s = new RevObjectList.Block(s.shift + RevObjectList.BlockShift);
			s.contents[0] = contents;
			contents = s;
		}
		while (s.shift > 0) {
			int i = index >> s.shift;
			index -= i << s.shift;
			if (s.contents[i] == null) {
				s.contents[i] = new RevObjectList.Block(s.shift - RevObjectList.BlockShift);
			}
			s = (RevObjectList.Block)s.contents[i];
		}
		object old = s.contents[index];
		s.contents[index] = element;
		return (E)(object)old;
	}

	public override E Get(int index) {
		RevObjectList.Block s = contents;
		if (index >> s.shift >= 1024) {
			return default;
		}
		while (s != null && s.shift > 0) {
			int i = index >> s.shift;
			index -= i << s.shift;
			s = (RevObjectList.Block)s.contents[i];
		}
		return s != null ? (E)(object)s.contents[index] : default;
	}

	public override int Size() {
		return size;
	}

	public override void Clear() {
		contents = new RevObjectList.Block(0);
		size = 0;
	}
}

public static class RevObjectList {
	[Sharpen.JavaName("BLOCK_SHIFT")] internal const int BlockShift = 8;

	[Sharpen.JavaName("BLOCK_SIZE")] internal const int BlockSize = 1 << RevObjectList.BlockShift;

	/// <summary>One level of contents, either an intermediate level or a leaf level.</summary>
	public class Block {
		internal readonly object[] contents = new object[RevObjectList.BlockSize];

		internal readonly int shift;

		internal Block(int s) {
			shift = s;
		}
	}
}
