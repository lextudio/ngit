/*
 * Copyright (C) 2008, Google Inc.
 * Copyright (C) 2009, Johannes Schindelin <johannes.schindelin@gmx.de> and others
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
 * A more efficient List&lt;Integer&gt; using a primitive integer array.
 */
public class IntList {
	private int[] entries;

	private int count;

	/*
	 * Create an empty list with a default capacity.
	 */
	public IntList() : this(10) {
	}

	/*
	 * Create an empty list with the specified capacity.
	 *
	 * @param capacity
	 *            number of entries the list can initially hold.
	 */
	public IntList(int capacity) {
		entries = new int[capacity];
	}

	/*
	 * Create a list initialized with the values of the given range.
	 *
	 * @param start
	 *            the beginning of the range, inclusive
	 * @param end
	 *            the end of the range, exclusive
	 * @return the list initialized with the given range
	 * @since 6.6
	 */
	public static IntList FilledWithRange(int start, int end) {
		IntList list = new IntList(end - start);
		for (int val = start; val < end; val++) {
			list.Add(val);
		}
		return list;
	}

	/*
	 * Get number of entries in this list.
	 *
	 * @return number of entries in this list.
	 */
	public virtual int Size() {
		return count;
	}

	/*
	 * Check if an entry appears in this collection.
	 *
	 * @param value
	 *            the value to search for.
	 * @return true of {@code value} appears in this list.
	 * @since 4.9
	 */
	public virtual bool Contains(int value) {
		for (int i = 0; i < count; i++) {
			if (entries[i] == value) {
				return true;
			}
		}
		return false;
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
	public virtual int Get(int i) {
		if (count <= i) {
			throw new System.IndexOutOfRangeException(Throwables.TextOf(i));
		}
		return entries[i];
	}

	/*
	 * Empty this list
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
	public virtual void Add(int n) {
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
	public virtual void Set(int index, int n) {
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
	public virtual void FillTo(int toIndex, int val) {
		while (count < toIndex) {
			Add(val);
		}
	}

	/*
	 * Sort the entries of the list in-place, according to the comparator.
	 *
	 * @param comparator
	 *            provides the comparison values for sorting the entries
	 * @since 6.6
	 */
	public virtual void Sort(IntList.IntComparator comparator) {
		QuickSort(0, count - 1, comparator);
	}

	/*
	 * Quick sort has average time complexity of O(n log n) and O(log n) space
	 * complexity (for recursion on the stack).
	 * <p>
	 * Implementation based on https://www.baeldung.com/java-quicksort.
	 *
	 * @param begin
	 *            the index to begin partitioning at, inclusive
	 * @param end
	 *            the index to end partitioning at, inclusive
	 * @param comparator
	 *            provides the comparison values for sorting the entries
	 */
	private void QuickSort(int begin, int end, IntList.IntComparator comparator) {
		if (begin < end) {
			int partitionIndex = Partition(begin, end, comparator);
			QuickSort(begin, partitionIndex - 1, comparator);
			QuickSort(partitionIndex + 1, end, comparator);
		}
	}

	private int Partition(int begin, int end, IntList.IntComparator comparator) {
		int pivot = entries[end];
		int writeSmallerIdx = (begin - 1);
		for (int findSmallerIdx = begin; findSmallerIdx < end; findSmallerIdx++) {
			if (comparator.Compare(entries[findSmallerIdx], pivot) <= 0) {
				writeSmallerIdx++;
				int biggerVal = entries[writeSmallerIdx];
				entries[writeSmallerIdx] = entries[findSmallerIdx];
				entries[findSmallerIdx] = biggerVal;
			}
		}
		int pivotIdx = writeSmallerIdx + 1;
		entries[end] = entries[pivotIdx];
		entries[pivotIdx] = pivot;
		return pivotIdx;
	}

	private void Grow() {
		int[] n = new int[(entries.Length + 16) * 3 / 2];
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

	/*
	 * A comparator of primitive ints.
	 *
	 * @since 6.6
	 */
	public interface IntComparator {
		/*
		 * Compares the two int arguments for order.
		 *
		 * @param first
		 *            the first int to compare
		 * @param second
		 *            the second int to compare
		 * @return a negative number if first &lt; second, 0 if first == second, or
		 *         a positive number if first &gt; second
		 */
		int Compare(int first, int second);
	}

	public sealed class IntComparatorLambda(System.Func<int, int, int> body) : IntComparator {
		public int Compare(int a0, int a1) {
			return body(a0, a1);
		}
	}
}
