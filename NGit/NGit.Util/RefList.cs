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
using Ref = NGit.Ref;
using RefComparator = NGit.RefComparator;

/*
 * Specialized variant of an ArrayList to support a {@code RefDatabase}.
 * <p>
 * This list is a hybrid of a Map&lt;String,Ref&gt; and of a List&lt;Ref&gt;. It
 * tracks reference instances by name by keeping them sorted and performing
 * binary search to locate an entry. Lookup time is O(log N), but addition and
 * removal is O(N + log N) due to the list expansion or contraction costs.
 * <p>
 * This list type is copy-on-write. Mutation methods return a new copy of the
 * list, leaving {@code this} unmodified. As a result we cannot easily implement
 * the {@link java.util.List} interface contract.
 *
 * @param <T>
 *            the type of reference being stored in the collection.
 */
public class RefList<T> : Iterable<Ref> where T : Ref {
	internal readonly Ref[] list;

	internal readonly int cnt;

	internal RefList(Ref[] list, int cnt) {
		this.list = list;
		this.cnt = cnt;
	}

	/*
	 * Initialize this list to use the same backing array as another list.
	 *
	 * @param src
	 *            the source list.
	 */
	protected internal RefList(RefList<T> src) {
		this.list = src.list;
		this.cnt = src.cnt;
	}

	internal sealed class Iterator_1 : global::Sharpen.Iterator<Ref> {
		internal Iterator_1(RefList<T> outer_) {
			this.outer_ = outer_;
		}

		internal int idx;

		public bool HasNext() {
			return idx < outer_.cnt;
		}

		public Ref Next() {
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

	public virtual global::Sharpen.Iterator<Ref> Iterator() {
		return new Iterator_1(this);
	}

	/*
	 * Cast {@code this} as an immutable, standard {@link java.util.List}.
	 *
	 * @return {@code this} as an immutable, standard {@link java.util.List}.
	 */
	public List<Ref> AsList() {
		List<Ref> r = Arrays.AsList<Ref>(list).SubList(0, cnt);
		return Collections.UnmodifiableList<Ref>(r);
	}

	/*
	 * Get number of items in this list.
	 *
	 * @return number of items in this list.
	 */
	public int Size() {
		return cnt;
	}

	/*
	 * Get if this list is empty.
	 *
	 * @return true if the size of this list is 0.
	 */
	public bool IsEmpty() {
		return cnt == 0;
	}

	/*
	 * Locate an entry by name.
	 *
	 * @param name
	 *            the name of the reference to find.
	 * @return the index the reference is at. If the entry is not present
	 *         returns a negative value. The insertion position for the given
	 *         name can be computed from {@code -(index + 1)}.
	 */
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

	/*
	 * Determine if a reference is present.
	 *
	 * @param name
	 *            name of the reference to find.
	 * @return true if the reference is present; false if it is not.
	 */
	public bool Contains(string name) {
		return 0 <= Find(name);
	}

	/*
	 * Get a reference object by name.
	 *
	 * @param name
	 *            the name of the reference.
	 * @return the reference object; null if it does not exist in this list.
	 */
	public T Get(string name) {
		int idx = Find(name);
		return 0 <= idx ? Get(idx) : default;
	}

	/*
	 * Get the reference at a particular index.
	 *
	 * @param idx
	 *            the index to obtain. Must be {@code 0 <= idx < size()}.
	 * @return the reference value, never null.
	 */
	public T Get(int idx) {
		return (T)(object)list[idx];
	}

	/*
	 * Obtain a builder initialized with the first {@code n} elements.
	 * <p>
	 * Copies the first {@code n} elements from this list into a new builder,
	 * which can be used by the caller to add additional elements.
	 *
	 * @param n
	 *            the number of elements to copy.
	 * @return a new builder with the first {@code n} elements already added.
	 */
	public RefList.Builder<T> Copy(int n) {
		RefList.Builder<T> r = new RefList.Builder<T>(JavaMath.Max(16, n));
		r.AddAll(list, 0, n);
		return r;
	}

	/*
	 * Obtain a new copy of the list after changing one element.
	 * <p>
	 * This list instance is not affected by the replacement. Because this
	 * method copies the entire list, it runs in O(N) time.
	 *
	 * @param idx
	 *            index of the element to change.
	 * @param ref
	 *            the new value, must not be null.
	 * @return copy of this list, after replacing {@code idx} with {@code ref} .
	 */
	public RefList<T> Set(int idx, T @ref) {
		Ref[] newList = new Ref[cnt];
		JavaSystem.Arraycopy(list, 0, newList, 0, cnt);
		newList[idx] = @ref;
		return new RefList<T>(newList, cnt);
	}

	/*
	 * Add an item at a specific index.
	 * <p>
	 * This list instance is not affected by the addition. Because this method
	 * copies the entire list, it runs in O(N) time.
	 *
	 * @param idx
	 *            position to add the item at. If negative the method assumes it
	 *            was a direct return value from {@link #find(String)} and will
	 *            adjust it to the correct position.
	 * @param ref
	 *            the new reference to insert.
	 * @return copy of this list, after making space for and adding {@code ref}.
	 */
	public RefList<T> Add(int idx, T @ref) {
		if (idx < 0) {
			idx = -(idx + 1);
		}
		Ref[] newList = new Ref[cnt + 1];
		if (0 < idx) {
			JavaSystem.Arraycopy(list, 0, newList, 0, idx);
		}
		newList[idx] = @ref;
		if (idx < cnt) {
			JavaSystem.Arraycopy(list, idx, newList, idx + 1, cnt - idx);
		}
		return new RefList<T>(newList, cnt + 1);
	}

	/*
	 * Remove an item at a specific index.
	 * <p>
	 * This list instance is not affected by the addition. Because this method
	 * copies the entire list, it runs in O(N) time.
	 *
	 * @param idx
	 *            position to remove the item from.
	 * @return copy of this list, after making removing the item at {@code idx}.
	 */
	public RefList<T> Remove(int idx) {
		if (cnt == 1) {
			return RefList.EmptyList<T>();
		}
		Ref[] newList = new Ref[cnt - 1];
		if (0 < idx) {
			JavaSystem.Arraycopy(list, 0, newList, 0, idx);
		}
		if (idx + 1 < cnt) {
			JavaSystem.Arraycopy(list, idx + 1, newList, idx, cnt - (idx + 1));
		}
		return new RefList<T>(newList, cnt - 1);
	}

	/*
	 * Store a reference, adding or replacing as necessary.
	 * <p>
	 * This list instance is not affected by the store. The correct position is
	 * determined, and the item is added if missing, or replaced if existing.
	 * Because this method copies the entire list, it runs in O(N + log N) time.
	 *
	 * @param ref
	 *            the reference to store.
	 * @return copy of this list, after performing the addition or replacement.
	 */
	public RefList<T> Put(T @ref) {
		int idx = Find(@ref.GetName());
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
	/*
	 * Create an empty unmodifiable reference list.
	 *
	 * @param <T>
	 *            type of reference being stored.
	 * @return an empty unmodifiable reference list.
	 */
	public static RefList<T> EmptyList<T>() where T : Ref {
		return new RefList<T>(new Ref[0], 0);
	}

	/*
	 * The same references as another list.
	 *
	 * @param other
	 *            the list
	 * @return a list of the type
	 */
	public static RefList<Ref> Of<T0_>(RefList<T0_> other) where T0_ : class, Ref {
		return new RefList<Ref>(other.list, other.cnt);
	}

	/*
	 * Create a {@link Collector} for {@link Ref}.
	 *
	 * @param <T>
	 *            type of reference being stored.
	 * @param mergeFunction
	 *            if specified the result will be sorted and deduped.
	 * @return {@link Collector} for {@link Ref}
	 * @since 5.4
	 */
	public static Collector<T, object, RefList<T>> ToRefList<T>(BinaryOperator<T> mergeFunction) where T : Ref {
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

	/*
	 * Builder to facilitate fast construction of an immutable RefList.
	 *
	 * @param <T>
	 *            type of reference being stored.
	 */
	public class Builder<T> where T : Ref {
		internal Ref[] list;

		internal int size;

		/* Create an empty list ready for items to be added. */
		public Builder() : this(16) {
		}

		/*
		 * Create an empty list with at least the specified capacity.
		 *
		 * @param capacity
		 *            the new capacity; if zero or negative, behavior is the same as
		 *            {@link #Builder()}.
		 */
		public Builder(int capacity) {
			list = new Ref[JavaMath.Max(capacity, 16)];
		}

		/*
		 * Get size
		 *
		 * @return number of items in this builder's internal collection.
		 */
		public virtual int Size() {
			return size;
		}

		/*
		 * Get the reference at a particular index.
		 *
		 * @param idx
		 *            the index to obtain. Must be {@code 0 <= idx < size()}.
		 * @return the reference value, never null.
		 */
		public virtual T Get(int idx) {
			return (T)(object)list[idx];
		}

		/*
		 * Remove an item at a specific index.
		 *
		 * @param idx
		 *            position to remove the item from.
		 */
		public virtual void Remove(int idx) {
			JavaSystem.Arraycopy(list, idx + 1, list, idx, size - (idx + 1));
			size--;
		}

		/*
		 * Add the reference to the end of the array.
		 * <p>
		 * References must be added in sort order, or the array must be sorted
		 * after additions are complete using {@link #sort()}.
		 *
		 * @param ref
		 *            reference to add
		 */
		public virtual void Add(T @ref) {
			if (list.Length == size) {
				Ref[] n = new Ref[size * 2];
				JavaSystem.Arraycopy(list, 0, n, 0, size);
				list = n;
			}
			list[size++] = @ref;
		}

		/*
		 * Add all items from another builder.
		 *
		 * @param other
		 *            another builder
		 * @since 5.4
		 */
		public virtual void AddAll(RefList.Builder<T> other) {
			AddAll(other.list, 0, other.size);
		}

		/*
		 * Add all items from a source array.
		 * <p>
		 * References must be added in sort order, or the array must be sorted
		 * after additions are complete using {@link #sort()}.
		 *
		 * @param src
		 *            the source array.
		 * @param off
		 *            position within {@code src} to start copying from.
		 * @param cnt
		 *            number of items to copy from {@code src}.
		 */
		public virtual void AddAll(Ref[] src, int off, int cnt) {
			if (list.Length < size + cnt) {
				Ref[] n = new Ref[JavaMath.Max(size * 2, size + cnt)];
				JavaSystem.Arraycopy(list, 0, n, 0, size);
				list = n;
			}
			JavaSystem.Arraycopy(src, off, list, size, cnt);
			size += cnt;
		}

		/*
		 * Replace a single existing element.
		 *
		 * @param idx
		 *            index, must have already been added previously.
		 * @param ref
		 *            the new reference.
		 */
		public virtual void Set(int idx, T @ref) {
			list[idx] = @ref;
		}

		/* Sort the list's backing array in-place. */
		public virtual void Sort() {
			Arrays.Sort<Ref>(list, 0, size, RefComparator.INSTANCE);
		}

		/*
		 * Dedupe the refs in place. Must be called after {@link #sort}.
		 *
		 * @param mergeFunction
		 *            function used for de-duplication
		 */
		internal virtual void Dedupe(BinaryOperator<T> mergeFunction) {
			if (size == 0) {
				return;
			}
			int lastElement = 0;
			for (int i = 1; i < size; i++) {
				if (RefComparator.INSTANCE.Compare(list[lastElement], list[i]) == 0) {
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

		/*
		 * Get unmodifiable list based on this list
		 *
		 * @return an unmodifiable list using this collection's backing array.
		 */
		public virtual RefList<T> ToRefList() {
			return new RefList<T>(list, size);
		}

		public override string ToString() {
			return ToRefList().ToString();
		}
	}
}
