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

/// <summary>
/// Index of object sizes in a pack
///
/// It is not guaranteed that the implementation contains the sizes of all
/// objects (e.g. it could store only objects over certain threshold).
/// </summary>
[Sharpen.JavaName("PackObjectSizeIndex")]
public interface IPackObjectSizeIndex {
	/// <summary>Returns the inflated size of the object.</summary>
	/// <param name="idxOffset">position in the pack (as returned from PackIndex)</param>
	/// <returns>size of the object, -1 if not found in the index.</returns>
	long GetSize(int idxOffset);

	/// <summary>Number of objects in the index</summary>
	/// <value>number of objects in the index</value>
	long ObjectCount { get; }

	/// <summary>
	/// Minimal size of an object to be included in this index
	///
	/// Cut-off value used at generation time to decide what objects to index.
	/// </summary>
	/// <value>size in bytes</value>
	int Threshold { get; }
}
