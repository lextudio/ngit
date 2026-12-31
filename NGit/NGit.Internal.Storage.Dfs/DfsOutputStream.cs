/*
 * Copyright (C) 2011, 2012 Google Inc. and others. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;

/// <summary>Output stream to create a file on the DFS.</summary>
/// <seealso cref="DfsObjDatabase.WriteFile"/>
public abstract class DfsOutputStream : OutputStream {
	/// <summary>Get the recommended alignment for writing.</summary>
	/// <returns>
	/// recommended alignment size for randomly positioned reads. Does
	///         not need to be a power of 2.
	/// </returns>
	/// <remarks>
	/// <para>
	/// Starting a write at multiples of the blockSize is more efficient than
	/// starting a write at any other position. If 0 or -1 the channel does not
	/// have any specific block size recommendation.
	/// </para><para>
	/// Channels should not recommend large block sizes. Sizes up to 1-4 MiB may
	/// be reasonable, but sizes above that may be horribly inefficient.</para>
	/// </remarks>
	public virtual int BlockSize() {
		return 0;
	}

	public override void Write(int b) {
		Write(new byte[] { (byte)b });
	}

	public abstract override void Write(byte[] buf, int off, int len);

	/// <summary>Read back a portion of already written data.</summary>
	/// <param name="position">offset to read from.</param>
	/// <param name="buf">
	/// buffer to populate. Up to <c>buf.remaining()</c> bytes will
	///            be read from <c>position</c>.
	/// </param>
	/// <returns>number of bytes actually read.</returns>
	/// <exception cref="System.IO.IOException">
	/// reading is not supported, or the read cannot be performed due
	///             to DFS errors.
	/// </exception>
	/// <remarks>The writing position of the output stream is not affected by a read.</remarks>
	public abstract int Read(long position, ByteBuffer buf);
}
