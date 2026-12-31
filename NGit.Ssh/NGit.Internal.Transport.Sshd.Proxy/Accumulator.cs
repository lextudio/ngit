/*
 * Copyright (C) 2026, Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd.Proxy;

using Sharpen;
using ByteArrayBuffer = SshdSharp.Common.Util.Buffer.ByteArrayBuffer;
using IReadable = SshdSharp.Common.Util.IReadable;
using SshdText = NGit.Internal.Transport.Sshd.SshdText;

/// <summary>Accumulates bytes until the first occurrence of a given byte sequence.</summary>
internal class Accumulator {
	private readonly int limit;

	private readonly byte[] endOfData;

	private readonly string errorMessage;

	private ByteArrayBuffer buf = new ByteArrayBuffer();

	private int split = -1;

	internal Accumulator(int limit, byte[] endOfData, string errorMessage) {
		if (endOfData == null || endOfData.Length == 0) {
			throw new System.ArgumentException("end marker must be non-empty");
			//$NON-NLS-1$
		}
		if (limit < endOfData.Length) {
			throw new System.ArgumentException("limit must be >= length of end marker");
			//$NON-NLS-1$
		}
		this.endOfData = ((byte[])endOfData.Clone());
		this.limit = limit;
		this.errorMessage = errorMessage;
	}

	/// <summary>Accumulates the given input and returns whether the end marker was found.</summary>
	/// <param name="input">to accumulate</param>
	/// <returns>
	/// <c>true</c> if the data accumulated so far contains the end
	///         marker, <c>false</c> otherwise
	/// </returns>
	/// <exception cref="System.IO.IOException">if the limit is exceeded</exception>
	internal virtual bool Accumulate(IReadable input) {
		int lastCheck = buf.Available();
		buf.PutBuffer(input);
		int len = buf.Available();
		if (split < 0 && len > lastCheck && len >= endOfData.Length) {
			// Avoid re-checking already checked parts of the buffer. If the
			// last check didn't find the end marker up to lastCheck, we don't
			// have to start over again at the beginning: it suffices to double
			// check the last N-1 bytes (plus then the new bytes) if N is
			// endOfData.length.
			int from = (lastCheck >= endOfData.Length) ? lastCheck + 1 - endOfData.Length : buf.Rpos();
			split = IndexOf(buf.Array(), from, buf.Rpos() + len - from, endOfData);
			if (split >= 0) {
				return true;
			}
		}
		if (len > limit) {
			if (split >= 0) {
				// Usage error; no translation
				throw new System.IO.IOException("Limit exceeded after marker was found at index " + split + "; limit = " + limit);
				//$NON-NLS-1$
			}
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().proxyHttpMessageTooLong, Integer.ValueOf(limit), errorMessage));
		}
		return split >= 0;
	}

	internal virtual byte[] Data {
		get {
			if (split < 0) {
				throw new System.InvalidOperationException("Data not yet determined");
				//$NON-NLS-1$
			}
			return Arrays.CopyOfRange(buf.Array(), buf.Rpos(), split + endOfData.Length);
		}
	}

	internal virtual byte[] Rest {
		get {
			if (split < 0) {
				throw new System.InvalidOperationException("Data not yet determined, so rest still unknown");
				//$NON-NLS-1$
			}
			return Arrays.CopyOfRange(buf.Array(), split + endOfData.Length, buf.Wpos());
		}
	}

	internal virtual void Clear() {
		buf = new ByteArrayBuffer();
		split = -1;
	}

	private static int IndexOf(byte[] data, int from, int len, byte[] needle) {
		int to = from + len - needle.Length;
		for (int i = from; i <= to; i++) {
			int j = 0;
			for (int k = i; j < needle.Length && data[k] == needle[j]; k++) {
				j++;
			}
			if (j == needle.Length) {
				return i;
			}
		}
		return -1;
	}
}
