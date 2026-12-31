/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using CorruptObjectException = NGit.Errors.CorruptObjectException;

/// <summary>Verifies that a blob object is a valid object.</summary>
/// <remarks>
/// Unlike trees, commits and tags, there's no validity of blobs. Implementers
/// can optionally implement this blob checker to reject certain blobs.
/// </remarks>
[Sharpen.JavaName("BlobObjectChecker")]
public interface IBlobObjectChecker {
	internal sealed class BlobObjectChecker_1 : IBlobObjectChecker {
		internal BlobObjectChecker_1() {
		}

		public void Update(byte[] @in, int p, int len) {
			// Empty implementation.
		}

		public void EndBlob(AnyObjectId id) {
			// Empty implementation.
		}
	}

	/// <summary>No-op implementation of <see cref="IBlobObjectChecker"/>.</summary>
	[Sharpen.JavaName("NULL_CHECKER")] public static readonly IBlobObjectChecker NullChecker = new BlobObjectChecker_1();

	/// <summary>Check a new fragment of the blob.</summary>
	/// <param name="in">input array of bytes.</param>
	/// <param name="offset">offset to start at from <c>in</c>.</param>
	/// <param name="len">length of the fragment to check.</param>
	void Update(byte[] @in, int offset, int len);

	/// <summary>Finalize the blob checking.</summary>
	/// <param name="id">identity of the object being checked.</param>
	/// <exception cref="CorruptObjectException">if any error was detected.</exception>
	void EndBlob(AnyObjectId id);
}
