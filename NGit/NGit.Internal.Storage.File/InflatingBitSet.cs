/*
 * Copyright (C) 2012, Google Inc. and others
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
/// A wrapper around the EWAHCompressedBitmap optimized for the contains
/// operation.
/// </summary>
internal sealed class InflatingBitSet {
	[Sharpen.JavaName("EMPTY")] private static readonly long[] Empty = new long[0];

	private readonly EWAHCompressedBitmap bitmap;

	private IntIterator iterator;

	private long[] inflated;

	private int nextPosition = -1;

	private readonly int sizeInBits;

	internal InflatingBitSet(EWAHCompressedBitmap bitmap) : this(bitmap, Empty) {
	}

	private InflatingBitSet(EWAHCompressedBitmap orBitmap, long[] inflated) {
		this.bitmap = orBitmap;
		this.inflated = inflated;
		this.sizeInBits = bitmap.SizeInBits();
	}

	internal bool MaybeContains(int position) {
		if (Get(position)) {
			return true;
		}
		return nextPosition <= position && position < sizeInBits;
	}

	internal bool Contains(int position) {
		if (Get(position)) {
			return true;
		}
		if (position <= nextPosition || position >= sizeInBits) {
			return position == nextPosition;
		}
		if (iterator == null) {
			iterator = bitmap.IntIterator();
			if (iterator.HasNext()) {
				nextPosition = iterator.Next();
			}
			else {
				return false;
			}
		}
		else if (!iterator.HasNext()) {
			return false;
		}
		int positionBlock = Block(position);
		if (positionBlock >= inflated.Length) {
			long[] tmp = new long[Block(sizeInBits) + 1];
			JavaSystem.Arraycopy(inflated, 0, tmp, 0, inflated.Length);
			inflated = tmp;
		}
		int block = Block(nextPosition);
		long word = Mask(nextPosition);
		int end = JavaMath.Max(nextPosition, position) | 63;
		while (iterator.HasNext()) {
			nextPosition = iterator.Next();
			if (end < nextPosition) {
				break;
			}
			int b = Block(nextPosition);
			long m = Mask(nextPosition);
			if (block == b) {
				word |= m;
			}
			else {
				inflated[block] = word;
				block = b;
				word = m;
			}
		}
		inflated[block] = word;
		return block == positionBlock && (word & Mask(position)) != 0;
	}

	private bool Get(int position) {
		int b = Block(position);
		return b < inflated.Length && (inflated[b] & Mask(position)) != 0;
	}

	private static int Block(int position) {
		return position >> 6;
	}

	private static long Mask(int position) {
		return 1L << position;
	}

	private bool IsEmpty => sizeInBits == 0;

	internal InflatingBitSet Or(EWAHCompressedBitmap other) {
		if (other.SizeInBits() == 0) {
			return this;
		}
		return new InflatingBitSet(bitmap.Or(other), inflated);
	}

	internal InflatingBitSet AndNot(EWAHCompressedBitmap other) {
		if (IsEmpty) {
			return this;
		}
		return new InflatingBitSet(bitmap.AndNot(other));
	}

	internal InflatingBitSet Xor(EWAHCompressedBitmap other) {
		if (IsEmpty) {
			if (other.SizeInBits() == 0) {
				return this;
			}
			return new InflatingBitSet(other);
		}
		return new InflatingBitSet(bitmap.Xor(other));
	}

	internal EWAHCompressedBitmap Bitmap => bitmap;
}
