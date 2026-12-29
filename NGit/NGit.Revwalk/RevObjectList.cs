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

/*
 * An ordered list of {@link org.eclipse.jgit.revwalk.RevObject} subclasses.
 *
 * @param <E>
 *            type of subclass of RevObject the list is storing.
 */
public class RevObjectList<E> : AbstractList<E> where E : RevObject {
	/*
	 * Items stored in this list.
	 * <p>
	 * If {@link Block#shift} = 0 this block holds the list elements; otherwise
	 * it holds pointers to other {@link Block} instances which use a shift that
	 * is {@link #BLOCK_SHIFT} smaller.
	 */
	protected internal RevObjectList.Block contents = new RevObjectList.Block(0);

	/* Current number of elements in the list. */
	protected internal int size = 0;

	/*
	 * Create an empty object list.
	 */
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
		while (index >> s.shift >= RevObjectList.BLOCK_SIZE) {
			s = new RevObjectList.Block(s.shift + RevObjectList.BLOCK_SHIFT);
			s.contents[0] = contents;
			contents = s;
		}
		while (s.shift > 0) {
			int i = index >> s.shift;
			index -= i << s.shift;
			if (s.contents[i] == null) {
				s.contents[i] = new RevObjectList.Block(s.shift - RevObjectList.BLOCK_SHIFT);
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
	internal const int BLOCK_SHIFT = 8;

	internal const int BLOCK_SIZE = 1 << RevObjectList.BLOCK_SHIFT;

	/* One level of contents, either an intermediate level or a leaf level. */
	public class Block {
		internal readonly object[] contents = new object[RevObjectList.BLOCK_SIZE];

		internal readonly int shift;

		internal Block(int s) {
			shift = s;
		}
	}
}
