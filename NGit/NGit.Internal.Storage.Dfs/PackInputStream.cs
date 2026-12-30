/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;

internal sealed class PackInputStream : InputStream {
	internal readonly DfsReader ctx;

	private readonly DfsPackFile pack;

	private long pos;

	internal PackInputStream(DfsPackFile pack, long pos, DfsReader ctx) {
		this.pack = pack;
		this.pos = pos;
		this.ctx = ctx;
		// Pin the first window, to ensure the pack is open and valid.
		//
		ctx.Pin(pack, pos);
	}

	public override int Read(byte[] b, int off, int len) {
		int n = ctx.Copy(pack, pos, b, off, len);
		pos += n;
		return n;
	}

	public override int Read() {
		byte[] buf = new byte[1];
		int n = Read(buf, 0, 1);
		return n == 1 ? buf[0] & 0xff : -1;
	}

	public override void Close() {
		ctx.Close();
	}
}
