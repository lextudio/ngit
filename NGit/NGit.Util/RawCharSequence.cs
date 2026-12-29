/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;

/*
 * A rough character sequence around a raw byte buffer.
 * <p>
 * Characters are assumed to be 8-bit US-ASCII.
 */
public sealed class RawCharSequence : CharSequence {
	/* A zero-length character sequence. */
	public static readonly RawCharSequence EMPTY = new RawCharSequence(null, 0, 0);

	internal readonly byte[] buffer;

	internal readonly int startPtr;

	internal readonly int endPtr;

	/*
	 * Create a rough character sequence around the raw byte buffer.
	 *
	 * @param buf
	 *            buffer to scan.
	 * @param start
	 *            starting position for the sequence.
	 * @param end
	 *            ending position for the sequence.
	 */
	public RawCharSequence(byte[] buf, int start, int end) {
		buffer = buf;
		startPtr = start;
		endPtr = end;
	}

	public char CharAt(int index) {
		return (char)(buffer[startPtr + index] & 0xff);
	}

	public int Length() {
		return endPtr - startPtr;
	}

	public CharSequence SubSequence(int start, int end) {
		return new RawCharSequence(buffer, startPtr + start, startPtr + end);
	}

	public override string ToString() {
		int n = Length();
		StringBuilder b = new StringBuilder(n);
		for (int i = 0; i < n; i++) {
			b.Append(CharAt(i));
		}
		return b.ToString();
	}
}
