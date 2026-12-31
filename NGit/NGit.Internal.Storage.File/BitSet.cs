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
/// A random access BitSet to supports efficient conversions to
/// EWAHCompressedBitmap.
/// </summary>
internal sealed class BitSet {
	private long[] words;

	internal BitSet(int initialCapacity) {
		words = new long[Block(initialCapacity) + 1];
	}

	internal void Clear() {
		Arrays.Fill(words, 0);
	}

	internal void Set(int position) {
		int block = Block(position);
		if (block >= words.Length) {
			long[] buf = new long[2 * Block(position)];
			JavaSystem.Arraycopy(words, 0, buf, 0, words.Length);
			words = buf;
		}
		words[block] |= Mask(position);
	}

	internal void Clear(int position) {
		int block = Block(position);
		if (block < words.Length) {
			words[block] &= ~Mask(position);
		}
	}

	internal bool Get(int position) {
		int block = Block(position);
		return block < words.Length && (words[block] & Mask(position)) != 0;
	}

	internal EWAHCompressedBitmap ToEWAHCompressedBitmap() {
		EWAHCompressedBitmap compressed = new EWAHCompressedBitmap(words.Length);
		int runningEmptyWords = 0;
		long lastNonEmptyWord = 0;
		foreach (long word in words) {
			if (word == 0) {
				runningEmptyWords++;
				continue;
			}
			if (lastNonEmptyWord != 0) {
				compressed.AddWord(lastNonEmptyWord);
			}
			if (runningEmptyWords > 0) {
				compressed.AddStreamOfEmptyWords(false, runningEmptyWords);
				runningEmptyWords = 0;
			}
			lastNonEmptyWord = word;
		}
		int bitsThatMatter = 64 - Long.NumberOfLeadingZeros(lastNonEmptyWord);
		if (bitsThatMatter > 0) {
			compressed.AddWord(lastNonEmptyWord, bitsThatMatter);
		}
		return compressed;
	}

	private static int Block(int position) {
		return position >> 6;
	}

	private static long Mask(int position) {
		return 1L << position;
	}
}
