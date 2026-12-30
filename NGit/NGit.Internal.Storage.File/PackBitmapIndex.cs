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
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using SilentFileInputStream = NGit.Util.Io.SilentFileInputStream;

/*
 * Logical representation of the bitmap data stored in the pack index.
 * {@link org.eclipse.jgit.lib.ObjectId}s are encoded as a single integer in the
 * range [0, {@link #getObjectCount()}). Compressed bitmaps are available at
 * certain {@code ObjectId}s, which represent all of the objects reachable from
 * that {@code ObjectId} (include the {@code ObjectId} itself). The meaning of
 * the positions in the bitmaps can be decoded using {@link #getObject(int)} and
 * {@link #ofObjectType(EWAHCompressedBitmap, int)}. Furthermore,
 * {@link #findPosition(AnyObjectId)} can be used to build other bitmaps that a
 * compatible with the encoded bitmaps available from the index.
 */
public interface PackBitmapIndex {
	/* Flag bit denoting the bitmap should be reused during index creation. */
	public const int FLAG_REUSE = 1;

	/*
	 * Read an existing pack bitmap index file from a buffered stream.
	 * <p>
	 * The format of the file will be automatically detected and a proper access
	 * implementation for that format will be constructed and returned to the
	 * caller. The file may or may not be held open by the returned instance.
	 *
	 * @param idxFile
	 *            existing pack .bitmap to read.
	 * @param packIndex
	 *            the pack index for the corresponding pack file.
	 * @param reverseIndex
	 *            the pack reverse index for the corresponding pack file.
	 * @return a copy of the index in-memory.
	 * @throws java.io.IOException
	 *             the stream cannot be read.
	 * @throws CorruptObjectException
	 *             the stream does not contain a valid pack bitmap index.
	 */
	public static PackBitmapIndex Open(File idxFile, PackIndex packIndex, PackReverseIndex reverseIndex) {
		using (SilentFileInputStream fd = new SilentFileInputStream(idxFile))
		{
			try {
				return PackBitmapIndex.Read(fd, packIndex, reverseIndex);
			}
			catch (System.IO.IOException ioe) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unreadablePackIndex, idxFile.GetAbsolutePath()), ioe);
			}
		}
	}

	/*
	 * Read an existing pack bitmap index file from a buffered stream.
	 * <p>
	 * The format of the file will be automatically detected and a proper access
	 * implementation for that format will be constructed and returned to the
	 * caller. The file may or may not be held open by the returned instance.
	 *
	 * @param fd
	 *            stream to read the bitmap index file from. The stream must be
	 *            buffered as some small IOs are performed against the stream.
	 *            The caller is responsible for closing the stream.
	 * @param packIndex
	 *            the pack index for the corresponding pack file.
	 * @param reverseIndex
	 *            the pack reverse index for the corresponding pack file.
	 * @return a copy of the index in-memory.
	 * @throws java.io.IOException
	 *             the stream cannot be read.
	 * @throws CorruptObjectException
	 *             the stream does not contain a valid pack bitmap index.
	 */
	public static PackBitmapIndex Read(InputStream fd, PackIndex packIndex, PackReverseIndex reverseIndex) {
		return new PackBitmapIndexV1(fd, packIndex, reverseIndex);
	}

	/*
	 * Read an existing pack bitmap index file from a buffered stream.
	 * <p>
	 * The format of the file will be automatically detected and a proper access
	 * implementation for that format will be constructed and returned to the
	 * caller. The file may or may not be held open by the returned instance.
	 *
	 * @param fd
	 *            stream to read the bitmap index file from. The stream must be
	 *            buffered as some small IOs are performed against the stream.
	 *            The caller is responsible for closing the stream.
	 * @param packIndexSupplier
	 *            the supplier for pack index for the corresponding pack file.
	 * @param reverseIndexSupplier
	 *            the supplier for pack reverse index for the corresponding pack
	 *            file.
	 * @param loadParallelRevIndex
	 *            whether reverse index should be loaded in parallel
	 * @return a copy of the index in-memory.
	 * @throws java.io.IOException
	 *             the stream cannot be read.
	 * @throws CorruptObjectException
	 *             the stream does not contain a valid pack bitmap index.
	 */
	public static PackBitmapIndex Read(InputStream fd, PackBitmapIndex.SupplierWithIOException<PackIndex> packIndexSupplier, PackBitmapIndex.SupplierWithIOException<PackReverseIndex> reverseIndexSupplier, bool loadParallelRevIndex) {
		return new PackBitmapIndexV1(fd, packIndexSupplier, reverseIndexSupplier, loadParallelRevIndex);
	}

	/*
	 * Footer checksum applied on the bottom of the pack file.
	 *
	 * @return checksum as a byte array
	 */
	byte[] GetPackChecksum() {
		return null;
	}

	/*
	 * Finds the position in the bitmap of the object.
	 *
	 * @param objectId
	 *            the id for which the bitmap position will be found.
	 * @return the bitmap id or -1 if the object was not found.
	 */
	int FindPosition(AnyObjectId objectId);

	/*
	 * Get the object at the bitmap position.
	 *
	 * @param position
	 *            the offset in the bitmap which corresponds to an object of
	 *            interest. This position is the same as the order of the object
	 *            in the {@link PackFile}.
	 * @return the ObjectId.
	 * @throws java.lang.IllegalArgumentException
	 *             when the item is not found.
	 */
	ObjectId GetObject(int position);

	/*
	 * Returns a bitmap containing positions for objects that have the given Git
	 * type.
	 *
	 * @param bitmap
	 *            the object bitmap.
	 * @param type
	 *            the Git type.
	 * @return the object bitmap with only objects of the Git type.
	 */
	EWAHCompressedBitmap OfObjectType(EWAHCompressedBitmap bitmap, int type);

	/*
	 * Returns the previously constructed bitmap for the object.
	 *
	 * @param objectId
	 *            the id for which the bitmap will be found.
	 * @return the bitmap or null if the object was not found.
	 */
	EWAHCompressedBitmap GetBitmap(AnyObjectId objectId);

	/*
	 * Obtain the total number of objects described by this index.
	 * {@code getObjectCount() - 1} is the largest bit that will be set in a
	 * bitmap.
	 *
	 * @return number of objects in this index, and likewise in the associated
	 *         pack that this index was generated from.
	 */
	int GetObjectCount();

	/*
	 * Returns the number of bitmaps in this bitmap index.
	 *
	 * @return the number of bitmaps in this bitmap index.
	 */
	int GetBitmapCount();

	/*
	 * Returns the number of bitmaps in this bitmap index ready to use, not
	 * XOR'ed against other entries.
	 *
	 * @return the number of bitmaps in this bitmap index ready to use.
	 */
	int GetBaseBitmapCount();

	/*
	 * Current size in bytes of all base bitmaps in the index.
	 *
	 * Resolving xors for bitmaps can affect this size.
	 *
	 * @return Current size (in bytes) of all base bitmaps in this index.
	 */
	long GetBaseBitmapSizeInBytes();

	/*
	 * Returns the number of bitmaps in this bitmap index XOR'ed against other
	 * entries.
	 *
	 * @return the number of bitmaps in this bitmap index represented as XOR
	 *         masks.
	 */
	int GetXorBitmapCount();

	/*
	 * Current size in bytes of all XOR'ed bitmaps in the index.
	 *
	 * Resolving xors for bitmaps can affect this size.
	 *
	 * @return Current size (in bytes) of all xor bitmaps in this index.
	 */
	long GetXorBitmapSizeInBytes();

	/*
	 * Supplier that propagates IOException.
	 *
	 * @param <T>
	 *            the return type which is expected from {@link #get()}
	 */
	public interface SupplierWithIOException<out T> {
		/*
		 * Get result.
		 *
		 * @see Supplier#get()
		 *
		 * @return result
		 * @throws IOException
		 *             if an IO error occurred
		 */
		T Get();
	}

	public sealed class SupplierWithIOExceptionLambda<T>(System.Func<T> body) : SupplierWithIOException<T> {
		public T Get() {
			return body();
		}
	}
}
