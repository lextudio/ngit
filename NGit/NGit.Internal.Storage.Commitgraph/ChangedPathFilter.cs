/*
 * Copyright (C) 2023, Google LLC
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Commitgraph;

using Sharpen;

/// <summary>A changed path filter for a commit.</summary>
public class ChangedPathFilter {
	/// <summary>
	/// The number of times a path is hashed, as described in man
	/// gitformat-commit-graph(5). The value of this constant is the only value
	/// JGit currently supports.
	/// </summary>
	[Sharpen.JavaName("PATH_HASH_COUNT")] public const int PathHashCount = 7;

	/// <summary>
	/// The minimum bits per entry, as described in man
	/// gitformat-commit-graph(5). The value of this constant is the only value
	/// JGit currently supports.
	/// </summary>
	[Sharpen.JavaName("BITS_PER_ENTRY")] public const int BitsPerEntry = 10;

	/// <summary>What hash version is this class computing</summary>
	[Sharpen.JavaName("BLOOM_FILTER_VERSION")] public const int BloomFilterVersion = 2;

	/// <summary>Seed value as described in man gitformat-commit-graph(5).</summary>
	[Sharpen.JavaName("SEED1")] private const int Seed1 = 0x293ae76f;

	/// <summary>Seed value as described in man gitformat-commit-graph(5).</summary>
	[Sharpen.JavaName("SEED2")] private const int Seed2 = 0x7e646e2c;

	/// <summary>A filter that matches every path.</summary>
	[Sharpen.JavaName("FULL")] public static readonly ChangedPathFilter Full = new ChangedPathFilter(new byte[] { unchecked((byte)(0xff)) }, 0, 1);

	[Sharpen.JavaName("EMPTY")] private static readonly ChangedPathFilter Empty = new ChangedPathFilter(new byte[] { unchecked((byte)(0)) }, 0, 1);

	private readonly byte[] data;

	private readonly int offset;

	private readonly int length;

	/// <summary>Constructs a changed path filter.</summary>
	/// <param name="data">data (possibly read from a commit graph file)</param>
	/// <param name="offset">offset into data</param>
	/// <param name="length">length of data</param>
	private ChangedPathFilter(byte[] data, int offset, int length) {
		this.data = data;
		this.offset = offset;
		this.length = length;
	}

	/// <summary>Returns a filter that matches all given paths.</summary>
	/// <param name="paths">the paths that the filter must match</param>
	/// <returns>the corresponding filter</returns>
	/// <remarks>
	/// Because of the nature of Bloom filters, this filter may also match paths
	/// not in the given set.
	/// </remarks>
	public static ChangedPathFilter FromPaths(Set<ByteBuffer> paths) {
		if (paths.IsEmpty()) {
			return Empty;
		}
		byte[] bloom = new byte[-JavaMath.FloorDiv(-paths.Size() * BitsPerEntry, 8)];
		foreach (ByteBuffer path in paths) {
			Add(bloom, path.Array(), path.Position(), path.Limit() - path.Position());
		}
		return new ChangedPathFilter(bloom, 0, bloom.Length);
	}

	/// <summary>Returns a filter read from a file.</summary>
	/// <param name="data">data (read from a commit graph file)</param>
	/// <param name="offset">offset into data</param>
	/// <param name="length">length of data</param>
	/// <returns>the corresponding filter</returns>
	public static ChangedPathFilter FromFile(byte[] data, int offset, int length) {
		return new ChangedPathFilter(data, offset, length);
	}

	private static void Add(byte[] changedPathFilterData, byte[] path, int offset, int length) {
		int hash0 = MurmurHash3.Hash32x86(path, offset, length, Seed1);
		int hash1 = MurmurHash3.Hash32x86(path, offset, length, Seed2);
		for (int i = 0; i < PathHashCount; i++) {
			int pos = Integer.RemainderUnsigned(hash0 + i * hash1, changedPathFilterData.Length * 8);
			changedPathFilterData[pos / 8] |= (byte)(1 << (pos % 8));
		}
	}

	/// <summary>Checks if this changed path filter could contain path.</summary>
	/// <param name="path">path to check existence of</param>
	/// <returns>
	/// true if the filter could contain path, false if the filter
	///         definitely does not contain path
	/// </returns>
	public virtual bool MaybeContains(byte[] path) {
		int hash0 = MurmurHash3.Hash32x86(path, 0, path.Length, Seed1);
		int hash1 = MurmurHash3.Hash32x86(path, 0, path.Length, Seed2);
		int bloomFilterBits = length * 8;
		for (int i = 0; i < PathHashCount; i++) {
			int pos = Integer.RemainderUnsigned(hash0 + i * hash1, bloomFilterBits);
			if (((sbyte)data[offset + (pos / 8)] & (sbyte)((byte)(1 << (pos % 8)))) == 0) {
				return false;
			}
		}
		return true;
	}

	/// <summary>Writes this filter to the given stream.</summary>
	/// <param name="s">stream to write to</param>
	public virtual void WriteTo(ByteArrayOutputStream s) {
		s.Write(data, offset, length);
	}
}
