/*
 * Copyright (C) 2021, 2022 Thomas Wolf <thomas.wolf@paranor.ch> and others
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
using JGitText = NGit.Internal.JGitText;

/// <summary>A stream that decodes git binary patch data on the fly.</summary>
public class BinaryHunkInputStream : InputStream {
	private readonly InputStream @in;

	private int lineNumber;

	private byte[] buffer;

	private int pos = 0;

	/// <summary>Creates a new <see cref="BinaryHunkInputStream"/>.</summary>
	/// <param name="in">
	/// <c>InputStream</c> to read the base-85 encoded patch data
	///            from
	/// </param>
	public BinaryHunkInputStream(InputStream @in) {
		this.@in = @in;
	}

	public override int Read() {
		if (pos < 0) {
			return -1;
		}
		if (buffer == null || pos == buffer.Length) {
			FillBuffer();
		}
		if (pos >= 0) {
			return buffer[pos++] & 0xFF;
		}
		return -1;
	}

	public override int Read(byte[] b, int off, int len) {
		return base.Read(b, off, len);
	}

	public override void Close() {
		@in.Close();
		buffer = null;
	}

	private void FillBuffer() {
		int length = @in.Read();
		if (length < 0) {
			pos = length;
			buffer = null;
			return;
		}
		lineNumber++;
		// Length is encoded with characters, A..Z for 1..26 and a..z for 27..52
		if ('A' <= length && length <= 'Z') {
			length = length - 'A' + 1;
		}
		else if ('a' <= length && length <= 'z') {
			length = length - 'a' + 27;
		}
		else {
			throw new StreamCorruptedException(MessageFormat.Format(JGitText.Get().binaryHunkInvalidLength, Integer.ValueOf(lineNumber), Integer.ToHexString(length)));
		}
		byte[] encoded = new byte[Base85.EncodedLength(length)];
		for (int i = 0; i < encoded.Length; i++) {
			int b = @in.Read();
			if (b < 0 || b == '\r' || b == '\n') {
				throw new System.IO.EndOfStreamException(MessageFormat.Format(JGitText.Get().binaryHunkInvalidLength, Integer.ValueOf(lineNumber)));
			}
			encoded[i] = (byte)b;
		}
		// Must be followed by a newline; tolerate EOF.
		int b_1 = @in.Read();
		if (b_1 == '\r') {
			// Be lenient and accept CR-LF, too.
			b_1 = @in.Read();
		}
		if (b_1 >= 0 && b_1 != '\n') {
			throw new StreamCorruptedException(MessageFormat.Format(JGitText.Get().binaryHunkMissingNewline, Integer.ValueOf(lineNumber)));
		}
		try {
			buffer = Base85.Decode(encoded, length);
		}
		catch (System.ArgumentException e) {
			StreamCorruptedException ex = new StreamCorruptedException(MessageFormat.Format(JGitText.Get().binaryHunkDecodeError, Integer.ValueOf(lineNumber)));
			ex.InitCause(e);
			throw ex;
		}
		pos = 0;
	}
}
