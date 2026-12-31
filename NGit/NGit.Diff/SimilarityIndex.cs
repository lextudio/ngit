/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Diff;

using Sharpen;
using ObjectLoader = NGit.ObjectLoader;
using ObjectStream = NGit.ObjectStream;

/// <summary>Index structure of lines/blocks in one file.</summary>
/// <remarks>
/// <para>
/// This structure can be used to compute an approximation of the similarity
/// between two files. The index is used by
/// <see cref="SimilarityRenameDetector"/> to compute scores
/// between files.
/// </para><para>
/// To save space in memory, this index uses a space efficient encoding which
/// will not exceed 1 MiB per instance. The index starts out at a smaller size
/// (closer to 2 KiB), but may grow as more distinct blocks within the scanned
/// file are discovered.</para>
/// </remarks>
public class SimilarityIndex {
	/// <summary>
	/// A special <see cref="SimilarityIndex.TableFullException"/> used in place of OutOfMemoryError.
	/// </summary>
	[Sharpen.JavaName("TABLE_FULL_OUT_OF_MEMORY")] public static readonly SimilarityIndex.TableFullException TableFullOutOfMemory = new SimilarityIndex.TableFullException();

	/// <summary>Shift to apply before storing a key.</summary>
	/// <remarks>
	/// Within the 64 bit table record space, we leave the highest bit unset so
	/// all values are positive. The lower 32 bits to count bytes.
	/// </remarks>
	[Sharpen.JavaName("KEY_SHIFT")] private const int KeyShift = 32;

	/// <summary>Maximum value of the count field, also mask to extract the count.</summary>
	[Sharpen.JavaName("MAX_COUNT")] private const long MaxCount = (1L << KeyShift) - 1;

	/// <summary>
	/// Total amount of bytes hashed into the structure, including \n. This is
	/// usually the size of the file minus number of CRLF encounters.
	/// </summary>
	private long hashedCnt;

	/// <summary>Number of non-zero entries in <c>idHash</c>.</summary>
	private int idSize;

	/// <summary><c>idSize</c> that triggers <c>idHash</c> to double in size.</summary>
	private int idGrowAt;

	/// <summary>Pairings of content keys and counters.</summary>
	/// <remarks>
	/// Slots in the table are actually two ints wedged into a single long. The
	/// upper 32 bits stores the content key, and the remaining lower bits stores
	/// the number of bytes associated with that key. Empty slots are denoted by
	/// 0, which cannot occur because the count cannot be 0. Values can only be
	/// positive, which we enforce during key addition.
	/// </remarks>
	private long[] idHash;

	/// <summary><c>idHash.length == 1 &lt;&lt; idHashBits</c>.</summary>
	private int idHashBits;

	/// <summary>Create a new similarity index for the given object</summary>
	/// <param name="obj">the object to hash</param>
	/// <returns>similarity index for this object</returns>
	/// <exception cref="System.IO.IOException">file contents cannot be read from the repository.</exception>
	/// <exception cref="SimilarityIndex.TableFullException">
	/// object hashing overflowed the storage capacity of the
	///             SimilarityIndex.
	/// </exception>
	public static SimilarityIndex Create(ObjectLoader obj) {
		SimilarityIndex idx = new SimilarityIndex();
		idx.Hash(obj);
		idx.Sort();
		return idx;
	}

	internal SimilarityIndex() {
		idHashBits = 8;
		idHash = new long[1 << idHashBits];
		idGrowAt = GrowAt(idHashBits);
	}

	internal static bool IsBinary(ObjectLoader obj) {
		if (obj.IsLarge) {
			using (ObjectStream in1 = obj.OpenStream())
			{
				return RawText.IsBinary(in1);
			}
		}
		byte[] raw = obj.CachedBytes;
		return RawText.IsBinary(raw, raw.Length, true);
	}

	internal virtual void Hash(ObjectLoader obj) {
		if (obj.IsLarge) {
			HashLargeObject(obj);
		}
		else {
			byte[] raw = obj.CachedBytes;
			Hash(raw, 0, raw.Length);
		}
	}

	private void HashLargeObject(ObjectLoader obj) {
		bool text;
		text = !IsBinary(obj);
		using (ObjectStream in2 = obj.OpenStream())
		{
			Hash(in2, in2.Size, text);
		}
	}

	internal virtual void Hash(byte[] raw, int ptr, int end) {
		bool text = !RawText.IsBinary(raw, raw.Length, true);
		hashedCnt = 0;
		while (ptr < end) {
			int hash = 5381;
			int blockHashedCnt = 0;
			int start = ptr;
			// Hash one line, or one block, whichever occurs first.
			do {
				int c = raw[ptr++] & 0xff;
				// Ignore CR in CRLF sequence if text
				if (text && c == '\r' && ptr < end && raw[ptr] == '\n') {
					continue;
				}
				blockHashedCnt++;
				if (c == '\n') {
					break;
				}
				hash = (hash << 5) + hash + c;
			} while (ptr < end && ptr - start < 64);
			hashedCnt += blockHashedCnt;
			Add(hash, blockHashedCnt);
		}
	}

	internal virtual void Hash(InputStream @in, long remaining, bool text) {
		byte[] buf = new byte[4096];
		int ptr = 0;
		int cnt = 0;
		while (0 < remaining) {
			int hash = 5381;
			int blockHashedCnt = 0;
			// Hash one line, or one block, whichever occurs first.
			int n = 0;
			do {
				if (ptr == cnt) {
					ptr = 0;
					cnt = @in.Read(buf, 0, buf.Length);
					if (cnt <= 0) {
						throw new System.IO.EndOfStreamException();
					}
				}
				n++;
				int c = buf[ptr++] & 0xff;
				// Ignore CR in CRLF sequence if text
				if (text && c == '\r' && ptr < cnt && buf[ptr] == '\n') {
					continue;
				}
				blockHashedCnt++;
				if (c == '\n') {
					break;
				}
				hash = (hash << 5) + hash + c;
			} while (n < 64 && n < remaining);
			hashedCnt += blockHashedCnt;
			Add(hash, blockHashedCnt);
			remaining -= n;
		}
	}

	/// <summary>Sort the internal table so it can be used for efficient scoring.</summary>
	/// <remarks>Once sorted, additional lines/blocks cannot be added to the index.</remarks>
	internal virtual void Sort() {
		// Sort the array. All of the empty space will wind up at the front,
		// because we forced all of the keys to always be positive. Later
		// we only work with the back half of the array.
		//
		Arrays.Sort(idHash);
	}

	/// <summary>Compute the similarity score between this index and another.</summary>
	/// <param name="dst">the other index</param>
	/// <param name="maxScore">the score representing a 100% match</param>
	/// <returns>the similarity score</returns>
	/// <remarks>
	/// <para>
	/// A region of a file is defined as a line in a text file or a fixed-size
	/// block in a binary file. To prepare an index, each region in the file is
	/// hashed; the values and counts of hashes are retained in a sorted table.
	/// Define the similarity fraction F as the count of matching regions
	/// between the two files divided between the maximum count of regions in
	/// either file. The similarity score is F multiplied by the maxScore
	/// constant, yielding a range [0, maxScore]. It is defined as maxScore for
	/// the degenerate case of two empty files.
	/// </para><para>
	/// The similarity score is symmetrical; i.e. a.score(b) == b.score(a).</para>
	/// </remarks>
	public virtual int Score(SimilarityIndex dst, int maxScore) {
		long max = JavaMath.Max(hashedCnt, dst.hashedCnt);
		if (max == 0) {
			return maxScore;
		}
		return (int)((Common(dst) * maxScore) / max);
	}

	internal virtual long Common(SimilarityIndex dst) {
		return Common(this, dst);
	}

	private static long Common(SimilarityIndex src, SimilarityIndex dst) {
		int srcIdx = src.PackedIndex(0);
		int dstIdx = dst.PackedIndex(0);
		long[] srcHash = src.idHash;
		long[] dstHash = dst.idHash;
		return Common(srcHash, srcIdx, dstHash, dstIdx);
	}

	private static long Common(long[] srcHash, int srcIdx, long[] dstHash, int dstIdx) {
		if (srcIdx == srcHash.Length || dstIdx == dstHash.Length) {
			return 0;
		}
		long common = 0;
		int srcKey = KeyOf(srcHash[srcIdx]);
		int dstKey = KeyOf(dstHash[dstIdx]);
		for (; ; ) {
			if (srcKey == dstKey) {
				common += JavaMath.Min(CountOf(srcHash[srcIdx]), CountOf(dstHash[dstIdx]));
				if (++srcIdx == srcHash.Length) {
					break;
				}
				srcKey = KeyOf(srcHash[srcIdx]);
				if (++dstIdx == dstHash.Length) {
					break;
				}
				dstKey = KeyOf(dstHash[dstIdx]);
			}
			else if (srcKey < dstKey) {
				// Regions of src which do not appear in dst.
				if (++srcIdx == srcHash.Length) {
					break;
				}
				srcKey = KeyOf(srcHash[srcIdx]);
			}
			else {
				// Regions of dst which do not appear in src.
				if (++dstIdx == dstHash.Length) {
					break;
				}
				dstKey = KeyOf(dstHash[dstIdx]);
			}
		}
		return common;
	}

	// Testing only
	internal virtual int Size() {
		return idSize;
	}

	// Testing only
	internal virtual int Key(int idx) {
		return KeyOf(idHash[PackedIndex(idx)]);
	}

	// Testing only
	internal virtual long Count(int idx) {
		return CountOf(idHash[PackedIndex(idx)]);
	}

	// Brute force approach only for testing.
	internal virtual int FindIndex(int key) {
		for (int i = 0; i < idSize; i++) {
			if (Key(i) == key) {
				return i;
			}
		}
		return -1;
	}

	private int PackedIndex(int idx) {
		return (idHash.Length - idSize) + idx;
	}

	internal virtual void Add(int key, int cnt) {
		key = (key * unchecked((int)0x9e370001)) >>> 1;
		// Mix bits and ensure not negative.
		int j = Slot(key);
		for (; ; ) {
			long v = idHash[j];
			if (v == 0) {
				// Empty slot in the table, store here.
				if (idGrowAt <= idSize) {
					Grow();
					j = Slot(key);
					continue;
				}
				idHash[j] = Pair(key, cnt);
				idSize++;
				return;
			}
			else if (KeyOf(v) == key) {
				// Same key, increment the counter. If it overflows, fail
				// indexing to prevent the key from being impacted.
				//
				idHash[j] = Pair(key, CountOf(v) + cnt);
				return;
			}
			else if (++j >= idHash.Length) {
				j = 0;
			}
		}
	}

	private static long Pair(int key, long cnt) {
		if (MaxCount < cnt) {
			throw new SimilarityIndex.TableFullException();
		}
		return (((long)key) << KeyShift) | cnt;
	}

	private int Slot(int key) {
		// We use 31 - idHashBits because the upper bit was already forced
		// to be 0 and we want the remaining high bits to be used as the
		// table slot.
		//
		return key >>> (31 - idHashBits);
	}

	private static int GrowAt(int idHashBits) {
		return (1 << idHashBits) * (idHashBits - 3) / idHashBits;
	}

	private void Grow() {
		if (idHashBits == 30) {
			throw new SimilarityIndex.TableFullException();
		}
		long[] oldHash = idHash;
		int oldSize = idHash.Length;
		idHashBits++;
		idGrowAt = GrowAt(idHashBits);
		try {
			idHash = new long[1 << idHashBits];
		}
		catch (System.OutOfMemoryException noMemory) {
			throw TableFullOutOfMemory;
		}
		for (int i = 0; i < oldSize; i++) {
			long v = oldHash[i];
			if (v != 0) {
				int j = Slot(KeyOf(v));
				while (idHash[j] != 0) {
					if (++j >= idHash.Length) {
						j = 0;
					}
				}
				idHash[j] = v;
			}
		}
	}

	private static int KeyOf(long v) {
		return (int)(v >>> KeyShift);
	}

	private static long CountOf(long v) {
		return v & MaxCount;
	}

	/// <summary>Thrown by <c>create()</c> when file is too large.</summary>
	public class TableFullException : System.Exception {
	}
}
