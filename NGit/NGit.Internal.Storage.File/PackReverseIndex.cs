/*
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using ObjectId = NGit.ObjectId;

/*
 * <p>
 * Reverse index for forward pack index. Provides operations based on offset
 * instead of object id. Such offset-based reverse lookups are performed in
 * O(log n) time.
 * </p>
 *
 * @see PackIndex
 * @see Pack
 */
public interface PackReverseIndex {
	/*
	 * Magic bytes that uniquely identify git reverse index files.
	 */
	public static readonly byte[] MAGIC = new byte[] { unchecked((byte)('R')), unchecked((byte)('I')), unchecked((byte)('D')), unchecked((byte)('X')) };

	/*
	 * The first reverse index file version.
	 */
	public const int VERSION_1 = 1;

	/*
	 * Verify that the pack checksum found in the reverse index matches that
	 * from the pack file.
	 *
	 * @param packFilePath
	 *            the path to display in event of a mismatch
	 * @throws PackMismatchException
	 *             if the checksums do not match
	 */
	void VerifyPackChecksum(string packFilePath);

	/*
	 * Search for object id with the specified start offset in this pack
	 * (reverse) index.
	 *
	 * @param offset
	 *            start offset of object to find.
	 * @return object id for this offset, or null if no object was found.
	 */
	ObjectId FindObject(long offset);

	/*
	 * Search for the next offset to the specified offset in this pack (reverse)
	 * index.
	 *
	 * @param offset
	 *            start offset of previous object (must be valid-existing
	 *            offset).
	 * @param maxOffset
	 *            maximum offset in a pack (returned when there is no next
	 *            offset).
	 * @return offset of the next object in a pack or maxOffset if provided
	 *         offset was the last one.
	 * @throws org.eclipse.jgit.errors.CorruptObjectException
	 *             when there is no object with the provided offset.
	 */
	long FindNextOffset(long offset, long maxOffset);

	/*
	 * Find the position in the reverse index of the object at the given pack
	 * offset.
	 *
	 * @param offset
	 *            the pack offset of the object
	 * @return the position in the reverse index of the object
	 */
	int FindPosition(long offset);

	/*
	 * Find the object that is in the given position in the reverse index.
	 *
	 * @param nthPosition
	 *            the position of the object in the reverse index
	 * @return the object in that position
	 */
	ObjectId FindObjectByPosition(int nthPosition);
}
