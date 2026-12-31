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
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using ObjectId = NGit.ObjectId;
using PackMismatchException = NGit.Errors.PackMismatchException;

/// <summary>
/// Reverse index for forward pack index. Provides operations based on offset
/// instead of object id. Such offset-based reverse lookups are performed in
/// O(log n) time.
/// </summary>
/// <seealso cref="IPackIndex"/>
/// <seealso cref="Pack"/>
[Sharpen.JavaName("PackReverseIndex")]
public interface IPackReverseIndex {
	/// <summary>Magic bytes that uniquely identify git reverse index files.</summary>
	[Sharpen.JavaName("MAGIC")] public static readonly byte[] Magic = new byte[] { unchecked((byte)('R')), unchecked((byte)('I')), unchecked((byte)('D')), unchecked((byte)('X')) };

	/// <summary>The first reverse index file version.</summary>
	[Sharpen.JavaName("VERSION_1")] public const int Version1 = 1;

	/// <summary>
	/// Verify that the pack checksum found in the reverse index matches that
	/// from the pack file.
	/// </summary>
	/// <param name="packFilePath">the path to display in event of a mismatch</param>
	/// <exception cref="PackMismatchException">if the checksums do not match</exception>
	void VerifyPackChecksum(string packFilePath);

	/// <summary>
	/// Search for object id with the specified start offset in this pack
	/// (reverse) index.
	/// </summary>
	/// <param name="offset">start offset of object to find.</param>
	/// <returns>object id for this offset, or null if no object was found.</returns>
	ObjectId FindObject(long offset);

	/// <summary>
	/// Search for the next offset to the specified offset in this pack (reverse)
	/// index.
	/// </summary>
	/// <param name="offset">
	/// start offset of previous object (must be valid-existing
	///            offset).
	/// </param>
	/// <param name="maxOffset">
	/// maximum offset in a pack (returned when there is no next
	///            offset).
	/// </param>
	/// <returns>
	/// offset of the next object in a pack or maxOffset if provided
	///         offset was the last one.
	/// </returns>
	/// <exception cref="CorruptObjectException">when there is no object with the provided offset.</exception>
	long FindNextOffset(long offset, long maxOffset);

	/// <summary>
	/// Find the position in the reverse index of the object at the given pack
	/// offset.
	/// </summary>
	/// <param name="offset">the pack offset of the object</param>
	/// <returns>the position in the reverse index of the object</returns>
	int FindPosition(long offset);

	/// <summary>Find the object that is in the given position in the reverse index.</summary>
	/// <param name="nthPosition">the position of the object in the reverse index</param>
	/// <returns>the object in that position</returns>
	ObjectId FindObjectByPosition(int nthPosition);
}
