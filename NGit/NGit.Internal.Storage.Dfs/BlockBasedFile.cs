/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackInvalidException = NGit.Errors.PackInvalidException;

/* Block based file stored in {@link DfsBlockCache}. */
public abstract class BlockBasedFile {
	/* Cache that owns this file and its data. */
	internal readonly DfsBlockCache cache;

	/* Unique identity of this file while in-memory. */
	internal readonly DfsStreamKey key;

	/* Description of the associated pack file's storage. */
	internal readonly DfsPackDescription desc;

	internal readonly PackExt ext;

	/*
	 * Preferred alignment for loading blocks from the backing file.
	 * <p>
	 * It is initialized to 0 and filled in on the first read made from the
	 * file. Block sizes may be odd, e.g. 4091, caused by the underling DFS
	 * storing 4091 user bytes and 5 bytes block metadata into a lower level
	 * 4096 byte block on disk.
	 */
	internal volatile int blockSize;

	/*
	 * Total number of bytes in this pack file.
	 * <p>
	 * This field initializes to -1 and gets populated when a block is loaded.
	 */
	internal long length;

	/* True once corruption has been detected that cannot be worked around. */
	internal volatile bool invalid;

	/* Exception that caused the packfile to be flagged as invalid */
	protected internal volatile System.Exception invalidatingCause;

	internal BlockBasedFile(DfsBlockCache cache, DfsPackDescription desc, PackExt ext) {
		this.cache = cache;
		this.key = desc.GetStreamKey(ext);
		this.desc = desc;
		this.ext = ext;
	}

	internal virtual string GetFileName() {
		return desc.GetFileName(ext);
	}

	internal virtual bool Invalid() {
		return invalid;
	}

	internal virtual void SetInvalid() {
		invalid = true;
	}

	internal virtual void SetBlockSize(int newSize) {
		blockSize = newSize;
	}

	internal virtual long AlignToBlock(long pos) {
		int size = blockSize;
		if (size == 0) {
			size = cache.GetBlockSize();
		}
		return (pos / size) * size;
	}

	internal virtual int BlockSize(ReadableChannel rc) {
		// If the block alignment is not yet known, discover it. Prefer the
		// larger size from either the cache or the file itself.
		int size = blockSize;
		if (size == 0) {
			size = rc.BlockSize();
			if (size <= 0) {
				size = cache.GetBlockSize();
			}
			else if (size < cache.GetBlockSize()) {
				size = (cache.GetBlockSize() / size) * size;
			}
			blockSize = size;
		}
		return size;
	}

	internal virtual DfsBlock GetOrLoadBlock(long pos, DfsReader ctx) {
		using (BlockBasedFile.LazyChannel c = new BlockBasedFile.LazyChannel(ctx, desc, ext))
		{
			DfsBlock block = cache.GetOrLoad(this, pos, ctx, c);
			ctx.EmitBlockLoad(this, pos, block);
			return block;
		}
	}

	internal virtual DfsBlock ReadOneBlock(long pos, DfsReader ctx, ReadableChannel rc) {
		if (invalid) {
			throw new PackInvalidException(GetFileName(), invalidatingCause);
		}
		ctx.stats.readBlock++;
		long start = JavaSystem.NanoTime();
		try {
			int size = BlockSize(rc);
			pos = (pos / size) * size;
			// If the size of the file is not yet known, try to discover it.
			// Channels may choose to return -1 to indicate they don't
			// know the length yet, in this case read up to the size unit
			// given by the caller, then recheck the length.
			long len = length;
			if (len < 0) {
				len = rc.Size();
				if (0 <= len) {
					length = len;
				}
			}
			if (0 <= len && len < pos + size) {
				size = (int)(len - pos);
			}
			if (size <= 0) {
				throw new System.IO.EndOfStreamException(MessageFormat.Format(DfsText.Get().shortReadOfBlock, Long.ValueOf(pos), GetFileName(), Long.ValueOf(0), Long.ValueOf(0)));
			}
			byte[] buf = new byte[size];
			rc.Position(pos);
			int cnt = Read(rc, ByteBuffer.Wrap(buf, 0, size));
			ctx.stats.readBlockBytes += cnt;
			if (cnt != size) {
				if (0 <= len) {
					throw new System.IO.EndOfStreamException(MessageFormat.Format(DfsText.Get().shortReadOfBlock, Long.ValueOf(pos), GetFileName(), Integer.ValueOf(size), Integer.ValueOf(cnt)));
				}
				// Assume the entire thing was read in a single shot, compact
				// the buffer to only the space required.
				byte[] n = new byte[cnt];
				JavaSystem.Arraycopy(buf, 0, n, 0, n.Length);
				buf = n;
			}
			else if (len < 0) {
				// With no length at the start of the read, the channel should
				// have the length available at the end.
				length = len = rc.Size();
			}
			return new DfsBlock(key, pos, buf);
		}
		finally {
			ctx.stats.readBlockMicros += ElapsedMicros(start);
		}
	}

	internal static int Read(ReadableChannel rc, ByteBuffer buf) {
		int n;
		do {
			n = rc.Read(buf);
		} while (0 < n && buf.HasRemaining());
		return buf.Position();
	}

	internal static long ElapsedMicros(long start) {
		return (JavaSystem.NanoTime() - start) / 1000L;
	}

	/*
	 * A supplier of readable channel that opens the channel lazily.
	 */
	internal class LazyChannel : AutoCloseable, DfsBlockCache.ReadableChannelSupplier {
		internal readonly DfsReader ctx;

		internal readonly DfsPackDescription desc;

		internal readonly PackExt ext;

		internal ReadableChannel rc;

		internal LazyChannel(DfsReader ctx, DfsPackDescription desc, PackExt ext) {
			this.ctx = ctx;
			this.desc = desc;
			this.ext = ext;
		}

		public virtual ReadableChannel Get() {
			if (rc == null) {
				rc = ctx.db.OpenFile(desc, ext);
			}
			return rc;
		}

		public virtual void Close() {
			if (rc != null) {
				rc.Close();
			}
		}
	}
}
