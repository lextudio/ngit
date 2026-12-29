/*
 * Copyright (C) 2009, Christian Halstrick <christian.halstrick@sap.com>
 * Copyright (C) 2009, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;

/*
 * A more efficient List&lt;Long&gt; using a primitive long array.
 */
public class LongList {
	private long[] entries;

	private int count;

	/*
	 * Create an empty list with a default capacity.
	 */
	public LongList() : this(10) {
	}

	/*
	 * Create an empty list with the specified capacity.
	 *
	 * @param capacity
	 *            number of entries the list can initially hold.
	 */
	public LongList(int capacity) {
		entries = new long[capacity];
	}

	/*
	 * Get number of entries in this list
	 *
	 * @return number of entries in this list
	 */
	public virtual int Size() {
		return count;
	}

	/*
	 * Get the value at the specified index
	 *
	 * @param i
	 *            index to read, must be in the range [0, {@link #size()}).
	 * @return the number at the specified index
	 * @throws java.lang.ArrayIndexOutOfBoundsException
	 *             the index outside the valid range
	 */
	public virtual long Get(int i) {
		if (count <= i) {
			throw new System.IndexOutOfRangeException(Throwables.TextOf(i));
		}
		return entries[i];
	}

	/*
	 * Determine if an entry appears in this collection.
	 *
	 * @param value
	 *            the value to search for.
	 * @return true of {@code value} appears in this list.
	 */
	public virtual bool Contains(long value) {
		for (int i = 0; i < count; i++) {
			if (entries[i] == value) {
				return true;
			}
		}
		return false;
	}

	/*
	 * Clear this list
	 */
	public virtual void Clear() {
		count = 0;
	}

	/*
	 * Add an entry to the end of the list.
	 *
	 * @param n
	 *            the number to add.
	 */
	public virtual void Add(long n) {
		if (count == entries.Length) {
			Grow();
		}
		entries[count++] = n;
	}

	/*
	 * Assign an entry in the list.
	 *
	 * @param index
	 *            index to set, must be in the range [0, {@link #size()}).
	 * @param n
	 *            value to store at the position.
	 */
	public virtual void Set(int index, long n) {
		if (count < index) {
			throw new System.IndexOutOfRangeException(Throwables.TextOf(index));
		}
		else if (count == index) {
			Add(n);
		}
		else {
			entries[index] = n;
		}
	}

	/*
	 * Pad the list with entries.
	 *
	 * @param toIndex
	 *            index position to stop filling at. 0 inserts no filler. 1
	 *            ensures the list has a size of 1, adding <code>val</code> if
	 *            the list is currently empty.
	 * @param val
	 *            value to insert into padded positions.
	 */
	public virtual void FillTo(int toIndex, long val) {
		while (count < toIndex) {
			Add(val);
		}
	}

	/*
	 * Sort the list of longs according to their natural ordering.
	 */
	public virtual void Sort() {
		Arrays.Sort(entries, 0, count);
	}

	private void Grow() {
		long[] n = new long[(entries.Length + 16) * 3 / 2];
		JavaSystem.Arraycopy(entries, 0, n, 0, count);
		entries = n;
	}

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		r.Append('[');
		for (int i = 0; i < count; i++) {
			if (i > 0) {
				r.Append(", ");
			}
			//$NON-NLS-1$
			r.Append(entries[i]);
		}
		r.Append(']');
		return r.ToString();
	}
}
