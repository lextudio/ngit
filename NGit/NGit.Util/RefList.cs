/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using IRef = NGit.IRef;
using RefComparator = NGit.RefComparator;

/// <summary>Specialized variant of an ArrayList to support a <c>RefDatabase</c>.</summary>
/// <typeparam name="T">the type of reference being stored in the collection.</typeparam>
/// <remarks>
/// <para>
/// This list is a hybrid of a Map&lt;String,Ref&gt; and of a List&lt;Ref&gt;. It
/// tracks reference instances by name by keeping them sorted and performing
/// binary search to locate an entry. Lookup time is O(log N), but addition and
/// removal is O(N + log N) due to the list expansion or contraction costs.
/// </para><para>
/// This list type is copy-on-write. Mutation methods return a new copy of the
/// list, leaving <c>this</c> unmodified. As a result we cannot easily implement
/// the <c>java.util.List</c> interface contract.</para>
/// </remarks>
public class RefList<T> : Iterable<IRef> where T : IRef {
	internal readonly IRef[] list;

	internal readonly int cnt;

	internal RefList(IRef[] list, int cnt) {
		this.list = list;
		this.cnt = cnt;
	}

	/// <summary>Initialize this list to use the same backing array as another list.</summary>
	/// <param name="src">the source list.</param>
	protected internal RefList(RefList<T> src) {
		this.list = src.list;
		this.cnt = src.cnt;
	}

	internal sealed class Iterator_1 : global::Sharpen.Iterator<IRef> {
		internal Iterator_1(RefList<T> outer_) {
			this.outer_ = outer_;
		}

		internal int idx;

		public bool HasNext() {
			return idx < outer_.cnt;
		}

		public IRef Next() {
			if (idx < outer_.cnt) {
				return outer_.list[idx++];
			}
			throw new NoSuchElementException();
		}

		public void Remove() {
			throw new System.NotSupportedException();
		}

		internal readonly RefList<T> outer_;
	}

	public virtual global::Sharpen.Iterator<IRef> Iterator() {
		return new Iterator_1(this);
	}

	/// <summary>Cast <c>this</c> as an immutable, standard <c>java.util.List</c>.</summary>
	/// <returns><c>this</c> as an immutable, standard <c>java.util.List</c>.</returns>
	public List<IRef> AsList() {
		List<IRef> r = Arrays.AsList<IRef>(list).SubList(0, cnt);
		return Collections.UnmodifiableList<IRef>(r);
	}

	/// <summary>Get number of items in this list.</summary>
	/// <returns>number of items in this list.</returns>
	public int Size() {
		return cnt;
	}

	/// <summary>Get if this list is empty.</summary>
	/// <value>true if the size of this list is 0.</value>
	public bool IsEmpty => cnt == 0;

	/// <summary>Locate an entry by name.</summary>
	/// <param name="name">the name of the reference to find.</param>
	/// <returns>
	/// the index the reference is at. If the entry is not present
	///         returns a negative value. The insertion position for the given
	///         name can be computed from <c>-(index + 1)</c>.
	/// </returns>
	public int Find(string name) {
		int high = cnt;
		if (high == 0) {
			return -1;
		}
		int low = 0;
		do {
			int mid = (low + high) >>> 1;
			int cmp = RefComparator.CompareTo(list[mid], name);
			if (cmp < 0) {
				low = mid + 1;
			}
			else if (cmp == 0) {
				return mid;
			}
			else {
				high = mid;
			}
		} while (low < high);
		return -(low + 1);
	}

	/// <summary>Determine if a reference is present.</summary>
	/// <param name="name">name of the reference to find.</param>
	/// <returns>true if the reference is present; false if it is not.</returns>
	public bool Contains(string name) {
		return 0 <= Find(name);
	}

	/// <summary>Get a reference object by name.</summary>
	/// <param name="name">the name of the reference.</param>
	/// <returns>the reference object; null if it does not exist in this list.</returns>
	public T Get(string name) {
		int idx = Find(name);
		return 0 <= idx ? Get(idx) : default;
	}

	/// <summary>Get the reference at a particular index.</summary>
	/// <param name="idx">the index to obtain. Must be <c>0 &lt;= idx &lt; size()</c>.</param>
	/// <returns>the reference value, never null.</returns>
	public T Get(int idx) {
		return (T)(object)list[idx];
	}

	/// <summary>Obtain a builder initialized with the first <c>n</c> elements.</summary>
	/// <param name="n">the number of elements to copy.</param>
	/// <returns>a new builder with the first <c>n</c> elements already added.</returns>
	/// <remarks>
	/// Copies the first <c>n</c> elements from this list into a new builder,
	/// which can be used by the caller to add additional elements.
	/// </remarks>
	public RefList.Builder<T> Copy(int n) {
		RefList.Builder<T> r = new RefList.Builder<T>(JavaMath.Max(16, n));
		r.AddAll(list, 0, n);
		return r;
	}

	/// <summary>Obtain a new copy of the list after changing one element.</summary>
	/// <param name="idx">index of the element to change.</param>
	/// <param name="ref">the new value, must not be null.</param>
	/// <returns>copy of this list, after replacing <c>idx</c> with <c>ref</c> .</returns>
	/// <remarks>
	/// This list instance is not affected by the replacement. Because this
	/// method copies the entire list, it runs in O(N) time.
	/// </remarks>
	public RefList<T> Set(int idx, T @ref) {
		IRef[] newList = new IRef[cnt];
		JavaSystem.Arraycopy(list, 0, newList, 0, cnt);
		newList[idx] = @ref;
		return new RefList<T>(newList, cnt);
	}

	/// <summary>Add an item at a specific index.</summary>
	/// <param name="idx">
	/// position to add the item at. If negative the method assumes it
	///            was a direct return value from <see cref="RefList{T}.Find"/> and will
	///            adjust it to the correct position.
	/// </param>
	/// <param name="ref">the new reference to insert.</param>
	/// <returns>copy of this list, after making space for and adding <c>ref</c>.</returns>
	/// <remarks>
	/// This list instance is not affected by the addition. Because this method
	/// copies the entire list, it runs in O(N) time.
	/// </remarks>
	public RefList<T> Add(int idx, T @ref) {
		if (idx < 0) {
			idx = -(idx + 1);
		}
		IRef[] newList = new IRef[cnt + 1];
		if (0 < idx) {
			JavaSystem.Arraycopy(list, 0, newList, 0, idx);
		}
		newList[idx] = @ref;
		if (idx < cnt) {
			JavaSystem.Arraycopy(list, idx, newList, idx + 1, cnt - idx);
		}
		return new RefList<T>(newList, cnt + 1);
	}

	/// <summary>Remove an item at a specific index.</summary>
	/// <param name="idx">position to remove the item from.</param>
	/// <returns>copy of this list, after making removing the item at <c>idx</c>.</returns>
	/// <remarks>
	/// This list instance is not affected by the addition. Because this method
	/// copies the entire list, it runs in O(N) time.
	/// </remarks>
	public RefList<T> Remove(int idx) {
		if (cnt == 1) {
			return RefList.EmptyList<T>();
		}
		IRef[] newList = new IRef[cnt - 1];
		if (0 < idx) {
			JavaSystem.Arraycopy(list, 0, newList, 0, idx);
		}
		if (idx + 1 < cnt) {
			JavaSystem.Arraycopy(list, idx + 1, newList, idx, cnt - (idx + 1));
		}
		return new RefList<T>(newList, cnt - 1);
	}

	/// <summary>Store a reference, adding or replacing as necessary.</summary>
	/// <param name="ref">the reference to store.</param>
	/// <returns>copy of this list, after performing the addition or replacement.</returns>
	/// <remarks>
	/// This list instance is not affected by the store. The correct position is
	/// determined, and the item is added if missing, or replaced if existing.
	/// Because this method copies the entire list, it runs in O(N + log N) time.
	/// </remarks>
	public RefList<T> Put(T @ref) {
		int idx = Find(@ref.Name);
		if (0 <= idx) {
			return Set(idx, @ref);
		}
		return Add(idx, @ref);
	}

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		r.Append('[');
		if (cnt > 0) {
			r.Append(list[0]);
			for (int i = 1; i < cnt; i++) {
				r.Append(", ");
				//$NON-NLS-1$
				r.Append(list[i]);
			}
		}
		r.Append(']');
		return r.ToString();
	}
}

public static class RefList {
	/// <summary>Create an empty unmodifiable reference list.</summary>
	/// <typeparam name="T">type of reference being stored.</typeparam>
	/// <returns>an empty unmodifiable reference list.</returns>
	public static RefList<T> EmptyList<T>() where T : IRef {
		return new RefList<T>(new IRef[0], 0);
	}

	/// <summary>The same references as another list.</summary>
	/// <param name="other">the list</param>
	/// <returns>a list of the type</returns>
	public static RefList<IRef> Of<T0_>(RefList<T0_> other) where T0_ : class, IRef {
		return new RefList<IRef>(other.list, other.cnt);
	}

	/// <summary>Create a <c>Collector</c> for <see cref="IRef"/>.</summary>
	/// <typeparam name="T">type of reference being stored.</typeparam>
	/// <param name="mergeFunction">if specified the result will be sorted and deduped.</param>
	/// <returns><c>Collector</c> for <see cref="IRef"/></returns>
	public static Collector<T, object, RefList<T>> ToRefList<T>(BinaryOperator<T> mergeFunction) where T : IRef {
		return Collector.Of<T, RefList.Builder<T>, RefList<T>>(new SupplierLambda<RefList.Builder<T>>(() => new RefList.Builder<T>()), new BiConsumerLambda<RefList.Builder<T>, T>((arg0, arg1) => arg0.Add(arg1)), new BinaryOperatorLambda<RefList.Builder<T>>((b1, b2) => {
			RefList.Builder<T> b = new RefList.Builder<T>();
			b.AddAll(b1);
			b.AddAll(b2);
			return b;
		}), new FunctionLambda<RefList.Builder<T>, RefList<T>>((b) => {
			if (mergeFunction != null) {
				b.Sort();
				b.Dedupe(mergeFunction);
			}
			return b.ToRefList();
		}));
	}

	/// <summary>Builder to facilitate fast construction of an immutable RefList.</summary>
	/// <typeparam name="T">type of reference being stored.</typeparam>
	public class Builder<T> where T : IRef {
		internal IRef[] list;

		internal int size;

		/// <summary>Create an empty list ready for items to be added.</summary>
		public Builder() : this(16) {
		}

		/// <summary>Create an empty list with at least the specified capacity.</summary>
		/// <param name="capacity">
		/// the new capacity; if zero or negative, behavior is the same as
		///            <see cref="RefList.Builder{T}"/>.
		/// </param>
		public Builder(int capacity) {
			list = new IRef[JavaMath.Max(capacity, 16)];
		}

		/// <summary>Get size</summary>
		/// <returns>number of items in this builder's internal collection.</returns>
		public virtual int Size() {
			return size;
		}

		/// <summary>Get the reference at a particular index.</summary>
		/// <param name="idx">the index to obtain. Must be <c>0 &lt;= idx &lt; size()</c>.</param>
		/// <returns>the reference value, never null.</returns>
		public virtual T Get(int idx) {
			return (T)(object)list[idx];
		}

		/// <summary>Remove an item at a specific index.</summary>
		/// <param name="idx">position to remove the item from.</param>
		public virtual void Remove(int idx) {
			JavaSystem.Arraycopy(list, idx + 1, list, idx, size - (idx + 1));
			size--;
		}

		/// <summary>Add the reference to the end of the array.</summary>
		/// <param name="ref">reference to add</param>
		/// <remarks>
		/// References must be added in sort order, or the array must be sorted
		/// after additions are complete using <see cref="RefList.Builder{T}.Sort"/>.
		/// </remarks>
		public virtual void Add(T @ref) {
			if (list.Length == size) {
				IRef[] n = new IRef[size * 2];
				JavaSystem.Arraycopy(list, 0, n, 0, size);
				list = n;
			}
			list[size++] = @ref;
		}

		/// <summary>Add all items from another builder.</summary>
		/// <param name="other">another builder</param>
		public virtual void AddAll(RefList.Builder<T> other) {
			AddAll(other.list, 0, other.size);
		}

		/// <summary>Add all items from a source array.</summary>
		/// <param name="src">the source array.</param>
		/// <param name="off">position within <c>src</c> to start copying from.</param>
		/// <param name="cnt">number of items to copy from <c>src</c>.</param>
		/// <remarks>
		/// References must be added in sort order, or the array must be sorted
		/// after additions are complete using <see cref="RefList.Builder{T}.Sort"/>.
		/// </remarks>
		public virtual void AddAll(IRef[] src, int off, int cnt) {
			if (list.Length < size + cnt) {
				IRef[] n = new IRef[JavaMath.Max(size * 2, size + cnt)];
				JavaSystem.Arraycopy(list, 0, n, 0, size);
				list = n;
			}
			JavaSystem.Arraycopy(src, off, list, size, cnt);
			size += cnt;
		}

		/// <summary>Replace a single existing element.</summary>
		/// <param name="idx">index, must have already been added previously.</param>
		/// <param name="ref">the new reference.</param>
		public virtual void Set(int idx, T @ref) {
			list[idx] = @ref;
		}

		/// <summary>Sort the list's backing array in-place.</summary>
		public virtual void Sort() {
			Arrays.Sort<IRef>(list, 0, size, RefComparator.Instance);
		}

		/// <summary>Dedupe the refs in place. Must be called after <see cref="RefList.Builder{T}.Sort"/>.</summary>
		/// <param name="mergeFunction">function used for de-duplication</param>
		internal virtual void Dedupe(BinaryOperator<T> mergeFunction) {
			if (size == 0) {
				return;
			}
			int lastElement = 0;
			for (int i = 1; i < size; i++) {
				if (RefComparator.Instance.Compare(list[lastElement], list[i]) == 0) {
					list[lastElement] = mergeFunction.Apply((T)(object)list[lastElement], (T)(object)list[i]);
				}
				else {
					list[lastElement + 1] = list[i];
					lastElement++;
				}
			}
			size = lastElement + 1;
			Arrays.Fill(list, size, list.Length, default);
		}

		/// <summary>Get unmodifiable list based on this list</summary>
		/// <returns>an unmodifiable list using this collection's backing array.</returns>
		public virtual RefList<T> ToRefList() {
			return new RefList<T>(list, size);
		}

		public override string ToString() {
			return ToRefList().ToString();
		}
	}
}
