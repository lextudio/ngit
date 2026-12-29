/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Io;

using Sharpen;

/*
 * Counts the number of bytes written.
 */
public class CountingOutputStream : OutputStream {
	private readonly OutputStream @out;

	private long cnt;

	/*
	 * Initialize a new counting stream.
	 *
	 * @param out
	 *            stream to output all writes to.
	 */
	public CountingOutputStream(OutputStream @out) {
		this.@out = @out;
	}

	/*
	 * Get current number of bytes written.
	 *
	 * @return current number of bytes written.
	 */
	public virtual long GetCount() {
		return cnt;
	}

	public override void Write(int val) {
		@out.Write(val);
		cnt++;
	}

	public override void Write(byte[] buf, int off, int len) {
		@out.Write(buf, off, len);
		cnt += len;
	}

	public override void Flush() {
		@out.Flush();
	}

	public override void Close() {
		@out.Close();
	}
}
