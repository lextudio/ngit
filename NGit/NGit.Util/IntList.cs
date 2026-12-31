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

/// <summary>A more efficient List&lt;Integer&gt; using a primitive integer array.</summary>
public class IntList {
	private int[] entries;

	private int count;

	/// <summary>Create an empty list with a default capacity.</summary>
	public IntList() : this(10) {
	}

	/// <summary>Create an empty list with the specified capacity.</summary>
	/// <param name="capacity">number of entries the list can initially hold.</param>
	public IntList(int capacity) {
		entries = new int[capacity];
	}

	/// <summary>Create a list initialized with the values of the given range.</summary>
	/// <param name="start">the beginning of the range, inclusive</param>
	/// <param name="end">the end of the range, exclusive</param>
	/// <returns>the list initialized with the given range</returns>
	public static IntList FilledWithRange(int start, int end) {
		IntList list = new IntList(end - start);
		for (int val = start; val < end; val++) {
			list.Add(val);
		}
		return list;
	}

	/// <summary>Get number of entries in this list.</summary>
	/// <returns>number of entries in this list.</returns>
	public virtual int Size() {
		return count;
	}

	/// <summary>Check if an entry appears in this collection.</summary>
	/// <param name="value">the value to search for.</param>
	/// <returns>true of <c>value</c> appears in this list.</returns>
	public virtual bool Contains(int value) {
		for (int i = 0; i < count; i++) {
			if (entries[i] == value) {
				return true;
			}
		}
		return false;
	}

	/// <summary>Get the value at the specified index</summary>
	/// <param name="i">index to read, must be in the range [0, <see cref="IntList.Size"/>).</param>
	/// <returns>the number at the specified index</returns>
	/// <remarks>Throws <c>java.lang.ArrayIndexOutOfBoundsException</c> the index outside the valid range</remarks>
	public virtual int Get(int i) {
		if (count <= i) {
			throw new System.IndexOutOfRangeException(Throwables.TextOf(i));
		}
		return entries[i];
	}

	/// <summary>Empty this list</summary>
	public virtual void Clear() {
		count = 0;
	}

	/// <summary>Add an entry to the end of the list.</summary>
	/// <param name="n">the number to add.</param>
	public virtual void Add(int n) {
		if (count == entries.Length) {
			Grow();
		}
		entries[count++] = n;
	}

	/// <summary>Assign an entry in the list.</summary>
	/// <param name="index">index to set, must be in the range [0, <see cref="IntList.Size"/>).</param>
	/// <param name="n">value to store at the position.</param>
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

	/// <summary>Pad the list with entries.</summary>
	/// <param name="toIndex">
	/// index position to stop filling at. 0 inserts no filler. 1
	///            ensures the list has a size of 1, adding <c>val</c> if
	///            the list is currently empty.
	/// </param>
	/// <param name="val">value to insert into padded positions.</param>
	public virtual void FillTo(int toIndex, int val) {
		while (count < toIndex) {
			Add(val);
		}
	}

	/// <summary>Sort the entries of the list in-place, according to the comparator.</summary>
	/// <param name="comparator">provides the comparison values for sorting the entries</param>
	public virtual void Sort(IntList.IIntComparator comparator) {
		QuickSort(0, count - 1, comparator);
	}

	/// <summary>
	/// Quick sort has average time complexity of O(n log n) and O(log n) space
	/// complexity (for recursion on the stack).
	/// </summary>
	/// <param name="begin">the index to begin partitioning at, inclusive</param>
	/// <param name="end">the index to end partitioning at, inclusive</param>
	/// <param name="comparator">provides the comparison values for sorting the entries</param>
	/// <remarks>Implementation based on https://www.baeldung.com/java-quicksort.</remarks>
	private void QuickSort(int begin, int end, IntList.IIntComparator comparator) {
		if (begin < end) {
			int partitionIndex = Partition(begin, end, comparator);
			QuickSort(begin, partitionIndex - 1, comparator);
			QuickSort(partitionIndex + 1, end, comparator);
		}
	}

	private int Partition(int begin, int end, IntList.IIntComparator comparator) {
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

	/// <summary>A comparator of primitive ints.</summary>
	[Sharpen.JavaName("IntComparator")]
	public interface IIntComparator {
		/// <summary>Compares the two int arguments for order.</summary>
		/// <param name="first">the first int to compare</param>
		/// <param name="second">the second int to compare</param>
		/// <returns>
		/// a negative number if first &lt; second, 0 if first == second, or
		///         a positive number if first &gt; second
		/// </returns>
		int Compare(int first, int second);
	}

	public sealed class IntComparatorLambda(System.Func<int, int, int> body) : IIntComparator {
		public int Compare(int a0, int a1) {
			return body(a0, a1);
		}
	}
}
