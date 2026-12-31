/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Reftable;

using Sharpen;

/// <summary>
/// Thrown if <see cref="ReftableWriter"/>
/// cannot fit a reference.
/// </summary>
public class BlockSizeTooSmallException : System.IO.IOException {
	private readonly int minBlockSize;

	internal BlockSizeTooSmallException(int b) {
		minBlockSize = b;
	}

	/// <summary>Get minimum block size in bytes reftable requires to write a ref.</summary>
	/// <value>minimum block size in bytes reftable requires to write a ref.</value>
	public virtual int MinimumBlockSize => minBlockSize;
}
