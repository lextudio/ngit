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
using LargeObjectException = NGit.Errors.LargeObjectException;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectStream = NGit.ObjectStream;

internal sealed class LargePackedWholeObject : ObjectLoader {
	private readonly int type;

	private readonly long size;

	private readonly long objectOffset;

	private readonly int headerLength;

	private readonly DfsPackFile pack;

	private readonly DfsObjDatabase db;

	internal LargePackedWholeObject(int type, long size, long objectOffset, int headerLength, DfsPackFile pack, DfsObjDatabase db) {
		this.type = type;
		this.size = size;
		this.objectOffset = objectOffset;
		this.headerLength = headerLength;
		this.pack = pack;
		this.db = db;
	}

	public override int GetType() {
		return type;
	}

	public override long GetSize() {
		return size;
	}

	public override bool IsLarge() {
		return true;
	}

	public override byte[] GetCachedBytes() {
		throw new LargeObjectException();
	}

	public override ObjectStream OpenStream() {
		PackInputStream packIn;
		// ctx is closed by PackInputStream, or explicitly in the finally block
		DfsReader ctx = db.NewReader();
		try {
			try {
				packIn = new PackInputStream(pack, objectOffset + headerLength, ctx);
				ctx = null;
				// owned by packIn
			}
			catch (System.IO.IOException packGone) {
				// If the pack file cannot be pinned into the cursor, it
				// probably was repacked recently. Go find the object
				// again and open the stream from that location instead.
				ObjectId obj = pack.GetReverseIdx(ctx).FindObject(objectOffset);
				return ctx.Open(obj, type).OpenStream();
			}
		}
		finally {
			if (ctx != null) {
				ctx.Close();
			}
		}
		// Align buffer to inflater size, at a larger than default block.
		// This reduces the number of context switches from the
		// caller down into the pack stream inflation.
		int bufsz = 8192;
		InputStream @in = new BufferedInputStream(new InflaterInputStream(packIn, packIn.ctx.Inflater(), bufsz), bufsz);
		return new ObjectStream.Filter(type, size, @in);
	}
}
