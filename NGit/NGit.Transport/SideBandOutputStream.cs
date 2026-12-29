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

/*
 * Multiplexes data and progress messages.
 * <p>
 * This stream is buffered at packet sizes, so the caller doesn't need to wrap
 * it in yet another buffered stream.
 *
 * @since 2.0
 */
public class SideBandOutputStream : OutputStream {
	/* Channel used for pack data. */
	public const int CH_DATA = SideBandInputStream.CH_DATA;

	/* Channel used for progress messages. */
	public const int CH_PROGRESS = SideBandInputStream.CH_PROGRESS;

	/* Channel used for error messages. */
	public const int CH_ERROR = SideBandInputStream.CH_ERROR;

	/* Default buffer size for a small amount of data. */
	public const int SMALL_BUF = 1000;

	/* Maximum buffer size for a single packet of sideband data. */
	public const int MAX_BUF = 65520;

	internal const int HDR_SIZE = 5;

	private readonly OutputStream @out;

	private readonly byte[] buffer;

	/*
	 * Number of bytes in {@link #buffer} that are valid data.
	 * <p>
	 * Initialized to {@link #HDR_SIZE} if there is no application data in the
	 * buffer, as the packet header always appears at the start of the buffer.
	 */
	private int cnt;

	/*
	 * Create a new stream to write side band packets.
	 *
	 * @param chan
	 *            channel number to prefix all packets with, so the remote side
	 *            can demultiplex the stream and get back the original data.
	 *            Must be in the range [1, 255].
	 * @param sz
	 *            maximum size of a data packet within the stream. The remote
	 *            side needs to agree to the packet size to prevent buffer
	 *            overflows. Must be in the range [HDR_SIZE + 1, MAX_BUF).
	 * @param os
	 *            stream that the packets are written onto. This stream should
	 *            be attached to a SideBandInputStream on the remote side.
	 */
	public SideBandOutputStream(int chan, int sz, OutputStream os) {
		if (chan <= 0 || chan > 255) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().channelMustBeInRange1_255, Integer.ValueOf(chan)));
		}
		if (sz <= HDR_SIZE) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().packetSizeMustBeAtLeast, Integer.ValueOf(sz), Integer.ValueOf(HDR_SIZE)));
		}
		else if (MAX_BUF < sz) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().packetSizeMustBeAtMost, Integer.ValueOf(sz), Integer.ValueOf(MAX_BUF)));
		}
		@out = os;
		buffer = new byte[sz];
		buffer[4] = (byte)chan;
		cnt = HDR_SIZE;
	}

	internal virtual void FlushBuffer() {
		if (HDR_SIZE < cnt) {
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
			if (cnt == HDR_SIZE && capacity < len) {
				// Our block to write is bigger than the packet size,
				// stream it out as-is to avoid unnecessary copies.
				PacketLineOut.FormatLength(buffer, buffer.Length);
				@out.Write(buffer, 0, HDR_SIZE);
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
		cnt = HDR_SIZE;
	}
}
