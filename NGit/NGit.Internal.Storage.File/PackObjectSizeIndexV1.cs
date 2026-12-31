/*
 * Copyright (C) 2022, Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using NB = NGit.Util.NB;

/// <summary>
/// Memory representation of the object-size index
///
/// The object size index is a map from position in the primary idx (i.e.
/// position of the object-id in lexicographical order) to size.
///
/// Most of the positions fit in unsigned 3 bytes (up to 16 million)
/// </summary>
internal class PackObjectSizeIndexV1 : IPackObjectSizeIndex {
	[Sharpen.JavaName("BITS_24")] private const byte Bits24 = 0x18;

	[Sharpen.JavaName("BITS_32")] private const byte Bits32 = 0x20;

	private readonly int threshold;

	private readonly UInt24Array positions24;

	private readonly PackObjectSizeIndexV1.IntArray positions32;

	/// <summary>
	/// Parallel array to concat(positions24, positions32) with the size of the
	/// objects.
	///
	/// A value &gt;= 0 is the size of the object. A negative value means the size
	/// doesn't fit in an int and |value|-1 is the position for the size in the
	/// size64 array e.g. a value of -1 is sizes64[0], -2 = sizes64[1], ...
	/// </summary>
	private readonly PackObjectSizeIndexV1.IntArray sizes32;

	private readonly PackObjectSizeIndexV1.LongArray sizes64;

	internal static IPackObjectSizeIndex Parse(InputStream @in) {
		/* Header and version already out of the input */
		byte[] buffer = new byte[8];
		@in.ReadNBytes(buffer, 0, 8);
		int threshold = NB.DecodeInt32(buffer, 0);
		// minSize
		int objCount = NB.DecodeInt32(buffer, 4);
		if (objCount == 0) {
			return new PackObjectSizeIndexV1.EmptyPackObjectSizeIndex(threshold);
		}
		return new PackObjectSizeIndexV1(@in, threshold, objCount);
	}

	private PackObjectSizeIndexV1(InputStream stream, int threshold, int objCount) {
		this.threshold = threshold;
		UInt24Array pos24 = null;
		PackObjectSizeIndexV1.IntArray pos32 = null;
		PackObjectSizeIndexV1.StreamHelper helper = new PackObjectSizeIndexV1.StreamHelper();
		byte positionEncoding;
		while ((positionEncoding = helper.ReadByte(stream)) != 0) {
			if (Byte.CompareUnsigned(positionEncoding, Bits24) == 0) {
				int sz = helper.ReadInt(stream);
				pos24 = new UInt24Array(stream.ReadNBytes(sz * 3));
			}
			else if (Byte.CompareUnsigned(positionEncoding, Bits32) == 0) {
				int sz = helper.ReadInt(stream);
				pos32 = PackObjectSizeIndexV1.IntArray.From(stream, sz);
			}
			else {
				throw new UnsupportedEncodingException(Strings.Format(JGitText.Get().unknownPositionEncoding, Integer.ToHexString((sbyte)positionEncoding)));
			}
		}
		positions24 = pos24 != null ? pos24 : UInt24Array.Empty;
		positions32 = pos32 != null ? pos32 : PackObjectSizeIndexV1.IntArray.EMPTY;
		sizes32 = PackObjectSizeIndexV1.IntArray.From(stream, objCount);
		int c64sizes = helper.ReadInt(stream);
		if (c64sizes == 0) {
			sizes64 = PackObjectSizeIndexV1.LongArray.Empty;
			return;
		}
		sizes64 = PackObjectSizeIndexV1.LongArray.From(stream, c64sizes);
		int c128sizes = helper.ReadInt(stream);
		if (c128sizes != 0) {
			// this MUST be 0 (we don't support 128 bits sizes yet)
			throw new System.IO.IOException(JGitText.Get().unsupportedSizesObjSizeIndex);
		}
	}

	public virtual long GetSize(int idxOffset) {
		int pos = -1;
		if (!positions24.IsEmpty && idxOffset <= positions24.LastValue) {
			pos = positions24.BinarySearch(idxOffset);
		}
		else if (!positions32.Empty() && idxOffset >= positions32.Get(0)) {
			int pos32 = positions32.BinarySearch(idxOffset);
			if (pos32 >= 0) {
				pos = pos32 + positions24.Size();
			}
		}
		if (pos < 0) {
			return -1;
		}
		int objSize = sizes32.Get(pos);
		if (objSize < 0) {
			int secondPos = JavaMath.Abs(objSize) - 1;
			return sizes64.Get(secondPos);
		}
		return objSize;
	}

	public virtual long ObjectCount => (long)positions24.Size() + positions32.Size();

	public virtual int Threshold => threshold;

	/// <summary>A byte[] that should be interpreted as an int[]</summary>
	internal class IntArray {
		internal static readonly PackObjectSizeIndexV1.IntArray EMPTY = new PackObjectSizeIndexV1.IntArray(new byte[0]);

		[Sharpen.JavaName("INT_SIZE")] internal const int IntSize = 4;

		internal readonly byte[] data;

		internal readonly int size;

		internal static PackObjectSizeIndexV1.IntArray From(InputStream @in, int ints) {
			int expectedBytes = ints * IntSize;
			byte[] data = @in.ReadNBytes(expectedBytes);
			if (data.Length < expectedBytes) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unableToReadFullArray, Integer.ValueOf(ints)));
			}
			return new PackObjectSizeIndexV1.IntArray(data);
		}

		internal IntArray(byte[] data) {
			this.data = data;
			size = data.Length / IntSize;
		}

		/// <summary>Returns position of element in array, -1 if not there</summary>
		/// <param name="needle">element to look for</param>
		/// <returns>position of the element in the array or -1 if not found</returns>
		internal virtual int BinarySearch(int needle) {
			if (size == 0) {
				return -1;
			}
			int high = size;
			int low = 0;
			do {
				int mid = (low + high) >>> 1;
				int cmp = Integer.Compare(needle, Get(mid));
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

		internal virtual int Get(int position) {
			if (position < 0 || position >= size) {
				throw new System.IndexOutOfRangeException(Throwables.TextOf(position));
			}
			return NB.DecodeInt32(data, position * IntSize);
		}

		internal virtual bool Empty() {
			return size == 0;
		}

		internal virtual int Size() {
			return size;
		}
	}

	/// <summary>A byte[] that should be interpreted as an long[]</summary>
	internal class LongArray {
		[Sharpen.JavaName("EMPTY")] internal static readonly PackObjectSizeIndexV1.LongArray Empty = new PackObjectSizeIndexV1.LongArray(new byte[0]);

		[Sharpen.JavaName("LONG_SIZE")] internal const int LongSize = 8;

		// bytes
		internal readonly byte[] data;

		internal readonly int size;

		internal static PackObjectSizeIndexV1.LongArray From(InputStream @in, int longs) {
			byte[] data = @in.ReadNBytes(longs * LongSize);
			if (data.Length < longs * LongSize) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unableToReadFullArray, Integer.ValueOf(longs)));
			}
			return new PackObjectSizeIndexV1.LongArray(data);
		}

		internal LongArray(byte[] data) {
			this.data = data;
			size = data.Length / LongSize;
		}

		internal virtual long Get(int position) {
			if (position < 0 || position >= size) {
				throw new System.IndexOutOfRangeException(Throwables.TextOf(position));
			}
			return NB.DecodeInt64(data, position * LongSize);
		}
	}

	internal class StreamHelper {
		internal readonly byte[] buffer = new byte[8];

		internal virtual int ReadInt(InputStream @in) {
			int n = @in.ReadNBytes(buffer, 0, 4);
			if (n < 4) {
				throw new System.IO.IOException(JGitText.Get().unableToReadFullInt);
			}
			return NB.DecodeInt32(buffer, 0);
		}

		internal virtual byte ReadByte(InputStream @in) {
			int n = @in.ReadNBytes(buffer, 0, 1);
			if (n != 1) {
				throw new System.IO.IOException(JGitText.Get().cannotReadByte);
			}
			return buffer[0];
		}
	}

	internal class EmptyPackObjectSizeIndex : IPackObjectSizeIndex {
		internal readonly int threshold;

		internal EmptyPackObjectSizeIndex(int threshold) {
			this.threshold = threshold;
		}

		public virtual long GetSize(int idxOffset) {
			return -1;
		}

		public virtual long ObjectCount => 0;

		public virtual int Threshold => threshold;
	}
}
