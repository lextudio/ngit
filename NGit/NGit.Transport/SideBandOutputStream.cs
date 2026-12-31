/*
 * Copyright (C) 2008-2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>Multiplexes data and progress messages.</summary>
/// <remarks>
/// This stream is buffered at packet sizes, so the caller doesn't need to wrap
/// it in yet another buffered stream.
/// </remarks>
public class SideBandOutputStream : OutputStream {
	/// <summary>Channel used for pack data.</summary>
	[Sharpen.JavaName("CH_DATA")] public const int ChData = SideBandInputStream.ChData;

	/// <summary>Channel used for progress messages.</summary>
	[Sharpen.JavaName("CH_PROGRESS")] public const int ChProgress = SideBandInputStream.ChProgress;

	/// <summary>Channel used for error messages.</summary>
	[Sharpen.JavaName("CH_ERROR")] public const int ChError = SideBandInputStream.ChError;

	/// <summary>Default buffer size for a small amount of data.</summary>
	[Sharpen.JavaName("SMALL_BUF")] public const int SmallBuf = 1000;

	/// <summary>Maximum buffer size for a single packet of sideband data.</summary>
	[Sharpen.JavaName("MAX_BUF")] public const int MaxBuf = 65520;

	[Sharpen.JavaName("HDR_SIZE")] internal const int HdrSize = 5;

	private readonly OutputStream @out;

	private readonly byte[] buffer;

	/// <summary>Number of bytes in <c>buffer</c> that are valid data.</summary>
	/// <remarks>
	/// Initialized to <c>HDR_SIZE</c> if there is no application data in the
	/// buffer, as the packet header always appears at the start of the buffer.
	/// </remarks>
	private int cnt;

	/// <summary>Create a new stream to write side band packets.</summary>
	/// <param name="chan">
	/// channel number to prefix all packets with, so the remote side
	///            can demultiplex the stream and get back the original data.
	///            Must be in the range [1, 255].
	/// </param>
	/// <param name="sz">
	/// maximum size of a data packet within the stream. The remote
	///            side needs to agree to the packet size to prevent buffer
	///            overflows. Must be in the range [HDR_SIZE + 1, MAX_BUF).
	/// </param>
	/// <param name="os">
	/// stream that the packets are written onto. This stream should
	///            be attached to a SideBandInputStream on the remote side.
	/// </param>
	public SideBandOutputStream(int chan, int sz, OutputStream os) {
		if (chan <= 0 || chan > 255) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().channelMustBeInRange1_255, Integer.ValueOf(chan)));
		}
		if (sz <= HdrSize) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().packetSizeMustBeAtLeast, Integer.ValueOf(sz), Integer.ValueOf(HdrSize)));
		}
		else if (MaxBuf < sz) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().packetSizeMustBeAtMost, Integer.ValueOf(sz), Integer.ValueOf(MaxBuf)));
		}
		@out = os;
		buffer = new byte[sz];
		buffer[4] = (byte)chan;
		cnt = HdrSize;
	}

	internal virtual void FlushBuffer() {
		if (HdrSize < cnt) {
			WriteBuffer();
		}
	}

	public override void Flush() {
		FlushBuffer();
		@out.Flush();
	}

	public override void Write(byte[] b, int off, int len) {
		while (0 < len) {
			int capacity = buffer.Length - cnt;
			if (cnt == HdrSize && capacity < len) {
				// Our block to write is bigger than the packet size,
				// stream it out as-is to avoid unnecessary copies.
				PacketLineOut.FormatLength(buffer, buffer.Length);
				@out.Write(buffer, 0, HdrSize);
				@out.Write(b, off, capacity);
				off += capacity;
				len -= capacity;
			}
			else {
				if (capacity == 0) {
					WriteBuffer();
				}
				int n = JavaMath.Min(len, capacity);
				JavaSystem.Arraycopy(b, off, buffer, cnt, n);
				cnt += n;
				off += n;
				len -= n;
			}
		}
	}

	public override void Write(int b) {
		if (cnt == buffer.Length) {
			WriteBuffer();
		}
		buffer[cnt++] = (byte)b;
	}

	private void WriteBuffer() {
		PacketLineOut.FormatLength(buffer, cnt);
		@out.Write(buffer, 0, cnt);
		cnt = HdrSize;
	}
}
