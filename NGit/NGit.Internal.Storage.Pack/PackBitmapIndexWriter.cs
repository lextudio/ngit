/*
 * Copyright (C) 2024, Google Inc.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;
using PackBitmapIndexBuilder = NGit.Internal.Storage.File.PackBitmapIndexBuilder;

/// <summary>
/// Represents a function that accepts a collection of bitmaps and write them
/// into storage.
/// </summary>
[Sharpen.JavaName("PackBitmapIndexWriter")]
public interface IPackBitmapIndexWriter {
	/// <param name="bitmaps">list of bitmaps to be written to a bitmap index</param>
	/// <param name="packChecksum">checksum of the pack that the bitmap index refers to</param>
	/// <exception cref="System.IO.IOException">thrown in case of IO errors while writing the bitmap index</exception>
	void Write(PackBitmapIndexBuilder bitmaps, byte[] packChecksum);
}

public sealed class PackBitmapIndexWriterLambda(System.Action<PackBitmapIndexBuilder, byte[]> body) : IPackBitmapIndexWriter {
	public void Write(PackBitmapIndexBuilder a0, byte[] a1) {
		body(a0, a1);
	}
}
