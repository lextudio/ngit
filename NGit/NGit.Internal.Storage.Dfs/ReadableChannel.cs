/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;

/// <summary>Readable random access byte channel from a file.</summary>
[Sharpen.JavaName("ReadableChannel")]
public interface IReadableChannel : ReadableByteChannel {
	/// <summary>Get the current position of the channel.</summary>
	/// <returns>r current offset.</returns>
	/// <exception cref="System.IO.IOException">the channel's current position cannot be obtained.</exception>
	long Position();

	/// <summary>Seek the current position of the channel to a new offset.</summary>
	/// <param name="newPosition">
	/// position to move the channel to. The next read will start from
	///            here. This should be a multiple of the <see cref="IReadableChannel.BlockSize"/>.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// the position cannot be updated. This may be because the
	///             channel only supports block aligned IO and the current
	///             position is not block aligned.
	/// </exception>
	void Position(long newPosition);

	/// <summary>Get the total size of the channel.</summary>
	/// <returns>r total size of the channel; -1 if not yet available.</returns>
	/// <exception cref="System.IO.IOException">the size cannot be determined.</exception>
	/// <remarks>
	/// Prior to reading from a channel the size might not yet be known.
	/// Implementors may return -1 until after the first read method call. Once a
	/// read has been completed, the underlying file size should be available.
	/// </remarks>
	long Size();

	/// <summary>Get the recommended alignment for reads.</summary>
	/// <returns>
	/// recommended alignment size for randomly positioned reads. Does
	///         not need to be a power of 2.
	/// </returns>
	/// <remarks>
	/// <para>
	/// Starting a read at multiples of the blockSize is more efficient than
	/// starting a read at any other position. If 0 or -1 the channel does not
	/// have any specific block size recommendation.
	/// </para><para>
	/// Channels should not recommend large block sizes. Sizes up to 1-4 MiB may
	/// be reasonable, but sizes above that may be horribly inefficient. The
	/// <see cref="DfsBlockCache"/> favors the
	/// alignment suggested by the channel rather than the configured size under
	/// the assumption that reads are very expensive and the channel knows what
	/// size is best to access it with.</para>
	/// </remarks>
	int BlockSize();

	/// <summary>Recommend the channel maintain a read-ahead buffer.</summary>
	/// <param name="bufferSize">requested size of the read ahead buffer, in bytes.</param>
	/// <exception cref="System.IO.IOException">if the read ahead cannot be adjusted.</exception>
	/// <remarks>
	/// <para>
	/// A read-ahead buffer of approximately <c>bufferSize</c> in bytes may be
	/// allocated and used by the channel to smooth out latency for read.
	/// </para><para>
	/// Callers can continue to read in smaller than <c>bufferSize</c> chunks.
	/// With read-ahead buffering enabled read latency may fluctuate in a pattern
	/// of one slower read followed by <c>(bufferSize / readSize) - 1</c> fast
	/// reads satisfied by the read-ahead buffer. When summed up overall time to
	/// read the same contiguous range should be lower than if read-ahead was not
	/// enabled, as the implementation can combine reads to increase throughput.
	/// </para><para>
	/// To avoid unnecessary IO callers should only enable read-ahead if the
	/// majority of the channel will be accessed in order.
	/// </para><para>
	/// Implementations may chose to read-ahead using asynchronous APIs or
	/// background threads, or may simply aggregate reads using a buffer.
	/// </para><para>
	/// This read ahead stays in effect until the channel is closed or the buffer
	/// size is set to 0.</para>
	/// </remarks>
	void SetReadAheadBytes(int bufferSize);
}
