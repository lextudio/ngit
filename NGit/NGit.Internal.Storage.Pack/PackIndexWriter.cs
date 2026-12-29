/*
 * Copyright (C) 2024, Google LLC.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;
using PackedObjectInfo = NGit.Transport.PackedObjectInfo;

/*
 * Represents a function that accepts a collection of objects to write into a
 * primary pack index storage format.
 */
public interface PackIndexWriter {
	/*
	 * Write all object entries to the index stream.
	 *
	 * @param toStore
	 *            sorted list of objects to store in the index. The caller must
	 *            have previously sorted the list using
	 *            {@link org.eclipse.jgit.transport.PackedObjectInfo}'s native
	 *            {@link java.lang.Comparable} implementation.
	 * @param packDataChecksum
	 *            checksum signature of the entire pack data content. This is
	 *            traditionally the last 20 bytes of the pack file's own stream.
	 * @throws java.io.IOException
	 *             an error occurred while writing to the output stream, or the
	 *             underlying format cannot store the object data supplied.
	 */
	void Write<T0_>(List<T0_> toStore, byte[] packDataChecksum) where T0_ : PackedObjectInfo;
}

public sealed class PackIndexWriterLambda(System.Action<List<PackedObjectInfo>, byte[]> body) : PackIndexWriter {
	public void Write<T0_>(List<T0_> a0, byte[] a1) where T0_ : PackedObjectInfo {
		body(Collections.ListOf<PackedObjectInfo>(a0), a1);
	}
}
