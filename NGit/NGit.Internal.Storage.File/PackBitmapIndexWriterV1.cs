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
using Constants = NGit.Constants;
using IPackBitmapIndexWriter = NGit.Internal.Storage.Pack.IPackBitmapIndexWriter;
using JGitText = NGit.Internal.JGitText;

/// <summary>Creates the version 1 pack bitmap index files.</summary>
/// <seealso cref="PackBitmapIndexV1"/>
public class PackBitmapIndexWriterV1 : IPackBitmapIndexWriter {
	private readonly DigestOutputStream @out;

	private readonly DataOutput dataOutput;

	/// <summary>Creates the version 1 pack bitmap index files.</summary>
	/// <param name="dst">the output stream to which the index will be written.</param>
	public PackBitmapIndexWriterV1(OutputStream dst) {
		@out = new DigestOutputStream(dst is BufferedOutputStream ? dst : new BufferedOutputStream(dst), Constants.NewMessageDigest());
		dataOutput = new SimpleDataOutput(@out);
	}

	/// <summary>Write all object entries to the index stream.</summary>
	/// <param name="bitmaps">the index data for the bitmaps</param>
	/// <param name="packDataChecksum">
	/// checksum signature of the entire pack data content. This is
	///            traditionally the last 20 bytes of the pack file's own stream.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// an error occurred while writing to the output stream, or this
	///             index format cannot store the object data supplied.
	/// </exception>
	/// <remarks>
	/// After writing the stream passed to the factory is flushed but remains
	/// open. Callers are always responsible for closing the output stream.
	/// </remarks>
	public virtual void Write(PackBitmapIndexBuilder bitmaps, byte[] packDataChecksum) {
		if (bitmaps == null || packDataChecksum.Length != 20) {
			throw new System.InvalidOperationException();
		}
		WriteHeader(bitmaps.Options, bitmaps.GetBitmapCount(), packDataChecksum);
		WriteBody(bitmaps);
		WriteFooter();
		@out.Flush();
	}

	private void WriteHeader(int options, int bitmapCount, byte[] packDataChecksum) {
		@out.Write(PackBitmapIndexV1.Magic);
		dataOutput.WriteShort(1);
		dataOutput.WriteShort(options);
		dataOutput.WriteInt(bitmapCount);
		@out.Write(packDataChecksum);
	}

	private void WriteBody(PackBitmapIndexBuilder bitmaps) {
		WriteBitmap(bitmaps.Commits);
		WriteBitmap(bitmaps.Trees);
		WriteBitmap(bitmaps.Blobs);
		WriteBitmap(bitmaps.Tags);
		WriteBitmaps(bitmaps);
	}

	private void WriteBitmap(EWAHCompressedBitmap bitmap) {
		bitmap.Serialize(dataOutput);
	}

	private void WriteBitmaps(PackBitmapIndexBuilder bitmaps) {
		int bitmapCount = 0;
		foreach (PackBitmapIndexBuilder.StoredEntry entry in bitmaps.GetCompressedBitmaps()) {
			WriteBitmapEntry(entry);
			bitmapCount++;
		}
		int expectedBitmapCount = bitmaps.GetBitmapCount();
		if (expectedBitmapCount != bitmapCount) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().expectedGot, Strings.ValueOf(expectedBitmapCount), Strings.ValueOf(bitmapCount)));
		}
	}

	private void WriteBitmapEntry(PackBitmapIndexBuilder.StoredEntry entry) {
		// Write object, XOR offset, and bitmap
		dataOutput.WriteInt((int)entry.IdxPosition);
		@out.Write(entry.XorOffset);
		@out.Write(entry.Flags);
		WriteBitmap(entry.Bitmap);
	}

	private void WriteFooter() {
		@out.On(false);
		@out.Write(@out.GetMessageDigest().Digest());
	}
}
