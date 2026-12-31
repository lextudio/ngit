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

/// <summary>A more efficient List&lt;Long&gt; using a primitive long array.</summary>
public class LongList {
	private long[] entries;

	private int count;

	/// <summary>Create an empty list with a default capacity.</summary>
	public LongList() : this(10) {
	}

	/// <summary>Create an empty list with the specified capacity.</summary>
	/// <param name="capacity">number of entries the list can initially hold.</param>
	public LongList(int capacity) {
		entries = new long[capacity];
	}

	/// <summary>Get number of entries in this list</summary>
	/// <returns>number of entries in this list</returns>
	public virtual int Size() {
		return count;
	}

	/// <summary>Get the value at the specified index</summary>
	/// <param name="i">index to read, must be in the range [0, <see cref="LongList.Size"/>).</param>
	/// <returns>the number at the specified index</returns>
	/// <remarks>Throws <c>java.lang.ArrayIndexOutOfBoundsException</c> the index outside the valid range</remarks>
	public virtual long Get(int i) {
		if (count <= i) {
			throw new System.IndexOutOfRangeException(Throwables.TextOf(i));
		}
		return entries[i];
	}

	/// <summary>Determine if an entry appears in this collection.</summary>
	/// <param name="value">the value to search for.</param>
	/// <returns>true of <c>value</c> appears in this list.</returns>
	public virtual bool Contains(long value) {
		for (int i = 0; i < count; i++) {
			if (entries[i] == value) {
				return true;
			}
		}
		return false;
	}

	/// <summary>Clear this list</summary>
	public virtual void Clear() {
		count = 0;
	}

	/// <summary>Add an entry to the end of the list.</summary>
	/// <param name="n">the number to add.</param>
	public virtual void Add(long n) {
		if (count == entries.Length) {
			Grow();
		}
		entries[count++] = n;
	}

	/// <summary>Assign an entry in the list.</summary>
	/// <param name="index">index to set, must be in the range [0, <see cref="LongList.Size"/>).</param>
	/// <param name="n">value to store at the position.</param>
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

	/// <summary>Pad the list with entries.</summary>
	/// <param name="toIndex">
	/// index position to stop filling at. 0 inserts no filler. 1
	///            ensures the list has a size of 1, adding <c>val</c> if
	///            the list is currently empty.
	/// </param>
	/// <param name="val">value to insert into padded positions.</param>
	public virtual void FillTo(int toIndex, long val) {
		while (count < toIndex) {
			Add(val);
		}
	}

	/// <summary>Sort the list of longs according to their natural ordering.</summary>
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
