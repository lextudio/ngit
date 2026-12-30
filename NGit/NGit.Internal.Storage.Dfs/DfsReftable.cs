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
using BlockSource = NGit.Internal.Storage.Io.BlockSource;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using ReftableReader = NGit.Internal.Storage.Reftable.ReftableReader;

/*
 * A reftable stored in {@link org.eclipse.jgit.internal.storage.dfs.DfsBlockCache}.
 */
public class DfsReftable : BlockBasedFile {
	/*
	 * Construct a reader for an existing reftable.
	 *
	 * @param desc
	 *            description of the reftable within the DFS.
	 */
	public DfsReftable(DfsPackDescription desc) : this(DfsBlockCache.GetInstance(), desc) {
	}

	/*
	 * Construct a reader for an existing reftable.
	 *
	 * @param cache
	 *            cache that will store the reftable data.
	 * @param desc
	 *            description of the reftable within the DFS.
	 */
	public DfsReftable(DfsBlockCache cache, DfsPackDescription desc) : base(cache, desc, PackExt.REFTABLE) {
		int bs = desc.GetBlockSize(PackExt.REFTABLE);
		if (bs > 0) {
			SetBlockSize(bs);
		}
		long sz = desc.GetFileSize(PackExt.REFTABLE);
		length = sz > 0 ? sz : -1;
	}

	/*
	 * Get description that was originally used to configure this file.
	 *
	 * @return description that was originally used to configure this file.
	 */
	public virtual DfsPackDescription GetPackDescription() {
		return desc;
	}

	/*
	 * Open reader on the reftable.
	 * <p>
	 * The returned reader is not thread safe.
	 *
	 * @param ctx
	 *            reader to access the DFS storage.
	 * @return cursor to read the table; caller must close.
	 * @throws java.io.IOException
	 *             table cannot be opened.
	 */
	public virtual ReftableReader Open(DfsReader ctx) {
		return new ReftableReader(new DfsReftable.CacheSource(this, cache, ctx));
	}

	internal sealed class CacheSource : BlockSource {
		internal readonly DfsReftable file;

		internal readonly DfsBlockCache cache;

		internal readonly DfsReader ctx;

		internal ReadableChannel ch;

		internal int readAhead;

		internal CacheSource(DfsReftable file, DfsBlockCache cache, DfsReader ctx) {
			this.file = file;
			this.cache = cache;
			this.ctx = ctx;
		}

		public override ByteBuffer Read(long pos, int cnt) {
			if (ch == null && readAhead > 0 && NotInCache(pos)) {
				Open().SetReadAheadBytes(readAhead);
			}
			DfsBlock block = cache.GetOrLoad(file, pos, ctx, new DfsBlockCache.ReadableChannelSupplierLambda(() => Open()));
			if (block.start == pos && block.Size() >= cnt) {
				return block.ZeroCopyByteBuffer(cnt);
			}
			byte[] dst = new byte[cnt];
			ByteBuffer buf = ByteBuffer.Wrap(dst);
			buf.Position(ctx.Copy(file, pos, dst, 0, cnt));
			return buf;
		}

		internal bool NotInCache(long pos) {
			return cache.Get<object>(file.key, file.AlignToBlock(pos)) == null;
		}

		public override long Size() {
			long n = file.length;
			if (n < 0) {
				n = Open().Size();
				file.length = n;
			}
			return n;
		}

		public override void AdviseSequentialRead(long start, long end) {
			int sz = ctx.GetOptions().GetStreamPackBufferSize();
			if (sz > 0) {
				readAhead = (int)JavaMath.Min(sz, end - start);
			}
		}

		internal ReadableChannel Open() {
			if (ch == null) {
				ch = ctx.db.OpenFile(file.desc, file.ext);
			}
			return ch;
		}

		public override void Close() {
			if (ch != null) {
				try {
					ch.Close();
				}
				catch (System.IO.IOException e) {
					// Ignore read close failures.
				}
				finally {
					ch = null;
				}
			}
		}
	}
}
