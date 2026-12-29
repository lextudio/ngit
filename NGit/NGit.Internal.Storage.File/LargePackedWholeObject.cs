/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using LargeObjectException = NGit.Errors.LargeObjectException;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectStream = NGit.ObjectStream;

internal class LargePackedWholeObject : ObjectLoader {
	private readonly int type;

	private readonly long size;

	private readonly long objectOffset;

	private readonly int headerLength;

	private readonly Pack pack;

	private readonly FileObjectDatabase db;

	internal LargePackedWholeObject(int type, long size, long objectOffset, int headerLength, Pack pack, FileObjectDatabase db) {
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
		try {
			throw new LargeObjectException(GetObjectId());
		}
		catch (System.IO.IOException cannotObtainId) {
			throw new LargeObjectException(cannotObtainId);
		}
	}

	public override ObjectStream OpenStream() {
		WindowCursor wc = new WindowCursor(db);
		InputStream @in;
		try {
			@in = new PackInputStream(pack, objectOffset + headerLength, wc);
		}
		catch (System.IO.IOException packGone) {
			// If the pack file cannot be pinned into the cursor, it
			// probably was repacked recently. Go find the object
			// again and open the stream from that location instead.
			//
			return wc.Open(GetObjectId(), type).OpenStream();
		}
		@in = new BufferedInputStream(new InflaterInputStream(@in, wc.Inflater(), 8192), 8192);
		return new ObjectStream.Filter(type, size, @in);
	}

	private ObjectId GetObjectId() {
		return pack.FindObjectForOffset(objectOffset);
	}
}
