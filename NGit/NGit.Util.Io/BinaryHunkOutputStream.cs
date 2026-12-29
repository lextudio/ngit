/*
 * Copyright (C) 2021 Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Io;

using Sharpen;
using Base85 = NGit.Util.Base85;

/*
 * An {@link OutputStream} that encodes data for a git binary patch.
 *
 * @since 5.12
 */
public class BinaryHunkOutputStream : OutputStream {
	private const int MAX_BYTES = 52;

	private readonly OutputStream @out;

	private readonly byte[] buffer = new byte[MAX_BYTES];

	private int pos;

	/*
	 * Creates a new {@link BinaryHunkOutputStream}.
	 *
	 * @param out
	 *            {@link OutputStream} to write the encoded data to
	 */
	public BinaryHunkOutputStream(OutputStream @out) {
		this.@out = @out;
	}

	/*
	 * Flushes and closes this stream, and closes the underlying
	 * {@link OutputStream}.
	 */
	public override void Close() {
		Flush();
		@out.Close();
	}

	/*
	 * Writes any buffered output as a binary patch line to the underlying
	 * {@link OutputStream} and flushes that stream, too.
	 */
	public override void Flush() {
		if (pos > 0) {
			Encode(buffer, 0, pos);
			pos = 0;
		}
		@out.Flush();
	}

	public override void Write(int b) {
		buffer[pos++] = (byte)b;
		if (pos == buffer.Length) {
			Encode(buffer, 0, pos);
			pos = 0;
		}
	}

	public override void Write(byte[] b, int off, int len) {
		if (len == 0) {
			return;
		}
		int toCopy = len;
		int @in = off;
		if (pos > 0) {
			// Fill the buffer
			int chunk = JavaMath.Min(toCopy, buffer.Length - pos);
			JavaSystem.Arraycopy(b, @in, buffer, pos, chunk);
			@in += chunk;
			pos += chunk;
			toCopy -= chunk;
			if (pos == buffer.Length) {
				Encode(buffer, 0, pos);
				pos = 0;
			}
			if (toCopy == 0) {
				return;
			}
		}
		while (toCopy >= MAX_BYTES) {
			Encode(b, @in, MAX_BYTES);
			toCopy -= MAX_BYTES;
			@in += MAX_BYTES;
		}
		if (toCopy > 0) {
			JavaSystem.Arraycopy(b, @in, buffer, 0, toCopy);
			pos = toCopy;
		}
	}

	private void Encode(byte[] data, int off, int length) {
		if (length <= 26) {
			@out.Write('A' + length - 1);
		}
		else {
			@out.Write('a' + length - 27);
		}
		@out.Write(Base85.Encode(data, off, length));
		@out.Write('\n');
	}
}
