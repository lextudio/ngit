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
using AnyObjectId = NGit.AnyObjectId;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using SilentFileInputStream = NGit.Util.Io.SilentFileInputStream;

/// <summary>
/// Logical representation of the bitmap data stored in the pack index.
/// <see cref="ObjectId"/>s are encoded as a single integer in the
/// range [0, <see cref="IPackBitmapIndex.GetObjectCount"/>). Compressed bitmaps are available at
/// certain <c>ObjectId</c>s, which represent all of the objects reachable from
/// that <c>ObjectId</c> (include the <c>ObjectId</c> itself). The meaning of
/// the positions in the bitmaps can be decoded using <see cref="IPackBitmapIndex.GetObject"/> and
/// <see cref="IPackBitmapIndex.OfObjectType"/>. Furthermore,
/// <see cref="IPackBitmapIndex.FindPosition"/> can be used to build other bitmaps that a
/// compatible with the encoded bitmaps available from the index.
/// </summary>
[Sharpen.JavaName("PackBitmapIndex")]
public interface IPackBitmapIndex {
	/// <summary>Flag bit denoting the bitmap should be reused during index creation.</summary>
	[Sharpen.JavaName("FLAG_REUSE")] public const int FlagReuse = 1;

	/// <summary>Read an existing pack bitmap index file from a buffered stream.</summary>
	/// <param name="idxFile">existing pack .bitmap to read.</param>
	/// <param name="packIndex">the pack index for the corresponding pack file.</param>
	/// <param name="reverseIndex">the pack reverse index for the corresponding pack file.</param>
	/// <returns>a copy of the index in-memory.</returns>
	/// <exception cref="System.IO.IOException">the stream cannot be read.</exception>
	/// <exception cref="CorruptObjectException">the stream does not contain a valid pack bitmap index.</exception>
	/// <remarks>
	/// The format of the file will be automatically detected and a proper access
	/// implementation for that format will be constructed and returned to the
	/// caller. The file may or may not be held open by the returned instance.
	/// </remarks>
	public static IPackBitmapIndex Open(File idxFile, IPackIndex packIndex, IPackReverseIndex reverseIndex) {
		using (SilentFileInputStream fd = new SilentFileInputStream(idxFile))
		{
			try {
				return IPackBitmapIndex.Read(fd, packIndex, reverseIndex);
			}
			catch (System.IO.IOException ioe) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unreadablePackIndex, idxFile.GetAbsolutePath()), ioe);
			}
		}
	}

	/// <summary>Read an existing pack bitmap index file from a buffered stream.</summary>
	/// <param name="fd">
	/// stream to read the bitmap index file from. The stream must be
	///            buffered as some small IOs are performed against the stream.
	///            The caller is responsible for closing the stream.
	/// </param>
	/// <param name="packIndex">the pack index for the corresponding pack file.</param>
	/// <param name="reverseIndex">the pack reverse index for the corresponding pack file.</param>
	/// <returns>a copy of the index in-memory.</returns>
	/// <exception cref="System.IO.IOException">the stream cannot be read.</exception>
	/// <exception cref="CorruptObjectException">the stream does not contain a valid pack bitmap index.</exception>
	/// <remarks>
	/// The format of the file will be automatically detected and a proper access
	/// implementation for that format will be constructed and returned to the
	/// caller. The file may or may not be held open by the returned instance.
	/// </remarks>
	public static IPackBitmapIndex Read(InputStream fd, IPackIndex packIndex, IPackReverseIndex reverseIndex) {
		return new PackBitmapIndexV1(fd, packIndex, reverseIndex);
	}

	/// <summary>Read an existing pack bitmap index file from a buffered stream.</summary>
	/// <param name="fd">
	/// stream to read the bitmap index file from. The stream must be
	///            buffered as some small IOs are performed against the stream.
	///            The caller is responsible for closing the stream.
	/// </param>
	/// <param name="packIndexSupplier">the supplier for pack index for the corresponding pack file.</param>
	/// <param name="reverseIndexSupplier">
	/// the supplier for pack reverse index for the corresponding pack
	///            file.
	/// </param>
	/// <param name="loadParallelRevIndex">whether reverse index should be loaded in parallel</param>
	/// <returns>a copy of the index in-memory.</returns>
	/// <exception cref="System.IO.IOException">the stream cannot be read.</exception>
	/// <exception cref="CorruptObjectException">the stream does not contain a valid pack bitmap index.</exception>
	/// <remarks>
	/// The format of the file will be automatically detected and a proper access
	/// implementation for that format will be constructed and returned to the
	/// caller. The file may or may not be held open by the returned instance.
	/// </remarks>
	public static IPackBitmapIndex Read(InputStream fd, IPackBitmapIndex.ISupplierWithIOException<IPackIndex> packIndexSupplier, IPackBitmapIndex.ISupplierWithIOException<IPackReverseIndex> reverseIndexSupplier, bool loadParallelRevIndex) {
		return new PackBitmapIndexV1(fd, packIndexSupplier, reverseIndexSupplier, loadParallelRevIndex);
	}

	/// <summary>Footer checksum applied on the bottom of the pack file.</summary>
	/// <value>checksum as a byte array</value>
	byte[] PackChecksum => null;

	/// <summary>Finds the position in the bitmap of the object.</summary>
	/// <param name="objectId">the id for which the bitmap position will be found.</param>
	/// <returns>the bitmap id or -1 if the object was not found.</returns>
	int FindPosition(AnyObjectId objectId);

	/// <summary>Get the object at the bitmap position.</summary>
	/// <param name="position">
	/// the offset in the bitmap which corresponds to an object of
	///            interest. This position is the same as the order of the object
	///            in the <see cref="PackFile"/>.
	/// </param>
	/// <returns>the ObjectId.</returns>
	/// <exception cref="System.ArgumentException">when the item is not found.</exception>
	ObjectId GetObject(int position);

	/// <summary>
	/// Returns a bitmap containing positions for objects that have the given Git
	/// type.
	/// </summary>
	/// <param name="bitmap">the object bitmap.</param>
	/// <param name="type">the Git type.</param>
	/// <returns>the object bitmap with only objects of the Git type.</returns>
	EWAHCompressedBitmap OfObjectType(EWAHCompressedBitmap bitmap, int type);

	/// <summary>Returns the previously constructed bitmap for the object.</summary>
	/// <param name="objectId">the id for which the bitmap will be found.</param>
	/// <returns>the bitmap or null if the object was not found.</returns>
	EWAHCompressedBitmap GetBitmap(AnyObjectId objectId);

	/// <summary>
	/// Obtain the total number of objects described by this index.
	/// <c>getObjectCount() - 1</c> is the largest bit that will be set in a
	/// bitmap.
	/// </summary>
	/// <returns>
	/// number of objects in this index, and likewise in the associated
	///         pack that this index was generated from.
	/// </returns>
	int GetObjectCount();

	/// <summary>Returns the number of bitmaps in this bitmap index.</summary>
	/// <returns>the number of bitmaps in this bitmap index.</returns>
	int GetBitmapCount();

	/// <summary>
	/// Returns the number of bitmaps in this bitmap index ready to use, not
	/// XOR'ed against other entries.
	/// </summary>
	/// <value>the number of bitmaps in this bitmap index ready to use.</value>
	int BaseBitmapCount { get; }

	/// <summary>
	/// Current size in bytes of all base bitmaps in the index.
	///
	/// Resolving xors for bitmaps can affect this size.
	/// </summary>
	/// <value>Current size (in bytes) of all base bitmaps in this index.</value>
	long BaseBitmapSizeInBytes { get; }

	/// <summary>
	/// Returns the number of bitmaps in this bitmap index XOR'ed against other
	/// entries.
	/// </summary>
	/// <value>
	/// the number of bitmaps in this bitmap index represented as XOR
	///         masks.
	/// </value>
	int XorBitmapCount { get; }

	/// <summary>
	/// Current size in bytes of all XOR'ed bitmaps in the index.
	///
	/// Resolving xors for bitmaps can affect this size.
	/// </summary>
	/// <value>Current size (in bytes) of all xor bitmaps in this index.</value>
	long XorBitmapSizeInBytes { get; }

	/// <summary>Supplier that propagates IOException.</summary>
	/// <typeparam name="T">
	/// the return type which is expected from <see cref="IPackBitmapIndex.ISupplierWithIOException{T}.Get"/>
	/// </typeparam>
	[Sharpen.JavaName("SupplierWithIOException")]
	public interface ISupplierWithIOException<out T> {
		/// <summary>Get result.</summary>
		/// <returns>result</returns>
		/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
		T Get();
	}

	public sealed class SupplierWithIOExceptionLambda<T>(System.Func<T> body) : ISupplierWithIOException<T> {
		public T Get() {
			return body();
		}
	}
}
