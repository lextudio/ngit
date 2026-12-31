/*
 * Copyright (C) 2023, Google LLC
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;

/// <summary>
/// A view of a byte[] as a list of integers stored in 3 bytes.
///
/// The ints are stored in big-endian ("network order"), so
/// byte[]{aa,bb,cc} becomes the int 0x00aabbcc
/// </summary>
internal sealed class UInt24Array {
	[Sharpen.JavaName("EMPTY")] public static readonly UInt24Array Empty = new UInt24Array(new byte[0]);

	[Sharpen.JavaName("ENTRY_SZ")] private const int EntrySz = 3;

	private readonly byte[] data;

	private readonly int size;

	internal UInt24Array(byte[] data) {
		this.data = data;
		this.size = data.Length / EntrySz;
	}

	internal bool IsEmpty => size == 0;

	internal int Size() {
		return size;
	}

	internal int Get(int index) {
		if (index < 0 || index >= size) {
			throw new System.IndexOutOfRangeException(Throwables.TextOf(index));
		}
		int offset = index * EntrySz;
		int e = data[offset] & 0xff;
		e <<= 8;
		e |= data[offset + 1] & 0xff;
		e <<= 8;
		e |= data[offset + 2] & 0xff;
		return e;
	}

	/// <summary>
	/// Search needle in the array.
	///
	/// This assumes a sorted array.
	/// </summary>
	/// <param name="needle">It cannot be bigger than 0xffffff (max unsigned three bytes).</param>
	/// <returns>
	/// position of the needle in the array, -1 if not found. Runtime
	///         exception if the value is too big for 3 bytes.
	/// </returns>
	internal int BinarySearch(int needle) {
		if ((needle & unchecked((int)0xff000000)) != 0) {
			throw new System.ArgumentException("Too big value for 3 bytes");
			//$NON-NLS-1$
		}
		if (size == 0) {
			return -1;
		}
		int high = size;
		if (high == 0) {
			return -1;
		}
		int low = 0;
		do {
			int mid = (low + high) >>> 1;
			int cmp;
			cmp = Integer.Compare(needle, Get(mid));
			if (cmp < 0) {
				high = mid;
			}
			else if (cmp == 0) {
				return mid;
			}
			else {
				low = mid + 1;
			}
		} while (low < high);
		return -1;
	}

	internal int LastValue => Get(size - 1);
}
