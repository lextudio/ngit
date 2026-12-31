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
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using NB = NGit.Util.NB;
using PackedObjectInfo = NGit.Transport.PackedObjectInfo;

/// <summary>Write an object index in the output stream</summary>
public abstract class PackObjectSizeIndexWriter {
	[Sharpen.JavaName("MAX_24BITS_UINT")] private const int Max24bitsUint = 0xffffff;

	internal sealed class PackObjectSizeIndexWriter_1 : PackObjectSizeIndexWriter {
		internal PackObjectSizeIndexWriter_1() {
		}

		public override void Write<T0_>(List<T0_> objs) {
			// Do nothing
		}
	}

	[Sharpen.JavaName("NULL_WRITER")] private static readonly PackObjectSizeIndexWriter NullWriter = new PackObjectSizeIndexWriter_1();

	/// <summary>Magic constant for the object size index file</summary>
	[Sharpen.JavaName("HEADER")] protected internal static readonly byte[] Header = new byte[] { unchecked((byte)(-1)), unchecked((byte)('s')), unchecked((byte)('i')), unchecked((byte)('z')) };

	/// <summary>Returns a writer for the latest index version</summary>
	/// <param name="os">Output stream where to write the index</param>
	/// <param name="minSize">
	/// objects strictly smaller than this size won't be added to the
	///            index. Negative size won't write AT ALL. Other sizes could write
	///            an empty index.
	/// </param>
	/// <returns>the index writer</returns>
	public static PackObjectSizeIndexWriter CreateWriter(OutputStream os, int minSize) {
		if (minSize < 0) {
			return NullWriter;
		}
		return new PackObjectSizeIndexWriter.PackObjectSizeWriterV1(os, minSize);
	}

	/// <summary>Add the objects to the index</summary>
	/// <param name="objs">
	/// objects in the pack, in sha1 order. Their position in the list
	///            matches their position in the primary index.
	/// </param>
	/// <exception cref="System.IO.IOException">problem writing to the stream</exception>
	public abstract void Write<T0_>(List<T0_> objs) where T0_ : PackedObjectInfo;

	/// <summary>
	/// Object size index v1.
	///
	/// Store position (in the main index) to size as parallel arrays.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Positions in the main index fit well in unsigned 24 bits (16M) for most
	/// repositories, but some outliers have even more objects, so we need to
	/// store also 32 bits positions.
	///
	/// </para><para>
	/// Sizes are stored as a first array parallel to positions. If a size
	/// doesn't fit in an element of that array, then we encode there a position
	/// on the next-size array. This "overflow" array doesn't have entries for
	/// all positions.
	///
	/// <code>
	///      positions       [10, 500, 1000, 1001]
	///      sizes (32bits)  [15MB, -1, 6MB, -2]
	///                          ___/  ______/
	///                        /     /
	///      sizes (64 bits) [3GB, 6GB]
	/// </code>
	///
	/// </para><para>
	/// For sizes we use 32 bits as the first level and 64 for the rare objects
	/// over 2GB.
	///
	/// </para><para>
	/// A 24/32/64 bits hierarchy of arrays saves space if we have a lot of small
	/// objects, but wastes space if we have only big ones. The min size to index
	/// is controlled by conf and in principle we want to index only rather big
	/// objects (e.g. &gt; 10MB). We could support more dynamics read/write of sizes
	/// (e.g. 24 only if the threshold will include many of those objects) but it
	/// complicates a lot code and spec. If needed it could go for a v2 of the
	/// protocol.
	///
	/// </para><para>
	/// Format:
	/// </para><list type="bullet">
	/// <item><description>A header with the magic number (4 bytes)
	/// </description></item><item><description>The index version (1 byte)
	/// </description></item><item><description>The minimum object size (4 bytes)
	/// </description></item><item><description>Total count of objects indexed (C, 4 bytes)
	/// </description></item></list>
	/// (if count == 0, stop here)
	/// <para>
	/// Blocks of
	/// </para><list type="bullet">
	/// <item><description>Size per entry in bits (1 byte, either 24 (0x18) or 32 (0x20))
	/// </description></item><item><description>Count of entries (4 bytes) (c, as a signed int)
	/// </description></item><item><description>positions encoded in s bytes each (i.e s*c bytes)
	///
	/// </description></item><item><description>0 (as a "size-per-entry = 0", marking end of the section)
	///
	/// </description></item><item><description>32 bit sizes (C * 4 bytes). Negative size means
	/// nextLevel[abs(size)-1]
	/// </description></item><item><description>Count of 64 bit sizes (s64) (or 0 if no more indirections)
	/// </description></item><item><description>64 bit sizes (s64 * 8 bytes)
	/// </description></item><item><description>0 (end)
	/// </description></item></list>
	/// </remarks>
	internal class PackObjectSizeWriterV1 : PackObjectSizeIndexWriter {
		internal readonly OutputStream os;

		internal readonly int minObjSize;

		internal readonly byte[] intBuffer = new byte[4];

		internal PackObjectSizeWriterV1(OutputStream os, int minSize) {
			this.os = new BufferedOutputStream(os);
			this.minObjSize = minSize;
		}

		public override void Write<T0_>(List<T0_> allObjects) {
			os.Write(Header);
			WriteUInt8(1);
			// Version
			WriteInt32(minObjSize);
			PackObjectSizeIndexWriter.PackObjectSizeWriterV1.PackedObjectStats stats = CountIndexableObjects(allObjects);
			int[] indexablePositions = FindIndexablePositions(allObjects, stats.indexableObjs);
			WriteInt32(indexablePositions.Length);
			// Total # of objects
			if (indexablePositions.Length == 0) {
				os.Flush();
				return;
			}
			// Positions that fit in 3 bytes
			if (stats.pos24Bits > 0) {
				WriteUInt8(24);
				WriteInt32(stats.pos24Bits);
				ApplyToRange(indexablePositions, 0, stats.pos24Bits, new PackObjectSizeIndexWriter.PackObjectSizeWriterV1.IntEncoderLambda((a0_) => this.WriteInt24(a0_)));
			}
			// Positions that fit in 4 bytes
			// We only use 31 bits due to sign,
			// but that covers 2 billion objs
			if (stats.pos31Bits > 0) {
				WriteUInt8(32);
				WriteInt32(stats.pos31Bits);
				ApplyToRange(indexablePositions, stats.pos24Bits, stats.pos24Bits + stats.pos31Bits, new PackObjectSizeIndexWriter.PackObjectSizeWriterV1.IntEncoderLambda((a0_) => this.WriteInt32(a0_)));
			}
			WriteUInt8(0);
			WriteSizes(allObjects, indexablePositions, stats.sizeOver2GB);
			os.Flush();
		}

		internal void WriteUInt8(int i) {
			if (i > 255) {
				throw new System.InvalidOperationException(JGitText.Get().numberDoesntFit);
			}
			NB.EncodeInt32(intBuffer, 0, i);
			os.Write(intBuffer, 3, 1);
		}

		internal void WriteInt24(int i) {
			NB.EncodeInt24(intBuffer, 1, i);
			os.Write(intBuffer, 1, 3);
		}

		internal void WriteInt32(int i) {
			NB.EncodeInt32(intBuffer, 0, i);
			os.Write(intBuffer);
		}

		internal void WriteSizes<T0_>(List<T0_> allObjects, int[] indexablePositions, int objsBiggerThan2Gb) where T0_ : PackedObjectInfo {
			if (indexablePositions.Length == 0) {
				WriteInt32(0);
				return;
			}
			byte[] sizes64bits = new byte[8 * objsBiggerThan2Gb];
			int s64 = 0;
			for (int i = 0; i < indexablePositions.Length; i++) {
				PackedObjectInfo info = allObjects.Get(indexablePositions[i]);
				if (info.FullSize < Integer.MAX_VALUE) {
					WriteInt32((int)info.FullSize);
				}
				else {
					// Size needs more than 32 bits. Store -1 * offset in the
					// next table as size.
					WriteInt32(-1 * (s64 + 1));
					NB.EncodeInt64(sizes64bits, s64 * 8, info.FullSize);
					s64++;
				}
			}
			if (objsBiggerThan2Gb > 0) {
				WriteInt32(objsBiggerThan2Gb);
				os.Write(sizes64bits);
			}
			WriteInt32(0);
		}

		internal int[] FindIndexablePositions<T0_>(List<T0_> allObjects, int indexableObjs) where T0_ : PackedObjectInfo {
			int[] positions = new int[indexableObjs];
			int positionIdx = 0;
			for (int i = 0; i < allObjects.Size(); i++) {
				PackedObjectInfo o = allObjects.Get(i);
				if (!ShouldIndex(o)) {
					continue;
				}
				positions[positionIdx++] = i;
			}
			return positions;
		}

		internal PackObjectSizeIndexWriter.PackObjectSizeWriterV1.PackedObjectStats CountIndexableObjects<T0_>(List<T0_> objs) where T0_ : PackedObjectInfo {
			PackObjectSizeIndexWriter.PackObjectSizeWriterV1.PackedObjectStats stats = new PackObjectSizeIndexWriter.PackObjectSizeWriterV1.PackedObjectStats();
			for (int i = 0; i < objs.Size(); i++) {
				PackedObjectInfo o = objs.Get(i);
				if (!ShouldIndex(o)) {
					continue;
				}
				stats.indexableObjs++;
				if (o.FullSize > Integer.MAX_VALUE) {
					stats.sizeOver2GB++;
				}
				if (i <= Max24bitsUint) {
					stats.pos24Bits++;
				}
				else {
					stats.pos31Bits++;
					// i is a positive int, cannot be bigger than this
				}
			}
			return stats;
		}

		internal bool ShouldIndex(PackedObjectInfo o) {
			return (o.Type == Constants.ObjBlob) && (o.FullSize >= minObjSize);
		}

		internal class PackedObjectStats {
			internal int indexableObjs;

			internal int pos24Bits;

			internal int pos31Bits;

			internal int sizeOver2GB;
		}

		[Sharpen.JavaName("IntEncoder")]
		internal interface IIntEncoder {
			void Encode(int i);
		}

		internal sealed class IntEncoderLambda(System.Action<int> body) : IIntEncoder {
			public void Encode(int a0) {
				body(a0);
			}
		}

		internal static void ApplyToRange(int[] allPositions, int start, int end, PackObjectSizeIndexWriter.PackObjectSizeWriterV1.IIntEncoder encoder) {
			for (int i = start; i < end; i++) {
				encoder.Encode(allPositions[i]);
			}
		}
	}
}
