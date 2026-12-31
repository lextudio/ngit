/*
 * Copyright (C) 2025, NVIDIA Corporation.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;

/// <summary>Utility class for Iterators</summary>
public class Iterators {
	internal sealed class Iterator_1<T> : Iterator<T> {
		internal Iterator_1(T[] val_array) {
			this.val_array = val_array;
			Init_();
		}

		internal int index;

		public bool HasNext() {
			return index > 0;
		}

		public T Next() {
			return val_array[--index];
		}

		private void Init_() {
			index = val_array.Length;
		}

		internal readonly T[] val_array;
	}

	/// <summary>Create an iterator which traverses an array in reverse.</summary>
	/// <param name="array">T[]</param>
	/// <returns>Iterator&lt;T&gt;</returns>
	public static Iterator<T> ReverseIterator<T>(T[] array) {
		return new Iterator_1<T>(array);
	}

	internal sealed class Iterable_2<T> : global::Sharpen.Iterable<T> {
		internal Iterable_2(global::Sharpen.Iterator<T> val_iterator) {
			this.val_iterator = val_iterator;
		}

		public global::Sharpen.Iterator<T> Iterator() {
			return val_iterator;
		}

		internal readonly global::Sharpen.Iterator<T> val_iterator;
	}

	/// <summary>Make an iterable for easy use in modern for loops.</summary>
	/// <param name="iterator">Iterator&lt;T&gt;</param>
	/// <returns>Iterable&lt;T&gt;</returns>
	public static global::Sharpen.Iterable<T> Iterable<T>(Iterator<T> iterator) {
		return new Iterable_2<T>(iterator);
	}

	private Iterators() {
	}
}
